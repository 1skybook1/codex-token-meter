import {createReadStream,readFileSync} from 'node:fs'
import {readdir} from 'node:fs/promises'
import {createInterface} from 'node:readline'
import {homedir} from 'node:os'
import {join} from 'node:path'
import {pathToFileURL} from 'node:url'

const home=process.env.CODEX_HOME || join(homedir(),'.codex')
const keys=['input','cached','output','reasoning','total']
const valid=n=>Number.isSafeInteger(n)&&n>=0
const number=(...args)=>args.find(valid)??null
const positive=(...args)=>args.find(n=>valid(n)&&n>0)??null
const clean=s=>typeof s==='string'?s.replace(/[\x00-\x1f\x7f]/g,'').trim().slice(0,160):''
const idOf=p=>clean(p?.model?.id)||clean(p?.model)||clean(p?.model_id)||clean(p?.modelVersion)
const windowOf=p=>positive(p?.model_context_window,p?.context_window,p?.context_window_size,p?.context_length,p?.contextWindow)
const hasData=u=>keys.some(k=>valid(u?.[k]))
const same=(a,b)=>a&&b&&a.toLowerCase()===b.toLowerCase()
const sum=(a,b)=>valid(a)&&valid(b)?a+b:null
const missing=()=>({input:null,cached:null,output:null,reasoning:null,total:null})

// Canonical fields include cache reads in input and reasoning in output.
export function normalize(raw){
 const u=raw?.usageMetadata??raw?.usage_metadata??raw??{}
 const cached=number(u.cached_input_tokens,u.input_tokens_details?.cached_tokens,
  u.prompt_tokens_details?.cached_tokens,u.prompt_cache_hit_tokens,u.cache_read_input_tokens,
  u.cachedContentTokenCount,u.cached_content_token_count)
 const reasoning=number(u.reasoning_output_tokens,u.output_tokens_details?.reasoning_tokens,
  u.completion_tokens_details?.reasoning_tokens,u.reasoning_tokens,u.thoughtsTokenCount,u.thoughts_token_count)
 let input=number(u.input_tokens,u.prompt_tokens,u.promptTokenCount,u.prompt_token_count)
 let output=number(u.output_tokens,u.completion_tokens,u.candidatesTokenCount,u.candidates_token_count)
 let total=number(u.total_tokens,u.totalTokenCount,u.total_token_count)
 const estimated=[]
 // Native Claude counters split cache reads and writes from uncached input.
 if(('cache_read_input_tokens' in Object(u)||'cache_creation_input_tokens' in Object(u))&&
    u.cached_input_tokens==null&&u.prompt_tokens==null&&valid(input)){
  const write=number(u.cache_creation_input_tokens)
  if(cached==null||write==null)estimated.push('input')
  input+=(cached??0)+(write??0)
 }
 if((u.candidatesTokenCount!=null||u.candidates_token_count!=null)&&u.output_tokens==null&&u.completion_tokens==null){
  input=sum(input,number(u.toolUsePromptTokenCount,u.tool_use_prompt_token_count)??0)
  output=sum(output,reasoning??0)
 }
 if(total==null){
  total=sum(input,output)
  if(estimated.length&&total!=null)estimated.push('total')
 }
 const result={input,cached,output,reasoning,total,estimated}
 if(input!=null&&cached>input)result.cached=null
 if(output!=null&&reasoning>output)result.reasoning=null
 return result
}

// Only read model settings, never interpret provider credentials or contact providers.
export function catalog(dir=home){
 const base={},profiles=new Map()
 let section=base,models=[]
 try{
  for(const line of readFileSync(join(dir,'config.toml'),'utf8').split(/\r?\n/)){
   if(/^\s*\[/.test(line)){
    const m=line.match(/^\s*\[profiles\.["']?([a-zA-Z0-9_-]+)["']?\]/)
    section=null
    if(m){section={};profiles.set(m[1],section)}
    continue
   }
   const m=section&&line.match(/^\s*(profile|model|model_provider|model_context_window)\s*=\s*(?:"([^"]+)"|'([^']+)'|([0-9_]+))\s*(?:#.*)?$/)
   if(m)section[m[1]]=m[4]?Number(m[4].replaceAll('_','')):clean(m[2]??m[3])
  }
 }catch{}
 try{
  const list=JSON.parse(readFileSync(join(dir,'models_cache.json'),'utf8')).models
  if(Array.isArray(list))models=list.filter(m=>m&&m.slug)
 }catch{}
 const selected={...base,...profiles.get(base.profile)}
 return {selected,models}
}
export function resolveWindow(model,provider,recorded,resources){
 if(positive(recorded))return {value:recorded,source:'日志',kind:'reported'}
 if(model){
  const config=resources?.selected
  if(same(model,config?.model)&&(!provider||!config.model_provider||same(provider,config.model_provider))&&windowOf(config))
   return {value:windowOf(config),source:'本机配置',kind:'estimated'}
  const matches=(resources?.models||[]).filter(m=>
   (same(model,m.slug)||same(model,m.display_name))&&(!provider||!m.model_provider||same(provider,m.model_provider)))
  if(matches.length===1&&windowOf(matches[0])){
   const m=matches[0],pct=m.effective_context_window_percent
   const value=Math.floor(windowOf(m)*(pct>0&&pct<=100?pct:100)/100)
   if(value>0)return {value,source:'模型目录',kind:'estimated'}
  }
 }
 return {value:null,source:'缺失',kind:'missing'}
}

function mergeField(a,b){
 for(const k of keys)if(a[k]==null&&b[k]!=null){
  a[k]=b[k]
  if(b.estimated?.includes(k))a.estimated.push(k)
 }
 return a
}
export function aggregate(rows){
 const result=missing(),partial=[],estimated=[]
 for(const k of keys){
  let count=0,value=0
  for(const u of rows){
   if(u[k]==null)continue
   value+=u[k];count++
   if(u.estimated?.includes(k)&&!estimated.includes(k))estimated.push(k)
  }
  if(count)result[k]=value
  if(count&&(count<rows.length||rows.some(u=>u.partial?.includes(k))))partial.push(k)
 }
 return {...result,partial,estimated}
}
export function prefix(u,k){
 return u[k]==null?'':u.partial?.includes(k)?'≥':u.estimated?.includes(k)?'≈':''
}
export function hitRate(u){
 return !u.input||u.cached==null||u.partial?.some(k=>k==='cached'||k==='input')?'—':
  (u.estimated?.some(k=>k==='cached'||k==='input')?'≈':'')+(100*u.cached/u.input).toFixed(1)+'%'
}

export class Session {
 constructor(){
  this.id='';this.model='';this.provider='';this.turn='';this.turns=new Set()
  this.window=null;this.pending=null;this.start=0;this.epoch=0;this.forkTime=0
  this.rows=[];this.latencies=[];this.intervals=[]
 }
 select(model,provider){
  if((model&&this.model&&!same(model,this.model))||(provider&&this.provider&&!same(provider,this.provider))){
   this.window=null;this.epoch++
   if(!model&&provider&&this.provider&&!same(provider,this.provider))this.model=''
  }
  if(model)this.model=model
  if(provider)this.provider=provider
 }
 feed(e){
  const p=e?.payload
  if(!p)return
  const time=Date.parse(e.timestamp)
  const type=e.type==='event_msg'||e.type==='response_item'&&['response.completed','response_completed','usage'].includes(p.type)?p.type:e.type
  if(type==='response_item'&&/_call_output$/.test(p.type)){this.start=time;return}
  if(type==='task_complete'&&valid(p.time_to_first_token_ms))this.latencies.push(p.time_to_first_token_ms)
  if(type==='item_completed'&&/CommandExecution|ToolCall|WebSearch|FileChange|ImageGeneration/.test(p.item?.type)
    &&valid(p.started_at_ms)&&valid(p.completed_at_ms)&&p.completed_at_ms>p.started_at_ms)
   this.intervals.push([p.started_at_ms,p.completed_at_ms])
  if(!['session_meta','thread_settings_applied','task_started','turn_context','token_usage_record','token_count',
   'raw_response_completed','response.completed','response_completed','usage'].includes(type))return
  if(type==='session_meta'){
   if(this.id)return
   this.id=p.id||p.thread_id||''
   if(p.forked_from_id)this.forkTime=Date.parse(p.timestamp||e.timestamp)
  }
  if(p.thread_id&&this.id&&p.thread_id!==this.id)return
  if(p.guardian||p.info?.guardian)return
  const obj=p.thread_settings??p.response??p
  const info=p.info||{}
  const model=idOf(obj)||idOf(p)||idOf(info)||idOf(p.usage_metadata)||idOf(p.usage)||idOf(p.token_usage)
  const provider=clean(obj.model_provider_id)||clean(obj.model_provider)||clean(p.model_provider)||clean(obj.provider)
  const size=windowOf(info)||windowOf(obj)||windowOf(p)||windowOf(p.usage_metadata)||windowOf(p.usage)||windowOf(obj.model)
  if(type==='task_started'){
   this.start=time;this.turn=p.turn_id||e.timestamp;this.turns.add(this.turn)
   this.pending=size
  }
  if(type==='thread_settings_applied')this.pending=null
  this.select(model,provider)
  if(size)this.window=size
  else if(this.pending&&model)this.window=this.pending
  if(type==='turn_context'&&size)this.pending=size
  if(['session_meta','thread_settings_applied','task_started','turn_context'].includes(type))return
  if(type==='token_count'&&!p.info&&!p.usage)return
  const cumulative=normalize(p.thread_token_usage||info.total_token_usage)
  const raw=info.last_token_usage??p.usage??p.token_usage??obj.usage??obj.usageMetadata??p.usage_metadata??(type==='usage'?p:null)
  const usage=normalize(raw)
  const used=number(info.context_tokens_used,info.context_window_used_tokens,obj.context_tokens_used,
   obj.context_window_used_tokens,p.usage?.context_tokens_used)
  if(!hasData(cumulative)&&!hasData(usage)&&used==null&&type!=='token_usage_record')return
  this.pending=null
  if(p.turn_id)this.turns.add(p.turn_id)
  const tier=type==='token_usage_record'?3:type==='token_count'?2:1
  const turn=p.turn_id||this.turn
  const response=p.response_id||p.response?.id||''
  this.rows.push({time,model:this.model,provider:this.provider,window:this.window,epoch:this.epoch,turn,response,
   usage,cumulative,used,tier,ms:time>this.start&&this.start?time-this.start:null,inherited:time<this.forkTime})
  if(tier===3||tier===1)this.start=time
 }
 finish(){
  // Prefer per-response records. Other formats commonly repeat the very same call.
  const grouped=new Map(),responses=new Map(),seen=new Set(),steps=[]
  const modernIds=new Set(this.rows.filter(r=>r.tier===3&&r.response).map(r=>r.response))
  const hasTurns=this.rows.some(r=>r.tier===3&&r.turn)
  for(const row of this.rows){
   const key=JSON.stringify([row.turn,row.epoch])
   if(!grouped.has(key))grouped.set(key,[[],[],[],[]])
   const bucket=grouped.get(key)[row.tier]
   if(row.response){
    const k=row.tier+'|'+row.response
    if(seen.has(k))continue
    seen.add(k)
    if(row.tier===1){responses.set(row.response,row);if(modernIds.has(row.response))continue}
   }
   if(row.tier===2&&row.cumulative.total!=null&&bucket.at(-1)?.cumulative.total===row.cumulative.total)continue
   bucket.push(row)
  }
  for(const [,raw,legacy,modern] of grouped.values()){
   const primary=modern.length?modern:legacy.length?legacy:raw
   for(const [idx,r] of primary.entries()){
    const secondary=r.response&&responses.get(r.response)
    if(secondary&&r!==secondary){
     mergeField(r.usage,secondary.usage)
     r.used??=secondary.used
    }
    if(modern.length){
     const alt=legacy.find(l=>l.cumulative.total!=null&&l.cumulative.total===r.cumulative.total)
       ?? (legacy.length===modern.length?legacy[idx]:null)
     if(alt){
      mergeField(r.usage,alt.usage)
      mergeField(r.cumulative,alt.cumulative)
      r.used??=alt.used
     }
    }
    steps.push(r)
   }
  }
  let prev=null,priorTime=null
  const result=[]
  for(const r of steps.sort((a,b)=>a.time-b.time)){
   const c=r.cumulative,delta=normalize(null)
   // A resumed thread may begin with a previous run's snapshot before its first turn.
   if(!r.turn&&r.tier===2&&hasTurns&&!prev&&c.total!=null&&r.usage.total!=null&&c.total>r.usage.total){
    prev=c;continue
   }
   if(r.tier===2&&c.total!=null&&prev?.total===c.total)continue
   const reset=c.total!=null&&prev?.total!=null&&c.total<prev.total
   for(const k of keys){
    if(c[k]!=null&&(!prev||reset||prev[k]!=null)){
     const diff=c[k]-(!prev||reset?0:prev[k])
     if(diff>=0)delta[k]=diff
    }
   }
   // A thread may start with inherited counters. Prefer actual single-response counts.
   const counts=mergeField({...r.usage,estimated:[...r.usage.estimated]},
    c.total!=null&&r.usage.total!=null&&delta.total!==r.usage.total?normalize(null):delta)
   if(counts.cached!=null&&counts.input!=null&&counts.cached>counts.input)counts.cached=null
   if(counts.reasoning!=null&&counts.output!=null&&counts.reasoning>counts.output)counts.reasoning=null
   if(reset)for(const k of keys)if(r.usage[k]==null&&counts[k]!=null)counts.estimated.push(k)
   if(counts.total===0&&r.tier===2&&!hasData(r.usage))continue
   const latest=hasData(r.usage)?counts:prev?counts:normalize(null)
   if(r.tier===2&&priorTime&&r.ms!=null)r.ms=Math.min(r.ms,r.time-priorTime)
   priorTime=r.time
   prev=Object.fromEntries(keys.map(k=>[k,c[k]??sum(prev?prev[k]:0,counts[k])]))
   if(!r.inherited)result.push({...r,counts,latest,reset})
  }
  return result
 }
}

function day(d) {
 return [d.getFullYear(),d.getMonth()+1,d.getDate()].map(x=>String(x).padStart(2,'0')).join('-')
}
async function report(){
 const warnings=[],sessions=new Map()
 const now=new Date(),today=day(now),start=new Date(now)
 start.setDate(start.getDate()-6)
 const week=day(start),resources=catalog()
 let files=0,invalid=0,resets=0
 async function read(file){
  const session=new Session()
  const lines=createInterface({input:createReadStream(file,{encoding:'utf8'}),crlfDelay:Infinity})
  for await(const line of lines){
   if(!/session_meta|turn_context|task_started|thread_settings_applied|token_count|token_usage_record|response.completed|usage/.test(line))continue
   let e
   try{e=JSON.parse(line)}catch{invalid++;continue}
   session.feed(e)
  }
  const id=session.id||file
  if(!sessions.has(id))sessions.set(id,new Map())
  const unique=sessions.get(id)
  for(const row of session.finish()){
   if(!Number.isFinite(row.time)){invalid++;continue}
   const key=row.response||JSON.stringify([row.time,row.cumulative.total,row.counts,row.turn,row.model])
   if(!unique.has(key))unique.set(key,row)
  }
  if(!unique.size)sessions.delete(id)
 }
 async function scan(dir,optional=false){
  let entries
  try{entries=await readdir(dir,{withFileTypes:true})}
  catch(e){if(!optional||e.code!=='ENOENT')warnings.push(dir+' '+e.code);return}
  for(const item of entries){
   const file=join(dir,item.name)
   if(item.isDirectory())await scan(file)
   else if(item.isFile()&&item.name.endsWith('.jsonl')){
    files++
    try{await read(file)}catch(e){warnings.push(file+' '+e.code)}
   }
  }
 }
 await scan(join(home,'sessions'),true)
 await scan(join(home,'archived_sessions'),true)
 if(invalid)warnings.push('跳过异常记录 '+invalid+' 条')
 if(!sessions.size)warnings.push('未找到用量记录，请检查 CODEX_HOME 和本机会话日志。')
 const groups=new Map(),daily=new Map()
 for(const rows of sessions.values())for(const r of rows.values()){
  if(r.reset)resets++
  const date=day(new Date(r.time)),model=r.model||'—',provider=r.provider||'—'
  const key=JSON.stringify([date,provider,model])
  if(!daily.has(date))daily.set(date,[])
  daily.get(date).push(r.counts)
  if(!groups.has(key))groups.set(key,{date,model,provider,values:[],last:-Infinity})
  const entry=groups.get(key)
  entry.values.push(r.counts)
  if(r.time>=entry.last){
   entry.last=r.time
   entry.window=resolveWindow(r.model,r.provider,r.window,resources)
  }
 }
 if(resets)warnings.push('发现 '+resets+' 次累计计数回退，缺少单次值时按重置估算。')
 const days=Object.fromEntries([...daily].map(([d,items])=>[d,aggregate(items)]))
 const rows=[...groups.values()].map(({values,last,...group})=>({...group,...aggregate(values)}))
   .sort((a,b)=>b.date.localeCompare(a.date)||b.total-a.total)
 const sum=(from='')=>aggregate(Object.entries(days).filter(([d])=>d>=from&&d<=today).map(([,v])=>v))
 const summary={today:sum(today),week:sum(week),month:sum(today.slice(0,7)),all:sum()}
 if(process.argv.includes('--json')){
  console.log(JSON.stringify({today,weekStart:week,files,sessions:sessions.size,warnings,summary,days,models:rows}))
  return
 }
 const fmt=(x,k)=>x[k]==null?'—':prefix(x,k)+x[k].toLocaleString('en-US')
 console.log('\n  Codex Token 用量    '+today+'    本机 '+sessions.size+' 个会话')
 console.log('  数值来自日志或精确计算    ≈ 估算    ≥ 部分记录    — 缺失或不适用\n')
 function print(label,x){
  console.log('  '+label+'  '+['total','input','cached','output','reasoning'].map(k=>fmt(x,k).padStart(13)).join(' ')+' '+hitRate(x).padStart(8))
 }
 console.log('  日期 / 范围          总计          输入      缓存输入          输出          推理    命中率')
 print('今天      ',summary.today)
 print('近七天    ',summary.week)
 print('本月      ',summary.month)
 print('全部      ',summary.all)
 console.log('\n  最近 14 个活跃日')
 for(const d of Object.keys(days).sort().reverse().slice(0,14))print(d,days[d])
 const byModel=new Map()
 for(const r of rows)if(r.date>=week&&r.date<=today){
  const key=JSON.stringify([r.provider,r.model])
  if(!byModel.has(key))byModel.set(key,[])
  byModel.get(key).push(r)
 }
 console.log('\n  近七天按服务商和模型统计 · 窗口取最近一次记录')
 for(const group of byModel.values()){
  const {model,provider,window:w}=group[0],x=aggregate(group)
  const size=w.value?(w.kind==='estimated'?'≈':'')+w.value.toLocaleString('en-US'):'—'
  console.log('  '+provider+' / '+model+'    '+fmt(x,'total')+' tok    缓存 '+hitRate(x)+'    窗口 '+size+'（'+w.source+'）')
 }
 console.log('\n  缓存计入输入，推理计入输出。仅统计本地日志，不代表账单。')
 for(const warning of warnings)console.error('  提示：'+warning)
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href)await report()
