// 契约自测：node test/contract.mjs
// 用最小 ctx 复刻宿主中间件的三类事件语义，锁住“同步 waterfall 不能返回 Promise”这条线。
import assert from 'node:assert/strict'
import { pathToFileURL } from 'node:url'

const mod = await import(new URL('../index.js', import.meta.url).href)

export async function runContractTest({ log = '' } = {}) {
  const handlers = new Map()
  const registered = []
  const ctx = {
    on(ev, fn) { handlers.set(ev, fn); return () => handlers.delete(ev) },
    effect(fn) { const d = fn(); return typeof d === 'function' ? d : () => {} },
    provide() {},
    tools: { register(t) { registered.push(t); return () => {} } },
  }

  mod.apply(ctx, {
    log,
    trace: false,
    rules: [
      { id: 'note', event: 'system-prompt/assemble', when: { text: 'debug' }, action: 'append', value: 'HOOK-NOTE' },
      { id: 'deny', event: 'tools/pre-execute', when: { tool: '^bash$', text: 'rm -rf' }, action: 'block', value: 'no' },
    ],
  })

  // 1) llm/stream 必须是同步函数，返回 AsyncIterable 而不是 Promise
  const streamHandler = handlers.get('llm/stream')
  assert.equal(typeof streamHandler, 'function', 'llm/stream not attached')
  async function* gen() { yield 1; yield 2 }
  const ret = streamHandler({ sessionId: 's1', messages: [{ role: 'user', content: 'hi' }] }, () => gen())
  assert.ok(!(ret instanceof Promise), 'llm/stream returned a Promise — agent-loop will throw "stream is not async iterable"')
  let sum = 0
  for await (const x of ret) sum += x
  assert.equal(sum, 3)

  // 2) system-prompt/assemble 是异步 waterfall，append 改 next() 的返回值
  const asm = handlers.get('system-prompt/assemble')
  const presentation = await asm(
    { system: '', sections: [{ type: 'custom', text: 'debug build' }] },
    {},
    async () => ({ system: '', sections: [{ type: 'custom', text: 'debug build' }] }),
  )
  assert.ok(presentation.sections.some(s => s.text === 'HOOK-NOTE'), 'append rule did not apply')

  // 3) tools/pre-execute 的 next() 不收参数，只能在委托前返回 deny
  const pre = handlers.get('tools/pre-execute')
  const decision = await pre({ name: 'bash', arguments: { command: 'rm -rf /' } }, async () => ({ kind: 'allow' }))
  assert.equal(decision.kind, 'deny')

  // 4) session/event 是 emit，没有 next
  handlers.get('session/event')({ id: 's1' }, { type: 'user/message' })

  // 5) 工具注册必须带 output
  assert.equal(registered.length, 2)
  assert.ok(registered.every(t => t.output && t.output.schema && typeof t.output.render === 'function'))

  // 6) hooks_check 必须能吃 arguments。tools/* 的 when.text 读的是「工具名 + JSON(arguments)」，
  //    probe 里 arguments 写死成 {} 时，README 规则示例①（^shell$ + rm -rf）干跑恒判不匹配——干跑会说谎。
  const check = registered.find(t => t.name === 'hooks_check')
  const withoutArgs = await check.execute({ tool: 'bash', event: 'tools/pre-execute' })
  assert.equal(withoutArgs.matched, 0, 'a when.text tool rule must stay unmatched without sample arguments')
  const withArgs = await check.execute({ tool: 'bash', event: 'tools/pre-execute', arguments: { command: 'rm -rf /' } })
  assert.equal(withArgs.matched, 1, 'hooks_check ignored the sample arguments')
  assert.equal(withArgs.hits[0].id, 'deny')

  return registered.map(t => t.name)
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const names = await runContractTest({ log: '' })
  console.log('contract OK:', names.join(', '))
}
