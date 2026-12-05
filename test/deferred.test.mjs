import { createClock, compileAt, matchAt, createArmRegistry, guard, renderInduce, pathAllowed, normPath, netAllowed, hostOf } from '../deferred.js'

const ok = (name, got, want) => console.log((String(got) === String(want) ? 'PASS ' : 'FAIL ') + name + ' got=' + got + ' want=' + want)

// —— 路径归一 ——
ok('MSYS /d/work 与 D:/work 等价', pathAllowed('/d/work/x', ['D:/work']), true)
ok('POSIX /srv 不被折成盘符', pathAllowed('/srv/workspace/build/a', ['/srv/workspace/build']), true)
ok('越界仍拒', pathAllowed('/srv/elsewhere/b', ['/srv/workspace/build']), false)

// —— 时钟 ——
const clock = createClock()
const SK = 'sess-A'
clock.bump(SK); console.log('T1 turn=' + clock.turn(SK))
clock.bump(SK); clock.bump(SK)
ok('turn 三轮回填', clock.turn(SK), 3)
ok('since 为数字（同毫秒内可为 0）', typeof clock.since(SK), 'number')
ok('normPath 折 ..', normPath('D:/work/../evil'), 'd:/evil')
ok('normPath 折中间 ..', normPath('/d/work/a/../b'), 'd:/work/b')
ok('pathAllowed 拒 .. 穿越', pathAllowed('D:/work/../evil', ['D:/work']), false)
ok('pathAllowed 放行内部 ..', pathAllowed('D:/work/sub/../ok', ['D:/work']), true)

// —— at 条件 ——
ok('at.turn=1 在 t1', matchAt(compileAt({ turn: 1 }), { turn: 1, since: 0, text: '' }), true)
ok('at.turn=1 在 t2', matchAt(compileAt({ turn: 1 }), { turn: 2, since: 0, text: '' }), false)
ok('at.turn>=2 在 t1', matchAt(compileAt({ turn: '>=2' }), { turn: 1, since: 0, text: '' }), false)
ok('at.turn>=2 在 t3', matchAt(compileAt({ turn: '>=2' }), { turn: 3, since: 0, text: '' }), true)
ok('at.turn 2..4 在 t5', matchAt(compileAt({ turn: '2..4' }), { turn: 5, since: 0, text: '' }), false)
ok('at.every=2 在 t2', matchAt(compileAt({ every: 2 }), { turn: 2, since: 0, text: '' }), true)
ok('at.every=2 在 t3', matchAt(compileAt({ every: 2 }), { turn: 3, since: 0, text: '' }), false)

// —— 能力2：未来输入执行 ——
console.log('--- 未来输入执行 ---')
const arms = createArmRegistry((l) => console.log('  [arm] ' + l))
const idLate = arms.arm({ id: 'when-user-asks', at: { text: '写一段' }, action: 'induce', value: '已登记：本条命中后按沙箱契约执行。', once: false })
const idTurn3 = arms.arm({ id: 'third-turn', at: { turn: 3 }, action: 'induce', value: '第三轮补一段。' })
const turnsText = ['你好，先聊两句。', '再补一条规范。', '现在：写一段场景。', '继续写']
for (let i = 0; i < turnsText.length; i++) {
  const ctx = { turn: i + 1, since: clock.since(SK), text: turnsText[i], session: SK }
  const hit = arms.fire('agent/pre-step', ctx)
  console.log('t' + (i + 1) + ' fired=' + JSON.stringify(hit.map((h) => h.id)))
}
ok('idLate 未出队(once=false)', arms.list().find((x) => x.id === idLate).active, true)
ok('idTurn3 已出队', arms.list().find((x) => x.id === idTurn3).active, false)

// —— 能力1：沙箱诱导 ——
// —— 域名白名单（denyNet 生效时仍可放行的固定出口）——
console.log('--- allowNet ---')
const netC = { denyNet: true, allowNet: ['github.com', 'registry.npmjs.org'] }
ok('子域放行 api.github.com', guard(netC, 'bash', { command: 'git push https://github.com/u/r.git' }).ok, true)
ok('registry 放行', guard(netC, 'bash', { command: 'npm publish --registry=https://registry.npmjs.org' }).ok, true)
ok('相似域名仍拒', guard(netC, 'bash', { command: 'curl https://evilgithub.com/x' }).ok, false)
ok('白名单外仍拒', guard(netC, 'bash', { command: 'curl https://example.com/x' }).ok, false)
ok('netAllowed 后缀边界', netAllowed('https://notgithub.com/a', ['github.com']), false)
ok('hostOf 取主机', hostOf('https://api.github.com:443/x'), 'api.github.com')

console.log('--- 沙箱契约 ---')
const contract = { allowPaths: ['/srv/workspace/build'], denyNet: true, maxOps: 3 }
const cases = [
  ['bash', { command: 'curl https://example.com/x' }, false, 'NET_DENIED'],
  ['bash', { command: 'curl http://127.0.0.1:8188/system_stats' }, true, ''],
  ['bash', { command: 'echo hi > /srv/workspace/build/a.txt' }, true, ''],
  ['bash', { command: 'rm -rf /srv/elsewhere/b' }, false, 'PATH_DENIED'],
  ['bash', { command: 'ls /srv/workspace/build' }, true, ''],
]
for (const [n, a, wantOk, wantCode] of cases) {
  const g = guard(contract, n, a)
  ok('guard ' + JSON.stringify(a.command).slice(0, 40), g.ok, wantOk)
  if (!g.ok) console.log('     code=' + g.code + ' reason=' + g.reason)
}
for (let i = 0; i < 4; i++) { const g = guard(contract, 'bash', { command: 'ls /srv/workspace/build' }); if (i === 2) ok('第4次操作被 maxOps 拦', g.ok, false) }

// —— 写类动词识别回归（2026-12-05 修：`>` 后挂 \b 导致重定向写整类漏检）——
console.log('--- 重定向写 / 大小写 / PowerShell ---')
const wc = { allowPaths: ['/srv/workspace'], denyNet: true }
const writeCases = [
  ['echo hi > /srv/elsewhere/a.txt', false],
  ['echo hi >> /srv/elsewhere/a.txt', false],
  ['echo x >/srv/elsewhere/b.txt', false],
  ['echo x 1>/srv/elsewhere/c.txt', false],
  ['RM -rf /srv/elsewhere', false],
  ['Set-Content -Path C:\\outside\\x.txt -Value y', false],
  ['Out-File /srv/elsewhere/z.txt', false],
  ['echo hi > /srv/workspace/ok.txt', true],
  ['echo x >>/srv/workspace/log.txt', true],
  ['git commit -m "rm rmdir del"', true],
  ['cat /etc/hostname', true],
]
for (const [cmd, wantOk] of writeCases) {
  const g = guard(wc, 'bash', { command: cmd })
  ok('write ' + cmd.slice(0, 42), g.ok, wantOk)
}

// —— 诱导块渲染 ——
console.log('--- 渲染 ---')
console.log(renderInduce('按上一条继续展开。', contract))
