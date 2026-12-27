# Benchmark Third-Person Camera (`P1.1-006`)

**Tanggal:** 27 Desember 2026 | **Branch:** `agent/p1.1-006-camera`  
**Bukti CSV:** `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-006-camera-900.csv`  
**Ringkasan:** **`900 / 900 PASS`** (`20` skenario × `3` profil × `3` FPS × `5` pengulangan) | **Clipping:** **`0`**

---

## 1. Perbandingan Metrik per Profil (`300` Percobaan / Profil)

| Metrik | `Responsive` | `Balanced` (Default) | `Smooth` |
| :--- | :---: | :---: | :---: |
| Kelulusan (`CAM-01..CAM-20`) | **`300 / 300`** | **`300 / 300`** | **`300 / 300`** |
| Total Clipping (`CAM-01..20`) | **`0`** | **`0`** | **`0`** |
| Cross-FPS Follow Lag (`30/60/90 FPS`) | `0,321 / 0,275 / 0,261 m` | `0,526 / 0,483 / 0,470 m` | `0,712 / 0,671 / 0,657 m` |
| Cross-FPS Spread (`CAM-20`) | **`0,060 m`** | **`0,056 m`** | **`0,055 m`** |
| Collision Recovery (`CAM-13`, ke `4,25 m`) | `333,3 ms` (`333,3–333,3`) | `570,4 ms` (`566,7–577,8`) | `870,4 ms` (`866,7–877,8`) |
| Jarak Tarik Kolisi (Wall / Corner / Corridor / Ceiling) | `0,64 / 1,09 / 0,68 / 0,81 m` | `0,64 / 1,09 / 0,68 / 0,81 m` | `0,64 / 1,09 / 0,68 / 0,81 m` |
| Redaman Vertikal Lompat (`CAM-14`, `camDy / playerDy`) | `0,26 m / 1,09 m` (`24%`) | `0,20 m / 1,09 m` (`18%`) | `0,15 m / 1,09 m` (`14%`) |
| Stabilitas Pendaratan Max Step Y (`CAM-15`) | `0,0324 m` | `0,0216 m` | `0,0127 m` |
| Idle Jitter Max (`CAM-01`) | `0,0000 m` | `0,0000 m` | `0,0000 m` |
| Sudden Stop Settle Jitter Max (`CAM-03`) | `0,0000 m` | `0,0000 m` | `0,0009 m` |

## 2. Daftar Skenario Terverifikasi (`CAM-01..CAM-20`)
- `CAM-01` Idle stability (`45/45`) | `CAM-02` Forward movement (`45/45`) | `CAM-03` Sudden stop (`45/45`) | `CAM-04` Reversal 180° (`45/45`)
- `CAM-05` Orbit 360° tanpa rotasi tubuh (`45/45`) | `CAM-06` Pitch limits `-35°..+65°` (`45/45`)
- `CAM-07` Minimum zoom `2,0 m` (`45/45`) | `CAM-08` Maximum zoom `7,0 m` (`45/45`)
- `CAM-09` Wall collision (`45/45`, 0 clip) | `CAM-10` Corner collision (`45/45`, 0 clip) | `CAM-11` Narrow corridor (`45/45`, 0 clip) | `CAM-12` Low ceiling (`45/45`, 0 clip)
- `CAM-13` Collision recovery (`45/45`) | `CAM-14` Jump ascent damping (`45/45`) | `CAM-15` Landing stability (`45/45`) | `CAM-16` Respawn instant reset (`45/45`)
- `CAM-17` Touch orbit + pinch-to-zoom (`45/45`) | `CAM-18` Move + orbit + jump 3 jari (`45/45`) | `CAM-19` Focus loss recovery (`45/45`) | `CAM-20` Frame-rate consistency (`45/45`)

## 3. Rekomendasi Profil Default
**`Balanced`** (`Follow 0,10 s`, `Vertical 0,14 s`, `CollisionRecovery 0,20 s`) dipertahankan sebagai profil default: memberikan pemulihan kolisi natural (~`570 ms`), redaman lompatan ideal (`0,20 m` vs `1,09 m` tinggi lompat), `0,0000 m` jitter saat idle & berhenti mendadak, serta konsistensi antar-FPS (`spread 0,056 m`).
