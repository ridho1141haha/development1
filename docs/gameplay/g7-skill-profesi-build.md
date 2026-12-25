# G7 — Skill, profesi dan build

[Indeks integrasi](g10-vertical-slice.md) · [G6](g6-level-progression.md) · [G8](g8-exploration-discovery.md)

Prototipe `prototipe/laren/` → Uji tahap G7. Pilih fokus di meja latihan; pilihan tidak mengunci karakter. Lore 4.13 tetap dijeda.

| Fokus | Keuntungan dalam kode | Aktivitas di area |
|---|---|---|
| Penjelajah | biaya lompatan 6, bukan 8 stamina | Membaca arus, membuat bukti arah utara dan selatan |
| Perajin | kit 1 kayu, bukan 2 | Mengambil 3 kayu sekali di rak, menuju bengkel, membuat kit, memasang pada lintasan terverifikasi |
| Pengawal | biaya block dibulatkan dari 80% normal | Baca wind-up, tahan/parry atau hindar; combat tidak wajib |
| Pedagang | paket berhasil tiba: 5 keping, bukan 3 | Ambil paket di gudang, pilih jalur aman, bawa beban ke Balai utara |

Semua pemain dapat melakukan kegiatan di atas; bonus memengaruhi biaya, bukan izin akses. Bawaan mengurangi kecepatan normal 10%, sprint dasar 4,5 m/s sebelum pengali beban. Kit satu dalam inventaris; pemasangan publik mengonsumsi satu, transaksi yang kalah tidak mengonsumsi kit. Bahan dan paket personal fixture sekali per karakter, bukan sumber daya global produksi. Poin Keahlian alat dapat menggantikan diskon profesi; penguasaan dicatat per jenis kegiatan walau fokus berganti. Teknik sihir opsional independen dari profesi.

## Acceptance criteria

| Kriteria | Bukti | Status |
|---|---|---|
| Dua profesi memiliki trade-off nyata dan tidak wajib sihir | Perajin 3 kayu→2 sisa vs bukan perajin→1; pedagang paket 5 vs 3 keping | Lulus model + server |
| Ganti fokus tanpa kehilangan kemahiran | Model G7: Perajin→Pedagang, kemahiran tetap 2 | Lulus |
| Satu paket dan bahan tidak diulang untuk XP/upah | Model uji gather dan deliver dua kali | Lulus |
| Konflik repair tidak menduplikasi uang/kit | Dua klien mengajukan repair, 1 kit terpakai | Lulus localhost |
| Perajin/pedagang punya pengalaman bermain memuaskan tanpa combat | Belum ada playtest manusia | Terbuka |

## Kritik

Ini empat modifier pekerjaan, bukan job system matang. Crafting baru keputusan biaya/material dan rute fisik, tidak ada mini-game pengukuran, kualitas, alat aus atau pasar. Kemahiran baru penghitung bukti, belum skill tree aktif. Cargo masih token personal tanpa risiko kerusakan atau harga pasar. Tidak ada transfer item antarkarakter, ekonomi stok, guild atau P2P market. Jangan perbanyak resep sebelum menguji satu pekerjaan yang menyenangkan. G7 menunjukkan profesi dapat ikut memperbaiki satu masalah bersama tanpa menjadikannya class permanen.
