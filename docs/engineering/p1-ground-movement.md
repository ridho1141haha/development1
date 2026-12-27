# Ground Movement Raveldis (`P1.1-003`)

## 1. Masalah yang Diselesaikan
Pada baseline P1 (`Legacy`), kecepatan horizontal berubah instan dari `0` ke `4,7 m/s` dan berhenti instan ke `0`. Hal tersebut terasa kaku untuk game *action RPG*, tidak memiliki mode *walk* untuk presisi di tepi batu, serta belum memiliki *deadzone* maupun *sprint hysteresis* pada joystick analog.

## 2. Mekanisme Teknis
- **State Machine Ringan (`GroundMovementState`):** `Idle`, `Walking`, `Jogging`, `Sprinting` — terpisah dari status `IsGrounded` / airborne.
- **Velocity Integration (`Vector3.MoveTowards`):**
  - Input nol atau target lebih lambat dari kecepatan saat ini → gunakan `Deceleration`.
  - `Vector3.Dot(horizontalVelocity, targetVelocity) < 0` (berbalik arah) → gunakan `DirectionReversal` agar manuver 180° terasa tajam tanpa meluncur.
  - Selain itu → gunakan `Acceleration`.
- **Keyboard:** `WASD` (Jog `4,7 m/s`), `Left Ctrl + WASD` (Walk `1,8 m/s`, diprioritaskan bila ditekan bersama `Left Shift`), `Left Shift + WASD` (Sprint `6,2 m/s` saat `EnableSprint = true`). Vektor arah dinormalisasi agar diagonal tidak lebih cepat.
- **Analog Joystick (`TouchInputReader` + `CharacterMotor`):**
  - `0–0,12`: *deadzone* (`Idle`, `0 m/s`).
  - `0,12–0,40`: transisi kontinu `0 → 1,8 m/s` (`Walking`).
  - `0,40–0,89` (atau `1,0` bila sprint nonaktif): transisi kontinu `1,8 → 4,7 m/s` (`Jogging`).
  - `>= 0,90`: masuk `Sprinting` (`6,2 m/s` bila sprint aktif); keluar sprint hanya saat turun di bawah `0,78` (*hysteresis* mencegah kedipan status).
- **Reset Momentum Aman:** `ResetMomentum()` mengosongkan `horizontalVelocity`, `analogSprintActive`, dan `jumpBuffer` pada respawn, `OnApplicationFocus(false)`, dan `OnDisable()`.

## 3. Frame-Rate Independence
Integrasi `Vector3.MoveTowards(..., rate * dt)` menggunakan `dt = Mathf.Min(Time.deltaTime, 0.05f)` tanpa bergantung pada jumlah frame. Hasil pengujian lintas `30 / 60 / 90 FPS` menunjukkan selisih waktu respons jauh di bawah batas toleransi `<= 50 ms`.
