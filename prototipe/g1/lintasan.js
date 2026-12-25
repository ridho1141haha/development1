/* Model lintasan lokal. Satuan jarak mengikuti gambar. Jam dihitung dalam detik nyata. */
const Lintasan = (() => {
  const pos = [{x:110, y:225}, {x:790, y:225}];
  const jarak = (a,b) => Math.hypot(a.x-b.x,a.y-b.y);
  const sisi = x => x <= 324 ? 0 : x >= 576 ? 1 : -1;
  const awal = (tahap=0, asal=0) => ({
    tahap, asal, ...pos[tahap===1?1-asal:asal], jam:0, aktif:false, jatuh:0,
    pijakan:-1, dari:-1, bukti:false, tali:false, kabar:'', sampai:0, lintas:0
  });
  function muat(data) {
    if (!data || ![1,2].includes(data.tahap) || ![0,1].includes(data.asal)) return awal();
    return awal(data.tahap,data.asal);
  }
  function arus(s,i) {
    const hujan = s.tahap === 1;
    const siklus = hujan ? 5 : 6.8;
    const tenang = hujan ? 2.85 : 4.45;
    const detik = (s.jam + (i ? (hujan?3.05:3.4) : .3)) % siklus;
    const deras = detik >= tenang;
    return {deras, sisa:(deras?siklus:tenang)-detik};
  }
  const pulau = s => s.x>=420 && s.x<=480 && Math.abs(s.y-150)<=25;
  function ruas(s){
    if(sisi(s.x)>=0 || s.y>175 || pulau(s))return -1;
    return s.x<420 ? 0:1;
  }
  function kabar(s,teks,durasi=3.1){
    s.kabar=teks; s.sampai=s.jam+durasi;
  }
  function gagal(s){
    s.jatuh++;
    s.x = s.pijakan===2 ? 450 : (s.pijakan===0 ? 304 : 596);
    s.y=150;
    s.lintas=0;
    kabar(s,'Arus menyapu kakimu. Mulai lagi dari pijakan kering saat buih lewat.');
  }
  function maju(s,dx,dy,dt){
    // Batasi langkah fisika agar satu bingkai lambat tidak melompati arus.
    if (s.tahap===2 || dt<=0 || !Number.isFinite(dt)) return;
    const lama = Math.min(.1,dt);
    const panjang = Math.hypot(dx,dy);
    if(panjang>0)s.aktif=true;
    if(!s.aktif)return;
    const n=Math.ceil(lama*90);
    for(let k=0;k<n;k++){
      const d=lama/n;
      s.jam+=d;
      const skala = 102*d/Math.max(1,panjang);
      const y = Math.min(429, Math.max(88,s.y+dy*skala));
      const x = Math.min(868, Math.max(32,s.x+dx*skala));
      const celah = Math.abs(y-150)<=25 || Math.abs(y-365)<=24;
      const tepi = sisi(s.x);
      if(tepi>=0 || celah)s.y=y;
      if(sisi(x)>=0 || Math.abs(s.y-150)<=25 || Math.abs(s.y-365)<=24)s.x=x;
      if(tepi>=0 && sisi(s.x)<0){
        s.pijakan=tepi;
        s.lintas=0;
      }
      if(pulau(s)){
        s.pijakan=2;
        s.lintas=1;
      }
      const i=ruas(s);
      if(i>=0 && arus(s,i).deras){gagal(s);return}
      if(tepi<0 && sisi(s.x)>=0){
        const tujuan=sisi(s.x);
        if(s.lintas && tujuan===1-s.dari && s.dari>=0){
          if(s.tahap===1&&!s.tali)kabar(s,'Kau sudah lewat, tetapi tali belum terikat di batu tengah.',4);
          else {
            s.bukti=true;
            kabar(s,'Lintasan tercatat. Bawa buktinya ke tiang bendera di tepi ini.',4);
          }
        } else if(s.y>300)kabar(s,'Jembatan aman. Dari sisi ini, coba perhatikan batu di hulu.',4);
        s.lintas=0;
      }
      if(sisi(s.x)>=0 && !s.bukti){
        if(s.tahap===0 || sisi(s.x)===1-s.asal)s.dari=sisi(s.x);
        else s.dari=-1;
      }
    }
  }
  function aksi(s){
    if(s.tahap===2)return '';
    if(s.tahap===1 && pulau(s) && !s.tali) return 'Ikat tali';
    if(s.bukti && jarak(s,pos[1-s.dari])<=43)
      return s.tahap===0 ? 'Bagikan jejak' : 'Sahkan jalur kaki';
    return '';
  }
  function terapkan(s){
    const a=aksi(s);
    if(!a)return false;
    if(a==='Ikat tali'){
      s.tali=true;
      kabar(s,'Tali terpasang. Buktikan arah pulang sampai ke bendera.',3.3);
    }else{
      if(!s.tahap)s.asal=s.dari;
      s.tahap++;
    }
    return true;
  }
  return {awal,muat,arus,pulau,maju,aksi,terapkan,pos,sisi};
})();
if(typeof module!=='undefined')module.exports=Lintasan;
