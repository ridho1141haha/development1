# Fisika Gerak & Lompatan Raveldis P1

## 1. Masalah yang Diselesaikan
Menjaga perilaku fisika gerak, gravitasi, *coyote time*, dan *jump buffer* tetap **100% setara** antara implementasi monolitik P1 dan arsitektur modular P1.1-002, sekaligus menyediakan dasar kuantitatif untuk tuning *game feel* di P1.1-003 s.d. P1.1-005.

## 2. Alasan Pemilihan Pendekatan
Seluruh konstanta dikumpulkan dalam `Character/MovementSettings.cs` dan dieksekusi oleh `Character/CharacterMotor.cs` dengan urutan operasi identik terhadap baseline:
1. Clamp `dt = Mathf.Min(Time.deltaTime, 0.05f)`.
2. Perbarui `jumpBuffer` (`0,12 s`) dan `coyoteTime` (`0,09 s`).
3. Stabilisasi vertikal di tanah (`-2 m/s`).
4. Eksekusi lompatan (`6,8 m/s`) jika `buffered > 0 && grace > 0`.
5. Terapkan gravitasi (`20 m/s²`) dan `CharacterController.Move(...)` dengan kecepatan `4,7 m/s`.

## 3. Analisis Fisika Baseline (234 Skenario)
- **Waktu udara teoretis:** `t = 2 * 6,8 / 20 = 0,68 detik`.
- **Jarak lompat horizontal penuh:** `d = 4,7 * 0,68 = 3,20 meter`.
- **Hasil Sweep 234 Skenario (`offset -0,6..+0,6 m`, speed `60%/80%/100%`, `30/60/90 FPS`, Utara/Selatan):**
  - `60%` speed: `36/78` (`46,2%`) — `42` terlalu pendek.
  - `80%` speed: `76/78` (`97,4%`) — `2` terlalu pendek, `0` overshoot.
  - `100%` speed: `60/78` (`76,9%`) — `4` terlalu pendek, `14` overshoot (mulai offset `>= +0,4 m` dari optimal `±5,80`).
  - Konsistensi FPS: `30 FPS = 56/78`, `60 FPS = 58/78`, `90 FPS = 58/78`.

## 4. Contoh Penggunaan
`motor.Step(in input, orbitCamera.Yaw, dt);` dipanggil setelah kamera memproses `look` dan sebelum `RespawnController` mengecek jatuh (`y < -0,85`).

## 5. Alternatif yang Dipertimbangkan
- **Rigidbody 3D:** Ditolak untuk karakter third-person graybox karena `CharacterController` lebih deterministik untuk *step offset* (`0,2 m`) dan pijakan batu kecil.

## 6. Keterbatasan
- Belum ada *acceleration/deceleration* atau *air control* (dijadwalkan di P1.1-003 dan P1.1-004).

## 7. Cara Menjalankan Pengujian
Jalankan `HuluLarenP1ModularEquivalenceTests.PhysicsEquivalence_234JumpSweep` dan bandingkan CSV keluaran baris demi baris dengan `P1-Jump-Sensitivity.csv`.
