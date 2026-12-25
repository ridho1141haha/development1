# Raveldis • Hulu Laren

[Petunjuk bermain](../../docs/gameplay/g10-vertical-slice.md) · [Uji pemain baru](../../docs/gameplay/g10-uji-pemain.md) · [Cakupan tes](../../docs/gameplay/g10-acceptance-report.md)

- Buka **standalone.html** dari salinan lokal. **Main lokal** menyimpan progres jika penyimpanan browser tersedia. **Uji pemain baru** memakai dunia sementara dan bisa mengekspor hasil sesi tanpa nama.
- Dari folder ini jalankan `node server.cjs` dengan Node.js 22+ tanpa paket npm. Buka [Hulu Laren](http://127.0.0.1:8787) di dua profil browser terpisah. Pilih **Masuk dunia bersama**. Gunakan localhost atau LAN tepercaya saja. Jangan publikasikan layanan ini ke internet.
- Untuk pengamat, gunakan commit `3cd8b90` untuk seluruh sesi pembuka. Buka [layar uji lokal](http://127.0.0.1:8787/#uji) sebelum memberikan perangkat ke pemain baru. Jangan commit catatan peserta, state dunia atau token.

## Menjalankan tes dari folder ini

```sh
node build.cjs
node tests/model.cjs
node tests/combat.cjs
node tests/early-network.cjs
node tests/network.cjs
node tests/fairness.cjs
node tests/latency.cjs
node tests/visit.cjs
node tests/client-http.cjs
```

Jalankan build sesudah mengubah CSS, halaman atau skrip bersama. Tes jaringan membuat proses server lokal dan penyimpanan sementara. Tes kunjungan dan klien memakai DOM simulasi. Bukti uji otomatis tersimpan di `evidence/`.

Uji tampilan terpisah memerlukan Python, Playwright dan Chromium. Jalankan `python -m pip install playwright`, `python -m playwright install chromium`, lalu `python tests/browser.py`. Variabel `CHROMIUM` bisa menunjuk executable yang sudah terpasang. Tes ini memuat HTML melalui `set_content`. Verifikasi penyimpanan asli, tata letak ponsel fisik dan dua pengguna manusia masih diperlukan.
