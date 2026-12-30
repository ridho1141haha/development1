# P2B • Terrain dan eksplorasi barat Laren

**Keputusan Ridho, 30 Desember 2026.** Pilihan C, 2 × 2 km. Bentuk lahan untuk seluruh wilayah, detail pertama 500 × 500 m. Dokumen perencanaan ini belum menyatakan build atau playtest lulus.

[Atlas interaktif lengkap](./p2b-atlas.html) · [Keputusan lore](../keputusan.md) · [Geografi Laren](../ardela/laren.md) · [Tiga jalan](../cerita/lebar-sebuah-jalan.md) · [Pembuka G2](../gameplay/g2-15-menit-pertama.md)

Unduh atau buka salinan lokal `p2b-atlas.html` di browser untuk membandingkan rute. Peta kerja ini tidak mengubah kanon. Audit awal menggunakan `869fbe3`. Periksa ulang anchor terhadap B1 tervalidasi sebelum integrasi.

## Batas geografi

- [Ardela](../peta/ardela.webp) menempatkan Laren di Valeris. Sisakan arah barat ke Orven dan timur ke teluk.
- [Edrava](../peta/edrava.webp) memberi konteks perdagangan gandum. Gunakan cincin tambat, bekas pintu air dan ubin banjir. Aliran utama bergeser ke utara terusan sekitar 280 tahun lalu.
- [Kerajaan runtuh](../peta/kerajaan-runtuh.webp) menempatkan Ostara di utara Laren. Jangan menambahkan reruntuhan kerajaan tanpa dasar lokal.
- [Laren](../peta/laren.webp) memiliki delapan distrik, 6,40 km² daratan di luar perairan dan ladang luar. Cakupan P2B hanya bagian barat dan pedesaan. Pertahankan Gandum Emas di dalam gerbang barat dan ladang Aldren di luar.

## Tata ruang usulan

1 unit = 1 m. +X timur, +Z utara, Y elevasi. X dari −1.250 hingga +750, Z dari −750 hingga +1.250. Bagi 4 × 4 sektor 500 m. Sektor detail X/Z −250 hingga +250 dengan pulau P2A di titik nol. Gunakan seed tetap, sampel tepi bersama, dan uji perubahan antar-sektor. Pertahankan zona lama 28 × 30 m beserta koordinat, level air, collider, spawn dan penyimpanan. Audit batas buatan dan reset di scene eksperimen sebelum membukanya.

Uji Rami utama di utara, lintasan lokal 10 m sebagai saluran kincir. Hubungan hidrologi dengan terusan lama masih hipotesis. Jembatan P2A berbeda dari Lumbung, Timbang dan Angkat. Usulan elevasi relatif tepi P2A 0 m, ladang 0–4 m, jalan rendah 0–3 m, tanggul 5–9 m, bukit 15–35 m.

## Tahapan dan bukti yang diminta

| ID | Fokus | Bukti penerimaan |
|---|---|---|
| 01 | Audit dan baseline | Daftar anchor, SHA sumber, area terlindungi, pembanding B1 sebelum integrasi. |
| 02 | Bentuk medan | Generator deterministik, 16 sektor, sambungan dan batas terukur, tampak atas dan tampak pemain. |
| 03 | Hidrologi | Arah aliran, kontur tepi, tidak ada lantai palsu di area jatuh. |
| 04 | Integrasi P2A | Keluar-masuk area lama tanpa reset tak sah. Uji bukti batu, jembatan, tali, kisi, perahu, profil kedua dan save lama. |
| 05 | Tiga jalan | Jalan Batu memutar lewat Pondok Kapur, Jalan Rendah rawan genangan, Punggung Kapur dari Dusun Tanggul lewat belakang pondok dan tikungan sumur ke kincir. Ukur jarak, lebar, kemiringan dan waktu dua arah saat kering serta tergenang. |
| 06 | Material | Batas tanah, lumpur, kapur dan rumput membantu orientasi pada siang dan sore. |
| 07 | Vegetasi | Uji garis pandang, gerak angin, biaya render dan keterbacaan perahu serta batu. |
| 08 | Landmark | Terlihat dari arah relevan. Fokus gerbang, ladang, pondok, kincir, dusun dan penginapan. |
| 09 | Eksplorasi | Tiga pilihan awal lewat air, jejak roda dan tanggul. Tanpa penanda misi atau kamera terkunci. |
| 10 | Performa | Windows D3D11 1600 × 900 selama 600 s, sasaran P95 ≤16,67 ms. Laporkan P99, GC, memori dan jeda lintas sektor. Android 30 FPS masih target. |
| 11 | Uji manusia | 3–5 pemain × 15 menit tanpa bocoran, catat kebuntuan dan tujuan kedua sukarela. Target awal minimal dua pertiga memilih tujuan kedua. |
| 12 | Penerimaan | Build terverifikasi, bukti tes, sumber dapat direproduksi dan batas validasi dicatat. |

## Batas produksi

Mulai dengan medan kasar dalam scene terisolasi. Pertahankan gaya anime cel-shading dengan detail material membumi. Tunda produksi kota penuh, combat, jaringan, cuaca baru dan kendaraan. Validasi perubahan dengan protokol A1 proyek. Bedakan hasil simulasi dari uji perangkat dan manusia.
