'use strict';
const $=id=>document.getElementById(id),view=createView($('world'));
let mode=null,world=null,id=null,state=null,selected='child',near=innerWidth<691,token='',epoch=0,last=0,acc=0,lastUi=0,lastDraw=0,lastLocalSave=0,localOK=true,contextKey='',pending=null,queue=[],keys=new Set(),pointers=new Map(),netNotice='';
let STORAGE='raveldis.laren.v1.world',ACTIVE='raveldis.laren.v1.character';const TOKEN='raveldis.laren.v1.token';
const read=k=>{try{return localStorage.getItem(k)}catch(e){localOK=false;return null}};
const write=(k,v)=>{try{localStorage.setItem(k,v);return true}catch(e){localOK=false;return false}};
const held=k=>keys.has(k)||[...pointers.values()].includes(k);
function movement(){return{x:+held('right')-+held('left'),z:+held('down')-+held('up'),run:held('run'),guard:held('guard')};}
function clear(){keys.clear();pointers.clear();queue.length=0;for(const b of document.querySelectorAll('.held'))b.classList.remove('held');}
function act(action,value){if(!mode||$('helpDialog').hidden===false)return;if(queue.length<5)queue.push({action,value,target:selected});}
function select(k){if(k==='enemy'||Object.hasOwn(Laren.places,k)){selected=k;$('target').value=k;contextKey='';}}
function options(){const all=Object.entries(Laren.places).filter(([k])=>k!=='pool');all.push(['enemy',{name:'Tanduk Kapur'}]);$('target').replaceChildren(...all.map(([k,v])=>{let o=document.createElement('option');o.value=k;o.textContent=v.name;return o}));select(selected);}
function nearest(){if(!state)return[];return Object.entries({...Laren.places,enemy:state.enemy}).filter(([k])=>k!=='pool'&&(k!=='cache'||state.pub.gate)).sort((a,b)=>Laren.dist(state.me,a[1])-Laren.dist(state.me,b[1])).map(([k])=>k);}
let visit = null;
function openTrial() {
  $('start').hidden = true;
  $('trial').hidden = false;
  window.scrollTo(0, 0);
}
function closeReport() {
  $('report').hidden = true;
  $('exportTrial').removeAttribute('href');
  $('milestones').replaceChildren();
  $('summary').replaceChildren();
  $('trialDuration').textContent = '';
}
function startTrial() {
  if (mode || $('trial').hidden) return;
  world = Laren.make();
  id = String(world.next++);
  const p = Laren.newPlayer(world, 'Penjelajah', id);
  visit = observeVisit(p);
  epoch++;
  $('trial').hidden = true;
  begin('local', Laren.snapshot(world, id));
  $('modeBadge').textContent = 'Sesi uji';
}
function showReport(r) {
  const seconds = n => n == null ? '—' : n.toFixed(2).replace('.', ',')+' dtk';
  $('start').hidden = true;
  $('report').hidden = false;
  $('trialDuration').textContent = seconds(r.seconds)+' di perangkat · '+seconds(r.simulationSeconds)+' simulasi';
  const rows = [
    ['Input gerak pertama', seconds(r.first.input)],
    ['Berpindah ≥ 10 cm', seconds(r.first.moved)],
    ['Percobaan aksi pertama', seconds(r.first.attempt)],
    ['Bantuan pertama', seconds(r.first.help)],
    ['Bantuan dibuka', r.help],
    ['Aksi ditolak', r.rejected],
    ['Jatuh ke air', r.falls],
    ['Tumbang', r.deaths],
    ['Mana terpakai', r.manaSpent],
    ['Total XP', r.xp],
    ['Waktu tab tersembunyi', seconds(r.hiddenSeconds)],
    ['Gambar per detik', r.renderedFps ?? '—']
  ];
  $('summary').replaceChildren(...rows.flatMap(([k,v]) => [el('dt', k),el('dd', v)]));
  const titles = {'paper-seen':'Perahu diperiksa','paper-sent':'Perahu dikirim',magic:'Sihir dipelajari',
    bridge:'Jembatan dilintasi',rope:'Jalur tali dilintasi',panel:'Panel dibaca',cache:'Penanda diperiksa',
    'stone-north':'Bukti ke utara','stone-south':'Bukti ke selatan',first:'Temuan dilaporkan',
    verify:'Arah balik disahkan',repair:'Jalur diperbaiki',wood:'Kayu diambil',craft:'Kit dibuat',
    delivery:'Paket diantar',observe:'Jejak diamati',defeat:'Tanduk dikalahkan'};
  const entries = r.milestones.map(m => el('li', seconds(m.seconds)+' · '+(titles[m.key] || m.key)));
  $('milestones').replaceChildren(...(entries.length ? entries : [el('li','Belum ada pencapaian.')]));
  $('exportTrial').href = 'data:application/json;charset=utf-8,'+encodeURIComponent(JSON.stringify(r,null,2));
  window.scrollTo(0,0);
}
$('trialInfo').onclick = openTrial;
$('trialStart').onclick = startTrial;
$('endVisit').onclick = leave;
$('cancelTrial').onclick = () => { $('trial').hidden = true; $('start').hidden = false; };
$('anotherTrial').onclick = () => { closeReport(); openTrial(); };
$('finishTrial').onclick = () => { closeReport(); $('start').hidden = false; window.scrollTo(0,0); };
if (location.hash === '#uji') openTrial();
function saveLocal(){if(world&&!visit){world.dirty=false;write(STORAGE,JSON.stringify(world));write(ACTIVE,id);lastLocalSave=world.t;}}
// Detect the initial input device even when a browser reports a desktop viewport.
function layoutControls(){
 const touch=innerWidth<=690 || window.navigator?.maxTouchPoints>0 ||
   window.matchMedia?.('(any-pointer: coarse)').matches || touchSeen;
 document.body.classList.toggle('forceTouch',!!touch);
 const context=$('context'), anchor=$(touch?'quickMagic':'targetInfo');
 if(anchor.nextElementSibling!==context)anchor.after(context);
}
let touchSeen=false;
addEventListener('resize',layoutControls);
addEventListener('pointerdown',e=>{
 if(e.pointerType==='touch'&&!touchSeen){touchSeen=true;layoutControls();}
});
function begin(m,s){
 layoutControls();
 acc=0;last=lastDraw=lastUi=0;
 document.body.classList.toggle('observing',!!visit);
 $('focusBtn').hidden=!!visit;
 $('stagePanel').hidden=true;
 $('endVisit').hidden=!visit;
 $('zoom').hidden=$('help').hidden=false;
 $('leave').textContent=visit?'Akhiri uji':'Keluar / ganti karakter';
 $('helpDialog').hidden=true;
 window.scrollTo(0,0);
 mode=m;state=s;selected='child';near=innerWidth<691;netNotice='';pending=null;clear();$('start').hidden=true;$('play').hidden=false;$('modeBadge').textContent=m==='server'?'Server · dunia bersama':'Lokal · satu perangkat';$('zoom').textContent=near?'Lihat peta':'Kamera dekat';options();contextKey='';ui();}
function localStart(fresh){try{const slot=$('slot').value;STORAGE='raveldis.laren.v1.world.'+slot;ACTIVE='raveldis.laren.v1.character.'+slot;let saved=read(STORAGE);world=saved?Laren.restore(JSON.parse(saved)):Laren.make();id=read(ACTIVE);if(fresh||!id||!world.players[id]){id=String(world.next++);Laren.newPlayer(world,$('name').value,id);}else Laren.connect(world,id);saveLocal();epoch++;begin('local',Laren.snapshot(world,id));if(!localOK)$('modeBadge').textContent='Lokal · penyimpanan tidak tersedia';}catch(e){$('startError').textContent='Gagal memuat dunia lokal: '+e.message;}}
async function call(p,data,bearer,signal){const r=await fetch(p,{signal,method:data?'POST':'GET',headers:{...(data?{'Content-Type':'application/json'}:{}),...(bearer?{Authorization:'Bearer '+bearer}:{})},...(data?{body:JSON.stringify(data)}:{})});let j=await r.json();if(!r.ok&&p!=='/api/cmd')throw Error(j.error||r.status);return j;}
async function serverStart(fresh) {
  if (mode || $('serverStart').disabled) return;
  if (location.protocol === 'file:') {
    $('startError').textContent = 'Jalankan node server.cjs, lalu buka http://127.0.0.1:8787 untuk multiplayer.';
    return;
  }
  const buttons = ['localStart','newLocal','serverStart','newServer','trialInfo'].map($);
  for (const button of buttons) button.disabled = true;
  $('startError').textContent = 'Menghubungkan…';
  try {
    const b = {name:$('name').value};
    if (!fresh) b.token = read(TOKEN) || undefined;
    const r = await call('/api/join', b, null, AbortSignal.timeout(10000));
    token = r.token;
    const saved = write(TOKEN, token);
    epoch++;
    begin('server',r.state);
    if (!saved) $('modeBadge').textContent='Server · identitas tidak tersimpan';
    netLoop(epoch);
  } catch (e) {
    $('startError').textContent = 'Tidak tersambung: '+e.message;
  } finally {
    for (const button of buttons) button.disabled = false;
  }
}
async function netLoop(ep){while(mode==='server'&&epoch===ep){if(!pending){const a=queue.shift();pending={seq:state.me.lastSeq+1,move:movement(),target:a?.target||selected,...(a?{action:a.action,value:a.value}:{})};}try{const r=await call('/api/cmd',pending,token);if(epoch!==ep||mode!=='server')return;if(r.state)state=r.state;if(r.ok||r.code==='gap'||r.code==='bad-seq'){if(r.code==='gap')netNotice='Urutan input diselaraskan kembali.';else if(pending.action&&!r.accepted&&!r.duplicate)netNotice='Aksi belum dapat dilakukan. Periksa jarak, syarat, dan fase.';else netNotice='';pending=null;}else{netNotice=r.error||'Server menolak permintaan';}}catch(e){if(epoch!==ep||mode!=='server')return;netNotice='Koneksi terputus. Menyambung ulang…';clear();}await new Promise(r=>setTimeout(r,80));}}
function leave(){
 const report=visit?.finish(world.players[id],world.t);
 epoch++;
 if(mode==='local'&&!visit)saveLocal();
 visit=null;
 document.body.classList.remove('observing');
 $('endVisit').hidden=$('zoom').hidden=$('help').hidden=$('helpDialog').hidden=true;
 mode=null;state=null;world=null;clear();pending=null;$('play').hidden=true;$('start').hidden=false;$('modeBadge').textContent='Belum terhubung';$('startError').textContent='';if(report)showReport(report);else window.scrollTo(0,0);}
$('localStart').onclick=()=>localStart(false);$('newLocal').onclick=()=>localStart(true);$('serverStart').onclick=()=>serverStart(false);$('newServer').onclick=()=>serverStart(true);$('leave').onclick=leave;$('target').onchange=e=>{select(e.target.value);e.target.blur();$('world').focus({preventScroll:true});};$('nearest').onclick=()=>select(nearest()[0]);$('quickCycle').onclick=()=>{const list=nearest();select(list[(list.indexOf(selected)+1)%list.length]);};$('world').onpointerdown=e=>{$('world').focus({preventScroll:true});const k=view.pick(e.clientX,e.clientY);if(k)select(k);};$('zoom').onclick=()=>{near=!near;$('zoom').textContent=near?'Lihat peta':'Kamera dekat';};$('focusBtn').onclick=()=>{$('stagePanel').hidden=!$('stagePanel').hidden;};
const guides={5:'Coba suar dengan kain, batu api, dan gosokan arang; pada dunia baru, bandingkan Hembus, Bara, Denyut. Buka pintu dan periksa batu penanda. Tidak perlu melawan Tanduk.',6:'Peroleh 40 XP dari perjalanan (misalnya jembatan, panel dan batu penanda), pulang ke meja latihan, pilih Kelincahan, lalu bandingkan sprint dengan perjalanan pertama.',7:'Pilih perajin di meja latihan; ambil kayu dan buat kit. Alternatif: pedagang menerima paket gudang dan mengirimnya ke Balai utara. Profesi bisa diganti.',8:'Saat surut, lompat dan mendarat pada batu serta pulau tengah menuju utara. Lapor di Balai utara. Uji arah balik di selatan, lalu pasang kit. Pemain berikutnya dapat memakai jalur tanpa menunggu arus.',9:'Amati jejak di tepi kebun. Masuk dari barat, baca sektor dan fase serangan. Keluar dari kebun untuk menghentikan pengejaran. Kalahkan Tanduk hanya bila ingin.',10:'Bebas memilih tujuan. Jejak pemain lain terlihat pada perahu, atlas, dan jalur kurir. Pintu air, bengkel, dan kebun dapat dikunjungi tanpa urutan quest wajib.'};
$('stage').onchange=()=>$('stageText').textContent=guides[$('stage').value];$('stage').onchange();
$('help').onclick=()=>{visit?.openHelp();clear();$('helpDialog').hidden=false;};$('closeHelp').onclick=()=>{$('helpDialog').hidden=true;};
const mapping={w:'up',arrowup:'up',s:'down',arrowdown:'down',a:'left',arrowleft:'left',d:'right',arrowright:'right',shift:'run',f:'guard'},actions={j:'light',k:'heavy',' ':'dodge',c:'jump',e:'interact','1':'ember','2':'gust','3':'pulse'};
addEventListener('keydown',e=>{if(!mode)return;
if(e.key==='Escape'&&document.activeElement===$('target')){$('world').focus({preventScroll:true});clear();return;}
if(['INPUT','SELECT','TEXTAREA'].includes(document.activeElement?.tagName))return;let k=e.code==='Space'?' ':e.key.toLowerCase();if(k==='escape'){
 clear();$('helpDialog').hidden=true;return;
}
if(k===' '&&$('helpDialog').hidden)e.preventDefault();
if(k==='h'&&!e.repeat&&$('helpDialog').hidden){$('help').onclick();return;}
if(!$('helpDialog').hidden)return;if(k==='q'){e.preventDefault();if(!e.repeat){let list=nearest();select(list[(list.indexOf(selected)+1)%list.length]);}return;}if(mapping[k]){e.preventDefault();keys.add(mapping[k]);}else if(actions[k]){e.preventDefault();if(!e.repeat)act(actions[k]);}});addEventListener('keyup',e=>{keys.delete(mapping[e.key.toLowerCase()]);});addEventListener('blur',clear);document.addEventListener('visibilitychange',()=>{visit?.visibility(document.hidden);if(document.hidden)clear();});
for(const b of document.querySelectorAll('[data-hold]')){b.onpointerdown=e=>{if(!mode)return;e.preventDefault();b.setPointerCapture(e.pointerId);pointers.set(e.pointerId,b.dataset.hold);b.classList.add('held');};const end=e=>{pointers.delete(e.pointerId);b.classList.remove('held');};b.onpointerup=b.onpointercancel=b.onlostpointercapture=end;}
for(const b of document.querySelectorAll('[data-act]'))b.onclick=()=>act(b.dataset.act);
function el(tag,txt,cls){const e=document.createElement(tag);if(txt!=null)e.textContent=txt;if(cls)e.className=cls;return e;}
function contextButtons(p,b){const k=selected,list=[];const add=(label,a,v=null,ok=true)=>list.push({label,a,v,ok});
 if(k==='child')add('Periksa perahu','interact');
 if(k==='launch')for(const seal of ['gandum','daun','bintang'])add('Kirim '+seal,'paper',seal,!p.earned['paper-sent']);
 if(k==='mentor'){add('Belajar 3 spell','learn',null,!p.known);add('Istirahat','rest');for(const [v,name] of Object.entries(Laren.roles))add(name+(p.role===v?' ✓':''),'role',v);for(const [v,name] of Object.entries(Laren.stats))add('+ '+name,'train',v,p.points>0&&p.attrs[v]<2);}
 if(k==='wood')add('Ambil 3 kayu','gather',null,!p.earned.wood);
 if(k==='bench')add('Buat kit · '+(p.role==='artisan'||p.attrs.craft>0?1:2)+' kayu','craft',null,!p.bag.kit&&p.bag.wood>=(p.role==='artisan'||p.attrs.craft>0?1:2));
 if(k==='cargo')add('Ambil paket','cargo',null,!p.bag.cargo&&!p.earned.delivery);
 if(k==='north'){add('Lapor temuan','report',null,p.proof.north&&!b.first&&!state.pending?.includes('report'));add('Antar paket','deliver',null,!!p.bag.cargo);add('Baca papan','interact');}
 if(k==='south'){add('Sahkan arah balik','verify',null,!!b.first&&p.proof.south&&!b.verified&&!state.pending?.includes('verify'));add('Pasang kit tali','repair',null,!!b.verified&&!b.repaired&&p.bag.kit>0&&!state.pending?.includes('repair'));add('Baca papan','interact');}
 if(k==='wick'){add('Keringkan kain','dry',null,!b.lit);add('Batu api','ignite',null,!b.lit);add('Periksa','interact');}
 if(k==='panel'){add('Gosok arang','rub',null,b.lit&&!b.revealed);add('Periksa panel','interact',null,b.lit&&b.revealed);}
 if(k==='gate'||k==='cache'||k==='watch')add(k==='watch'?'Amati jejak':'Periksa','interact',null,k!=='cache'||b.gate);
 if(k==='enemy'){add('Tebas','light',null,state.enemy.hp>0);add('Berat','heavy',null,state.enemy.hp>0);}
 return list;}
function crossingNote(p,b,k,pending=[]){
 if(k!=='north'&&k!=='south')return '';
 if(k==='north'&&b.first)return 'Temuan sudah tercatat.';
 if(k==='south'&&b.verified)return 'Arah balik sudah sah.';
 if(pending.includes(k==='north'?'report':'verify'))return 'Menunggu pencatatan.';
 if(k==='south'&&!b.first)return 'Belum ada laporan di Balai utara.';
 if(p.proof[k])return 'Bukti siap. Dekati papan untuk mencatat.';
 const t=p.trace,dir=k==='north'?'utara':'selatan';
 if(!t||t.from===k||['rope','bridge'].includes(t.via))return 'Belum ada bukti ke '+dir+'. Lintasi batu dan pulau dari tepi seberang tanpa jatuh atau lewat jembatan.';
 return !t.stone?'Pijakan batu belum tercatat.':t.via!=='island'?'Pulau belum diinjak.':'Lanjutkan ke tepi '+dir+'.';
}
function atlasText(record){
 if(!record)return 'Belum ada';
 return (record.members||[record]).map(m=>m.name+' · #'+m.id+(record.kitBy===m.id?' (kit)':'')).join(' & ');
}
function ui(){if(!state?.me)return;const p=state.me,b=state.pub,e=state.enemy,cap=Laren.caps(p);$('playerName').textContent=p.name;$('profile').textContent=(p.role?Laren.roles[p.role]:'Belum memilih profesi')+' · '+(p.known?'Belajar sihir':'Tanpa sihir')+' · '+p.points+' poin latihan';$('other').textContent=(state.others.length+1)+' '+(mode==='local'?'karakter aktif':'pemain hadir');$('tide').textContent='Arus U '+(state.tideNorth?'tinggi':'surut')+' / S '+(state.tideSouth?'tinggi':'surut');
 const next=Laren.thresholds[p.level]??Laren.thresholds.at(-1),prev=Laren.thresholds[p.level-1];for(const [k,v,m,txt] of [['hp',p.hp,cap.hp,Math.ceil(p.hp)+'/'+cap.hp],['st',p.stamina,cap.stamina,Math.floor(p.stamina)+'/'+cap.stamina],['mana',p.mana,cap.mana,Math.floor(p.mana)+'/'+cap.mana],['xp',p.xp-prev,Math.max(1,next-prev),p.level+' · '+p.xp+' XP']]){$(k+'Bar').style.width=Math.max(0,Math.min(100,v/m*100))+'%';$(k==='xp'?'levelText':k+'Text').textContent=txt;}
 const o=selected==='enemy'?e:Laren.places[selected],d=Laren.dist(p,o),extra=selected==='wick'?(b.lit?' · menyala':b.dryUntil>state.t?' · kering '+Math.ceil(b.dryUntil-state.t)+'s':' · basah'):selected==='panel'?' · '+(b.revealed?'ukiran terbaca':'ukiran samar'):selected==='enemy'?' · '+e.hp+' HP · poise '+Math.floor(e.poise):selected==='gate'?' · '+(b.gate?'terbuka':'tertutup'):'';
 const note=crossingNote(p,b,selected,state.pending);
 $('targetInfo').textContent=d.toFixed(1)+' m'+extra+(note?' · '+note:'');$('quickTarget').textContent=(selected==='enemy'?'Tanduk Kapur':o.name)+' · '+d.toFixed(1)+'m';const list=contextButtons(p,b),signature=JSON.stringify([selected,list,note,document.body.classList.contains?.('forceTouch')]);if(contextKey!==signature){contextKey=signature;$('context').replaceChildren(...list.map(a=>{let bt=el('button',a.label);if(note&&['report','verify'].includes(a.a)&&!a.ok&&document.body.classList.contains?.('forceTouch'))bt.textContent+=' · '+note;bt.dataset.allowed=String(a.ok);bt.onclick=()=>act(a.a,a.v);return bt;}));}
 for(const bt of $('context').children)bt.disabled=bt.dataset.allowed!=='true'||(selected!=='enemy'&&d>1.65)||!p.ground||!!p.act||p.stun>0;
 $('magic').hidden=!p.known;$('quickMagic').hidden=!p.known;for(const bt of [...$('magic').children,...$('quickMagic').children]){const k=bt.dataset.act,v=Combat.spells[k];bt.disabled=!['wick','panel','enemy'].includes(selected)||d>v.reach||p.mana<v.cost||p.cd[k]>.02||!!p.act;bt.textContent=({ember:'1 · Bara',gust:'2 · Hembus',pulse:'3 · Denyut'})[k]+' · '+v.cost;}
 for(const [name,v] of [['first',b.first],['verified',b.verified],['repaired',b.repaired]])$(name).textContent=atlasText(v);$('firstMark').textContent=b.first?'●':'○';$('verifyMark').textContent=b.verified?'●':'○';$('repairMark').textContent=b.repaired?'●':'○';$('proof').textContent='Bukti pribadi: arah utara '+(p.proof.north?'✓':'—')+' · arah selatan '+(p.proof.south?'✓':'—');$('courier').textContent=b.repaired?'Kurir kini memakai lintasan yang diperkuat.':'Kurir masih memutar lewat jembatan.';
 $('bag').replaceChildren(...[['Kayu',p.bag.wood],['Kit',p.bag.kit],['Keping',p.bag.coins],['Paket',p.bag.cargo]].map(([n,v])=>{let q=el('div');q.append(el('b',v),el('span',n));return q;}));$('attrs').textContent=Object.entries(p.attrs).map(([k,v])=>Laren.stats[k]+' '+v).join(' · ');$('mastery').textContent='Kemahiran: '+Object.entries(p.mastery).map(([k,v])=>Laren.roles[k]+' '+v).join(' · ');
 $('history').replaceChildren(...b.history.slice(-7).reverse().map(a=>el('div',a.type+' · '+(a.members?atlasText(a):a.name))));$('log').replaceChildren(...p.events.slice(0,6).map(a=>el('div',a.text)));
 const cue=$('cue');cue.hidden=!e.act&&e.state!=='stagger';if(e.act){const a=e.act,v=Combat.monster[a.kind];cue.textContent=v.name+' · '+(a.time<v.wind?'PERSIAPAN '+(v.parry?'(parry / hindar)':'(hindar)'):a.time<v.wind+v.active?'AKTIF':'PEMULIHAN');}else cue.textContent='Tanduk terhuyung — kesempatan balas';
 const msg=p.events[0];$('message').textContent=netNotice||(msg&&state.t-msg.t<5?msg.text:p.act?.kind==='spell'?'Merapal '+Combat.spells[p.act.spell].name:p.act?.kind==='tool'?'Menggunakan alat…':'Amati perahu, roda kincir, atau jalur di sungai.');
}
function frame(now){const dt=last?Math.min(.10,(now-last)/1000):0;last=now;if(mode==='local'&&world&&$('helpDialog').hidden){acc+=dt;while(acc>=Laren.DT){const p=world.players[id],a=queue.shift();const move=movement();
 const result=Laren.command(world,p,{seq:p.lastSeq+1,move,target:a?.target||selected,...(a?{action:a.action,value:a.value}:{})});
 Laren.tick(world);
 visit?.sample(p,move,a?.action,result.accepted);
 acc-=Laren.DT;}state=Laren.snapshot(world,id);if(!visit&&(world.dirty||world.t-lastLocalSave>1))saveLocal();}if(state&&mode){state.me.target=selected;if(now-lastDraw>=30){view.render(state,near);visit?.render();lastDraw=now;}if(now-lastUi>=100){ui();lastUi=now;}}requestAnimationFrame(frame);}
if(location.protocol==='file:')$('startInfo').textContent='Main lokal tidak memerlukan internet. Multiplayer sungguhan hanya tersedia melalui server.cjs.';
requestAnimationFrame(frame);
