'use strict';
// Focused fixtures for integrated shared-world combat, plus a legal scripted expedition.
const assert=require('node:assert/strict'),L=require('../world'),C=L.C;let n=0;
function test(name,f){try{f();n++;console.log('PASS '+name);}catch(e){console.error('FAIL '+name,e.message);process.exitCode=1;}}
function setup(){let w=L.make(),p=L.newPlayer(w,'Kendi','1');Object.assign(p,{x:5.2,z:-5.7,safe:{x:5.2,z:-5.7}});Object.assign(w.enemy,{x:7,z:-5.7,delay:10,target:p.id});return{w,p,e:w.enemy};}
function send(w,p,move={},action,target){return L.command(w,p,{seq:p.lastSeq+1,move,action,target});}
function run(w,p,s,move={},action,target){for(let i=0;i<Math.ceil(s/L.DT);i++){if(i%5===0)send(w,p,move,i===0?action:undefined,target);L.tick(w);}}
function strike(w,e,k,remaining=.05){let v=C.monster[k];e.act={kind:k,time:v.wind-remaining,face:Math.PI,origin:{x:e.x,z:e.z},hit:false};}
test('one light attack one hit, recovery blocks dodge',()=>{let{w,p,e}=setup();run(w,p,.25,{},'light');assert.equal(e.hp,108);assert(!send(w,p,{},'dodge').accepted);run(w,p,.4);assert.equal(e.hp,108);assert.equal(p.metrics.hits,1);});
test('parry within 170 ms and shared stagger',()=>{let{w,p,e}=setup();strike(w,e,'bite',.09);run(w,p,.12,{guard:true});assert.equal(p.metrics.parries,1);assert.equal(p.hp,100);assert(e.stun>0);assert.equal(e.act,null);});
test('early block takes chip not parry',()=>{let{w,p,e}=setup();strike(w,e,'bite',.6);run(w,p,.7,{guard:true});assert.equal(p.metrics.blocks,1);assert.equal(p.hp,96);assert.equal(p.metrics.parries,0);});
test('charge cannot be parried',()=>{let{w,p,e}=setup();strike(w,e,'charge',.08);run(w,p,.12,{guard:true});assert.equal(p.metrics.parries,0);assert.equal(p.metrics.blocks,1);assert.equal(p.hp,93);});
test('low stamina breaks guard',()=>{let{w,p,e}=setup();p.stamina=5;strike(w,e,'sweep',.06);run(w,p,.12,{guard:true});assert.equal(p.metrics.guardBreak,1);assert.equal(p.hp,76);assert(p.stun>0);});
test('dodge invulnerability only at correct time',()=>{let{w,p,e}=setup();strike(w,e,'bite',.12);run(w,p,.15,{x:1},'dodge');assert.equal(p.metrics.dodges,1);assert.equal(p.hp,100);});
test('late dodge takes damage',()=>{let{w,p,e}=setup();strike(w,e,'bite',.025);run(w,p,.12,{x:1},'dodge');assert.equal(p.metrics.dodges,0);assert.equal(p.hp,82);});
test('G5 hitstun interrupts casting with no mana refund',()=>{let{w,p,e}=setup();p.known=true;strike(w,e,'bite',.12);run(w,p,.25,{},'ember','enemy');assert.equal(p.metrics.interrupts,1);assert.equal(p.metrics.manaSpent,16);assert.equal(p.mana,44);assert.equal(e.hp,120);});
test('G5 wet pool affects fire and Hembus poise',()=>{let{w,p,e}=setup();p.known=true;Object.assign(p,{x:5.5,z:-4});Object.assign(e,{x:7,z:-3.8});run(w,p,1.05,{},'ember','enemy');assert.equal(e.hp,110);assert(e.wet>w.t);let hp=e.hp;run(w,p,.8,{},'gust','enemy');assert.equal(e.hp,hp);assert(e.poise>=24);});
test('two actors damage a single enemy; no player damage or double kill rewards',()=>{let{w,p,e}=setup();let q=L.newPlayer(w,'Ranting','2');Object.assign(q,{x:7,z:-7.2,safe:{x:7,z:-7.2}});e.hp=36;send(w,p,{},'light');send(w,q,{},'light');for(let i=0;i<40;i++){if(i%5===0){send(w,p);send(w,q);}L.tick(w);}assert.equal(e.hp,12);assert.equal(p.hp,100);assert.equal(q.hp,100);send(w,p,{},'heavy');for(let i=0;i<65;i++){if(i%5===0){send(w,p);send(w,q);}L.tick(w);}assert.equal(e.hp,0);assert(p.earned.defeat&&q.earned.defeat);assert.equal(p.bag.coins,3);assert.equal(q.bag.coins,3);});
test('leash stops attack and regenerates monster after retreat',()=>{let{w,p,e}=setup();e.hp=60;run(w,p,1.6,{x:-1});assert.equal(e.target,null);assert(e.hp>60);assert.equal(e.state,'patrol');});
// State-reading deterministic policy, not player-human skill proof. Starts at actual spawn.
test('G9 legal scripted nonmagic victory from spawn',()=>{let w=L.make(),p=L.newPlayer(w,'Bot','1');let way=[[-7,7],[-7,-3.6],[3.2,-5.2]],i=0;let start=0,guard=false;
 for(let t=0;t<60*120&&w.enemy.hp>0;t++){let e=w.enemy,a=e.act,d=C.dist(p,e),th=C.angle(p,e),m={},action;
  if(i<way.length){let [x,z]=way[i],dx=x-p.x,dz=z-p.z,dd=Math.hypot(dx,dz);if(dd<.20)i++;else{m={x:dx/dd,z:dz/dd};}if(i===way.length)start=w.t;}
  else if(a&&a.time<C.monster[a.kind].wind){let rem=C.monster[a.kind].wind-a.time;if(a.kind!=='charge'&&rem<=.13)m.guard=true;else if(a.kind==='charge'&&rem<=.20&&!p.act&&p.stamina>=24){m={x:Math.cos(a.face+Math.PI/2),z:Math.sin(a.face+Math.PI/2)};if(p.z+m.z*2.8>-2.35||p.z+m.z*2.8<-8.1){m.x=-m.x;m.z=-m.z;}action='dodge';}}
  else if((e.stun>.45||a&&a.time>=C.monster[a.kind].wind+C.monster[a.kind].active)&&!p.act&&d<=2.35&&p.stamina>=20){action='heavy';}
  else if(!p.act&&d>1.75){m={x:Math.cos(th),z:Math.sin(th)};}
  if(p.x<2.5&&i===way.length&&!p.act&&!(a&&a.time<C.monster[a.kind].wind))m={x:1,z:0};
  send(w,p,m,action);L.tick(w);}
 console.log('  bot HP',p.hp,'enemy HP',w.enemy.hp,'combat time',(w.t-start).toFixed(1),'parries',p.metrics.parries,'hits',p.metrics.hits);assert.equal(w.enemy.hp,0);assert(p.earned.defeat);assert.equal(p.metrics.manaSpent,0);});
console.log(n+' integrated combat tests passed');
