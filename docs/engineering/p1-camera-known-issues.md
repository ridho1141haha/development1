# Catatan & Batasan Diketahui — Third-Person Camera (`P1.1-006`)

**Tanggal:** 27 Desember 2026 | **Branch:** `agent/p1.1-006-camera`

1. **Pinch-to-Zoom pada Layar Kecil / Multitouch Ekstrem (`P1.1-007`):**
   - Implementasi `PinchTouchId` di `TouchInputReader` saat ini mengikat jari kedua di separuh kanan layar (di luar area tombol lompat pojok kanan bawah) untuk pinch-to-zoom tanpa mengganggu `LeftTouchId` (joystick).
   - Validasi ergonomis penuh terhadap UGUI button aktif (`REG-17`/`REG-18` dengan `EventSystem` aktif) dijadwalkan pada tahap **`P1.1-007` (Mobile Controls)**.
2. **Transparansi / Fade Karakter pada Jarak Sangat Dekat (`< 0,5 m`):**
   - Ketika kamera tertarik sangat dekat di sudut sempit atau lorong (`0,64–0,81 m`), `CameraCollisionSolver` mencegah clipping terhadap geometri dan melindungi `nearClipPlane (0,05 m)`. Belum ada shader fade-out pada mesh karakter jika jarak kolisi ekstrem mendekati `MinCollisionDistance (0,18 m)` — dapat ditambahkan di fase visual/polish bila diperlukan.
3. **Sensitivitas Mouse & Touch belum memiliki Menu UI Runtime:**
   - Parameter `MouseLookSensitivity`, `TouchLookSensitivity`, `MouseZoomSensitivity`, dan `TouchPinchZoomSensitivity` sudah dipisahkan di `CameraSettings`, namun slider pengaturan runtime akan diintegrasikan pada tahap UI/HUD (`P1.1-008`).
4. **Efek Comfort `CAM-6` Dinonaktifkan:**
   - Camera shake, head bob, motion blur, dynamic FOV, auto recenter, camera roll, cinematic camera, dan lock-on combat sengaja dimatikan di `P1.1-006` sesuai arahan Technical Lead hingga uji kenyamanan kamera dasar oleh pemilik selesai.
