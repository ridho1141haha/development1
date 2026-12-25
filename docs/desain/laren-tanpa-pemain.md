# Apa yang berubah saat pemain terakhir keluar?

**4.12 • Rancangan dan uji satu pekan di Laren**

[Cerita enam hari](../cerita/makan-malam-pukul-lima-pagi.md) · [Jadwal delapan distrik](../ardela/sepekan-di-laren.md) · [Kehidupan warga](kehidupan-npc.md) · [Stok pasar](ekonomi-laren.md)

**Keputusan penulis.** Warga menjalani urusan mereka sekalipun tidak ada pemain. **Rancangan uji.** Untuk memeriksa apakah sebab dan akibatnya masuk akal, gunakan satu pesanan gandum, dua pagi magang dan satu janji keluarga. Hasil pekan ini dapat berbeda di dunia lain. Tidak ada kewajiban menyalin nasib Tavin ke semua server atau serial.

Pada rasio usulan 3,75×, satu pekan berisi enam hari setempat atau **38 jam 24 menit nyata**. Seorang pemain yang keluar Jumat pukul 22.00 WIB pada awal hari Timbang dan kembali Minggu pukul 12.24 WIB telah melewatkan satu pekan penuh. Saat ia kembali, lembar jadwal baru sudah dipasang. Ia tidak perlu mengulang enam hari itu.

## Apa yang membuat warga bergerak?

| Pemicu yang sudah tersedia | Pihak yang mengambil keputusan | Alasan bertindak tanpa menunggu pemain | Yang tersisa untuk orang berikutnya |
|---|---|---|---|
| Pesanan jatuh tempo | Nela dan Roda Pagi | Gandum sudah dijual dan bak gerobak sudah dipesan. | Tanda muat, barang di perjalanan, persediaan bebas berkurang. |
| Barang tidak layak | Liset dan petugas timbang | Menggiling satu karung tercemar berisiko merusak pesanan pelanggan lain. | Surat retur dan satu karung terpisah. |
| Keterangan yang tidak lengkap | Daro, penjual ikan dan Mira | Seorang memeriksa muatan, seorang memperingatkan rekan dan seorang menjaga ketepatan peta. | Satu catatan yang bisa dibuktikan dan kabar yang berbeda antardistrik. |
| Dua orang memerlukan pagi yang sama | Sina, Jori dan Bera | Keduanya ingin belajar. Penginapan harus tetap melayani kusir. | Perubahan jadwal, upah, kesempatan belajar dan rasa berutang budi. |
| Undangan yang salah jam | Runi, orang tuanya dan Bera | Anak itu ingin menyelesaikan tugas dan makan dengan ayahnya. | Dua porsi terbayar dan kenangan pribadi. Tidak ada permintaan bantuan umum. |

Pada MMORPG kelak, gunakan jadwal, pekerjaan yang disepakati, kebutuhan rumah tangga dan informasi yang tersedia seperti dalam [rancangan keputusan warga](kehidupan-npc.md). Jika permintaan pekerja belum terisi, pihak terkait dapat menunggu sampai batas waktu, membayar pengganti, merundingkan penundaan atau menerima kegagalan. Jika tak ada gerobak yang sanggup menampung karung pengganti, pesanan benar-benar tertunda.

## Apa yang diketahui setiap orang?

Pernyataan “gandum dicuri” tidak pernah ditetapkan sebagai fakta dunia. Ada kejadian yang dilihat penjaga, dugaan seseorang di jalan dan tanggapan pelanggan. Waktu penerimaan kabar berbeda dari waktu terjadinya peristiwa.

| Saat pemain mendengar kabar | Sumber yang dapat ditanya | Yang diketahui pada saat itu |
|---|---|---|
| Batu 22.10 | Daro di gerbang | Satu karung bertali merah dilengkapi surat retur. Daro belum tahu siapa yang harus menanggung kerusakannya. |
| Jala 05.35 | Tavin di pasar | Pesanan ikan dibatalkan. Ia tahu apa yang dituduhkan, belum punya hasil pemeriksaan. |
| Jala 09.40 | Petugas pelataran | Jumlah kiriman cocok. Guild menanggung biaya. Pembeli yang sudah pulang belum tentu mendengar hasilnya. |
| Jala 12.15 | Mira di Balai | Ada kabar jalan berbahaya. Belum ada alasan untuk menutupnya pada peta. |
| Jala 16.10 | Mira setelah menerima jawaban | Laporan yang diperiksanya berkaitan dengan muatan. Ia tidak tahu harga khusus yang biasa diberikan Tavin. |
| Jala 19.10 | Nela di dusun | Tesa mengantar permintaan pengganti. Nela baru sekarang memisahkan satu dari dua karung bebas. |
| Roda 20.40 | Penjual ikan | Ia mendengar sendiri catatan gerbang. Tavin baru melihatnya membetulkan kabar pada hari Layar. |
| Meja 05.40 | Runi dan Daro | Mereka tahu mengapa jam itu dipilih. Warga lain mungkin cuma melihat dua orang keluar dari kedai. |

Kabar yang belum sampai tidak boleh dipakai AI untuk membalas pertanyaan. Kabar yang sampai pun belum tentu boleh diceritakan. Pisahkan catatan simulasi yang dapat dibaca penulis dari kalimat yang layak diucapkan kepada pelanggan. Kesaksian Tavin, biaya rumah tangganya dan isi buku jaga orang lain tidak tersedia lewat satu pertanyaan kepada Aldren.

## Ke mana perginya dua belas karung?

Gunakan contoh [hasil kebun Nela](kehidupan-npc.md) untuk menguji pengiriman. Dua berkas pada simulasi panen terdahulu hanya mewakili pekerjaan terakhir di ladang. Kedua contoh tidak memiliki rumus konversi satu sama lain.

| Keadaan | Benih | Untuk rumah | Rusak | Bebas | Dipesan di dusun | Dalam perjalanan | Ditahan | Di kincir | Sudah digiling |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Timbang, sesudah pemilahan | 2 | 3 | 1 | 2 | 4 | 0 | 0 | 0 | 0 |
| Batu, gerobak berangkat | 2 | 3 | 1 | 2 | 0 | 4 | 0 | 0 | 0 |
| Batu, selesai pemeriksaan Liset | 2 | 3 | 1 | 2 | 0 | 0 | 1 | 3 | 0 |
| Jala, pengganti disisihkan | 2 | 3 | 2 | 1 | 1 | 0 | 0 | 3 | 0 |
| Roda, karung pengganti tiba | 2 | 3 | 2 | 1 | 0 | 0 | 0 | 1 | 3 |
| Layar, pesanan Bera selesai | 2 | 3 | 2 | 1 | 0 | 0 | 0 | 0 | 4 |

Setiap baris berjumlah 12. Kolom terakhir menunjukkan riwayat pemakaian. Empat karung yang sudah digiling tidak bisa dijual lagi sebagai gandum. Dalam uji ini, tiga hasil pertama memenuhi pesanan terdahulu. Tepung karung keempat menambah persediaan dapur untuk 40 porsi roti. Angka porsi ini khusus untuk satu percobaan. Limbah giling, bahan bakar, jumlah tenaga, susut adonan dan hasil samping belum dimodelkan.

### Papan di dapur Bera

Di awal pekan terdapat tepung lama untuk 100 porsi roti dan cadangan jawawut untuk 20 porsi bubur. Angka di papan menyatakan berapa porsi yang dapat disediakan dari persediaan dapur. Pelanggan NPC memerlukan sepuluh porsi pagi dan sepuluh porsi malam. Hidangan lain, makanan petugas serta persediaan pribadi Aldren memiliki catatan terpisah di luar simulasi.

| Akhir hari | Timbang | Batu | Jala | Roda | Layar | Meja |
|---|---:|---:|---:|---:|---:|---:|
| Porsi roti tersisa jika kiriman tiba | 80 | 60 | 40 | 20 | 40 | 20 |
| Porsi roti tersisa jika pengganti tertunda | 80 | 60 | 40 | 20 | 0 | 0 |
| Cadangan bubur jika pengganti tertunda | 20 | 20 | 20 | 20 | 20 | 0 |

Pada pagi Meja, dua orang dilayani pukul 05.40, delapan lagi pada pukul 07.00. Sepuluh porsi berikutnya pada pukul 19.00. Pembayaran dua keping dari Runi pada hari Layar mencatat pemesanan. Pengurangan dua porsi baru terjadi saat makanan diserahkan. Jangan menghitung sarapan mereka lagi di gelombang pukul 07.00.

Hujan merusak satu kiriman di satu jalur. Penggilingan dan pedagang lain tetap bekerja. Skenario ini tidak menyatakan kelangkaan tepung di seluruh kota. Ketika roti benar-benar habis, Bera menawarkan bubur satu keping. Aturan perubahan harga akibat kelangkaan berkepanjangan tetap mengikuti [bab pasar](ekonomi-laren.md).

## Bandingkan empat kemungkinan

| Hujan pada hari Batu | Ruang angkut Roda | Pengganti Jori pada Layar | Hasil pada hari Meja |
|---|---|---|---|
| Ada | Ada | Tidak ada | Tavin kehilangan pelanggan sementara. Nela tinggal punya satu karung bebas. Daro dan Runi makan roti. Jori menyisihkan satu keping. |
| Ada | Penuh | Tidak ada | Satu karung masih dipesan di dusun. Daro dan Runi makan bubur. Jori tetap menyisihkan satu keping. |
| Tidak | Penuh | Ada | Empat karung diterima sejak hari Batu. Tidak ada rumor retur. Nela punya dua karung bebas. Jori menyisihkan dua keping. |
| Ada | Penuh | Ada | Jadwal magang berjalan penuh meski menu penginapan berubah. Sina dan Jori belajar di dua tempat berbeda. |

Dalam semua cabang, waktu makan Daro dan Runi bertahan karena Bera masih punya bahan pengganti. Jika semua makanan habis, janji itu harus dirundingkan ulang. Jangan memperlakukan persediaan cadangan sebagai sumber tanpa batas.

Magang memberi dua keping dan sarapan per pagi yang dihadiri. Jori menabung separuh dari upah magang yang benar-benar diterima. Pekerjaan halaman dibayar tersendiri. Satu pagi terlewat tidak cukup untuk menyimpulkan ia kehilangan dua keping penghasilan bersih atau gagal menjadi perajin.

## Jika pemain kembali dengan waktu 20 menit

Pada laju kalender yang diusulkan, dua puluh menit nyata mencakup 75 menit setempat. Berikut tiga pilihan mandiri. Target waktunya masih memerlukan pengujian di peta permainan.

| Waktu datang | 5 menit pertama | 10 menit berikutnya | 5 menit terakhir |
|---|---|---|---|
| Jala sesudah pemeriksaan | Lihat tanda titipan yang belum diambil. | Bantu petugas mengantar salinan hasil yang boleh diumumkan ke pasar. | Terima upah pengantaran. Lihat siapa yang belum kembali ke kios. |
| Meja pagi | Temukan papan menu atau gerobak pesanan berikutnya. | Bantu memeriksa satu penutup muatan dengan persetujuan pemilik. Jika tidak ada retur, periksa ikatan keranjang titipan. | Tinggalkan hasil untuk penguji serikat. Tidak boleh mengesahkan sendiri seluruh armada. |
| Awal pekan berikutnya | Lihat jadwal baru dan status pesanan tertunda. | Jika karung masih menunggu, hubungkan pengangkut dengan pemesan. Bila sudah terkirim, bantu pengembalian wadah kosong. | Periksa tanda terima dari pekerjaan yang benar-benar selesai. Jangan beri kredit atas perjalanan yang belum berlangsung. |

Bila pemain tidak muncul, pesuruh pasar dan kusir setempat dapat menerima pekerjaan berikutnya dengan biaya wajar. Bila pemain pertama sudah mengantarkan salinan, pemain kedua bisa melihat tanda terima atau menindaklanjuti permintaan baru. Tidak seorang pun memperoleh nama penemu atas pembetulan yang sudah dilakukan warga. Jadwal pengantaran, izin membaca dan imbalan di atas adalah rancangan permainan lanjutan.

## Apa yang perlu dijalankan saat kota kosong?

1. Simpan waktu kejadian berikutnya dan pemilik tanggung jawab. Pesanan dengan penerima, jadwal, pengirim dan barang yang sudah disisihkan lebih mudah dilanjutkan daripada seluruh percakapan.
2. Saat waktu jatuh tempo, periksa syarat dari keadaan terakhir. Rekam satu perpindahan barang, satu perubahan jadwal, atau satu hasil. Kirimkan kabar hanya lewat saksi dan sarana yang tersedia.
3. Selesaikan kejadian yang saling bergantung sesuai urutan. Jika kurir belum sampai, Nela belum bisa menyisihkan karung. Jika kiriman ada di penggilingan, Bera belum bisa menambah roti.
4. Simpan hasil dan posisi waktu bersama-sama. Gunakan penanda kejadian yang unik sebelum menerapkan pembayaran agar pemulihan server tidak membayar dua kali. Saat sebuah wilayah sepi, pekerjaan rutin yang setara dapat diselesaikan dalam kelompok. Jangan melompati keputusan yang mengubah langkah berikutnya.
5. Ketika pemain kembali, tampilkan hasil melalui pekerjaan yang sedang berlangsung, harga, papan, saksi atau orang yang kini tidak ada di tempat biasanya. Ringkasan pribadi cukup memuat hal yang relevan dan boleh ia ketahui.

Peristiwa besar yang bergantung pada pencapaian pemain tetap menunggu pencapaian itu. Pengganti giliran atau tandu warga boleh bergerak sendiri. Pembukaan Soreth, penganugerahan jasa penemu kepada pemain tertentu dan keputusan pribadi yang memerlukan persetujuannya tidak bisa dihasilkan oleh lompatan waktu.

### Batas prototipe lokal

Simulasi terpisah memakai jadwal yang ditulis, aturan bersyarat, catatan sebelas sudut pandang dan tiga kondisi awal dengan delapan kombinasi. Ia berjalan saat diamati atau dihitung ulang, tanpa agen pemain. Uji membandingkan langkah per menit, satu lompatan enam hari dan pemulihan keadaan di tengah pekan. Mengganti kondisi menghitung kembali riwayat contoh dari awal agar penulis bisa membandingkan hasil.

Tidak ada server yang terus berjalan setelah berkas ditutup, model generatif, pencarian jalan 3D atau simulasi seluruh penduduk. Percakapan rinci dalam cerita ditulis oleh penulis. Hasil pengujian menilai konsistensi contoh, belum membuktikan warga virtual bisa menciptakan semua adegan ini sendiri.

**Jika pemain ikut campur pada pagi Jala.** [Bandingkan tiga waktu kedatangan Ranting](quest-bercabang-laren.md) setelah Kendi memilih cara membantu Tavin.
