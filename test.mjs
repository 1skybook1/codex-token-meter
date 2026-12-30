import {mkdtempSync,mkdirSync,writeFileSync,rmSync} from 'node:fs'
import {tmpdir} from 'node:os'
import {join} from 'node:path'
import {execFileSync} from 'node:child_process'
import assert from 'node:assert/strict'
const home=mkdtempSync(join(tmpdir(),'token-fixture-'))
const run=()=>JSON.parse(execFileSync(process.execPath,['marketplace/plugins/token-usage/skills/token-usage/usage.mjs','--json'],{env:{...process.env,CODEX_HOME:home}}))
try {
  assert.equal(run().warnings.length,1)
  const event=(date,n)=>({timestamp:date+'T12:00:00',type:'event_msg',payload:{type:'token_count',info:{total_token_usage:{input_tokens:8*n,cached_input_tokens:4*n,output_tokens:2*n,reasoning_output_tokens:n,total_tokens:10*n}}}})
  const sample=[{type:'session_meta',payload:{id:'a'}},{type:'turn_context',payload:{model:'A'}},event('2025-12-31',1),event('2026-01-01',1),{type:'turn_context',payload:{model:'B'}},event('2026-01-01',3)]
  for (const dir of ['sessions','archived_sessions']) {
    mkdirSync(join(home,dir))
    writeFileSync(join(home,dir,'a.jsonl'),sample.map(x=>JSON.stringify(x)).join('\n')+'\n{"token_count"')
  }
  const r=run()
  assert.equal(r.sessions,1)
  assert.equal(r.summary.all.total,30)
  assert.equal(r.days['2026-01-01'].cached,8)
  assert.equal(r.models.find(x=>x.model==='B').total,20)
  assert.equal(r.warnings.length,1)
  console.log('Tests passed')
} finally { rmSync(home,{recursive:true,force:true}) }
