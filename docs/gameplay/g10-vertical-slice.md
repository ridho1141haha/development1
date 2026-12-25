# G10 — Vertical slice: Hulu Laren

**Raveldis / Mirvaska.** Lore resmi dijeda di 4.13. MMORPG PC + mobile tetap sasaran akhir; slice adalah eksperimen, bukan rilis, bukan perubahan sejarah dan bukan bukti skalabilitas MMO.

## Satu produk uji, bukan demo terpisah

`prototipe/laren/` memiliki satu model (`world.js`), tabel/geometri G4/G5 (`combat.js`), satu peta Canvas 2.5D (`view.js`), klien (`client.js`), server Node HTTP (`server.cjs`), dan build HTML mandiri. Menu **Uji tahap** G5–G10 hanya memilih panduan, tidak mengubah aturan, memindahkan karakter, memberi item uji atau me-reset dunia. G1/G2 desain port ke satu area; G3 sistem gerak, sprint, lompat, batu, arus, jembatan diadaptasi, kamera 3D orbit lama tidak terintegrasi. G4/G5 tabel/geometri asli dipakai dalam model dunia multipemain baru (bukan menempel arena lama). G6–G9 menambah sistem pada model yang sama. Source lama G3–G5 disertakan sebagai arsip di paket, bukan enam aplikasi baru.

| Tahap | Dokumentasi dan skenario di build yang sama |
|---|---|
| G5 | [Sihir dan nonmagic](g5-integrasi-laren.md) |
| G6 | [Level dan atribut](g6-level-progression.md) |
| G7 | [Skill dan profesi](g7-skill-profesi-build.md) |
| G8 | [Penemuan](g8-exploration-discovery.md) |
| G9 | [Monster/AI](g9-monster-ai.md) |
| G10 | Dokumen ini, [bukti pengujian](g10-acceptance-report.md), [catatan keputusan](g10-decision-log.md) |

## Sesi pemain baru

Buka [panduan pengamat](g10-uji-pemain.md) untuk uji 3–5 pemain. Pilih **Uji pemain baru** sebelum menyerahkan perangkat atau buka [layar uji](http://127.0.0.1:8787/#uji) saat server berjalan. Setiap sesi lokal memakai dunia sementara tanpa mengakses slot, nama atau token yang tersimpan. Pilih **Akhiri uji** untuk menampilkan ringkasan dan opsi **Simpan JSON**. Pengamatan ini tidak memaksa durasi minimum. [Pencatat sesi](../../prototipe/laren/playtest.js) tidak terhubung ke server.

## Cara bermain

Lokal: buka `prototipe/laren/standalone.html`. Main lokal menggunakan localStorage jika browser mengizinkan (dua slot dunia, karakter baru di slot yang sama melihat hasil lama). Jika storage ditolak, label status memberi tahu bahwa sesi tidak permanen. Bukan multiplayer; tidak ada sinkronisasi antartab/perangkat. Bila file:// ditolak browser, jalankan server lalu pilih Main lokal di URL-nya; origin HTTP memiliki penyimpanan terpisah.

Multiplayer nyata: Node.js 22+ (tanpa npm package). Dari root paket:

```sh
node prototipe/laren/server.cjs
```

Buka `http://127.0.0.1:8787` di dua profil browser independen (misalnya normal dan private/incognito). Masukkan nama samaran berbeda dan pilih **Masuk dunia bersama**. Jangan gunakan token sama untuk dua klien independen. Token disimpan browser; buat karakter baru bila ingin pendatang baru, bukan menghapus dunia. Untuk sesi uji terpisah, set `STATE_FILE` ke lokasi baru sebelum menjalankan server; default `prototipe/laren/data/world.json`. Jangan commit data/token. Untuk LAN yang memang dipercaya, set `HOST=0.0.0.0`, buka IP komputer dan port 8787 dari perangkat lain; **jangan expose ke internet** (tidak ada TLS/auth produksi). Server default hanya loopback. `PORT` opsional; Ctrl+C untuk save/stop. Windows PowerShell: `$env:STATE_FILE='uji-baru.json'; node prototipe/laren/server.cjs`. Linux/macOS: `STATE_FILE=./uji-baru.json node prototipe/laren/server.cjs`.

Kontrol: WASD/panah, Shift sprint, C lompat, J/K light/heavy, Spasi dodge, F guard/parry, Q pilih sasaran, E periksa, 1/2/3 Bara/Hembus/Denyut setelah belajar. Klik peta atau dropdown sasaran; tombol aksi konteks jika dekat. Tombol arah/tahan, guard, sprint, lompat, combat, Q/E dan sihir tersedia untuk sentuh. Kamera peta/dekat, bukan orbit 3D. Bantuan opsional; server berjalan saat bantuan dibuka.

### Satu pengalaman bermain (target ritme, bukan stopwatch)

0–2 menit perahu/gerobak/kincir; gerak langsung setelah nama/jenis sesi dipilih. 2–5 menit pilihan bengkel, gudang, jalan aman, latihan opsional. 5–9 menit baca arus/jembatan, lihat Tanduk di kebun tanpa wajib masuk. 9–12 menit uji suar dan pintu dengan alat atau spell, atau buat bukti lintasan. 12–15 menit laporkan/antar paket/periksa penanda, pulang untuk atribut dan profesi, atau lihat perubahan pemain sebelumnya. Tidak ada pengunci waktu. Area 22×19,3 m adalah kompresi skala untuk menguji mekanik, bukan ukuran Laren canon. Skenario otomatis jauh lebih singkat dan tidak mengukur retensi.

## Arsitektur server

Node HTTP + model fixed step 60 Hz (`setInterval` memompa waktu real dengan batas catch-up .15 s). Klien browser mengirim input/aksi/target dan sequence monotonic tiap ±80 ms; server mengembalikan snapshot, bukan menerima hasil/koordinat/damage/XP. Pergerakan timeout 0,4 s; kehadiran habis 5 s; tidak ada simulasi NPC offline kompleks. Bearer token acak 24 byte per identitas. Nama samaran publik; session key tidak dikirim dalam snapshot. Payload JSON dibatasi 4096 byte, batas 40 cmd/s/token, 64 akun uji (bukan kapasitas bersamaan). Mutasi diproses satu event loop; tidak ada transaksi paralel multiserver. Save synchronous JSON ke temporary file, fsync file, atomic rename, fsync directory di POSIX. Save sebelum respons mutasi dan saat tick dirty; snapshot berkala setiap ~1 s. Bila save gagal, server berhenti daripada mengakui mutasi tidak tersimpan. Restore identitas, posisi terakhir (dalam air dipulihkan ke tepi), HP/XP/inventaris/atribut/bukti/atlas/suar; aksi transien dan monster direset (disengaja, belum persist encounter). Waktu game berhenti selama server mati. Secret dan data uji di-ignore. Browser offline memakai engine sama tetapi tidak punya authority eksternal; localStorage tidak concurrency-safe.

## Acceptance gates

| Gate | Bukti saat ini |
|---|---|
| G5–G9 semua dapat dicoba dalam satu peta | Lulus model dan build; stage selector tidak membuat demo baru |
| Satu perjalanan utuh tanpa magic/combat; pilihan magic dan profesi | Lulus model + desktop UI jalur fisik |
| Kemajuan dan konflik persisten dua klien | Lulus HTTP localhost + restart paksa + klien ketiga |
| Combat terbaca secara mekanis dan bisa dihindari | Lulus tes geometry/timing/AI; persepsi manusia belum |
| Input PC dan sentuh | Desktop keyboard, tombol konteks; emulasi sentuh held movement dan jump lulus; bukan device fisik |
| Dua klien aplikasi dan pencatat sesi | Lulus memakai DOM serta penyimpanan simulasi, server HTTP nyata untuk dua klien |
| Browser file/HTTP server UI end-to-end dengan penyimpanan native | TERBUKA. Uji Chromium dalam arsip terbatas pada HTML sebelum mode uji ditambahkan. Perlu verifikasi build baru di browser |
| Playtest 15 menit, 4–16 manusia, latency/loss, performa mobile low-end | TERBUKA; tidak ada angka kapasitas produksi |

## Keputusan produksi setelah G10

Jangan lanjutkan lore 4.14 atau menambah wilayah sebelum playtest. Bekukan fitur Canvas dan jalankan [3–5 sesi](g10-uji-pemain.md) terlebih dahulu. Tinjau catatan sebelum beralih ke Unity 6 URP. Uji multiplayer nyata terpisah. Target historis untuk lima peserta adalah 4/5 bergerak dan memilih tujuan sendiri dalam 90 s, 3/5 menyelesaikan satu aktivitas tanpa bantuan resep, 4/5 menjelaskan aba-aba bahaya dan manfaat dunia, 3/5 memilih kegiatan kedua secara sukarela. Catat waktu ke kendali/tujuan/pertama gagal/temuan, jatuh, bantuan, salah input, pilihan tanpa sihir, pemahaman kredit, waktu sesi, alasan keluar, FPS dan RTT. Jangan menyebut target sebagai hasil. Uji G1/G2 asli tanpa bocoran kembali. Jika gagal, revisi peta/control loop sebelum menambah skill/monster.

Tahap engineering berikut: integrasi engine produksi 3D dan input nyata, prediction/interpolation, load/memory profiling, auth/TLS, migrations/database/transaksi, reconciliation dan anti-cheat, pengujian perangkat dan netem. Jangan menjanjikan 4–16 pemain produksi dari loopback. Target akhir tetap MMORPG, bukan single-player.
