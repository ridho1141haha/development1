# Umpan Balik Traversal Anti-Quest-Marker (`P1.1-008`)

**Tanggal:** 28 Desember 2026 | **Branch:** `agent/p1.1-008-hud-traversal`

---

## 1. Sumber Kebenaran Tunggal
`TraversalFeedbackUI.cs` hanya membaca event per-frame dari `CrossingTracker.cs` (`JustCrossed`, `CrossedWithProof`, `CrossedViaBridge`, `JustEnteredStone`, `JustEnteredIsland`, `JustLostProof`). **UI tidak pernah menentukan keberhasilan atau kegagalan lintasan.**

## 2. Pemetaan Kejadian ke Respons Pemain
| Kejadian (`CrossingTracker`) | Kategori / Prioritas | Pesan & Efek |
| :--- | :---: | :--- |
| Mendarat sah di batu (`JustEnteredStone`) | Environment (3) / Success (`●`) | `"Pijakan batu tercatat."` + `StoneContact` FX |
| Terjatuh ke sungai (`Falls++`) | Failure (1) / Warning (`▲`) | `"Jejak lintasan terputus."` (jika ada bukti parsial) atau `"Terjatuh ke sungai."` + splash & ripple |
| Berhasil menyeberang via batu (1 arah) | Discovery (2) / Discovery (`◆`) | `"Lintasan baru berhasil dibuktikan."` + pulse emas |
| Berhasil memverifikasi arah sebaliknya | Discovery (2) / Discovery (`◆`) | `"Lintasan dua arah terverifikasi."` + pulse emas |
| Menyeberang via jembatan | Environment (3) / Neutral (`·`) | `"Menyeberang melalui jembatan."` |
| Tiba di seberang tanpa bukti lengkap | Failure (1) / Warning (`▲`) | `"Jejak lintasan belum lengkap."` |

## 3. Larangan Pemberian Solusi (Dipatuhi)
Tidak ada panah menuju batu berikutnya, garis lintasan otomatis, batu menyala sebelum ditemukan, indikator `1/3, 2/3, 3/3`, lingkaran pendaratan prediktif, petunjuk koordinat lompat, quest marker di atas kincir, ataupun auto-navigation.
