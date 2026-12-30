import {stats} from './session.mjs'
import assert from 'node:assert/strict'
const item=(s,type,payload)=>({timestamp:new Date(1700000000000+s*1000).toISOString(),type,payload})
const event=(s,type,p)=>item(s,'event_msg',{type,...p})
const usage={input_tokens:90,cached_input_tokens:45,output_tokens:10,total_tokens:100}
const record=item(2,'token_usage_record',{turn_id:'a',response_id:'r',usage,thread_token_usage:usage})
const a=stats([event(0,'task_started',{turn_id:'a',model_context_window:1000}),record,record,
 event(3,'token_count',{info:{total_token_usage:usage,last_token_usage:usage}}),
 ...[1000,1500].map(t=>event(3,'item_completed',{item:{type:'CommandExecution'},started_at_ms:t,completed_at_ms:t+1000})),
 item(4,'response_item',{type:'function_call_output'}),
 item(5,'token_usage_record',{turn_id:'a',response_id:'s',usage,thread_token_usage:{input_tokens:180,cached_input_tokens:90,output_tokens:20,total_tokens:200}})])
assert.deepEqual(a.labels,['1 轮 2 步  ·  10 tok/s','200 tok  ·  缓存 50.0%','上下文 10.0%'])
assert.ok(a.cards[0].includes('1.50 秒'))
assert.ok(a.cards[0].includes('3.00 秒'))
assert.ok(a.cards[2].includes('900'))
assert.equal(stats([]).labels[2],'上下文 —')
console.log('Session tests passed')