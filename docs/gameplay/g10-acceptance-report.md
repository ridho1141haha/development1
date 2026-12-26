# G5–G10 — Acceptance dan hasil pengujian

Bukti dapat diulang dari `prototipe/laren/tests/`, hasil teks dan tangkapan layar di `prototipe/laren/evidence/`. Semua run otomatis, bukan playtest pengguna. Jangan menjumlahkan hasil regresi lama dan baru sebagai jumlah fitur atau persentase proyek.

| Suite | Hasil yang diamati | Ruang lingkup |
|---|---|---|
| `node prototipe/g4/test.cjs` | 24/24 | model lama G4 |
| `node prototipe/g5/test.cjs` | 28/28 | model lama G5 |
| `node prototipe/g5/regression-g4.cjs` | 24/24 | regresi G4 pada model lama G5 |
| `node prototipe/laren/tests/model.cjs` | 15/15 | jalur magic/nonmagic, movement, progression, profesi, bukti, AI, restore; input legal |
| `node prototipe/laren/tests/combat.cjs` | 12/12 | fixture timing/geometri dan bot nonmagic dari spawn; 100 HP, 4 parry, 5 hit, 11.6 s combat |
| `node prototipe/laren/tests/early-network.cjs` | 1 skenario lulus | dua HTTP client, token berbeda, remote movement, replay, abrupt restart |
| `node prototipe/laren/tests/network.cjs` | 10 checkpoint lulus | dua klien concurrent report/verify/repair + mixed spell/tools + restart paksa + klien ketiga |
| `python prototipe/laren/tests/browser.py` | desktop jalur nonmagic 0 mana, XP50, musuh 120 HP; mobile emulasi held direction/jump; 0 JS error | Chromium set_content; navigasi file:// dan localhost diblokir administrator, jadi localStorage native dan browser server UI belum diverifikasi |

## Acuan aktif • 26 Desember 2026

Gunakan [protokol 8ccfcc3](g10-uji-pemain.md) untuk P01–P05. Build ini memperbaiki deteksi sentuh awal, aksi kontekstual, fokus dan Bantuan. [Evaluasi P0-A](p0-a-hulu-laren.md) mencatat keterbatasan serta hotfix lanjutan yang diuji [terpisah](https://github.com/ridho1141haha/development1/actions/runs/51876052973).

## Arsip hotfix observasi • 3cd8b90

Arsip [build terdahulu](https://github.com/ridho1141haha/development1/blob/3cd8b90cb417915b9f658ee6ffc290fe3d5594f3/prototipe/laren/standalone.html). Hasil Antigravity AI-01 memakai 84600e7. Jangan gabungkan metrik lama dengan sesi sesudah koreksi.

- Dialog perahu tampil saat XP pertama diberikan. Pesan tumbang bertahan setelah serangan dan berakhirnya pengejaran.
- Waktu simulasi sudah dalam detik. Nilai 315,14 tetap 315,14 setelah ekspor.
- Setelah jatuh, pemain kembali ke tepi dengan jarak aman. Menahan arah ke air tidak memicu jatuh berulang. Lepas lalu tekan lagi untuk mencoba kembali.

Lima kasus di [tests/hotfix.cjs](../../prototipe/laren/tests/hotfix.cjs) gagal pada model lama dan lulus setelah perubahan. Tes model, combat, sesi DOM simulasi dan 10 pemeriksaan HTTP lulus. Browser asli untuk build ini dan pengamatan manusia belum dilakukan.

## Koreksi kredit serentak sebelum pembekuan fitur

- [Uji server HTTP](../../prototipe/laren/evidence/network-shared.txt) lulus 10 pemeriksaan. Kendi dan Ranting masing-masing menerima 60 XP untuk laporan, verifikasi dan perbaikan. Kendi berakhir dengan 185 XP dan Ranting 165 XP. Selisih berasal dari belajar sihir dan mengirim perahu, masing-masing 10 XP. Satu kit terpakai. Identitas kedua kontributor bertahan setelah restart paksa. Pendatang ketiga mendapat 32 XP tanpa jatuh.
- [Uji model](../../prototipe/laren/evidence/fairness.txt) mencakup 14 kombinasi urutan dan jeda, bukti tidak sah, pengiriman ulang, pemulihan saat jendela terbuka melalui serialisasi, data tunggal lama serta tiga pelapor. [Aturan kredit](g8-exploration-discovery.md) tetap eksperimental.
- [Simulasi parry](../../prototipe/laren/evidence/latency.txt) memodelkan satu gigitan. Bot menargetkan guard 100 ms sebelum benturan dari isyarat yang diterima. Pada RTT simulasi 80 ms hasilnya berubah dari parry menjadi terkena bila ditambah 40 ms tunggu kirim. Pada 120 ms ketiga percobaan terlambat. Hasil ini khusus skenario tersebut. Belum ada uji jaringan seluler, jitter, ponsel atau pemain asli. Durasi parry tetap 170 ms.
- Versi historis 3cd8b90 sudah digantikan oleh 8ccfcc3. Pertanyaan uji lokal hanya tentang inisiatif menyelidiki misteri. Belum ada hasil peserta.

## Riwayat integrasi sebelum koreksi • 25 Desember 2026

Pengujian Node.js 24.24.0 mencakup uji G1 serta G2 dari repo, regresi G4/G5, model, pertarungan, dua suite HTTP dan tes tambahan di bawah. Keduanya memakai DOM dan penyimpanan simulasi. Uji HTML mandiri mengeksekusi kelima skrip dari hasil build. Uji HTTP memuat halaman, CSS dan skrip dari server.

| Perintah dari folder prototipe/laren | Hasil | Batas pengukuran |
|---|---|---|
| `node tests/visit.cjs` | [5 pemeriksaan lulus](../../prototipe/laren/evidence/visit-results.txt) | Dunia bersih, catatan aksi dan bantuan, isolasi dua slot, reset peserta, pemulihan karakter, penghitung tumbang dari format lama. Tanpa pemeriksaan piksel. |
| `node tests/client-http.cjs` | [3 pemeriksaan lulus](../../prototipe/laren/evidence/client-http-results.txt) | Dua pengendali aplikasi memakai HTTP loopback, XP terpisah, masuk kembali dan interaksi berulang. Penyimpanan masih simulasi. |
| `node tests/network.cjs` | [10 pemeriksaan lulus pada pengulangan](../../prototipe/laren/evidence/network-repeat.txt) | Restart paksa dan klien ketiga berhasil. Belum menguji latensi internet atau keadilan untuk pemain manusia. |

**Perbedaan yang perlu diuji** — pada [percobaan awal](../../prototipe/laren/evidence/network-results.txt), Kendi menjadi penemu, Ranting memeriksa dan memperbaiki jalur. Keduanya meraih 145 XP. Pada pengulangan, Kendi mendapat ketiga kredit sehingga hasilnya 185 XP dan 105 XP. Tiga peristiwa publik bernilai 20 XP per peristiwa untuk satu penerima. Kedua percobaan menghasilkan lima entri riwayat dan satu kit terpakai. Pendatang ketiga memperoleh 32 XP, tiga keping dan nol jatuh. Konsistensi penyimpanan teruji. Selisih ini belum cukup untuk menyimpulkan bias jaringan atau menyatakan aturan pembagian sudah adil. Uji berikutnya perlu menukar urutan klien dan mengukur waktu kedatangan laporan.

**Batas hasil browser** — baris Chromium dan tangkapan layar di atas berasal dari paket awal. Pada pemeriksaan ulang, executable Chromium tidak tersedia. Skrip uji tampilan telah ditambah untuk sesi pemain baru dan diperiksa sintaksnya. Belum ada hasil visual terbaru, pengujian localStorage asli atau multiplayer langsung di browser. Gunakan [petunjuk tes](../../prototipe/laren/README.md).

## Arsip percobaan awal sebelum koreksi

Client Kendi #1 dan Ranting #2 memiliki token terpisah. Kendi perajin (2 kayu sisa), Ranting pedagang (1 kayu sisa), masing-masing kit 1. Perahu cap bintang terlihat di klien lain. Keduanya menyeberang melalui input batu/pulau; concurrent report memberi satu first #1, kedua bukti pribadi sah. Hembus Kendi 12 mana dan alat Ranting 0 mana, satu peristiwa pintu. Pada arah pulang dua permintaan verify/repair; #2 verifikasi dan repair, satu kit terpakai. Kendi 145 XP/7 keping/kit1/Kelincahan1, Ranting 145 XP/10 keping/kit0. Setelah SIGKILL dan proses baru, kedua token, nama, XP, atribut, bag, pintu dan 5 peristiwa publik persis sama. Pendatang #3 melihat perubahan, menyeberang saat air tinggi tanpa jatuh, memperoleh 32 XP +3 keping lewat paket, tidak mendapat klaim first. Tanduk satu state dan retreat dilihat melalui HTTP. Urutan pemenang bergantung waktu proses permintaan, bukan ketetapan canon.

## Reproduksi

Node 22+, tanpa dependencies npm. Uji network membuat state file temporary, memulai proses server port acak, dan membersihkan file setelahnya. Uji browser memerlukan Python Playwright dan Chromium; `CHROMIUM` override path. Browser environment ini tidak mengizinkan navigasi ke file:// atau loopback; jangan menyamakan set_content dengan full browser multiplayer. `node prototipe/laren/build.cjs` membangun HTML mandiri dari lima skrip dan CSS. Screenshot bukti desktop/mobile di folder evidence.

## Gate yang belum lulus / belum diuji

Playtest manusia 15 menit, fairness saat latency, dua klien manusia bertarung bersama, stress/load 4–16, mobile fisik, native browser persistence, server browser UI, latency/jitter/loss, crash mid-write/korupsi/migrasi, multi-server, 3D camera/animasi, sistem NPC/ekonomi nyata, keamanan produksi. **G10 selesai pada lingkup prototype, belum acceptance produksi**.
