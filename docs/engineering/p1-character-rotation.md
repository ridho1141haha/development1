# Rotasi Karakter & Indikator Orientasi Raveldis (`P1.1-004`)

## 1. Masalah yang Diselesaikan
Pada graybox P1, karakter berupa balok merah simetris yang tidak berputar mengikuti arah gerak, sehingga pemain kesulitan membaca arah hadap tubuh karakter saat diam maupun bermanuver. Selain itu, rotasi tubuh tidak boleh terikat langsung ke kamera agar memutar kamera saat diam tidak ikut memutar tubuh karakter.

## 2. Pemisahan Orientasi Visual vs Arah Velocity
- **`CharacterRotation.cs`** hanya memutar child `BodyVisual` (yang memuat `Coat` + `FaceMarker` tanpa collider), **terpisah sepenuhnya** dari `CharacterController`, `CharacterMotor.HorizontalVelocity`, dan `ThirdPersonCamera.Yaw`.
- Dengan pemisahan ini, rotasi visual tubuh **tidak pernah** mengubah lintasan fisik atau collider karakter.

## 3. Parameter & Perilaku
- **Kecepatan Rotasi (`Quaternion.RotateTowards` — frame-rate independent):**
  - `Walk`: `420°/s` | `Jog`: `540°/s` | `Sprint`: `420°/s` | `Air`: `270°/s` (`BalancedAir`) / `360°/s` (`AgileAir`).
- **Anti-Jitter & Idle:** Jika kecepatan horizontal `< 0,10 m/s`, orientasi terakhir dipertahankan tanpa rotasi otomatis saat kamera diputar.
- **Respawn:** `ResetFacing(isNorth)` mengarahkan karakter ke sisi tujuan (`0°` dari selatan ke utara, `180°` dari utara ke selatan).
- **Indikator Orientasi (`FaceMarker`):** Penanda kontras kecil di bagian depan atas tubuh tanpa collider, dapat dimatikan via `MovementSettings.ShowOrientationIndicator`.
