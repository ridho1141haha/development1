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
