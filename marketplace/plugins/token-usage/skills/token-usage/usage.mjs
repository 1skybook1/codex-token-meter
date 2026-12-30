import { createReadStream } from 'node:fs'
import { readdir } from 'node:fs/promises'
import { createInterface } from 'node:readline'
import { homedir } from 'node:os'
import { join } from 'node:path'

const home = process.env.CODEX_HOME || join(homedir(), '.codex')
const warnings = []
const fields = {input:'input_tokens', cached:'cached_input_tokens', output:'output_tokens',
  reasoning:'reasoning_output_tokens', total:'total_tokens'}
const keys = Object.keys(fields)
const zero = () => Object.fromEntries(keys.map(k => [k,0]))
function add(to, from) {
  for (const k of keys) to[k] += from[k]
  return to
}
function day(d) {
  return [d.getFullYear(), d.getMonth()+1, d.getDate()].map(x=>String(x).padStart(2,'0')).join('-')
}
const now = new Date(), today = day(now)
const start = new Date(now)
start.setDate(start.getDate()-6)
const week = day(start)
const events = new Map()
let files = 0, invalid = 0
async function read(file) {
  let id = file, model = '未知', forkTime = 0
  const lines = createInterface({input:createReadStream(file,{encoding:'utf8'}),crlfDelay:Infinity})
  for await (const line of lines) {
    if (!/session_meta|turn_context|token_count/.test(line)) continue
    let e
    try { e = JSON.parse(line) } catch { invalid++; continue }
    const p = e?.payload
    if (!p) continue
    if (e.type === 'session_meta' && id === file) {
      id = p.id || file
      if (p.forked_from_id) forkTime = Date.parse(p.timestamp || e.timestamp)
    }
    if (e.type === 'turn_context') model = p.model || '未知'
    if (e.type !== 'event_msg' || p.type !== 'token_count') continue
    const u = p.info?.total_token_usage
    if (!u) continue
    const time = Date.parse(e.timestamp)
    const counts = zero()
    for (const k of keys) counts[k] = u[fields[k]] ?? 0
    if (!Number.isFinite(time) || !Number.isSafeInteger(u.total_tokens) ||
        keys.some(k=>!Number.isSafeInteger(counts[k]) || counts[k]<0)) { invalid++; continue }
    if (!events.has(id)) events.set(id,[])
    events.get(id).push({time, model, counts, inherited:time<forkTime})
  }
}
async function scan(dir,optional=false) {
  let entries
  try { entries = await readdir(dir,{withFileTypes:true}) }
  catch(e) {
    if (!optional || e.code !== 'ENOENT') warnings.push(dir+' '+e.code)
    return
  }
  for (const item of entries) {
    const file = join(dir,item.name)
    if (item.isDirectory()) await scan(file)
    else if (item.isFile() && item.name.endsWith('.jsonl')) {
      files++
      try { await read(file) } catch(e) { warnings.push(file+' '+e.code) }
    }
  }
}
await scan(join(home,'sessions'),true)
await scan(join(home,'archived_sessions'),true)
if (invalid) warnings.push('跳过异常记录 '+invalid+' 条')
if (!events.size) warnings.push('未找到累计用量记录，请检查 CODEX_HOME 和本机会话日志。')
const days = {}, models = new Map()
let resets = 0
for (const list of events.values()) {
  let prev = zero()
  const seen = new Set()
  for (const {time, model, counts, inherited} of list.sort((a,b)=>a.time-b.time)) {
    const fingerprint = time + "/" + counts.total
    if (seen.has(fingerprint)) continue
    seen.add(fingerprint)
    if (counts.total === prev.total) continue
    if (counts.total < prev.total) { resets++; prev = zero() }
    const delta = zero()
    for (const k of keys) delta[k] = Math.max(0,counts[k]-prev[k])
    prev = counts
    if (inherited) continue
    const date = day(new Date(time)), key = date+'|'+model
    add(days[date] ??= zero(),delta)
    if (!models.has(key)) models.set(key,{date,model,...zero()})
    add(models.get(key),delta)
  }
}
if (resets) warnings.push('累计用量回退 '+resets+' 次，按重新计数估算。')
const sum = (from='') => Object.keys(days).filter(d=>d>=from && d<=today).reduce((s,d)=>add(s,days[d]),zero())
const summary = {today:sum(today),week:sum(week),month:sum(today.slice(0,7)),all:sum()}
const rows = [...models.values()].sort((a,b)=>b.date.localeCompare(a.date)||b.total-a.total)
if (process.argv.includes('--json')) {
  console.log(JSON.stringify({today,weekStart:week,files,sessions:events.size,warnings,summary,days,models:rows}))
} else {
  const fmt = n=>n.toLocaleString('en-US')
  const rate = x=>x.input?(100*x.cached/x.input).toFixed(1)+'%':'—'
  console.log('\n  Codex Token 用量    '+today+'    本机 '+events.size+' 个会话\n')
  function print(label,x) {
    console.log('  '+label+'  '+[fmt(x.total),fmt(x.input),fmt(x.cached),fmt(x.output),fmt(x.reasoning),rate(x)].map((s,i)=>s.padStart(i===5?8:13)).join(' '))
  }
  console.log('  日期 / 范围          总计          输入      缓存输入          输出          推理    命中率')
  print('今天      ',summary.today)
  print('近七天    ',summary.week)
  print('本月      ',summary.month)
  print('全部      ',summary.all)
  console.log('\n  最近 14 个活跃日')
  for (const d of Object.keys(days).sort().reverse().slice(0,14)) print(d,days[d])
  const byModel = new Map()
  for (const r of rows) if (r.date>=week && r.date<=today)
    byModel.set(r.model,add(byModel.get(r.model)||zero(),r))
  console.log('\n  近七天按模型统计')
  for (const [model,x] of byModel) console.log('  '+model.replace(/[\x00-\x1f]/g,'')+'    '+fmt(x.total)+' tokens')
  console.log('\n  缓存计入输入，推理计入输出。仅统计本地日志，不代表账单。')
  for (const warning of warnings) console.error('  提示：'+warning)
}