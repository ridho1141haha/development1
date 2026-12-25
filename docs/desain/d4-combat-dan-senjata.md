# D4 • Pertarungan dan senjata

25 Desember 2026 · [Progres](../progres.md) · [Progresi karakter](d3-progresi-karakter.md) · [Acuan prototipe G4](../gameplay/g4-combat-system.md)

**Status** — Rancangan awal D4.1–D4.20 mencakup 150 butir. D4.1–7 mengikuti keputusan terdahulu. D4.8–20 melengkapi arah desain berdasarkan mandat lanjutan. Angka, contoh teknik dan cara implementasi masih perlu diuji. Pertanyaan utama saat bermain adalah kapan mengambil risiko, di mana berdiri dan berapa banyak tenaga yang perlu disisakan.

| Bagian | Pertanyaan utama |
|---|---|
| D4.1–7 | Bagaimana pemain mengarahkan, merangkai dan mempertahankan gerak? |
| D4.8–10 | Apa yang terjadi ketika serangan mengenai tubuh atau zirah? |
| D4.11–15 | Bagaimana gaya, sihir, alat, medan dan kendaraan mengubah peluang? |
| D4.16–18 | Bagaimana pemain bekerja sama, menyergap dan menciptakan teknik? |
| D4.19–20 | Bagaimana membandingkan keadilan antarperangkat dan mode? |

Acuan lintas bab meliputi [D1 tentang tumbang dan koneksi](d1-identitas-pemain.md), [D2 tentang perlindungan dan hukum](d2-hukum-dan-pemerintahan.md) serta [D3 tentang perkembangan dan alat](d3-progresi-karakter.md). Batas durasi pertolongan, penalti kematian dan kerusakan permanen barang tetap mengikuti keputusan bab terkait.

## D4.1 • Rasa pertarungan

1. **Tempo.** Aksi taktis bertempo sedang dengan ledakan gerak cepat. Serangan berbahaya memberi kesempatan membaca awalan. Kecepatan luar biasa membutuhkan latihan.
2. **Bobot.** Arah tubuh, pijakan, jangkauan, momentum, benturan, stamina dan cedera memengaruhi hasil. Pengecualian supernatural punya sumber, biaya dan batas yang dapat dikenali.
3. **Bahaya.** Serangan tepat ke bagian rentan bisa mematikan. Perhitungkan pelindung dan keadaan sasaran. Dalam PvP, syarat dan tanda ancaman fatal harus jelas sebelum dampak.
4. **Kemampuan pemain.** Pemula boleh menangkis serangan ahli dengan waktu yang tepat. Kekuatan, sudut, alat dan teknik menentukan seberapa jauh ia mampu mengalihkannya. Balasan tingkat tinggi tetap perlu dipelajari.

## D4.2 • Sasaran, bantuan bidik dan keadilan

1. **Pemilihan sasaran.** Bidik bebas tersedia. Jarak dekat memakai bantuan ringan secara bawaan dan kunci manual sesuai senjata. Saring sasaran sah dan terlihat, lalu timbang arah input, jarak, sasaran lama dan ancaman. Untuk proyektil, kunci membantu kamera saja. Bidik area di permukaan dan pilih sekutu untuk pemulihan.
2. **Bantuan input.** Atur perlambatan bidikan, koreksi kecil dan giroskop sesuai perangkat input aktif. Hindari penumpukan saat berpindah input. Bantuan tidak memilih kepala, menangkis atau mengelak otomatis.
3. **Presisi.** Pusat tubuh menjadi acuan umum. Pemain membidik anggota tubuh secara manual sesuai anatomi lawan, termasuk monster.
4. **Kehilangan sasaran.** Hentikan pelacakan saat pandangan tertutup dinding, asap pekat, penyamaran, teleportasi atau jarak berlebih. Indra khusus hanya memberi informasi yang sah untuk kemampuan itu.
5. **Lintas platform.** Dunia terbuka bersama. Arena bisa mengelompokkan input dan turnamen dapat memakai format campuran. Fisika, HP, biaya dan waktu aksi sama. Server memvalidasi input dengan antrean singkat dan kompensasi latensi terbatas. Ukur batas lewat uji jaringan.
6. **Serangan sekutu.** Tubuh sekutu dapat menghalangi serangan. Kerusakan mengikuti aturan wilayah dan biasanya berkurang. Teknik area berbahaya dapat menjadi pengecualian yang diberi peringatan. Perlindungan pemula dan zona aman tetap berlaku meski pemain bergabung ke party.
7. **Penilaian niat.** Tinjau urutan bidikan, gerak korban, keterlihatan, latensi, kesempatan membatalkan, pengulangan setelah peringatan dan upaya memancing insiden. Korban dapat memaafkan atau melapor. Satu insiden tidak otomatis memicu ban. Pisahkan [hukum dunia](d2-hukum-dan-pemerintahan.md) dari moderasi akun.

## D4.3 • Volume serangan, tubuh dan benturan

1. **Deteksi.** Telusuri lintasan senjata di antara pose animasi dengan sapuan volume. Gunakan sinar atau bola sepanjang jalur proyektil. Ledakan memeriksa volume dan penghalang.
2. **Tubuh.** Mulai dari 5–7 zona animasi manusia. Uji hingga sekitar 17 bila perbedaan lokasi memang berguna. Makhluk lain memakai anatomi sendiri.
3. **Menghindar secara fisik.** Merunduk atau memiringkan tubuh lewat aksi tempur dapat menghindari lintasan. Emote tidak mengubah zona sah.
4. **Kebal sesaat.** Teknik tertentu memberi jendela singkat dengan jenis ancaman yang jelas. Hindari kekebalan menyeluruh terhadap bahaya lingkungan berkepanjangan.
5. **Adu senjata.** Benturan terjadi saat lintasan bertemu. Parry perlu aksi terarah dan waktu yang tepat.
6. **Lingkungan.** Material dan sudut menentukan apakah bilah berhenti, memantul atau menembus. Ruang sempit memberi alasan mengganti tebasan dengan tusukan.
7. **Kerusakan benda.** Bedakan kerusakan visual, objek taktis yang bisa pecah dan struktur dunia yang hanya berubah lewat peristiwa terotorisasi.
8. **Antarpemain.** Gunakan dorongan lunak di kota dan benturan lebih tegas untuk formasi sah. Cegah karakter diam atau terlindungi menyumbat pintu dan titik muncul.
9. **Ukuran.** Tetapkan kategori tubuh dengan pertukaran jangkauan dan luas sasaran. Kosmetik tidak mengubah benturan. Uji perbedaan ras tersendiri.
10. **Jaringan.** Klien memprediksi gerak. Server memeriksa pose, waktu, lintasan dan identitas serangan per sasaran agar satu ayunan tidak mengenai dua kali akibat paket ulang. Teknik multipukulan punya fase terpisah.
11. **Banyak sasaran.** Kurangi momentum setelah setiap benturan. Material, teknik dan tenaga tersisa menentukan titik berhenti. Terapkan aturan sekutu di sepanjang lintasan.

## D4.4 • Senjata dan gaya

1. **Dua belas keluarga.** Pedang, kapak, pemukul, senjata galah, busur, pelontar mekanis, senjata lempar, senjata lentur, tangan kosong dan prostesis tempur, katalis magis opsional, perisai, serta benda improvisasi.
2. **Akses.** Profesi tidak mengunci senjata. Persyaratan fisik dan teknik menentukan efektivitas.
3. **Konstruksi.** Panjang, massa, titik keseimbangan, gagang, kondisi, bahan dan sifat magis memengaruhi penggunaan.
4. **Gaya.** Pemain dapat menggabungkan serangan, pertahanan, balasan, mobilitas, daya, presisi, tipuan dan formasi.
5. **Kuda-kuda.** Setiap senjata punya pilihan sikap yang mengubah sudut, jangkauan efektif dan transisi.
6. **Genggaman.** Satu tangan, dua tangan dan dua senjata mengubah kendali, tenaga serta pilihan bertahan. Peralihan membutuhkan waktu.
7. **Dominasi tangan.** Tangan kanan dan kiri dapat dilatih. Kemahiran dua tangan berkembang lewat penggunaan bermakna.
8. **Transfer.** Dasar gerak membantu keluarga sejenis. Teknik khusus perlu dibuktikan kembali.
9. **Budaya.** Perguruan daerah mewariskan gaya yang cocok dengan alat, medan dan kebiasaan setempat.
10. **Kreasi.** Pemain merakit rancangan dari komponen yang sah. Server memeriksa ukuran, massa, jangkauan dan kompatibilitas gerak.
11. **Perlengkapan langka.** Sebagian senjata dapat merespons pengguna atau menolak teknik tertentu. Sampaikan batas yang dapat diamati. Pengambilalihan kendali karakter memerlukan persetujuan pemain.

## D4.5 • Serangan dan rangkaian

1. **Pilihan.** Ringan, berat, bermuatan, berlari, melompat, setelah mengelak, balasan, dari posisi bertahan, terarah, khusus dan penyelesaian kontekstual. Setiap senjata menyediakan pilihan yang masuk akal.
2. **Komitmen.** Bedakan awalan, kontak aktif dan pemulihan. Pemain perlu bisa membaca kapan lawan sudah sulit berganti arah.
3. **Tekan dan tahan.** Awalan bersama memungkinkan ketuk untuk ringan dan tahan untuk berat dengan muatan bertahap. Sediakan pemetaan terpisah dengan waktu aksi setara.
4. **Arah.** Input sederhana memilih pola dasar. Input lanjutan memberi kendali atas arah serang.
5. **Percabangan.** Hasil kena, meleset, diblok atau beradu membuka lanjutan berbeda. Tebasan yang membentur dinding tidak langsung meneruskan kombo normal.
6. **Perangkaian.** Gabungkan gerak alami, rangkaian perguruan dan kreasi pemain. Validasi transisi di server. Setiap langkah membutuhkan input.
7. **Pembatalan.** Awalan dapat dihentikan sesuai teknik dan biaya. Momentum membatasi pembatalan pada fase aktif dan pemulihan.
8. **Tipuan.** Feint mengorbankan waktu dan tenaga untuk memancing reaksi. Pertahankan tanda gerak yang bisa dipelajari.
9. **Pengulangan.** Lawan dapat membaca pola berulang. Hindari penalti kerusakan hanya karena memakai gerakan sama.
10. **Kesempatan membalas.** Batasi rangkaian yang pasti mengenai sasaran. Beri kesempatan pulih dari rentetan kendali, termasuk saat dikeroyok.
11. **Udara.** Serangan udara mengikuti dorongan awal, gravitasi, jangkauan dan risiko mendarat. Perubahan arah ekstrem perlu teknik khusus.
12. **Ketahanan gerak.** Gerak yang sulit dihentikan tetap menerima kerusakan. Keteguhan, lokasi hantaman, inersia dan penguasaan menentukan interupsi. Benturan serentak bisa menjatuhkan keduanya.

## D4.6 • Pertahanan dan balasan

1. **Dua belas cara.** Blok, blok sempurna, parry, pengalihan, elakan, elakan sempurna, langkah kaki, adu senjata, menahan benturan dengan tumpuan, penghalang magis, perlindungan medan dan serangan balasan.
2. **Blok.** Periksa arah, cakupan, material dan tumpuan. Sebagian gaya dapat diteruskan ke stamina, keteguhan atau tubuh.
3. **Blok sempurna.** Waktu tepat mengurangi tenaga yang hilang dan mempercepat pemulihan. Daya yang melebihi kapasitas pertahanan tetap berbahaya.
4. **Usulan pengujian waktu.** Ukur dari awal pertahanan hingga kontak. Coba 0–80 ms untuk parry presisi, di atas 80 hingga 230 ms untuk parry biasa, di atas 230 hingga 350 ms untuk blok sempurna jika guard bertahan. Lebih awal beralih ke blok biasa selama ditahan. Angka ini perlu dibandingkan dengan G10.
5. **Kelayakan.** Sudut, jenis serangan, alat dan teknik harus sesuai. Parry presisi tidak menjamin bilah kecil menahan hantaman raksasa.
6. **Rangkaian.** Keberhasilan membuka tangkisan susulan lebih cepat. Kegagalan menyisakan pemulihan sehingga ketuk berulang berisiko. Menghabiskan daya tahan blok dapat mematahkan pertahanan.
7. **Elakan.** Pilih langkah, guling, luncur atau dash sesuai beban, pijakan dan teknik. Hitung ruang pendaratan.
8. **Elakan sempurna.** Beri umpan balik lokal ketika ancaman nyata nyaris mengenai tubuh. Waktu dunia bersama terus berjalan.
9. **Balasan.** Keberhasilan membuka kesempatan. Jarak, posisi, tenaga dan respons lawan menentukan apakah balasan mengenai sasaran.
10. **Proyektil.** Bedakan berlindung, memblok, membelokkan dan memantulkan. Kecepatan, bahan dan teknik membatasi tiap respons.
11. **Jalur nonmagis.** Perisai berlapis, bahan khusus, alat dan medan menyediakan pilihan menghadapi sihir. Jenis ancaman menentukan perlindungan yang tepat.
12. **Kontrol.** Awal tekan untuk parry, tahan untuk guard, elakan terpisah. Sediakan pemetaan alternatif yang menjaga biaya dan waktu di PC dan ponsel.
13. **Banyak penyerang.** Periksa setiap kontak menurut arah dan tenaga tersisa. Kemenangan di depan tidak otomatis melindungi punggung.
14. **Melindungi orang lain.** Pemain bisa menyela lintasan, menangkis untuk sekutu, membentuk dinding perisai, memasang penghalang atau menerima pukulan. Memindahkan sekutu memerlukan persetujuan atau aturan penyelamatan yang sah. Cegah pemindahan paksa ke bahaya.

## D4.7 • Stamina, kelelahan dan sumber daya

1. **Pisahkan fungsi.** HP mengukur kondisi hidup, stamina membiayai upaya singkat dan keteguhan menentukan kemampuan mempertahankan gerak. Mana, konsentrasi, kelelahan, nutrisi, hidrasi, suhu dan stabilitas spiritual berlaku sesuai konteks.
2. **Biaya upaya.** Perhitungkan massa, beban, jarak, durasi, medan, luka dan efisiensi teknik. Menahan benturan besar lebih berat daripada sekadar mengangkat perisai.
3. **Pemulihan.** Membuka jarak, menurunkan guard dan mengatur napas membantu pemulihan. Sprint, upaya berat dan tekanan terus-menerus menundanya. Tampilkan kapan pemulihan kembali aktif.
4. **Kehabisan stamina.** Pemain tetap bisa berjalan, menghadap lawan dan mencari perlindungan. Batasi tindakan berat sampai pulih. Jangan membuat karakter lumpuh hanya karena berlari.
5. **Memaksakan diri.** Izinkan satu upaya darurat yang disengaja dengan konsekuensi terbaca, misalnya pemulihan lebih lambat. Cegah penggunaan berantai sampai pulih. Input biasa tidak otomatis memicu utang tenaga.
6. **Kelelahan.** Upaya berat berkepanjangan mengurangi efisiensi pemulihan secara terbatas. Pemain dapat menurunkan intensitas dan tetap bermain. Hindari kuota bermain harian.
7. **Istirahat.** Jeda aman, kemah dan penginapan membantu pemulihan. Sesuai D3.8, saat offline hanya ada pemulihan dan konversi stimulus latihan yang sudah diperoleh. Atribut tidak menyusut dan latihan baru tidak tercipta.
8. **Makan dan minum.** Bekal mendukung ekspedisi panjang. Batasi penumpukan manfaat sejenis dengan hasil tambahan yang mengecil. Pembuka Hulu Laren tetap bisa ditempuh tanpa rutinitas makan berkala.
9. **Suhu.** Cuaca, pakaian, basah dan tempat berlindung memengaruhi beban tubuh. Beri peringatan sebelum konsekuensi berat serta cara mengatasinya dengan peralatan biasa.
10. **Konsentrasi.** Membidik, menjaga teknik dan menyalurkan efek berkelanjutan menyita sebagian kapasitas fokus. Lepaskan saat tindakan berakhir. Gangguan bisa memutus konsentrasi.
11. **Mana.** Pisahkan cadangan magis dari stamina. Teknik gabungan membayar komponen fisik dan magis masing-masing. Saat mana habis, gerakan fisik yang dikuasai tetap tersedia.
12. **Stabilitas spiritual.** Gunakan hanya saat relevan. Tampilkan gejala yang dapat dikenali karakter. Batasi informasi tersembunyi pada profil, HUD dan log pengamat sesuai D3.17.
13. **HUD dinamis.** Tampilkan HP dan stamina saat dibutuhkan, mana saat dipakai, serta peringatan kontekstual untuk kondisi lain. Padukan animasi napas, suara dan indikator visual yang tidak bergantung pada warna. Pertahankan ruang untuk kamera sentuh.
14. **Tenaga internal.** Gabungkan B dan C. Energi biologis tubuh dapat dikerahkan lewat penguasaan stamina tingkat lanjut. D, penguatan tubuh dengan mana, khusus pendekar magis. Pendekar murni dapat menghasilkan kemampuan luar biasa setelah memenuhi **dua syarat sekaligus, latihan ekstrem dan penguasaan teknik tingkat tinggi**. Level tinggi saja tidak cukup.

### Penerapan D4.7.14

| Jalur | Contoh uji | Batas yang perlu terbaca |
|---|---|---|
| Pendekar murni | Memecah batu dengan pukulan terarah setelah latihan fisik dan penguasaan teknik | Perlu tumpuan, persiapan dan waktu pulih. Tidak membutuhkan mana, alat khusus, berkah atau kutukan. |
| Pendekar magis | Menguatkan lengan dengan mana untuk menghadapi benturan serupa | Mengeluarkan mana dan tenaga fisik. Gangguan penyaluran memengaruhi penguatan. |

Coba mobilisasi tenaga biologis lewat stamina yang sudah ada sebelum menambah indikator kedua. Uji karakter dengan latihan saja, teknik saja, keduanya dan tanpa keduanya. Hanya kombinasi lengkap yang boleh membuka versi luar biasa jalur murni. Ulangi dengan mana nol. Untuk jalur magis, pastikan saat mana nol penguatan gagal sementara gerak dasar tetap berfungsi. Berlari di air dan tebasan jarak jauh masih contoh untuk menilai batas kemampuan.

## D4.8 • Kerusakan, zirah, penetrasi dan titik vital

1. **Urutan penilaian.** Periksa perlindungan sasaran dan aturan interaksi, lalu lintasan, waktu kontak, pertahanan aktif, zona tubuh, lapisan pelindung dan dampak yang tersisa. Simpan konteks hukum secara terpisah. D2 mengizinkan sebagian tindakan ilegal terjadi di dunia.
2. **Daya serangan.** Gunakan profil teknik dan alat, gerak relatif, sudut serta kualitas kontak. Atribut menentukan kemampuan menghasilkan gerak tersebut. Jangan menghitung kekuatan dua kali atau mengalikan hasil dengan selisih level.
3. **Jenis dampak.** Mulai dengan tebas, tusuk dan bentur. Pisahkan panas, listrik, kimia dan efek khusus jika memerlukan respons berbeda. Satu aksi dapat membagi dayanya ke beberapa jenis tanpa menggandakan totalnya. Sihir yang melontarkan batu tetap menghasilkan benturan.
4. **Cakupan.** Periksa lapisan yang benar-benar dilalui dari luar ke dalam. Gunakan zona permainan yang konsisten untuk semua mutu grafis. Celah kosmetik pada model dan tembusnya dua mesh saat animasi tidak membuka titik vital.
5. **Penetrasi.** Setiap lapisan dapat membelokkan, menahan atau meloloskan sebagian daya. Benturan yang diteruskan masih bisa menggoyahkan meski ujung senjata tertahan. Batasi dampak sisa sesuai bahan dan bantalan. Keausan mengikuti D3.11. Kematian tidak menambah kerusakan alat.
6. **Kritis.** Lokasi rentan, ketepatan, tenaga tersisa dan kondisi sasaran menentukan hasil. Hindari undian serangan fatal. Anatomi monster dapat berbeda, dengan petunjuk lewat perilaku, bentuk atau pengamatan.
7. **Batas satu serangan.** Pemain level 1 dapat menumbangkan veteran level 100 dalam satu serangan bila mencapai titik vital terbuka dengan daya cukup. Dalam PvP terhadap pemain sehat, syarat tambahan adalah ancaman yang sempat terbaca dan kesempatan merespons, misalnya setelah pertahanan dipatahkan dengan jelas. Serangan tersembunyi tanpa peringatan terhadap pemain sehat dibatasi hingga cedera berat. Batasi juga efek lanjutannya sampai ada kesempatan nyata untuk bertindak.
8. **Umpan balik.** Bedakan meleset, memantul, tertahan, tembus dan mengenai titik rentan lewat bunyi, gerak dan indikator opsional. Pemain bisa memahami hasil tanpa melihat nilai atribut privat lawan.

**Contoh pembanding.** Ulangi tusukan yang sama pada sisi leher yang terlindung, lalu pada bagian yang benar-benar terbuka. Jika kerah menahan ujung senjata, hitung hanya dampak yang diteruskan. Bila pemain sudah membaca ancaman dan gagal bertahan, kontak terbuka yang cukup kuat bisa membuatnya tumbang. Bila serangan ditolak oleh perlindungan PvP, seluruh dampak termasuk dorongan dan efek lanjutan dibatalkan.

## D4.9 • Luka, perdarahan dan cedera

1. **Tingkat keparahan.** Luka ringan memberi tanda dan gangguan singkat. Cedera berat membatasi fungsi terkait. Kondisi kritis memicu proses tumbang D1.2. HP mewakili kemampuan bertahan secara umum, sedangkan lokasi luka menentukan fungsi yang terganggu.
2. **Dampak setempat.** Cedera lengan mengganggu kestabilan, cedera kaki membatasi gerak eksplosif dan cedera badan mengganggu pemulihan tenaga. Pertahankan kemampuan dasar mencari perlindungan atau meminta tolong. Hindari pembalikan kontrol dan guncangan paksa.
3. **Perdarahan.** Tampilkan tingkat dan kecenderungan memburuk. Gabungkan sumber sejenis dengan batas akumulasi. Tekanan atau balutan menstabilkan keadaan. Rawat cedera tersisa dengan waktu, perawatan biasa atau sihir yang sesuai. Jangan menagih kehilangan HP yang sama saat kontak dan saat pembaruan kondisi.
4. **Pertolongan.** Bedakan menghentikan perburukan, membangunkan dan memulihkan fungsi penuh. Penolong perlu jangkauan, waktu dan kesempatan aman. Bagi tugas beberapa penolong dengan batas percepatan yang jelas. NPC perlu mengetahui kejadian dan mampu membantu.
5. **Tumbang.** Satu peristiwa hanya berakhir sekali, dengan penyelamatan atau kematian. Serangan susulan PvP tidak boleh melewati masa pertolongan atau terus memperpendeknya. Gunakan urutan waktu server saat pertolongan dan batas waktu berdekatan. Dalam waktu yang sama persis, dahulukan pertolongan yang sah.
6. **Pemulihan.** Cedera pemain dapat dipulihkan tanpa keharusan memakai sihir atau membayar pemain lain. Tidak ada kehilangan anggota tubuh permanen akibat PvP biasa. Saat terputus, ikuti D1.4. Pertahankan barang, XP dan perlindungan korban D2.10. Nasib NPC mengikuti [aturan kesinambungan](pendamping-dan-nasib-npc.md).

## D4.10 • Keteguhan, kehilangan keseimbangan dan momentum

1. **Keteguhan.** Ukur seberapa jauh aksi dapat dipertahankan saat terkena benturan. Stamina membayar usaha dan HP menanggung luka. Pemain yang kehabisan keteguhan bisa kehilangan keseimbangan meski belum terluka berat.
2. **Tumpuan.** Arah gaya, pijakan, massa yang bergerak, kuda-kuda dan kesiapan menahan menentukan respons. Perisai yang sudah ditopang dari depan efektif melawan dorongan lurus dan menyisakan sisi terbuka.
3. **Hasil.** Urutkan reaksi dari gerak kecil tanpa interupsi, aksi terputus, kehilangan langkah hingga jatuh. Dorongan berpindah tempat hanya sejauh lintasan yang sah. Cegah tembus dinding, pelontaran berulang dan penjepitan tanpa jalan keluar.
4. **Pemulihan.** Keteguhan kembali saat tekanan reda. Aksi berat yang tahan interupsi tetap menerima luka dan gaya. Serangan yang waktunya sama dapat menjatuhkan kedua pihak bila keduanya sudah memasuki fase aktif yang sah.
5. **Kendali kelompok.** Hitung rangkaian interupsi dari semua penyerang pada korban yang sama. Kurangi durasi berikutnya lalu berikan kesempatan bangkit dan bertindak sebelum dapat dikunci lagi. Lindungi dari penguncian ulang lewat pergantian jenis efek, penyerang atau hewan pendamping.

## D4.11 • Bela diri dan pertarungan jarak rapat

1. **Peran.** Pukulan, tendangan, kuncian, lemparan, pelepasan dan pelucutan memberi pilihan saat tangan kosong atau ruang terlalu sempit untuk mengayun. Setiap teknik memerlukan jangkauan, tangan bebas dan pijakan yang sesuai.
2. **Masuk jarak.** Menghadapi senjata panjang memerlukan langkah, perlindungan atau keberhasilan mengalihkan serangan. Tangan kosong biasa tidak memblokir bilah tajam tanpa risiko.
3. **Pergulatan.** Periksa ukuran, orientasi, benturan sekitar dan status kedua tokoh. Sediakan pelepasan dengan arah atau waktu yang dapat dibaca, tanpa tuntutan mengetuk cepat. Batasi lama kuncian dan cegah pergantian penahan untuk mengunci terus.
4. **Pelucutan.** Buka kesempatan mengganti alat atau mengambil kembali senjata. Kepemilikan barang pribadi tetap terjaga. Membuat orang menyerah, menangkap dan melukai memiliki syarat hukum berbeda.
5. **Puncak teknik.** Pertahankan syarat D4.7.14. Uji keunggulan pendekar murni melalui ketepatan, pengerahan tenaga dan pemulihan. Penguatan magis punya biaya mana dan risiko gangguan. Keduanya tetap tunduk pada jangkauan dan kesempatan lawan merespons.

## D4.12 • Panahan dan proyektil

1. **Tahap gerak.** Menyiapkan, membidik, melepas dan mengisi ulang memiliki waktu dan biaya sesuai alat. Tarikan lebih lama memberi kendali sampai titik optimal, lalu kelelahan mengganggu kestabilan. Sediakan opsi tekan ulang sebagai pengganti tahan.
2. **Lintasan.** Simulasikan waktu tempuh, gravitasi, jarak efektif dan penghalang. Tambahkan angin hanya bila ada petunjuk yang dapat dibaca. Sapuan dari posisi lama ke posisi baru mencegah proyektil cepat melewati benda tipis.
3. **Kamera.** Kamera menunjukkan arah yang diinginkan. Proyektil berangkat dari titik lepas aktual. Tunjukkan jika pagar dekat menghalangi walau kamera dapat melihat sasaran. Kunci sasaran tidak membelokkan proyektil setelah dilepas.
4. **Respons.** Sasaran bisa berpindah, berlindung atau menggunakan teknik D4.6. Batasi penetrasi dan pantulan menurut daya tersisa. Setiap kontak baru tetap memeriksa perlindungan dan sekutu.
5. **Amunisi.** Catat pengeluaran saat pelepasan sah. Pembatalan sebelum pelepasan tidak menghabiskan peluru atau anak panah. Satu proyektil hanya dapat dipulihkan sekali, termasuk ketika dua pemain mengambil bersamaan atau sambungan diulang.
6. **Jaringan.** Prediksi tampilan lokal agar pelepasan terasa langsung. Server menentukan lintasan dan hasil. Hindari menghitung kompensasi ganda pada saat lepas sekaligus saat mengenai sasaran. Jangan mengulang seluruh penerbangan terhadap posisi lama lawan.

## D4.13 • Integrasi senjata dan sihir

1. **Rangkaian bersama.** Ikuti [G5](../gameplay/g5-magic-system.md) untuk awalan, pelepasan dan pemulihan. Serangan fisik, penyaluran dan pertahanan bersaing memakai tangan, waktu serta konsentrasi. Kombinasi serentak memerlukan teknik yang memang mendukungnya.
2. **Biaya.** Tentukan saat pembayaran dan pengembalian sebelum teknik dipakai. Gangguan sebelum pelepasan membebankan usaha yang sudah terjadi. Setelah lepas, biaya tetap terpakai. Melakukan pembatalan berulang tidak menghasilkan sumber daya.
3. **Interaksi.** Tentukan hasil menurut kondisi sasaran, medium dan urutan kontak. Hembus dapat mengeringkan sumbu sebelum Bara menyalakannya. Denyut membantu penyelidikan sesuai batas pengetahuan dan tidak memberi pelacakan mutlak terhadap pemain tersembunyi.
4. **Kesetaraan.** Tujuan utama pembuka bisa dicapai tanpa mana aktif. Cocokkan jalur alat dan sihir menurut hasil, waktu, kebutuhan bekal dan risiko. Contohnya mengeringkan sumbu dan memakai pemantik dibandingkan dengan menyiapkan dua mantra. Pertahankan perbedaan kegunaan di luar tujuan bersama.
5. **Pertahanan.** Pisahkan pembatalan sebelum lepas, perlindungan saat kontak dan penghilangan efek tersisa. Perlindungan magis hanya menahan jenis dampak yang sesuai. Medan atau alat biasa menyediakan jawaban yang masuk akal untuk ancaman pembuka.
6. **Keterbacaan.** Awalan serangan, batas area dan arah bahaya harus terlihat pada mutu grafis rendah. Kurangi partikel sekutu sebelum mengurangi tanda bahaya. Efek gabungan tetap membawa asal tindakan dan batas PvP tiap penyumbang.

## D4.14 • Medan dan bahaya lingkungan

1. **Informasi.** Nyatakan permukaan licin, aliran air, tepian rapuh dan tempat berlindung lewat gerak, suara dan bentuk yang mudah dibaca. Uji kondisi kering dan basah di tempat yang sama sebelum memperbanyak jenis medan.
2. **Dampak.** Pijakan memengaruhi pengereman dan tumpuan. Air memengaruhi gerak serta interaksi tertentu dengan panas. Penghalang membatasi lintasan sesuai material. Hindari perubahan kontrol mendadak tanpa tanda.
3. **Asal bahaya.** Telusuri tindakan yang mengubah situasi, termasuk dorongan, perangkap, ledakan berantai, pelepasan muatan dan pengalihan monster. Pisahkan bahaya alami yang sudah ada dari tambahan bahaya buatan pemain. Bila keduanya tak dapat dipisahkan, tahan perubahan yang akan melanggar perlindungan.
4. **Batas pengaruh.** Cegah pemindahan paksa ke wilayah PvP, perusakan jalur wajib tanpa alternatif dan pemancingan monster untuk melewati perlindungan. Saat pemain terlindungi berjalan sendiri ke arus alami, risiko lingkungan tetap berlaku.
5. **Perubahan bersama.** Batasi durasi, wilayah dan jumlah reaksi berantai. Tetapkan cara pemulihan untuk benda taktis. Perubahan permanen hanya lewat aturan dunia yang berwenang. Satu serangan biasa tidak boleh menutup pembuka bagi pemain berikutnya.

## D4.15 • Tunggangan dan kendaraan

1. **Kendali.** Bedakan pengendara, penumpang, tunggangan, kendaraan dan muatan. Kendali arah dan pengereman berada pada pengemudi yang sah. Tampilkan tempat naik dan titik turun yang aman.
2. **Momentum.** Kecepatan relatif, sudut, ruang berputar, beban dan medan menentukan dampak. Lintasan cepat membutuhkan awalan terlihat dan jarak pengereman. Satu lintasan tidak menimbulkan kerusakan baru setiap bingkai.
3. **Serangan.** Senjata dan posisi duduk menentukan sektor jangkauan. Pemain di darat dapat berpindah ke balik penghalang, memakai formasi atau memaksa pengendara memperlambat gerak. Membidik penumpang, tunggangan dan bagian kendaraan memerlukan kontak masing-masing.
4. **Keselamatan.** Kendaraan tidak dapat menyeret atau menabrak paksa pemain terlindungi. Perjalanan ke aktivitas berisiko memerlukan persetujuan pribadi. Sediakan kesempatan turun sebelum peralihan. Jika pengemudi terputus, hentikan kendali baru dan lakukan pengereman aman tanpa menghapus bahaya sah yang sudah terjadi.
5. **Kepemilikan.** Kargo berisiko mengikuti kontrak. Barang pribadi tetap aman. Tunggangan yang tak mampu melanjutkan perjalanan dapat ditolong atau dievakuasi. Nasib tokoh khusus mengikuti aturan NPC. Seluruh bagian ini ditunda sampai pergerakan dasar terbukti.

## D4.16 • Kelompok dan pertempuran massal

1. **Peran fleksibel.** Pemain dapat menahan jalur, mengganggu, melindungi, memulihkan, mengintai atau mendukung logistik sesuai tindakan dan perlengkapan. Tidak ada syarat susunan kelas untuk membentuk kelompok.
2. **Formasi.** Sudut, jarak dan kontinuitas pertahanan menentukan cakupan. Barisan perisai kuat dari depan dan dapat dipisahkan dengan manuver. Biaya ditanggung peserta yang benar-benar menahan benturan. Batasi penumpukan penguatan sejenis.
3. **Keikutsertaan.** Periksa perlindungan dan izin masing-masing peserta. Undangan kelompok, perintah pemimpin dan deklarasi perang tidak mengubah pilihan risiko seseorang. Cegah dukungan PvP dari balik perlindungan termasuk melalui hewan dan efek area.
4. **Kredit bersama.** Catat tindakan yang memengaruhi hasil, termasuk intersepsi, perawatan efektif, bantuan tujuan dan pengendalian ancaman. Abaikan penyembuhan berlebih dan kerja sama palsu untuk mengulang hadiah. Kelompokkan kontribusi serentak yang sah tanpa mengutamakan paket pertama. Uji jendela 250–300 ms untuk kredit tujuan bersama, terpisah dari waktu kontak serangan.
5. **Keterbacaan.** Dahulukan ancaman dekat, arah serangan dan bantuan penting. Pemain boleh mengurangi nama, angka dan efek rekan. Serangan yang dapat mengenai pemain harus tetap memiliki petunjuk pada jarak relevan.
6. **Skala.** Tambah jumlah peserta bertahap sambil mengukur waktu simulasi server, keterlambatan informasi penting, penggunaan jaringan dan kestabilan gambar perangkat. Pengurangan detail jarak jauh tidak boleh mengubah hasil kontak. Kapasitas produksi belum ditetapkan.

## D4.17 • Penyusupan, penyergapan dan penangkapan

1. **Deteksi.** Penglihatan, cahaya, suara, gerak, penghalang dan perhatian menentukan informasi yang tersedia. NPC bergerak dari curiga ke pencarian lalu pengenalan bila buktinya cukup. Hilangnya kontak meninggalkan lokasi terakhir yang diketahui.
2. **Informasi pemain.** Hentikan kunci dan pembaruan posisi ketika sasaran tak lagi terdeteksi. Jangan bocorkan koordinat melalui nama, minimap, kamera penonton, penanda party lawan atau suara yang semestinya tak terdengar. Beri petunjuk arah yang setara untuk pemain yang memakai bantuan visual.
3. **Penyergapan.** Persiapan memberi keuntungan posisi dan kesempatan membuka serangan. Terhadap pemain sehat tanpa kesempatan merespons, terapkan batas D4.8 termasuk serangan serentak dari beberapa pihak. Masukan yang sudah sah harus sempat diproses sebelum efek lanjutan bisa menumbangkan korban.
4. **Pilihan nonletal.** Sediakan penghindaran, penyerahan diri, pelumpuhan dan penangkapan resmi. Periksa ulang identitas, yurisdiksi, pemegang dan masa berlaku kontrak saat tindakan diselesaikan. Izin menangkap tidak mengizinkan membunuh. Status buronan yang absen mengikuti D2.7–8.
5. **Kejahatan tanpa saksi.** Server melindungi korban berdasarkan kejadian yang sah. Kerajaan, saksi dan pemburu hanya menerima informasi yang dapat diperoleh dalam dunia. Laporan dapat memulai penyelidikan. Hadiah pribadi tidak otomatis memberikan izin menyerang.
6. **Pencegahan perundungan.** Jaga titik kemunculan, jalur keluar dan masa perlindungan setelah bangkit. Tinjau pola pemburuan berulang lintas anggota kelompok. Pisahkan bukti untuk moderasi dari bukti pengadilan dan lindungi pihak yang keliru dituduh.

## D4.18 • Penciptaan teknik

1. **Komponen.** Rangkai sikap awal, langkah, alat, lintasan, waktu, syarat kontak dan pemulihan dari gerak yang dikuasai. Teknik magis juga menyatakan komponen dan biaya sesuai G5. Pemain mengajukan susunan, server menghitung hasil.
2. **Kompromi.** Tambahan jangkauan, daya, perlindungan atau kecepatan memerlukan biaya yang terasa seperti persiapan lebih panjang, arah terbatas, pemulihan lambat atau tenaga lebih besar. Jangan mengizinkan semua keunggulan maksimal sekaligus.
3. **Validasi.** Tolak gerak yang tidak cocok dengan tangan atau alat, pengulangan tanpa biaya, pembatalan tanpa akhir, kekebalan berantai, volume tak terlihat dan teknik yang mengunci lawan terus-menerus. Kebutuhan input per langkah D4.5 tetap berlaku.
4. **Pembuktian.** Mulai dari latihan aman, demonstrasi berulang lalu uji melawan pertahanan yang berbeda. Keberhasilan membuat rancangan tidak memberi penguasaan otomatis. Contoh uji berupa langkah samping diikuti tusukan pendek yang kehilangan jangkauan jika langkah gagal.
5. **Hak ilmu.** Ikuti D3.9 untuk kerahasiaan, pengajaran, peniruan dan pengakuan. Catat versi dan bukti penciptaan terpisah dari publikasi. Publikator pertama bisa diakui sementara sampai pencipta asli membuktikan klaimnya.
6. **Perubahan versi.** Simpan riwayat, periksa ulang susunan sesudah penyesuaian dan jelaskan komponen yang tidak lagi sah. Tangguhkan hanya penggunaan bermasalah, pertahankan atribusi dan izinkan perbaikan tanpa mempelajari seluruh dasar dari awal.

## D4.19 • Keseimbangan PvE dan PvP

1. **Aturan bersama.** Pertahankan bahasa gerak, lintasan, kontak dan arah pertahanan lintas mode. Jika kontrol, dampak atau syarat tumbang perlu berbeda untuk melindungi pemain, nyatakan sebelum masuk mode terkait dan jelaskan hasilnya.
2. **PvE.** Naikkan tantangan lewat pola yang bisa dipelajari, perpaduan musuh, perubahan jarak dan medan. Beri kesempatan menyelidiki, mundur atau menghindar bila sesuai tujuan. Gunakan [G9](../gameplay/g9-monster-ai.md) sebagai pembanding sederhana. Musuh besar dapat punya bagian rentan dan tahap kehilangan keseimbangan sendiri.
3. **Dunia terbuka.** Terapkan progresi karakter dan perlengkapan asli sesuai D3. Tidak ada kekebalan berdasarkan level. Bedakan tindakan terlarang sistem dari tindakan yang bisa dilakukan tetapi dihukum kerajaan. Pertahankan pilihan terlindungi D2.9 dan keselamatan korban D2.10.
4. **Duel dan arena.** Duel perlu persetujuan kedua pihak tentang syarat akhir dan penggunaan perlengkapan. Gunakan tumbang sebagai batas duel latihan dengan pemulihan aman. Untuk uji kompetitif, sediakan perlengkapan dan rentang atribut setara tanpa mengubah karakter di dunia. Uji pertandingan dengan progres asli secara terpisah.
5. **Metode ukur.** Tukar posisi awal, perangkat dan urutan penggunaan perlengkapan. Bandingkan pemain dengan pengalaman serupa, lalu uji pemula melawan veteran. Catat panjang duel, kesempatan merespons, alasan kalah, waktu terkunci, kontribusi dukungan dan keberhasilan melarikan diri. Pisahkan hasil menurut mutu jaringan dan perangkat.
6. **Kriteria revisi.** Ulangi pengujian jika kemenangan konsisten ditentukan input tertentu, satu teknik meniadakan semua respons, pemain gagal memahami dampak atau pendekar murni harus belajar sihir untuk menyelesaikan pembuka. Periksa keterbacaan dan kontrol sebelum mengubah angka kerusakan.

## D4.20 • Kontrol PC, ponsel dan latensi

1. **Kesetaraan aksi.** Gunakan daftar aksi yang sama dan pemetaan yang dapat diubah. Sediakan pilihan tangan dominan, ukuran tombol, kontras, sensitivitas, kamera, giroskop dan alternatif tahan. Tidak ada bantuan yang memilih titik vital atau menjalankan pertahanan sendiri.
2. **Gerak dan kamera.** Uji kamera orang ketiga yang bisa diputar. Pada sentuh, gerakkan stik mengambang kiri sampai tepi untuk sprint otomatis dengan ambang kembali yang berbeda agar tidak berkedip. Sediakan pilihan berjalan presisi. Sisakan sisi kanan untuk kamera saat bergerak dan bertahan.
3. **Prioritas input.** Tampilkan aksi kontekstual sebelum ditekan. Tahan pilihan awal sampai dilepas atau dibatalkan agar perubahan sasaran tidak mengubah arti tekan. Pisahkan interaksi berisiko dari serangan. Bersihkan input tertahan saat aplikasi kehilangan fokus atau sentuhan terputus.
4. **Respons lokal.** Mulai gerak dan umpan balik awal di klien. Antrean singkat menyimpan satu tindak lanjut yang masih sah. Input itu bisa dibatalkan dan kedaluwarsa setelah batas waktu. Hindari mengulang serangan ketika pemain hanya bermaksud memutar kamera.
5. **Otoritas.** Server memeriksa urutan, waktu, posisi, biaya dan fase aksi. Koreksi prediksi tanpa membayar dua kali. Paket duplikat, terlambat atau hilang tidak boleh menyebabkan pukulan ganda, guard tersangkut atau hasil pertolongan berbeda saat tersambung kembali.
6. **Kompensasi.** Uji PvE tanpa koreksi lalu dengan batas 100 dan 120 ms berdasarkan riwayat terukur server. Tolak waktu di luar riwayat sah. Terapkan satu koreksi waktu per interaksi. Jangan menambahkan batas kompensasi langsung ke durasi parry. Nilai PvP secara terpisah dari kedua sudut pandang.
7. **Pembuktian.** Bandingkan jendela parry 170 ms di prototipe dengan kandidat 220, 230 dan 250 ms pada perangkat nyata. Uji pada 30 dan 60 FPS, RTT lokal, 50, 120 dan 200 ms dengan variasi latensi serta kehilangan paket. Ukur dari sentuhan atau klik sampai tanda visual, hasil server dan koreksi yang terlihat. Catat saat perangkat panas. Angka ini kondisi eksperimen, belum janji dukungan perangkat.

### Pemetaan awal untuk graybox

| Aksi | PC | Sentuh |
|---|---|---|
| Gerak dan sprint | WASD dan Shift | Stik kiri dengan ambang sprint |
| Kamera dan kunci | Gerak tetikus dan klik tengah | Seret sisi kanan dan ketuk sasaran yang terlihat |
| Ringan dan berat | Klik kiri atau tahan | Ketuk atau tahan tombol serang |
| Parry dan blok | Awal klik kanan dan tahan | Awal tekan dan tahan tombol bertahan |
| Elakan | Spasi dengan arah | Tombol elakan dengan arah stik |
| Interaksi | E | Satu tombol kontekstual |
| Atlas, bekal dan jurnal | Pintasan yang bisa diganti | Laci lipat |

Pertahankan empat tombol aksi utama pada uji pedang dan perisai. Uji kontrol tambahan saat alat atau teknik terkait tersedia. Ukur salah tekan, kemampuan memutar kamera sambil bertahan dan bagian layar yang tertutup jari sebelum menetapkan susunan akhir.

## Perbandingan dengan G10

[Implementasi pertarungan](../../prototipe/laren/combat.js) dan [simulasi dunia](../../prototipe/laren/world.js) tetap acuan perilaku build prototipe. G10 memakai tiga serangan ringan berantai dan serangan berat terpisah. Parry 170 ms, jeda parry 650 ms dan kekebalan elakan 180 ms. Stamina awal 100, sprint dasar menghabiskan 19 per detik sebelum pengurangan dari kelincahan, guard 4 per detik dan pemulihan 24 per detik setelah jeda 0,7 detik.

Di graybox, uji dulu satu pedang dan perisai. Bandingkan blok, parry dan elakan terhadap serangan yang sama di PC dan Android fisik, saat jaringan stabil dan saat latensi berubah. Catat waktu input, kontak yang terlihat, keputusan server bila terhubung, tenaga tersisa dan alasan kegagalan menurut pemain. Uji juga serangan dari belakang, benturan dinding dan sekutu melintas. Semua ini masih agenda uji.

## Skenario penerimaan desain

Belum dijalankan. Uji lokal pertama dibatasi pada A–C setelah observasi pembuka. Sisanya dijalankan ketika sistem terkait tersedia. Catat build, perangkat, input, keadaan awal, hasil dan cara mengulangi kegagalan.

| ID | Perbandingan atau gangguan | Hasil yang diharapkan |
|---|---|---|
| A | Bertahan di depan lalu menerima serangan dari belakang | Perisai melindungi sesuai arah. Pemain dapat menjelaskan mengapa hasilnya berubah. |
| B | Ayunkan pedang di area bebas lalu di dekat dinding | Dinding menghentikan ayunan yang mengenai permukaan. Tusukan yang lintasannya bebas tetap mungkin. |
| C | Bergerak dan mengubah kamera saat guard, lalu lepas input di PC dan Android | Tidak ada serangan tak sengaja, guard tersangkut atau biaya ganda. Pemain masih dapat melihat awalan lawan. |
| D | Ulangi serangan vital terhadap veteran dengan kerah tertutup, terbuka dan perlindungan PvP | Hasil mengikuti pertahanan, peluang merespons dan izin. Selisih level saja tidak menentukan hasil. |
| E | Beberapa penyergap menyerang serentak lalu memberi efek berkala | Korban sehat tanpa peringatan tetap punya kesempatan bertindak. Penyerang tambahan tidak menghapus batas D4.8. |
| F | Pertolongan selesai tepat pada batas kematian, lalu klien tersambung ulang | Pertolongan sah menang pada waktu yang sama. Satu hasil tercatat dan tidak ada penalti kematian ganda. |
| G | Dorongan, tunggangan atau jebakan mengarahkan pemain terlindungi ke arus | Pemain tidak dapat memakai perantara untuk melewati perlindungan. Arus alami tetap berlaku saat dimasuki sendiri. |
| H | Melepas proyektil dari balik pagar dan mengulang paket input | Penghalang di titik lepas diperhitungkan. Satu amunisi terpakai dan satu hasil sah per kontak. |
| I | Dua pemain bergantian mengunci satu lawan | Pemulihan dihitung untuk korban di seluruh rangkaian. Ada kesempatan beraksi sebelum kuncian selanjutnya. |
| J | Bandingkan penyelesaian pembuka dengan alat biasa dan sihir | Keduanya dapat mencapai tujuan. Catat biaya, waktu dan dugaan pemain untuk masing-masing jalur. |
| K | Ajukan teknik yang menghapus biaya lewat pembatalan berulang | Validasi menolak susunan dan menjelaskan transisi yang tidak sah tanpa menghapus atribusi. |
| L | Ulangi rekaman waktu kontak di jaringan stabil, berfluktuasi dan dengan paket ganda | Satu keputusan sah per kontak. Perubahan hasil dapat ditelusuri ke batas waktu yang terukur. Tidak ada penambahan jendela dua kali. |
