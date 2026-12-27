# Arsitektur Kepemilikan Jari & Multitouch (`P1.1-007`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-007-mobile-controls`

---

## 1. Peran Jari (`TouchRole`)
Setiap sentuhan yang masuk pada fase `Began` langsung ditempatkan ke salah satu dari 16 slot struct tetap (`TouchSlot[16]`) dengan peran yang terkunci hingga `Ended` atau `Canceled`:
- **`Jump`**: Sentuhan dimulai di dalam radius sentuh tombol lompat (`164` unit UI). Memicu satu permintaan lompat (`jumpPressed = true`). Menahan tombol tidak memicu auto-jump dan tidak memutar kamera.
- **`Movement`**: Sentuhan pertama di separuh kiri `SafeArea`. Tetap memiliki kendali joystick walaupun jari digeser ke separuh kanan layar. Tidak dapat direbut oleh jari kedua.
- **`CameraOrbit`**: Sentuhan pertama di separuh kanan `SafeArea` (di luar tombol lompat). Menggeser melewati tombol lompat **tidak** memicu lompatan.
- **`CameraPinch`**: Sentuhan kedua yang memenuhi syarat di separuh kanan `SafeArea` saat `CameraOrbit` aktif. Jari `Movement` tidak pernah ikut dianggap sebagai pinch.
- **`Unassigned`**: Sentuhan tambahan yang tidak memenuhi syarat (mis. jari kiri kedua) diabaikan tanpa mengganggu peran aktif.

## 2. Transisi & Pengamanan
- **Pinch → Orbit:** Saat jari `CameraPinch` dilepas, flag `pinchReleasedThisFrame` mencegah `suppressOrbitDeltaOnce` dikonsumsi pada frame pelepasan yang sama, lalu melewati satu frame gerak pertama pasca-pinch agar sudut kamera tidak melompat.
- **Orbit dilepas saat Pinch aktif:** Jari `CameraPinch` dipromosikan menjadi `CameraOrbit` dengan `suppressOrbitDeltaOnce = true`.
- **Focus Loss / Pause / Cancel:** `OnApplicationFocus(false)` dan `OnApplicationPause(true)` memanggil `ResetInput()` yang membersihkan seluruh 16 slot, `Stick`, dan momentum karakter.
- **Touch ID Reuse:** Pencarian dan pembersihan slot dilakukan ketat per `touchId` pada setiap `Ended`/`Canceled` sehingga ID yang digunakan ulang pada sentuhan berikutnya mendapat peran baru secara bersih.
- **Zero-GC Path:** Pembacaan `FingerTouch.activeTouches` dan pemrosesan slot di `TouchInputReader.Read()` tidak melakukan alokasi heap per frame (`0 byte` terukur pada 300 frame setelah warm-up).
