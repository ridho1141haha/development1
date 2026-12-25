'use strict';
// Fixtures control individual packet delivery ticks. The real HTTP suite covers the route from spawn.
const assert=require('node:assert/strict'),L=require('../world.js');
const pass=s=>console.log('PASS '+s);
function setup(){
  const w=L.make();w.shared=true;
  for(const name of ['Kendi','Ranting','Sela']){
    const p=L.newPlayer(w,name,String(w.next++));
    Object.assign(p,{x:0,z:-3.6,proof:{north:true,south:false}});
    p.bag.kit=1;
  }
  return w;
}
function send(w,id,action,patch={}){
  const p=w.players[id];
  return L.command(w,p,{seq:p.lastSeq+1,action,...patch});
}
function step(w,n){for(let i=0;i<n;i++)L.tick(w);}
function restore(w){return L.restore(JSON.parse(JSON.stringify(w)));}
const names=r=>r.members.map(m=>m.id);
assert.equal(L.CREDIT_TICKS,18);
for(const [a,b] of [[1,2],[2,1]]){
  for(const d of [0,1,6,12,17,18,24]){
    const w=setup();
    assert(send(w,a,'report').accepted);
    step(w,d);
    send(w,b,'report',{clientTime:-9999});
    step(w,19);
    const shared=d<18;
    assert.deepEqual(names(w.pub.first),shared?['1','2']:[String(a)]);
    assert.equal(w.players[a].xp,20);
    assert.equal(w.players[b].xp,shared?20:0);
    assert.equal(w.players[3].xp,0);
    assert.equal(w.pub.history.length,1);
    assert.equal(w.pub.first.t,w.pub.history[0].t);
  }
}
pass('14 order/delay cases: offsets 0–17 share credit, 18+ do not, client timestamps ignored');
{
  const w=setup(),p=w.players[1];
  p.proof.north=false;assert(!send(w,1,'report').accepted);
  p.proof.north=true;p.x=6;assert(!send(w,1,'report').accepted);
  p.x=0;p.ground=false;assert(!send(w,1,'report').accepted);
  p.ground=true;assert(send(w,1,'report').accepted);
  assert.deepEqual(L.snapshot(w,'1').pending,['report']);assert.deepEqual(L.snapshot(w,'2').pending,[]);
  step(w,15);assert(send(w,1,'report',{seq:p.lastSeq}).duplicate);
  send(w,1,'report');send(w,2,'report');step(w,3);
  assert.deepEqual(names(w.pub.first),['1','2']);assert.equal(p.xp,20);
  assert.equal(p.bag.coins,5);assert.equal(w.pub.history.length,1);
  assert.equal(w.pendingClaims,undefined);
  pass('proof, range, grounded, duplicate seq, second submission and fixed deadline');
}
{
  let w=setup();send(w,2,'report');step(w,7);w=restore(w);
  assert.equal(w.pendingClaims.report.left,11);
  L.connect(w,'1');send(w,1,'report');step(w,11);
  assert.deepEqual(names(w.pub.first),['1','2']);
  for(const p of Object.values(w.players)){
    L.connect(w,p.id);p.z=3;p.proof.south=p.id!=='3';
  }
  assert(!send(w,3,'verify').accepted);
  send(w,1,'verify');send(w,2,'verify');assert(!send(w,1,'repair').accepted);
  step(w,18);
  assert.deepEqual(names(w.pub.verified),['1','2']);
  w.players[3].bag.kit=0;assert(!send(w,3,'repair').accepted);
  send(w,2,'repair');step(w,9);send(w,1,'repair');send(w,1,'repair');
  const copy=restore(w);step(w,9);step(copy,9);
  assert.deepEqual(copy.pub,w.pub);
  assert.deepEqual(names(w.pub.repaired),['1','2']);
  assert.equal(w.pub.history.length,3);
  for(const id of ['1','2']){
    const p=w.players[id],donor=w.pub.repaired.kitBy===id;
    assert.equal(p.xp,60);assert.equal(p.bag.kit,donor?0:1);
    assert.equal(p.bag.coins,donor?13:9);
    assert.equal(p.points,1);
    assert(!send(w,id,'repair').accepted);
  }
  assert.equal(w.players[3].xp,0);
  assert.equal(w.players[1].bag.kit+w.players[2].bag.kit,1);
  const again=restore(w);step(again,60);assert.deepEqual(again.pub,w.pub);
  pass('restore mid-report and mid-repair, two active contributors each +60 XP, one kit, no passive payout');
}
{
  const w=setup();delete w.shared;
  const old={name:'Lama',id:'9',t:0};
  w.pub.first=old;const migrated=restore(w);migrated.shared=true;
  send(migrated,1,'report');step(migrated,20);
  assert.deepEqual(migrated.pub.first,old);assert.equal(migrated.players[1].xp,0);
  pass('legacy solo record survives reload without retroactive credit');
}
{
  const w=setup();for(const id of ['3','1','2'])send(w,id,'report');
  step(w,18);assert.deepEqual(names(w.pub.first),['1','2','3']);
  assert(Object.values(w.players).every(p=>p.xp===20 && p.bag.coins===5));
  pass('three independent submissions, one public record');
}
