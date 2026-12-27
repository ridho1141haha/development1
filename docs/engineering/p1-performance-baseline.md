# Baseline Performa Windows D3D11 (`P1.1-009`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-009-performance`  
**Perangkat:** Lenovo ThinkPad T14 Gen 1 AMD (Ryzen 5 PRO 4650U, 24 GB RAM, AMD Radeon iGPU, Direct3D 11)  
**Artefak CSV:** `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\perf-p1.1-009-clean\`

---

## 1. Ringkasan `PERF-08` (10 Menit Waktu Nyata — `1600×900`, `Original`, `Uncapped`)
| Metrik | Hasil Aktual | Target Awal | Status |
| :--- | :---: | :---: | :---: |
| Durasi / Total Frame | `600 s` (`30 s` warm-up) / **`130.255` frame** | 10 menit nyata | ✅ |
| Average FPS | **`217,09 FPS`** (`4,606 ms`) | `≥ 75 FPS` | ✅ |
| Median (`P50`) / `P95` / `P99` | **`4,531 ms` / `6,246 ms` / `6,862 ms`** | `≤ 20 / 33,33 ms` | ✅ |
| Worst Frame | **`22,451 ms`** | investigasi `> 100 ms` | ✅ |
| Frame `> 33,33 ms` / `> 50 ms` / `> 100 ms` | **`0` / `0` / `0`** | `< 0,5%` | ✅ |
| Focus Lost | **`0`** | `0` | ✅ |

## 2. Frame Pacing `1600×900` Capped `60 FPS` (`30 s`)
- Average FPS: **`59,97 FPS`** | `P50`: **`16,667 ms`** | `P95`: **`16,692 ms`** | `P99`: **`16,923 ms`** | `Worst`: **`17,508 ms`**
- Stutter: **`0` frame `> 33,33 ms` / `> 50 ms` / `> 100 ms`**.

## 3. Matriks `PERF-01..PERF-07` Uncapped (`3` Resolusi)
- **`1280×720` (target ≥ 90 FPS):** `164,1–293,7 FPS` (`P50: 3,31–4,92 ms`, `P95: 5,31–8,66 ms`). *(Catatan jujur: 1 lonjakan startup `1,3–1,8 s` muncul hanya di 2 run pertama `720p-idle`/`720p-walk`, tidak berulang di 24 run berikutnya.)*
- **`1600×900` (target ≥ 75 FPS):** `184,3–224,4 FPS` (`P50: 4,07–4,89 ms`, `P95: 6,05–8,50 ms`, **`0` frame > 50 ms**).
- **`1920×1080` (target ≥ 60 FPS):** `145,3–195,4 FPS` (`P50: 5,13–6,54 ms`, `P95: 7,53–9,28 ms`, **`0` frame > 50 ms**).

## 4. Counter Rendering (`PERF-08` Checkpoints)
- **Main Thread:** `2,91–8,61 ms` | **Render Thread:** `UNAVAILABLE` | **GPU Frame Time:** `2,88–8,10 ms`
- **Draw Calls / Batches:** `37–72` | **SetPass Calls:** `33–51` | **Triangles:** `2.021–2.447` | **Vertices:** `5.725–6.577`
