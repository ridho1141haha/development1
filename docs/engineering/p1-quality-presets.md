# Eksperimen Quality Preset (`P1.1-009`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-009-performance`  
**Resolusi Uji:** `1600×900` (`PERF-08 Mixed`, `uncapped`, `3 s` warm-up + `15 s` aktif, **aset URP asli tidak diubah di disk**)

---

## 1. Perbandingan Runtime Preset
| Preset | Konfigurasi (`RenderScale / ShadowDist / MSAA`) | Avg FPS | `P50` | `P95` | `P99` | Worst | `> 50 ms` |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **`Original`** | Aset URP asli (`PC_RPAsset`, SSAO Off) | **`185,68`** | `4,813 ms` | `8,335 ms` | `8,961 ms` | `22,583 ms` | `0` |
| **`Low`** | `0,75 / 20 m / MSAA Off / HDR Off` | **`252,69`** | `3,607 ms` | `5,693 ms` | `6,265 ms` | `15,633 ms` | `0` |
| **`Medium`** | `0,90 / 35 m / MSAA 2× / HDR Off` | **`179,57`** | `5,026 ms` | `8,378 ms` | `9,000 ms` | `50,130 ms` | `1` |
| **`High`** | `1,00 / 50 m / MSAA 4× / HDR Off` | **`168,90`** | `5,781 ms` | `6,966 ms` | `7,701 ms` | `35,953 ms` | `0` |

## 2. Catatan
- Seluruh preset eksperimen dijalankan melalui instance clone runtime (`Object.Instantiate(urp)`) di `QualityPresetExperiment.cs`; GUID aset URP asli di `Assets/Settings/` tetap utuh.
- Penetapan preset final ditunda hingga review `P1.1-010` sesuai instruksi Technical Lead.
