# G6 — Level, atribut dan progression

[Indeks integrasi](g10-vertical-slice.md) · [G5](g5-integrasi-laren.md) · [G7](g7-skill-profesi-build.md)

Prototipe: `prototipe/laren/` → Uji tahap G6. Peta, karakter, XP dan atlas sama dengan G5–G10. Tidak ada lore baru.

## Rancangan

Pemisahan kemahiran manusia (timing, membaca medan, keputusan) dan kemampuan avatar (sumber daya, teknik, alat). Level prototipe 1–5; XP kumulatif 0 / 40 / 90 / 150 / 220. Satu poin latihan tiap level naik, tidak otomatis menaikkan damage. Poin hanya dapat dibelanjakan dekat meja latihan; maksimum 2 per atribut. Tidak ada reroll wajib, reset stat atau biaya respec di slice.

| Atribut | Per rank | Dampak yang dapat diamati |
|---|---|---|
| Kelincahan | +12 stamina, -2 stamina/s sprint | Perjalanan berikutnya lebih hemat |
| Ketahanan | +12 HP | Cadangan menghadapi bahaya |
| Kendali mana | +12 mana | Cadangan casting, tidak membuka teknik |
| Keahlian alat | Rank pertama diskon 2→1 kayu | Alternatif bagi pemain nonperajin; rank kedua belum menambah diskon |

Dasar HP/stamina 100, mana 60, jalan 3,5 m/s, sprint 6 m/s, konsumsi 19/s, pemulihan 24/s setelah jeda 0,7 s; setelah habis harus pulih sampai 30 sebelum sprint kembali. Barang bawaan mengurangi kecepatan. Latihan tidak mengganti kemampuan membaca serangan.

XP satu kali per karakter dan ID pencapaian; perahu dilihat/kirim 10+10, jembatan 10, bukti batu tiap arah 20, jalur yang sudah diperbaiki 12, panel 15, penanda 25, klaim pertama 20, verifikasi 20, perbaikan 20, latihan spell 10, kayu 10, kit 15, antar paket 20, amati tanduk 10, ikut mengalahkan tanduk 25. Penghargaan keping tertentu (bukan ekonomi final). Tidak ada XP dari jarak langkah, spam spell, spam pemeriksaan, atau kill berulang. Keahlian dicatat pada kegiatan, bukan hanya saat profesi aktif. Respawn mengembalikan karakter ke gerbang tanpa menghapus XP/bukti. Tingkat akhir manusia dan hubungan dengan lore dibiarkan terbuka.

## Acceptance criteria

| Kriteria | Bukti | Status |
|---|---|---|
| Noncombat mencapai level 2 | Jembatan 10 + panel 15 + penanda 25 = 50 XP; browser desktop dan model | Lulus |
| Poin diperoleh dan dibelanjakan sah, efek nyata | Latihan Kelincahan → stamina 112, biaya sprint 17/s; tes gerak sesudah latihan | Lulus |
| Tindakan berulang tidak mencetak XP/upah | Tes ulang penanda, laporan, paket dan kayu | Lulus |
| Perubahan bertahan restart server | Dua klien, SIGKILL, token sama; atribut, XP, inventaris tetap | Lulus localhost |
| Perjalanan kedua terasa berbeda dan tidak memaksa grind | Hipotesis playtest, belum ada pengukuran pemain manusia | Terbuka |

## Kritik

Lima level adalah kurva uji, bukan keputusan jangka panjang. Poin belum cukup membentuk build mendalam; atribut alat rank 2 tidak memberi manfaat tambahan sehingga UI harus dikalibrasi sebelum produksi. XP satu kali membatasi farm, tetapi juga membatasi konten replay: diperlukan katalog pencapaian yang lebih sistemik tanpa inflasi. Tidak ada respec, equipment, distribusi XP party skala produksi, level scaling, item sink atau anti-bot. Ukur waktu/keberhasilan lintasan kedua pada build yang berbeda sebelum mengunci atribut.
