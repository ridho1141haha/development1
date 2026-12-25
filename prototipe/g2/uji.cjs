// node prototipe/g2/uji.cjs. Menjalankan model serta pengendali dengan DOM simulasi.
const vm=require('node:vm'),fs=require('node:fs'),assert=require('node:assert/strict');
const path=require('node:path');
const M=require('./pagi.js');
const halaman=fs.readFileSync(path.join(__dirname,'index.html'),'utf8');
const scripts=[...halaman.matchAll(/<script src="([^"]+)"/g)].map(m=>fs.readFileSync(path.join(__dirname,m[1]),'utf8'));
assert.equal(scripts.length,3);
function init(width,store={},deny=false){
 const nodes={},events={},doc={getElementById:id=>nodes[id],addEventListener(){}};
 let frame,now=0;
 const ctx=vm.createContext({
  window:{addEventListener:(k,f)=>events[k]=f},
  localStorage:{getItem:k=>{if(deny)throw Error();return store[k]},setItem:(k,v)=>{if(deny)throw Error();store[k]=v},removeItem:k=>{delete store[k]}},
  document:doc,requestAnimationFrame:cb=>frame=cb
 });
 for(const m of halaman.matchAll(/\bid="([^"]+)"/g)){
  nodes[m[1]]={textContent:'',attrs:{},checked:false,setAttribute(k,v){this.attrs[k]=v},clientWidth:width,clientHeight:460,showModal(){this.open=true},close(){this.open=false},addEventListener(){},setPointerCapture(){},getScreenCTM(){return {inverse:()=>null}},createSVGPoint(){return {matrixTransform(){return this}}}};
 }
 scripts.forEach(k=>vm.runInContext(k,ctx));
 const n=nodes,step=(count=1)=>{for(let i=0;i<count;i++)frame(now+=1000/60)};
 const pos=()=>n.hero.attrs.transform.slice(10,-1).trim().split(' ').map(Number);
 const wait=fn=>{for(let j=0;j<900;j++){step();if(fn())return}throw Error(JSON.stringify([pos(),n.warn0.textContent,n.warn1.textContent,n.goal.textContent,n.notice.textContent]))};
 const key=(k,fn)=>{events.keydown({key:k,preventDefault(){}});wait(fn);events.keyup({key:k})};
 const tap=(x,y)=>{let e={clientX:x,clientY:y,button:0,pointerId:1,preventDefault(){}};n.peta.onpointerdown(e);n.peta.onpointerup(e);wait(()=>n.tap.attrs.opacity==='0')};
 const safe=i=>{n.numbers.checked=true;wait(()=>n['warn'+i].textContent.startsWith('Surut')&&Number(n['warn'+i].textContent.split(' ')[1])>=1.9)};
 step(2);
 return {n,step,pos,wait,key,tap,safe,events};
}
// Kunjungan baru hanya menerima kiriman yang sudah tiba.
const q=M.mulai();
assert.deepEqual(q.dunia,M.mulai({cap:80,tahap:-1,asal:7}).dunia);
M.langkah(q,0,0,.1);assert.equal(q.log.length,0);
M.petunjuk(q);assert(q.log[0].apa.includes('petunjuk'));
const rumah=()=>M.mulai({cap:1,tahap:1,asal:1});
const tahan=rumah();tahan.x=355;tahan.y=190;tahan.t=4;
M.tindakan(tahan);M.tindakan(tahan);
assert.equal(tahan.macet,1);assert.equal(tahan.dunia.cap,1);
tahan.t=7;M.tindakan(tahan);
for(let i=0;i<39;i++)M.langkah(tahan,0,0,.1);
assert.equal(tahan.dunia.cap,1);
for(let i=0;i<5;i++)M.langkah(tahan,0,0,.1);
assert.equal(tahan.dunia.cap,2);assert.equal(tahan.versi,1);
assert.equal(tahan.dunia.tahap,1);
for(const w of [390,906]){
  const store={};
  const a=init(w,store);
  a.step(165);
  assert(a.n.notice.textContent.includes('melipat dua'));
  assert(a.n.act.hidden);
  a.tap(742,250);a.n.act.onclick();assert(a.n.notice.textContent.includes('Aldren'));
  a.tap(675,278);a.tap(521,298);a.tap(354,190);
  assert(a.n.act.textContent.includes('Periksa'));
  a.events.keydown({key:'e'});assert(a.n.notice.textContent.includes('Aldren'));
  a.n.cap.onclick();a.wait(()=>a.n.barText.textContent==='Kisi terbuka');
  a.n.act.onclick();a.step(255);
  assert(a.n.reminder.textContent.includes('Capmu'));
  a.n.next.onclick();a.n.cancel.onclick();assert(!a.n.popup.open);
  a.n.next.onclick();a.n.ok.onclick();a.tap(745,251);a.n.act.onclick();
  assert(a.n.notice.textContent.includes('bulan'));
  if(w===906)a.key('s',()=>a.pos()[1]>=299);
  else a.tap(714,300);
  a.tap(103,277);assert(a.n.act.textContent.includes('kincir'));
  a.n.act.onclick();
  assert.equal(a.n.role.textContent,'Punggung Kapur');
  a.tap(593,150);a.safe(1);a.tap(450,150);a.safe(0);a.tap(295,150);a.tap(110,225);
  assert(!a.n.act.hidden&&a.n.act.textContent.includes('Bagikan'));
  a.n.act.onclick();
  const b=init(w,store);
  b.tap(106,290);assert(b.n.act.textContent.includes('kincir'));
  b.n.act.onclick();assert(b.n.goal.textContent.includes('Menunggu'));
  b.tap(310,150);b.safe(0);b.tap(450,150);
  assert(b.n.act.textContent.includes('Ikat'));b.n.act.onclick();
  b.safe(1);b.tap(605,150);b.tap(790,225);
  assert(b.n.act.textContent.includes('Sahkan'));b.n.act.onclick();
  assert.equal(b.n.courier.attrs.opacity,'1');
  b.n.back.onclick();assert.equal(b.n.role.textContent,'Ladang Aldren');
  const c=init(w,store);c.tap(109,290);c.n.act.onclick();
  assert(c.n.goal.textContent.includes('Teruji'));
  c.n.reset.onclick();c.n.ok.onclick();assert.equal(Object.keys(store).length,0);
  const d=init(w,store,true);assert(d.n.storage.textContent.includes('tidak tersedia'));
  d.n.hint.onclick();assert(d.n.notice.textContent.includes('perahu'));
  d.n.review.open=true;d.step();assert(d.n.log.textContent.includes('petunjuk'));
  console.log('Lulus pada DOM simulasi selebar',w,'dengan input, dua cap, dua arah, pergantian pemain dan jejak lokal.');
}
