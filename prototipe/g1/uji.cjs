/* Jalankan dengan node uji.cjs dari folder ini. Tanpa paket eksternal. */
const assert = require('node:assert/strict');
const M = require('./lintasan.js');
const kanan = 1, kiri = -1;
function jalan(s,x,y,syarat,fps=60){
  for(let k=0;k<fps*22;k++){
    if(syarat(s))return;
    M.maju(s,x,y,1/fps);
  }
  assert.fail('Tujuan tidak tercapai '+JSON.stringify(s));
}
function keX(s,x,fps){
  const arah=Math.sign(x-s.x);
  jalan(s,arah,0,p=>arah*(p.x-x)>=0,fps);
}
function keY(s,y,fps){
  const arah=Math.sign(y-s.y);
  jalan(s,0,arah,p=>arah*(p.y-y)>=0,fps);
}
function jembatan(s,arah){
  keY(s,365);keX(s,arah===kanan?790:110);keY(s,225);
  assert(!s.bukti && !M.aksi(s));
}
function surut(s,i){
  jalan(s,0,0,p=>!M.arus(p,i).deras&&M.arus(p,i).sisa>1.65);
}
function keTengah(s,arah,fps){
  keY(s,150,fps);
  keX(s,arah===kanan?310:590,fps);
  surut(s,arah===kanan?0:1);
  keX(s,450,fps);
  assert(M.pulau(s));
}
function seberang(s,arah,fps){
  surut(s,arah===kanan?1:0);
  keX(s,arah===kanan?790:110,fps);
  assert(!M.aksi(s)); // Belum di bendera
  keY(s,225,fps);
}
function ujiGiliran(arah,fps){
  let s=M.awal();
  assert(!M.terapkan(s));
  if(arah===kiri)jembatan(s,kanan);
  keTengah(s,arah,fps);
  assert(!M.terapkan(s));
  seberang(s,arah,fps);
  assert.equal(M.aksi(s),'Bagikan jejak');
  assert.equal(s.jatuh,0);
  assert(M.terapkan(s));
  assert.equal(s.asal,arah===kiri?1:0);
  s=M.muat(JSON.parse(JSON.stringify(s)));
  assert.equal(s.tahap,1);
  assert.equal(s.x,M.pos[1-s.asal].x);
  assert(!s.bukti&&!s.tali&&!M.aksi(s));
  keTengah(s,-arah,fps);
  assert.equal(M.aksi(s),'Ikat tali');
  M.terapkan(s);
  assert(!M.aksi(s));
  seberang(s,-arah,fps);
  assert.equal(M.aksi(s),'Sahkan jalur kaki');
  M.terapkan(s);
  assert.equal(s.jatuh,0);
  assert.equal(s.tahap,2);
  assert(!M.terapkan(s));
  const akhir=M.muat(s);
  const lama={...akhir};
  M.maju(akhir,1,0,.1);assert.deepEqual(akhir,lama);
}
for(const fps of [20,30,60,120])for(const arah of [kanan,kiri])ujiGiliran(arah,fps);
const s=M.awal();
keX(s,320);
for(let k=0;k<100;k++)M.maju(s,1,0,1/60);
assert.equal(s.y,225);assert(s.x<=324,'Tidak boleh menerobos bagian dalam.');
keY(s,150);
jalan(s,0,0,p=>M.arus(p,0).deras&&M.arus(p,0).sisa>1.1);
jalan(s,1,0,p=>p.jatuh===1);
assert(s.x<324&&!s.bukti);
keTengah(s,kanan);
jalan(s,0,0,p=>M.arus(p,1).deras&&M.arus(p,1).sisa>1.2);
jalan(s,1,0,p=>p.jatuh===2);
assert(M.pulau(s)&&!s.bukti);
seberang(s,kiri);
assert(!s.bukti,'Kembali ke sisi awal tidak melengkapi lintasan.');
const b=M.awal(1,0);
keTengah(b,kiri);seberang(b,kiri);
assert(!b.bukti&&!M.terapkan(b),'Tanpa tali belum boleh disahkan.');
keTengah(b,kanan);
M.terapkan(b);
seberang(b,kanan);
assert(!b.bukti,'Pemeriksaan wajib dari arah sebaliknya.');
assert.deepEqual(M.muat({tahap:7,asal:0}),M.awal());
assert.deepEqual(M.muat(null),M.awal());
console.log('Lulus • dua arah pada empat laju input, jembatan, tepian, dua titik pulih, bukti, tali, arah balik, pemuatan ulang dan catatan akhir.');
