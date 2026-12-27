# Sistem Notifikasi Modular (`P1.1-008`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-008-hud-traversal`

---

## 1. Hirarki Prioritas (`NotificationCategory`)
1. **Prioritas 1 — `Failure`:** Kegagalan & pemulihan penting (`"Jejak lintasan terputus."`, `"Jejak lintasan belum lengkap."`).
2. **Prioritas 2 — `Discovery`:** Penemuan & verifikasi lintasan (`"Lintasan baru berhasil dibuktikan."`, `"Lintasan dua arah terverifikasi."`).
3. **Prioritas 3 — `Environment`:** Informasi lingkungan & pijakan (`"Pijakan batu tercatat."`, `"Menyeberang melalui jembatan."`).
4. **Prioritas 4 — `Location`:** Nama lokasi (prioritas terendah).

## 2. Aturan Manajemen
- **Maksimal tampil simultan:** `2` notifikasi teks.
- **Maksimal antrean:** `6` notifikasi (terurut berdasarkan prioritas).
- **Deduplikasi:** Pesan identik ditekan selama `3,0 detik` untuk mencegah spam jatuh berulang.
- **Proteksi penemuan:** Notifikasi `Discovery` tidak pernah dihapus atau tergeser oleh notifikasi `Location`.
- **Pembersihan respawn:** `ClearExpiredForRespawn()` menghapus notifikasi `Environment`/`Location` kedaluwarsa sembari mempertahankan pesan kegagalan penting.
