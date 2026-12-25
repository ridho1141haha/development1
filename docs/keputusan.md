# Keputusan kreatif dan pertanyaan terbuka

## Identitas proyek • B3

**Raveldis** menjadi judul kerja MMORPG dan serial animasi. **Mirvaska** adalah nama kerja planet sekaligus dunia utama dalam kedua versi cerita. Ardela tetap menjadi benua pertama dan Laren kota awal pemain.

**Status merek per 25 Desember 2026.** Penelusuran awal di [PDKI](https://pdki-indonesia.dgip.go.id/) dan [WIPO](https://branddb.wipo.int/en/) belum menemukan nama identik. Tinjauan kemiripan di kelas 9 dan 41 masih terbuka, termasuk RAVELIC di Prancis (4343932) yang mencakup produksi audiovisual. Pemakaian nama kerja ini belum memastikan ketersediaan merek untuk rilis komersial.


[Indeks tematik](../README.md) · [Roadmap](roadmap.md) · [Denah Laren](ardela/laren.md)

Catatan ini memisahkan fondasi dari pengembangan baru. Jika keterangan lama pada peta berbeda dari keputusan berikut, gunakan keputusan terbaru. Sebutan yang sudah diterima sebagai nama sementara dapat diganti tanpa mengubah peran tokoh atau lokasi.

## D2 • Hukum, keamanan dan pemerintahan

[Acuan D2.1–D2.20](desain/d2-hukum-dan-pemerintahan.md) • 25 Desember 2026. Keputusan desain jangka panjang MMORPG. Prosedur dan angka yang masih berupa usulan ditandai dalam acuan.

- **D2.1–5.** Pisahkan kejahatan dunia dari pelanggaran akun. Tahanan mendapat pertolongan saat kritis. Hukuman berjalan selama offline dan bisa dipercepat melalui kerja atau rehabilitasi.
- **D2.6–8.** Informasi buronan menyebar melalui poster, kesaksian dan penyelidikan sesuai yurisdiksi. Buronan yang menjadi NPC sementara bisa ditangkap oleh aparat berwenang atau pemburu dengan kontrak resmi aktif.
- **D2.9–13.** Risiko PvP mengikuti wilayah dan perang dengan perlindungan pemula serta pemain noncombat. Pembunuhan ilegal tidak menaikkan penalti kematian. Korban dapat melapor tanpa saksi. Sistem hukum dapat keliru dan menyediakan pembelaan, pemeriksaan ulang serta pemulihan.
- **D2.14–18.** Profesi hukum terbuka bagi pemain. Hakim pemain dan NPC bersidang bersama. Pengawasan mencakup dewan kehakiman, antikorupsi, penyelidik, pers, masyarakat dan banding. Peran penguasa mengikuti kerajaan.
- **D2.19–20.** Jalur jabatan mengikuti sistem kerajaan. Jalur umum kewarganegaraan menggabungkan domisili, pajak dan kontribusi, rekomendasi, ujian serta sumpah. Jalur khusus mengikuti kerajaan. Kewarganegaraan ganda mengikuti hukum dan diplomasi. Jabatan pemerintahan hanya di satu negara pada satu waktu.

## D1 • Kehidupan pemain di Mirvaska

[Acuan D1.1–D1.11](desain/d1-identitas-pemain.md) • 25 Desember 2026. Berlaku untuk desain MMORPG. Pilihan ini memperbarui pertanyaan sosial di 4.10 dan mempertahankan fokus G10.

- **D1.1–D1.5.** Manusia Mirvaska kembali sebagai pendatang tanpa ingatan pribadi lama. Jangkar Laren menarik kemunculan pertama. Tumbang dapat ditolong. Kematian berulang memperpanjang jeda tanpa kehilangan barang pribadi. Usia kronologis mengikuti dunia, usia biologis pemain mengikuti waktu online. Pensiun permanen berbeda dari NPC sementara selama absen.
- **D1.6–D1.8.** Anak selalu NPC dengan jiwa sendiri. Pemain dapat menikah dengan sesama pemain atau NPC dewasa yang bersedia. Hukum dan budaya menentukan jumlah pasangan. Pasangan aktif boleh bercerai saat pasangannya absen. Kelahiran dan adopsi ditunda.
- **D1.9–D1.11.** NPC menentukan pasangan sendiri, termasuk kemungkinan menolak semua pelamar. Kedudukan tinggi tidak otomatis menutup peluang. Konflik dapat diingat seumur hidup, diceritakan lintas generasi, dibalas atau didamaikan berdasarkan informasi dan watak masing-masing.

## Arah berikutnya • Hulu Laren 3D

**Pilihan kerja** — Unity 6 dengan Universal Render Pipeline, Windows dan Android. Prototipe JS/Canvas berhenti menerima fitur. Amati [3–5 sesi manusia](gameplay/g10-uji-pemain.md) dahulu. Sesudahnya pilih satu perbaikan yang didukung pengamatan dan uji ulang di 3D. Lore tetap di 4.13. Pertahankan pilihan sihir maupun alat, eksplorasi tanpa penanda misi, serta jejak pemain terdahulu.

| Lingkup | Keputusan untuk diuji |
|---|---|
| Satu pembuka | Gerbang Gandum dan Hulu Laren. Dari titik awal, uji keterlihatan kincir yang berputar dan perahu yang benar-benar bergerak. Amati apa yang didekati dalam 30 detik. Bandingkan dengan bukti tindakan pada versi G10. |
| Dunia bersama | Pisahkan teka-teki awal pribadi atau kelompok kecil, jalur yang dapat rusak lalu diperbaiki, dan sejarah kolektif musim. Simpan jasa penemu ketika jalur rusak. Pertahankan jejak orang lain yang dapat dilihat pendatang. Angka peserta per kelompok dan periode badai masih hipotesis. |
| Kemajuan | Pisahkan XP penemuan sekali dari kontrak berulang ketika [pasokan terganggu](desain/ekonomi-laren.md). Uji upah, reputasi dan kemahiran. Belum ada bukti retensi mingguan. |
| Kontrol | Uji stik mengambang dengan sprint otomatis, kamera geser di kanan, serang ketuk/tahan, guard dan parry pada satu tombol, dodge, aksi kontekstual dan laci jurnal. Pastikan aksi lompat dan jalur nonmagis tetap bisa dipakai saat bergerak. |
| Pertarungan | Ukur selisih waktu masukan sampai benturan. Bandingkan 170 ms dengan 220–250 ms dan kompensasi server terbatas hingga 100–120 ms secara terpisah. Pertahankan cooldown 0,65 detik dan guard break. Menambah waktu akhir parry tidak menyelamatkan input yang tiba sesudah benturan. |
| Teknologi | Pisahkan aturan C# dari tampilan dan penyimpanan. Uji komponen interaksi serta konfigurasi musuh berbasis data. Profilkan Forward dan Forward+ pada perangkat target. FishNet, prediksi klien dan PostgreSQL asinkron masih kandidat. Ukur kebutuhan sebelum mengunci arsitektur. |

**Batas rilis awal** — fokus pada satu pengalaman Hulu Laren yang dapat diulang. Tunda produksi serial, perluasan benua, politik dinasti dan dialog LLM runtime. Pertahankan rancangan lama sebagai arsip. Gaya anime painterly menjadi acuan visual awal. Luas 1,5–2 km², target 50–200 pemain serentak per shard dan kualitas visual akhir memerlukan pengukuran biaya konten, waktu frame, beban server dan perangkat nyata. Ambang penurunan kinerja server saat ini belum diketahui.

## Prototipe • G3–G10

- [Hulu Laren](gameplay/g10-vertical-slice.md) menguji gerak, pertarungan, jalur magis dan fisik, pertumbuhan, profesi, bukti lintasan dan satu musuh bersama di peta 2.5D. Kamera orbit G3 masih berada di arsip.
- Simulasi server lokal mempertahankan dampak antarpemain setelah restart. Server mengelompokkan kontribusi sah selama 18 langkah simulasi per jenis aksi. [Catatan keputusan](gameplay/g10-decision-log.md) memisahkan aturan eksperimen dari desain jangka panjang.
- [Bukti teknis G10](gameplay/g10-acceptance-report.md) memisahkan hasil awal, hasil setelah koreksi dan pengujian yang masih terbuka.

## Arah produksi • G2

- **Disepakati.** Lanjut ke [15 menit pertama bermain](gameplay/g2-15-menit-pertama.md). Fokus pada rasa penasaran dan penjelajahan sejak kendali tersedia, dengan pengenalan yang singkat.
- **Keputusan desain untuk diuji.** Pemain dapat langsung bergerak dan bebas melewati kejadian pembuka. Informasi muncul ketika relevan. Bantuan lebih rinci dapat diminta. Menit ke-15 merupakan titik pengamatan.
- **Contoh lokal.** [Pagi di Laren](gameplay/g2-uji-pembuka.md) menguji perahu ketiga, perjalanan melalui ladang, pilihan menuju kincir dan dampak pada kunjungan berikutnya. Adegan serta lambang perahu hanya alat uji. Tidak ada peristiwa baru yang disahkan untuk lore atau serial.
- **Masih terbuka.** Efektivitas pembuka, durasi alami, bentuk pertarungan dan aktivitas profesi memerlukan playtest. Kendali serta kamera menjadi fokus G3. Keputusan skala kecil dan tujuan MMORPG di G1 tetap berlaku.

## Arah produksi • G1

- **Disepakati pada 25 Desember 2026.** Jeda lore di 4.13, lanjut ke [identitas gameplay dan core loop](gameplay/g1-identitas-dan-core-loop.md). MMORPG PC dan mobile tetap menjadi tujuan. Mulai dari skala kecil. Rencana 4.14 disimpan untuk dibahas kembali, tanpa jadwal otomatis.
- **Pilihan desain untuk diuji.** Eksplorasi memimpin perjalanan. Tantangan, kemajuan karakter dan manfaat bagi pemain lain harus dapat diperhatikan selama bermain. Pekerjaan warga menanggapi hasilnya. Tidak ada pembagian persentase waktu bermain yang diwajibkan.
- **Percobaan lokal.** [Jejak di Punggung Kapur](gameplay/g1-uji-lintasan.md) memakai dua giliran pada satu perangkat. Bentuk medan dan cuaca dibuat untuk pengujian. Kejadian di sini tidak menambah sejarah resmi dunia atau mengikat serial.
- **Masih terbuka.** Engine, model jaringan, kamera, ukuran server, jumlah pemain per tahap dan batas keberhasilan playtest belum dikunci. Lihat [roadmap](roadmap.md) untuk urutan pengujian.

## Keputusan kreatif hingga 4.13

| Bidang | Sudah dipilih | Masih terbuka |
|---|---|---|
| Mira Senn | Kartografer muda di Laren, keturunan penyintas ekspedisi dengan sedikit kemampuan sihir angin yang belum sepenuhnya disadari. | Cara visual memperlihatkan bakat, imbalan quest dan waktu pengungkapan terperinci. |
| Mira dan Aldren | Ia mengenal Mira sejak kecil dan menganggapnya seperti cucu. | Apakah ia mengenal Sava atau tahu asal kalung. Tidak ada keputusan tentang hubungan darah. |
| Mira dan Levan | Hubungan dekat, kesempatan mengikuti ekspedisi, serta cerita sampingan sendiri. | Romansa, urutan episode dan hasil akhir. |
| Laren | Riwayat sekitar 710 tahun, luas 6,40 km², delapan distrik di permukaan, kawasan tersembunyi, fasilitas rahasia Edrava, keluarga lama dan pemerintahan gabungan. | Kepadatan NPC di layar, skala area permainan dan waktu tempuh. Angka 48.000 penduduk merupakan acuan cerita. |
| Pelayaran | Ardela untuk Season 1, Soreth untuk Season 2, lalu urutan dipengaruhi pengembang dan pencapaian pemain. | Syarat tiap ekspedisi dan aturan pembukaan lintas server. |

## Keputusan penulis dalam edisi kedua

[Penginapan, Bera dan Jori](ardela/gandum-emas.md), [Tesa dan siput gema](cerita/satu-nama-kurang.md), [Punggung Kapur](cerita/lebar-sebuah-jalan.md), [Irena dan Dewan Delapan](ardela/pemerintahan-laren.md), [lima keluarga besar serta tiga keluarga kecil](ardela/bangsawan-laren.md), [Arsip Kedalaman](kreator/arsip-kedalaman.md) dan [Levan Orr dalam versi serial](karakter/levan-orr.md) kini menjadi acuan. Hasil akhir politik, jasa penemuan pemain serta perkembangan jalur dagang tetap bergantung pada versi sejarahnya.

### 4.8 • Keputusan penulis

- Nama tokoh utama serial adalah **Levan Orr**. Panggilan di rumah **Van**, nama karakternya **Levan**. Ia tidak menjadi NPC wajib di MMORPG.
- [Balai Ekspedisi](ardela/balai-ekspedisi.md) berada di bawah kota. [Persekutuan Lintas Rami](ardela/lintas-rami.md) dimiliki anggota. Keanggotaan sukarela. Pendatang tetap bisa melapor dan mendapat kredit penemuan.
- Mira bertugas di Peta dan Pengukuran sekaligus mendapat giliran di meja pulang. Jika Mira ikut menjelajah, petugas lain memeriksa bukti kontribusi Mira.
- Di serial, [Dua Lampu di Air](cerita/dua-lampu-di-air.md) memberi Levan dan temannya dayung pertama. Hasil penyelidikan, pelaku dan perubahan jalur pada versi permainan mengikuti tindakan di dunia itu.

### 4.9 • Guild dan serikat profesi

[Guild](ardela/guild-laren.md) dapat memiliki barang dan menerima pekerjaan bersama. [Serikat profesi](ardela/serikat-profesi.md) menangani pelatihan, mutu dan pengujian keterampilan. Kedua bentuk perkumpulan ini terpisah dari Balai dan Lintas Rami.

- **Keputusan penulis.** Lunas Hijau, Roda Pagi dan Tanduk Retak aktif di Laren. Pemain lepas tetap bisa membuat barang, memperoleh pengakuan dan ikut ekspedisi.
- **Versi serial.** Jori diterima magang. Perahu sewaan Levan kembali sebelum pengukuran selesai dalam [Pasak yang Harus Patah](cerita/pasak-yang-harus-patah.md). Pemain dapat menghindari kerusakan atau menemukan cacat perahu lebih awal.
- **Rancangan uji.** [Pendirian guild, pemungutan suara, jaminan dan nilai kontrak](desain/guild-pemain.md) belum diuji di dalam permainan. Hak atas laba tidak memindahkan nama penemu.

### 4.10 • Ekonomi dan dialog NPC

- **Arah penggagas.** Gunakan AI secara selektif untuk interaksi dinamis. Obrolan di luar quest merupakan titik awal.
- **Keputusan penulis.** Valeris membedakan [keping, layar dan mahkota](ardela/uang-dan-biaya-hidup.md). Kondisi pasokan memengaruhi pilihan menu. [Pasar Timbang](desain/ekonomi-laren.md) mengurus penukaran dan pengukuran. Mata uang Nivara dan kerajaan lain tetap terpisah.
- **Rancangan teknis.** [Aldren](desain/dialog-npc.md) menjadi uji pertama. Riwayat dipisahkan per karakter. AI tidak dapat mengubah harga, reputasi atau status dunia melalui percakapan.
- **Belum terkunci.** Harga akhir, lama satu giliran, ambang kelangkaan, model generatif, anggaran layanan, cara penerapan pada engine dan penyimpanan lintas sesi harus diuji dulu.

### Pendalaman 4.10 • Kehidupan warga

- **Arah penggagas.** Setiap warga punya perilaku, kebiasaan, kepribadian, gaya bicara dan kehidupannya sendiri. Ia dapat bekerja, mengambil inisiatif dan ikut ekspedisi. Pertimbangkan percakapan teks atau suara, pilihan resmi pada keputusan quest, pernikahan, cedera menetap dan kematian permanen dengan perlindungan untuk penjaga layanan.
- **Keputusan penulis untuk uji.** [Nela Vard](cerita/satu-petak-di-ujung-parit.md) adalah petani dewasa yang menyimpan salinan pengamatan tinggi air. [Keputusan pribadi](desain/kehidupan-npc.md) dan [layanan warga](desain/pendamping-dan-nasib-npc.md) diatur terpisah. Simulasi memakai dua pemain pada satu perangkat. Catatan asli dan identitas sumber tetap terlihat sesudah pengukuran dilaporkan.
- **Diperbarui oleh D1.** Prinsip pernikahan dan perpisahan telah dipilih. Ambang absen, penerapan hukum setempat, batas risiko dan ukuran populasi aktif masih perlu diuji. Tidak ada perubahan pada nasib Aldren, Mira, Jori atau Tesa. Percobaan tidak menetapkan kejadian wajib bagi versi mana pun.

### 4.11 • Kepercayaan, kalender dan waktu pembukaan dunia

- **Fondasi disepakati.** Sembilan dewa ada dan sangat jarang ikut campur. Ardela menjadi benua pertama dan Soreth menyusul di Season 2.
- **Arah penggagas.** Bangun Ardela lebih dahulu. Dua sampai tiga bulan pertama dikhususkan bagi Ardela. Perjalanan ke benua baru memerlukan pencapaian atau pemicu serta pembaruan besar.
- **Keputusan penulis untuk Laren.** [Adat Lima Pelita dan Rumah Tali Pulang](ardela/kepercayaan-laren.md), [Hari Ubin Biru](cerita/anak-yang-berjalan-turun.md), hitungan Tahun Piagam, pekan enam hari dan dua belas bulan. Tidak semua warga mengenal sembilan nama. Pengetahuan mereka berbeda dari kebenaran untuk kreator.
- **Usulan untuk diuji.** [Waktu 3,75×](ardela/kalender-laren.md), 1 Tunas 119 TP sebagai titik awal uji, contoh ulang tahun NPC, [72 hari dan tiga hasil dunia](desain/jalur-tiga-suar.md), Pikul Karang, rincian suar serta dua cara menghadapi pantulan palsu. Belum ada tanggal rilis, hasil peristiwa besar, ataupun pemenang ekspedisi yang ditetapkan.

### 4.12 • Sepekan di Laren

- **Arah penggagas.** Perlihatkan interaksi antarwarga selama satu pekan penuh ketika tidak ada pemain yang masuk.
- **Keputusan penulis.** [Sina, Tavin, Daro dan Runi](ardela/sepekan-di-laren.md) menjadi warga pendukung di Laren. Guru, penakar, keluarga dan pengangkut dapat mengurus pekerjaan tanpa pemain. Warga hanya menanggapi kabar yang sudah sampai kepada mereka.
- **Satu kemungkinan riwayat.** [Makan malam pukul lima pagi](cerita/makan-malam-pukul-lima-pagi.md) memakai hujan pada hari Batu, ruang muat tersisa pada hari Roda dan tiadanya pengganti Jori pada hari Layar. Akibatnya tidak mengikat semua dunia.
- **Rancangan uji.** [Delapan variasi](desain/laren-tanpa-pemain.md) memakai hasil giling, jam kerja dan konsumsi contoh. Tidak menetapkan perekonomian akhir, kemampuan server atau perkembangan keluarga secara permanen.

### 4.13 • Pemain yang datang belakangan

- **Arah penggagas.** Tindakan seorang pemain dapat mengubah pekerjaan dan percakapan NPC yang ditemui pemain berikutnya.
- **Keputusan penulis.** Vela mengatur muatan kecil di Pasar Timbang. Pengesahan nama kusir dan pengujian gerobak merupakan dua urusan terpisah. Warga mengenali bantuan yang mereka saksikan atau ketahui dari sumber yang boleh dibaca.
- **Satu kemungkinan riwayat.** Dalam [Dua belas mangkuk](cerita/dua-belas-mangkuk.md), Kendi mengantar surat dan Ranting membantu penguji. Versi ini bercabang dari pagi Jala setelah pemeriksaan Bastian. [Pekan tanpa pemain](desain/laren-tanpa-pemain.md) tetap menjadi pembanding. Keduanya contoh pemain, tanpa peran wajib di serial.
- **Rancangan uji.** [Jadwal dan upah](desain/quest-bercabang-laren.md), pilihan nama publik, batas waktu, pembagian jasa dan [aturan untuk dua pemain](desain/riwayat-dunia-bersama.md) bisa berubah setelah uji permainan. Satu pengiriman di Laren tidak mengubah jadwal Soreth.

## Garis keputusan yang lebih awal

1. Pemain memulai perjalanan sebagai manusia biasa. Dunia game dan anime berbagi latar, kemudian sejarah keduanya dapat berpisah.
2. Peradaban lama maju berkat usahanya sendiri. Penelitian terlarang berlanjut diam-diam sesudah ditutup, mendahului retakan, invasi serta kehancuran pengetahuan. Manusia memiliki potensi sihir yang belum dipahami.
3. Tujuh ras utama memiliki asal bersama. Lingkungan, perilaku dan kuasa ilahi dapat memengaruhi perubahan. Manusia membutuhkan kecocokan fisik untuk memiliki keturunan campuran. Mayoritas penduduk Ardela menganggap ras lain bagian dari legenda.
4. Ada sembilan dewa, tiga Primordial Nhalis, Perjanjian Dua Dunia, tiga Raja Iblis dan kemungkinan pewarisan sebagian kekuatan serta ingatan. Raja pertama masih hidup. Raja kedua ditahan. Raja ketiga kembali ke dimensinya dalam keadaan sangat lemah.
5. Planet lebih besar daripada Bumi. Ada enam benua permukaan, satu melayang, kawasan bawah tanah dan peradaban dasar laut.
6. Ardela mempunyai lima kerajaan besar, tiga kerajaan kecil dan enam suku. Kerajaan kecil dapat merdeka secara hukum tetapi bergantung pada tetangga. Masa damai dapat berubah. Ada juga wilayah di luar kendali langsung kerajaan.
7. Edrava tidak pernah menguasai seluruh Ardela. Faktor manusia mendominasi keruntuhan dengan sedikit peran organisasi rahasia. Garis keturunan kekaisaran tercerai-berai dan tidak semuanya mengenal asalnya.
8. Lima kerajaan lain jatuh sesudah Edrava. Komunitas manusia Dalmor masih bertahan. Sebagian korban perubahan sadar. Ada pula entitas iblis. Pemulihan kerajaan lama dan pendirian negara baru dimungkinkan dengan konsekuensi politik.
9. Nivara menghilang 190 tahun sebelum Edrava berdiri. Kerajaan itu kini dilindungi Sairen. Kedua keluarga kerajaan berkerabat. Ada manusia, Veyr dan Avelin. Sebagian penyintas ekspedisi terakhir menyamar di Ardela.
10. Nama pemain dapat masuk sejarah. Jabatan politik dan pendirian negara mungkin dicapai. Penggantian dinasti masih bersyarat. Mendirikan kekaisaran baru harus sangat sulit.

## Batas pengetahuan saat menulis

| Waktu atau sudut pandang | Yang boleh diketahui | Yang ditahan |
|---|---|---|
| Warga biasa di Laren | Legenda ras lain, cerita banjir, penginapan Aldren, pekerjaan Mira. | Kebenaran kosmologi, jati diri Aldren, garis Avelin Mira. |
| Penyelidikan Season 1 | Reruntuhan, sumber arsip yang tidak utuh dan kemungkinan ada kerajaan hilang. | Kepastian bahwa Nivara terbang ke Ilyon. Jalur benua kedua belum dapat dilayari umum. |
| Ekspedisi ke Soreth | Bukti material kuno dan peninggalan beberapa ras. | Hubungan keluarga tertentu tidak terbukti hanya karena suatu bahan serupa. |
| Pembukaan Ilyon | Arsip dan kesaksian Nivara dapat diuji bersama catatan di Ardela. | Akibat politik, pilihan tokoh dan penemu pertama tidak perlu sama di dua media. |

## Titik yang memerlukan keputusan berikutnya

- Penerapan denah Laren dalam permainan perlu dinilai dari waktu tempuh, jalur air dan fungsi layanan yang berulang. Ukur perjalanan sebelum mengunci ukuran area permainan.
- Aturan penemuan, atribusi kelompok, ekonomi dan kepemilikan tanah belum diuji. Penyelesaian quest yang ada di dokumen masih menggambarkan pilihan desain.
- Rincian tatanan peradaban kuno, nama lembaga penelitian, hukum sihir, daftar pejuang terakhir dan sanksi perjanjian belum dipastikan dalam catatan ini.
- Naskah awal karakter dapat berubah. Detail yang tidak dapat dipulihkan dari pembicaraan lama dibiarkan terbuka alih-alih ditetapkan dari kode pilihan tanpa uraian.
