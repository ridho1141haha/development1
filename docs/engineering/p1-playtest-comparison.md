# Panduan Perbandingan Playtest Manusia — Build A vs Build B (`P1.1-005`)

**Tujuan:** Memberikan dua build Windows x64 (dan satu APK Android ARM64 Kandidat B) agar pemilik (Ridho) dapat membandingkan langsung kenyamanan *game feel* selama 5–10 menit sebelum masuk ke `P1.1-006` (Kamera).

## Konfigurasi Build
| Build | Profil | Lokasi Output |
| :---: | :--- | :--- |
| **Build A (Referensi P1.1-004)** | `Responsive + BalancedAir + Baseline` (`Coyote 90 ms`, `Buffer 120 ms`) | `D:\Raveldis-Builds\P1.1-004\Windows\run-20261227-161513-1258f2\RaveldisP1.exe` |
| **Build B (Kandidat P1.1-005)** | `Responsive + BalancedAir + Forgiving` (`Coyote 110 ms`, `Buffer 140 ms` + deteksi landing normal atas `>= 0,70`) | `D:\Raveldis-Builds\P1.1-005\Windows\...` |
| **Android APK (Kandidat B)** | `Responsive + BalancedAir + Forgiving` (ARM64 IL2CPP Landscape) | `D:\Raveldis-Builds\P1.1-005\Android\...` |

## Checklist Evaluasi 5–10 Menit untuk Pemilik
1. **Gerak Dasar (`WASD`, `Left Ctrl` walk):** Apakah start/stop terasa pas atau terlalu berat/licin?
2. **Arah Hadap & Indikator (`FaceMarker`):** Apakah orientasi tubuh mudah dibaca saat berbelok dan melompat?
3. **Jalur Batu & Koreksi Udara:** Coba lompat dari dekat tepi bank lalu lepas `W` di udara — apakah mudah mendarat di batu?
4. **Perbandingan Timing (Build A vs Build B):** Apakah lompatan di tepi (*coyote 110 ms*) dan lompatan beruntun (*buffer 140 ms*) di Build B terasa lebih responsif daripada Build A?
