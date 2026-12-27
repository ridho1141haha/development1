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
