'use strict';
const assert=require('node:assert/strict'),L=require('../world'),visit=require('../playtest');
const {test}=require('node:test');
function setup(){
 const w=L.make(),p=L.newPlayer(w,'Uji','1');
 function act(move={},action){L.command(w,p,{seq:p.lastSeq+1,move,action,target:'child'});L.tick(w);}
 return {w,p,act};
}
test('first boat clue stays visible and awards XP once',()=>{
 const {p,act}=setup();
 for(let i=0;i<2;i++){act({},'interact');assert.match(p.events[0].text,/Kakakku cuma melipat dua/);assert.equal(p.xp,10);}
});
test('fatal hit preserves defeat message through leash reset',()=>{
 const {w,p,act}=setup();
 Object.assign(p,{x:5.2,z:-5.7,hp:1});
 Object.assign(w.enemy,{x:7,z:-5.7,target:p.id,act:{kind:'bite',time:L.C.monster.bite.wind-.01,origin:{x:7,z:-5.7},face:Math.PI,hit:false}});
 act();act();assert.match(p.events[0].text,/Tumbang/);assert.equal(p.metrics.retreats,0);
});
test('simulation already in seconds, clock still in milliseconds',()=>{
 const {p}=setup();let ms=0;const log=visit(p,()=>ms);ms=315140;
 assert.equal(log.finish(p,315.14).simulationSeconds,315.14);
 assert.equal(log.finish(p,12.344).simulationSeconds,12.34);
 assert.equal(log.finish(p,12.344).seconds,315.14);
});
for(const side of [1,-1])test('one held direction per fall on bank '+side,()=>{
 const {p,act}=setup();p.z=side*2.1;
 for(let n=1;n<=3;n++){
   for(let i=0;i<120;i++)act({z:-side,run:true});
   assert.equal(p.metrics.falls,n);assert(p.z*side>=2);
   act();
 }
 act({z:-side},'jump');assert(p.y>0);assert(p.z*side<2.1);
});

// Fixed keyboard inputs from the centreline, no mid-flight steering.
function crossing(direction,heldTicks,start){
 const {w,p,act}=setup();
 w.t=start;p.x=0;p.z=-direction*2;p.safe={x:p.x,z:p.z};
 for(let hop=0;hop<4;hop++){
   for(let i=0;i<40;i++)act({x:0,z:i<heldTicks?direction:0},i===0?'jump':undefined);
   if(p.metrics.falls)return {failedAt:hop+1};
 }
 return p.proof;
}
test('four short hops earn stone proof both ways at low water',()=>{
 assert(crossing(-1,17,0).north);
 assert(crossing(1,17,0).south);
});
test('overshooting or a rising north tide can break the third hop',()=>{
 assert.equal(crossing(-1,20,0).failedAt,3);
 assert.equal(crossing(-1,17,5).failedAt,3);
});
test('E at the workbench explains the action without consuming materials',()=>{
 const {w,p}=setup();
 Object.assign(p,{x:L.places.bench.x,z:L.places.bench.z});
 p.bag.wood=3;
 assert.equal(L.perform(w,p,'interact',null,'bench'),false);
 assert.match(p.events[0].text,/tombol sasaran/);
 assert.equal(p.bag.wood,3);
});
