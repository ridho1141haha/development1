# Hulu Laren • Uji pertama dengan lima pemain

[Build mandiri](../../prototipe/laren/standalone.html) · [Desain pembuka G2](g2-15-menit-pertama.md) · [Uji G10](g10-acceptance-report.md) · [Roadmap](../roadmap.md)

**Pertanyaan utama** — setelah mendapat hasil pertama, apakah pemain melihat peluang lain lalu memutuskan sendiri untuk mencobanya? Catat tindakan dan alasan secara terpisah. Lima sesi singkat membantu menemukan hambatan awal. Hasilnya belum bisa mewakili semua pemain.

## Siapkan sebelum peserta datang

1. Pilih lima orang yang belum pernah mencoba pembuka ini. Campurkan PC dan ponsel. Gunakan versi build yang sama dan catat perangkat serta kendalinya. Jika kamu pembuat game, gunakan percobaanmu sebagai latihan pengamat.
2. Dari salinan lokal, buka `prototipe/laren/standalone.html` lalu pilih **Uji pemain baru**. Atau jalankan `node prototipe/laren/server.cjs` dan buka [layar uji langsung](http://127.0.0.1:8787/#uji) di komputer yang menjalankan server. Mode ini tetap lokal. Serahkan perangkat saat layar **Mulai dari awal** sudah terlihat agar peserta tidak membaca petunjuk di menu utama.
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

| Sesi | Perangkat | Gerak dan tujuan ≤90 dtk | Aktivitas selesai tanpa bocoran | Bahaya dan manfaat dijelaskan | Tujuan kedua sukarela | Bantuan, bukti tindakan, alasan berhenti |
|---|---|---|---|---|---|---|
| P01 | | | | | | |
| P02 | | | | | | |
| P03 | | | | | | |
| P04 | | | | | | |
| P05 | | | | | | |
| Sasaran awal | | 4/5 | 3/5 | 4/5 | 3/5 | |

Tulis **ya**, **tidak**, **?** atau **belum terpapar** pada tiap kolom. Laporkan jumlah per kategori dan simpan kelima sesi dalam penyebut. Jangan menyimpulkan kegagalan pemahaman jika pemain belum melihat kejadiannya. Gunakan uji pendatang berikutnya untuk memeriksa manfaat dunia bersama secara langsung.

## Membaca catatan otomatis

- `seconds` adalah durasi sejak sesi aktif, termasuk saat tab tersembunyi. `hiddenSeconds` mengukur bagian itu. `simulationSeconds` dapat lebih pendek saat perangkat kekurangan frame. `renderedFps` adalah rata-rata pemanggilan render selama tab terlihat, dibatasi ritme gambar prototipe. Sesi terlihat kurang dari satu detik menghasilkan null.
- `first` mencatat waktu untuk input arah, berpindah 10 cm, mencoba aksi, aksi ditolak, membuka bantuan, jatuh dan tumbang. Kejadian yang belum terjadi tidak punya entri. `rejected` mencakup jarak, syarat dan timing yang tidak sesuai. Penolakan tidak selalu berarti pemain salah menekan tombol.
- `milestones` merekam pencapaian yang memberi XP satu kali. `xpTotal` adalah total pada akhir langkah simulasi itu. Dua pencapaian dalam satu aktivitas tidak membuktikan dua tujuan. `help`, `falls`, `deaths`, `xp` dan `manaSpent` adalah total sesi.
- Catatan uji tidak memuat nama, token, posisi, teks bebas atau identitas perangkat. Mode uji tidak menulis slot dan tidak mengirim catatan ke server. RTT hanya relevan untuk sesi jaringan terpisah.

## Tindak lanjut

Jika kontrol menghalangi gerak, ulangi uji kontrol dahulu. Jika satu aktivitas selesai tetapi tidak ada inisiatif kedua, amati apa yang terlihat dari titik selesai sebelum menambah konten. Lanjutkan dengan dua sampai empat pemain di server lokal. Tukar urutan masuk dan peran pelapor, pemeriksa serta perajin. Catat siapa yang mendapat kredit dan apakah pemain lain bisa menjelaskan alasannya. Bandingkan dengan [hasil dua percobaan HTTP](g10-acceptance-report.md). Lore tetap dijeda di 4.13.
