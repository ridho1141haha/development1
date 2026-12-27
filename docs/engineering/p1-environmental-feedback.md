# Efek Umpan Balik Lingkungan Berbasis Pool (`P1.1-008`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-008-hud-traversal`

---

## 1. Pool Teralokasi Awal (`FeedbackPool.cs`)
- Kapasitas awal: `24` quad ringan teralokasi di `Start()` memakai satu material bersama dan `MaterialPropertyBlock` (tanpa alokasi material per partikel).
- **Zero runtime `Instantiate`/`Destroy`** setelah warm-up; saat kapasitas penuh, slot tertua didaur ulang secara aman (`RecycleCount++`).
- **`FeedbackPool.Tick()`:** **`0 byte`** alokasi heap pasca warm-up (diverifikasi oleh `FX-12`).
- Pembersihan otomatis saat `OnDisable()` dan respawn (`discoveryFx.Clear()`).

## 2. Jenis Efek
1. **`LandingFeedback.cs`:** Debu tanah (`GroundDust`) dan kontak batu (`StoneContact`) hanya pada transisi `JustLanded`, tidak berulang saat diam. Intensitas dihitung dari kecepatan vertikal sesaat sebelum kontak (`InverseLerp(0,5..10,0)` → `0,25..1,0`).
2. **`WaterFeedback.cs`:** Percikan air (`WaterSplash`) dan riak lingkaran meluas (`WaterRipple`) pada permukaan sungai (`y = -0,60 m`) di titik jatuh XZ.
3. **`DiscoveryFeedback.cs`:** Pulse emas tipis (`#D8B875`) berdurasi `0,85 s` tanpa kilatan layar penuh dan tanpa camera shake.
4. **Integritas Fisika:** Tidak mengubah collider, jarak batu, gravitasi, ataupun waktu respawn.
