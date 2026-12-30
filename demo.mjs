// 仅生成示例数据，不读取用户会话。供 MeterTests.cs 生成界面预览。
import { stats } from './session.mjs'

const events = []
const totals = { input_tokens: 0, output_tokens: 0, cached_input_tokens: 0,
  reasoning_output_tokens: 0, total_tokens: 0 }
let ms = Date.UTC(2026, 0, 1)
function log(type, payload) {
  events.push({ timestamp: new Date(ms).toISOString(), type, payload })
}
for (let turn = 1; turn <= 8; turn++) {
  const turn_id = 'test-' + turn
  log('event_msg', { type: 'task_started', turn_id, model_context_window: 128000 })
  for (let step = 0; step < 4; step++) {
    ms += 5700
    const input_tokens = 4800 + turn * 3600 + step * 640
    const output_tokens = 240 + turn * 12 + step * 5
    const usage = { input_tokens, output_tokens, cached_input_tokens: input_tokens - 1024,
      reasoning_output_tokens: 45, total_tokens: input_tokens + output_tokens }
    for (const key in totals) totals[key] += usage[key]
    log('token_usage_record', {turn_id, response_id: turn_id+'-'+step, model: '示例模型', model_provider: '示例服务商',
      usage, thread_token_usage: {...totals}})
    if (step < 3) {
      ms += 1200
      log('event_msg', {type:'item_completed', item:{type:'CommandExecution'},
        started_at_ms:ms-1200, completed_at_ms:ms})
      log('response_item', {type:'function_call_output'})
    }
  }
  log('event_msg', {type:'task_complete', time_to_first_token_ms:1540})
  ms += 10000
}
console.log(JSON.stringify(stats(events)))