# Roadmap dan progres proyek

[Indeks tematik](../README.md) · [Keputusan dan pertanyaan terbuka](keputusan.md)

**Fokus aktif • P0-B dan P1 terbatas.** [P0-A](gameplay/p0-a-hulu-laren.md) · [Graybox](../unity/P1/README.md) · [Panduan](gameplay/g10-vertical-slice.md) · [Uji 15 menit](gameplay/g10-uji-pemain.md) · [Hasil tes](gameplay/g10-acceptance-report.md) · [Keputusan prototipe](gameplay/g10-decision-log.md)

Lore dijeda pada 4.13. Tujuan akhir tetap MMORPG PC dan mobile. Pertanyaan G2 tetap terbuka. Apakah pemain di Laren menentukan tujuan sebelum diberi perintah, lalu memilih kegiatan kedua setelah hasil pertama?

[Desain 15 menit pertama](gameplay/g2-15-menit-pertama.md) · [Uji pembuka tanpa bocoran](gameplay/g2-uji-pembuka.md) · [Sumber G2](../prototipe/g2/index.html)

[Identitas gameplay dan core loop](gameplay/g1-identitas-dan-core-loop.md) · [Uji satu lintasan](gameplay/g1-uji-lintasan.md) · [Sumber percobaan](../prototipe/g1/index.html)

## D1 • Keputusan desain jangka panjang

- [x] Catat [D1.1–D1.11](desain/d1-identitas-pemain.md) beserta batas pengetahuan NPC dan pilihan yang masih terbuka.
- [ ] Setelah pembuka dapat dimainkan, uji pertolongan, kematian, tempat kembali dan putus koneksi. Ukur dampak waktu tunggu sebelum mengunci penalti.
- [ ] Tunda produksi keluarga, kelahiran, adopsi, pensiun, pewarisan dan konflik antargenerasi. Skenario penerimaan D1 belum dijalankan.

## D2 • Hukum dan pemerintahan jangka panjang

- [x] Dokumentasikan [D2.1–D2.20](desain/d2-hukum-dan-pemerintahan.md) dan batas wewenang Piagam Laren.
- [ ] Setelah pembuka Hulu Laren siap, uji perlindungan korban, putus koneksi dan penangkapan tanpa menggandakan hukuman atau hadiah.
- [ ] Sebelum produksi peradilan dan politik, uji konflik kepentingan, banding, pemulihan korban serta pelantikan lintas negara. Seluruh skenario D2 masih berupa rencana.

## D3 • Perkembangan jangka panjang

- [x] Catat [D3 • Progresi karakter](desain/d3-progresi-karakter.md) dan pisahkan rincian naratif dari materi publik.
- [ ] Sesudah observasi pembuka, bandingkan lintasan kedua, jalur nonmagis dan kesempatan pemain terlambat. Uji privasi profil sebelum menampilkan statistik multiplayer.
- [ ] Tunda sistem generasi, simulasi NPC skala besar dan endgame. Tetap fokus pada Hulu Laren.

## D4 • Pertarungan

- [x] Catat [D4.1–20](desain/d4-combat-dan-senjata.md) dan 12 skenario penerimaan desain.
- [ ] Setelah observasi pembuka, uji skenario A–C di graybox Windows dan Android. Lihat [progres dan prioritas pengujian](progres.md).

## Fase G • Fondasi gameplay

Fase G menghubungkan rancangan sistem dengan prototipe. Nomor menunjukkan topik. Pembuatan dan pengujian kode boleh berjalan bersama penulisan.

| Bab | Fokus | Hasil yang diperlukan | Status |
|---|---|---|---|
| [G1](gameplay/g1-identitas-dan-core-loop.md) | Identitas dan core loop | Keputusan pemain, konsekuensi dan manfaat bagi pendatang berikutnya dalam satu lintasan. | Satu lintasan dan manfaat bagi klien ketiga teruji lewat HTTP. Uji manusia terbuka. |
| [G2](gameplay/g2-15-menit-pertama.md) | 15 menit pertama | Urutan kendali, rasa penasaran, bahaya, hasil pertama, pilihan bebas dan alasan meneruskan sesi. | Pembuka lokal dan sesi uji baru tersedia. Durasi dan tujuan sukarela perlu diamati. |
| [G3](gameplay/g3-movement-traversal.md) | Gerak dan traversal | Uji karakter, kamera, tabrakan, pijakan, stamina serta masukan PC dan sentuh di area sederhana. | Arsip gerak 3D tersedia. Peta terpadu memakai 2.5D. Orbit dan sentuh fisik belum diuji bersama. |
| [G4](gameplay/g4-combat-system.md) | Pertarungan | Satu lawan dengan serangan terbaca, menghindar, balasan, risiko dan pilihan mundur. | 12 tes combat terpadu lulus. Keterbacaan dan respons pada lag belum terukur. |
| [G5](gameplay/g5-integrasi-laren.md) | Sihir | Uji satu kemampuan dengan biaya dan alternatif bagi manusia tanpa sihir. | Rute dengan sihir dan alat lulus. Peracikan sihir lanjutan masih desain. |
| [G6](gameplay/g6-level-progression.md) | Level, atribut dan perkembangan | Perubahan kemampuan yang mengubah cara menuntaskan perjalanan kedua. | XP satu kali, poin latihan, pengaruh stamina dan penyimpanan lulus tes. |
| [G7](gameplay/g7-skill-profesi-build.md) | Keahlian, profesi dan gaya bermain | Dua pendekatan pada masalah yang sama tanpa memaksa satu kelas. | Empat profesi, biaya kit dan manfaat pengiriman teruji. Keahlian masih sederhana. |
| [G8](gameplay/g8-exploration-discovery.md) | Eksplorasi aktif dan penemuan | Pengesahan bukti, atribusi bersama, kegagalan dan akses pendatang berikutnya. | Bukti dua arah dan perbaikan permanen teruji. Kredit bersama lulus uji lokal dengan toleransi 18 langkah server. |
| [G9](gameplay/g9-monster-ai.md) | Monster dan perilaku | Ancaman yang bereaksi terhadap medan dan dapat dipelajari pemain. | Patroli, aba-aba dan mundur teruji di model. Persepsi manusia belum diukur. |
| [G10](gameplay/g10-vertical-slice.md) | Vertical slice dan batas produksi | Satu pengalaman utuh yang dapat dimainkan ulang, diuji dan dipangkas sesuai biaya serta hasil. | Satu build lokal dan server HTTP. Pemulihan paksa serta pendatang ketiga lulus. Playtest terbuka. |

### Urutan pembuktian

| Skala uji sementara | Yang harus dibuktikan sebelum memperluas |
|---|---|
| Satu perangkat | Pilihan jalur, kendali dan umpan balik bisa dipahami tanpa pendamping. Bandingkan pengalaman pertama dan kedua. |
| Dua klien, satu dunia kecil | Pemain pertama keluar. Pemain kedua masuk, melihat hasilnya dan menambah bukti. Muat ulang layanan. Nama, urutan, akses dan hadiah tetap konsisten. |
| Kelompok kecil, misalnya 2–4 pemain | Dua laporan serentak, satu pemain putus koneksi, koreksi rute, pembagian jasa, waktu tunggu dan biaya penyimpanan. |
| Uji gabungan, misalnya 4–16 pemain | Amati perebutan aktivitas, keterbacaan layar, manfaat bagi pemain baru dan biaya tiap sesi. |
| Perluasan menuju MMORPG | Naikkan kapasitas berdasarkan pengukuran beban, biaya, kestabilan dan kebutuhan konten. Tidak ada angka kapasitas produksi yang dijanjikan. |

### Status G1–G10 dan pekerjaan terdekat

- [x] Tetapkan posisi eksplorasi, tantangan, kemajuan pribadi, jasa pertama dan manfaat bersama.
- [x] Sediakan satu contoh yang dapat dikendalikan langsung dengan dua peran bergantian. Periksa logika lintasan, arus, syarat bukti dan pemuatan tahap lokal.
- [ ] Jalankan [playtest G1](gameplay/g1-uji-lintasan.md). Catat kegagalan, pilihan rute, pemahaman Ranting dan alasan mencoba ulang.
- [x] **G2** — rancang 15 menit pertama dari pengambilan kendali hingga tujuan kedua. Izinkan pemain langsung menuju kincir.
- [x] Periksa kiriman perahu, pergantian pemain, lintasan, bukti arah balik dan pemulihan tahap di contoh lokal.
- [ ] Jalankan [uji awal G2](gameplay/g2-uji-pembuka.md) dengan pemain baru. Catat pilihan sukarela, penggunaan bantuan dan alasan mencoba lagi. Ulangi pada lintasan 15 menit penuh ketika ruang gerak G3 tersedia.
- [x] Buat prototipe gerak G3 dan satukan aturan G4–G9 di [Hulu Laren](../prototipe/laren/README.md).
- [x] Uji konflik dua klien HTTP dan manfaat bagi pendatang ketiga setelah restart server.
- [x] Koreksi kredit serentak untuk laporan, verifikasi dan perbaikan. Bekukan fitur JS/Canvas.
- [ ] Amati 3–5 pemain baru, maksimal 15 menit per orang. Cari bukti bahwa pemain membentuk dugaan dan mengujinya tanpa penanda misi. Catat kegiatan kedua yang dimulai secara sukarela.
- [ ] Uji dua rute lalu gunakan catatan manusia untuk menentukan revisi pembuka di Unity 6 URP untuk Windows dan Android. Batasi area pada Hulu Laren.
- [ ] Uji dua sampai empat pemain nyata. Periksa penyimpanan browser, ponsel fisik, pertarungan bersama, latensi, kehilangan paket dan keadilan kredit.
- [ ] Profilkan biaya tiap langkah simulasi, bandwidth dan penulisan state sebelum uji 4–16 klien. Evaluasi prediksi, autentikasi dan migrasi data sebelum perluasan.

Contoh G1 dan G2 tetap terbatas pada satu perangkat. Lima alat terdahulu mencakup obrolan Aldren, keputusan Nela, kalender, pekan warga dan dua pemain di pasar. Uji otomatis Hulu Laren belum mengukur pengalaman manusia, kapasitas MMORPG atau integrasi AI generatif.

## Peta jangka panjang • Sepuluh fase kerja

| Fase | Pokok pembahasan | Status dokumentasi |
|---:|---|---|
| 1 | Sejarah kuno dan kepercayaan | Fondasi dunia disimpan terpisah. |
| 2 | Geografi dunia | Skala permainan masih terbuka. |
| 3 | Politik, suku dan sejarah Ardela | Fondasi disepakati. |
| 4 | Kehidupan masyarakat, kota awal dan NPC | Lore dijeda di 4.13. Kisah Tesa, Balai, guild, ekonomi, kalender, pekan warga dan dampak tindakan dua pemain terdokumentasi. |
| 5 | Sistem inti MMORPG | G1–G10 tersedia pada lingkup prototipe. Penemuan bersama lulus uji HTTP lokal. |
| 6 | Desain Season 1 | Ardela dipilih. Cakupan wilayah yang benar-benar dapat dimainkan belum dikunci. |
| 7 | Prototipe | Lima alat terdahulu, G1–G5 lokal dan Hulu Laren terpadu. Playtest terbuka. |
| 8 | Multiplayer | Konflik dan pemulihan server lokal teruji. Latensi, keadilan, keamanan dan kapasitas masih terbuka. |
| 9 | Produksi dan pengujian Season 1 | Memerlukan ruang lingkup dan bukti hasil pengujian. |
| 10 | Soreth dan ekspansi selanjutnya | Soreth untuk Season 2. Rute sesudahnya dipengaruhi penemuan pemain. |

Produksi serial dan perluasan wilayah ditunda hingga rilis awal memperoleh bukti penggunaan. Urutan fase adalah alat perencanaan. Menguji ide gameplay skala kecil dapat dimulai sebelum semua lore selesai.

## Daftar kerja jangka panjang

Tanda centang mencatat hasil penulisan yang sudah ada pada edisi ini. Adanya naskah desain tidak membuktikan hasil implementasi.

### Satu perjalanan di Laren

- [ ] Uji denah yang menghubungkan pelabuhan, pasar, Penginapan Gandum Emas, ladang Aldren, dan gerbang kota.
- [x] Tetapkan kebutuhan, pekerjaan, dan rahasia NPC yang ditemui dalam satu perjalanan awal.
- [x] Rancang satu jalur untuk penjelajah, perajin, dan pedagang agar mereka bisa berkontribusi pada penemuan yang sama.
- [x] Buat keadaan dunia sebelum dan sesudah jalur itu dibuka.

**Hasil yang dicari.** Pemain baru memahami sendiri mengapa menjelajah bermanfaat bagi pemain lain.

### Aturan penemuan dan rancangan MMORPG

- [ ] Tentukan bukti penemuan, cara pengesahan, cakupan perubahan dunia, dan pencatatan kontribusi individu serta kelompok.
- [x] Putuskan penanganan penemuan serentak, informasi yang ditahan guild, jalur yang belum aman, dan pemain yang terlambat bergabung.
- [ ] Hubungkan eksplorasi dengan pertarungan, sihir, profesi, perdagangan, kematian, perjalanan, dan reputasi.
- [x] Pisahkan perubahan yang dapat dipulihkan dari peristiwa sejarah permanen.

**Hasil yang dicari.** Contoh jalur Laren dapat dimainkan melalui beberapa profesi dan tetap bermakna setelah penemuan pertama.

### Prototipe PC dan mobile

- [ ] Tentukan teknologi klien dan server, kontrol, kebutuhan sinkronisasi, dan target perangkat.
- [ ] Uji peta kecil Laren, dua klien, satu rute, satu penemuan, dan satu perubahan permanen.
- [ ] Pastikan pemain kedua melihat hasil pemain pertama setelah masuk ulang. Uji pula dua laporan yang tiba hampir bersamaan.
- [ ] Uji keterbacaan petunjuk, waktu tempuh, dan antarmuka peta pada layar ponsel.

**Hasil yang dicari.** Perubahan dunia tersimpan dan dapat disaksikan bersama. Performa produksi penuh belum dapat disimpulkan dari prototipe ini.

### Season 1 di Ardela

- [ ] Tentukan wilayah yang benar-benar dapat dimainkan, berbeda dari seluruh wilayah yang sudah ada dalam lore.
- [ ] Pilih konflik awal, aktivitas profesi, ancaman, dan peristiwa yang dapat berubah tanpa memaksa semua pemain menjalani satu cerita.
- [ ] Tentukan petunjuk opsional Nivara dan beberapa cara mengumpulkan bekal serta informasi pelayaran ke selatan.
- [x] Rancang akses bagi pendatang baru setelah rute besar terbuka.
- [ ] Uji jadwal beberapa gelombang, bukti pulang dan akses tiket bagi pemain yang datang belakangan.

**Hasil yang dicari.** Ardela tetap berguna setelah benua kedua dapat dikunjungi.

### Soreth dan musim berikutnya

- [x] Rancang ekspedisi pembukaan Soreth sebagai benua kedua pada Season 2.
- [ ] Uji pemicu di pesisir Ardela. Pembuatan daratan Soreth mengikuti pembaruan besar selanjutnya.
- [ ] Untuk musim berikutnya, tentukan beberapa rute yang siap dikembangkan dan bagaimana pencapaian pemain memengaruhi urutan pembukaan.

### Jalur paralel • Anime

- [x] Tentukan identitas MC di dunia nyata, alasan bermain, batas waktu bermain, dan konflik pribadinya.
- [x] Tentukan bagaimana kegiatan di game memengaruhi hidupnya di luar permainan.
- [x] Tulis premis episode pertama dan contoh perbedaan sejarah antara serial dan permainan.
- [ ] Susun garis besar satu musim tayang, termasuk pilihan pribadi Levan di luar permainan.
- [ ] Buat naskah, storyboard, dan uji visual singkat setelah arah cerita dipilih.

## 4.8 • Balai Ekspedisi dan organisasi penjelajah

| Dokumentasi yang sudah tersedia | Yang perlu diuji saat ada prototipe |
|---|---|
| [Empat bagian Balai, alur informasi dan wewenang](ardela/balai-ekspedisi.md) | Laporan darurat dan pengesahan atlas dapat diproses terpisah. Tugas tetap tersedia saat Mira pergi. |
| [Lintas Rami dan tiga kelompok lapangan](ardela/lintas-rami.md) | Pemain solo dapat melapor tanpa guild. Pendamping pengganti tersedia. Putus sambungan tidak dianggap hilang. |
| [Dua Lampu di Air](cerita/dua-lampu-di-air.md) | Tiga temuan dapat masuk dalam urutan berbeda. Alur tidak dibuka hanya karena lampunya diperbaiki. |
| [Levan Orr](karakter/levan-orr.md) | Peran Levan dalam serial tidak mengunci pencapaian pemain. |

## 4.9 • Guild dan serikat profesi

| Sudah ditulis | Uji berikutnya |
|---|---|
| [Tiga guild Laren](ardela/guild-laren.md) dan [serikat profesi](ardela/serikat-profesi.md) | Jori dapat magang sambil tetap bisa ditemui. Pekerja lepas bisa meminta uji setara. |
| [Aturan pemain dan contoh biaya](desain/guild-pemain.md) | Uji kepemilikan bersama, titipan saat anggota keluar, pengganti pengurus dan sengketa giliran. |
| [Pasak yang Harus Patah](cerita/pasak-yang-harus-patah.md) | Temukan retak sebelum berangkat, hindari akar atau buktikan penyebab kerusakan setelah pulang. |

## 4.10 • Ekonomi dan percakapan NPC

| Hasil pengembangan | Uji berikutnya |
|---|---|
| [Satuan uang dan daya beli](ardela/uang-dan-biaya-hidup.md) | Bandingkan pemain baru, perajin dan pengangkut. Ukur waktu nyata untuk menumpang, menyewa serta membeli perahu. |
| [Perubahan stok dan harga pasar](desain/ekonomi-laren.md) | Periksa hujan singkat, gangguan berkepanjangan, pasokan alternatif, gudang kosong dan pasar yang pulih. |
| [Dialog selektif Aldren](desain/dialog-npc.md) | Bandingkan naskah, pencocokan topik dan pemilihan balasan dengan model bahasa. Uji bahasa pemain sungguhan dan kegagalan layanan. |

Demo Aldren yang terpisah memakai 160 contoh dengan 12 topik dan aturan untuk fakta penting. Pemeriksaan lokal menilai perilaku simulasi. Belum ada bukti biaya layanan, mutu produksi atau kapasitas pemain serentak.

## Pendalaman 4.10 • Kehidupan NPC

[Kisah Nela](cerita/satu-petak-di-ujung-parit.md) · [Cara NPC mengambil keputusan](desain/kehidupan-npc.md) · [Pendamping, pernikahan dan nasib](desain/pendamping-dan-nasib-npc.md)

Simulasi lokal terpisah menggunakan satu NPC, dua tindakan pemain per hari dan empat riwayat awal. Uji kombinasi memeriksa 4 × 6 × 6 × 6 × 6 = 5.184 urutan dua hari, termasuk masukan yang bisa ditolak aturan. Pengujian sistematis memakai jawaban afirmatif pada adegan keputusan. Pemeriksaan tambahan meliputi penolakan, pulang tanpa mengukur, obrolan, giliran pendamping, catatan bersama dan antarmuka simulasi. Angka tersebut tidak mengukur banyaknya pemain yang bisa dilayani server.

- [x] Periksa pekerjaan mandiri, satu pendamping untuk dua pemohon dan pilihan quest tetap.
- [x] Uji cabang riwayat hubungan dewasa, masa pemulihan, adaptasi dan penggunaan sketsa lama setelah kehilangan.
- [ ] Jalankan di server dengan penyimpanan permanen dan dua klien. Uji giliran, perjalanan antardaerah, keluar di tengah jalan dan balasan yang terlambat.
- [ ] Hubungkan persediaan kebun, kincir dan penginapan selama satu siklus panen. Pastikan barang tidak tercipta dua kali.
- [ ] Uji inisiatif antarwarga, hubungan jangka panjang, sumber daya rumah tangga, pengalihan peran dan kebijakan kematian. Uji pengenalan suara sesudah alur teks stabil.

## 4.11 • Kepercayaan dan kalender Laren

[Anak yang berjalan turun](cerita/anak-yang-berjalan-turun.md) · [Agama dan adat](ardela/kepercayaan-laren.md) · [Kalender dan usia NPC](ardela/kalender-laren.md) · [Jalur Tiga Suar](desain/jalur-tiga-suar.md)

| Hasil penulisan | Uji lanjutan |
|---|---|
| Peringatan banjir dan dua jalan menuju bukit | Pemain yang tidak ikut pawai bisa menemukan perbaikan serta membantu tanpa mengulang hasil orang lain. |
| Lima nama yang populer, empat dalam naskah | Pastikan tokoh menyebut keyakinannya sendiri. Periksa akses layanan untuk keluarga yang tidak ikut berdoa. |
| Kalender 360 hari dan almanak lokal dengan lima rasio | Bandingkan sesi singkat, pemain akhir pekan, masa jabatan Irena dan tiga generasi pekerja. Uji di server sebelum menetapkan laju. |
| Pembukaan setelah waktu minimum dan persiapan dunia | Uji dunia sepi, dunia ramai, pembaruan terlambat, jalur tanpa pertarungan serta pendaratan tanpa kepulangan. |

## 4.12 • Sepekan saat tidak ada pemain

[Makan malam pukul lima pagi](cerita/makan-malam-pukul-lima-pagi.md) · [Jadwal warga](ardela/sepekan-di-laren.md) · [Dunia tanpa pemain](desain/laren-tanpa-pemain.md)

- [x] Tulis interaksi antarwarga pada 13–18 Tuai, dari pergantian penjaga hingga kelas baca dan pengiriman gandum.
- [x] Periksa di simulasi lokal delapan kombinasi hujan, ruang angkut dan pengganti kerja. Bandingkan keadaan akhir setelah langkah per menit, lompatan waktu dan pemulihan dari tengah pekan.
- [x] Catat tiga kemungkinan kunjungan berdurasi 20 menit dan pekerjaan yang sudah diselesaikan warga.
- [ ] Uji waktu tempuh dalam permainan, penyimpanan server saat pemain terakhir keluar, pemulihan setelah gangguan dan dua pemain yang menanyakan kejadian sama.
- [ ] Uji lebih dari satu pekan agar barang, utang, ingatan, pemulihan hubungan dan janji kerja benar-benar terbawa ke pekan berikutnya.

## 4.13 • Dua pemain datang bergantian

[Dua belas mangkuk](cerita/dua-belas-mangkuk.md) · [Tiga waktu kedatangan](desain/quest-bercabang-laren.md) · [Satu riwayat bersama](desain/riwayat-dunia-bersama.md)

- [x] Tulis satu kunjungan dari dua arah. Bandingkan apa yang muncul dalam buku kerja Vela, apa yang diketahui tiap orang dan apa yang tetap pribadi.
- [x] Periksa 15 kombinasi awal dari lima tindakan Kendi dan tiga waktu masuk Ranting. Uji 37 jalur akhir termasuk pergi tanpa mengambil pekerjaan. Periksa empat jawaban NPC pada tiap jalur.
- [x] Bandingkan pengangkut yang dipilih, pembayaran, pengembalian alat dan isi cangkir Yenna saat Ranting membantu atau pergi. Periksa surat yang tiba dua kali.
- [ ] Uji dua klien nyata, penerimaan bersamaan, penyimpanan saat koneksi putus, privasi nama dan pembayaran setelah pemulihan.
- [ ] Ukur waktu tempuh, akses profesi untuk pemain baru, kapasitas papan kerja dan jumlah pekerjaan yang layak pada jam ramai.

## Ditunda • Rencana lore 4.14, dua regu di Punggung Kapur

Usulan dua regu dari arah berlawanan tetap disimpan. Belum ada penulisan bab 4.14. Uji gameplay G1 dan G2 memakai lokasi lama tanpa melanjutkan kronologi cerita. Prioritas saat ini ialah playtest G10 di Hulu Laren.

## Uji terpenting sebelum memperluas area

Pemain pertama mengenali satu petunjuk dan melaporkan jalur baru. Pemain kedua masuk setelahnya lalu memakai jalur itu tanpa mengulang peristiwa penyelamatan. Keduanya dapat melihat siapa yang menemukan jalan dan mengapa rute dagang berubah. Kegagalan menyimpan perubahan tersebut memerlukan perbaikan sebelum penemuan serupa diperbanyak.
