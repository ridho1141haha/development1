# Benchmark HUD, Traversal Feedback & FX (`P1.1-008`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-008-hud-traversal`  
**Total Keseluruhan:** **`5.010 / 5.010 PASS`** | **GC Heap Input:** **`0 byte`** | **GC Heap FX Pool Tick:** **`0 byte`**

---

## 1. Rekapitulasi Suite Wajib (`5.010 / 5.010 PASS`)
| Suite | Target | Hasil | Catatan |
| :--- | :---: | :---: | :--- |
| Regresi `P1.1-007` (`REG` 180, `MOV` 450, `ROT` 150, `AIR` 450, `JMP` 900, `LAND` 180, `CAM` 900, `MOB` 900) | `4.110/4.110` | **`4.110/4.110 PASS`** | `0` regresi, `0` clipping, `0` double jump ilegal, `0` bukti palsu, `0` ownership bocor |
| `HUD-01..HUD-24` (`30/60/90 FPS` × `PC/Mobile` × `5` reps) | `720/720` | **`720/720 PASS`** | 3 mode HUD, `F3` toggle, banner fade/cooldown 60s, prioritas notifikasi, anti-spam 3s, traversal nyata |
| `FX-01..FX-12` (`30/60/90 FPS` × `5` reps) | `180/180` | **`180/180 PASS`** | Debu/batu, intensitas kecepatan, splash/ripple, discovery pulse, pool reuse/exhaustion, `0 byte` GC |
| **Total** | **`5.010/5.010`** | **`5.010/5.010 PASS`** | **0 kegagalan** |

## 2. Bukti CSV
- `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-008-hud-720.csv` (`720/720 PASS`)
- `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-008-fx-180.csv` (`180/180 PASS`)

## 3. Penyesuaian Uji yang Ditemukan Saat Validasi
1. `HUD-06`: Menambahkan satu `Tick(0.15f)` setelah transisi ke `FadeOut` agar `Alpha` terukur tepat di dalam fase fade-out (`< 1,0`).
2. `HUD-20`: Memperpanjang waktu tunggu jatuh dari `6` frame menjadi `fps / 2` frame sehingga karakter selesai menyentuh tanah pada `60` dan `90 FPS` (`sqrt(2*0,4/20) = 0,20 s`).

## 4. Batasan Visual / Runtime Screenshot
Pengujian otomatis berjalan pada mode PlayMode headless; hasil validasi visual runtime (`SS-01..SS-12`) bergantung pada ketersediaan grafis Windows/WSA pada mesin lokal dan dilaporkan terpisah dari kelulusan logika (`5.010/5.010`).
