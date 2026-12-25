# Raveldis — G5 Magic System

Status: desain dan prototipe lokal Ruang Suar. Game/anime Raveldis, dunia Mirvaska. Lore tetap dijeda di 4.13; seluruh nama spell, tempat dan aturan angka G5 adalah hipotesis gameplay, bukan penambahan canon. Target akhir MMORPG PC/mobile, dimulai dari uji lokal dan multiplayer berskala kecil.

## 1. Identitas sihir

Sihir adalah alat untuk berinteraksi dengan dunia, bukan hanya alternatif damage. Patah Zaman menghilangkan banyak pengetahuan, sehingga penemuan teknik, hubungan antargejala, dan pengajaran NPC dapat membuka kemampuan. Pemain manusia biasa tidak memperoleh kekuatan khusus hanya karena menjadi pemain. Kekuatan tinggi perlu proses belajar, batas sumber daya dan keterampilan. Sihir kuno boleh unggul dalam efisiensi/presisi, bukan selalu damage. Tidak perlu meresmikan klasifikasi kosmologi, bahasa mantra, atau sejarah teknik baru saat lore dijeda.

Tiga unsur gameplay: mana (cadangan dan pemulihan), pengetahuan (teknik yang telah dipelajari), kendali (ketepatan dan efisiensi). Cabang awal kandidat: api, air, angin, tanah, persepsi mana. Persepsi bukan elemen fisik. Penyembuhan, spiritual, dimensi dan kekuatan dewa ditunda sampai desain risiko dan lore yang sesuai. Afinitas direncanakan sebagai kecenderungan pembelajaran/efisiensi, bukan class atau larangan elemen permanen. Jangan memberi bonus acak permanen yang memaksa reroll karakter; uji manfaat afinitas sebelum menetapkan mekanisme awal. Pembelajaran dapat diakses petarung, penjelajah, dan perajin. G6/G7 menentukan atribut, kapasitas build, dan kurikulum profesi.

## 2. Casting dan integrasi G4

Pertahankan G4: real-time action, arah, hitbox, stamina, poise, dodge/block/parry dan tiga fase aksi. Pada prototipe G5, salinan model G4 ditambah jenis aksi spell; 24 uji regresi G4 dijalankan ulang pada model G5 (default mode normal eksplisit). Kamera tetap 2.5D, bukan kamera 3D G3. Ini bukan gabungan seluruh G1–G5.

- Pemain memilih target eksplisit (sumbu, panel atau lawan). Saat mulai cast, validasi target, jarak, cooldown, mana, guard/stun/aksi aktif. Biaya dan cooldown berlaku pada awal yang valid. Cast mengunci target dan arah; perubahan target selanjutnya tidak memindahkan cast.
- Pada waktu pelepasan, validasi kembali target, jarak, dan selisih sudut maksimal .85 rad. Efek dievaluasi sekali. Salah sasaran yang masih valid dapat menghabiskan mana tanpa hasil; target hilang/jauh saat pelepasan juga gagal tanpa refund. Mana tidak dipotong jika permintaan ditolak sebelum dimulai.
- Serangan musuh yang menimbulkan hitstun menginterupsi cast; mana tidak dikembalikan. Tidak boleh dodge, block, melee, periksa atau memulai cast baru ketika aksi sedang berlangsung. Ada wind-up, jendela aktif visual, recovery, dan cooldown; cooldown dihitung sejak awal cast. Tidak ada channeling, cast sambil bergerak, chant suara, auto-cancel atau spell chaining pada prototipe.
- HP 100, stamina 100 dengan nilai G4. Mana maksimum 60, pulih 8/s setelah jeda 1.4 detik dari awal cast, hanya ketika tidak sedang aksi, guard, atau hitstun. Mana dan stamina terpisah agar pedang dan sihir bisa dipadukan tanpa menghapus risiko timing.

| Spell | Mana | Persiapan / aktif / pemulihan (detik) | Jangkauan (m) | Cooldown (detik) |
|---|---:|---|---:|---:|
| Bara | 16 | .48 / .10 / .40 | 5 | 1.4 |
| Hembus | 12 | .30 / .10 / .30 | 3.6 | 1.2 |
| Denyut | 10 | .26 / .10 / .24 | 4.5 | 1.0 |

Semua angka adalah kalibrasi uji, bukan balance rilis. Targeted instant hit pada saat pelepasan, tanpa projectile travel/occlusion atau hitbox mesh. Produsen perlu raycast/line-of-sight, swept collision, animasi dan server authority. Properti lingkungan dalam arena berupa titik interaksi, tidak memblokir pergerakan fisik. Gerbang tidak berfungsi sebagai collider, hanya pemeriksaan syarat untuk menyelesaikan ekspedisi.

## 3. Aturan interaksi lingkungan dan combat

| Spell | Sumbu | Panel | Musuh |
|---|---|---|---|
| Bara | Menyalakan jika kering; basah gagal | Tidak bereaksi | 20 damage kering, 10 basah; +8 poise |
| Hembus | Mengeringkan 12 detik; jika sudah menyala tidak berubah | Tidak bereaksi | +16 poise, menghilangkan basah, mendorong 1.35 m saat idle/pemulihan; tidak mendorong selama persiapan/aktif |
| Denyut | Mengidentifikasi kondisi air (informasi, bukan perubahan) | Membaca ukiran tersembunyi sekali | Menandai celah selama 6 detik: tebasan berikut yang mengenai menambah 12 poise, lalu tanda habis |

Kolam di sisi tenggara memberi efek basah pada monster selama berada di kolam dan 3 detik setelah keluar. Hembus menghapus status basah, namun kolam dapat menerapkannya kembali pada tick berikutnya. Penambahan poise dapat mematahkan aksi jika mencapai ambang G4; tidak ada stun gratis dari Hembus semata. Denyut tidak memberi damage; menandai kembali memperbarui durasi, tidak stack. Tanduk Kapur tetap memakai pola serangan G4. Di ekspedisi, mulai tenang dan menjadi siaga saat pemain masuk radius 4.1 m, memulai melee yang valid di input (termasuk mencoba menyerang), atau spell berefek pada monster. Tidak ada sistem persembunyian, suara, leash atau reset aggro kompleks. Duel dimulai dengan monster aktif. Monster 120 HP dalam kedua mode G5; mode hard tetap tersedia di model untuk regresi.

## 4. Ruang Suar: uji ekspedisi

Tujuan: gunakan sihir sebagai alat penyelidikan, bukan membunuh semua monster. Lokasi adalah arena uji non-canon di lingkungan kapur sekitar Laren. Mulai di barat daya, sumbu di barat laut, panel di timur laut, pintu air di utara, monster di kolam tenggara. Terdapat jarak cukup untuk menghindari aggro dengan menyusuri sisi utara.

1. Amati sumbu basah; pilih sasaran dan dekati. Hembus, kemudian Bara sebelum jendela 12 detik habis.
2. Gunakan Denyut pada panel untuk membaca ukiran. Urutan pembacaan dan penyalaan bebas; keduanya diperlukan saat memeriksa panel.
3. Dekati panel dalam 1.7 m dan periksa. Setelah dua syarat terpenuhi, gerbang menjadi terbuka. Tidak ada XP/loot atau persediaan ekonomi yang berubah.
4. Dekati pintu air dalam 1.7 m dan periksa. Selesai dengan atau tanpa membunuh Tanduk. Membunuh Tanduk saja tidak menyelesaikan ekspedisi. Alternatif mode duel untuk fokus combat.

PC: WASD/panah; 1 Bara, 2 Hembus, 3 Denyut; Q ganti sasaran atau klik kartu sasaran; E periksa; J tebas, K berat, Spasi dodge, F tahan guard/parry awal, Esc jeda. Sentuh: tombol arah tahan, kartu sasaran, tombol spell/aksi, guard tahan. Tidak ada instalasi atau internet pada HTML mandiri. Browser modern perlu Canvas 2D dan JS.

UI menunjukkan HP/stamina/mana, status basah, jarak sasaran, cooldown, rapalan dan fase musuh. Skenario uji memberi petunjuk resep sejak awal untuk kalibrasi. Playtest berikutnya perlu membandingkan versi dengan resep dan versi dengan petunjuk lingkungan saja (sumbu basah, jejak air, ukiran samar), sesuai prinsip G2.

## 5. Belajar dan menciptakan spell baru (rancangan, belum diimplementasikan)

Alur belajar: menemukan gejala/teknik -> mencatat petunjuk -> latihan dengan target aman -> bukti penguasaan -> akses teknik dalam build. Guru, buku, artefak atau eksperimen memberi akses pengetahuan; tidak semua NPC harus menjadi trainer. Pekerjaan noncombat bisa mengembangkan kemahiran tanpa grind membunuh monster. Jangan memberi XP dari spam spell tanpa konteks; G6/G7 harus mendefinisikan reward yang tidak dapat dieksploitasi dengan target yang sudah selesai.

Gunakan grammar terbatas, bukan input teks bebas yang dapat menjalankan kode atau menciptakan efek sewenang-wenang. Rancangan komponen: sumber fenomena (mis. api), bentuk (mis. sentuhan/arah/area), maksud efek (panas/dorongan/persepsi), modifier yang telah dikuasai (presisi/jarak/durasi), batas biaya dan kompatibilitas. Server memilih efek dari daftar tervalidasi, menghitung cost, jangkauan, intensitas, durasi, cooldown, dan batas target. Kombinasi tidak kompatibel ditolak, eksperimen memakai ruang aman; tidak ada pembentukan spell baru otomatis oleh LLM. Contoh: Hembus sempit untuk mengeringkan tali vs Hembus lebar untuk layar, trade-off biaya/ketepatan. Pengujian grammar dimulai dari sedikit kombinasi yang dapat dihitung, bukan ribuan spell unik tulisan tangan.

Penemuan pengetahuan baru dapat dicatat atlas dunia dengan kredit kontribusi, tetapi tidak memonopoli akses semua pemain berikutnya. Penemu mendapatkan pengakuan; pemain berikutnya dapat mempelajari teknik melalui guru, buku, latihan, atau varian baru. Hindari tutorial/grind berulang yang hanya memberi hadiah pertama. Tidak ada penemuan server/permanen atau spell crafting aktif di HTML ini.

## 6. Risiko desain dan skala produksi

- Jangan menjadikan semua puzzle wajib sihir. Ruang Suar secara sengaja menguji tiga spell; produksi perlu rute mekanis, sosial atau bantuan teman yang masuk akal (mis. kain kering, lentera, ahli ukiran), bukan semua solusi selalu tersedia di semua tempat. Karakter nonmagis harus tetap punya agency.
- Interaksi berbasis komponen keadaan (wet, ignitable, revealable, pushable, etc), prasyarat dan efek yang tervalidasi. G5 masih hard-coded tiga target; belum membuktikan sistem generatif yang reusable. Uji fixture kedua memakai aturan data-driven yang sama sebelum memperluas jumlah spell.
- Combat: hindari sihir mengalahkan seluruh peran melee, stack tak terbatas, dan crowd control permanen. Angka damage, recovery, mana regen, poise dan efek basah perlu pengujian PvE dan jaringan. PvP ditunda. Belum ada healing, shield magic, efek area multiplayer, friendly fire, resistensi atau damage elemental lengkap.
- Lingkungan: jangan biarkan pemain mengubah seluruh kota sembarangan. Server memeriksa kepemilikan, hak akses, zona aman, consent, rate limit dan dampak permanen. G5 hanya status lokal resettable.
- Multiplayer: klien mengirim intent cast (spell ID, target ID, arah, sequence/tick), server memeriksa state, mana, pengetahuan, LOS, range, cooldown dan efek. Efek tervalidasi memakai ID cast/event idempotent untuk menghindari duplikasi. Snapshot/state replication untuk efek visual dan lingkungan. Tes dua klien dengan persaingan terhadap sumbu, pembatalan rapalan, disconnect, koreksi posisi, latency dan perubahan kondisi target. Prediksi klien tidak menentukan hasil server. Belum ada server di G5.

## 7. Validasi

- `node prototipe/g5/test.cjs`: 28/28 lulus. Termasuk biaya, cooldown, efek basah, interupsi, target lock, range saat release, panel/pintu, serta jalur ekspedisi legal. Jalur otomatis menuntaskan ekspedisi sekitar 8.38 s dengan tiga cast, total mana terpakai 38, HP pemain 100, HP monster 120 dan tanpa aggro. Durasi bukan target durasi pemain manusia.
- `node prototipe/g5/regression-g4.cjs`: 24/24 lulus pada model G5, memakai G4 tests dengan `make('normal')` eksplisit. Regresi mempertahankan geometri, combo, dodge, guard/parry, poise, win/lose dan strategi otomatis normal/hard. Ini bukan uji lintas jaringan.
- Chromium headless memuat HTML mandiri sebagai konten. Desktop 1100×850: gerak dengan keyboard, Q target, tiga rapalan, interaksi panel dan pintu, hasil ekspedisi HP penuh tanpa membunuh monster; mode duel, jeda/resume. Mobile emulasi 390×844: input sentuh tahan gerak dan dua cast pada sumbu; tidak ada horizontal overflow. 0 error JS pada skenario uji. Screenshot diperiksa untuk desktop/mobile; bukan pengujian perangkat fisik, performa low-end, aksesibilitas menyeluruh, atau playtest manusia.

Target playtest sementara: 5 pemain baru PC/mobile, 4/5 memahami kondisi basah dan kering dari feedback, 3/5 menyelesaikan rute tanpa membunuh monster atau mampu menjelaskan alternatifnya, 4/5 dapat memilih target dengan nyaman. Bandingkan versi petunjuk langsung dan lingkungan saja; catat salah cast, mana habis, interupsi, waktu sampai temuan, penggunaan pedang, bantuan dan keinginan mengulang. Target bukan hasil. Pilih revisi berdasarkan data.

## Hubungan dengan Hulu Laren

Tahap ini disimpan sebagai arsip desain dan regresi. Gunakan [prototipe terpadu](g10-vertical-slice.md) untuk uji lanjutan, [hasil tes](g10-acceptance-report.md) untuk batas verifikasi dan [roadmap](../roadmap.md) untuk urutan kerja.
