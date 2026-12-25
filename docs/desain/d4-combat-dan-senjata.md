# D4 • Pertarungan dan senjata

25 Desember 2026 · [Progres](../progres.md) · [Progresi karakter](d3-progresi-karakter.md) · [Acuan prototipe G4](../gameplay/g4-combat-system.md)

**Status** — Arah D4.1–D4.7 disetujui untuk desain jangka panjang. Angka, contoh teknik dan cara implementasi masih perlu diuji. Pertanyaan utama saat bermain adalah kapan mengambil risiko, di mana berdiri dan berapa banyak tenaga yang perlu disisakan.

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

## Perbandingan dengan G10

[Implementasi pertarungan](../../prototipe/laren/combat.js) dan [simulasi dunia](../../prototipe/laren/world.js) tetap acuan perilaku build prototipe. G10 memakai tiga serangan ringan berantai dan serangan berat terpisah. Parry 170 ms, jeda parry 650 ms dan kekebalan elakan 180 ms. Stamina awal 100, sprint dasar menghabiskan 19 per detik sebelum pengurangan dari kelincahan, guard 4 per detik dan pemulihan 24 per detik setelah jeda 0,7 detik.

Di graybox, uji dulu satu pedang dan perisai. Bandingkan blok, parry dan elakan terhadap serangan yang sama di PC dan Android fisik, saat jaringan stabil dan saat latensi berubah. Catat waktu input, kontak yang terlihat, keputusan server bila terhubung, tenaga tersisa dan alasan kegagalan menurut pemain. Uji juga serangan dari belakang, benturan dinding dan sekutu melintas. Semua ini masih agenda uji.
