'use strict';
(() => {
  const $=id=>document.getElementById(id), M=Pagi, L=Lintasan;
  const attr=(id,k,v)=>$(id).setAttribute(k,String(v));
  const pindah=(id,x,y)=>attr(id,'transform','translate('+x+' '+y+')');
  function tulis(id,str){if($(id).textContent!==str)$(id).textContent=str}
  const tombol=new Set(), peta=$('peta'), modal=$('popup');
  const KUNCI='ardela.g2.pagi.1';
  let s=M.mulai(),tujuan=null,sentuh=null,waktu=0,jeda=false,versi=0,ulang=false;
  function gagal(){
    tulis('storage','Penyimpanan tidak tersedia. Ganti pemain sebelum menutup halaman agar pengaruhnya tetap bisa dilihat.');
  }
  try{s=M.mulai(JSON.parse(localStorage.getItem(KUNCI)))}catch{gagal()}
  function simpan(){
    if(versi===s.versi)return;
    versi=s.versi;
    try{localStorage.setItem(KUNCI,JSON.stringify(s.dunia))}catch{gagal()}
  }
  function stop(){tombol.clear();tujuan=null;sentuh=null;attr('tap','opacity',0)}
  function tanya(bersih){
    stop();ulang=bersih;
    tulis('title',ulang?'Mulai lagi di Laren?':'Serahkan ke pemain berikutnya?');
    tulis('body',ulang?'Catatan uji G2 di peramban ini akan dihapus.':'Kiriman yang sudah tiba dan laporan sah tetap ada. Catatan waktu dan langkah kunjungan ini akan hilang.');
    tulis('ok',ulang?'Mulai ulang':'Ganti pemain');
    modal.showModal();
  }
  $('reset').onclick=()=>tanya(true);
  $('next').onclick=()=>tanya(false);
  $('cancel').onclick=()=>modal.close();
  $('ok').onclick=()=>{
    if(ulang)try{localStorage.removeItem(KUNCI)}catch{gagal()}
    s=M.mulai(ulang?{}:s.dunia);versi=0;waktu=0;
    $('review').open=false;$('manual').open=false;
    modal.close();gambar();
  };
  function pakai(){if(!modal.open){stop();M.tindakan(s);simpan();gambar()}}
  $('act').onclick=pakai;
  $('cap').onclick=()=>{s.pilih=s.pilih===1?2:1;gambar()};
  $('hint').onclick=()=>{M.petunjuk(s);gambar()};
  $('back').onclick=()=>{stop();M.kembali(s);gambar()};
  $('manual').addEventListener('toggle',()=>{if($('manual').open)M.catat(s,'Buka kendali')});
  $('numbers').onchange=()=>{if($('numbers').checked)M.catat(s,'Aktifkan hitungan')};
  const posisi=()=>s.area==='kota'?s:s.r;
  function tunjuk(e){
    const m=peta.getScreenCTM();
    if(!m)return;
    const pt=peta.createSVGPoint();
    pt.x=e.clientX;pt.y=e.clientY;
    const q=pt.matrixTransform(m.inverse());
    tujuan={x:Math.max(30,Math.min(q.x,870)),y:Math.max(88,Math.min(q.y,429))};
    pindah('tap',tujuan.x,tujuan.y);attr('tap','opacity',1);
  }
  peta.onpointerdown=e=>{
    if(e.button!==0||modal.open||sentuh!==null)return;
    e.preventDefault();peta.setPointerCapture(e.pointerId);
    tombol.clear();sentuh=e.pointerId;tunjuk(e);
  };
  peta.onpointermove=e=>{if(e.pointerId===sentuh)tunjuk(e)};
  peta.onpointerup=e=>{if(e.pointerId===sentuh)sentuh=null};
  peta.onpointercancel=stop;
  const arah=['w','a','s','d','arrowup','arrowleft','arrowdown','arrowright'];
  window.addEventListener('keydown',e=>{
    const key=e.key.toLowerCase();
    if(modal.open||e.ctrlKey||e.altKey||e.metaKey)return;
    if(arah.includes(key)){
      e.preventDefault();tujuan=null;attr('tap','opacity',0);tombol.add(key);
    }
    if(key==='e'&&!e.repeat)pakai();
  });
  window.addEventListener('keyup',e=>tombol.delete(e.key.toLowerCase()));
  window.addEventListener('blur',()=>{stop();jeda=true});
  window.addEventListener('focus',()=>{jeda=false;waktu=0});
  document.addEventListener('visibilitychange',()=>{stop();waktu=0});
  const ada=(a,b)=>Number(tombol.has(a)||tombol.has(b));
  function gerak(dt){
    const p=posisi();
    let dx=ada('d','arrowright')-ada('a','arrowleft');
    let dy=ada('s','arrowdown')-ada('w','arrowup');
    if(tujuan){
      dx=tujuan.x-p.x;dy=tujuan.y-p.y;
      if(Math.hypot(dx,dy)<Math.max(2,119*dt)){tujuan=null;attr('tap','opacity',0);dx=dy=0}
    }
    const jatuh=s.r.jatuh, x=p.x, y=p.y;
    M.langkah(s,dx,dy,dt);
    if(jatuh!==s.r.jatuh || (tujuan && x===p.x && y===p.y && dt>0))stop();
    simpan();
  }
  function jam(t){
    const n=x=>String(Math.floor(x)).padStart(2,'0');
    return n(t/60)+'.'+n(t%60);
  }
  function info(a){
    if(s.t<s.akhir)return s.pesan;
    if(s.area==='kota'){
      if(a==='Lepas perahu')return 'Pilih cap untuk perahu kertasmu. Bilah kayunya naik turun.';
      if(a==='Ke balik kincir')return 'Di balik kincir ada jalan lain. Gerobak malah berbelok.';
      if(a==='Periksa cincin')return 'Besi tambat kapal di tengah gandum. Ada kertas tersangkut.';
      if(s.x>630 && s.t>2.5 && !s.tiba)return '“Kakakku cuma melipat dua.”';
      if(s.tiba)return 'Perahumu tiba. Ladang dan jalan ke kincir tetap terbuka.';
      if(s.lihat)return 'Di kejauhan roda kincir masih berputar.';
      return s.x>540?'Air mengalir dari sela batu.':'Bekas roda berbelok di pinggir ladang.';
    }
    if(s.dunia.tahap===2)return 'Jalur kaki sudah teruji. Saat air tinggi, kurir menunggu di tepi.';
    if(s.diterima)return 'Jejakmu sudah ada. Giliran berikut dapat memeriksa arah balik.';
    if(s.r.bukti)return 'Bukti lengkap. Dekati bendera di sisi '+(s.r.dari?'pondok.':'kincir.');
    if(Lintasan.pulau(s.r))return s.tahap===1&&!s.r.tali?'Sisa ikatan tali melingkari batu ini.':'Di sini kakimu tetap kering.';
    if(s.r.sampai>s.r.jam)return s.r.kabar;
    if(s.tahap===1&&!s.r.tali)return 'Jejak lama terputus di batu tengah.';
    return 'Di hulu, batu muncul dan tenggelam. Di hilir, jembatan masih terbuka.';
  }
  function kota(){
    const t=s.t;
    attr('smallwheel','transform','translate(54 76) rotate('+t*18+')');
    attr('glint','opacity',.52+.46*Math.sin(3*t));
    attr('speech','opacity',t>2.55&&t<8.5&&s.x>640?1:0);
    const x=878-(t%17)*60;
    pindah('cart',x,x<537?302+17*Math.sin((x-262)/92):303);
    const kirim=s.kirim>=0?Math.min(1,(t-s.kirim)/4):0;
    const bx=365+kirim*352;
    pindah('sent',bx,147+Math.max(0,Math.min(79,(bx-395)*.48)));
    attr('sent','opacity',kirim>0&&(bx<546||bx>655)?1:0);
    const cap=['M0-22L6-11 0-4-6-11Z','M0-23L3-16 10-16 5-11 7-4 0-8-7-4-5-11-10-16-3-16Z','M4-23A10 10 0 1 0 7-6Q-6-9 4-23Z'];
    attr('seal','d',cap[s.tiba?s.pilih:s.cap]);attr('stamp','d',cap[s.pilih]);
    const posisiBiru=658+Math.min(1,t/2.5)*62;
    pindah('blue',posisiBiru,226+Math.sin(t*3)*1.7);
    attr('blue','opacity',bx>658?0:1);
    const open=M.buka(s);
    attr('gateTag','opacity',s.lihat&&!s.tiba?1:0);
    attr('kisi','transform',open?'translate(0 -27)':'translate(0 0)');
    attr('bar','fill',open?'#194d44':'#913628');
    tulis('barText',open?'Kisi terbuka':'Kisi tertutup');
  }
  function sungai(){
    const r=s.r;
    attr('wheel','transform','translate(739 61) rotate('+r.jam*19+')');
    attr('trace','opacity',s.dunia.tahap?1:0);
    attr('rope','opacity',s.dunia.tahap===2||r.tali?1:0);
    for(let i=0;i<2;i++){
      const ar=L.arus(r,i);
      const label=ar.deras?'Deras':ar.sisa<1.25?'Siaga':'Surut';
      attr('surge'+i,'opacity',ar.deras?1:label==='Siaga' ? .38 : 0);
      attr('bg'+i,'fill',ar.deras?'#933827':label==='Siaga'?'#7e5313':'#194d44');
      tulis('warn'+i,label+($('numbers').checked||r.jatuh>=2?' '+ar.sisa.toFixed(1)+' dtk':''));
    }
    // Kurir hanya terlihat pada rute yang sudah diuji. Ia menunggu jendela surut.
    const t=r.jam % (r.tahap===1?10:13.6);
    const a=r.tahap===1?[.1,1.23,2.12,3.25]:[.2,1.4,3.6,4.8];
    const w=(lo,hi)=>Math.max(0,Math.min(1,(t-lo)/(hi-lo)));
    const x=301+149*w(a[0],a[1])+149*w(a[2],a[3])+260*w(a[3],a[3]+3.8);
    attr('courier','opacity',s.dunia.tahap===2&&t<a[3]+3.8?1:0);
    pindah('courier',x,151+63*w(a[3],a[3]+3.8));
  }
  function gambar(){
    const a=M.fokus(s),p=posisi(),diKota=s.area==='kota';
    const lebar=Math.min(900,Math.max(344,peta.clientWidth*460/Math.max(1,peta.clientHeight)));
    const kiri=Math.min(900-lebar,Math.max(0,p.x-lebar/2));
    attr('peta','viewBox',[Math.round(kiri),0,lebar,460].join(' '));
    attr('kota','display',diKota?'inline':'none');attr('sungai','display',diKota?'none':'inline');
    pindah('hero',p.x,p.y);
    if(diKota)kota();else sungai();
    tulis('role',diKota?(s.x>545?'Gerbang Gandum':'Ladang Aldren'):'Punggung Kapur');
    tulis('goal',!s.jalan?'WASD, tombol arah, atau ketuk tempat yang ingin dituju.':
      diKota?'Laren  ·  Pagi':'Jalur kaki  ·  '+['Belum tercatat','Menunggu uji balik','Teruji saat surut'][s.dunia.tahap]);
    $('act').hidden=!a;$('back').hidden=diKota;
    $('cap').hidden=a!=='Lepas perahu';
    tulis('cap','Cap '+M.tanda[s.pilih]+' ↻');
    if(a)tulis('act',a+' · E');
    tulis('notice',info(a));
    tulis('reminder',s.dunia.tahap===2?'Atlas · Penemu dan pemeriksa sudah tercatat':s.tiba?'Capmu sudah sampai ke gerbang.':'Satu perangkat · Tanpa batas waktu');
    if($('review').open)tulis('log',s.log.map(e=>jam(e.t)+'   '+e.apa).join('\n')+'\nTersapu '+s.r.jatuh+' kali. Perahu tertahan '+s.macet+' kali.');
  }
  function putar(now){
    const dt=waktu?Math.min(.08,(now-waktu)/1000):0;
    waktu=now;
    if(!modal.open&&!jeda&&!document.hidden){gerak(dt);gambar()}
    requestAnimationFrame(putar);
  }
  gambar();requestAnimationFrame(putar);
})();
