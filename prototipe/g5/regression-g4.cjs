'use strict';
const assert=require('node:assert/strict'),C=require('./combat.js');
let total=0;
function test(name,fn){fn();total++;console.log('PASS',name);}
function setup(d=1.8,mode='normal'){let s=C.make(mode);s.player.x=0;s.player.z=0;s.enemy.x=d;s.enemy.z=0;s.enemy.delay=100;return s;}
function hit(s,kind='bite',remaining=.05){C.enemyStart(s,kind);s.enemy.act.time=C.monster[kind].wind-remaining;}
const near=(a,b,e=.01)=>assert.ok(Math.abs(a-b)<e,`${a} != ${b}`);
test('normal and hard health',()=>{assert.equal(C.make('normal').enemy.hp,120);assert.equal(C.make('hard').enemy.hp,200)});
test('arc distance and direction',()=>{assert(C.arcHit({x:0,z:0},0,{x:2,z:0},2,1));assert(!C.arcHit({x:0,z:0},0,{x:-1,z:0},2,1));assert(!C.arcHit({x:0,z:0},0,{x:2.01,z:0},2,1))});
test('charge rectangle width and length',()=>{assert(C.lineHit({x:0,z:0},0,{x:4,z:.7},5.2,.78));assert(!C.lineHit({x:0,z:0},0,{x:4,z:.8},5.2,.78));assert(!C.lineHit({x:0,z:0},0,{x:5.3,z:0},5.2,.78))});
test('light one hit per action',()=>{let s=setup();C.advance(s,{light:true},.30);assert.equal(s.enemy.hp,108);C.advance(s,{},.32);assert.equal(s.enemy.hp,108);assert.equal(s.stats.hits,1)});
test('light whiffs outside reach',()=>{let s=setup(3.5);C.advance(s,{light:true},.4);assert.equal(s.enemy.hp,120);assert.equal(s.stats.miss,1)});
test('heavy commitment rejects dodge before recovery ends',()=>{let s=setup();C.advance(s,{heavy:true},.2);C.advance(s,{dodge:true},.4);assert.equal(s.stats.hits,1);assert.equal(s.player.act.kind,'attack');assert.equal(s.enemy.hp,92)});
test('three light attacks chained in recovery',()=>{let s=setup();C.advance(s,{light:true},.34);C.advance(s,{light:true},.60);assert.equal(s.stats.light,2);C.advance(s,{light:true},.76);C.advance(s,{},.2);assert.equal(s.stats.hits,3);assert.equal(s.enemy.hp,76);assert.equal(s.stats.light,3)});
test('insufficient stamina refuses heavy',()=>{let s=setup();s.player.stamina=10;C.advance(s,{heavy:true},.05);assert.equal(s.player.act,null);assert.equal(s.stats.heavy,0)});
test('stamina regenerates only after delay',()=>{let s=setup();C.advance(s,{heavy:true},.6);near(s.player.stamina,80);C.advance(s,{},1);assert(s.player.stamina>80&&s.player.stamina<=100)});
test('guard held before impact gives chip damage, not parry',()=>{let s=setup();C.enemyStart(s,'bite');C.advance(s,{guard:true},.75);assert.equal(s.stats.blocks,1);assert.equal(s.stats.parries,0);assert.equal(s.player.hp,96)});
test('parry in final 170 ms staggers enemy',()=>{let s=setup();hit(s);C.advance(s,{guard:true},.10);assert.equal(s.stats.parries,1);assert.equal(s.player.hp,100);assert(s.enemy.stun>0);assert.equal(s.enemy.act,null)});
test('releasing guard clears the parry window',()=>{let s=setup();C.advance(s,{guard:true},.02);C.advance(s,{},.02);assert.equal(s.player.parryUntil,-1)});
test('charge cannot be parried, can be blocked',()=>{let s=setup();hit(s,'charge');C.advance(s,{guard:true},.1);assert.equal(s.stats.parries,0);assert.equal(s.stats.blocks,1);assert.equal(s.player.hp,93)});
test('low stamina breaks guard',()=>{let s=setup();s.player.stamina=5;hit(s,'sweep');C.advance(s,{guard:true},.1);assert.equal(s.stats.guardBreak,1);assert.equal(s.player.hp,76);assert(s.player.stun>0)});
test('dodge in invulnerable interval avoids impact',()=>{let s=setup(1.2);hit(s,'sweep',.10);C.advance(s,{dodge:true,x:-1},.12);assert.equal(s.stats.dodges,1);assert.equal(s.player.hp,100)});
test('dodge too late does not grant instant invulnerability',()=>{let s=setup(1.3);hit(s,'bite',.02);C.advance(s,{dodge:true,x:-1},.1);assert.equal(s.player.hp,82);assert.equal(s.stats.dodges,0)});
test('damage evaluated once per enemy attack',()=>{let s=setup();hit(s);C.advance(s,{},.35);assert.equal(s.player.hp,82);assert.equal(s.stats.taken,18)});
test('poise threshold interrupts attack',()=>{let s=setup();s.enemy.poise=70;C.enemyStart(s,'sweep');C.advance(s,{heavy:true},.53);assert(s.enemy.stun>0);assert.equal(s.enemy.act,null);assert.equal(s.enemy.poise,0)});
test('enemy direction locked when player strafes',()=>{let s=setup();C.enemyStart(s,'bite');let a=s.enemy.act.face;C.advance(s,{z:1},.5);assert.equal(s.enemy.act.face,a)});
test('hard mode damage multiplier',()=>{let s=setup(1.8,'hard');hit(s);C.advance(s,{},.10);assert.equal(s.player.hp,75)});
test('arena clamp prevents leaving play area',()=>{let s=setup();C.advance(s,{x:-1},12);assert(Math.hypot(s.player.x,s.player.z)<=C.R+1e-6)});
test('game stops on win and loss',()=>{let a=setup();a.enemy.hp=1;C.advance(a,{light:true},1);assert.equal(a.result,'win');let t=a.t;C.advance(a,{},2);assert.equal(a.t,t);let b=setup();b.player.hp=1;hit(b);C.advance(b,{},1);assert.equal(b.result,'lose')});
// Mechanic-based deterministic policy: parry melee at 100ms; dodge charge sideways;
// attack only on enemy recovery or stagger. Not a human playtest or AI product feature.
function bot(mode){let s=C.make(mode);let lastAct=null,defended=false;for(let i=0;i<120*150&&!s.result;i++){
 const e=s.enemy,p=s.player,a=e.act,d=C.dist(p,e),dir=C.angle(p,e),u={};
 if(a!==lastAct){defended=false;lastAct=a;}
 if(a&&a.time<C.monster[a.kind].wind){let v=C.monster[a.kind],remaining=v.wind-a.time;
  if(a.kind!=='charge'&&remaining<=.12){u.guard=true;}
  if(a.kind==='charge'&&remaining<=.28&&!defended){u.dodge=true;u.x=Math.cos(a.face+Math.PI/2);u.z=Math.sin(a.face+Math.PI/2);defended=true;}
  if(d<1.9&&remaining>.35){u.x=-Math.cos(dir);u.z=-Math.sin(dir);}
 }else if((a&&a.time>=C.monster[a.kind].wind+C.monster[a.kind].active)||e.stun>.15){
  if(d<=2.1&&p.stamina>=35&&!p.act){u.heavy=true;}else if(d>1.75){u.x=Math.cos(dir);u.z=Math.sin(dir);}
 }else if(d>2.05){u.x=Math.cos(dir);u.z=Math.sin(dir);}
 C.tick(s,u,1/120);
 }return s;}
for(let mode of ['normal','hard'])test('scripted policy wins '+mode,()=>{let s=bot(mode);console.log('  result',s.result,'HP',s.player.hp,'time',s.t.toFixed(1),'parry',s.stats.parries,'hits',s.stats.hits);assert.equal(s.result,'win');});
console.log(total+' tests passed');
