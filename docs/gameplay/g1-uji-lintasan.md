# G1 • Uji satu lintasan

[Identitas dan core loop](g1-identitas-dan-core-loop.md) · [Sumber percobaan](../../prototipe/g1/index.html) · [Roadmap](../roadmap.md)

**Hipotesis.** Orang yang menemukan jalan ingin membagikannya karena bisa melihat orang lain menggunakannya. Pemain berikutnya masih tertarik menempuh medan yang sama bila ia punya masalah baru untuk dipecahkan.

## Menjalankan contoh

Buka folder [prototipe/g1](../../prototipe/g1). Simpan **index.html**, [lintasan.js](../../prototipe/g1/lintasan.js) dan [tampilan.js](../../prototipe/g1/tampilan.js) berdampingan. Buka **index.html** di peramban. Tampilan kode di GitHub hanya memperlihatkan sumber. Percobaan ini tidak membutuhkan instalasi paket, akun, layanan AI atau koneksi server.

- WASD atau panah menggerakkan tokoh. Ketuk tujuan atau arahkan penunjuk di medan untuk bergerak lurus. Sistem tidak mencari jalan aman secara otomatis.
- Dekati tempat yang sesuai, lalu tekan **E** atau tombol yang muncul untuk melakukan tindakan.
- Jika ingin menguji keterbacaan petunjuk, berikan perangkat kepada pemain tanpa membacakan solusi di bawah.
- Giliran berlangsung pada satu perangkat. Setelah laporan pertama, serahkan kendali kepada orang lain. Boleh memainkan keduanya sendiri untuk memeriksa aturan.
- Bila penyimpanan lokal tersedia, membuka kembali halaman yang sama memulihkan tahap terakhir yang disahkan. Langkah di tengah perjalanan tidak disimpan. Tombol **Ulangi** hanya menghapus catatan percobaan ini setelah konfirmasi.

## Apa yang harus terjadi

| Saat | Tindakan yang membedakan hasil | Yang diwariskan |
|---|---|---|
| Kendi di pondok | Memutar lewat jembatan memberi kesempatan melihat tepian dari arah lain. | Tujuan tercapai, kolom penemu tetap kosong. |
| Kendi di lintasan | Tunggu air surut, seberangi dua ruas dengan pijakan di tengah, dekati bendera di tepi seberang dan bagikan jejak. Kedua arah diterima. | Nama penemu, jejak dan arah perjalanan. Kurir masih memutar. |
| Ranting di sisi laporan | Hujan memperpendek waktu surut. Mulai dari sisi laporan, ikat tali di batu tengah dan uji arah balik hingga bendera awal. | Nama pemeriksa ditambahkan, nama penemu tetap ada. |
| Sesudah pemeriksaan | Amati kurir melintasi jalur kaki saat air tenang. | Kurir bisa lewat di kondisi yang sudah diuji. Gerobak masih memakai jalan batu. |

Loncatan waktu ke hujan dan peragaan kurir sengaja dipercepat. Gerak dan waktu arus berlangsung langsung. Posisi tiang, bentuk aliran serta cara mengikat tali adalah alat uji. [Geografi terdahulu](../cerita/lebar-sebuah-jalan.md) tetap menjadi acuan cerita.

## Batas model

- Nama dan dua peran sudah ditentukan. Pengesahan laporan disederhanakan menjadi pemeriksaan syarat di bendera. Jalur pribadi, laporan bersamaan dan pengganti oleh warga masih ada di [desain atlas](../desain/jasa-penemuan.md).
- Risiko hanya kehilangan posisi dan waktu. Keberhasilan memberi akses dan pengakuan. Belum ada lawan, sihir, pengalaman karakter, ekonomi aktif atau pembatasan beban. Kurir memperagakan akibatnya.
- Perubahan giliran lokal tidak membuktikan permainan jaringan, sinkronisasi dua klien atau kapasitas MMORPG. Contoh web dua dimensi tidak menentukan engine, kamera dan gaya visual produksi.
- Kendi hanya punya satu penemuan yang dapat dipublikasikan. Tombol **Ulangi** merupakan alat pengujian. Riwayat dunia produksi tidak direset karena pendatang baru masuk.

## Protokol playtest pertama

**Usulan kecil** — lima pasang pemain baru, satu orang per peran. Jika perangkat tersedia, sertakan PC dan ponsel. Beri tahu cara bergerak dan satu tujuan awal, lalu amati. Catat siapa yang memakai bantuan. Jangan meminta orang yang sama menjadi pemeriksa dalam data uji buta setelah ia melihat solusi Kendi.

1. Tanyakan kepada Kendi, “Apa yang membuatmu memilih jalan itu?” Catat petunjuk pertama yang disebut dan waktu sampai ia mencoba lintasan.
2. Setelah tersapu, amati perubahan langkah berikutnya. Jika ia salah membaca buih, tanyakan apa yang diperkirakan akan terjadi.
3. Serahkan perangkat tanpa penjelasan pemain pertama. Tanyakan kepada Ranting, “Apa yang sudah berubah? Apa yang masih bisa kamu lakukan sendiri?”
4. Ketika kurir muncul, tanyakan siapa yang mendapat manfaat dan apakah kereta bisa lewat. Jangan menyebut jawabannya lebih dulu.
5. Sesudah tugas selesai, beri kesempatan berhenti. Catat apakah pemain meminta mencoba arah lain atas kemauan sendiri. Hindari menjanjikan hadiah.

| Dicatat per pasangan | Isi saat uji |
|---|---|
| Perangkat dan kendali | Jenis layar, papan ketik atau sentuh, kendala input |
| Kendi | Petunjuk pertama, rute, waktu percobaan, berapa kali tersapu, bantuan |
| Ranting | Pemahaman sebelum bergerak, tindakan setelah melihat arus, keberhasilan tanpa arahan |
| Akibat yang dipahami | Nama, kondisi jalan dan siapa yang beralih rute |
| Minat dan friksi | Perilaku mencoba lagi, alasan berhenti, satu kutipan langsung |

**Patokan kerja sementara.** Jika kurang dari empat dari lima Kendi menemukan cara menyeberang tanpa penjelasan lisan, uji ulang penanda dan kendali. Jika kurang dari empat dari lima Ranting bisa menjelaskan kontribusi masing-masing, perbaiki peralihan dan umpan balik. Bila keduanya terpenuhi tetapi pemain menganggap giliran kedua sekadar pengulangan, ubah tantangannya sebelum menambah area. Lima pasang hanya membantu menemukan masalah awal. Jangan menyimpulkan retensi pasar dari jumlah ini.

## Pemeriksaan teknis yang bisa diulang

Jalankan `node prototipe/g1/uji.cjs` dari akar repo. [Pemeriksaan otomatis](../../prototipe/g1/uji.cjs) memakai modul bawaan Node.js. Ia memeriksa dua arah pada 20, 30, 60 dan 120 langkah input per detik, perjalanan lewat jembatan, tepi air, pemulihan pada dua pijakan, syarat tali, arah balik, pengesahan dan pemuatan tahap. Laju input adalah masukan simulasi, bukan pengukuran performa perangkat.

**Status edisi ini.** Pemeriksaan logika lokal lulus. Belum ada hasil playtest manusia, pengujian perangkat sentuh fisik maupun server. [G2](g2-15-menit-pertama.md) menempatkan perjalanan ini dalam rancangan 15 menit pertama. G3 perlu membuktikan bahwa bergerak saja sudah nyaman.
