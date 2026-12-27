# Arsitektur Modular Raveldis P1 (`HuluLarenP1`)

## 1. Masalah yang Diselesaikan
Pada baseline P1 (`v0.1.0-p1`), seluruh logika graybox Hulu Laren berada di dalam satu berkas monolitik `HuluLarenP1.cs` (195 baris) yang mencampur pembuatan dunia, pembacaan input keyboard/mouse/sentuh, fisika karakter, orbit kamera, pelacakan penyeberangan, respawn, dan HUD. Struktur tersebut cepat menjadi sulit dirawat ketika fase P1.1 menambahkan *acceleration*, *air control*, *camera smoothing*, dan *floating joystick*.

## 2. Alasan Pemilihan Pendekatan
Kami memisahkan tanggung jawab menjadi modul C# polos (*plain C# classes* + satu `readonly struct`) dengan referensi dependensi eksplisit dari koordinator tunggal `HuluLarenP1.cs` (94 baris, mempertahankan berkas & GUID asli agar scene `HuluLarenP1.unity` tidak kehilangan referensi). Pendekatan ini sengaja menghindari DI framework, global event bus, atau ECS agar mudah dipelajari dan di-debug.

## 3. Struktur & Aliran Data per Frame

```text
HuluLarenP1 (Koordinator Lifecycle)
  ├── World/Windmill.Tick(dt)
  ├── Input/PlayerInputReader.ReadFrame()  ──► Core/PlayerInputFrame (struct)
  │     └── Input/TouchInputReader.Read()
  ├── Camera/ThirdPersonCamera.ApplyLook(input.Look)
  ├── Character/CharacterMotor.Step(in input, yaw, dt)  ◄── Character/MovementSettings
  ├── Traversal/RespawnController.CheckAndHandleFall()
  ├── Traversal/CrossingTracker.EvaluateGround()
  ├── Camera/ThirdPersonCamera.UpdateTransform(position)
  └── UI/DebugHUD.Draw(crossing, respawn)
```

## 4. Contoh Penggunaan
Scene `HuluLarenP1.unity` cukup memiliki satu `Empty GameObject` (`HuluLarenP1Root`) dengan komponen `HuluLarenP1`. Seluruh subsistem diinisialisasi otomatis di `Start()` dan dibersihkan di `OnDestroy()`.

## 5. Alternatif yang Dipertimbangkan
- **Multi-MonoBehaviour per subsistem:** Ditolak pada tahap P1.1-002 karena menambah risiko urutan `Update()` antar-komponen dan memecah referensi scene.
- **ScriptableObject untuk `MovementSettings`:** Ditunda ke P1.1-003 bila diperlukan preset ganda; `[Serializable] class` sudah cukup dapat dikonfigurasi di Inspector tanpa menambah aset `.meta` baru.

## 6. Keterbatasan
- `GrayboxWorld` masih membuat primitif kubus saat runtime (sesuai batas graybox P1).
- `DebugHUD` masih memakai `OnGUI`; pemisahan gameplay HUD dijadwalkan di P1.1-008.

## 7. Cara Menjalankan Pengujian
```powershell
Unity.exe -runTests -batchmode -nographics -projectPath unity\Raveldis -testPlatform PlayMode
```
