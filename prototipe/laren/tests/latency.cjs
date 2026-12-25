'use strict';
// Deterministic delayed-observation + delayed-input model. No wall-clock network or claims about human skill.
const assert=require('node:assert/strict'),L=require('../world.js');
function test(rtt,phase){
  const w=L.make(),p=L.newPlayer(w,'Sela','1'),e=w.enemy;
  Object.assign(p,{x:5.2,z:-5.7,safe:{x:5.2,z:-5.7}});
  Object.assign(e,{x:7,z:-5.7,delay:10,target:p.id,
    act:{kind:'bite',time:0,face:Math.PI,origin:{x:7,z:-5.7},hit:false}});
  // Script intends to guard 100ms before impact based on the received telegraph.
  const guardAt=L.C.monster.bite.wind-.1+(rtt+phase)/1000;
  let next=0;
  for(let i=0;i<60;i++){
    if(i>=next||i===Math.ceil(guardAt*60)){
      L.command(w,p,{seq:p.lastSeq+1,move:{guard:i>=Math.ceil(guardAt*60)}});
      next=i+5;
    }
    L.tick(w);
  }
  return p.metrics.parries?'parry':p.metrics.blocks?'block':'hit';
}
console.log('Modeled bite only, target lead 100ms. Rows = RTT, columns = additional send delay 0 / 40 / 80 ms.');
for(const rtt of [0,40,80,120,200,320]){
  const outcomes=[0,40,80].map(phase=>test(rtt,phase));
  if(rtt===0)assert.equal(outcomes[0],'parry');
  if(rtt>=120)assert(outcomes.every(o=>o==='hit'));
  console.log(rtt+' ms | '+outcomes.join(' / '));
}
console.log('PASS delay exposed without compensation. No jitter, packet loss, real devices or rollback measured.');
