# Stabilitas Memori 10 Menit (`P1.1-009`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-009-performance`  
**Bukti CSV:** `D:\Raveldis-Reports\AG-20261226-1435\P1-Closure\perf-p1.1-009-clean\900p-perf08-10min-stability-memory.csv`

---

## 1. Checkpoint `PERF-08` (`1600×900`, `Original`, `600 s` Aktif)
| Checkpoint | Elapsed | Total Alloc | Total Reserved | Mono Used | GC Alloc/Frame | GC (0/1/2) | GameObject Count |
| :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| `post_warmup` | `0 s` | `76,39 MB` | `206,89 MB` | `5,50 MB` | `594 B` | `27/27/27` | `43` |
| `min_1` | `60 s` | `76,42 MB` | `208,89 MB` | `5,32 MB` | `528 B` | `35/35/35` | `42` |
| `min_3` | `180 s` | `76,45 MB` | `208,89 MB` | `5,25 MB` | `594 B` | `53/53/53` | `43` |
| `min_5` | `300 s` | `76,45 MB` | `208,89 MB` | `5,50 MB` | `528 B` | `70/70/70` | `42` |
| `min_7` | `420 s` | `76,58 MB` | `208,89 MB` | `5,39 MB` | `528 B` | `87/87/87` | `42` |
| `min_10` / `end` | `600 s` | **`76,58 MB`** | **`208,89 MB`** | **`5,63 MB`** | **`528 B`** | `114/114/114` | **`42`** |

## 2. Evaluasi Stabilitas
- **Pertumbuhan `Total Allocated` (10 menit):** `+0,19 MB` (**`+0,25%`**, jauh di bawah ambang `10%`).
- **Pertumbuhan `Total Reserved`:** mendatar di **`208,89 MB`** sejak menit ke-1.
- **Pertumbuhan `Mono Used`:** `+0,13 MB` (**`+2,4%`**), stabil tanpa tren naik tak terbatas.
- **Pertumbuhan `GameObject`:** **`43 → 42`** (**0 kebocoran objek**).
- **GC Alloc/Frame (seluruh loop gameplay):** stabil di **`528–594 byte/frame`** (sangat kecil dan datar; berasal dari overhead internal UI/input/string di development build — dicatat untuk evaluasi optimasi mendatang tanpa memanggil `GC.Collect()`).
