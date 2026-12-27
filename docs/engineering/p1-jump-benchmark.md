# Benchmark Jump Sensitivity, Mid-Air Correction & Full Traversal (`P1.1-005`)

**Tanggal:** 27 Desember 2026 | **Branch:** `agent/p1.1-005-jump-landing`  
**Ringkasan Regresi:** `900/900 JMP` (`0` illegal double jump) | `180/180 LAND` (`0` false proof) | `40/40 Full Traversal` (`10/10` semua rute & arah)

---

## 1. E3 — Jump Sensitivity Sweep 4 Profil Udara (`936` Percobaan, Input Konstan)
Bukti CSV: `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-005-jump-936.csv`

| Profil Udara (`Responsive` Ground) | Total | `PASS_STONE` | `TOO_SHORT` | `OVERSHOOT` | Keberhasilan |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **`SoftAir`** (`8 / 5 / 8`) | 234 | **186** | 10 | 38 | **79,5%** |
| **`BalancedAir`** (`8 / 6 / 8`, default) | 234 | **186** | 10 | 38 | **79,5%** |
| **`BalancedPlus`** (`8 / 7,5 / 8`) | 234 | **180** | 16 | 38 | **76,9%** |
| **`AgileAir`** (`12 / 9 / 12`) | 234 | **190** | 8 | 36 | **81,2%** |

---

## 2. E4 — Mid-Air Correction Sweep (`360` Percobaan — Pelepasan Input `0/50/100/150/200 ms`)
Menguji tolakan dari zona overshoot (`+0,4 / +0,5 / +0,6 m`, `100%` speed, `30/60/90 FPS`, Utara & Selatan) saat pemain melepas tombol gerak di udara (bandingkan dengan kontrol input terus ditahan = **0/90** berhasil):  
Bukti CSV: `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-005-midair-360.csv`

| Profil Udara | Diselamatkan (`SAVED`) | `TOO_SHORT` | `OVERSHOOT` | Tingkat Penyelamatan |
| :--- | :---: | :---: | :---: | :---: |
| **`SoftAir`** (`Decel 5`) | **72 / 90** | 18 | 0 | **80,0%** |
| **`BalancedAir`** (`Decel 6`) | **72 / 90** | 18 | 0 | **80,0%** |
| **`BalancedPlus`** (`Decel 7,5`) | **68 / 90** | 22 | 0 | **75,6%** |
| **`AgileAir`** (`Decel 9`) | **54 / 90** | 36 | 0 | **60,0%** |

---

## 3. E5 — Full Traversal Tanpa Teleportasi (`Responsive + BalancedAir + Forgiving`)
- **Jalur Batu Selatan → Utara:** **`10 / 10 PASS`** (`"Lintasan terbukti ke utara"`)
- **Jalur Batu Utara → Selatan:** **`10 / 10 PASS`** (`"Lintasan terbukti ke selatan"`)
- **Jembatan Selatan → Utara:** **`10 / 10 PASS`** (`"Jembatan aman. Tanpa bukti batu."`)
- **Jembatan Utara → Selatan:** **`10 / 10 PASS`** (`"Jembatan aman. Tanpa bukti batu."`)

## 4. Kesimpulan Kandidat Terbaik P1.1-005
**`Responsive + BalancedAir + Forgiving`** (`Coyote 110 ms`, `JumpBuffer 140 ms`, `AirAccel 8 / AirDecel 6 / AirRev 8`) dipilih sebagai **Kandidat B**: mempertahankan tingkat penyelamatan overshoot tertinggi (**`80,0%` = 72/90**), lulus **`40/40`** full traversal, **`180/180`** landing (`0` bukti palsu), dan **`900/900`** jump timing (`0` double jump ilegal).

---

## 5. P1.1-005A — Validasi Final & Audit Metode Benchmark (Analog Kontinu vs Duty-Cycle)

### A. Verifikasi Terisolasi `JMP-04` / `JMP-05` (`900/900 PASS`)
Harness `JMP-04` dan `JMP-05` dipindahkan ke platform uji terisolasi pada ketinggian `y = 10,5 m` (ruang jatuh `11,35 m` di atas batas respawn produksi `-0,85 m`, tanpa mengubah parameter produksi). Hasil membuktikan **`900/900 PASS`** (`IllegalDoubleJumps = 0`, `falls = 0` saat input diberikan) tepat sebelum dan sesudah batas coyote:
- **`Baseline` / `TimingB` (`90 ms`):** 30 FPS (`66,7 ms` lulus / `100,0 ms` diblok), 60 FPS (`83,3 ms` / `100,0 ms`), 90 FPS (`88,9 ms` / `100,0 ms`).
- **`TimingA` / `Forgiving` (`110 ms`):** 30 FPS (`100,0 ms` lulus / `133,3 ms` diblok), 60 FPS (`100,0 ms` / `116,7 ms`), 90 FPS (`100,0 ms` / `111,1 ms`).

### B. Regresi Penuh (`2.290 / 2.290 PASS`)
`REG-01..16` (`160/160`), `MOV-01..15` (`450/450`), `ROT-01..10` (`150/150`), `AIR-01..15` (`450/450`), `JMP-01..15` (`900/900`), `LAND-01..12` (`180/180`) — **0 kegagalan**.

### C. Perbandingan Benchmark: Duty-Cycle Historis vs Analog Kontinu (`BalancedAir`, 234 Percobaan)
Bukti CSV Analog Kontinu: `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-005a-jump-analog-234.csv`

| Magnitude / Kecepatan | Duty-Cycle Historis (`PASS / SHORT / OVER`) | Analog Kontinu (`PASS / SHORT / OVER`) | Catatan Perbedaan |
| :--- | :---: | :---: | :--- |
| **60%** | `70/78` (`2` / `6`) | `36/78` (`42` / `0`) | Duty-cycle berosilasi di ~3,6 m/s; analog 60% murni stabil di `2,77 m/s` (lebih pendek secara fisik). |
| **80%** | `60/78` (`2` / `16`) | **`74/78`** (`4` / `0`) | Analog 80% (`3,73 m/s`) stabil tanpa pulsa sehingga akurat (**94,9%**). |
| **100%** | `56/78` (`6` / `16`) | **`64/78`** (`0` / `14`) | Analog 100% (`4,70 m/s`) tidak terganggu pemotongan fase frame (**82,1%**). |
| **Total (234)** | **`186/234` (`79,5%`)** | **`174/234` (`74,4%`)** | Konsistensi antar-FPS Analog Kontinu: **30 FPS = `58/78`**, **60 FPS = `58/78`**, **90 FPS = `58/78`** (**0 variansi fase FPS**). |
