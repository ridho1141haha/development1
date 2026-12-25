# Hulu Laren • Uji pembuka dengan 3–5 pemain

[versi uji 8ccfcc3](https://github.com/ridho1141haha/development1/blob/8ccfcc322ff0f2f74eee1b67684bf592414c0001/prototipe/laren/standalone.html) · [Desain pembuka G2](g2-15-menit-pertama.md) · [Uji G10](g10-acceptance-report.md) · [Roadmap](../roadmap.md)

**Pertanyaan tunggal** — apakah pemain melihat kejanggalan, membentuk dugaan lalu mengujinya sebelum mendapat petunjuk solusi? Catat tindakan dan ucapan. Tujuan kedua adalah pengamatan pendukung. Menekan E di dekat titik awal, mengumpulkan XP atau menyebut rencana sesudah sesi belum membuktikan inisiatif.

Gunakan **ya** bila tindakan dan penjelasan pemain menunjukkan penyelidikan mandiri, **tidak** bila kesempatan ada tetapi ia tidak mencobanya, dan **ragu** bila niat belum jelas atau sesi terganggu. Catat seluruh sesi. Belum ada data manusia.

## Siapkan sebelum peserta datang

1. Pilih 3–5 orang yang belum pernah mencoba pembuka ini. Campurkan PC dan ponsel. Gunakan versi build yang sama dan catat perangkat serta kendalinya. Jika kamu pembuat game, gunakan percobaanmu sebagai latihan pengamat.
2. Dari versi tetap yang ditautkan di atas, unduh HTML lewat **Download raw file**. Jika memakai salinan repo, pilih commit `8ccfcc3`. Buka `prototipe/laren/standalone.html` lalu pilih **Uji pemain baru**. Atau jalankan `node prototipe/laren/server.cjs` dan buka [layar uji langsung](http://127.0.0.1:8787/#uji) di komputer yang menjalankan server. Mode ini tetap lokal. Serahkan perangkat saat layar **Mulai dari awal** sudah terlihat agar peserta tidak membaca petunjuk di menu utama.
3. Setiap peserta mendapat dunia baru, nama Penjelajah dan 0 XP. Dua slot biasa dan dunia server tetap utuh. Pilihan **Uji tahap** disembunyikan. **Bantuan** tetap tersedia. Jelaskan apa yang direkam, minta persetujuan sebelum menyimpan hasil, dan pakai kode P01–P05 tanpa nama asli.
4. Biarkan peserta menekan **Mulai sesi**. Gunakan satu kalimat pembuka.

> Mainkan sesukamu. Kamu boleh berhenti kapan saja.

## Selama bermain

| Waktu | Pengamatan |
|---|---|
| 0–30 detik | Catat gerakan pertama dan apa yang pemain katakan tanpa dipancing. Bedakan bergerak, salah input dan mencapai arah yang diinginkan. |
| 90 detik | Catat tujuan yang bisa dibuktikan dari tindakan atau ucapan. Jika belum jelas, beri tanda ?. Hindari menebak tujuan dari arah jalan. |
| 3 menit | Apa yang ia coba, hasilnya, lalu apa yang diubah? Jika diminta bantuan, catat waktunya dan kalimat persis yang membantu. |
| Hasil pertama | Tulis hasil yang bermakna bagi pemain. Catat apakah ia berinisiatif mencoba kegiatan berbeda, mengulang karena bingung, atau berhenti. |
| 15 menit atau keluar lebih awal | Catat alasan berhenti. Batas ini milik pengamat. Permainan tetap berjalan. Bila sesi berlanjut, pisahkan catatan setelah menit ke-15. |

Jangan arahkan peserta ke objek tertentu. Gunakan jam pengamat untuk batas waktu. Bedakan bantuan kontrol, bantuan aksesibilitas dan bocoran solusi. Jika peserta tidak menjumpai bahaya atau manfaat bersama, tandai **belum terpapar** dan jadwalkan uji lanjutan terpisah.

## Setelah bermain

Pilih **Akhiri uji**. Tanyakan sebelum menunjukkan ringkasan agar jawabannya tidak dipengaruhi skor.

- Hal apa yang pertama membuatmu ingin mendekat? Kapan kamu tahu usahamu berhasil?
- Kapan kamu merasa tidak aman? Petunjuk apa yang kamu lihat?
- Menurutmu, apa yang akan berubah kalau orang lain datang ke sini?
- Apa yang ingin kamu coba setelah ini, kalau ada? Apa yang membuatmu ingin berhenti?

Gunakan **Simpan JSON** jika disetujui, lalu **Pemain berikutnya**. Simpan file dengan kode sesi di luar Git. Kembali ke menu atau memuat ulang halaman menghilangkan ringkasan dari memori. Berkas yang sudah diunduh tetap berada di perangkat.

| Sesi | Perangkat | Dugaan dan percobaan | Bantuan pertama | Misteri diuji sendiri? | Kegiatan kedua sukarela? | Kutipan |
|---|---|---|---|---|---|---|
| P01 | | | | | | |
| P02 | | | | | | |
| P03 | | | | | | |
| P04 | | | | | | |
| P05 | | | | | | |

Laporkan jumlah ya, tidak dan ragu beserta jumlah peserta yang benar-benar bermain. Sisakan baris kosong bila belum ada peserta. Target historis lima orang di G10 masih hipotesis. Jangan mengekstrapolasi statistik retensi dari sampel ini.

## Membaca catatan otomatis

- `seconds` adalah durasi sejak sesi aktif, termasuk saat tab tersembunyi. `hiddenSeconds` mengukur bagian itu. `simulationSeconds` dapat lebih pendek saat perangkat kekurangan frame. `renderedFps` adalah rata-rata pemanggilan render selama tab terlihat, dibatasi ritme gambar prototipe. Sesi terlihat kurang dari satu detik menghasilkan null.
- `first` mencatat waktu untuk input arah, berpindah 10 cm, mencoba aksi, aksi ditolak, membuka bantuan, jatuh dan tumbang. Kejadian yang belum terjadi tidak punya entri. `rejected` mencakup jarak, syarat dan timing yang tidak sesuai. Penolakan tidak selalu berarti pemain salah menekan tombol.
- `milestones` merekam pencapaian yang memberi XP satu kali. `xpTotal` adalah total pada akhir langkah simulasi itu. Dua pencapaian dalam satu aktivitas tidak membuktikan dua tujuan. `help`, `falls`, `deaths`, `xp` dan `manaSpent` adalah total sesi.
- Catatan uji tidak memuat nama, token, posisi, teks bebas atau identitas perangkat. Mode uji tidak menulis slot dan tidak mengirim catatan ke server. RTT hanya relevan untuk sesi jaringan terpisah.

## Tindak lanjut

Setelah 3–5 sesi, tutup prototipe JS. Pilih satu masalah dengan bukti tindakan yang jelas. Jika kendali menghalangi pemain, prioritaskan gerak dan kamera 3D. Jika petunjuk tidak terlihat, uji posisi kincir dan gerak perahu sejak spawn. Jika misteri dipahami tetapi pemain berhenti, cek apa yang tampak dari titik hasil pertama. Bandingkan dengan [arah Unity URP](../keputusan.md#arah-berikutnya--hulu-laren-3d). Hasil sesi tunggal tidak menguji jaringan.

## Catatan pengamat setelah uji agen (jangan dibacakan)

Tiga agen memakai build `3cd8b90`. Pisahkan hasil itu dari P01–P05. Sebelum sesi, periksa D-pad dan aksi kontekstual pada perangkat sentuh tanpa rotasi. Di PC, klik peta setelah memilih sasaran lalu uji Spasi. H membuka Bantuan, Esc menutupnya. Simulasi lokal berhenti selama Bantuan terbuka, jam pengamatan tetap berjalan. Dunia bersama tetap berjalan. Mulai ulang sesi bersih setelah pemeriksaan.

Tidak ada agen yang menyelesaikan jalur batu. Jumlah jatuh mencakup seluruh sungai, termasuk dekat jembatan. Laporan tidak merekam durasi tiap tekanan atau posisi setiap pendaratan. Jeda otomasi dan pergantian pasang dapat memengaruhi hasil.

Kontrol pembanding dalam `tests/hotfix.cjs` dimulai di tengah lintasan, dua meter dari pusat sungai. Empat lompatan dengan selang 40 langkah simulasi dan arah ditahan 17 langkah (sekitar 283 ms) per lompatan berhasil dua arah saat surut. Ke utara, 20 langkah (333 ms) membuat lompatan ketiga melewati batu. Mulai pada detik ke-5 dengan 17 langkah juga gagal karena batu utara terendam. Waktu ini khusus posisi dan kecepatan uji.

Catat apakah peserta melihat batu, membaca perubahan air, memahami cara memperpendek lompatan, mencapai pulau dan memilih beralih ke jembatan. Lewat jembatan tetap sah. Jangan berikan pola input di atas kepada peserta.
