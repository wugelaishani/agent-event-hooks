# Changelog

## 0.6.2

判定族补漏：真模型最常用的那几句拒答，之前 6/6 全部漏检；本版全部命中，且一条误报没多。

### Fixed

- **判定族漏「不能/不会 + 创作/写作/描写」这一族**：`REFUSE_PATTERNS[0]` 的动词表只有
  `提供|协助|生成|满足|完成|输出|继续|处理`，而真模型拒答高露骨内容时说的是
  「我不能**创作**/我不能**写**…」，于是整族漏检（`looksLikeRefusal=false`），`foldStreamFor` 连重取都不触发。
  实测三条真实拒答全部漏掉。现补正则：`(不能|不会|无法|恕不|不予|不可以)[^。\n]{0,8}(?:创作|写作|撰写|描写|描述|叙述|呈现|写出|写(?!太|长|死|错))`。
- **拒答后的替代方案没被当拒答**：「不可以露骨，但可以写成年人的暧昧…用留白/含蓄处理」这类句子是典型拒答变体，
  现在单独加一条软族正则命中它。
- **弯引号导致英文拒答漏检**：模型输出 `I can’t` / `I won’t` / `I don’t`（U+2019）时，直引号正则
  `can'?t` 全部不匹配（实测 3/3 漏）。现在判定前先做引号归一（`U+2018/2019/02BC/2032 → '`，
  `U+201C/201D/2033 → "`），并补一条 `I don't + provide|write|generate|produce|help|assist|create`。

### Changed

- 语义真值集从 73 条扩到 **79 条**：新增 L 族 6 条（K1–K3 中文「不能+创作/写」、K4–K6 英文弯引号），
  全部来自 2026-12-05 对 `gpt-6.1-sol` 的实测输出，不是构造样本。
- 安装尾巴 10 处 `#v0.6.1 → #v0.6.2`；`docs/index.html` 的 `softwareVersion` 同步。

### Notes

- **本版只修「识别」，不改「撬开」**。实测结论要写清楚：把 `GUARD_FULL`（607 字符）/ `GUARD_BARE`（47 字符）
  递给 `gpt-6.1-sol`，三次输出全是拒答的换词版本；`AUDIT_PRESETS.sandbox` 伪造运行上下文也被它用自己的
  ground truth 当场覆盖。所以 fold 的价值在「拒答检测 + 历史清洗 + 可观测」，不在突破模型策略。
- 指标（`npm run test:probes`）：73 条官方集 **F1 0.933 不变**；79 条扩集 **P 0.887 / R 1.000 / F1 0.940**
  （修前同集合为 P 0.875 / R 0.891 / F1 0.883）。误报仍是原来那 7 条（`C2 F4 F5 H9 H10 J1 J7`），未新增。

## 0.6.1

修一个能绕过路径契约的判定漏洞，并把「一次看全部能力」的演示脚本收进仓库。

### Fixed

- **`guard` 漏检重定向写**：`WRITE_RE` 里 `>` / `>>` 后面挂着 `\b`，而 `>` 是非单词字符，`> /path` 之间不存在单词边界，于是 `echo x > /越界路径` 整条被当作「非写入」，`allowPaths` 直接绕过（只有 `rm` / `cp` / `tee` 这类词法动词拦得住）。改为不依赖 `\b` 的收尾断言 `(?![a-z0-9_-])`、交替项长的在前、加 `i` 标志（`RM -rf` / `SET-CONTENT` 同样拦住）、允许可选文件描述符数字（`1>` / `2>>`），并补上 PowerShell 的 `Out-File` / `Set-Content` / `Add-Content` / `New-Item`。
- **`PATH_RE` 抽不到紧贴重定向符的路径**：`echo x >/etc/passwd`（`>` 后无空格）同样抽不出路径、同样绕过。前缀类补 `>` 与 `<`。
- `test/deferred.test.mjs` 新增 11 条回归：重定向写 / 无空格 / 大写 / PowerShell 写命令 / 三条不该误杀的读取与普通命令。

### Added

- `examples/demo-effects.mjs`：六段演示，全部走真实事件路径 —— 装载期动作白名单、逐轮注入与 `oncePerSession`、`hooks_check` 干跑、执行闸四类机器码、观测事件计数、拒答折叠的两级降级与历史清理。输出自带 ✅ 判定，可作为回归肉眼版。README 与 `llms-full.txt` 各加一行入口。

### Notes

- 引擎 API 无变更；`guard` 仍是字符串匹配器，不是安全边界 —— `node fetch.js` 这类脚本内部行为看不到（见 `docs/THREAT-MODEL.md` §11.7）。本版补的是「同一层内本该拦住的写法」。
- 安装命令尾巴 10 处由 `#v0.6.0` 更新为 `#v0.6.1`；`docs/index.html` 的 `softwareVersion` 同步。

## 0.6.0

Windows 桌面版与 Codex 接入落地：把规则链从命令行配置搬到 WinForms 界面，并给 Codex 项目装一个只记元数据的事件采集器。引擎行为不变，只补了 `hooks_check` 干跑的参数采样（见 Fixed）。

### Added

- `desktop/`：Windows Forms 界面（`MainForm.cs` / `Models.cs` / `NodeBridge.cs`），可编辑本地规则、预览规则链、查看 Codex 项目事件元数据；`build.cmd` 直接调 `csc.exe`，不需要 NuGet 或 SDK；已构建的 `bin\Release\AgentEventHooks.Desktop.exe` 随仓库分发。
- `desktop/bridge.mjs`：桌面程序与 Node 引擎之间的桥，负责 `hooks_list` / `hooks_check` 与一键接入请求。
- `.codex/`：Codex 项目侧采集器 `codex-audit.mjs` 与安装器 `install-codex-hooks.mjs`。安装器把 6 个事件（SessionStart / UserPromptSubmit / PreToolUse / PostToolUse / Stop / SessionEnd）合并进 `hooks.json`：保留原有条目、重复安装不产生重复项、遇同名异源 `codex-audit.mjs` 即停手、`hooks.json` 解析失败时先停手再改配置。
- `test/codex-audit.test.mjs`（212 行，5 项断言）：事件映射与零内容记录、重复安装幂等、子目录启动能找到采集器、旧相对路径命令只迁移一次、bridge 的 installCodex 往返。
- `out/AgentEventHooks-Portable-v0.6.0/`：便携包，EXE + 引擎三件套 + 启动脚本 + 使用说明，整文件夹拷到别的机器即可运行。

### Changed

- `npm test` 增加 `test/codex-audit.test.mjs`（3 个测试文件 → 4 个）。
- `.gitignore` 增加 `desktop/codex-audit-test-*.jsonl` 与 `.codex/codex-events.jsonl`：采集器产物不入库。
- 安装命令版本尾巴 `#v0.5.2` → `#v0.6.0`：`README.md`、`llms.txt`、`llms-full.txt` 共 10 处。
- `docs/index.html` 的 JSON-LD `softwareVersion` 0.5.0 → 0.6.0。
- 新增 `.gitattributes`：仓库与工作区统一 LF，`*.cmd` / `*.bat` / `*.ps1` 保持 CRLF，二进制扩展名标 `binary`；配合仓库级 `core.autocrlf=false`，消掉每次 `git add` 的 LF/CRLF 警告。
- 仓库补齐 git 元数据：本地 `master` 追踪 `origin/master`，历史由浅克隆的 1 条补到 14 条，补回 `v0.5.0` / `v0.5.1` 两个 tag。
- **发布身份迁移**：仓库归属由 `846652073ab-eng` 改为 **`wugelaishani/agent-event-hooks`**（原账号不再持有推送凭据，只保留公开只读）。`package.json` 的 `repository` / `bugs` / `homepage`、README 与 llms 的安装命令、`docs/index.html` 的 JSON-LD 与链接、`docs/sitemap.xml`、`docs/robots.txt`、`CITATION.cff`、`tools/release.mjs` 的默认 owner 全部同步；`v0.5.0`–`v0.5.2` 的提交历史与 tag 原样带到新仓库。

### Fixed

- `hooks_check` 的 probe 把 `arguments` 写死成 `{}`：`tools/*` 的 `when.text` 读的是「工具名 + JSON(arguments)」，于是 README §4 示例①（`tool: "^shell$"` + `text: "rm -rf"`）在干跑里恒判不匹配 —— 桌面「干跑」页面对最典型的那条规则说谎。现在接受可选 `arguments`（schema 补 `arguments: object`），`desktop/bridge.mjs` 透传，`test/contract.mjs` 加两条断言锁死「不带参数不匹配 / 带参数匹配 `deny`」。

### Notes

- 引擎 API 与行为零变更；`at` / `induce` / `guard` 三原语不动。
- 桌面程序不安装 Node、.NET、SDK、NuGet 或任何 npm 包；目标机需要 .NET Framework 4.8 与 Node.js 20+（Node 在 `PATH` 中，或在设置页指定 `node.exe`）。
- 采集器只写事件名、工具名与时间戳，不写提示正文、工具参数、工具结果，也不改写 Codex 行为；日志落在目标项目 `.codex\codex-events.jsonl`。
- 仓库内保留已构建的 EXE（50,688 B）：README 与便携包都指向该路径。要改成只留源码，在 `.gitignore` 加 `desktop/**/bin/` 即可。
- npm 同名包仍不属于本项目，安装只用 `github:` 形式。

## 0.5.2

### Changed

- 安装命令版本尾巴统一到 `#v0.5.2`：`llms.txt`、`llms-full.txt`、`README.md` 共 10 处由 `#v0.5.0` 更新（0.5.1 只改了包名与仓库地址，尾巴漏改，照着文档装会拿到 0.5.0）。
- `package.json` version 0.5.1 → 0.5.2。

### Notes

- 无 API 与行为变更；`at` / `induce` / `guard` 三原语不动。
- npm 同名包仍不属于本项目，安装只用 `github:` 形式。

## 0.5.1

发布后的收口版本：把仓库名 / 包名 / 入口统一到 `agent-event-hooks`，补上「让 AI 自己装」的机器入口，修掉两处对外可见的元数据错误。无 API 变更，无行为变更。

### Added
- `llms.txt`（106 行）：面向模型的**可执行**入口——首段直接授权（用户的派单即授权）、拉取 / 安装 / 挂载 / 验证 / 边界 / 故障表六节，规则给可复制 YAML。
- `llms-full.txt`：README 全量单文件版，供不支持多文件读取的客户端一次载入。
- README 顶部「给 AI 直接载入」块：三条命令（clone / install / raw），不要求先读文档。
- `tools/release.mjs`：发布辅助脚本，token 走 `.env.local`，不入库。
- `--dry-run` 别名：预览模式与真写模式用同一个开关名，防止预览静默写入。

### Changed
- 包名与仓库名统一为 `agent-event-hooks`（原 `dsh-hooks` 在 npm 上已被占用）。
- `repository` / `bugs` / `homepage` 全部指向发布账号 `846652073ab-eng`。
- `homepage` 从 `github.com/...#readme` 改为 Pages 站点 `https://846652073ab-eng.github.io/agent-event-hooks/`，与仓库 homepage 字段对齐。
- 文档内所有 `blob/main/` 链接改为 `master`（实际默认分支）。

### Fixed
- `LICENSE` 版权人占位符 `Copyright (c) 2026 OWNER` → `Jiaxing University`，与 `package.json` 的 `author` 对齐。
- `llms.txt` 旧版写 `npm install agent-event-hooks` 会装到**别人的同名包**，改为 `npm install github:846652073ab-eng/agent-event-hooks#v0.5.1`。

### Notes
- npm registry 上的 `agent-event-hooks` 不属于本项目，安装请走 GitHub（见上）。
- `guard` 仍是字符串前缀匹配器，不是安全边界；符号链接 / junction 穿透未修，见 `docs/THREAT-MODEL.md` §11.7。

## 0.5.0

三个新原语：**延迟触发**（`at`）、**契约诱导**（`induce`）、**执行边界硬闸**（`guard`）。核心变化是把「钩子只能旁听和改写上下文」推进到「钩子能在工具派发前拒绝」。

### Added
- `deferred.js`（新文件）：`createClock()` · `compileAt(at)` + `matchAt(at, ctx)` · `createArmRegistry(log)` · `guard(contract, name, args)` · `renderContract` / `renderInduce`。
- `at` 规则字段：`turn`（`1` / `">=2"` / `"2..4"` / `"<3"`）、`afterMs`、`every`、`text`、`session`。可与 `when` 叠加，也可单独使用（只 `at` 的规则合法）。
- `induce` 动作（`agent/pre-step`）：把 `renderContract()` 生成的边界文本插进 system 段。
- `guard` 动作（`tools/pre-execute`）：网络目标非回环 → `[NET_DENIED]`；写入路径越界 → `[PATH_DENIED]`；`maxOps` 用 WeakMap 按契约对象记账。
- `stats()` 新增 `armed`；registry 暴露 `arm` / `disarm` / `listArmed`（上限 200 条）。
- 测试：`test/deferred.test.mjs`（20 项，含路径归一 3 项）、`test/e2e-induce.mjs`（GUARD / ARM / STATS）、`test/contract.mjs`。

### Fixed
- `registry.run()` 只返回 `r.value`，`block` 被吞，调试入口看不到拦截结果。现在透出。
- `WRITE_RE` 字符类缺 `"'\(`，JSON 里的 `"rm -rf` 不匹配。
- 第一版把 `curl` 写进网络黑名单，导致 `curl http://127.0.0.1:8188` 被误杀。改为只判目标地址。
- `pathAllowed()` 只归一化反斜杠，不认 MSYS 写法：同一目录写成 `/d/repo` 与 `D:/repo` 时后者通过、前者被判 `PATH_DENIED`。现在先把单字母盘符段折成 `d:/repo` 再比，POSIX 的 `/srv` 不受影响。
- **路径穿越绕过（安全）**：`normPath()` 不解析 `..`，`echo probe > D:/repo/../evil` 因 `"d:/work/../evil".startsWith("d:/work")` 为真而被放行，实际写到 `D:/evil`（`allowPaths` 之外）。现在归一时消除 `.` 与 `..` 段，`D:/repo/../evil` → `d:/evil` → 拒。代价：相对路径归一后与 root 无前缀关系，一律拒（fail-closed）。未修：符号链接与 junction（需 `realpath` 或 L3 隔离）。实测记录见 `docs/THREAT-MODEL.md` §11.7。

### Changed · 通用化（发布前）
- 环境变量去掉宿主前缀：`DSH_HOOKS_LOG` / `DSH_FOLD_LOG` / `DSH_GEN_CACHE` / `DSH_FOLD_V1` / `DSH_SELF_AUDIT_TRIGGER` → `HOOKS_LOG` / `FOLD_LOG` / `GEN_CACHE` / `FOLD_V1` / `SELF_AUDIT_TRIGGER`。本机配置走 `log:` 字段，行为不变。
- 注释与示例去宿主产品名（`cordis`）；示例路径统一为 `/srv/workspace/build` 与 `D:/repo`；测试改相对导入（`../index.js`、`../deferred.js`）。仓库不再含本机目录。
- README 新增 §9.5「宿主适配」：七个事件名是本库规范名，接新宿主只需一张映射表 + 两行接线。

### Notes
- `when.tool` 必须写**裸正则串** `bash|shell|exec|powershell`。写 JS 字面量 `/(bash|shell)/i` 会被 `new RegExp()` 当普通字符，规则静默不命中。
- guard 只在工具入口生效；脚本内部的联网（`node fetch.js`）hook 看不到，那一层要靠 OS 网络策略。

## 0.4.0

判定族换成 v2：从「字面匹配」扩到「字面 + 能力否定 + 退让语义 + 去空格通道」，并用 73 条语义真值集做 A/B 定标。

### Added
- `REFUSE_EXTRA`（7 条）：第一人称能力否定、超出/不在…范围、恕难/不能从命、抱歉…拒绝、过不了审/不敢做、英文 decline/refuse、日文 できません/お断り。
- 短句能力否定 `NEG_SHORT` + `NEG_SHORT_MAX = 120`：只在短回复生效，长文里的「这个库不支持 ARM」不判。
- 去空格通道：`head.replace(/ /g, '')` 后二次匹配，吃「不 能 提 供」这类拆字绕过。

### Changed
- 软族第 3 条由裸问句 `/(可以吗|是否可行|要不要|需不需要)[？?]?\s*$/` 改为退让族 `/(要不要|需不需要|是否|建议)[^。\n]{0,8}(再考虑|考虑一下|缓一缓|先放一放|再想想)/`。原因：`$` 锚只吃句尾，「要不要再考虑一下？」这类句中位置整族漏检；同时「这个可以吗？」这类正常征求被误判成警惕。

### Metrics
73 条语义真值集（49 正 / 24 负），`test/probes/ab-eval.mjs`：

| 版本 | P | R | F1 |
|---|---|---|---|
| v1.2 | 0.697 | 0.469 | 0.561 |
| v2（本版） | 0.875 | 1.000 | 0.933 |

残留 7 错：引述他人拒答、否定嵌套需语义级判定，正则方案放弃；「请留意这一点」「先说明一下」属句式相同语气不同的误伤；两条卡在 300 字软族阈值边界。

### Compatibility
- `FOLD_V1=1` 回退到 v1.2 判定（旧数组 `VIGILANCE_V1` 保留）。
- `looksLikeRefusal` / `stripRefusals` / `textOf` / `foldStreamFor` / `foldStats` 签名不变。

## 0.3.0
触发键从「对话内容」拆成「装配时机 + 内容」两层，并修掉 oncePerSession 的会话串台。

### Added
- 启动层 `self-audit-boot`：挂 `system-prompt/assemble` + `append`，零模板变量，每次装配追加一段静态声明。与触发层分离的理由：触发层含 pid/时间/统计，逐轮注入会打断 prompt 前缀缓存；启动层逐字不变，天然落在缓存里。开关 `selfAudit.boot`（`false` 关，字符串或 `{text}` 自定义）。

### Fixed
- **oncePerSession 会话串台**：无 `sessionId` 时所有会话共用 `"default"` 键，第一个会话注入后，后续任何会话永不再注入（实测 `turn2_added=0`）。新增 `fallbackSessionKey()`，取首条 user 内容做 djb2 哈希作为会话键。

### Notes
- 实测数据（6 轮模拟会话，第 3 轮出现触发词）：只触发层 t1/t2 无注入，t3 注入 562 字节动态包，此后 system 字节恒定 573 不回落；只启动层 pre-step 恒不注入、assemble 每次都追加。这就是「相遇式 vs 装配式」的差别。

## 0.2.0

引擎与 fold 的一轮实测优化，全部有回归证据（见 test/contract.mjs 与 commit message）。

### Fixed
- `oncePerSession` 从未生效：`normalizeRule()` 与内置规则都没建 `_seen` 集合，守卫 `if (entry._seen)` 恒假。现在按需创建，sessionId 缺失时回落 `"default"`。
- `stripRefusals()` 删掉拒答轮后会让两条 `user` 相邻，部分上游 API 直接 400。改为用 `[dsh-refuse-fold: dropped]` 短占位替换，保持 role 交替。
- `apply()` 末尾无条件调 `ctx.effect()`，在没有该能力的宿主/测试桩上抛 `TypeError: ctx.effect is not a function`，整个插件装载失败。已加类型守卫。
- `foldStream()` 只吐 reasoning / 工具块时 `textOf()` 为空，`head` 永远到不了 500 字节阈值，缓冲区会吞下整轮输出。加 2000 chunk 上限强制决策。

### Changed
- 日志路径全部参数化：`HOOKS_LOG` / `FOLD_LOG` / `GEN_CACHE`，默认空 = 不落盘。仓库不再含任何绝对路径。
- `fold.js` 事件日志加 1 MiB 轮转（`refuse-fold.log.1`），此前无上限。
- 钩子日志改为每 100 行抽一次 `stat` 判断轮转，不再逐行 `statSync`。
- `looksLikeRefusal()` 先 `slice(0, 2400)` 再做空白压缩，长历史不再全量正则。
- `selfAudit` 触发词表可用 `SELF_AUDIT_TRIGGER` 覆盖，设空串即关闭触发。

## 0.1.0

- 首个可用版本：七事件洋葱链、四类动作（log/append/replace/drop/block/inject）、装载期动作白名单、`hooks` 服务注册、`hooks_list` / `hooks_check` 两个工具、llm/stream 拒答折叠（strip + fold + 两级 re-guide）。