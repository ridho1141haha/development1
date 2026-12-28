# Raveldis P1.2 RC2 • Paket playtest

Dari root repositori, gunakan Python 3.11+ tanpa dependensi tambahan. Tujuan harus baru. Skrip tidak mengubah keluaran Unity.

```powershell
python -B -m unittest discover -s tools/playtest
python -B tools/playtest/package_rc2.py ../releases/P1.2-RC2 ../releases/P1.2-RC2-Playtest
```

Sumber berupa Windows/rc2-final dan Android/rc2-final/Raveldis.apk. Kirim hanya paket untuk platform pemain. Simpan subfolder Pendamping untuk fasilitator. Periksa SHA256SUMS.txt setelah menyalin. Verifikasi ZIP memeriksa struktur, berkas wajib, jalur ganda, folder DoNotShip dan CRC. Verifikasi ini tidak menguji tanda tangan atau kompatibilitas perangkat Android.

## Verifikasi lokal 28 Desember 2026

Basis d0c9764, tag v0.1.2-p1.2. Delapan tes pemeriksa lulus. APK sama dengan sumber dan tidak dijalankan di Android. ZIP Windows diekstrak terpisah. Dua pengujian Mixed, Original, D3D11 keluar dengan kode 0, tanpa kehilangan fokus dan tanpa exception tercatat.

| Run | Resolusi | Pemanasan | Durasi | Frame | P95 ms | P99 ms | Maks ms | >33 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| RC2_PACK | 960×540 | 2 s | 15 s | 4753 | 3.182 | 4.339 | 3379.396 | 1 |
| RC2_REPEAT | 1600×900 | 5 s | 35 s | 10268 | 4.622 | 5.495 | 16.146 | 0 |

Lonjakan pertama terjadi pada indeks 0 sesudah pemanasan. Pengulangan mengubah resolusi dan durasi pemanasan. Penyebab belum terisolasi. Catat jeda saat masuk dunia dalam playtest. Simpan laporan mentah di luar Git.
