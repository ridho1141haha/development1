# Benchmark Mobile Controls & Regresi Penuh (`P1.1-007`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-007-mobile-controls`  
**Total Keseluruhan:** **`4.110 / 4.110 PASS`** | **Layout Responsif:** **`24 / 24 PASS`** | **Alokasi Heap Input:** **`0 byte` (300 frame pasca warm-up)**

---

## 1. Rekapitulasi Suite Wajib (`4.110 / 4.110 PASS`)
| Suite | Target | Hasil | Catatan |
| :--- | :---: | :---: | :--- |
| `REG-01..18` | `180/180` | **`180/180 PASS`** | Termasuk `REG-17` (`10/10`) & `REG-18` (`10/10`) dengan `EventSystem` + `InputSystemUIInputModule` aktif (`0` exception) |
| `MOV-01..15` | `450/450` | **`450/450 PASS`** | `MOV-11`/`MOV-12` diperbarui memakai `JoystickMaxDisplacementPx` (`90` unit UI) |
| `ROT-01..10` | `150/150` | **`150/150 PASS`** | `ROT-07` diperbarui memakai `JoystickMaxDisplacementPx` |
| `AIR-01..15` | `450/450` | **`450/450 PASS`** | Nol perubahan fisika udara |
| `JMP-01..15` | `900/900` | **`900/900 PASS`** | `IllegalDoubleJumps = 0` |
| `LAND-01..12` | `180/180` | **`180/180 PASS`** | `FalseProofs = 0` |
| `CAM-01..20` | `900/900` | **`900/900 PASS`** | `Clips = 0`, spread lintas FPS `0,055–0,060 m` |
| `MOB-01..30` | `900/900` | **`900/900 PASS`** | `2` mode (`Floating`/`Fixed`) × `3` FPS (`30/60/90`) × `5` pengulangan, `LeakedOwnership = 0` |
| **Total** | **`4.110/4.110`** | **`4.110/4.110 PASS`** | **0 kegagalan** |

## 2. Pengujian Tambahan & Bukti CSV
- **Mobile 900 Trials:** `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-007-mobile-900.csv`
- **REG-17 / REG-18 (EventSystem Aktif):** `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-007-reg17-18.csv`
- **Layout Responsif (8 Resolusi × 3 Mode Safe Area):** `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-007-layout-24.csv` (`24/24 PASS`, cakupan idle `<= 15%`)
- **Audit GC Heap Jalur Input (`PlayerInputReader.ReadFrame()`):** `60` frame warm-up → `300` frame pengukuran = **`0 byte`** alokasi heap.

## 3. Bug Nyata yang Ditemukan & Diperbaiki Saat Validasi
1. **`Screen.safeArea` di konstruktor field MonoBehaviour:** Dipindahkan dari konstruktor `TouchInputReader()` ke `SetSettings()`/`Start()`/`Read()`.
2. **`MOB-15` (lompatan kamera `95,33°` pasca-pinch):** `suppressOrbitDeltaOnce` sebelumnya langsung dikonsumsi di frame pelepasan jari pinch. Diperbaiki dengan flag `pinchReleasedThisFrame` sehingga frame gerak pertama pasca-pinch benar-benar diredam (`jump <= 0,1°`, **`900/900 PASS`**).
3. **`REG-17`/`REG-18` duplikasi `EventSystem`:** Fixture kini memastikan tepat satu `EventSystem` aktif dengan `InputSystemUIInputModule` (`20/20 PASS`, `0` exception).
