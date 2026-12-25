# G5 — Sihir dan alternatif nonmagis di Hulu Laren

[Indeks integrasi](g10-vertical-slice.md) · [Rancangan awal G5](g5-magic-system.md)

**Status:** prototipe terintegrasi, bukan canon baru. Lore tetap dijeda 4.13. Buka `prototipe/laren/standalone.html` (atau server) dan pilih Uji tahap → G5. Seluruh tahap menggunakan peta dan model yang sama. Uji pada dunia baru agar suar belum diselesaikan orang lain.

## Keputusan

- Gunakan tiga teknik G5 yang lama: Hembus (12 mana), Bara (16), Denyut (10). Biaya, fase, jangkauan, cooldown dan geometri diambil dari `combat.js` G5. Server memutuskan hasil pada pelepasan, bukan klien. Pengetahuan ketiga spell diperoleh secara opsional di meja latihan; karakter baru tidak otomatis bisa merapal.
- Sumbu basah dapat dikeringkan dengan kain (aksi 0,85 s + pemulihan) selama 18 s; Hembus 12 s. Batu api atau Bara menyalakan sumbu kering. Gosokan arang memerlukan cahaya, sedangkan Denyut membaca ukiran tanpa cahaya. Panel memerlukan cahaya dan ukiran sebelum pintu air menjadi jalan yang benar-benar terbuka. Efek suar/panel/pintu bersama; pengetahuan dan XP pemeriksaan milik masing-masing karakter.
- Mana 60 dasar, pulih 8/s sesudah jeda 1,4 s, hanya saat bebas aksi/guard/stun. Sihir tidak mengonsumsi stamina. Hitstun memutus casting tanpa refund. Bara 20/10 damage kering/basah, Hembus 16 poise tanpa HP dan dorongan ketika lawan bebas/pemulihan, Denyut tanda satu tebasan +12 poise selama 6 s. Efek kolam berlangsung selama di air dan 3 s setelah keluar.
- Jalur jembatan ke kincir dan pintu di barat selalu menghindari zona Tanduk. Tidak wajib bertarung, belajar sihir, atau memilih profesi. Pemain berikutnya bisa memeriksa panel dan batu penanda yang sudah terbuka; tidak memperoleh kredit pembuka kedua.
- Pembelajaran lanjutan, afinitas, grammar spell crafting, LOS, ritual, teknik kuno dan semua elemen lain **belum diimplementasikan**. Tidak ada keputusan lore baru.

## Acceptance criteria dan hasil

| Kriteria | Bukti | Status |
|---|---|---|
| Karakter biasa menyelesaikan puzzle tanpa belajar/cast/kill | `tests/model.cjs` jalur fisik; Chromium desktop set_content: XP 50, mana terpakai 0, Tanduk 120 HP | Lulus |
| Jalur tiga spell menyelesaikan pintu dan batu penanda | `tests/model.cjs` pergerakan legal: 38 mana, Tanduk 120 HP | Lulus |
| Mana, pengetahuan, jarak, sumbu basah dan interupsi dipatuhi | `tests/model.cjs`, `tests/combat.cjs` | Lulus kasus yang diuji |
| Dua klien dapat bekerja sama, hanya satu peristiwa pembukaan | `tests/network.cjs` Hembus Kendi (12 mana), batu api + arang Ranting (0), laporan panel bersamaan | Lulus localhost |
| G4 tidak rusak | 24 regresi model G5 lama; 12 tes combat model integrasi (cakupan berbeda) | Lulus, bukan regresi 1:1 semua fungsi |
| Pemain baru memahami petunjuk tanpa resep; cast terasa nyaman di perangkat fisik | Playtest belum dilaksanakan | Terbuka |

## Kritik

Kain dan batu api tidak memakai inventaris yang terbatas, aksi fisik baru berupa channel singkat, bukan pekerjaan tangan penuh. Puzzle tunggal terpecahkan permanen sehingga replay publik memberi pemeriksaan, bukan teka-teki baru. UI menyebut pilihan alat cukup jelas; rasa penemuan tanpa resep perlu diuji. Sihir belum memiliki collision/LOS atau sistem cast prediksi jaringan. Gunakan ini untuk menguji trade-off, bukan menetapkan balancing rilis.
