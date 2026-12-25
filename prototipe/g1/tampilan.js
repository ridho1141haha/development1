'use strict';
(() => {
  const $=id=>document.getElementById(id);
  const attr=(id,k,v)=>$(id).setAttribute(k,String(v));
  const pindah=(id,x,y)=>attr(id,'transform','translate('+x+' '+y+')');
  function tulis(id,str){if($(id).textContent!==str)$(id).textContent=str}
  const tombol=new Set(), peta=$('peta'), modal=$('popup'), M=Lintasan;
  const KUNCI='ardela.g1.lintasan.1';
  let s=M.awal(), tujuan=null, sentuh=null, lanjut=null, waktu=0, jamKurir=0, jeda=false;
  function lokalGagal(){
    tulis('storage','Penyimpanan peramban tidak tersedia. Mainkan kedua giliran sebelum menutup halaman.');
  }
  try{s=M.muat(JSON.parse(localStorage.getItem(KUNCI)))}catch{lokalGagal()}
  function simpan(){
    try{
      if(s.tahap===0)localStorage.removeItem(KUNCI);
      else localStorage.setItem(KUNCI,JSON.stringify({tahap:s.tahap,asal:s.asal}));
    }catch{lokalGagal()}
  }
  const tempat=['Pondok Kapur','kincir barat'];
  function stop(){tombol.clear();tujuan=null;sentuh=null;attr('tap','opacity',0)}
  function tanya(judul,isi,aksi,fn,batal=true){
    stop();lanjut=fn;
    tulis('title',judul);tulis('body',isi);tulis('ok',aksi);
    $('cancel').hidden=!batal;
    modal.showModal();
  }
  $('ok').onclick=()=>{const fn=lanjut;lanjut=null;modal.close();if(fn)fn();gambar()};
  $('cancel').onclick=()=>{lanjut=null;modal.close()};
  modal.addEventListener('cancel',e=>{if($('cancel').hidden)e.preventDefault();else lanjut=null});
  $('reset').onclick=()=>tanya('Ulangi dari awal?','Kedua catatan uji di perangkat ini akan dihapus.','Ya, ulangi',()=>{
    s=M.awal();jamKurir=0;simpan();
  });
  function pakai(){
    if(modal.open || !M.aksi(s))return;
    const sebelumnya=s.tahap;
    stop();M.terapkan(s);
    if(s.tahap===sebelumnya){gambar();return}
    simpan();
    const info='Waktu bergerak dan mengamati '+jam(s.jam)+'. Tersapu arus '+s.jatuh+' kali. ';
    if(s.tahap===1){
      s=M.muat(s);
      tanya('Kendi tercatat sebagai penemu',info+'Tanda jejak muncul di hulu. Hujan mengubah arus. Serahkan perangkat kepada Ranting untuk memasang tali dan memeriksa arah pulang.','Mulai giliran Ranting',()=>{},false);
    }else{
      s=M.muat(s);jamKurir=0;
      tanya('Jalur kaki teruji',info+'Ranting tercatat sebagai pemeriksa. Kurir boleh memakai lintasan selama air tenang. Gerobak masih lewat jalan batu.','Lihat kurir',()=>{},false);
    }
    gambar();
  }
  $('act').onclick=pakai;
  // Ketukan memberi tujuan geometris. Pengendali tidak mencari jalan atau menunggu arus.
  function tunjuk(e){
    const m=peta.getScreenCTM();
    if(!m)return;
    const pt=peta.createSVGPoint();
    pt.x=e.clientX;pt.y=e.clientY;
    const q=pt.matrixTransform(m.inverse());
    tujuan={x:Math.max(32,Math.min(q.x,868)),y:Math.max(88,Math.min(q.y,429))};
    pindah('tap',tujuan.x,tujuan.y);attr('tap','opacity',1);
  }
  peta.onpointerdown=e=>{
    if(s.tahap===2||e.button!==0||modal.open||sentuh!==null)return;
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
      e.preventDefault();
      tujuan=null;attr('tap','opacity',0);tombol.add(key);
    }
    if(key==='e'&&!e.repeat)pakai();
  });
  window.addEventListener('keyup',e=>tombol.delete(e.key.toLowerCase()));
  window.addEventListener('blur',()=>{stop();jeda=true});
  window.addEventListener('focus',()=>{jeda=false;waktu=0});
  document.addEventListener('visibilitychange',()=>{stop();waktu=0});
  const ada=(a,b)=>Number(tombol.has(a)||tombol.has(b));
  function gerak(dt){
    let dx=ada('d','arrowright')-ada('a','arrowleft');
    let dy=ada('s','arrowdown')-ada('w','arrowup');
    if(tujuan){
      dx=tujuan.x-s.x;dy=tujuan.y-s.y;
      if(Math.hypot(dx,dy)<Math.max(2,102*dt)){tujuan=null;attr('tap','opacity',0);dx=dy=0}
    }
    const jatuh=s.jatuh, x=s.x, y=s.y;
    M.maju(s,dx,dy,dt);
    if(jatuh!==s.jatuh || (tujuan && x===s.x && y===s.y && dt>0))stop();
  }
  function jam(t){
    const n=x=>String(Math.floor(x)).padStart(2,'0');
    return n(t/60)+'.'+n(t%60);
  }
  function info(aksi){
    if(s.tahap===2)return 'Ikuti kurir melewati lintasan baru. Jalan batu tetap dipakai gerobak.';
    if(aksi)return aksi==='Ikat tali'?'Pijakan aman. Ikat tali di sini sebelum meneruskan perjalanan.':'Kedua ujung dan titik berbahaya sudah dilewati. Sahkan di bendera ini.';
    if(s.kabar && s.jam<s.sampai)return s.kabar;
    if(s.bukti)return 'Bawa bukti ke bendera dekat '+tempat[1-s.dari]+'.';
    if(M.pulau(s))return 'Aman di tengah. Baca arus ruas berikutnya sebelum maju.';
    if(s.tahap===1&&s.dari===-1)return 'Kembali ke sisi '+tempat[1-s.asal]+' lewat jembatan lalu uji lintasan dari sana.';
    if(s.tahap===1 && !s.aktif)return 'Ikuti tanda jejak Kendi. Hujan membuat waktu surut makin pendek.';
    if(!s.aktif)return 'Gunakan WASD, panah, atau ketuk tujuan. Cari jejak di hulu, di atas jembatan.';
    return 'Surut berarti bisa lewat. Siaga berarti hampir pasang. Berhenti di batu tengah saat perlu.';
  }
  function kamera(){
    const rasio=peta.clientWidth/Math.max(1,peta.clientHeight);
    const lebar=Math.min(900,Math.max(340,rasio*460));
    const fokus=s.tahap===2?lintasKurir().x:s.x;
    const kiri=Math.min(900-lebar,Math.max(0,fokus-lebar/2));
    attr('peta','viewBox',[Math.round(kiri),0,lebar,460].join(' '));
  }
  function lintasKurir(){
    const p=Math.min(1,(jamKurir%11)/9);
    const x=s.asal ? 790-680*p:110+680*p;
    return {x,y:150+75*Math.max(0,(Math.abs(450-x)-150)/190)};
  }
  function gambar(){
    const a=M.aksi(s), akhir=s.tahap===2, orang=lintasKurir();
    kamera();
    pindah('hero',s.x,s.y);attr('hero','color',s.tahap?'#8bd1ff':'#ffbd39');
    attr('hero','opacity',akhir?0:1);attr('courier','opacity',akhir?1:0);pindah('courier',orang.x,orang.y);
    attr('trace','opacity',s.tahap?1:0);attr('rope','opacity',s.tali||akhir?1:0);
    attr('wheel','transform','translate(739 61) rotate('+(s.jam+jamKurir)*15+')');
    for(let i=0;i<2;i++){
      const ar=M.arus(s,i), label=ar.deras?'Deras':ar.sisa<1.25?'Siaga':'Surut';
      attr('surge'+i,'opacity',!akhir && ar.deras?1:0);
      attr('bg'+i,'fill',akhir?'#194d44':ar.deras?'#933827':label==='Siaga'?'#7e5313':'#194d44');
      tulis('warn'+i,akhir?'Teruji':label+' '+ar.sisa.toFixed(1)+' dtk');
    }
    tulis('role',['01 · Kendi','02 · Ranting','03 · Kurir'][s.tahap]);
    tulis('goal',akhir?'Jalur kaki terbuka saat surut.':s.bukti?'Bawa bukti ke '+tempat[1-s.dari]+'.':s.tahap?
      (s.tali?'Tuntaskan jalan pulang ke '+tempat[s.asal]+'.':'Ikat tali di batu tengah. Uji arah menuju '+tempat[s.asal]+'.'):
      'Temukan lintasan ke seberang selain jembatan.');
    tulis('notice',info(a));tulis('time',akhir?'Selesai':jam(s.jam));
    $('act').hidden=!a;if(a)tulis('act',a+' · E');
    tulis('discover',s.tahap?'Kendi':'Belum ada');
    tulis('verify',akhir?'Ranting':s.tahap?'Menunggu uji':'Belum ada');
    tulis('access',akhir?'Kurir lewat hulu saat surut':s.tahap?'Jejak ada, kurir masih memutar':'Kurir lewat jalan batu');
  }
  function putar(now){
    const dt=waktu?Math.min(.06,(now-waktu)/1000):0;
    waktu=now;
    if(!modal.open&&!jeda&&!document.hidden){
      if(s.tahap===2)jamKurir+=dt;else gerak(dt);
      gambar();
    }
    requestAnimationFrame(putar);
  }
  gambar();requestAnimationFrame(putar);
})();
