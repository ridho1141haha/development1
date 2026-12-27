# Catatan & Batasan Diketahui — Mobile Controls (`P1.1-007`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-007-mobile-controls`

1. **Verifikasi Virtual Touchscreen ≠ Kenyamanan Ibu Jari Manusia:**
   - Lulusnya `MOB-01..30` dan `REG-17`/`REG-18` membuktikan ketepatan logika kepemilikan jari, deadzone, normalisasi, dan ketahanan `EventSystem`, tetapi belum menggantikan playtest ergonomis pada layar sentuh fisik.
2. **Halaman Settings Runtime Belum Dibuat:**
   - Konfigurasi mode joystick (`Floating`/`Fixed`), preset sensitivitas (`Low`/`Normal`/`High`), multiplier X/Y, `InvertY`, dan `PinchSensitivity` sudah siap di `MobileControlSettings`, tetapi antarmuka menu Settings lengkap belum masuk ruang lingkup `P1.1-007`.
3. **Instalasi Android QA APK (`com.raveldis.hulularen.qa`) Menunggu Izin Pemilik:**
   - APK QA ARM64 IL2CPP terpisah disiapkan untuk dapat dipasang berdampingan tanpa menimpa APK lama, tetapi instalasi ke WSA tidak dijalankan sebelum pemilik memberikan izin eksplisit.
4. **Umpan Balik Visual Dunia & Traversal (`P1.1-008`):**
   - `DebugHUD` sementara tetap terpisah di bagian atas layar. Perbaikan HUD eksplorasi, tanda visual injakan batu, dan umpan balik kehilangan bukti lintasan dijadwalkan pada `P1.1-008`.
