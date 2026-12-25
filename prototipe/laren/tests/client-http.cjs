'use strict';
// HTTP and production JS are real. The DOM, rendering clock and storage are simulated.
const fs = require('node:fs'), os = require('node:os'), path = require('node:path');
const {spawn} = require('node:child_process'), {once} = require('node:events');
const assert = require('node:assert/strict'), harness = require('./harness.cjs');
const root = path.resolve(__dirname, '..');
const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'laren-client-'));
const server = spawn(process.execPath, [path.join(root,'server.cjs')], {
  env:{...process.env, PORT:'0', HOST:'127.0.0.1', STATE_FILE:path.join(temp,'state.json')},
  stdio:['ignore','pipe','inherit']
});
const sleep = ms=>new Promise(r=>setTimeout(r,ms));
const clients = new Set();
async function check(condition) {
  for (let i=0;i<100;i++) {
    for (const c of clients) c.advance(3);
    if (condition()) return;
    await sleep(40);
  }
  throw Error('client condition timed out');
}
async function main() {
  const [chunk] = await once(server.stdout,'data',{signal:AbortSignal.timeout(5000)});
  const {port} = JSON.parse(chunk.toString().match(/RAVELDIS_SERVER (\{[^}]+\})/)[1]);
  const base = 'http://127.0.0.1:'+port;
  async function get(name) {
    const res = await fetch(base+'/'+name);
    assert.equal(res.status,200,name);
    const body=await res.text();
    assert.equal(body,fs.readFileSync(path.join(root,name||'index.html'),'utf8'));
    return body;
  }
  const html=await get('');
  await get('style.css');
  const scripts=await Promise.all([...html.matchAll(/<script src="([^"]+)"/g)].map(m=>get(m[1])));
  assert.equal(scripts.length,5);
  console.log('PASS server serves the current page, stylesheet and all five client scripts');
  async function start(name,store) {
    const c=harness(html,scripts,store,base);
    c.get('name').value=name;
    const join=c.click('serverStart');
    assert(c.get('trialInfo').disabled && c.get('localStart').disabled);
    await join;
    assert(!c.get('play').hidden,c.get('startError').textContent);
    clients.add(c);
    return c;
  }
  const storage=new Map();
  const a=await start('Kendi',storage), b=await start('Ranting',new Map());
  await check(()=>[a,b].every(c=>c.get('other').textContent==='2 pemain hadir'));
  a.tap('e');
  await check(()=>a.get('levelText').textContent==='1 · 10 XP');
  assert.equal(b.get('levelText').textContent,'1 · 0 XP');
  console.log('PASS two controllers see each other, local key action awards XP only to its sender');
  a.click('leave');clients.delete(a);
  const c=await start('Nama lain',storage);
  assert.equal(c.get('playerName').textContent,'Kendi');
  assert.equal(c.get('levelText').textContent,'1 · 10 XP');
  c.tap('e');await sleep(300);c.advance(10);
  assert.equal(c.get('levelText').textContent,'1 · 10 XP');
  console.log('PASS rejoin reuses stored identity and a repeated interaction earns no extra XP');
}
main().catch(e=>{console.error(e);process.exitCode=1;}).finally(async()=>{
  for(const c of clients)c.click('leave');
  if(server.exitCode===null && server.signalCode===null){
    const stopped=once(server,'exit');server.kill();await stopped;
  }
  fs.rmSync(temp,{recursive:true,force:true});
});
