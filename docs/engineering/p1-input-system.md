# Sistem Input Raveldis P1 (Keyboard, Mouse & Multitouch)

## 1. Masalah yang Diselesaikan
Proyek Raveldis menargetkan **Windows (Keyboard + Mouse)** dan **Android (Multitouch)** secara bersamaan. Tantangan utamanya adalah menjaga pelacakan *finger ID* terpisah untuk joystick kiri, kamera kanan, dan tombol lompat pojok kanan bawah tanpa kebocoran input saat satu jari dilepas atau aplikasi kehilangan fokus.

## 2. Alasan Pemilihan Pendekatan
- **`Core/PlayerInputFrame` (`readonly struct`):** Membawa `Move`, `Look`, dan `JumpPressed` sebagai *value type* sehingga **0 alokasi heap** per frame di jalur *movement*.
- **`Input/TouchInputReader`:** Menggunakan Unity Input System `EnhancedTouch` dengan pasangan siklus hidup seimbang `OnEnable() -> Enable()` dan `OnDisable() -> Disable()`.
- **`Input/PlayerInputReader`:** Menggabungkan input WASD/Spasi, klik-kanan mouse delta (`* 0.16f`), dan vektor stik sentuh (`Vector2.ClampMagnitude(..., 1f)`).

## 3. Aliran Data
1. `Keyboard.current` → vektor `move` + `jump` (`spaceKey.wasPressedThisFrame`).
2. `Mouse.current` (saat `rightButton.isPressed`) → `look = delta * 0.16f`.
3. `TouchInputReader.Read()` → iterasi `Touch.activeTouches`:
   - `x > 0.78*W && y < 0.28*H` pada fase `Began` → `jump = true`.
   - `x < 0.5*W` → mengikat `LeftTouchId` & `origin` untuk stik (`radius = 0.14*H`).
   - `x >= 0.5*W` → mengikat `RightTouchId` untuk orbit kamera (`delta * 110 / H`).
   - `Ended`/`Canceled` → melepas hanya `fingerId` terkait.
4. `OnApplicationFocus(false)` → memanggil `Reset()` agar stik, finger ID, dan *jump buffer* kembali nol.

## 4. Contoh Penggunaan
`PlayerInputFrame frame = inputReader.ReadFrame();` dipanggil tepat sekali pada awal `HuluLarenP1.Update()`.

## 5. Alternatif yang Dipertimbangkan
- **Legacy `Input.GetTouch`:** Ditolak karena proyek menggunakan Unity 6 New Input System (`activeInputHandler: 1`).
- **InputActionMap penuh:** Akan dievaluasi pada P1.1-007 saat tombol UI dan rebinding ditambahkan.

## 6. Keterbatasan
- Pada Unity Test Framework `InputTestFixture`, pemanggilan `BeginTouch(..., queueEventOnly: false)` memicu `InputSystem.Update()` terlalu dini sebelum `MonoBehaviour.Update()` membaca `TouchPhase.Began`. Pengujian otomatis wajib memakai `queueEventOnly: true`.
- Integrasi dengan UGUI `EventSystem` aktif pada skenario multitouch (REG-17/18) masih dicatat sebagai *technical debt* untuk P1.1-007.

## 7. Cara Menjalankan Pengujian
Jalankan `HuluLarenP1MultitouchTests` (`REG-02` & `REG-11`–`REG-16`, 70 percobaan) melalui Unity Test Runner PlayMode.
