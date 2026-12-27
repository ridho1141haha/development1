# Desain & Verifikasi Layout Responsif Mobile (`P1.1-007`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-007-mobile-controls`  
**Bukti CSV:** `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\p1.1-007-layout-24.csv`

---

## 1. Mekanisme Responsif
- Menggunakan UGUI `CanvasScaler` mode `ScaleWithScreenSize`, referensi `1920×1080`, `matchWidthOrHeight = 0,5`.
- Seluruh kontrol diletakkan di dalam container `SafeArea` yang disinkronkan terhadap `Screen.safeArea` **hanya saat tidak ada sentuhan aktif** sehingga posisi tombol tidak pernah bergeser mendadak di tengah sentuhan.
- Target cakupan visual idle kontrol (joystick + tombol lompat, terpisah dari debug HUD): **maksimal `15%` luas layar**.

## 2. Daftar 8 Resolusi × 3 Mode Safe Area (`24/24 PASS`)
| Resolusi | Target | Mode Safe Area | Hasil Geometris |
| :--- | :--- | :--- | :---: |
| `844×390` | Layar kecil (regresi P0-A) | `None / LeftNotch / RightNotch` | `PASS (3/3)` |
| `1280×720` | Entry-level | `None / LeftNotch / RightNotch` | `PASS (3/3)` |
| `1600×900` | WSA surface | `None / LeftNotch / RightNotch` | `PASS (3/3)` |
| `1920×1080` | Full HD (referensi) | `None / LeftNotch / RightNotch` | `PASS (3/3)` |
| `2340×1080` | Smartphone panjang | `None / LeftNotch / RightNotch` | `PASS (3/3)` |
| `2400×1080` | Samsung Galaxy A05s | `None / LeftNotch / RightNotch` | `PASS (3/3)` |
| `2560×1600` | Tablet landscape | `None / LeftNotch / RightNotch` | `PASS (3/3)` |
| `2048×1536` | Tablet 4:3 landscape | `None / LeftNotch / RightNotch` | `PASS (3/3)` |

*Catatan:* Pengujian di atas merupakan verifikasi geometris UI terotomasi (batas safe area, nol overlap antar kontrol, cakupan `<= 15%`). Evaluasi kenyamanan visual & jangkauan ibu jari manusia tetap memerlukan playtest perangkat.
