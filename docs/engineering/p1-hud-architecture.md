# Arsitektur HUD (`P1.1-008`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-008-hud-traversal`  
**Mode Default:** `Player` | **Toggle Debug (Windows):** `F3`

---

## 1. Tiga Mode HUD (`HUDMode`)
1. **`Player` (Default):** Pengalaman bermain normal — menampilkan Location Banner sementara (`HULU LAREN / Gerbang Gandum`), notifikasi penemuan/traversal/kegagalan, serta kontrol mobile (`MobileControlsUI`). **0 informasi teknis.**
2. **`Minimal`:** Eksplorasi bersih — mempertahankan kontrol mobile dan umpan balik penting, menyembunyikan banner lokasi dekoratif. **0 informasi teknis.**
3. **`Debug` (`F3`):** Diagnostik lengkap oleh `DebugHUD.cs` (file & GUID asli dipertahankan) — FPS/frame time, posisi XYZ, kecepatan H/V, `Grounded`/`JustLanded`, profil movement/air/jump/camera, coyote time & jump buffer, status `CrossingTracker`, jumlah jatuh, magnitude joystick `%`, serta kepemilikan touch ID aktif.

## 2. Palet Visual Sementara (Anime-Painterly Fantasy)
| Elemen | Hex |
| :--- | :---: |
| Background transparan | `#17252B` |
| Teks utama | `#F1EAD7` |
| Teks sekunder | `#B7C7C5` |
| Aksen penemuan (`◆`) | `#D8B875` |
| Aksen keberhasilan (`●`) | `#83B6A1` |
| Aksen peringatan (`▲`) | `#D99A76` |

## 3. Perbandingan HUD Lama vs Baru
| Aspek | HUD Lama (`P1.0–P1.1-007`) | HUD Baru (`P1.1-008`) |
| :--- | :--- | :--- |
| Pemisahan player vs debug | Satu `GUI.Box` teks mentah di atas | Terpisah: `Player` / `Minimal` / `Debug (F3)` |
| Kotak `"Lompat"` IMGUI | Kotak persegi abu-abu di pojok kanan | Dihapus; digantikan tombol lingkaran `MobileControlsUI` |
| Penanda status | Teks & warna tunggal | Simbol geometris (`◆/●/▲/·`) + garis aksen + teks |
| Nama wilayah | Teks statis `"Gerbang Gandum"` | `LocationBanner` (FadeIn 350ms → Hold 2,2s → FadeOut 600ms, cooldown 60s) |
| Anti-quest-marker | Tidak ada notifikasi kontekstual | Event `CrossingTracker` murni tanpa panah/glow/angka progres |
