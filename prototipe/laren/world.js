'use strict';
// Shared Laren model. No browser, filesystem, or network dependency.
// Combat tables and hit geometry are imported unchanged from G5/G4.
const Laren = (()=>{
  const C=typeof require==='function'?require('./combat.js'):Combat;
  const {hypot,cos,sin,atan2,min,max,PI}=Math, DT=1/60;
  const clamp=(v,a,b)=>max(a,min(b,v)), dist=C.dist, angle=C.angle;
  const at=(x,z)=>({x,z});
  const places={child:{...at(-4,5.5),name:'Perahu ketiga'},launch:{...at(-.8,3.5),name:'Kisi air'},mentor:{...at(-7,6),name:'Meja latihan'},wood:{...at(-9,5),name:'Rak kayu'},bench:{...at(-8,3.6),name:'Bengkel'},south:{...at(0,3),name:'Papan Balai selatan'},north:{...at(0,-3.6),name:'Papan Balai utara'},wick:{...at(-4,-4.8),name:'Sumbu suar'},panel:{...at(-2,-6.2),name:'Panel ukiran'},gate:{...at(-2,-8.0),name:'Pintu air'},cache:{...at(-2,-9.7),name:'Batu penanda'},pool:{...at(7,-3.8),name:'Kolam',r:1.6},watch:{...at(4,-4.5),name:'Jejak tanduk'},cargo:{...at(-5,4.5),name:'Gudang kurir'}};
  const roles={explorer:'Penjelajah',artisan:'Perajin',guardian:'Pengawal',merchant:'Pedagang'};
  const stats={agility:'Kelincahan',vitality:'Ketahanan',mind:'Kendali mana',craft:'Keahlian alat'};
  const thresholds=[0,40,90,150,220];
  const keys=['light','heavy','dodge','jump','ember','gust','pulse','interact','dry','ignite','rub','learn','paper','report','verify','repair','gather','craft','role','train','cargo','deliver','observe','rest'];
  function enemy(){return {x:7,z:-6,face:PI,hp:120,maxHp:120,poise:0,act:null,stun:0,delay:.5,turn:0,wet:0,markedUntil:0,patrol:0,target:null,state:'patrol',downAt:0,credit:{}}}
  function make(){return {version:1,t:0,next:1,players:{},pub:{boat:{name:'Aldren',seal:'gandum'},first:null,verified:null,repaired:null,gate:false,lit:false,dryUntil:0,revealed:false,history:[]},enemy:enemy(),dirty:true,rev:0};}
  function newPlayer(w,name,id){const p={id,name:String(name||'Penjelajah').replace(/[^\p{L}\p{N} _-]/gu,'').trim().slice(0,18)||'Penjelajah',x:-4,z:7,y:0,vy:0,ground:true,face:-PI/2,hp:100,stamina:100,mana:60,regen:0,exhausted:false,manaRegen:0,cd:{ember:0,gust:0,pulse:0},act:null,guard:false,guardPrev:false,parryUntil:-1,parryCd:0,stun:0,level:1,xp:0,points:0,attrs:{agility:0,vitality:0,mind:0,craft:0},role:null,mastery:{explorer:0,artisan:0,guardian:0,merchant:0},known:false,bag:{wood:0,kit:0,coins:0,cargo:0},earned:{},proof:{north:false,south:false},trace:null,safe:{x:-4,z:7},lastSeq:0,move:{x:0,z:0,run:false,guard:false},seen:w.t,online:true,events:[],target:'wick',metrics:{falls:0,deaths:0,casts:0,manaSpent:0,spellHits:0,interrupts:0,parries:0,dodges:0,blocks:0,guardBreak:0,hits:0,miss:0,damage:0,taken:0,retreats:0}};w.players[id]=p;dirty(w);return p;}
  function dirty(w){w.dirty=true;w.rev++;}
  const caps=p=>({hp:100+12*p.attrs.vitality,stamina:100+12*p.attrs.agility,mana:60+12*p.attrs.mind});
  function tell(w,p,msg){p.events.unshift({t:w.t,text:msg});p.events.length=min(p.events.length,8);}
  function event(w,type,p){w.pub.history.push({type,id:p.id,name:p.name,t:+w.t.toFixed(2)});dirty(w);}
  function award(w,p,key,xp,coins=0,role=null){if(p.earned[key])return false;p.earned[key]=true;p.xp+=xp;p.bag.coins+=coins;if(role)p.mastery[role]++;let old=p.level;p.level=thresholds.reduce((n,v,i)=>p.xp>=v?i+1:n,1);p.points+=p.level-old;tell(w,p,`+${xp} XP${coins?' · +'+coins+' keping':''}${p.level>old?' · Level '+p.level+'! Poin latihan tersedia.':''}`);dirty(w);return true;}
  function close(p,k,r=1.65){return places[k]&&dist(p,places[k])<=r&&p.ground;}
  function tide(w,z){return ((w.t+(z<0?1.2:0))%12)>=8;}
  function floor(w,x,z){let a=Math.abs(z);if(a>=1.7)return 'shore';if(Math.abs(x+7)<=1.12)return 'bridge';if(w.pub.repaired&&Math.abs(x)<=1.05)return 'rope';if(Math.abs(x)<=.90&&a<=.36)return 'island';if(Math.abs(x)<=.90&&a>=.69&&a<=1.34&&!tide(w,z))return 'stone';return 'water';}
  function pay(p,n){if(p.stamina+1e-8<n)return false;p.stamina=max(0,p.stamina-n);p.regen=.7;return true;}
  function startJump(w,p){if(p.ground&&pay(p,p.role==='explorer'?6:8)){p.ground=false;p.vy=4.6;p.y=.02;return true;}return false;}
  function movePlayer(w,p,x,z,speed,dt){let n=max(1,hypot(x,z)),oldZ=p.z;p.x=clamp(p.x+x/n*speed*dt,-11,11);p.z=clamp(p.z+z/n*speed*dt,-10.3,9);
    // Fence at north bank of gate; only the opened central passage is walkable.
    if(oldZ>-8.35&&p.z<=-8.35&&(!w.pub.gate||Math.abs(p.x+2)>1.1))p.z=-8.34;
    if(oldZ<-8.35&&p.z>=-8.35&&Math.abs(p.x+2)>1.1)p.z=-8.36;
    const a=floor(w,p.x,p.z);if(p.ground&&a==='water'){p.ground=false;p.vy=0;}
  }
  function land(w,p,dt){if(!p.ground){p.vy-=17*dt;p.y+=p.vy*dt;if(p.y>0||p.vy>0)return;p.y=0;p.vy=0;p.ground=true;}
    const kind=floor(w,p.x,p.z),side=p.z>0?'south':'north';
    if(kind==='water'){p.x=p.safe.x;p.z=Math.sign(p.safe.z)*Math.max(2.1,Math.abs(p.safe.z));
      // A held direction is still the same failed attempt until released or redirected.
      p.riverHold=p.move.z*p.z<0?Math.sign(p.move.z):0;
      p.y=0;p.vy=0;p.ground=true;p.trace=null;p.act=null;p.metrics.falls++;tell(w,p,'Arus membawa kembali ke tepi. Amati batu dan buih.');dirty(w);return;}
    if(kind==='bridge'||kind==='rope'){if(!p.trace)p.trace={from:p.safe.z>0?'south':'north',via:kind};else p.trace.via=kind;}
    if(kind==='island'){if(!p.trace)p.trace={from:p.safe.z>0?'south':'north',via:'island'};else if(p.trace.via==='stone')p.trace.via='island';}
    if(kind==='stone'){if(!p.trace)p.trace={from:p.safe.z>0?'south':'north',via:'stone',stone:true};else p.trace.stone=true;}
    if(kind==='shore'){
      if(p.trace&&p.trace.from!==side){if(p.trace.via==='island'&&p.trace.stone){p.proof[side]=true;award(w,p,'stone-'+side,20,0,'explorer');tell(w,p,'Bukti lintasan '+side+' tercatat.');dirty(w);}
        else if(p.trace.via==='bridge')award(w,p,'bridge',10,0,'explorer');else if(p.trace.via==='rope')award(w,p,'rope',12,0,'explorer');}
      p.trace=null;p.safe={x:p.x,z:p.z};
    }
  }
  function begin(w,p,kind,extra={}){p.act={kind,time:0,hit:false,...extra};p.guard=false;}
  const inField=p=>p.z<-2.2&&p.x>2.2&&dist(p,at(7,-5.7))<=5.2;
  function startAttack(w,p,i){const a=C.attack[i];if(!inField(p)||w.enemy.hp<=0||!pay(p,a.cost))return false;p.face=angle(p,w.enemy);begin(w,p,'attack',{i,face:p.face,queued:false});return true;}
  function stagger(e,n){e.act=null;e.stun=max(e.stun,n);e.poise=0;e.delay=.35;}
  function hurt(w,p,e,n){p.hp=max(0,p.hp-n);p.metrics.taken+=n;if(p.act?.kind==='spell'&&!p.act.hit)p.metrics.interrupts++;p.act=null;p.guard=false;p.stun=.26;dirty(w);if(p.hp<=0){p.lastDeathAt=w.t;p.metrics.deaths=(p.metrics.deaths||0)+1;const cap=caps(p);Object.assign(p,{x:-4,z:7,y:0,vy:0,ground:true,safe:{x:-4,z:7},trace:null,hp:cap.hp,stamina:cap.stamina,mana:cap.mana,act:null,stun:1});tell(w,p,'Tumbang. Kembali ke Gerbang Gandum; bukti dan XP tetap ada.');return true;}return false;}
  function target(w,k){return k==='enemy'?w.enemy:places[k];}
  function damageEnemy(w,p,damage,poise){const e=w.enemy;if(e.hp<=0)return;e.hp=max(0,e.hp-damage);e.poise+=poise;e.credit[p.id]=true;p.metrics.damage+=damage;if(e.hp<=0){e.act=null;e.stun=0;e.downAt=w.t;e.state='down';for(const id of Object.keys(e.credit)){const q=w.players[id];if(q)award(w,q,'defeat',25,3,'guardian');}dirty(w);}
    else if(e.poise>=100)stagger(e,1.15);}
  function cast(w,p,k,kTarget){const a=C.spells[k],o=target(w,kTarget);if(!p.known){tell(w,p,'Pelajari teknik di meja latihan, atau gunakan alat biasa.');return false;}
    if(!a||!['wick','panel','enemy'].includes(kTarget)||!o||(kTarget==='enemy'&&(o.hp<=0||!inField(p)))||dist(p,o)>a.reach||p.cd[k]>0||p.mana<a.cost)return false;
    p.mana-=a.cost;p.manaRegen=1.4;p.cd[k]=a.cd;p.face=angle(p,o);begin(w,p,'spell',{spell:k,target:kTarget,face:p.face});p.metrics.casts++;p.metrics.manaSpent+=a.cost;dirty(w);tell(w,p,'Merapal '+a.name);return true;}
  function spellHit(w,p,a){const o=target(w,a.target),v=C.spells[a.spell],e=w.enemy,b=w.pub,k=a.spell;if(!o||dist(p,o)>v.reach||Math.abs(C.delta(angle(p,o),a.face))>.85)return;let good=false;
    if(a.target==='wick'){if(k==='gust'&&!b.lit){b.dryUntil=w.t+12;good=true;tell(w,p,'Sumbu kering selama 12 detik.');}
      if(k==='ember'&&!b.lit&&b.dryUntil>w.t){b.lit=true;good=true;tell(w,p,'Suar menyala.');}else if(k==='ember'&&!b.lit)tell(w,p,'Sumbu masih basah.');}
    if(a.target==='panel'&&k==='pulse'){if(!b.revealed){b.revealed=true;good=true;tell(w,p,'Ukiran terbaca.');}else tell(w,p,'Ukiran sudah terbaca.');}
    if(a.target==='enemy'&&e.hp>0&&inField(p)){if(k==='ember'){damageEnemy(w,p,e.wet>w.t?10:20,8);good=true;}
      if(k==='gust'){damageEnemy(w,p,0,16);e.wet=0;if(!e.act||e.act.time>=C.monster[e.act.kind].wind+C.monster[e.act.kind].active){const th=angle(p,e);e.x=clamp(e.x+cos(th)*1.35,3.4,10.6);e.z=clamp(e.z+sin(th)*1.35,-7.8,-2.5);}good=true;}
      if(k==='pulse'){e.markedUntil=w.t+6;good=true;}}
    if(good){p.metrics.spellHits++;dirty(w);}
  }
  function toolHit(w,p,a){const b=w.pub,k=a.tool;if(!close(p,a.target))return;
    if(k==='dry'&&!b.lit){b.dryUntil=w.t+18;tell(w,p,'Kain mengeringkan sumbu selama 18 detik.');dirty(w);}
    if(k==='ignite'&&!b.lit){if(b.dryUntil>w.t){b.lit=true;tell(w,p,'Batu api menyalakan suar.');dirty(w);}else tell(w,p,'Keringkan sumbu dahulu.');}
    if(k==='rub'){if(b.lit&&!b.revealed){b.revealed=true;tell(w,p,'Cahaya dan gosokan arang mengungkap ukiran.');dirty(w);}else if(!b.lit)tell(w,p,'Perlu cahaya untuk membaca ukiran.');}
  }
  function interact(w,p,k){const b=w.pub;if(!close(p,k)){tell(w,p,'Dekati sasaran.');return false;}
    if(k==='child'){award(w,p,'paper-seen',10);tell(w,p,'“Kakakku cuma melipat dua.” Perahu biru bercap '+b.boat.seal+' dari '+b.boat.name+'.');return true;}
    if(k==='panel'){if(!b.lit||!b.revealed){tell(w,p,'Panel perlu cahaya dan ukiran terbaca.');return false;}if(!b.gate){b.gate=true;event(w,'Pintu air dibuka',p);}award(w,p,'panel',15,0,'explorer');tell(w,p,'Pintu air terbuka. Ada batu penanda di baliknya.');return true;}
    if(k==='cache'){if(!b.gate)return false;award(w,p,'cache',25,2,'explorer');tell(w,p,'Batu penanda: catat arah pulang atau pilih pekerjaan baru.');return true;}
    if(k==='gate'){tell(w,p,b.gate?'Pintu terbuka, berjalanlah melewati celah.':'Pintu tertutup. Periksa panel.');return true;}
    if(k==='watch')return perform(w,p,'observe');
    if(k==='south'||k==='north'){tell(w,p,b.repaired?'Jalur aman berkat '+b.repaired.name:b.first?'Penemu: '+b.first.name+' · '+(b.verified?'arah balik sah':'butuh bukti arah balik'):'Papan kosong: lintasan lama bukan bukti jalur baru.');return true;}
    if(k==='wick'){tell(w,p,b.lit?'Suar menyala':b.dryUntil>w.t?'Sumbu kering':'Sumbu basah; kain atau Hembus dapat membantu.');return true;}
    if(k==='mentor'){tell(w,p,'Pilih profesi, belajar sihir jika ingin, atau pakai poin atribut.');return true;}
    if(['wood','bench','cargo','launch','enemy'].includes(k))tell(w,p,'Pilih aksi pada tombol sasaran.');
    return false;
  }
  // Shared worlds collect eligible submissions for 18 server steps. Local games settle immediately.
  const CREDIT_TICKS=18;
  const claims={
    report:{slot:'first',label:'Penemu pertama',key:'first',coins:5,role:'explorer'},
    verify:{slot:'verified',label:'Arah balik diperiksa',key:'verify',coins:4,role:'explorer'},
    repair:{slot:'repaired',label:'Jalur diperkuat',key:'repair',coins:4,role:'artisan'}
  };
  function submit(w,p,k){
    const b=w.pub,spec=claims[k];
    if(k==='report' && (!close(p,'north')||!p.proof.north))return false;
    if(k==='verify' && (!close(p,'south')||!b.first||!p.proof.south))return false;
    if(k==='repair' && (!close(p,'south')||!b.verified||p.bag.kit<1))return false;
    if(b[spec.slot]){
      tell(w,p,'Sudah tercatat: '+b[spec.slot].name+'. Bukti pribadimu tetap ada.');
      return k!=='repair';
    }
    const pending=w.pendingClaims??={};
    const batch=pending[k]??={left:w.shared?CREDIT_TICKS:0,ids:[]};
    if(batch.ids.includes(p.id))return true;
    if(k==='repair' && batch.draw===undefined)batch.draw=w.kitDraw??0;
    batch.ids.push(p.id);
    if(!batch.left)settle(w,k);
    else tell(w,p,'Balai sedang memeriksa kontribusi bersama…');
    dirty(w);
    return true;
  }
  function settle(w,k){
    const batch=w.pendingClaims[k],spec=claims[k];
    delete w.pendingClaims[k];
    if(w.pub[spec.slot])return;
    const people=batch.ids.map(id=>w.players[id]).filter(p=>p&&(k!=='repair'||p.bag.kit>0));
    if(!people.length)return;
    people.sort((a,b)=>a.id.localeCompare(b.id));
    // Store the draw with the batch, so recovery cannot select a different donor.
    const donor=k==='repair'?people[Math.floor((batch.draw??0)*people.length)]:null;
    if(donor)donor.bag.kit--;
    const members=people.map(({id,name})=>({id,name}));
    const record={id:members.length===1?members[0].id:null,name:members.map(m=>m.name).join(' & '),
      members,t:w.t,...(donor?{kitBy:donor.id}:{})};
    w.pub[spec.slot]=record;
    w.pub.history.push({...record,type:spec.label});
    for(const q of people){
      const coins=donor&&donor!==q?0:spec.coins;
      award(w,q,spec.key,20,coins,spec.role);
      tell(w,q,spec.label+(people.length>1?' bersama':'')+' · +20 XP'+
        (donor?(q===donor?' · kitmu dipakai (+4 keping)':' · kitmu tetap ada'):''));
    }
    dirty(w);
  }
  function processClaims(w){
    if(!w.pendingClaims)return;
    for(const k of Object.keys(w.pendingClaims)){
      if(--w.pendingClaims[k].left<=0)settle(w,k);
    }
    if(!Object.keys(w.pendingClaims).length)delete w.pendingClaims;
  }
  function perform(w,p,k,val,targetKey){const b=w.pub;if(!p.ground||p.stun>0)return false;
    if(k==='light'){if(p.act?.kind==='attack'&&p.act.i<2&&p.act.time>=C.attack[p.act.i].wind+C.attack[p.act.i].active){p.act.queued=true;return true;}if(p.act)return false;return startAttack(w,p,0);}
    if(p.act||p.move.guard)return false;p.guard=false;
    if(k==='heavy')return startAttack(w,p,3);
    if(k==='jump')return startJump(w,p);
    if(k==='dodge'){if(!pay(p,24))return false;const m=p.move,th=hypot(m.x,m.z)>.05?atan2(m.z,m.x):p.face+PI;begin(w,p,'dodge',{face:th});return true;}
    if(['ember','gust','pulse'].includes(k))return cast(w,p,k,targetKey||p.target);
    if(k==='interact')return interact(w,p,targetKey);
    if(['dry','ignite','rub'].includes(k)){let t=k==='rub'?'panel':'wick';if(!close(p,t))return false;begin(w,p,'tool',{tool:k,target:t});tell(w,p,k==='dry'?'Mengeringkan dengan kain…':k==='ignite'?'Memantik batu api…':'Menggosok ukiran…');return true;}
    if(k==='paper'&&close(p,'launch')){if(!['gandum','daun','bintang'].includes(val))return false;if(tide(w,1)){tell(w,p,'Kisi tertutup air. Tunggu surut.');return false;}if(p.earned['paper-sent'])return false;b.boat={name:p.name,seal:val};award(w,p,'paper-sent',10);event(w,'Perahu dikirim',p);return true;}
    if(k==='learn'&&close(p,'mentor')){if(p.known)return false;p.known=true;award(w,p,'magic',10);tell(w,p,'Bara, Hembus, Denyut dipelajari.');return true;}
    if(k==='role'&&close(p,'mentor')&&Object.hasOwn(roles,val)){p.role=val;dirty(w);tell(w,p,'Fokus profesi: '+roles[val]);return true;}
    if(k==='train'&&close(p,'mentor')&&Object.hasOwn(stats,val)&&p.points>0&&p.attrs[val]<2){const old=caps(p);p.attrs[val]++;p.points--;const cap=caps(p);p.hp+=cap.hp-old.hp;p.stamina+=cap.stamina-old.stamina;p.mana+=cap.mana-old.mana;dirty(w);tell(w,p,'Latihan '+stats[val]+' meningkat.');return true;}
    if(k==='rest'&&close(p,'mentor')){const cap=caps(p);p.hp=cap.hp;p.stamina=cap.stamina;p.mana=cap.mana;dirty(w);return true;}
    if(k==='gather'&&close(p,'wood')&&p.bag.wood<4&&!p.earned.wood){p.bag.wood+=3;award(w,p,'wood',10,0,'artisan');return true;}
    if(k==='craft'&&close(p,'bench')){const cost=p.role==='artisan'||p.attrs.craft>0?1:2;if(p.bag.kit||p.bag.wood<cost)return false;p.bag.wood-=cost;p.bag.kit=1;award(w,p,'craft',15,0,'artisan');dirty(w);tell(w,p,'Kit tali siap.');return true;}
    if(Object.hasOwn(claims,k))return submit(w,p,k);
    if(k==='cargo'&&close(p,'cargo')&&!p.earned.delivery&&!p.bag.cargo){p.bag.cargo=1;dirty(w);tell(w,p,'Bawa paket ke papan utara; sprint lebih lambat.');return true;}
    if(k==='deliver'&&close(p,'north')&&p.bag.cargo&&!p.earned.delivery){p.bag.cargo=0;award(w,p,'delivery',20,p.role==='merchant'?5:3,'merchant');return true;}
    if(k==='observe'&&close(p,'watch')){award(w,p,'observe',10,0,'guardian');tell(w,p,'Tanduk menggaruk tanah sebelum menyeruduk; keluar dari kebun untuk mundur.');return true;}
    tell(w,p,'Syarat belum terpenuhi atau pekerjaan sudah selesai.');return false;
  }
  function command(w,p,cmd){if(!cmd||!Number.isSafeInteger(cmd.seq)||cmd.seq<1)return {ok:false,code:'bad-seq'};if(cmd.seq<=p.lastSeq)return {ok:true,duplicate:true,accepted:false};if(cmd.seq!==p.lastSeq+1)return {ok:false,code:'gap'};
    const m=cmd.move||{},finite=x=>typeof x==='number'&&Number.isFinite(x)?clamp(x,-1,1):0;p.move={x:finite(m.x),z:finite(m.z),run:m.run===true,guard:m.guard===true};p.seen=w.t;p.online=true;p.lastSeq=cmd.seq;
    if(typeof cmd.target==='string'&&(cmd.target==='enemy'||Object.hasOwn(places,cmd.target)))p.target=cmd.target;
    let accepted=false;if(keys.includes(cmd.action))accepted=perform(w,p,cmd.action,cmd.value,p.target);if(cmd.action)dirty(w);return {ok:true,accepted};}
  function tickPlayer(w,p,dt){let cap=caps(p),e=w.enemy;const m={...p.move},active=w.t-p.seen<.40;if(!active){p.move={x:0,z:0,run:false,guard:false};m.x=m.z=0;m.guard=m.run=false;}if(w.t-p.seen>5){p.online=false;p.act=null;p.guard=false;dirty(w);return;}
    if(p.riverHold){
      if(!p.ground||p.act||m.z*p.riverHold<=0)p.riverHold=0;
      else m.z=0;
    }
    p.regen=max(0,p.regen-dt);p.manaRegen=max(0,p.manaRegen-dt);p.parryCd=max(0,p.parryCd-dt);p.stun=max(0,p.stun-dt);for(const k in p.cd)p.cd[k]=max(0,p.cd[k]-dt);
    if(p.stun<=0){const rising=m.guard&&!p.guardPrev;p.guardPrev=m.guard;if(!m.guard)p.parryUntil=-1;
      if(!p.act){p.guard=m.guard&&p.ground&&p.stamina>0;if(p.guard){p.face=angle(p,e);if(rising&&p.parryCd<=0&&pay(p,7)){p.parryUntil=w.t+.17;p.parryCd=.65;}p.stamina=max(0,p.stamina-4*dt);p.regen=.7;}
        let moving=hypot(m.x,m.z)>.05,run=m.run&&moving&&!p.guard&&!p.exhausted&&p.stamina>0&&p.ground;if(moving&&!p.guard)p.face=atan2(m.z,m.x);if(run){p.stamina=max(0,p.stamina-(19-p.attrs.agility*2)*dt);p.regen=.7;if(p.stamina===0)p.exhausted=true;}
        const speed=(p.guard?1.65:run?(p.bag.cargo?4.5:6):3.5)*(p.bag.cargo?.9:1);movePlayer(w,p,m.x,m.z,speed,dt);
      }else{p.guard=false;const a=p.act;a.time+=dt;
        if(a.kind==='dodge'){movePlayer(w,p,cos(a.face),sin(a.face),7.6,dt);if(a.time>=.40)p.act=null;}
        if(a.kind==='attack'){const v=C.attack[a.i];if(a.time>=v.wind&&!a.hit){a.hit=true;if(e.hp>0&&inField(p)&&C.arcHit(p,a.face,e,v.reach,v.arc)){damageEnemy(w,p,v.dmg,v.poise+(e.markedUntil>w.t?12:0));e.markedUntil=0;p.metrics.hits++;}else p.metrics.miss++;}if(a.time>=C.end(v)){p.act=null;if(a.queued&&a.i<2)startAttack(w,p,a.i+1);}}
        if(a.kind==='spell'){const v=C.spells[a.spell];if(a.time>=v.wind&&!a.hit){a.hit=true;spellHit(w,p,a);}if(a.time>=C.end(v))p.act=null;}
        if(a.kind==='tool'){if(a.time>=.85&&!a.hit){a.hit=true;toolHit(w,p,a);}if(a.time>=1.15)p.act=null;}
      }
    }else{p.guard=false;p.act=null;}
    land(w,p,dt);if(!p.act&&!p.guard&&p.stun<=0){if(p.regen<=0)p.stamina=min(cap.stamina,p.stamina+24*dt);if(p.manaRegen<=0)p.mana=min(cap.mana,p.mana+8*dt);if(p.stamina>=30)p.exhausted=false;}
  }
  function stepEnemy(w,dt){const e=w.enemy;if(e.hp<=0){if(w.t-e.downAt>=18){w.enemy=enemy();dirty(w);}return;}
    if(dist(e,places.pool)<=places.pool.r)e.wet=w.t+3;e.stun=max(0,e.stun-dt);if(e.stun>0){e.state='stagger';return;}
    const candidates=Object.values(w.players).filter(p=>p.online&&inField(p));
    const nearest=candidates.sort((a,b)=>dist(e,a)-dist(e,b)||a.id.localeCompare(b.id))[0];
    if(!nearest){if(e.target){const p=w.players[e.target];if(p && !(w.t-p.lastDeathAt<.1)){p.metrics.retreats++;tell(w,p,'Tanduk berhenti mengejar di batas kebun.');}e.target=null;e.act=null;}
      e.state='patrol';if(e.hp<e.maxHp){e.hp=min(e.maxHp,e.hp+8*dt);if(e.hp===e.maxHp){e.poise=0;e.credit={};}}const points=[at(7,-6),at(8.8,-5.1),at(6,-3.7)],goal=points[e.patrol%3];let d=dist(e,goal);if(d<.25)e.patrol++;else{let th=angle(e,goal);e.face=th;e.x+=cos(th)*min(d,dt*1.0);e.z+=sin(th)*min(d,dt*1.0);}return;}
    e.target=nearest.id;
    if(e.act){const a=e.act,v=C.monster[a.kind];a.time+=dt;e.state=a.time<v.wind?'windup':a.time<v.wind+v.active?'active':'recovery';if(a.time>=v.wind&&!a.hit){a.hit=true;let parried=false;
      for(const p of candidates){const hit=a.kind==='charge'?C.lineHit(a.origin,a.face,p,v.reach,v.width):C.arcHit(a.origin,a.face,p,v.reach,v.arc);if(!hit)continue;
        if(p.act?.kind==='dodge'&&p.act.time>=.07&&p.act.time<=.25){p.metrics.dodges++;tell(w,p,'Perfect dodge');continue;}
        const front=Math.abs(C.delta(angle(p,a.origin),p.face))<=1.22;
        if(p.guard&&front&&v.parry&&w.t<=p.parryUntil){p.metrics.parries++;parried=true;tell(w,p,'Parry! Tanduk terbuka.');continue;}
        if(p.guard&&front&&pay(p,Math.ceil(v.cost*(p.role==='guardian'?.8:1)))){p.metrics.blocks++;if(hurt(w,p,e,Math.ceil(v.dmg*.2)))continue;p.stun=0;tell(w,p,'Block: hanya sebagian damage.');continue;}
        const broken=p.guard&&front;if(broken){p.stamina=0;p.regen=.7;p.metrics.guardBreak++;}if(hurt(w,p,e,v.dmg))continue;if(broken)p.stun=.75;tell(w,p,(broken?'Guard pecah! ':'')+'Terkena '+v.name+'; mundur atau baca aba-aba.');}
      if(parried){stagger(e,1.10);return;}if(a.kind==='charge'){e.x=clamp(a.origin.x+cos(a.face)*v.reach,3.4,10.6);e.z=clamp(a.origin.z+sin(a.face)*v.reach,-7.8,-2.5);}}
      if(a.time>=C.end(v)){e.act=null;e.delay=.55;}return;}
    const d=dist(e,nearest);e.face=angle(e,nearest);e.delay=max(0,e.delay-dt);if(e.delay<=0&&d<=5.2){let k=d>3.2?'charge':e.turn%3===0?'bite':e.turn%3===1?'sweep':'charge';e.turn++;e.act={kind:k,time:0,origin:at(e.x,e.z),face:e.face,hit:false};e.state='windup';}else if(d>1.85){e.state='chase';e.x=clamp(e.x+cos(e.face)*1.8*dt,3.4,10.6);e.z=clamp(e.z+sin(e.face)*1.8*dt,-7.8,-2.5);}else e.state='watch';
  }
  function tick(w,dt=DT){w.t+=dt;processClaims(w);for(const p of Object.values(w.players))if(p.online)tickPlayer(w,p,dt);stepEnemy(w,dt);}
  function snapshot(w,id){const p=w.players[id];return {t:w.t,rev:w.rev,pending:w.pendingClaims?Object.keys(w.pendingClaims).filter(k=>w.pendingClaims[k].ids.includes(id)):[],pub:w.pub,enemy:w.enemy,me:p?{...p,move:undefined}:null,others:Object.values(w.players).filter(q=>q.id!==id&&q.online).map(q=>({id:q.id,name:q.name,x:q.x,z:q.z,y:q.y,face:q.face,role:q.role})),tideNorth:tide(w,-1),tideSouth:tide(w,1)};}
  function restore(w){if(w.version!==1)throw Error('unsupported state version');for(const p of Object.values(w.players)){p.online=false;p.move={x:0,z:0,run:false,guard:false};p.guard=false;p.guardPrev=false;p.act=null;p.stun=0;p.vy=0;p.y=0;p.ground=true;if(Math.abs(p.z)<1.7){Object.assign(p,p.safe);p.trace=null;}}w.enemy=enemy();w.dirty=true;return w;}
  function connect(w,id){const p=w.players[id];if(!p)return null;p.online=true;p.seen=w.t;p.move={x:0,z:0,run:false,guard:false};return p;}
  return {C,DT,CREDIT_TICKS,places,roles,stats,thresholds,make,newPlayer,connect,restore,command,tick,snapshot,perform,caps,tide,floor,dist,dirty,award};
})();
if(typeof module!=='undefined')module.exports=Laren;
