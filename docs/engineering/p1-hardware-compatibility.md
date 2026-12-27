# Kompatibilitas Perangkat Keras (`P1.1-009`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-009-performance`

---

## 1. Perangkat Pengembangan Utama (Windows)
- **Model:** Lenovo ThinkPad T14 Gen 1 AMD (`20UES1K600`)
- **CPU:** AMD Ryzen 5 PRO 4650U (6C / 12T)
- **GPU:** AMD Radeon Integrated (`ID=0x1636`, Driver `31.0.21923.11000`)
- **RAM:** 24 GB DDR4-3200
- **Graphics API:** Direct3D 11 (`Feature Level 11_1`)
- **Engine:** Unity `6000.0.85f2` LTS (URP `17.0.4`, RenderGraph aktif)
- **Status:** **Sangat Memadai** untuk pengembangan & pengujian graybox (`145–294 FPS` uncapped lintas `720p–1080p`, `59,97 FPS` stabil pada cap 60 FPS).

## 2. Target Kompatibilitas Android
| Lingkungan | Status | Catatan |
| :--- | :---: | :--- |
| **WSABuild (`2407.40000.4.0`, ARM64 translasi)** | `BLOCKED_WSA_OFFLINE` pada sesi ini | Terinstal (`Status: Ok`), namun port loopback `127.0.0.1:58526` menolak koneksi (`10061`). Performa WSA tetap dicatat terpisah bila aktif karena overhead virtualisasi/translasi `libhoudini`. |
| **Samsung Galaxy A05s (`SM-A057F`, Android 15)** | **Tidak diakses (ditunda)** | Sesuai kebijakan proyek (`physical_device_access: false`). Build ARM64 IL2CPP terverifikasi `0` error. |
