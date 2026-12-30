import fs from 'node:fs'
import path from 'node:path'
import os from 'node:os'
import {pathToFileURL} from 'node:url'
const home=process.env.CODEX_HOME||path.join(os.homedir(),'.codex')
function* lines(file){
 for(const line of fs.readFileSync(file,'utf8').split('\n')){
  if(!line)continue
  try{yield JSON.parse(line)}catch{}
 }
}
function find(title){
 const index=new Map()
 for(const e of lines(path.join(home,'session_index.jsonl')))index.set(e.id,e.thread_name?.trim())
 const ids=[...index].filter(([id,name])=>name && name===title.trim()).map(([id])=>id)
 if(ids.length!==1)return
 function search(dir){
  if(!fs.existsSync(dir))return
  for(const e of fs.readdirSync(dir,{withFileTypes:true}).reverse()){
   const file=path.join(dir,e.name)
   if(e.isFile()&&e.name.endsWith(ids[0]+'.jsonl'))return file
   if(e.isDirectory()){const match=search(file);if(match)return match}
  }
 }
 return search(path.join(home,'sessions'))||search(path.join(home,'archived_sessions'))
}
export function stats(events){
 const turns=new Set(), seen=new Set(), intervals=[], latencies=[]
 let start=0,steps=0,total={},last={},windowSize=0,model='',duration=0,speed=null,sampled=0,elapsed=0
 let current='',id='',lastTotal=-1,firstStep=true,modern=false
 function count(u,t,ts){
  if(!u||!t)return
  steps++;last=u;total=t;lastTotal=t.total_tokens
  const ms=ts-start
  if(start && ms>0 && u.output_tokens>0){
   speed=u.output_tokens*1000/ms
   duration+=ms;sampled+=u.output_tokens;elapsed=ms
  }else speed=null
  start=ts;firstStep=false
 }
 for(const {type,payload:p,timestamp} of events){
  if(!p)continue
  const ts=Date.parse(timestamp)
  if(type==='session_meta'){id=p.id;windowSize=p.context_window||0}
  if(type==='turn_context'){model=p.model||model;continue}
  if(type==='token_usage_record'){
   if((id&&p.thread_id&&p.thread_id!==id)||seen.has(p.response_id||p.thread_token_usage?.total_tokens))continue
   seen.add(p.response_id||p.thread_token_usage?.total_tokens)
   modern=true;model=p.model||model
   if(p.turn_id)turns.add(p.turn_id)
   count(p.usage,p.thread_token_usage,ts);continue
  }
  if(type==='response_item' && /_call_output$/.test(p.type)){start=ts;continue}
  if(type!=='event_msg')continue
  if(p.type==='task_started'){
   current=p.turn_id||timestamp;turns.add(current);start=ts;firstStep=true
   windowSize=p.model_context_window||windowSize
  }
  if(p.type==='task_complete'&&Number.isFinite(p.time_to_first_token_ms))latencies.push(p.time_to_first_token_ms)
  if(p.type==='item_completed' && /CommandExecution|ToolCall|WebSearch|FileChange|ImageGeneration/.test(p.item?.type)){
   if(p.completed_at_ms>p.started_at_ms)intervals.push([p.started_at_ms,p.completed_at_ms])
  }
  if(p.type==='token_count'&&p.info){
   windowSize=p.info.model_context_window||windowSize
   if(!modern && p.info.total_token_usage?.total_tokens>lastTotal){
    count(p.info.last_token_usage,p.info.total_token_usage,ts)
   }
  }
 }
 let end=0,tools=0
 for(const [a,b] of intervals.sort((a,b)=>a[0]-b[0])){tools+=Math.max(0,b-Math.max(a,end));end=Math.max(end,b)}
 const num=n=>n==null?'—':n.toLocaleString('en-US')
 const short=n=>n==null?'—':n>=1e6?(n/1e6).toFixed(2)+'M':n>=1e3?(n/1e3).toFixed(1)+'K':num(n)
 const sec=n=>n==null?'—':n>=60000?Math.floor(n/60000)+' 分 '+Math.floor(n%60000/1000)+' 秒':(n/1000).toFixed(2)+' 秒'
 const pct=(n,d)=>d&&n!=null?(n*100/d).toFixed(1)+'%':'—'
 const tps=n=>n==null?'—':Math.round(n)+' tok/s'
 const input=total.input_tokens,cached=total.cached_input_tokens,used=last.total_tokens
 const hit=pct(cached,input),ctx=pct(used,windowSize)
 return {id,labels:[turns.size+' 轮 '+steps+' 步  ·  '+tps(speed),short(total.total_tokens)+' tok  ·  缓存 '+hit,'上下文 '+ctx],
 cards:[
 ['会话统计',turns.size+' 轮 '+steps+' 步','最近一步速度（估）',tps(speed),'最近一步输出',num(last.output_tokens)+' tok','最近一步耗时',speed?sec(elapsed):'—','会话平均速度（估）',tps(duration?sampled*1000/duration:null),'模型用时（估）',sec(duration),'工具用时（去重）',sec(tools),'平均首 Token 延迟',sec(latencies.length?latencies.reduce((a,b)=>a+b)/latencies.length:null),'每次模型响应计一步，速度含首字等待时间。'],
 ['Token 用量',num(total.total_tokens)+' tok','缓存命中率',hit,'输入合计',num(input),'未缓存输入',num(input!=null&&cached!=null?input-cached:null),'缓存读取',num(cached),'输出',num(total.output_tokens),'其中推理',num(total.reasoning_output_tokens),'当前会话累计值，缓存和推理不重复计入。'],
 ['上下文占用（估）',ctx,'模型',model||'—','上下文窗口',num(windowSize||null),'最近输入',num(last.input_tokens),'最近输出',num(last.output_tokens),'已用',num(used),'剩余',num(windowSize&&used!=null?Math.max(0,windowSize-used):null),'按最近一次请求的输入与输出估算。']
 ]}
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
 const file=find(fs.readFileSync(0,'utf8').replace(/^\uFEFF/,''))
 if(file)console.log(JSON.stringify(stats(lines(file))))
}