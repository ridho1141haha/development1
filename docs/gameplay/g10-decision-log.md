# Catatan keputusan, kritik, dan batas produksi — G5–G10

| ID | Keputusan yang diambil mandiri | Alasan / trade-off |
|---|---|---|
| D01 | Satu peta kecil Hulu Laren, kompresi 22×19,3 m | Menghubungkan G1–G5 dan menguji loop sebelum produksi; tidak mengubah peta/lore canon |
| D02 | Canvas 2.5D kamera tetap/dekat, bukan orbit third-person G3 | Hitbox terbaca, satu HTML tanpa dependensi; rasa gerak 3D belum terbukti |
| D03 | Gunakan tabel/geometri G4/G5, model multipemain baru | Reuse aturan; bukan regresi 1:1 engine lama, source lama diarsipkan |
| D04 | Jalur fisik setara dengan magic | Tidak memaksa class/spell/kill; aksi alat terlalu sederhana untuk produksi |
| D05 | XP milestone idempotent, level 1–5, poin latihan | Anti-grind dalam slice; kurva/rank belum balance |
| D06 | Empat fokus profesi dapat berubah | Biaya/benefit nyata, bukan class lock; mastery belum skill tree |
| D07 | Bukti fisik (batu+pulau+dua tepi), report→verify→repair | Datang dari jembatan tidak cukup; satu state publik, pribadi tetap punya progres |
| D08 | [Kredit bersama 18 langkah](g8-exploration-discovery.md) | Satu peristiwa per tahap, beberapa peserta sah. Batas waktu dan biaya ekonomi masih diuji. |
| D09 | Peta berubah fisik setelah kit, kurir berubah rute visual | Pendatang benar-benar memperoleh akses; NPC belum memiliki ekonomi/schedule penuh |
| D10 | Monster satu untuk semua pemain, leash/telegraph, no PvP | Combat sosial dapat diuji; tidak ada navmesh, LOS, threat canggih, hitbox vertikal penuh |
| D11 | Node HTTP snapshot + JSON atomic persist, localhost default | Mudah dijalankan tanpa npm; bukan WebSocket/prediction/MMO production; fsync sync bisa menjadi bottleneck |
| D12 | Restart mempertahankan public/progression, membatalkan aksi dan reset monster | Dunia historis awet; persist encounter dan offline clock belum |
| D13 | Satu build + panduan tahap, bukan demo baru | Tiap tahap memiliki skenario/acceptance/test terpisah tanpa memecah pengalaman |
| D14 | Tidak menambah lore, nama spell/monster/kincir sebagai fixture | Mematuhi jeda 4.13 dan tidak memutus keputusan besar tanpa pemilik |
| D15 | Sesi uji lokal membuat dunia sementara dan mencatat hasil tanpa nama | Memisahkan pemain baru dari dua slot biasa. Aktivitas kedua dan niat tetap dinilai pengamat. |

## Risiko paling penting

1. Fun factor belum terbukti oleh pemain manusia. Script bot menggunakan informasi internal; waktu otomatis tidak mewakili 15 menit. Perahu dan pekerjaan masih dapat terasa administratif.
2. Kamera fixed 2.5D mengorbankan third-person 3D, scene collider hanya sungai/gate/batas, pemain dapat tumpang tindih. Respons input jaringan 80 ms + RTT, tanpa prediksi, terutama parry sulit pada lag; belum stress test.
3. Persistensi JSON sinkron cukup untuk eksperimen 2–3 klien; belum crash mid-write fault injection, korupsi/migrasi, multi-process, backup, timeout auth, pembatasan akun abuse, encryption, TLS atau login aman. Token hanya untuk lingkungan tepercaya. Dilarang expose internet. Jangan klaim production security.
4. Atribusi di luar jendela tetap peka terhadap latensi. Perlu uji insentif, privasi, sengketa dan moderasi. Tidak ada akses monopolistik.
5. Ekonomi dan NPC tidak menyimulasikan kebutuhan nyata; sumber daya fixture per akun, courier visual. Crafting belum mini-game, merchant tidak berdagang dengan pemain. Konten lama 4.10–4.13 belum terhubung secara sistemik.
6. Bukti Chromium awal memakai set_content. Dua klien aplikasi lulus lewat HTTP dengan DOM simulasi. Browser asli untuk build terkini, perangkat fisik dan playtest manusia masih terbuka.

**Pilihan untuk tahap berikutnya** — [Unity 6 URP](../keputusan.md#arah-berikutnya--hulu-laren-3d) setelah 3–5 sesi pengamatan. Tidak ada perubahan lore, merek, monetisasi atau janji kapasitas.
