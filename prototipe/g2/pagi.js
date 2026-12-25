/* Model G2. Hanya cap kiriman yang tiba dan laporan sah diwariskan antar kunjungan. */
const Pagi = ((L)=>{
  const batas=(x,a,b)=>Math.max(a,Math.min(x,b));
  const tanda=['gandum Aldren','bintang','bulan'];
  function mulai(data={}){
    const tahap=[1,2].includes(data?.tahap)?data.tahap:0;
    const asal=data?.asal===0?0:1;
    const cap=[1,2].includes(data?.cap)?data.cap:0;
    const r=L.awal(tahap===1?1:0,asal);
    if(tahap!==1)Object.assign(r,L.pos[1]);
    r.aktif=true;
    return {dunia:{cap,tahap,asal},cap,pilih:cap===1?2:1,tahap,r,x:718,y:298,
      t:0,area:'kota',jalan:false,lihat:false,kirim:-1,macet:0,tiba:false,diterima:false,
      bantu:0,pesan:'',akhir:0,log:[],versi:0};
  }
  function catat(s,apa){
    if(!s.log.some(e=>e.apa===apa))s.log.push({apa,t:s.t});
  }
  function ujar(s,teks,durasi=5){
    s.pesan=teks;s.akhir=s.t+durasi;
  }
  function buka(s){return s.t%6<3.6}
  function fokus(s){
    if(s.area==='sungai'){
      if(s.diterima || s.tahap===2)return '';
      return L.aksi(s.r);
    }
    const dekat=(x,y,r)=>Math.hypot(x-s.x,y-s.y)<=r;
    if(dekat(354,183,65)){
      if(!s.lihat)return 'Periksa cincin';
      if(!s.tiba && s.kirim<0)return 'Lepas perahu';
      return 'Lihat cap';
    }
    if(dekat(106,236,76))return 'Ke balik kincir';
    if(dekat(483,222,52)||dekat(840,260,50))return 'Sapa';
    if(dekat(749,230,54))return 'Lihat lipatan';
    return '';
  }
  function kisi(s){
    if(s.kirim>=0 && s.t-s.kirim>=4){
      s.tiba=true;s.kirim=-1;
      s.dunia.cap=s.pilih;s.versi++;
      catat(s,'Perahu berlabuh');
      ujar(s,'Perahumu tiba di gerbang. Cap '+tanda[s.pilih]+' bisa ditemukan pendatang berikutnya.',5.5);
    }
  }
  function masuk(s){
    s.area='sungai';s.bantu=0;
    catat(s,'Tiba di belakang kincir');
    ujar(s,s.dunia.tahap===2?'Kurir melintas saat surut. Gerobak tetap memutar.':
      s.diterima?'Jejakmu sudah tercatat. Pemeriksa berikutnya bisa menguji arah pulang.':
      s.tahap===1?'Sudah ada jejak. Seusai hujan, arah pulang belum diperiksa.':
      'Di seberang ada pondok. Roda gerobak berbelok ke hilir.');
  }
  function kembali(s){
    s.area='kota';s.bantu=0;s.x=111;s.y=259;s.akhir=0;
    catat(s,'Kembali ke ladang');
  }
  function tindakan(s){
    const a=fokus(s);
    if(!a)return;
    catat(s,a);
    if(s.area==='sungai'){
      if(a==='Ikat tali'){
        L.terapkan(s.r);ujar(s,'Simpul terikat. Jejak di seberang belum tersambung.');
      }else{
        s.diterima=true;s.dunia.tahap=s.tahap+1;
        if(s.tahap===0)s.dunia.asal=s.r.dari;
        s.versi++;
        ujar(s,s.tahap===0?'Namamu tercatat sebagai penemu. Kurir menunggu bukti arah pulang.':
          'Namamu tercatat sebagai pemeriksa. Kurir mulai memakai jalur ini.',7);
      }
      return;
    }
    if(a==='Ke balik kincir'){masuk(s);return}
    if(a==='Sapa'){
      ujar(s,s.x>700?'“Lho. Kakakku cuma melipat dua.”':'“Kertasku kuning semua. Yang satu itu sudah lewat sebelum aku datang.”');return;
    }
    const cap=s.tiba?s.pilih:s.cap;
    if(a==='Lihat lipatan'){
      ujar(s,'Dua kertas kuning. Lipatan biru punya cap '+tanda[cap]+'. Tepi kertasnya sobek sedikit.');return;
    }
    if(a==='Periksa cincin'||a==='Lihat cap'){
      s.lihat=true;
      ujar(s,s.tiba?'Cap '+tanda[cap]+' milikmu kini ada di gerbang.':
        'Sobekan biru cocok. '+(s.cap?'Cap '+tanda[cap]+' ditinggalkan penjelajah sebelumnya.':'Cap gandum Aldren. Rupanya Aldren juga ikut bermain.'),6);
      return;
    }
    if(a==='Lepas perahu'){
      if(!buka(s)){
        s.macet++;catat(s,'Kisi menahan perahu');
        ujar(s,s.macet===1?'Kertas tertahan bilah kayu. Masih bisa diambil.':'Tunggu celah pada kisi. Lepaskan saat terbuka.');return;
      }
      s.kirim=s.t;catat(s,'Perahu lepas');
      ujar(s,'Perahu berlayar melewati kisi. Ke mana ia muncul lagi?',4);
    }
  }
  function langkah(s,dx,dy,dt){
    if(!Number.isFinite(dt)||dt<=0)return;
    dt=Math.min(dt,.1);s.t+=dt;kisi(s);
    if((dx||dy)&&!s.jalan){s.jalan=true;catat(s,'Langkah pertama')}
    if(s.area==='sungai'){
      const r=s.r,n=r.jatuh,lama=r.bukti;
      L.maju(r,dx,dy,dt);
      if(r.jatuh>n){
        catat(s,'Tersapu arus');
        ujar(s,r.jatuh===1?'Buih tadi menutup pijakan.':'Air surut memperlihatkan batu. Berhenti dulu di tengah bila perlu.');
      }
      if(L.pulau(r))catat(s,'Mencapai batu tengah');
      if(r.y>340&&r.y<390&&r.x>340&&r.x<560)catat(s,'Mengambil jembatan');
      if(r.bukti&&!lama&&!s.diterima&&s.tahap!==2){
        catat(s,'Lintasan terbukti');ujar(s,'Jejak tersambung. Bendera di tepi ini menerima laporan.',6);
      }
      return;
    }
    // Dua sumbu diperiksa terpisah agar karakter bisa bergeser sepanjang bangunan.
    const k=119*dt/Math.max(1,Math.hypot(dx,dy));
    function bisa(x,y){
      if(x>545&&x<649)return y>=263&&y<=331;
      if(x>645)return y>=246;
      return y>=(x<395?169:169+(x-395)*.47);
    }
    let x=batas(s.x+dx*k,30,870), y=batas(s.y+dy*k,168,422);
    if(bisa(x,s.y))s.x=x;
    if(bisa(s.x,y))s.y=y;
    if(s.x<540)catat(s,'Melewati gerbang');
    if(fokus(s)==='Periksa cincin')catat(s,'Mendekati cincin');
    if(fokus(s)==='Ke balik kincir')catat(s,'Mendekati kincir');
  }
  function petunjuk(s){
    catat(s,'Buka petunjuk '+s.area);
    const list=s.area==='kota'?
      (s.lihat?['Bilah kayu di samping cincin bergerak.','Dekati lagi cincin. Lepaskan perahu saat kisi terbuka.','Ikuti jalan ke kiri sampai papan Kincir barat.']:
      ['Ada tiga perahu di air. Salah satunya berbeda.','Lewati jalan di bawah gerbang. Di dekat ladang ada sisa kertas biru.','Periksa cincin logam di tepi air atau ikuti gerobak ke kincir barat.']):
      (s.tahap===2||s.diterima?['Lihat siapa yang kini bisa melintas. Kembali ke ladang atau ganti pemain untuk melihat warisanmu.']:
      s.r.bukti?['Dekati bendera di sisi '+(s.r.dari===1?'Pondok Kapur.':'Kincir barat.')]:
      ['Perhatikan batu di hulu, di atas jembatan.','Buih putih menutupi batu saat arus tinggi. Tunggu surut sebelum berangkat.',
       s.tahap===1?'Ikat tali di tengah lalu lintasi dari sisi '+(s.dunia.asal?'pondok ke kincir.':'kincir ke pondok.'):'Lintasi hulu dari tepi ke tepi. Berhenti di batu tengah. Bawa bukti ke bendera.']);
    ujar(s,list[Math.min(s.bantu++,list.length-1)],7);
  }
  return {mulai,langkah,fokus,tindakan,kembali,petunjuk,catat,tanda,buka};
})(typeof module!=='undefined'?require('../g1/lintasan.js'):Lintasan);
if(typeof module!=='undefined')module.exports=Pagi;
