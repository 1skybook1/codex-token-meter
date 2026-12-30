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
import {Session,aggregate,prefix,hitRate,resolveWindow,catalog} from './marketplace/plugins/token-usage/skills/token-usage/usage.mjs'

export function stats(events,resources={},toolbar=''){
 const s=new Session()
 for(const e of events)s.feed(e)
 const rows=s.finish(),total=aggregate(rows.map(r=>r.counts))
 const tail=rows.at(-1)
 const latest=tail?.epoch===s.epoch?tail:null,last=latest?.latest||{}
 const configured=resources.selected||{}
 const model=s.model||toolbar||(!s.provider||s.provider===configured.model_provider?configured.model:null)||''
 const provider=s.provider||(model&&model===configured.model?configured.model_provider:null)||''
 const w=resolveWindow(model,provider,s.window,resources)
 const measured=latest?.used
 const used=measured??last.total
 const usedEstimated=measured==null
 const rate=used!=null&&w.value?(usedEstimated||w.kind!=='reported'?'≈':'')+(used*100/w.value).toFixed(1)+'%':'—'
 const num=n=>n==null?'—':n.toLocaleString('en-US')
 const qty=(obj,k)=>prefix(obj,k)+num(obj[k])
 const short=n=>n==null?'—':n>=1e6?(n/1e6).toFixed(2)+'M':n>=1e3?(n/1e3).toFixed(1)+'K':num(n)
 const sec=(n,est=false)=>n==null?'—':(est?'≈':'')+(n>=60000?Math.floor(n/60000)+' 分 '+Math.floor(n%60000/1000)+' 秒':(n/1000).toFixed(2)+' 秒')
 const tps=(n,ms)=>n==null||!ms?'—':'≈'+Math.round(n*1000/ms)+' tok/s'
 const speed=tps(last.output,latest?.ms)
 const samples=rows.filter(r=>r.ms>0&&r.latest.output!=null)
 const duration=samples.reduce((n,r)=>n+r.ms,0)
 const sampled=samples.reduce((n,r)=>n+r.latest.output,0)
 let end=0,tools=0
 for(const [a,b] of s.intervals.sort((a,b)=>a[0]-b[0])){tools+=Math.max(0,b-Math.max(a,end));end=Math.max(end,b)}
 const {input,cached}=total
 const hit=hitRate(total)
 const miss=input!=null&&cached!=null&&!total.partial.some(k=>k==='input'||k==='cached')?
  (total.estimated.includes('input')?'≈':'')+num(input-cached):'—'
 const origin=model?(s.model?'': '≈')+model:'—'
 const turns=(s.turns.size||'—')+' 轮 '+(rows.length||'—')+' 步'
 const remaining=w.value&&used!=null?(usedEstimated||w.kind!=='reported'?'≈':'')+num(Math.max(0,w.value-used)):'—'
 return {id:s.id,model,provider,window:w,usage:total,
 labels:[turns+'  ·  '+speed,prefix(total,'total')+short(total.total)+' tok  ·  缓存 '+hit,'上下文 '+rate],
 cards:[
 ['会话统计',turns,'最近一步速度',speed,'最近一步输出',qty(last,'output')+(last.output==null?'':' tok'),'最近一步耗时',sec(latest?.ms,true),'会话平均速度',tps(sampled,duration),'模型用时',sec(duration||null,true),'工具用时（去重）',sec(s.intervals.length?tools:null),'平均首 Token 延迟',sec(s.latencies.length?s.latencies.reduce((a,b)=>a+b)/s.latencies.length:null),'数值来自日志 · ≈ 估算（含首字等待） · — 缺失'],
 ['Token 用量',total.total==null?'—':qty(total,'total')+' tok','缓存命中率',hit,'输入合计',qty(total,'input'),'未缓存输入',miss,'缓存读取',qty(total,'cached'),'输出',qty(total,'output'),'其中推理',qty(total,'reasoning'),'全会话 · 日志值无前缀 · ≈ 估算 · ≥ 部分 · — 缺失'],
 ['上下文占用',rate,'当前模型',origin,'服务商',provider?(s.provider?'':'≈')+provider:'—','窗口 · '+w.source,(w.kind==='estimated'?'≈':'')+num(w.value),'最近输入',qty(last,'input'),'最近输出',qty(last,'output'),'已用',used==null?'—':(usedEstimated?'≈':'')+num(used),'剩余',remaining,'日志值无前缀 · ≈ 估算 · — 缺失']
 ]}
}
if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
 const file=find(fs.readFileSync(0,'utf8').replace(/^\uFEFF/,''))
 if(file)console.log(JSON.stringify(stats(lines(file),catalog(),process.env.METER_MODEL_HINT||'')))
}
