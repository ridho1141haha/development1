# G9 — Monster dan enemy AI

[Indeks integrasi](g10-vertical-slice.md) · [G8](g8-exploration-discovery.md) · [G4 rancangan awal](g4-combat-system.md)

Prototipe `prototipe/laren/` → Uji tahap G9. Satu Tanduk Kapur pada kebun timur laut; nama dan model hanya uji gameplay. Satu monster server untuk semua pemain, bukan instance per klien. Tidak perlu membunuh monster untuk membuka pintu, mendapat level atau mengantarkan paket.

## Perilaku dan combat

Finite state machine: patrol tiga titik → perhatikan/kejar kandidat terdekat → wind-up arah terkunci → active sekali → recovery; stagger menghentikan aksi; jika tidak ada kandidat di kebun, monster kembali patrol, pulih 8 HP/s hingga maksimum. Baseline 120 HP, respawn 18 s setelah tumbang. Kandidat hanya pemain online di kebun (x>2.2, z<-2.2, radius 5.2 dari pusat), batas gerak monster lebih ketat. Tidak bisa menyerang monster dari luar zona aman. Air kolam menerapkan status basah. AI sederhana bukan generatif.

| Serangan | Wind-up/aktif/pulih (s) | Damage | Hitbox | Parry |
|---|---|---:|---|---|
| Terjang pendek | .72/.12/.70 | 18 | sektor 2.6 m, setengah sudut .64 rad | Ya |
| Sapuan tanduk | 1.02/.14/.86 | 24 | sektor 3.05 m, 1.45 rad | Ya |
| Seruduk lurus | 1.12/.16/1.05 | 32 | garis 5.2 m, setengah lebar .78 m | Tidak |

Telegraph visual mengambil geometri yang sama dengan model hit. Arah/origin terkunci saat wind-up, bukan mengikuti pemain terus. Semua pemain yang berada di area sah diuji saat impact. Parry jendela .17 s; dodge invulnerability .07–.25 s dari aksi .4 s; block chip 20% dan biaya stamina; stamina tidak cukup memecah guard. Melee ringan 12/14/18 damage (combo saat recovery), berat 28; poise 100 memberi stagger, mark Denyut sekali; tidak ada friendly fire. Input baru selama commitment ditolak kecuali chain yang sah. Tumbang → spawn aman tanpa hilang XP; retreat sah. Kredit kill bagi aktor yang menyumbang damage/poise, XP/uang sekali per karakter. Pemulihan penuh membersihkan kredit encounter lama.

## Acceptance criteria

| Kriteria | Bukti | Status |
|---|---|---|
| Sektor, garis, wind-up dan arah konsisten | Tes geometri dan arah terkunci | Lulus |
| Timing dodge, parry, block, guard break dan interupsi dapat dibedakan | 12 tes combat terintegrasi, sebagian fixture posisi/waktu terkontrol | Lulus |
| Musuh basah, leash, patrol, retreat | Model + observasi keadaan monster lintas HTTP | Lulus |
| Dua aktor memengaruhi HP monster yang sama, tidak kena friendly fire | Fixture model dua aktor, satu HP dan hadiah sah | Lulus model, belum duel manusia 2 klien |
| Nonmagic dapat menang | Bot memakai state internal dan input legal dari spawn, 5 hit/4 parry, HP100, 11.6 s combat (deterministik) | Lulus bot, bukan bukti fun |
| Keterbacaan telegraph pada pemain baru, lag, touch fisik | Belum diuji manusia | Terbuka |

## Kritik

AI tidak memiliki navmesh, obstacle avoidance, line-of-sight, aggro party canggih, collision antarpemain atau vertikal hitbox penuh. Tanduk punya telegraph lantai yang jelas tapi animasi masih low-poly 2.5D; teks fase membantu, perlu audio dan animasi production. Bot melihat state internal sehingga tidak mengukur refleks pemain. Parry .17 s sensitif polling/latency; belum ada prediction, compensation atau uji jitter. Jangan tambah banyak monster sebelum uji manusia menunjukkan ketiga pola terbaca dan retreat tidak membingungkan.
