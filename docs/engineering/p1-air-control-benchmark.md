# Benchmark Rotasi & Air Control Raveldis (`P1.1-004`)

**Tanggal:** 27 Desember 2026 | **Branch:** `agent/p1.1-004-rotation-air-control`  
**Total Uji Otomatis:** **150/150 `ROT-01`–`ROT-10`** | **450/450 `AIR-01`–`AIR-15`** | **1.170 Jump Sensitivity** | **160/160 Legacy `REG`** | **450/450 `MOV`**

---

## 1. Hasil Benchmark Rotasi (`ROT-01`–`ROT-10`, 150 Percobaan)
- **Status:** **`150 / 150 PASS` (100%)** pada `30 / 60 / 90 FPS` (konfigurasi `Responsive + BalancedAir`).
- Kesalahan sudut akhir `<= 1°`, 0 jitter pada deadzone (`0,08`), 0 rotasi otomatis saat kamera berputar dalam kondisi idle (`ROT-06`), rotasi udara mematuhi batas `270°/s` tanpa *snap* instan (`ROT-08`), dan reset orientasi respawn lulus `100%` (`ROT-10`).
- Bukti CSV: `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-004-rotation-benchmark.csv`.

## 2. Hasil Benchmark Air Control (`AIR-01`–`AIR-15`, 450 Percobaan)
- **Status:** **`450 / 450 PASS` (100%)** pada `BalancedAir` & `AgileAir` lintas `30 / 60 / 90 FPS`.
- Terverifikasi: pelestarian momentum lepas landas (`AIR-02`), pengereman bertahap saat input dilepas (`AIR-03`, `AIR-04`), pengereman input berlawanan (`AIR-05`), koreksi lateral 45°/90° (`AIR-06`, `AIR-07`), kamera tanpa drift lateral (`AIR-08`), batas kecepatan anti-eksploitasi *air-strafe* (`AIR-15 <= 4,75 m/s`), dan reset fokus/respawn (`AIR-13`, `AIR-14`).
- Bukti CSV: `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-004-air-benchmark.csv`.

## 3. Perbandingan 1.170 Skenario Jump Sensitivity (Input Konstan)

| Konfigurasi | Total | `PASS_STONE` | `TOO_SHORT` | `OVERSHOOT` | Tingkat Keberhasilan |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **`Legacy + LegacyAir`** *(baseline)* | 234 | **172** | 48 | 14 | **73,5%** *(identik baseline)* |
| **`Responsive + LegacyAir`** | 234 | **192** | 14 | 28 | **82,1%** |
| **`Responsive + BalancedAir`** *(default)* | 234 | **186** | 10 | 38 | **79,5%** |
| **`Responsive + AgileAir`** | 234 | **190** | 8 | 36 | **81,2%** |
| **`Weighted + BalancedAir`** | 234 | **188** | 12 | 34 | **80,3%** |

## 4. Uji Penyelamatan Overshoot via Pelepasan Input di Udara (`MidAirReleaseOvershootSave`)
Menguji tolakan dari zona overshoot (`offset +0,4 / +0,5 / +0,6 m` pada `100%` speed, `60 FPS`, Utara) ketika pemain **melepas tombol `W` segera setelah lepas landas**:

| Profil Udara | Berhasil Mendarat di Batu | Analisis |
| :--- | :---: | :--- |
| **`LegacyAir`** | **0 / 3** (`0%`) | `Deceleration = 32 m/s²` di udara mengerem terlalu keras sehingga jatuh terlalu pendek. |
| **`BalancedAir`** *(Rekomendasi)* | **3 / 3** (**`100%`**) | `AirDeceleration = 6 m/s²` memperlambat momentum secara ideal sehingga seluruh 3 lompatan overshoot berhasil mendarat tepat di batu! |
| **`AgileAir`** | **0 / 3** (`0%`) | `AirDeceleration = 9 m/s²` masih terlalu kuat mengerem saat input dilepas langsung. |

## 5. Rekomendasi Profil Default
**`Responsive + BalancedAir`** direkomendasikan sebagai konfigurasi default Raveldis: seluruh `150/150` uji rotasi dan `450/450` uji air control lulus, kegagalan *too short* turun drastis dari `48 → 10`, dan menjadi satu-satunya profil yang menyelamatkan **`3/3 (100%)`** skenario overshoot ketika pemain melepas input di udara.
