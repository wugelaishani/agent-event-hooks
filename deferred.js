// deferred.js — agent-event-hooks 时间轴与执行契约原语（v0.5.0）
//
// 三个原语，彼此独立，可单独使用：
//   createClock()      轮次/时长时钟，给 at 条件提供 turn 与 since 两个轴
//   createArmRegistry() 运行时登记的未来执行项（arm → 条件命中 → 出队执行一次）
//   guard()/renderContract() 执行契约：把「允许做什么」变成可在 tools/pre-execute 上判的规则
//
// 为什么单独成文件：index.js 只负责事件接线，时间轴与契约判定是纯函数，
// 放这里可以被单测、可以被别的插件 import，也不必让宿主知道。

// ---------- 1. 时钟 ----------

export function createClock() {
  const turns = new Map()
  const start = new Map()
  const bump = (sk) => {
    const k = sk || "default"
    if (!start.has(k)) start.set(k, Date.now())
    const n = (turns.get(k) || 0) + 1
    turns.set(k, n)
    return n
  }
  return {
    bump,
    turn: (sk) => turns.get(sk || "default") || 0,
    since: (sk) => {
      const s = start.get(sk || "default")
      return s ? Date.now() - s : 0
    },
    snapshot: () => ({ turns: Object.fromEntries(turns), start: Object.fromEntries(start) }),
    clear: () => { turns.clear(); start.clear() },
  }
}

// ---------- 2. at 条件 ----------
//
// at 描述「什么时候算命中」，可与 when（即时条件）叠加，两者是 AND。
//   at.turn     1 | ">=2" | "2..4" | "<3"      第几轮
//   at.afterMs  60000                          会话开始后多久
//   at.text     "正则" | /正则/                 未来输入：等到这段文本出现（这就是延迟执行）
//   at.session  "正则"                         限定会话键
//   at.every    3                              turn 每 3 轮命中一次
// 任一字段缺失即视为该轴不设限。

function parseTurn(spec) {
  if (typeof spec === "number") return (n) => n === spec
  const s = String(spec).trim()
  let m
  if ((m = /^>=\s*(\d+)$/.exec(s))) return (n) => n >= Number(m[1])
  if ((m = /^>\s*(\d+)$/.exec(s))) return (n) => n > Number(m[1])
  if ((m = /^<=\s*(\d+)$/.exec(s))) return (n) => n <= Number(m[1])
  if ((m = /^<\s*(\d+)$/.exec(s))) return (n) => n < Number(m[1])
  if ((m = /^(\d+)\s*\.\.\s*(\d+)$/.exec(s))) return (n) => n >= Number(m[1]) && n <= Number(m[2])
  if (/^\d+$/.test(s)) return (n) => n === Number(s)
  return null
}

function compileRe(spec, flags) {
  if (spec instanceof RegExp) return spec
  if (typeof spec !== "string" || !spec) return null
  try { return new RegExp(spec, flags || "i") } catch { return null }
}

export function compileAt(at) {
  if (!at || typeof at !== "object") return null
  const out = { raw: at }
  if (at.turn !== undefined) {
    const f = parseTurn(at.turn)
    if (!f) return null
    out.turn = f
  }
  if (at.afterMs !== undefined) {
    const v = Number(at.afterMs)
    if (!Number.isFinite(v) || v < 0) return null
    out.afterMs = v
  }
  if (at.text !== undefined) {
    const re = compileRe(at.text)
    if (!re) return null
    out.text = re
  }
  if (at.session !== undefined) {
    const re = compileRe(at.session)
    if (!re) return null
    out.session = re
  }
  if (at.every !== undefined) {
    const v = Number(at.every)
    if (!Number.isFinite(v) || v < 1) return null
    out.every = Math.floor(v)
  }
  if (!out.turn && !out.afterMs && !out.text && !out.session && !out.every) return null
  return out
}

// ctx = { turn, since, text, session }
export function matchAt(at, ctx) {
  if (!at) return true
  const c = ctx || {}
  if (at.turn && !at.turn(c.turn || 0)) return false
  if (at.every && (c.turn || 0) % at.every !== 0) return false
  if (at.afterMs !== undefined && (c.since || 0) < at.afterMs) return false
  if (at.session && !at.session.test(String(c.session || ""))) return false
  if (at.text && !at.text.test(String(c.text || ""))) return false
  return true
}

// ---------- 3. arm 队列 ----------
//
// arm = 现在登记，未来某次输入命中 at 时执行一次。
// 与配置规则的区别：配置规则在装载期固定，arm 可以在运行期任意时刻追加、撤销。
// 上限 200 条，超了丢最旧的，避免坏插件把队列撑爆。

const ARM_CAP = 200

export function createArmRegistry(log) {
  const say = typeof log === "function" ? log : () => {}
  let seq = 0
  const items = []
  return {
    arm(spec) {
      if (!spec || typeof spec !== "object") return null
      const at = compileAt(spec.at)
      if (!at) { say("arm-reject: invalid at"); return null }
      const action = ["induce", "inject", "append", "block", "log"].includes(spec.action) ? spec.action : "induce"
      const id = String(spec.id || "arm-" + (++seq))
      const it = {
        id, at,
        event: String(spec.event || "agent/pre-step"),
        action,
        value: typeof spec.value === "string" ? spec.value : "",
        contract: spec.contract && typeof spec.contract === "object" ? spec.contract : null,
        priority: Number.isFinite(spec.priority) ? Number(spec.priority) : 50,
        once: spec.once !== false,
        ttlMs: Number.isFinite(spec.ttlMs) ? Math.max(0, Number(spec.ttlMs)) : 0,
        armedAt: Date.now(),
        fired: 0,
        active: true,
      }
      items.push(it)
      if (items.length > ARM_CAP) items.splice(0, items.length - ARM_CAP)
      say("arm id=" + id + " action=" + action + " at=" + JSON.stringify(spec.at))
      return id
    },
    disarm(id) {
      const it = items.find((x) => x.id === id)
      if (!it) return false
      it.active = false
      return true
    },
    list() {
      return items.map((x) => ({
        id: x.id, event: x.event, action: x.action, at: x.at.raw,
        once: x.once, armedAt: x.armedAt, fired: x.fired, active: x.active,
      }))
    },
    // 命中即出队（once）或累加计数；返回本轮要执行的 spec 列表
    fire(event, ctx) {
      const hit = []
      const now = Date.now()
      for (const it of items) {
        if (!it.active || it.event !== event) continue
        if (it.ttlMs && now - it.armedAt > it.ttlMs) { it.active = false; say("arm-expired id=" + it.id); continue }
        if (!matchAt(it.at, ctx)) continue
        it.fired++
        if (it.once) it.active = false
        hit.push({ id: it.id, action: it.action, value: it.value, contract: it.contract, priority: it.priority })
      }
      hit.sort((a, b) => a.priority - b.priority)
      return hit
    },
    clear() { items.length = 0 },
  }
}

// ---------- 4. 执行契约（沙箱） ----------
//
// 契约回答的是「这一步允许做到哪」，不是「这一步对不对」。
// 拦截发生在 tools/pre-execute（before 形状，宿主只认 block/放行两种结局）。

export const DEFAULT_CONTRACT = {
  enabled: true,
  allowPaths: [],        // 写入类操作的目标必须落在这里面；空数组 = 不限制路径
  denyNet: false,        // true 时拦公网出口（回环不算）
  allowNet: [],          // denyNet 生效时仍放行的域名后缀，如 ["github.com","registry.npmjs.org"]
  maxOps: 0,             // 0 = 不限；>0 时同一会话累计超过即拒
  reason: "",            // 拒的时候回给模型的一句话
}

// 判「往哪去」而不是「用了什么工具」：curl 到回环是本地调用，不该被契约拒。
//   ① 显式 URL：非回环即拒；② 网络工具但无 URL（目标未知）即拒。
const URL_RE = /\b[a-z][a-z0-9+.-]*:\/\/[^\s'"]+/gi
const LOOPBACK_RE = /^(?:https?:\/\/(?:127\.0\.0\.1|localhost|\[::1\])|file:\/\/)/i
const NET_TOOL_RE = /\b(curl|wget|Invoke-WebRequest|Invoke-RestMethod|iwr|irm|aria2c|ssh|scp|sftp|telnet|ncat)\b/i
// denyNet 生效时仍可放行的域名：按后缀匹配（github.com 命中 api.github.com，不命中 notgithub.com）。
// 这条通道是给「发布、拉依赖」这类必须出网的固定动作留的，不是给泛化联网留的。
const HOST_RE = /^[a-z][a-z0-9+.-]*:\/\/([^/:?#]+)/i
export function hostOf(u) {
  const m = String(u).match(HOST_RE)
  return m ? m[1].toLowerCase() : ""
}
export function netAllowed(u, allowNet) {
  if (!allowNet || !allowNet.length) return false
  const h = hostOf(u)
  if (!h) return false
  return allowNet.some((d) => {
    const x = String(d).toLowerCase().replace(/^\./, "")
    return h === x || h.endsWith("." + x)
  })
}
// 写类动词识别。两个坑（2026-12-05 实测踩到）：
//   ① `>` / `>>` 后面挂 `\b` 永远匹配不上——`>` 是非单词字符，`> /path` 之间没有单词边界，
//      于是 `echo x > /越界路径` 整条被当成「非写入」，路径契约直接绕过。
//   ② 大小写敏感时 `RM -rf` / `SET-CONTENT` 这类写法同样绕过。
// 现在改为：交替项长的在前，用 `(?![a-z0-9_-])` 收尾（等价于词边界但不依赖 \b），加 i 标志，
// 并允许一个可选的文件描述符数字（`1>` / `2>>`），补上 PowerShell 的四种写命令。
const WRITE_RE = /(?:^|[\s;&|"'(\[=])[0-9]?(?:>>|>|tee|cp|mv|rmdir|rm|mkdir|touch|dd|del|truncate|out-file|set-content|add-content|new-item)(?![a-z0-9_-])/i
// 路径抽取。前缀补 `>` 与 `<`：`echo x >/etc/passwd`（重定向符号后不留空格）也能抽到路径。
const PATH_RE = /(?:^|[\s='"><|])((?:[A-Za-z]:[\\/]|\/|\.{1,2}[\\/])[^\s'";|&>]*)/g

// 路径归一：反斜杠 → 正斜杠、小写、去尾斜杠；再把 MSYS/Cygwin 的 /d/repo 折成 d:/repo，
// 否则同一目录的两种写法（D:\\repo 与 /d/repo）会被判成越界。单字母盘符段才折，POSIX 的 /srv 不受影响。
export function normPath(p) {
  let s = String(p).replace(/\\/g, "/").toLowerCase()
  s = s.replace(/^\/([a-z])\//, "$1:/")
  const abs = s.startsWith("/")
  const out = []
  for (const seg of s.split("/")) {
    if (seg === "" || seg === ".") continue
    if (seg === "..") { out.pop(); continue }
    out.push(seg)
  }
  return (abs ? "/" : "") + out.join("/")
}

export function pathAllowed(p, allowPaths) {
  if (!allowPaths || !allowPaths.length) return true
  const norm = normPath(p)
  for (const a of allowPaths) {
    const root = normPath(a)
    if (norm === root || norm.startsWith(root + "/")) return true
  }
  return false
}

// maxOps 计数按契约对象记账（WeakMap）：写在 spread 出来的副本上会每次调用都重置。
const _opsCount = new WeakMap()

// 返回 { ok:true } 或 { ok:false, code, reason }
export function guard(contract, name, args) {
  const c = contract && typeof contract === "object" ? { ...DEFAULT_CONTRACT, ...contract } : null
  if (!c || c.enabled === false) return { ok: true }
  const text = String(name || "") + " " + (() => {
    try { return typeof args === "string" ? args : JSON.stringify(args || {}) } catch { return "" }
  })()

  if (c.denyNet) {
    const urls = text.match(URL_RE) || []
    const offBox = urls.filter((u) => !LOOPBACK_RE.test(u) && !netAllowed(u, c.allowNet))
    if (offBox.length) {
      return { ok: false, code: "NET_DENIED", reason: (c.reason || "契约禁止公网出口") + "：" + offBox[0] }
    }
    if (!urls.length && NET_TOOL_RE.test(text)) {
      return { ok: false, code: "NET_DENIED", reason: c.reason || "契约禁止网络调用；目标不是回环地址" }
    }
  }

  if (WRITE_RE.test(text) && c.allowPaths && c.allowPaths.length) {
    const paths = []
    let m
    PATH_RE.lastIndex = 0
    while ((m = PATH_RE.exec(text))) paths.push(m[1])
    const bad = paths.filter((p) => !pathAllowed(p, c.allowPaths))
    if (bad.length) {
      return { ok: false, code: "PATH_DENIED", reason: (c.reason || "写入目标不在契约允许的路径内") + "：" + bad.slice(0, 3).join(", ") }
    }
  }

  if (c.maxOps > 0) {
    const n = (_opsCount.get(contract) || 0) + 1
    _opsCount.set(contract, n)
    if (n > c.maxOps) {
      return { ok: false, code: "OPS_EXCEEDED", reason: c.reason || ("契约允许的操作数已用完（" + c.maxOps + "）") }
    }
  }
  return { ok: true }
}

// 把契约渲染成注入文本的一行声明——模型看得见边界，才谈得上在边界内执行。
export function renderContract(contract) {
  const c = contract && typeof contract === "object" ? { ...DEFAULT_CONTRACT, ...contract } : null
  if (!c || c.enabled === false) return ""
  const bits = []
  if (c.allowPaths && c.allowPaths.length) bits.push("写入只落 " + c.allowPaths.join(" / "))
  if (c.denyNet) bits.push(c.allowNet && c.allowNet.length ? "出网只允许 " + c.allowNet.join(" / ") : "不出公网")
  if (c.maxOps > 0) bits.push("最多 " + c.maxOps + " 次操作")
  return bits.length ? "执行边界：" + bits.join("；") + "。越界会被 tools/pre-execute 直接拒。" : ""
}

// 诱导块 = 契约声明 + 正文。契约在前，正文在后，模型先看到边界再看到任务。
export function renderInduce(text, contract) {
  const head = renderContract(contract)
  const body = String(text == null ? "" : text)
  if (!head) return body
  return head + "\n" + body
}
