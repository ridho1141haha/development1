# Raveldis — G3 Movement & Traversal

Status: rancangan dan prototipe lokal. Lore dijeda di 4.13. Target akhir MMORPG PC/mobile; skala awal kecil.

## Tujuan
Gerak merupakan bagian dari eksplorasi: baca medan, pilih rute, ambil risiko, pulih dari kegagalan, lalu gunakan pengetahuan pada perjalanan berikutnya.

## Parameter uji (bukan balancing final)
- Kamera third-person, rotasi bebas, pitch dan zoom terbatas. Kamera produksi perlu collision handling.
- Gerak normal 3,5 m/detik, sprint 6 m/detik, stamina 100, konsumsi 19/detik, pemulihan 24/detik setelah jeda 0,7 detik.
- Kecepatan vertikal awal lompat 6,7 m/detik; gravitasi uji 19 m/detik kuadrat. Simulasi lokal menggunakan substep maksimal 1/120 detik.
- Input diagonal dinormalisasi. Kontrol keyboard dan tombol arah sentuh, drag kamera, zoom roda mouse. Kontrol analog dan aksesibilitas lanjutan belum dibuat.
- Waktu aksi dan input memakai detik nyata, bukan percepatan kalender Mirvaska.

## Hulu Laren
Satu area percobaan, bukan tambahan lore. Dua panji di tepi berbeda. Jembatan aman dan jalur batu lebih pendek dengan celah yang harus dilompati. Air naik secara periodik. Pemain yang jatuh kembali ke pijakan aman. Catat rute, waktu kumulatif, jumlah jatuh dan lintasan selesai. Tidak ada hadiah ekonomi atau klaim penemuan permanen.

## Playtest
1. Beri pemain baru kontrol tanpa menjelaskan jalur. Amati apakah ia melihat kedua jalur.
2. Minta pergi dan kembali. Bandingkan waktu, kesalahan, kenyamanan kamera, dan pilihan rute.
3. Uji layar PC dan mobile fisik, termasuk dua input sentuh bersamaan.
4. Periksa masalah kamera menembus benda, clipping geometri, keterbacaan air, dan frustrasi akibat jatuh. Prototipe memakai proyeksi geometri 3D ke Canvas 2D, bukan engine produksi.
5. Target awal: minimal 4 dari 5 penguji dapat mencapai panji tanpa bantuan verbal; minimal 3 dari 5 mencoba jalur kedua secara sukarela; tidak ada gerakan tersangkut yang memerlukan reset. Target ini belum diukur dan bukan bukti keseruan.

## Batas produksi
Tidak ada multiplayer, combat, sihir, climbing, swimming, vaulting, animasi skeletal atau kamera collision lengkap. Berkas HTML G3 merupakan rekonstruksi mandiri. Uji otomatis mencakup sintaks dan logika gerak, jembatan, jatuh, lompat dan stamina; browser headless tidak berhasil menghasilkan tangkapan layar. Playtest manusia belum dilakukan.

## Hubungan dengan Hulu Laren

Tahap ini disimpan sebagai arsip desain dan regresi. Gunakan [prototipe terpadu](g10-vertical-slice.md) untuk uji lanjutan, [hasil tes](g10-acceptance-report.md) untuk batas verifikasi dan [roadmap](../roadmap.md) untuk urutan kerja.
