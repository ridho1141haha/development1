'use strict';
const {execFileSync}=require('node:child_process');
const {readFileSync}=require('node:fs');
const {randomUUID}=require('node:crypto');
const assert=require('node:assert/strict');
const git=(...args)=>execFileSync('git',args,{encoding:'utf8',timeout:30000,
  env:{...process.env,GIT_TERMINAL_PROMPT:'0'},stdio:['pipe','pipe','pipe']}).trim();
function validate(c,q){
  const keys=['phase','status','emergencyStop','priorityOverride','maxTasksPerRun','maxRetries','allowPaidServices','allowScopeExpansion','allowAutoMerge'];
  assert.deepEqual(Object.keys(c).sort(),[...keys].sort());
  assert(c.phase==='P1' && ['PAUSED','RUNNING','STOPPED'].includes(c.status));
  assert.equal(typeof c.emergencyStop,'boolean');
  for(const k of keys.slice(6))assert.equal(c[k],false);
  for(const [k,n] of [['maxTasksPerRun',5],['maxRetries',3]])
    assert(Number.isInteger(c[k]) && c[k]>0 && c[k]<=n);
  assert(Array.isArray(q));
  const ids=new Set();
  for(const t of q){
    assert(typeof t.id==='string' && /^P1-\d{3,6}$/.test(t.id) && !ids.has(t.id));
    assert([t.title,t.accept].every(x=>typeof x==='string' && x.trim()));
    assert(Array.isArray(t.depends) && t.depends.every(d=>ids.has(d)),'Dependencies must appear earlier');
    ids.add(t.id);
  }
  assert(c.priorityOverride===null || ids.has(c.priorityOverride));
}
function main([cmd,token,note]){
  if(cmd==='validate'){
    const read=n=>JSON.parse(readFileSync(__dirname+'/'+n+'.json','utf8'));
    validate(read('control'),read('backlog')); return 'OK';
  }
  const branch='refs/heads/ops-state';
  // Read immutable objects. Never checkout, reset, stage or touch the user's worktree.
  const refs=git('ls-remote','origin','refs/heads/main',branch).split('\n');
  const head=name=>refs.find(r=>r.endsWith('\t'+name))?.split('\t')[0];
  const base=head('refs/heads/main'), old=head(branch);
  assert(base,'Missing main');
  git('fetch','--quiet','--no-tags','--no-write-fetch-head','origin',base,...(old?[old]:[]));
  const read=(sha,n)=>JSON.parse(git('show',sha+':automation/'+n+'.json'));
  const c=read(base,'control'),q=read(base,'backlog');
  const state=old?read(old,'state'):{active:null,done:{},blocked:{},attempts:{}};
  const a=state.active;
  const running=c.status==='RUNNING' && c.emergencyStop===false;
  const valid=()=>validate(c,q);
  if(cmd==='status'){valid();return {base,control:c,state,queue:q};}
  if(cmd==="unblock"){
    valid();assert(!running && !a && Object.hasOwn(state.blocked,token));
    delete state.blocked[token];delete state.attempts[token];
    state.last={action:cmd,id:token,at:new Date().toISOString()};
  }else if(cmd==="claim"){
    valid();assert(running && !a,'Paused, stopped or busy');
    const ready=q.filter(t=>!state.done[t.id]&&!state.blocked[t.id]&&t.depends.every(d=>state.done[d]));
    const task=c.priorityOverride?ready.find(t=>t.id===c.priorityOverride):ready[0];
    assert(task,'No eligible task. Check override, blockers or completed queue.');
    state.active={task,token:randomUUID(),base,started:new Date().toISOString()};
  }else{
    assert(a && token===a.token,'No matching active run');
    const id=a.task.id;
    if(['check','finish','retry'].includes(cmd)){
      valid();assert(running && base===a.base,'Hold work and checkpoint. main or control changed.');
      if(cmd==='check')return a;
    }
    assert(['finish','release','block','retry'].includes(cmd));
    assert(typeof note==='string' && note.trim() && note.length<=240,'Supply short public evidence or checkpoint');
    const record={id,note,at:new Date().toISOString(),base:a.base};
    state.last={...record,action:cmd};
    if(cmd==='retry'){
      state.attempts[id]=(state.attempts[id]||0)+1;
      if(state.attempts[id]<c.maxRetries)state.active.lastFailure=record;
      else {state.blocked[id]=record;state.active=null;}
    }else{
      if(cmd==='finish')state.done[id]=record;
      if(cmd==='block')state.blocked[id]=record;
      state.active=null;
    }
  }
  // Build one new tree from the observed state. Racing pushes must fail.
  const pipe=(args,input)=>execFileSync('git',args,{input,encoding:'utf8'}).trim();
  const blob=pipe(['hash-object','-w','--stdin'],JSON.stringify(state,null,2)+'\n');
  const parent=old||base;
  function tree(path,name,type,hash){
    const entries=git('ls-tree',path).split('\n').filter(l=>l&&!l.endsWith('\t'+name));
    entries.push((type==='tree'?'040000':'100644')+' '+type+' '+hash+'\t'+name);
    return pipe(['mktree'],entries.join('\n')+'\n');
  }
  const dir=tree(parent+':automation','state.json','blob',blob);
  const root=tree(parent,'automation','tree',dir);
  const commit=git('commit-tree',root,'-p',parent,'-m','ops: '+cmd+' '+((state.active||a)?.task.id||token));
  git('push','--quiet','origin',commit+':'+branch);
  return {commit,state};
}
if(require.main===module){
  try{console.log(JSON.stringify(main(process.argv.slice(2)),null,2));}
  catch(e){console.error(e.status!==undefined?'Git operation failed. Stop and check status.':e.message);process.exitCode=1;}
}
module.exports={validate};
