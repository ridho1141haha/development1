# Arsitektur Third-Person Exploration Camera (`P1.1-006`)

**Tanggal:** 27 Desember 2026 | **Branch:** `agent/p1.1-006-camera`  
**Profil Default:** `Balanced` (`Follow 0,10 s`, `Vertical 0,14 s`, `CollisionRecovery 0,20 s`, `Distance 4,5 m`, `FOV 60°`)

---

## 1. Struktur Modul (`Raveldis.P1.Cam`)
1. **`CameraSettings.cs`** (`Assets/Raveldis/P1/Camera/CameraSettings.cs`)
   - Mendefinisikan `CameraProfileType` (`Responsive`, `Balanced`, `Smooth`), parameter framing (`DefaultDistance = 4,5 m`, `MinZoom = 2,0 m`, `MaxZoom = 7,0 m`, `PivotHeight = 1,35 m`, `FieldOfView = 60°`), batas pitch (`-35°` mendongak hingga `+65°` menunduk), sensitivitas terpisah PC vs Mobile, serta flag comfort `CAM-6` (seluruhnya `false`).
2. **`CameraCollisionSolver.cs`** (`Assets/Raveldis/P1/Camera/CameraCollisionSolver.cs`)
   - Menggunakan `Physics.SphereCastNonAlloc` (`radius = 0,20 m`, `padding = 0,08 m`) + pemeriksaan `Physics.OverlapSphereNonAlloc` dengan 6 iterasi binary search untuk menangani sudut sempit, lorong, dan langit-langit rendah tanpa alokasi heap (zero-GC).
   - Mengabaikan seluruh collider milik `ignoredRoot` (karakter pemain).
   - Melindungi `nearClipPlane (0,05 m)` dan mengizinkan jarak kolisi lebih dekat dari `MinZoom (2,0 m)` hingga `MinCollisionDistance (0,18 m)` saat dibutuhkan untuk mencegah clipping.
3. **`ThirdPersonCamera.cs`** (`Assets/Raveldis/P1/Camera/ThirdPersonCamera.cs`)
   - **CAM-1 (Follow):** Damping eksponensial independen FPS (`1 - exp(-dt / tau)`) dengan smoothing horizontal (`FollowSmoothing`) dan vertikal (`VerticalSmoothing`) terpisah, plus dead-snap `< 0,0004 m` untuk menghilangkan micro-jitter saat idle/berhenti. Dieksekusi di `LateUpdate()` setelah simulasi `CharacterMotor` di `Update()`.
   - **CAM-2 (Free Orbit):** Orbit horizontal 360° penuh melalui mouse drag kanan (PC) atau swipe area kanan (Mobile) tanpa memaksa rotasi tubuh karakter saat idle.
   - **CAM-3 (Collision):** Pull-in instan saat terhalang dinding/sudut/lorong/langit-langit, diikuti pemulihan halus berbasis `CollisionRecovery` saat penghalang hilang.
   - **CAM-4 (Jump Camera):** Menggunakan `JumpVerticalDeadband (0,35 m)` dan `JumpAirVerticalSmoothingMultiplier (2,2x)` saat melompat ke atas agar karakter dan batu pendaratan tetap terlihat jelas tanpa hentakan saat mendarat. Reset instan (`SnapToTarget`) saat respawn. Tidak ada auto-aim ke batu berikutnya.
   - **CAM-5 (Zoom):** Mouse scroll wheel (PC) dan 2-finger pinch-to-zoom area kanan (Mobile) pada `TouchInputReader` dengan pelacakan `PinchTouchId` terpisah agar tidak bentrok dengan joystick kiri (`LeftTouchId`), tombol lompat, maupun orbit satu jari (`RightTouchId`).
   - **CAM-6 (Comfort):** Camera shake, head bob, motion blur, dynamic FOV, auto recenter, camera roll, cinematic camera, dan lock-on combat seluruhnya dinonaktifkan secara eksplisit.

## 2. Profil Pembanding
| Parameter | `Responsive` | `Balanced` (Default) | `Smooth` |
| :--- | :---: | :---: | :---: |
| Follow smoothing (XZ) | `0,05 s` | `0,10 s` | `0,16 s` |
| Vertical smoothing (Y) | `0,08 s` | `0,14 s` | `0,22 s` |
| Collision recovery | `0,12 s` | `0,20 s` | `0,30 s` |
| Default distance / Min–Max | `4,5 m` (`2,0–7,0 m`) | `4,5 m` (`2,0–7,0 m`) | `4,5 m` (`2,0–7,0 m`) |
| Vertical FOV | `60°` | `60°` | `60°` |

## 3. Arena Pengujian Terisolasi (`CameraTestArena.cs`)
Ditempatkan pada koordinat offset `(400, 0, 0)` selama PlayMode test dan dibersihkan di `TearDown` — **0 perubahan pada geometri produksi Hulu Laren**. Berisi 6 zona uji: zona terbuka, dinding, sudut sempit 90°, pilar, lorong sempit (`1,8 m`), dan langit-langit rendah (`2,2 m`).
