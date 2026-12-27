# Panduan Pengujian Regresi Otomatis Raveldis P1

## 1. Masalah yang Diselesaikan
Memastikan setiap refactor atau perubahan mekanik di Raveldis tidak merusak kontrol keyboard, mouse, multitouch, penyeberangan jembatan/batu, pemulihan jatuh, maupun kesetaraan fisika lompatan.

## 2. Alasan Pemilihan Pendekatan
Menggunakan **Unity Test Framework (`1.6.0`)** + **`InputTestFixture` (`Unity.InputSystem.TestFramework`)** dengan `Time.captureFramerate = 60` (deterministik 16,67 ms/frame) agar pengujian dapat berjalan cepat dan berulang di `-batchmode -nographics`.

## 3. Cakupan Suite Pengujian
- **`HuluLarenP1ModularEquivalenceTests.cs`:**
  - `REG-01` (Keyboard 4 arah), `REG-03` (Kamera + gerak), `REG-04` (Gerak + lompat), `REG-05` & `REG-06` (Jembatan 2 arah), `REG-07` & `REG-08` (Batu 2 arah), `REG-09` (Pemulihan jatuh), `REG-10` (Reset bukti lintasan) — masing-masing 10 percobaan (`90` percobaan).
  - `PhysicsEquivalence_234JumpSweep` — `234` kombinasi offset/kecepatan/FPS/arah dengan assert persis (`172 PASS_STONE`, `48 TOO_SHORT`, `14 OVERSHOOT`).
- **`HuluLarenP1MultitouchTests.cs`:**
  - `REG-02` (Virtual touchscreen), `REG-11` (Joystick + kamera), `REG-12` (Joystick + lompat), `REG-13` (3 jari simultan), `REG-14` (Lepas 1 jari), `REG-15` (Focus loss), `REG-16` (Pemulihan fokus) — masing-masing 10 percobaan (`70` percobaan).
- **Total Regresi Terisolasi:** **160 percobaan `REG-01`–`REG-16` + 234 percobaan kesetaraan fisika.**

## 4. Contoh Penggunaan
```powershell
Unity.exe -runTests -batchmode -nographics -projectPath unity\Raveldis -testPlatform PlayMode -testResults results.xml
```

## 5. Alternatif yang Dipertimbangkan
- **ADB `input swipe` untuk multitouch:** Tidak mendukung 2 jari serentak, sehingga WSA ADB difokuskan untuk verifikasi render, shader, dan smoke test Android, sementara multitouch 2–3 jari diuji lewat `InputTestFixture`.

## 6. Keterbatasan
- `REG-17` & `REG-18` (integrasi UGUI `EventSystem` aktif dengan multitouch UI) dicatat sebagai *technical debt* untuk diselesaikan saat tombol UI UGUI dibangun di P1.1-007.
- Pengujian otomatis tidak menggantikan evaluasi kenyamanan bermain (*human game feel*) oleh pemain manusia.

## 7. Cara Menjalankan Pengujian
Jalankan perintah Unity CLI di atas atau buka **Window → General → Test Runner → PlayMode → Run All** di Unity Editor `6000.0.85f2`.
