# Ketika pemain tidak datang

[Sehari bersama Nela](../cerita/satu-petak-di-ujung-parit.md) · [Dialog Aldren](dialog-npc.md) · [Hubungan dan nasib NPC](pendamping-dan-nasib-npc.md) · [Rancangan MMORPG](mmorpg.md)

**Arah yang diminta.** Setiap NPC punya kehidupan, kebiasaan, ingatan, sifat dan gaya bicara sendiri. Ia dapat bertani, berteman, pergi bersama pemain atau memilih pekerjaan lain. Pemain bisa mengetik atau berbicara di luar adegan yang memerlukan jawaban tertulis. **Usulan desain berikut masih untuk diuji.** Dunia ini belum berjalan di server.

## Apa arti “setiap NPC punya AI sendiri”?

Satu aturan tentang rasa lelah dapat dipakai Nela, Aldren dan Jori. Mereka akan mengambil keputusan berbeda karena punya pekerjaan, keahlian, keadaan tubuh, pengalaman dan orang yang mereka pedulikan. Setiap orang punya catatan dan proses memilih sendiri. Mesin pengambil keputusan serta model bahasa dapat dipakai bersama oleh banyak orang.

| Yang disimpan per warga | Contoh untuk Nela | Kapan berubah |
|---|---|---|
| Identitas, usia, rumah, keluarga, pekerjaan | Petani dewasa di Dusun Tanggul | Peristiwa hidup yang diizinkan |
| Sifat dan kebiasaan | Menepati janji, menghitung sambil mengetuk meja | Jarang, setelah pengalaman berulang yang masuk akal |
| Tujuan pribadi | Menjaga giliran air untuk petak terjauh | Ketika berhasil, gagal atau kebutuhan lain muncul |
| Keadaan tubuh dan kebutuhan | Tangan lelah, kesulitan melalui turunan curam | Kerja, istirahat, perawatan, cedera dan adaptasi |
| Harta dan tanggungan | Benih, gandum yang sudah dijanjikan, sewa gerobak | Perubahan persediaan atau pembayaran yang sah |
| Janji dan rencana | Antar gandum sebelum memeriksa parit | Ketika membuat janji, terhambat atau selesai |
| Hubungan dengan orang tertentu | A membantu panen. B pernah berjalan ke kincir bersamanya. | Perbuatan yang disaksikan atau kabar dari sumber tertentu |
| Pengetahuan serta asalnya | Muka air lama dari buku. Tinggi hari ini belum diukur. | Pengamatan, percakapan yang dipercaya atau pengumuman |
| Gaya bicara | Menawarkan pekerjaan ketika canggung, menyebut nama lengkap ketika marah | Orang yang dihadapi, keakraban dan suasana |

Setiap pernyataan memiliki pemilik. Mira dapat tahu bahwa Nela menyampaikan laporan. Ia belum tentu tahu siapa yang makan bersama Nela di bawah pohon prem. Fakta resmi, dugaan dan cerita yang beredar perlu disimpan terpisah. Ketika sumber membetulkan kabar, orang yang belum mendapat koreksi masih mungkin keliru. Petunjuk wajib selalu punya saluran yang bisa diperiksa.

## Bagaimana satu keputusan terbentuk

1. **Amati perubahan.** Waktu kerja tiba, gandum siap, jalur ditutup atau ada ajakan. Hindari menghitung ulang semua keputusan pada setiap gambar yang ditampilkan.
2. **Singkirkan tindakan yang mustahil.** Periksa apakah masih hidup, sanggup menempuh rute, punya alat, bebas pada jam itu, diizinkan meninggalkan pos dan benar-benar mengetahui tujuan.
3. **Perhitungkan hal mendesak.** Keluar dari bahaya, rawat orang yang menjadi tanggungan dan penuhi komitmen yang tak bisa ditunda. Satu ajakan baru tidak membatalkan janji lama tanpa alasan.
4. **Nilai alternatif.** Bandingkan urgensi, kecocokan dengan tujuan, kemungkinan berhasil, kepercayaan pada rekan, beban waktu, risiko dan biaya. Sertakan pilihan bekerja sendiri dan beristirahat. Ini bisa diterapkan dengan metode *utility AI*.
5. **Pilih cara.** Tujuan “kirim gandum” bisa dicapai dengan meminjam gerobak tetangga, menyewa pemikul atau menemani pemain. Rencana terdiri dari tindakan yang punya syarat, waktu, tempat, biaya dan hasil.
6. **Pastikan sumber daya masih tersedia.** Server memesan waktu orang, alat dan kapasitas gerobak secara bersamaan. Bila ada perubahan, hitung ulang dari data terbaru. Beri jeda sebelum beralih dari tugas yang sudah dimulai agar NPC tidak bolak-balik.
7. **Kerjakan lalu catat.** Perjalanan dapat gagal. Gandum baru berpindah setelah diserahkan. Simpan siapa yang hadir, apa yang disaksikan serta siapa yang perlu diberi kabar. Percakapan mengikuti hasilnya.

**Uji paling murah untuk otonomi** adalah tidak mengirim pemain sama sekali. Selama tiga hari uji, Nela menyelesaikan panen dan tetap mengirim gandum. Bera tidak boleh menerima kiriman kedua ketika pemain baru tiba.

### Angka yang benar-benar dipakai pada demo

Panen yang belum selesai setelah bantuan pemain, masa istirahat dan kematian diperiksa terlebih dahulu. Setelah syarat terpenuhi, satu tindakan dipilih. Skor hanya alat untuk memeriksa apakah urutan keputusan masuk akal.

| Pilihan yang tersedia | Prioritas percobaan |
|---|---:|
| Pergi bersama orang yang kebetulan searah dengan kiriman | 90 |
| Mengantar pesanan sendiri | 80 |
| Membicarakan rencana rumah yang sebelumnya disepakati | 72 |
| Memeriksa air dengan orang yang sudah dikenal setelah kiriman selesai | 65 |
| Kembali ke kincir bersama pengelana | 40 |
| Makan bersama teman | 35 |
| Bekerja di rumah sesudah pengiriman | 20 |

Dua permintaan setara memberi kesempatan lebih dahulu kepada orang yang lebih jarang ditemani, kemudian bergiliran. Angka 72 mewakili waktu untuk **membicarakan** rencana rumah. Tidak ada skor yang mampu menciptakan persetujuan menikah. Model penuh harus mengenali janji sebelumnya, kesempatan bersama, jam yang kosong, biaya perjalanan dan bahaya baru. Angka tetap ini belum cukup untuk ekonomi seisi kota.

## Konflik yang bertahan lintas generasi

Menurut [D1.11](d1-identitas-pemain.md#d111--ingatan-dendam-dan-rekonsiliasi), seseorang dapat menyimpan ingatan seumur hidup. Anak yang mendengar cerita menerima kesaksian dengan sumber tertentu dan menilai sendiri apakah ia mempercayainya. Catat kepada siapa koreksi sampai. Periksa kembali alasan, peluang dan risiko sebelum melaksanakan rencana pembalasan. Perdamaian dapat menghentikan rencana tanpa menghapus ingatan.

## Hidup bersama NPC lain

Pada pagi biasa Aldren di ladang. Bera tetap bisa menyewakan kamar. Jori mendapat panggilan dari Palu Tiga. Jika pembantu kandang berhalangan, ia bisa meminta pengangkut langganan menggantikannya satu jam dan membayar dari upah magang. Pengangkut dapat menolak karena harus berangkat. Jori lalu memilih menukar giliran bengkel atau kehilangan pagi itu. Pemain yang mengenal mereka bisa membantu, datang terlambat, atau tidak pernah tahu ada masalah.

Tentukan siapa yang berwenang membuat kesepakatan. Jori tidak bisa mengeluarkan uang penginapan sesukanya. Bera tahu siapa yang menggantikan giliran, sementara pandai roda hanya menerima kabar apakah Jori datang. Jika janji tidak sampai ke bengkel, reputasi Jori dapat terganggu. Satu kesalahan tidak seharusnya menyebabkan seluruh kota membencinya.

### Bertani sungguhan

Pisahkan petak tanah, hak pengelolaan, tenaga, benih, air, waktu tumbuh, hasil layak jual, susut dan simpanan rumah. Seorang petani perlu menyisakan benih dan makanan rumah sebelum menawarkan sisa panen. Minta bantuan NPC lain bila kebutuhan angkut melebihi kemampuan keluarga. Pemilik lahan dan orang yang memanennya bisa berbeda.

Contoh hitung percobaan memakai 12 karung hasil kering. Dua untuk benih, tiga untuk rumah, satu rusak, enam tersedia untuk dijual. Empat dari enam sudah dijanjikan kepada penggiling. Jadi hanya dua yang dapat dibeli pemain saat itu. Bila satu karung pesanan basah di jalan, penggiling menerima tiga karung layak dan satu rusak. Ia baru bisa menerima pengganti setelah pemasok mengirim satu dari persediaannya atau membeli dari orang lain. [Harga roti](ekonomi-laren.md) mengikuti persediaan banyak pemasok.

Dua berkas terakhir dalam demo Nela hanya mengukur pekerjaan yang belum selesai. Tidak ada konversi dari dua berkas ke dua belas karung. Simulasi pertanian penuh masih perlu dibuat.

### Belajar dari pengalaman

Kebiasaan berubah perlahan. Setelah dua kali roda selip di belokan basah, seorang kusir berpengalaman akan berangkat lebih pagi lewat jalan batu saat hujan. Ia memberi tahu anak magangnya alasannya. Jika jalan sudah diperbaiki, pengalaman lama masih memengaruhi keputusan sampai ia mencoba kembali atau percaya pada pemberi kabar. Hal ini dapat dibuat dengan catatan perjalanan dan perkiraan risiko per rute. Tidak diperlukan pelatihan ulang model bahasa setiap kali gerobak terperosok.

## Bicara, mendengar, berimprovisasi

**Contoh percakapan bebas.** Pemain berkata, “Aku cuma punya waktu sampai petang. Ada cara supaya kita tetap sempat memeriksa air?” Jika Nela sibuk, ia bisa mengusulkan agar pemain mencari papan berpaku tiga lebih dulu. Jika ia mengenal seorang pemikul yang tersedia, ia bisa menawarkan pilihan menyewa. Ia tidak boleh menyewakan tenaga orang lain tanpa kesepakatan. Kedua respons berasal dari kesempatan yang benar-benar tersedia saat itu.

| Keadaan | Kebebasan pemain | Batas dampak |
|---|---|---|
| Mengobrol di luar adegan | Teks atau suara, pertanyaan lanjutan, bercanda, menyampaikan kabar | NPC boleh salah tangkap, tak tahu, keberatan atau mengakhiri obrolan |
| Ada quest aktif di jurnal | Tetap bisa mengobrol di pasar dan meminta saran | Informasi yang belum terbuka disaring. Permintaan aksi ditawarkan melalui menu yang sah |
| Memasuki adegan keputusan | Naskah dan pilihan tetap. Pemain boleh melihat kembali pertanyaan | Hanya ID pilihan yang masih sah yang menggerakkan cerita |
| Kembali ke obrolan | NPC boleh menanggapi hasil dengan gaya masing-masing | Tidak mengubah kembali hasil yang sudah dicatat |

Untuk suara, usulkan tombol tahan untuk bicara, pengenalan ucapan menjadi teks, kesempatan membetulkan transkrip dan pilihan selalu memakai teks. Jika jawaban bernomor boleh diucapkan kelak, tampilkan pilihan yang dipahami dan minta konfirmasi. Jangan menafsirkan percakapan dengan teman di sekitar sebagai persetujuan. Hindari menyimpan rekaman secara bawaan. Sediakan teks untuk semua petunjuk penting.

Bila memakai model generatif, beri dia konteks terbatas dari [kartu bicara](dialog-npc.md), gaya dan tindakan yang sudah dinyatakan mungkin. Uji memilih maksud terlebih dahulu, lalu menyusun variasi kalimat ringan. Pisahkan tawaran dari pelaksanaannya. Apabila kepala regu sudah pergi saat jawaban tiba, periksa kembali dan ganti tawaran lama dengan jawaban yang masih berlaku. Sediakan jawaban tertulis jika model gagal atau biaya sudah mencapai batas.

## Menjalankan Laren pada PC dan ponsel

Angka 48.000 penduduk Laren adalah acuan cerita. Jumlah agen yang benar-benar aktif bersamaan harus ditentukan dari percobaan server.

| Keadaan | Yang dihitung | Contoh |
|---|---|---|
| Berhadapan dengan pemain atau dalam bahaya | Posisi, tindakan, tujuan, interaksi dan perubahan penting secara rinci | Nela menuntun regu menyeberang |
| Bekerja dalam wilayah aktif | Waktu selesai, kapasitas, persediaan dan janji. Perbarui saat ada peristiwa | Penggilingan memproses karung sesuai antrean |
| Jauh dan tidak diamati | Simpan keadaan terakhir dan waktu peristiwa berikut. Selesaikan hasil secara ringkas | Ladang tumbuh, barang tiba, surat mencapai pos |

Tingkat perincian mengikuti semua pengamat di satu dunia. Bila A pergi dan B masih berdiri di samping Nela, ia tetap terlihat bekerja. Saat B datang belakangan, selesaikan peristiwa yang sudah jatuh tempo tepat satu kali dan tampilkan posisi yang masuk akal. Jika dua wilayah menyerahkan tanggung jawab atas orang yang sama, hanya satu yang berhak memperbarui dirinya pada waktu tertentu.

Keputusan yang dapat mengakhiri hidup NPC tidak diselesaikan sebagai hasil acak ketika wilayah dibuka kembali. Jalankan peristiwa tersebut secara khusus dengan riwayat yang bisa diperiksa, atau pilih hasil aman yang telah ditetapkan sejak awal. Pemain tidak boleh mampu menyelamatkan atau mencelakai orang dengan sengaja memaksa wilayah dimuat ulang.

## Uji enam hari tanpa pemain

[Catatan pekan Laren](laren-tanpa-pemain.md) menghubungkan satu hasil kebun dengan pekerjaan penggiling, persediaan Bera, kesempatan magang Jori dan undangan Runi kepada ayahnya. Kesaksian seorang penjaga tidak serta-merta diketahui seorang kartografer. Lihat [jadwal warga](../ardela/sepekan-di-laren.md) dan [cerita lengkap](../cerita/makan-malam-pukul-lima-pagi.md).

## Urutan pembuatan yang disarankan

Mulai dengan manusia biasa di satu dusun. Uji tanpa layanan model bahasa. Setelah aturan hidup berjalan baik, tambahkan variasi bicara, baru kemudian pengenalan suara. Prioritas percobaan daring adalah dua klien melihat satu riwayat, peran layanan tetap tersedia, dan perubahan persediaan dapat dicocokkan. Ukur jumlah keputusan per detik, waktu proses terburuk saat pasar ramai, biaya percakapan, pekerjaan yang macet dan selisih persediaan sebelum menambah penduduk. Uji adegan tertulis saat layanan percakapan dimatikan.
