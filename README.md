# Raveldis • Catatan pengembangan

[Raveldis DevOps](automation/README.md) · [Kontrol](automation/control.json) · [Antrean P1](automation/backlog.json)

**MMORPG PC dan mobile · Serial animasi orisinal · Fantasi tinggi**
[CI Hulu Laren](https://github.com/ridho1141haha/development1/actions/workflows/laren.yml) memeriksa data lokal yang terlacak, hasil build, regresi Node dan Chromium setiap push dan pull request. Simpan hasil observasi di `playtest-private/`. Jangan unggah token, data dunia atau naskah privat.

[P0-A • hasil simulasi agen](docs/gameplay/p0-a-hulu-laren.md) · [P1 • skrip Unity 6 URP](unity/P1/README.md). Persiapan graybox berjalan paralel dengan uji manusia P0-B. D1–D4 tetap rancangan jangka panjang. Server HTTP dengan snapshot dan penyimpanan JSON sinkron hanya untuk prototipe. Uji beban, latensi, putus sambung dan pemulihan data sebelum memilih arsitektur produksi.

## Fokus sekarang • Uji pembuka Hulu Laren

**Fitur JS/Canvas dibekukan.** Pakai [versi uji 8ccfcc3](https://github.com/ridho1141haha/development1/blob/8ccfcc322ff0f2f74eee1b67684bf592414c0001/prototipe/laren/standalone.html) untuk semua peserta. Unduh HTML, buka **Uji pemain baru** dan baru serahkan perangkat. Amati 3–5 pemain, masing-masing hingga 15 menit. Apakah mereka menyelidiki kejanggalan tanpa penanda misi dan tanpa bocoran? Belum ada hasil manusia.

**Sesudah observasi** — gunakan Unity 6 URP untuk menguji pembuka yang sama di Windows dan Android. [Batas pekerjaan dan keputusan](docs/keputusan.md#arah-berikutnya--hulu-laren-3d).

**Satu peta untuk menguji perjalanan dari langkah pertama sampai perubahan yang bisa dipakai pemain lain.** Raveldis tetap menargetkan MMORPG PC dan mobile di dunia Mirvaska. Lore dijeda di 4.13.

[Desain D1 • Identitas dan kehidupan pemain](docs/desain/d1-identitas-pemain.md) mencakup jangkar jiwa, kematian, usia, warisan, pernikahan dan dendam NPC. Implementasi sistem keluarga ditunda.

[Progres proyek](docs/progres.md) · [Desain D4.1–20 • Pertarungan dan senjata](docs/desain/d4-combat-dan-senjata.md)

[Desain D3 • Progresi karakter](docs/desain/d3-progresi-karakter.md) membahas level, atribut, latihan, profesi, perlengkapan, NPC, endgame dan privasi profil.

[Desain D2 • Hukum, keamanan dan pemerintahan](docs/desain/d2-hukum-dan-pemerintahan.md) membahas penjara, buronan, perlindungan PvP, peradilan, jabatan dan kewarganegaraan. Masih berupa rancangan.

[**Panduan G10**](docs/gameplay/g10-vertical-slice.md) · [Uji pemain baru](docs/gameplay/g10-uji-pemain.md) · [Hasil pengujian](docs/gameplay/g10-acceptance-report.md) · [Keputusan teknis](docs/gameplay/g10-decision-log.md) · [Roadmap](docs/roadmap.md)

- **Main sendiri** — buka [standalone.html](prototipe/laren/standalone.html) dari salinan lokal. Untuk sesi pengamatan tanpa mengubah slot lama, pilih **Uji pemain baru**.
- **Main bersama** — jalankan `node prototipe/laren/server.cjs` dari akar repo dengan Node.js 22+. Buka [server lokal](http://127.0.0.1:8787) di dua profil browser terpisah dan pilih **Masuk dunia bersama**. Jangan membuka server ke internet.
- **Status uji** — dua klien HTTP dapat mengubah dunia, lalu pemain ketiga memakai jalur hasil perbaikan setelah server dimulai ulang. Keadilan atribusi, pengalaman manusia selama 15 menit, input ponsel fisik dan kapasitas produksi masih terbuka.

[Gerak G3](docs/gameplay/g3-movement-traversal.md) · [Combat G4](docs/gameplay/g4-combat-system.md) · [Sihir G5](docs/gameplay/g5-integrasi-laren.md) · [Atribut G6](docs/gameplay/g6-level-progression.md) · [Profesi G7](docs/gameplay/g7-skill-profesi-build.md) · [Penemuan G8](docs/gameplay/g8-exploration-discovery.md) · [Monster G9](docs/gameplay/g9-monster-ai.md)

## G2 • 15 menit pertama di Laren

**MMORPG PC dan mobile tetap menjadi tujuan. Lore dijeda pada 4.13.** Di Gerbang Gandum, kendali langsung ada di tangan pemain. Apa yang membuatnya mengambil langkah pertama tanpa daftar tugas?

[**Baca desain G2**](docs/gameplay/g2-15-menit-pertama.md) · [Cara mencoba dan menguji](docs/gameplay/g2-uji-pembuka.md) · [Roadmap G1–G10](docs/roadmap.md) · [Keputusan](docs/keputusan.md)

Untuk uji tanpa bocoran, jalankan [Pagi di Laren](prototipe/g2/index.html) dari salinan repo sebelum membaca rincian desain. Dua area lokal memadatkan sebagian pengalaman pembuka. Tidak ada syarat bermain selama 15 menit. Contoh G2 ini tetap lokal. Uji manusia masih terbuka.

## G1 • Identitas gameplay dan core loop

Pertanyaan G1 adalah bagaimana penemuan satu pemain bisa memberi orang berikutnya keputusan yang menarik.

[**Baca G1**](docs/gameplay/g1-identitas-dan-core-loop.md) · [Cara mencoba lintasan](docs/gameplay/g1-uji-lintasan.md) · [Roadmap G1–G10](docs/roadmap.md) · [Keputusan](docs/keputusan.md)

Di [Jejak di Punggung Kapur](prototipe/g1/index.html), pilih rute, baca arus dan buktikan arah pulang setelah hujan. Dua giliran memakai satu perangkat. Simpan tiga berkas permainan sesuai panduan uji untuk memainkannya. Hasil lokal belum menguji jaringan atau pengalaman 15 menit penuh.

## Lore terakhir • 4.13, dua pemain di Pasar Timbang

Kendi berangkat membawa surat dan keluar dari permainan. Ranting masuk sesudahnya, memegang ujung selembar terpal dan menulis namanya di bawah nama orang yang belum pernah ia temui. Tiga hari kemudian, dua benda di serambi masih bisa menceritakan pilihan mereka.

[Dua belas mangkuk](docs/cerita/dua-belas-mangkuk.md) · [Tiga waktu kedatangan](docs/desain/quest-bercabang-laren.md) · [Satu riwayat bersama](docs/desain/riwayat-dunia-bersama.md)

Coba baca percakapan di meja Vela lebih dulu. Bandingkan satu pertanyaan yang sama ketika Kendi lebih dulu membantu di bengkel, menitipkan surat atau meninggalkan pasar.

## 4.12 • Sepekan tanpa pemain

Runi mengundang ayahnya makan malam. Ayahnya penjaga malam. Selagi anak itu mencari jam yang pas, satu karung gandum pulang ke gerbang, seorang kusir kehilangan pesanan dan dua orang harus memilih siapa yang boleh pergi belajar.

[Makan malam pukul lima pagi](docs/cerita/makan-malam-pukul-lima-pagi.md) · [Jadwal warga](docs/ardela/sepekan-di-laren.md) · [Dunia tanpa pemain](docs/desain/laren-tanpa-pemain.md)

Pekan ketiga bulan Tuai mengikuti satu kemungkinan sejarah di Laren. Baca ceritanya dahulu atau periksa dari mana tiap tokoh memperoleh kabar dan apa yang berubah bila gerobak pengganti penuh.

## 4.11 • Kepercayaan dan kalender Laren

Ketika seluruh rombongan berjalan menuju Bukit Piagam, seorang anak pembawa dua mangkuk sup malah berbalik. Ikuti dia untuk melihat bagaimana keluarga yang berbeda keyakinan memperingati banjir yang sama.

[Anak yang berjalan turun](docs/cerita/anak-yang-berjalan-turun.md) · [Agama dan adat](docs/ardela/kepercayaan-laren.md) · [Kalender dan usia NPC](docs/ardela/kalender-laren.md) · [Jalur Tiga Suar](docs/desain/jalur-tiga-suar.md)

**Arah pengembangan.** Ardela didahulukan. Soreth disiapkan untuk pembaruan besar Season 2. Perhitungan 72 hari nyata dan laju waktu 3,75× adalah usulan untuk diuji. Pencapaian di dalam dunia ikut menentukan keberangkatan.

## 4.10 • Kehidupan NPC di Ardela

Dua orang mengajak seorang petani pergi. Ia mengulurkan tali dan meminta mereka mengikat gandum. Apa yang terjadi bila tak satu pun bersedia membantunya?

[Kisah Nela](docs/cerita/satu-petak-di-ujung-parit.md) · [Cara NPC mengambil keputusan](docs/desain/kehidupan-npc.md) · [Pendamping, pernikahan dan nasib](docs/desain/pendamping-dan-nasib-npc.md)

Pengembangan bagian 4.10 ini menguji rutinitas, tindakan sukarela, cedera menetap dan sebuah quest yang bisa dilanjutkan dari bukti lama. Nasib Nela dalam tiap cabang hanya berlaku untuk simulasi.

## 4.10 • Ekonomi dan percakapan

Berapa lama Levan dan temannya harus bekerja untuk membeli perahu pertama? Ikuti [enam keping upah di Laren](docs/ardela/uang-dan-biaya-hidup.md), lalu telusuri [perjalanan gandum dari ladang sampai menjadi roti](docs/desain/ekonomi-laren.md).

**Percobaan dialog NPC.** [Bagaimana Aldren menjawab pemain](docs/desain/dialog-npc.md) membahas obrolan bebas, pengetahuan setiap tokoh, memori per tamu dan waktu yang tepat menggunakan model bahasa. Harga, transaksi, hadiah serta kemajuan dunia tetap diputuskan sistem permainan.

## 4.9 • Guild dan profesi

Di Teluk Laren, satu rumpun pohon sedang melintasi jalur perahu. *Pipit* terpaksa berbalik. Saat sandar, para awak menerima tagihan perbaikan. Baca [Pasak yang Harus Patah](docs/cerita/pasak-yang-harus-patah.md) atau mulai dari [magang Jori di Palu Tiga](docs/ardela/serikat-profesi.md).

[Guild di Laren](docs/ardela/guild-laren.md) memperlihatkan tiga cara warga mengelola usaha bersama. [Rancangan guild pemain](docs/desain/guild-pemain.md) merinci kepemilikan, upah dan pembagian risiko tanpa mewajibkan pemain solo mendaftar.

## 4.8 • Penjelajahan

[Balai Ekspedisi Laren](docs/ardela/balai-ekspedisi.md) mencatat siapa yang berangkat, siapa yang kembali dan siapa yang masih perlu dicari. Di seberang halamannya, [Persekutuan Lintas Rami](docs/ardela/lintas-rami.md) menyediakan rekan, latihan dan peralatan. Pendatang bebas memakai layanan kota tanpa bergabung.

Ikuti [Levan Orr](docs/karakter/levan-orr.md) dalam [Kuahnya Dipisah](docs/cerita/kuahnya-dipisah.md), lalu [Dua Lampu di Air](docs/cerita/dua-lampu-di-air.md). Versi permainan membiarkan penemu dan urutan kejadian ditentukan oleh pemain.

## Cerita awal

Di Laren, delapan orang pulang dari sebuah ekspedisi. Buku keberangkatan mencatat delapan nama. Di penginapan, satu porsi sup tak diambil. Keesokan paginya, Mira menerima bukti upah untuk sembilan orang.

Itulah pembuka kisah [Satu Nama Kurang](docs/cerita/satu-nama-kurang.md). Pemain yang mencari orang kesembilan bisa menemukan jalan yang kelak dipakai kafilah, mengubah harga barang, dan meninggalkan namanya di atlas. Pemain lain kemudian hidup dengan hasil penemuan itu.

**Raveldis** adalah judul kerja game dan serial animasi. Dunia utama keduanya bernama **Mirvaska**. Petualangan pemain dimulai di kota Laren, di benua Ardela. Keduanya berbagi sejarah awal yang sama, lalu pilihan pemain dan tokoh utama anime bisa menghasilkan dua sejarah berbeda.

> Catatan kreator disimpan terpisah. Riwayat Git lama masih mengandung spoiler. Untuk playtest, bagikan hanya HTML versi uji.

## Cara membaca

- **Disepakati** berarti keputusan yang telah dipilih untuk menjadi fondasi proyek.
- **Usulan** berarti rancangan yang masih dapat diubah, termasuk pilihan lama yang belum diterapkan dalam cerita.
- **Keputusan penulis** mengisi rincian kreatif di luar fondasi awal.
- **Terbuka** berarti belum ada keputusan atau rincian awalnya belum bisa dipastikan.
- **Rahasia kreator** menjelaskan batas pengetahuan tokoh dan pemain. Sebuah rahasia bisa berstatus disepakati maupun usulan.

Edisi II · 25 Desember 2026 · Bahasa Indonesia · Gameplay G10 · Lore 4.13.

## Mulai di Laren

[**Baca asal-usul, delapan distrik dan fasilitas Laren**](docs/ardela/laren.md) · [Keputusan terbaru](docs/keputusan.md) · [Roadmap dan progres](docs/roadmap.md)

![Denah kota awal Laren dengan dua tepi sungai dan tiga jembatan](docs/peta/laren.webp)

## Dari Gerbang Gandum sampai pelabuhan

| Bagian | Bacaan |
|---|---|
| 4.1 · Kota awal | [Sejarah, distrik dan fasilitas Laren](docs/ardela/laren.md) |
| 4.2 · Pemerintahan | [Irena dan Dewan Delapan](docs/ardela/pemerintahan-laren.md) · [Keluarga bangsawan](docs/ardela/bangsawan-laren.md) |
| 4.3 · Kehidupan warga | [Penginapan Gandum Emas](docs/ardela/gandum-emas.md) |
| 4.4–4.5 · Tesa dan siput gema | [Satu Nama Kurang](docs/cerita/satu-nama-kurang.md) |
| 4.6 · Penemuan dan dampak | [Lebar Sebuah Jalan](docs/cerita/lebar-sebuah-jalan.md) · [Pencatatan jasa](docs/desain/jasa-penemuan.md) |
| 4.7 · Serial | [Levan Orr](docs/karakter/levan-orr.md) · [Episode pembuka](docs/cerita/kuahnya-dipisah.md) |
| 4.8 · Penjelajahan | [Balai Ekspedisi](docs/ardela/balai-ekspedisi.md) · [Lintas Rami](docs/ardela/lintas-rami.md) · [Dua Lampu di Air](docs/cerita/dua-lampu-di-air.md) |
| 4.9 · Guild dan profesi | [Guild Laren](docs/ardela/guild-laren.md) · [Serikat dan magang](docs/ardela/serikat-profesi.md) · [Pasak yang Harus Patah](docs/cerita/pasak-yang-harus-patah.md) · [Aturan permainan](docs/desain/guild-pemain.md) |
| 4.10 · Ekonomi dan dialog | [Harga di Laren](docs/ardela/uang-dan-biaya-hidup.md) · [Pasar dan perdagangan](docs/desain/ekonomi-laren.md) · [AI untuk NPC](docs/desain/dialog-npc.md) |
| Pendalaman 4.10 · Hidup warga | [Kisah Nela](docs/cerita/satu-petak-di-ujung-parit.md) · [Cara NPC mengambil keputusan](docs/desain/kehidupan-npc.md) · [Pendamping, pernikahan dan nasib](docs/desain/pendamping-dan-nasib-npc.md) |
| 4.11 · Kepercayaan dan waktu | [Anak yang berjalan turun](docs/cerita/anak-yang-berjalan-turun.md) · [Agama dan adat](docs/ardela/kepercayaan-laren.md) · [Kalender dan usia NPC](docs/ardela/kalender-laren.md) · [Jalur Tiga Suar](docs/desain/jalur-tiga-suar.md) |
| 4.12 · Sepekan tanpa pemain | [Makan malam pukul lima pagi](docs/cerita/makan-malam-pukul-lima-pagi.md) · [Jadwal warga](docs/ardela/sepekan-di-laren.md) · [Dunia tanpa pemain](docs/desain/laren-tanpa-pemain.md) |
| 4.13 · Pemain yang datang belakangan | [Dua belas mangkuk](docs/cerita/dua-belas-mangkuk.md) · [Tiga waktu kedatangan](docs/desain/quest-bercabang-laren.md) · [Satu riwayat bersama](docs/desain/riwayat-dunia-bersama.md) |

## Daftar bacaan

| Bab | Isi |
|---|---|
| [Atlas Mirvaska](docs/dunia/atlas.md) | Peta dan batas penjelajahan Ardela. |
| [Patah Zaman](docs/dunia/patah-zaman.md) | Jejak bencana dalam sejarah Ardela. |
| [Kronologi dan Edrava](docs/ardela/sejarah.md) | Persekutuan pangan, wilayah kekaisaran, dua meterai dan lahirnya negara modern. |
| [Delapan kerajaan](docs/ardela/kerajaan.md) | Pemerintahan, kepentingan, semua 28 hubungan bilateral dan kemungkinan quest. |
| [Lima kerajaan yang runtuh](docs/ardela/kerajaan-runtuh.md) | Ostara, Kordun, Belora, Dalmor dan Selka. |
| [Kota Laren](docs/ardela/laren.md) | Sejarah kota, ukuran, fasilitas, kehidupan sehari-hari dan rute pertama. |
| [Desain MMORPG](docs/desain/mmorpg.md) | Eksplorasi, dampak bagi pemain lain, politik dan pembukaan musim. |
| [Serial animasi](docs/desain/anime.md) | Dua sejarah, hubungan MC dan Mira serta arah episode awal. |

## Warga Laren

- [Aldren](docs/karakter/aldren.md), pemilik Penginapan Gandum Emas.
- [Mira Senn](docs/karakter/mira.md), kartografer Balai Ekspedisi.

## Peta Ardela

[Politik Ardela](docs/peta/ardela.webp) · [Edrava](docs/peta/edrava.webp) · [Kerajaan yang runtuh](docs/peta/kerajaan-runtuh.webp) · [Laren](docs/peta/laren.webp)

Peta lama mempertahankan nomor draf dan catatan pada waktu pembuatannya. Gunakan [daftar keputusan](docs/keputusan.md) untuk status terkini. Dokumen ini merangkum rancangan dan keputusan proyek. Alat lokal untuk Aldren, Nela, kalender, pekan warga dan pilihan dua pemain terpisah dari game. Prototipe MMORPG daring dan produksi episode animasi belum terverifikasi.
