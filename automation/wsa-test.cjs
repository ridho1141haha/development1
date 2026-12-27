'use strict';
const assert=require('node:assert/strict');
const run=require('./wsa.cjs');
const serial='127.0.0.1:58526';
const mock=(model,abi='arm64-v8a')=>args=>{
  assert.deepEqual(args.slice(0,2),['-s',serial]);
  const data={'get-state':'device','ro.product.model':model,'ro.product.name':'test',
    'ro.product.manufacturer':'Microsoft','ro.product.cpu.abilist':abi,
    'ro.build.version.sdk':'33','pm path com.example.game':'package:/test/base.apk'};
  const k=args[3]==='pm'?args.slice(3).join(' '):args.at(-1);
  assert(Object.hasOwn(data,k),'Unexpected command '+k);
  return data[k];
};
(async()=>{
 const wsa=mock('Windows Subsystem for Android(TM)');
 for(const target of ['','SM-A057F','192.168.1.2:5555','127.0.0.1:99999'])
   await assert.rejects(run(['probe',target],wsa),/loopback/);
 await assert.rejects(run(['probe',serial],mock('Phone')),/identity/);
 await assert.rejects(run(['probe',serial],()=> 'offline'),/offline/);
 assert.equal((await run(['probe',serial],wsa)).api,'33');
 const args=['capture',serial,'com.example.game',__dirname];
 await assert.rejects(run(args,mock('WSA','x86_64')),/ARM64/);
 await assert.rejects(run(['capture',serial,'invalid;cmd',__dirname],wsa),/package ID/);
 const app=args[2];
 const launch=(focus)=>a=>{
   assert.deepEqual(a.slice(0,2),['-s',serial]);
   if(a[3]==='cmd')return app+'/.Main';
   if(a[3]==='am')return 'Status: ok';
   if(a[3]==='dumpsys')return 'mCurrentFocus=Window{a u0 '+focus+'/.Main}';
   if(a[2]==='exec-out')return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),Buffer.alloc(32)]);
   return wsa(a);
 };
 const fs=require('node:fs'),writes=[];
 const {mkdirSync,writeFileSync}=fs;
 try {
   fs.mkdirSync=()=>{};
   fs.writeFileSync=(file,data,options)=>{assert.equal(options.flag,'wx');writes.push(file);};
   await assert.rejects(run(args,launch('other.app'),async()=>{}),/focus/);
   assert.equal(writes.length,0);
   const r=await run(args,launch(app),async()=>{});
   assert.equal(r.status,'CAPTURED_NEEDS_REVIEW');
   assert.equal(writes.length,3);
 } finally {Object.assign(fs,{mkdirSync,writeFileSync});}
 console.log('PASS mocked WSA guardrails. No Android device used.');
})().catch(e=>{console.error(e);process.exitCode=1});
