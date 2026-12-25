# Raveldis — G4 Combat System

Status: desain dan prototipe lokal Arena Kapur. Belum merupakan combat produksi atau bagian dari G3 yang terintegrasi. Identitas kerja tetap Raveldis (game/anime), Mirvaska (dunia). Lore tetap dijeda di 4.13. Target akhir MMORPG PC/mobile dengan skala awal kecil.

## 1. Identitas dan prinsip

Combat adalah bagian dari core loop eksplorasi: amati, pilih pendekatan, atasi risiko, dapatkan hasil, temukan peluang baru. Gunakan real-time action combat, kamera orang ketiga pada produk utama, jangkauan fisik dan timing. Level/statistik memberi keunggulan tanpa menghapus pentingnya keputusan pemain. Tidak semua musuh wajib dilawan. Penjelajah noncombat perlu rute alternatif dalam dunia nyata game. Arena tertutup ini hanya menguji pertarungan.

- Persiapan (wind-up), aktif, pemulihan (recovery) adalah fase berbeda. Arah serangan terkunci ketika aksi dimulai. Tidak ada cancel bebas; menerima damage dapat menginterupsi aksi. Combo hanya diperbolehkan dalam pemulihan. Sistem produksi dapat memperkenalkan cancel khusus setelah hasil pengujian.
- Hit test sementara berbasis posisi pusat, jarak dan sudut atau persegi panjang untuk charge; bukan kontak mesh/animasi. Damage dievaluasi sekali pada awal fase aktif. Fase aktif pada versi ini terutama untuk feedback visual. Produksi perlu swept hitbox sepanjang animasi, hurtbox, collision dan deduplikasi per attack ID.
- G4 menggunakan aim assist otomatis ke lawan ketika memulai serangan atau guard; tidak mengunci spesifikasi final aim/lock-on. Guard melindungi sektor depan dengan setengah sudut 1,22 rad. Arena memakai kamera tetap 2.5D untuk membaca hitbox, bukan kamera third-person produksi G3.

## 2. Parameter mekanik (detik nyata, bukan kalender Mirvaska)

Semua angka hanya hipotesis untuk playtest. Satu pedang dan perisai; HP pemain 100, stamina maksimum 100. Kecepatan gerak 3,5 m/s (selaras dengan G3), guard 1,65 m/s, dodge 7,6 m/s selama 0,40 s. Sprint dan lompatan G3 tidak termasuk arena ini. Input diagonal dinormalisasi; arena radius 8,2 m.

| Aksi | Persiapan / aktif / pemulihan (s) | Stamina | Damage | Poise damage | Jangkauan (m) | Setengah sudut (rad) |
|---|---|---:|---:|---:|---:|---:|
| Tebas I | .18 / .12 / .28 | 10 | 12 | 15 | 2,05 | 1,08 |
| Tebas II | .16 / .12 / .27 | 10 | 14 | 16 | 2,12 | 1,15 |
| Tebas III | .22 / .13 / .39 | 12 | 18 | 23 | 2,20 | 1,20 |
| Heavy | .52 / .12 / .46 | 20 | 28 | 38 | 2,45 | .88 |

Light berikutnya dapat dimasukkan pada pemulihan Tebas I/II; memerlukan stamina saat aksi lanjutan mulai. Tidak ada combo otomatis dari menahan tombol. Heavy tidak bisa dibatalkan dengan dodge pada prototipe. Stamina pulih 24/s setelah jeda 0,7 s dan ketika karakter tidak menyerang, tidak dodge, tidak guard, tidak terhuyung. Serangan yang meleset tetap mengonsumsi stamina.

- **Dodge:** 24 stamina, total 0,40 s; invulnerable pada waktu lokal aksi 0,07–0,25 s. Bila tidak ada input arah, dodge menjauh dari musuh. Dodge terlalu dini/terlambat dapat gagal. Perfect dodge dihitung hanya bila hit seharusnya mengenai karakter pada jendela ini; keluar dari jangkauan juga valid, tanpa menambah metrik tersebut.
- **Guard:** tahan tombol, bergerak lambat, biaya 4 stamina/s dan biaya tambahan setiap block. Block menerima 20% damage (pembulatan ke atas). Jika stamina kurang untuk menahan benturan, guard pecah, damage penuh, terhuyung 0,75 s. Pada stamina nol guard tidak aktif.
- **Parry:** awal penekanan guard dapat membuka jendela 0,17 s dengan biaya 7 stamina dan cooldown 0,65 s; melepaskan guard menutup jendela. Biaya awal juga berlaku pada block biasa apabila parry tersedia. Tidak bisa dipicu ulang dengan terus menahan. Jika menerima serangan yang dapat diparry dari depan, damage nol dan lawan terbuka selama 1,10 s. Charge tidak bisa diparry.
- **Poise:** akumulasi hingga 100, tidak ada decay pada uji pertama. Ambang ini menginterupsi aksi musuh, membuat lawan terbuka 1,15 s, dan mereset poise. Poise bukan HP; aturan regen/ketahanan boss ditentukan lewat playtest lanjutan.

## 3. Arena Kapur — uji musuh

Tanduk Kapur adalah nama sementara monster pengujian, bukan penambahan canon. Satu arena lokal, satu musuh, tanpa loot, XP, inventaris, kematian permanen atau konsekuensi dunia.

| Serangan | Persiapan / aktif / pemulihan (s) | Damage normal | Biaya block | Bentuk | Parry |
|---|---|---:|---:|---|---|
| Terjang pendek | .72 / .12 / .70 | 18 | 16 | Sektor 2,6 m; ±.64 rad | Ya |
| Sapuan tanduk | 1,02 / .14 / .86 | 24 | 24 | Sektor 3,05 m; ±1,45 rad | Ya |
| Seruduk lurus | 1,12 / .16 / 1,05 | 32 | 36 | Persegi panjang 5,2 m; setengah lebar .78 m | Tidak |

Musuh mendekat, memilih serangan deterministik berdasarkan jarak dan urutan, mengunci arah, menyerang lalu pulih. Seruduk memindahkan posisi musuh hingga panjang lintasan (dibatasi arena); prototipe tidak memiliki collision sweep 3D. Lantai menampilkan sektor atau garis bahaya yang sama dengan hit test. Teks fase memberi petunjuk tambahan tanpa hanya mengandalkan warna. Telegraphed floor adalah alat kalibrasi; produk akhir dapat memindahkan petunjuk ke animasi, suara dan efek aksesibilitas opsional.

Mode latihan: 120 HP lawan, damage dasar. Mode tantangan: 200 HP lawan, damage ×1,4 (dibulatkan). Tidak ada kenaikan statistik pemain. Kedua mode memakai pola dan timing yang sama. Mode tantangan bukan simulasi level dan belum membuktikan balancing MMORPG.

## 4. Kontrol

- PC: WASD/panah gerak, J/klik kiri light, K/klik kanan heavy, Spasi dodge, F tahan guard, Esc jeda. Gerak mengikuti orientasi layar arena.
- Mobile: tombol arah tahan, light/heavy/dodge tekan, guard tahan; multi-pointer untuk gerak dan guard bersamaan. Joystick analog, drag kamera dan kendali target belum terintegrasi.
- Aksi pemain: feedback hit/miss, block, parry, guard break, perfect dodge, HP, stamina, poise. Catatan akhir: durasi, HP tersisa, damage diterima dan jumlah pertahanan berhasil. Jeda/reset tidak menghukum pemain.

## 5. Implikasi desain MMORPG

Skill mekanis dapat membantu pemain melawan ancaman lebih kuat, tetapi bukan janji bahwa setiap musuh dapat dikalahkan pada level rendah. Beberapa ancaman dapat memerlukan perlindungan elemen, akses medan, informasi atau kerja tim. Penambahan atribut dan build dibahas G6/G7; spell di G5; variasi AI di G9. Jangan memperkenalkan damage sponge sebagai satu-satunya bentuk kesulitan. PvP tidak ikut uji karena memerlukan desain keadilan latency, matchmaking, griefing dan balance tersendiri.

Model prototipe dipisah dari view dan input. Simulasi lokal 120 substep per detik, tidak bergantung pada FPS selama frame normal; catch-up dibatasi saat stall. Angka ini bukan target tick rate server. Dalam uji dua klien:
1. Klien mengirim intent aksi, arah, nomor urut input dan estimasi tick. Server memvalidasi posisi, stamina, cooldown, attack state, hitbox dan damage.
2. Klien boleh memprediksi gerakan/animasi, tetapi server menentukan hasil; koreksi prediksi secara halus. Klien tidak boleh menetapkan HP, keberhasilan parry, damage atau hadiah sendiri.
3. Uji latency dan jitter terkendali. Batas toleransi input dan lag compensation dipilih berdasarkan data; jangan rewind bebas yang dapat dieksploitasi. Jendela parry 170 ms belum dianggap layak pada jaringan nyata.
4. Gunakan attack ID, event ID dan hadiah idempotent. Hindari duplikasi hit/damage dan loot. Simpan hanya hasil server yang tervalidasi.
5. Uji dua klien kecil sebelum menambah jumlah pemain. G3 perlu integrasi posisi, kamera, traversal, collision dan kemudian combat. Tidak ada multiplayer, sihir atau engine produksi di G4 ini.

## 6. Playtest dan kriteria kelulusan

Uji 5 pemain baru sebagai awal (PC/mobile; catat perangkat). Jangan mengarahkan keputusan mereka saat bertarung. Minta latihan pertama, percobaan kedua, lalu mode tantangan opsional. Catat waktu sampai aksi pertama, hit/miss, damage yang diterima, guard break, penggunaan pertahanan, percobaan berulang, kejelasan telegraph dan penilaian kenyamanan 1–5. Tanyakan mengapa mereka menang/kalah dan apakah ingin mencoba lagi. Target sementara: 4/5 memahami sedikitnya dua pola tanpa penjelasan verbal, 3/5 memperbaiki hasil pada percobaan kedua (misal lebih sedikit damage), dan 4/5 memberi nilai kontrol minimal 4/5. Target bukan hasil yang telah diukur; revisi menurut data.

## 7. Pengujian yang sudah dilakukan

`node prototipe/g4/test.cjs`: 24 kasus lulus. Meliputi geometri hitbox, satu hit per aksi, combo, stamina, parry, dodge, guard break, stun, aim lock, batas arena, state akhir dan strategi otomatis. Kebijakan otomatis yang membaca fase internal musuh menyelesaikan latihan 11,9 s (HP 100, 4 parry, 5 hit) dan tantangan 19,3 s (HP 100, 6 parry, 8 hit). Ini bukti jalur mekanik dapat diselesaikan, bukan ukuran kesulitan manusia.

Chromium headless menjalankan isi HTML mandiri: desktop 1100 × 800, emulasi mobile 390 × 844. Pergerakan, keyboard light, jeda, reset, telegraph, state akhir, pergantian mode dan gerak+guard dua sentuhan lulus; 0 error JS pada skenario tersebut. Tampilan awal dan combat diperiksa dari screenshot. Navigasi file:// dibatasi di lingkungan uji sehingga HTML dimuat sebagai konten ke Chromium. Belum ada pengujian browser/perangkat fisik pengguna, latency, performa low-end, aksesibilitas menyeluruh, atau playtest manusia.

## Hubungan dengan Hulu Laren

Tahap ini disimpan sebagai arsip desain dan regresi. Gunakan [prototipe terpadu](g10-vertical-slice.md) untuk uji lanjutan, [hasil tes](g10-acceptance-report.md) untuk batas verifikasi dan [roadmap](../roadmap.md) untuk urutan kerja.
