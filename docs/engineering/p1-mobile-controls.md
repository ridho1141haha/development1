# Kontrol Mobile & Antarmuka Sentuh (`P1.1-007`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-007-mobile-controls`  
**Mode Default:** `Floating` analog joystick + `Normal` camera touch sensitivity (`1,00×`)

---

## 1. Struktur Modul
1. **`MobileControlSettings.cs`** (`Assets/Raveldis/P1/Input/MobileControlSettings.cs`)
   - Menyimpan mode joystick (`Floating` default / `Fixed`), deadzone (`0,12`), parameter ukuran referensi `1920×1080`, preset sensitivitas kamera (`Low = 0,70×`, `Normal = 1,00×`, `High = 1,35×`), multiplier horizontal/vertikal terpisah, `InvertY`, dan `PinchSensitivity`.
2. **`TouchInputReader.cs`** (`Assets/Raveldis/P1/Input/TouchInputReader.cs`)
   - Pembaca sentuhan berbasis `EnhancedTouch` dengan 16 slot struct tetap (zero heap allocation per frame setelah warm-up) dan kepemilikan jari eksplisit (`TouchRole`).
3. **`MobileControlsUI.cs`** (`Assets/Raveldis/P1/UI/MobileControlsUI.cs`)
   - Canvas UGUI landscape (`ScaleWithScreenSize`, `1920×1080`, `matchWidthOrHeight = 0,5`) dengan container `SafeArea`, sprite lingkaran dan ikon panah naik prosedural orisinal, tanpa aset eksternal dan dengan `raycastTarget = false` pada elemen visual.

## 2. Spesifikasi Visual (`1920×1080`)
- **Floating Analog Joystick (Kiri Bawah):** Outer radius `110`, thumb radius `46`, max displacement `90`, opacity idle `25%` / aktif `60%`, fade `120 ms`. Indikator radial halus di `80%` sweet-spot, intensitas penuh di `100%`, **tanpa angka % pada UI normal** (`ShowDebugMagnitude = false`), dan **tidak** mengunci input di `80%`.
- **Jump Button (Kanan Bawah):** Visual diameter `140`, area sentuh lingkaran `164`, opacity idle `45%` / ditekan `85%`, skala ditekan `0,92`, durasi animasi `80 ms` (animasi tidak menunda input lompatan).
- **Camera Gesture & Pinch:** Area kanan layar. Normalisasi delta sentuh terhadap `min(Screen.width, Screen.height)` sehingga kecepatan putar konsisten di berbagai resolusi.
- **Ruang Lingkup:** Tidak menambahkan tombol combat, inventory, skill, atau menu MMORPG. Kontrol Windows (keyboard & mouse) tetap dipertahankan.
