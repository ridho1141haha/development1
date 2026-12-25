'use strict';
// Raveldis G5 (extends G4): deterministic local combat model, units in meters and seconds.
const Combat = (() => {
  const {hypot,cos,sin,atan2,min,max,PI}=Math;
  const R=8.2, clamp=(v,a,b)=>max(a,min(b,v));
  const attack=[{name:'Tebas I',wind:.18,active:.12,rec:.28,cost:10,dmg:12,poise:15,reach:2.05,arc:1.08},
                {name:'Tebas II',wind:.16,active:.12,rec:.27,cost:10,dmg:14,poise:16,reach:2.12,arc:1.15},
                {name:'Tebas III',wind:.22,active:.13,rec:.39,cost:12,dmg:18,poise:23,reach:2.2,arc:1.2},
                {name:'Pukulan berat',wind:.52,active:.12,rec:.46,cost:20,dmg:28,poise:38,reach:2.45,arc:.88}];
  const monster={bite:{name:'Terjang pendek',wind:.72,active:.12,rec:.70,dmg:18,cost:16,reach:2.6,arc:.64,parry:true},
    sweep:{name:'Sapuan tanduk',wind:1.02,active:.14,rec:.86,dmg:24,cost:24,reach:3.05,arc:1.45,parry:true},
    charge:{name:'Seruduk lurus',wind:1.12,active:.16,rec:1.05,dmg:32,cost:36,reach:5.2,width:.78,parry:false}};
  const dist=(a,b)=>hypot(a.x-b.x,a.z-b.z), angle=(a,b)=>atan2(b.z-a.z,b.x-a.x);
  const delta=(a,b)=>atan2(sin(a-b),cos(a-b));
  const end=(a)=>a.wind+a.active+a.rec;
  function arcHit(origin,theta,target,reach,half){return dist(origin,target)<=reach && Math.abs(delta(angle(origin,target),theta))<=half;}
  function lineHit(origin,theta,target,length,width){const x=target.x-origin.x,z=target.z-origin.z;const along=x*cos(theta)+z*sin(theta),side=-x*sin(theta)+z*cos(theta);return along>=0&&along<=length&&Math.abs(side)<=width;}
  function bound(a){const d=hypot(a.x,a.z);if(d>R){a.x*=R/d;a.z*=R/d;}}
  const spells={ember:{name:'Bara',cost:16,wind:.48,active:.10,rec:.40,reach:5,cd:1.4},
    gust:{name:'Hembus',cost:12,wind:.30,active:.10,rec:.30,reach:3.6,cd:1.2},
    pulse:{name:'Denyut',cost:10,wind:.26,active:.10,rec:.24,reach:4.5,cd:1.0}};
  function make(mode='expedition'){
    const hard=mode==='hard';
    const exp=mode==='expedition';
    return {t:0,mode,result:'',target:exp?'wick':'enemy',world:{wick:{x:-5.0,z:-3.4,dryUntil:0,lit:false},panel:{x:3.7,z:-4.5,revealed:false,unlocked:false},gate:{x:0,z:-7.2},pool:{x:3.5,z:3.6,r:2.1}},alert:!exp,player:{x:exp?-5.2:-3.2,z:exp?3.8:0,mana:60,manaRegen:0,cd:{ember:0,gust:0,pulse:0},face:0,hp:100,stamina:100,regen:0,act:null,guard:false,parryUntil:-1,parryCd:0,stun:0},
      enemy:{x:exp?4.3:3.1,z:exp?4:0,wet:0,markedUntil:0,face:PI,hp:hard?200:120,maxHp:hard?200:120,poise:0,stun:0,act:null,delay:.75,turn:0},
      stats:{casts:0,spellHits:0,spellFails:0,spellInterrupted:0,manaSpent:0,discoveries:0,light:0,heavy:0,hits:0,miss:0,damage:0,taken:0,blocks:0,parries:0,dodges:0,guardBreak:0,staggers:0},
      guardPrev:false,events:[],flash:null};
  }
  function log(s,text,type='info'){s.events.unshift({text,type,t:s.t});s.events.length=min(s.events.length,7);s.flash={text,type,t:s.t};}
  function pay(p,n){if(p.stamina+1e-8<n)return false;p.stamina=max(0,p.stamina-n);p.regen=.7;return true;}
  function startAttack(s,i){const p=s.player,a=attack[i];if(!pay(p,a.cost)){log(s,'Stamina tidak cukup','warn');return false;}p.face=angle(p,s.enemy);p.act={kind:'attack',i,time:0,face:p.face,hit:false,queued:false};s.stats[i===3?'heavy':'light']++;p.guard=false;return true;}
  function stagger(s,seconds){const e=s.enemy;e.act=null;e.stun=max(e.stun,seconds);e.poise=0;e.delay=.35;s.stats.staggers++;}
  function obj(s,k){return k==='enemy'?s.enemy:s.world[k];}
  function targetValid(s,k){return k==='enemy'?s.enemy.hp>0:s.mode==='expedition'&&['wick','panel'].includes(k);}
  function wet(e,s){return e.wet>s.t;}
  function cast(s,k,target){const p=s.player,v=spells[k];
    if(!v||!targetValid(s,target)){log(s,'Pilih sasaran yang tersedia','warn');return false;}
    if(p.cd[k]>0){log(s,'Sihir belum siap','warn');return false;}
    if(p.mana+1e-8<v.cost){log(s,'Mana tidak cukup','warn');return false;}
    if(dist(p,obj(s,target))>v.reach){log(s,'Sasaran di luar jangkauan','warn');return false;}
    p.mana=max(0,p.mana-v.cost);p.manaRegen=1.4;p.cd[k]=v.cd;p.guard=false;p.face=angle(p,obj(s,target));
    p.act={kind:'spell',spell:k,target,time:0,face:p.face,hit:false};s.stats.casts++;s.stats.manaSpent+=v.cost;
    log(s,'Merapal '+v.name);return true;
  }
  function spellHit(s,a){const p=s.player,k=a.spell,v=spells[k],target=a.target,o=obj(s,target),e=s.enemy,w=s.world;
    let good=false,text='Tidak ada reaksi';
    if(!targetValid(s,target)||dist(p,o)>v.reach||Math.abs(delta(angle(p,o),a.face))>.85){text='Sasaran keluar dari arah / jangkauan';}
    else if(target==='wick'){
      if(k==='gust'&&!o.lit){o.dryUntil=s.t+12;good=true;text='Sumbu kering selama 12 detik';}
      if(k==='ember'&&!o.lit){if(o.dryUntil>s.t){o.lit=true;good=true;s.stats.discoveries++;text='Suar menyala! Cahaya mencapai panel.';}else text='Sumbu basah. Coba keringkan dahulu.';}
      if(o.lit&&!good)text='Suar sudah menyala';
      if(k==='pulse'&&!o.lit)text='Denyut: sumbu menyimpan air, bukan mana.';
    }else if(target==='panel'){
      if(k==='pulse'&&!o.revealed){o.revealed=true;good=true;s.stats.discoveries++;text='Ukiran tersembunyi terbaca.';}
      else text=o.revealed?'Panel telah terbaca. Dekati dan periksa.':'Ukiran tidak bereaksi; rasakan aliran mana.';
    }else if(target==='enemy'){
      s.alert=true;
      if(k==='ember'){const dmg=wet(e,s)?10:20;e.hp=max(0,e.hp-dmg);e.poise+=8;s.stats.damage+=dmg;good=true;text='Bara '+dmg+(wet(e,s)?' (basah)':' damage');}
      if(k==='gust'){e.poise+=16;e.wet=0;const safe=!e.act||e.act.time>=monster[e.act.kind].wind+monster[e.act.kind].active;
        if(safe){let th=angle(p,e);move(e,cos(th),sin(th),1.35,1);text='Hembus: lawan terdorong';}else text='Hembus: lawan menahan dorongan';good=true;}
      if(k==='pulse'){e.markedUntil=s.t+6;good=true;text='Celah terbaca: tebasan berikut +12 poise';}
      if(e.hp<=0){e.act=null;e.stun=0;}
      else if(e.poise>=100)stagger(s,1.15);
    }
    s.stats[good?'spellHits':'spellFails']++;s.effect={x:o.x,z:o.z,sx:p.x,sz:p.z,spell:k,t:s.t,good};log(s,text,good?'good':'warn');
  }
  function interact(s){if(s.mode!=='expedition')return;const p=s.player,w=s.world;
    if(dist(p,w.panel)<=1.7){if(!w.wick.lit||!w.panel.revealed){log(s,'Panel memerlukan cahaya dan ukiran terbaca','warn');return;}
      if(!w.panel.unlocked){w.panel.unlocked=true;s.stats.discoveries++;log(s,'Pintu air terbuka. Tuju gerbang utara!','good');}}
    else if(dist(p,w.gate)<=1.7){if(w.panel.unlocked){s.result='escape';log(s,'Ekspedisi berhasil!','good');}else log(s,'Gerbang masih tertutup','warn');}
    else log(s,'Dekati panel atau gerbang untuk memeriksa','info');
  }
  function enemyStart(s,k){const e=s.enemy;e.face=angle(e,s.player);e.act={kind:k,time:0,face:e.face,origin:{x:e.x,z:e.z},hit:false};}
  function resolveEnemy(s,a){const p=s.player,e=s.enemy,v=monster[a.kind];
    const hit=a.kind==='charge'?lineHit(a.origin,a.face,p,v.reach,v.width):arcHit(a.origin,a.face,p,v.reach,v.arc);
    if(!hit){log(s,'Serangan musuh meleset','good');return;}
    if(p.act?.kind==='dodge'&&p.act.time>=.07&&p.act.time<=.25){s.stats.dodges++;log(s,'Perfect dodge','good');return;}
    const source=a.kind==='charge'?a.origin:e;
    const front=Math.abs(delta(angle(p,source),p.face))<=1.22;
    const damage=Math.round(v.dmg*(s.mode==='hard'?1.4:1));
    if(p.guard&&front&&v.parry&&s.t<=p.parryUntil){s.stats.parries++;stagger(s,1.10);log(s,'Parry! Musuh terbuka','good');return;}
    if(p.guard&&front){if(pay(p,v.cost)){s.stats.blocks++;const chip=Math.ceil(damage*.2);p.hp=max(0,p.hp-chip);s.stats.taken+=chip;log(s,'Block: -'+chip+' HP','good');return;}
      p.stamina=0;p.guard=false;p.regen=.7;p.stun=.75;s.stats.guardBreak++;log(s,'Guard pecah!','warn');}
    else{p.stun=.26;log(s,'Terkena serangan: -'+damage+' HP','warn');}
    p.hp=max(0,p.hp-damage);s.stats.taken+=damage;if(p.act?.kind==='spell'&&!p.act.hit)s.stats.spellInterrupted++;p.act=null;
  }
  function move(a,x,z,speed,dt){const n=hypot(x,z);if(n<1e-6)return;const f=1/max(1,n);a.x+=x*f*speed*dt;a.z+=z*f*speed*dt;bound(a);}
  function separation(p,e){let d=dist(p,e);if(d>=.98)return;const t=d<.001?0:angle(e,p);p.x=e.x+cos(t)*.98;p.z=e.z+sin(t)*.98;bound(p);}
  function tick(s,u={},dt=1/120){if(s.result)return;const p=s.player,e=s.enemy;s.t+=dt;
    const x=clamp(u.x||0,-1,1),z=clamp(u.z||0,-1,1),moving=hypot(x,z)>.05,guard=!!u.guard;
    const rising=guard&&!s.guardPrev;s.guardPrev=guard;if(!guard)p.parryUntil=-1;
    p.manaRegen=max(0,p.manaRegen-dt);for(const k in p.cd)p.cd[k]=max(0,p.cd[k]-dt);
    if(e.hp>0&&dist(e,s.world.pool)<=s.world.pool.r)e.wet=s.t+3;
    if(e.hp>0&&dist(p,e)<4.1)s.alert=true;
    p.parryCd=max(0,p.parryCd-dt);p.regen=max(0,p.regen-dt);p.stun=max(0,p.stun-dt);e.stun=max(0,e.stun-dt);
    if(p.stun<=0){
      if(p.act?.kind==='attack'&&u.light&&p.act.i<2&&p.act.time>=attack[p.act.i].wind+attack[p.act.i].active)p.act.queued=true;
      if(!p.act){p.guard=guard;p.face=angle(p,e);
        if(guard){if(rising&&p.parryCd<=0&&pay(p,7)){p.parryUntil=s.t+.17;p.parryCd=.65;}}
        else if(u.dodge){if(pay(p,24)){let th=moving?atan2(z,x):p.face+PI;p.act={kind:'dodge',time:0,face:th};p.guard=false;}}
        else if(u.spell)cast(s,u.spell,u.target||s.target);else if(u.heavy&&e.hp>0){s.alert=true;startAttack(s,3);}else if(u.light&&e.hp>0){s.alert=true;startAttack(s,0);}
        else if(u.interact)interact(s);
      }else p.guard=false;
      if(!p.act){move(p,x,z,p.guard?1.65:3.5,dt);}
      else if(p.act.kind==='dodge'){
        const a=p.act;a.time+=dt;move(p,cos(a.face),sin(a.face),7.6,dt);if(a.time>=.40)p.act=null;
      }else if(p.act.kind==='spell'){const a=p.act,v=spells[a.spell];a.time+=dt;if(a.time>=v.wind&&!a.hit){a.hit=true;spellHit(s,a);}if(a.time>=end(v))p.act=null;
      }else{
        const a=p.act,v=attack[a.i];a.time+=dt;
        if(a.time>=v.wind&&!a.hit){a.hit=true;if(arcHit(p,a.face,e,v.reach,v.arc)){
          e.hp=max(0,e.hp-v.dmg);e.poise+=v.poise+(e.markedUntil>s.t?12:0);e.markedUntil=0;s.stats.hits++;s.stats.damage+=v.dmg;log(s,v.name+' +'+v.dmg,'hit');
          if(e.poise>=100&&e.hp>0){stagger(s,1.15);log(s,'Keseimbangan musuh runtuh!','good');}
        }else{s.stats.miss++;log(s,'Di luar jangkauan','info');}}
        if(a.time>=end(v)){p.act=null;if(a.queued&&a.i<2)startAttack(s,a.i+1);}
      }
      if(p.guard){p.stamina=max(0,p.stamina-4*dt);p.regen=.7;if(p.stamina<=0){p.guard=false;p.parryUntil=-1;}}
    }else {p.guard=false;p.act=null;}
    if(!p.act&&!p.guard&&p.stun<=0&&p.regen<=0)p.stamina=min(100,p.stamina+24*dt);
    if(!p.act&&!p.guard&&p.stun<=0&&p.manaRegen<=0)p.mana=min(60,p.mana+8*dt);
    if(s.result)return;
    if(e.hp<=0&&s.mode!=='expedition'){s.result='win';log(s,'Menang!','good');return;}
    if(e.hp>0&&s.alert&&e.stun<=0){if(e.act){const a=e.act,v=monster[a.kind];a.time+=dt;
        if(a.time>=v.wind&&!a.hit){a.hit=true;resolveEnemy(s,a);if(a.kind==='charge'&&e.act===a){e.x=a.origin.x+cos(a.face)*v.reach;e.z=a.origin.z+sin(a.face)*v.reach;bound(e);}}
        if(e.act===a&&a.time>=end(v)){e.act=null;e.delay=.42;}
      }else{e.delay=max(0,e.delay-dt);e.face=angle(e,p);const d=dist(e,p);
        if(e.delay<=0&&d<=5.65){const k=d>3.15?'charge':(e.turn%3===1?'sweep':e.turn%3===2?'charge':'bite');e.turn++;enemyStart(s,k);}
        else if(d>1.75)move(e,cos(e.face),sin(e.face),1.8,dt);
      }}
    if(e.hp>0)separation(p,e);
    if(p.hp<=0){s.result='lose';log(s,'Tumbang. Pelajari pola dan coba lagi.','warn');}
  }
  function advance(s,u,seconds){const n=Math.max(1,Math.ceil(seconds*120));for(let i=0;i<n;i++)tick(s,i===0?u:{...u,light:false,heavy:false,dodge:false,spell:null,interact:false},seconds/n);}
  return {R,attack,monster,spells,make,tick,advance,arcHit,lineHit,enemyStart,dist,angle,delta,end,targetValid,wet};
})();
if(typeof module!=='undefined')module.exports=Combat;
