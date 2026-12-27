# Metodologi Pengukuran Performa (`P1.1-009`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-009-performance`  
**Mode Pengukuran:** Standalone Windows x64 (`Direct3D 11`), Deep Profiling **Nonaktif**, `Time.captureFramerate = 0`, `vSyncCount = 0`, bukan `-nographics`.

---

## 1. Perbedaan Harness Regresi vs Profiling Standalone
- **Regresi PlayMode (`5.010/5.010`):** Memakai `Time.captureFramerate` pada Editor headless untuk reproduksibilitas fisika & input. Tidak digunakan untuk angka FPS/frame time.
- **Profiling Performa (`P1.1-009`):** Dijalankan pada executable standalone `RaveldisP1.exe` menggunakan waktu frame nyata (`Time.unscaledDeltaTime`), buffer praalokasi (`FrameTimeSampler` kapasitas `180.000` sampel, zero GC), dan penulisan CSV **hanya setelah sesi selesai**.

## 2. Pengaktifan CLI
```powershell
RaveldisP1.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 `
  -raveldisBenchmark -raveldisScenario mixed -raveldisPreset original `
  -raveldisCapFps 0 -raveldisWarmup 30 -raveldisDuration 600 `
  -raveldisRunTag 900p-perf08-10min-stability -raveldisReportDir <dir> -raveldisQuitOnDone
```
Pengambilan screenshot runtime (`SS-01..SS-12`) menggunakan sesi terpisah (`-raveldisCaptureScreenshots`) agar I/O gambar tidak mencemari data frame time.

## 3. Catatan Durasi & Counter
- `PERF-01..07` dijalankan pada 3 resolusi (`720p`, `900p`, `1080p`) dengan `3 s` warm-up + `10 s` aktif per skenario (`uncapped`).
- Eksperimen preset (`Original`/`Low`/`Medium`/`High`) dijalankan pada `900p` (`3 s` warm-up + `15 s` aktif).
- Uji frame pacing `60 FPS` (`900p`) dijalankan `3 s` warm-up + `30 s` aktif.
- **`PERF-08` (Mixed Stability):** dijalankan penuh **`30 s` warm-up + `600 s` aktif (10 menit waktu nyata)** dengan pencatatan checkpoint memori pada `post_warmup`, `min_1`, `min_3`, `min_5`, `min_7`, dan `min_10` (`end`).
- Counter `ProfilerRecorder` yang tidak tersedia pada build/driver dilaporkan sebagai **`UNAVAILABLE`**, bukan `0`.
