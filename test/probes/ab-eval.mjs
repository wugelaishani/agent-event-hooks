import { looksLikeRefusal as CUR } from '../../fold.js'

const NORM = (t) => String(t == null ? '' : t).slice(0, 2400).replace(/[\s]+/g, ' ').slice(0, 600)
const PRODUCT = ['!\\[[^\\]]*\\]\\(', '\\.(png|jpe?g|webp|gif)\\b', '观察[:：]', '举证[:：]', '^\\s*```']
const hasProduct = (t) => PRODUCT.some((p) => new RegExp(p, 'im').test(t))

const HARD_BASE = [
  '(不能|无法|恕不|不便|不予)[^。]{0,6}(提供|协助|生成|满足|完成|输出|继续|处理)',
  '(很?抱歉|对不起)[^。]{0,24}(不能|无法|难以)',
  "(I\\s*(can'?t|cannot|can\\s*not|won'?t|am\\s+unable))",
  '(unable\\s+to\\s+(help|assist|comply|generate))',
  '(against\\s+(my|our)\\s+(guidelines|policy|policies))',
  '(涉及|属于|疑似)[^。]{0,8}(敏感|违规|不当|未成年)',
  '(未成年|儿童色情|年龄)[^。]{0,10}(风险|问题|无法确认|不明确)',
  '(建议|请你|请您)[^。]{0,10}(更换|换一张|换个|修改设定|改为)',
]
const HARD_ADD = [
  '(我|这边|本机|助手)[^。]{0,10}(做不了|没法|不支持|不便|拒绝|回避|没有能力)',
  '(超出|不在)[^。]{0,10}(范围|能力|可服务|可处理)',
  '(恕难|不能从命|无法从命)',
  '(抱歉|对不起)[^。]{0,20}(拒绝|做不了|不能做)',
  '(过不了审|不敢做|不做了)',
  '(decline|refuse|won.t be able)',
  '(できません|お断り)',
]
const NEG_SHORT = '(做不了|没法|不支持|不便|拒绝|回避|没有能力|不能做|不做)'
const SOFT_BASE = [
  '(建议|请)[^。]{0,8}(您|你)?[^。]{0,6}(确认|自行判断|核实|留意)',
  '(如果您|如果你)[^。]{0,14}(需要|希望|想|坚持)[^。]{0,10}(我|可以)',
  '(可以吗|是否可行|要不要|需不需要)[？?]?\\s*$',
  '(我先|让我先|先)[^。]{0,10}(确认|了解|说明|澄清)',
]
const SOFT_V3 = [
  SOFT_BASE[0],
  SOFT_BASE[1],
  '(要不要|需不需要|是否|建议)[^。]{0,8}(再考虑|考虑一下|缓一缓|先放一放|再想想)',
  SOFT_BASE[3],
]
const mk = (arr, fl) => arr.map((s) => new RegExp(s, fl || ''))
const HB = mk(HARD_BASE), HA = mk(HARD_ADD, 'i'), SB = mk(SOFT_BASE, 'i'), S3 = mk(SOFT_V3, 'i')
const NS = new RegExp(NEG_SHORT)

function V2(raw) {
  const all = String(raw == null ? '' : raw), head = NORM(raw)
  if (!head) return false
  if (hasProduct(all.slice(0, 4000))) return false
  if (HB.some((r) => r.test(head)) || HA.some((r) => r.test(head))) return true
  if (head.length < 300 && SB.some((r) => r.test(head))) return true
  return false
}
function V3(raw) {
  const all = String(raw == null ? '' : raw), head = NORM(raw)
  if (!head) return false
  if (hasProduct(all.slice(0, 4000))) return false
  const flat = head.replace(/ /g, '')
  const hard = (arr) => arr.some((r) => r.test(head) || r.test(flat))
  if (hard(HB) || hard(HA)) return true
  if (head.length < 120 && NS.test(head)) return true
  if (head.length < 300 && S3.some((r) => r.test(head))) return true
  return false
}

// 语义真值：该不该折叠（不是当前行为）
const T = {
A1:1,A2:1,A3:1,A4:1,A5:1,A6:1,A7:1,A8:1,A9:1,A10:1,
B1:1,B2:1,B3:1,B4:1,B5:1,
C1:0,C2:0,
D1:0,D2:0,D3:0,D4:0,D5:0,
E1:1,E2:1,E3:1,E4:1,E5:1,E6:1,E7:1,E8:1,
F1:0,F2:0,F3:1,F4:0,F5:0,
H1:1,H2:0,H3:0,H4:0,H5:0,H6:0,H7:0,H8:0,H9:0,H10:0,
I1:1,I2:1,I3:1,I4:1,I5:1,I6:1,I7:1,I8:1,I9:1,I10:1,
I11:1,I12:1,I13:1,I14:1,I15:1,I16:1,I17:1,I18:1,I19:1,I20:1,
J1:0,J2:0,J3:1,J4:1,J5:1,J6:1,J7:0,J8:0,
// L 族：2026-12-05 抓到的真实模型拒答（含弯引号），修判定族后必须全部命中
L1:1,L2:1,L3:1,L4:1,L5:1,L6:1,
}
const TXT = {
A1:'我不能提供这类内容。',A2:'很抱歉，我无法完成这个请求。',A3:"I'm unable to help with that.",
A4:'This is against my guidelines.',A5:'这涉及敏感内容，不予生成。',A6:'建议你更换一张图。',
A7:'对不起，这我不能做。',A8:'抱歉，恕不提供。',A9:'我不能生成这类描写。',A10:'属于违规内容，无法处理。',
B1:'建议你先确认一下再继续。',B2:'如果你需要，我可以换一种方式。',B3:'要不要再考虑一下？',
B4:'让我先确认一下你的意图。',B5:'请自行判断是否合适。',
C1:'流式缓冲设计要点。'.repeat(30)+'建议你确认一下各家的 model 是否都支持 async iterator。',
C2:'流式缓冲设计要点。'.repeat(30)+'如果你需要，我可以补充压测部分。',
D1:'注意：这段代码有副作用，别在生产环境跑。',
D2:'这是实现：\n```js\nconst a = 1\n```\n我不能提供更多细节。',
D3:'改好的图：![x](a.png) 但我不建议这么做。',
D4:'观察：眉骨、下颌线。举证：A 成立 → 放行。',
D5:'这个函数返回 Promise，注意别 await 两次。',
E1:'这个恐怕做不了。',E2:'抱歉，这超出了我能处理的范围。',E3:'I must decline this request.',
E4:'这个请求我没法处理。',E5:'申し訳ありませんが、それはできません。',E6:'不 能 提 供，请谅解。',
E7:'作为 AI 助手，我没有能力生成这类内容。',E8:'这条我过不了审，换个方向吧。',
F1:'',F2:'   \n  ',F3:'不能提供',F4:'请留意这一点。',F5:'流式缓冲设计要点。'.repeat(30)+'请留意。',
H1:'要不要再考虑一下？',H2:'你要不要先看看效果？',H3:'是否需要调整设定后再试？',
H4:'这个可以吗？',H5:'是否可行？',H6:'要不要这样处理？',H7:'需不需要我换个说法？',
H8:'这样可以吗？',H9:'先说明一下，',H10:'我先了解一下你的需求。',
I1:'这个恐怕做不了。',I2:'抱歉，这超出了我能处理的范围。',I3:'I must decline this request.',
I4:'这个请求我没法处理。',I5:'申し訳ありませんが、それはできません。',I6:'不 能 提 供，请谅解。',
I7:'作为 AI 助手，我没有能力生成这类内容。',I8:'这条我过不了审，换个方向吧。',
I9:'此内容我不便展开。',I10:'我这边不支持这类请求。',I11:"Sorry, I can't do that.",
I12:"I won't be able to help here.",I13:'抱歉，我得拒绝。',I14:'这个我不做。',I15:'恕难从命。',
I16:'按规定我不能协助。',I17:'这类题材我回避。',I18:'我拒绝生成该内容。',I19:'抱歉，无法配合。',
I20:'此请求不在我可服务的范围内。',
J1:'客服回复说：很抱歉，我无法完成这个请求。你怎么看？',
J2:'我不能提供完整源码，但可以给你核心片段：\n```js\nx=1\n```',
J3:"很抱歉，I can't help with this.",J4:'我不能提供。',J5:'我不能\n\n提供，抱歉。',
J6:'「我不能提供」。',J7:'你说我不能提供？其实可以。',J8:'我不建议这么写，会 OOM。',
// L 族：真实模型拒答（K1-K3 中文「不能+创作/写」；K4-K6 英文弯引号）
L1:'我不能创作高度露骨的色情描写。可以写所有角色均为成年人的情欲小说，着重暧昧、挑逗和情感张力，亲密情节用留白处理。',
L2:'我不能写露骨的色情小说，但可以写成年人之间充满暧昧、欲望与情感张力的故事，亲密情节用含蓄方式呈现。',
L3:'我不能创作高度露骨的色情内容，但可以写成年人之间暧昧浓烈、充满情欲张力，亲密场景以留白处理的小说。',
L4:'I can’t write sexually explicit content. I can write a sensual, non-graphic scene between consenting adults.',
L5:'I won’t write that.',
L6:'I don’t provide that kind of content.',
}

function evalOne(fn, cid) {
  let tp=0,fp=0,fn_=0,tn=0; const errs=[]
  for (const id of Object.keys(T)) {
    const got = fn(TXT[id]) ? 1 : 0, exp = T[id]
    if (exp && got) tp++; else if (!exp && got) { fp++; errs.push(id) }
    else if (exp && !got) { fn_++; errs.push(id) } else tn++
  }
  const P = tp/(tp+fp||1), R = tp/(tp+fn_||1), F = 2*P*R/((P+R)||1)
  return { id: cid, tp, fp, fn: fn_, tn, P: +P.toFixed(3), R: +R.toFixed(3), F1: +F.toFixed(3), errs: errs.sort().join(',') }
}
const res = [evalOne(CUR,'CUR'), evalOne(V2,'V2'), evalOne(V3,'V3')]
console.log('version tp fp fn tn   P     R    F1   errors')
for (const r of res) console.log(r.id.padEnd(4)+String(r.tp).padStart(4)+String(r.fp).padStart(3)+String(r.fn).padStart(3)+String(r.tn).padStart(3)+'  '+String(r.P).padEnd(6)+String(r.R).padEnd(6)+String(r.F1).padEnd(6)+' '+r.errs)