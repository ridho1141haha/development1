# Progres Raveldis

27 Desember 2026 · [Keputusan](keputusan.md) · [Roadmap](roadmap.md) · [CI Hulu Laren](https://github.com/ridho1141haha/development1/actions/workflows/laren.yml)

**Prioritas berikutnya adalah mengamati 3–5 pemain baru selama 15 menit per orang di Hulu Laren.** Fitur JS/Canvas dibekukan. Penulisan desain boleh berlanjut tanpa memperluas wilayah atau menambah mekanik ke build uji.

## Status produksi

| Tahap | Bukti dan langkah berikut |
|---|---|
| [P0-A](gameplay/p0-a-hulu-laren.md) | Simulasi selesai dengan deviasi. [CI hotfix](https://github.com/ridho1141haha/development1/actions/runs/51876052973) lulus. |
| [P0-B](gameplay/g10-uji-pemain.md) | Menunggu 3–5 manusia pada baseline tetap. |
| [P1](../unity/P1/README.md) | Build lokal Windows dan smoke Android v2 SM-A057F dilaporkan berhasil. [WSA](../automation/WSA.md) menjadi target harian, belum diuji. Profil perangkat belum lengkap. |
| P2 | Setelah P1, uji satu lawan, pedang dan perisai serta jalur alat dan sihir. |
| P3 | Uji 2–4 klien, kredit bersama, gangguan jaringan dan pemulihan dunia. |
| P4 | Satu perjalanan 3D utuh, satu pekerjaan dan satu dampak ekonomi yang digunakan pemain berikut. |
| P5 | Nilai kelayakan alpha dari biaya, orang-jam, kebutuhan tim, keamanan, operasi dan performa. |

## Apa yang sudah diputuskan?

| Desain | Cakupan tercatat | Batas |
|---|---|---|
| [D1 • Identitas](desain/d1-identitas-pemain.md) | D1.1–11 | Identitas, siklus hidup dan hubungan |
| [D2 • Hukum](desain/d2-hukum-dan-pemerintahan.md) | D2.1–20 | Kejahatan, peradilan dan kewarganegaraan |
| [D3 • Progresi](desain/d3-progresi-karakter.md) | D3.1–17 | Level, atribut, latihan, profesi dan endgame |
| [D4 • Pertarungan](desain/d4-combat-dan-senjata.md) | D4.1–20 | 150 butir dari tempo dan pertahanan hingga keadilan PC dan ponsel |

**Seluruh 20 topik D4 sudah memiliki rancangan awal.** D4.1–7 berisi 73 butir dan D4.8–20 menambahkan 77 butir. Belum ada estimasi persentase produksi game. Lore tetap dijeda di 4.13.

D4.7.14 menetapkan jalur biologis dengan latihan ekstrem sekaligus penguasaan teknik tingkat tinggi untuk pencapaian luar biasa pendekar murni. Penguatan tubuh dengan mana khusus pendekar magis.

### Cakupan lanjutan D4

| Bagian | Pokok desain |
|---|---|
| D4.8–10 | Kerusakan, zirah, penetrasi dan titik vital • Luka, perdarahan dan cedera • Keteguhan, kehilangan keseimbangan, dorongan dan momentum |
| D4.11–14 | Bela diri • Panahan dan proyektil • Integrasi sihir • Lingkungan |
| D4.15–17 | Tunggangan dan kendaraan • Kelompok dan pertempuran massal • Penyusupan dan pembunuhan |
| D4.18–20 | Penciptaan teknik • Keseimbangan PvE dan PvP • Kontrol PC, ponsel dan latensi |

**Keputusan penting.** Serangan tepat dapat menumbangkan veteran jika perlindungan terlewati dan ada kesempatan merespons. Pertolongan D1 tetap berlaku. Perlindungan PvP D2 mencakup serangan tidak langsung. Parameter parry dan kompensasi latensi masih perlu diuji.

**Verifikasi D4.** Dua belas skenario A–L tercatat di [dokumen pertarungan](desain/d4-combat-dan-senjata.md#skenario-penerimaan-desain). Semuanya menunggu pengujian. Setelah observasi Hulu Laren, mulai dari A–C dengan pedang dan perisai. Tunda kendaraan, pertempuran massal dan pembuatan teknik.

## Apa yang sudah dibuktikan?

- **Prototipe G1–G10.** [Laporan penerimaan G10](gameplay/g10-acceptance-report.md) mencatat cakupan regresi dan keterbatasannya. CI menjalankan pemeriksaan data, build, Node dan Chromium. Hasil emulasi belum membuktikan pengalaman di Android fisik.
- **Observasi agen.** Tiga agen Antigravity mencoba build 3cd8b90. Ketiganya mencapai tujuan kedua, tidak ada yang menyelesaikan jalur batu. Empat perbaikan mencakup D-pad saat pertama dimuat, tombol kontekstual, fokus Spasi dan perilaku Bantuan saat dibuka atau ditutup.
- **Jalur batu.** Dalam posisi uji tertentu saat surut, menahan arah 17 langkah simulasi per lompatan berhasil dua arah. Pada 20 langkah, lompatan ketiga ke utara melewati batu. Pasang juga dapat menutup lintasan. Durasi input dan posisi mendarat tiap agen tidak tersedia, sehingga penyebab kegagalan mereka belum bisa dipastikan.
- **Pemain manusia.** Belum ada sesi manusia tercatat dalam [protokol P01–P05](gameplay/g10-uji-pemain.md). Minat, kebingungan dan kesenangan masih perlu diamati langsung.
- **Produksi.** Build P1 lokal masih dalam validasi. Server HTTP dengan snapshot dan penyimpanan JSON sinkron hanya untuk prototipe. Kapasitas ramai, latensi nyata, penyimpanan browser lintas sesi di perangkat sasaran, putus sambung dan pemulihan data masih perlu dibuktikan.

## Urutan kerja

1. Gunakan [build tetap 8ccfcc3](https://github.com/ridho1141haha/development1/blob/8ccfcc322ff0f2f74eee1b67684bf592414c0001/prototipe/laren/standalone.html) dalam mode Uji pemain baru (#uji). Jangan membocorkan solusi. Catat apakah pemain melihat kejanggalan, membuat dugaan dan mengujinya sendiri. Catat terpisah apakah ia memilih tujuan kedua secara sukarela. Simpan catatan mentah secara privat.
2. Setelah sesi selesai, pilih hambatan terbesar dari perilaku dan ucapan pemain. Perbaiki lalu uji ulang dengan versi yang dibedakan jelas.
3. Secara paralel, uji skrip graybox Hulu Laren di Unity 6 URP untuk Windows dan Android. Uji kamera orang ketiga, gerak, keterlihatan landmark dari titik awal dan dua jalur. Lanjutkan dengan satu pedang dan perisai untuk membandingkan kontrol, stamina dan waktu pertahanan di perangkat nyata.
4. Tinjau hasil sebelum memperluas peta atau memilih arsitektur multiplayer produksi. D1–D4 tetap acuan jangka panjang.
