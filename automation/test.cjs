const {mkdtempSync,cpSync,writeFileSync,rmSync}=require('node:fs');
const {join}=require('node:path');
const assert=require('node:assert/strict');
const {execFileSync}=require('node:child_process');
const {validate}=require('./ops.cjs');
const c=require('./control.json'),q=require('./backlog.json');
validate(c,q);
assert.throws(()=>validate({...c,allowPaidServices:true},q));
assert.throws(()=>validate(c,[...q,q[0]]));
assert.throws(()=>validate(c,[{...q[0],depends:[q[0].id]}]));
const root=mkdtempSync(join(require('node:os').tmpdir(),'raveldis-'));
const run=(cmd,...args)=>execFileSync(cmd,args,{cwd:root,encoding:'utf8',stdio:'pipe'});
const git=(...args)=>run('git',...args);
const ops=(...args)=>JSON.parse(run(process.execPath,'automation/ops.cjs',...args));
function set(status){
 writeFileSync(join(root,'automation/control.json'),JSON.stringify({...c,status,emergencyStop:false,priorityOverride:null,maxRetries:3}));
 git('add','automation');git('commit','-qm','test');git('push','origin','main');
}
try{
 git('init','-b','main');git('config','user.name','test');git('config','user.email','test@example.invalid');
 git('init','--bare','remote.git');git('remote','add','origin',join(root,'remote.git'));
 cpSync(__dirname,join(root,'automation'),{recursive:true});
 q.splice(0,q.length,{id:'P1-901',title:'A',accept:'X',depends:[]},{id:'P1-902',title:'B',accept:'Y',depends:['P1-901']});writeFileSync(join(root,'automation/backlog.json'),JSON.stringify(q));
 set('PAUSED');assert.throws(()=>ops('claim'));
 set('RUNNING');let id=ops('claim').state.active.token;
 assert.throws(()=>ops('claim'));assert.throws(()=>ops('finish','wrong','x'));
 ops('check',id);set('STOPPED');assert.throws(()=>ops('check',id));assert.throws(()=>ops('finish',id,'x'));
 ops('release',id,'hold');set('RUNNING');id=ops('claim').state.active.token;
 for(let i=0;i<3;i++)ops('retry',id,'failed');
 assert.throws(()=>ops('claim'));set('PAUSED');ops('unblock',q[0].id);set('RUNNING');
 id=ops('claim').state.active.token;ops('finish',id,'evidence');
 assert.equal(ops('claim').state.active.task.id,q[1].id);
 console.log('PASS isolated Git remote, lock, pause, retries, recovery, handoff');
}finally{rmSync(root,{recursive:true,force:true});}
