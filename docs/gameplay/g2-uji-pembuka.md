# G2 • Menguji rasa penasaran

[Desain 15 menit pertama](g2-15-menit-pertama.md) · [Sumber Pagi di Laren](../../prototipe/g2/index.html) · [Uji lintasan G1](g1-uji-lintasan.md) · [Roadmap](../roadmap.md)

**Pertanyaan uji** — sebelum diberi tujuan, apakah pemain melihat sesuatu, membentuk dugaan sendiri, lalu bergerak untuk memeriksanya?

## Main dulu

Buka **prototipe/g2/index.html** dari salinan repo di peramban. Pertahankan susunan folder. Halaman memakai [model pagi](../../prototipe/g2/pagi.js), [pengendali tampilan](../../prototipe/g2/layar.js) dan [aturan lintasan G1](../../prototipe/g1/lintasan.js). GitHub menampilkan sumber, sehingga halaman perlu dibuka dari salinan lokal. Tidak perlu menginstal paket atau masuk ke akun.

- WASD atau panah untuk bergerak, atau ketuk tujuan. Gerak langsung mengikuti arah masukan. Pilih jalan yang terbuka untuk melewati tembok.
- Gunakan E atau tombol yang muncul ketika dekat. Petunjuk bisa diminta satu per satu. Hitungan arus bisa diaktifkan dalam **Kendali dan aksesibilitas**.
- Lihat **Catatan uji kunjungan ini** setelah bermain. Catat hasil sebelum menekan **Ganti pemain**. Tombol ini mempertahankan hasil yang sudah disahkan. **Mulai ulang** meminta konfirmasi dan hanya menghapus data G2.
- Percobaan dapat dimainkan sendiri atau bergantian. Gunakan satu tab. Penyimpanan lokal bergantung pada peramban. Jika penyimpanan tidak tersedia, tetap gunakan halaman yang sama saat berganti pemain.

Hentikan membaca di sini bila ingin menjalani percobaan tanpa bocoran.

## Batas percobaan

| Dapat dicoba sekarang | Perlu dibuktikan kemudian |
|---|---|
| Dua area ringkas, kedatangan perahu, pengamatan, kendali langsung, pilihan meninggalkan kejadian, waktu pelepasan dan pergantian pemain. | Skala kota, perjalanan kontinu, durasi alami satu sesi penuh dan perilaku saat banyak pemain hadir. |
| Gerobak sebagai petunjuk bergerak, rute jembatan, batu, arus, pemulihan, laporan serta pemeriksaan arah balik. | Pertarungan G4, satwa, bengkel G7, pilihan sketsa pribadi dan ekonomi. |
| Cap dan tahap pemeriksaan tetap ada dalam kunjungan selanjutnya pada perangkat yang sama. | Identitas, nama karakter, izin publikasi, validasi server, penyimpanan lintas perangkat dan penyerahan serentak. |

Contoh ini memadatkan dua lokasi dan bisa ditamatkan lebih cepat dari 15 menit. Tidak ada jam yang menahan pemain. Untuk mengukur 15 menit sepenuhnya, G3 perlu menyediakan area gerak dengan jarak tempuh yang nyata. Uji di bawah bisa dimulai dari perilaku awal.

## Pemeriksaan untuk pengembang

| Percobaan | Hasil yang diharapkan |
|---|---|
| Tetap diam selama beberapa detik | Dua perahu kuning sudah tampak. Perahu biru muncul dari bawah tembok. Tidak ada dialog yang merebut kendali. |
| Langsung bergerak ke kiri di jalan gerobak | Kincir bisa dimasuki tanpa menyapa anak, membaca cap, mengirim perahu atau mengambil quest. |
| Periksa perahu, lalu cincin di luar gerbang | Pada kunjungan bersih tampak cap gandum Aldren. Bentuk sobekan cocok. |
| Coba lepaskan perahu saat kisi menutup | Kiriman tertahan. Cap sebelumnya tetap ada, tidak ada biaya mencoba ulang. |
| Ganti cap dan lepaskan saat kisi terbuka | Setelah empat detik di waktu simulasi, kiriman tiba di gerbang. Kiriman yang belum tiba tidak diwariskan. |
| Ganti pemain sesudah kiriman tiba | Perahu biru membawa tanda yang sesuai. Pemain berikutnya dapat melihatnya meski belum ada penemuan di sungai. |
| Ambil jalan batu, lalu uji hulu dari arah sebaliknya | Jalan batu tidak memberikan bukti lintasan. Jalur hulu dapat dicatat dari kedua arah. |
| Bagikan lintasan di bendera seberang, ganti pemain, kembali ke belakang kincir | Giliran berikut berawal di sisi laporan. Jejak tampak. Setelah hujan, ikat tali di tengah dan buktikan arah pulang. |
| Masuk setelah pengesahan kedua | Kurir memakai jalur saat surut. Tidak ada pemberian gelar penemu kedua. |
| Batal saat diminta menghapus catatan | Cap dan status lintasan tidak berubah. G1 menggunakan ruang simpan terpisah. |

Jalankan **node prototipe/g1/uji.cjs** dan **node prototipe/g2/uji.cjs** dari akar repo. [Uji G2](../../prototipe/g2/uji.cjs) memeriksa model dan pengendali memakai DOM simulasi. Dimensi yang dimasukkan ke simulasi tidak menguji tata letak asli, akurasi sentuhan, animasi peramban atau kenyamanan di ponsel.

## Playtest tanpa membocorkan tujuan

**Kalimat pembuka pengamat**

> “Mainkan sesukamu. Kamu boleh berhenti kapan saja.”

Jangan menyebut perahu, kincir atau hitungan benda. Jangan bertanya “Kenapa tidak ke kiri?” saat pemain berhenti. Pastikan perangkat dapat dipakai dan bantuan aksesibilitas tersedia. Lalu amati. Jika pemain meminta bantuan, catat apa yang diminta dan apa yang akhirnya membantunya.

**Rancangan uji awal.** Mulai dengan lima pemain baru tanpa arahan tujuan. Untuk pembanding, undang lima orang baru lain yang mendapat satu kalimat tambahan, “Cari asal perahu biru.” Gunakan perangkat sebanding dalam kedua kelompok. Pertahankan posisi, cuaca dan kendali yang sama. Jangan gunakan orang yang sama untuk menguji kejutan dua kali. Uji pemain yang datang belakangan secara terpisah dengan status tersimpan.

| Perilaku | Cara mencatat | Jebakan interpretasi |
|---|---|---|
| Mengambil kendali | Waktu dari tampilan aktif sampai input gerak pertama. | Menekan tombol tanpa berhasil melewati tembok bisa berarti masalah kontrol. |
| Mengambil inisiatif | Tindakan sukarela pertama sebelum bantuan. Catat apakah ia menyelidiki air, mendekati anak, mengikuti gerobak atau memilih tujuan lain. | Berjalan ke kiri belum membuktikan pemain memahami petunjuk. |
| Menguji dugaan | Catat apa yang ia coba, hasilnya dan apakah ia mengubah pendekatan. | Mengulang tindakan karena bingung berbeda dari sengaja mencoba waktu lain. |
| Menemukan tujuan berikut | Sesudah hasil pertama, amati apakah ia memulai tindakan berbeda tanpa diminta. | Jangan menghitung instruksi pengamat atau perpindahan otomatis. |
| Menikmati penjelajahan | Tanyakan, “Apa yang membuatmu pindah dari tempat pertama? Apa yang masih ingin kamu coba?” | Menyelesaikan semua interaksi belum membuktikan kesenangan. |

Catatan lokal hanya merekam peristiwa pertama tiap jenis selama kunjungan, jumlah kegagalan dan waktu simulasi. Ia tidak mengetahui niat, pandangan atau waktu nyata yang tepat ketika perangkat melambat. Gunakan jam pengamat untuk batas 30 detik, 3 menit dan 15 menit. Jangan mengirim log keluar dari perangkat tanpa izin.

### Lembar catatan kosong

| Sesi | Perangkat dan kondisi awal | Pilihan 30 detik | Dugaan dan percobaan hingga menit 3 | Bantuan pertama | Hasil pertama dan tujuan berikut | Alasan berhenti atau ingin lanjut |
|---|---|---|---|---|---|---|
| … | … | … | … | … | … | … |

### Putuskan apa yang perlu diubah

Patokan berikut bersifat sementara untuk kelompok awal lima orang tanpa arahan.

- Jika kurang dari empat orang mampu bergerak ke tempat yang mereka maksud, benahi kontrol G3 dahulu.
- Jika kurang dari tiga orang mencoba satu dugaan sendiri dalam tiga menit, periksa komposisi pandangan pertama, arah gerobak dan keterbacaan aliran. Memilih kincir langsung tetap dihitung bila ada alasan yang dapat dijelaskan.
- Jika mereka mengerti misteri tetapi berhenti setelah mendapatkan cap, periksa apakah ada sesuatu yang cukup menarik untuk dilihat dari posisi mereka saat itu.
- Jika pemain yang diberi tujuan lebih cepat mencapai cincin tetapi lebih jarang memulai kegiatan kedua, bandingkan alasan masing-masing sebelum memilih pendekatan. Kecepatan saja tidak menentukan desain yang dipakai.
- Jika pemain meminta bantuan berkali-kali untuk satu tindakan, perbaiki petunjuk setempat. Hindari menambah ceramah pada awal permainan.

**Status** — pengujian otomatis lokal tersedia. Belum ada data playtest manusia yang mengukur rasa penasaran, durasi 15 menit, atau keinginan bermain kembali. Ukuran sampel ini ditujukan untuk mencari masalah awal.
