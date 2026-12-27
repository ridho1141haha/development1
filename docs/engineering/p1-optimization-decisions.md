# Keputusan Optimasi Terukur (`P1.1-009`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-009-performance`

---

## 1. Perbaikan Nyata yang Ditemukan Lewat Profiling & Screenshot Runtime
1. **`ScreenSpaceAmbientOcclusion` (URP `PC_Renderer.asset`)**
   - **Gejala:** Pada standalone Windows D3D11, `ScreenSpaceAmbientOcclusion` melempar error di setiap frame (*"Couldn't find the required resources for the ScreenSpaceAmbientOcclusion render feature"*), memunculkan Development Console, dan memutus tampilan 3D Hulu Laren.
   - **Perbaikan:** Menonaktifkan fitur (`m_Active: 0`) di `PC_Renderer.asset` tanpa mengubah GUID aset.
   - **Hasil Sesudah:** **0 error** di Development Console, seluruh dunia 3D + bayangan tampil tajam, dan FPS naik ke **184–224 FPS (900p uncapped)** / **59,97 FPS rock-solid (`P95 = 16,69 ms`, `0` frame > 33 ms) pada cap 60 FPS**.
2. **Tinggi Kotak `DebugHUD` (`SS-11`)**
   - **Gejala:** Baris paling bawah (`Touch: ...`) terpotong akibat word-wrap pada baris profil.
   - **Perbaikan:** Mengubah tinggi kotak dari `6,5×` menjadi `8,2×` font size.
3. **Referensi Assembly `Raveldis.P1.asmdef`**
   - Menambahkan `Unity.RenderPipelines.Core.Runtime` dan `Unity.RenderPipelines.Universal.Runtime` untuk `QualityPresetExperiment`.

## 2. Optimasi yang Tidak Diperlukan Saat Ini
Karena graybox pada ThinkPad T14 sudah berjalan **145–195 FPS (1080p)**, **184–224 FPS (900p)**, dan **164–294 FPS (720p)** dengan **0 alokasi heap** pada pembacaan input dan `FeedbackPool.Tick()`, tidak ada refactor optimasi prematur yang dilakukan terhadap sistem gerak, kamera, mobile controls, atau HUD. Ruang performa yang sangat besar ini disimpan untuk aset 3D, vegetasi, animasi, dan pencahayaan di fase berikutnya.
