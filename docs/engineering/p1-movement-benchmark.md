# Benchmark Ground Movement Raveldis (`P1.1-003`)

**Tanggal:** 27 Desember 2026 | **Branch:** `agent/p1.1-003-ground-movement`  
**Total Uji Otomatis:** **450/450 `MOV-01`–`MOV-15` PASS** | **160/160 `REG-01`–`REG-16` Legacy PASS** | **3×234 Jump Sensitivity**

---

## 1. Hasil Benchmark 450 Percobaan (`MOV-01`–`MOV-15`, 30/60/90 FPS)

Bukti CSV: `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-003-movement-benchmark.csv`

| Profil @ FPS | `t90` Jog (ms) | `t100` Jog (ms) | Waktu Berhenti (ms) | Jarak Pengereman (m) | Reversal 180° (ms) |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **Responsive @ 30 FPS** | 200,0 | 200,0 | 166,7 | 0,27 | 300,0 |
| **Responsive @ 60 FPS** | 183,3 | 200,0 | 150,0 | 0,31 | 300,0 |
| **Responsive @ 90 FPS** | 177,8 | 200,0 | 155,6 | 0,32 | 300,0 |
| **Weighted @ 30 FPS** | 266,7 | 300,0 | 266,7 | 0,47 | 433,3 |
| **Weighted @ 60 FPS** | 266,7 | 300,0 | 250,0 | 0,51 | 450,0 |
| **Weighted @ 90 FPS** | 266,7 | 300,0 | 244,4 | 0,53 | 444,4 |

- **Seluruh 15 skenario (`MOV-01`–`MOV-15`):** **30/30 PASS** masing-masing (**450/450 = 100%**).
- **Konsistensi antar-FPS:** Selisih maksimum waktu respons lintas 30/60/90 FPS adalah **`22,2 ms`** (jauh di bawah batas target `<= 50 ms`).
- **Penyimpangan kecepatan maksimum & diagonal:** `<= 1%` (`0` *drift* setelah berhenti, `<= 0,01 m/s`).
- **Joystick deadzone (`MOV-11`) & Sprint hysteresis (`MOV-12`):** `30/30 PASS`.
- **Reset momentum respawn (`MOV-13`) & focus loss (`MOV-14`):** `30/30 PASS`.

---

## 2. Perbandingan 234 Skenario Jump Sensitivity (Sprint Nonaktif)

| Profil | Total | `PASS_STONE` | `FAIL_TOO_SHORT` | `FAIL_OVERSHOOT` | Tingkat Keberhasilan |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **`Legacy` (Kontrol)** | 234 | **172** | 48 | 14 | **73,5%** *(0 diff vs baseline P1)* |
| **`Responsive` (Default)** | 234 | **191** | 15 | 28 | **81,6%** *(+8,1%)* |
| **`Weighted`** | 234 | **192** | 14 | 28 | **82,1%** *(+8,6%)* |

### Analisis Dampak Momentum terhadap Lompatan
- Pada uji kecepatan `60%` dan `80%` (input terputus-putus / *duty-cycle*), keberadaan *deceleration* pada `Responsive` dan `Weighted` mempertahankan momentum horizontal lebih halus sehingga kegagalan kurang jauh (*too short*) turun drastis dari **48 → 14–15**.
- Sebaliknya, pada kecepatan penuh dekat tepi bank, momentum membuat kegagalan *overshoot* meningkat dari **14 → 28**. Hal ini akan ditangani secara terarah di `P1.1-004` (*air control*) dan `P1.1-005` (*jump sensitivity & landing*).

## 3. Rekomendasi Profil Default
**`Responsive`** direkomendasikan sebagai profil default karena memberikan *snappiness* manuver 180° (`300 ms`) dan jarak pengereman presisi (`0,31 m` @ 60 FPS) yang ideal untuk *action RPG* sekaligus meningkatkan keberhasilan lompatan menjadi **81,6%**, sementara **`Weighted`** tetap tersedia di `MovementSettings` untuk perbandingan *human playtest*.
