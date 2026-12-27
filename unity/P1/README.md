# P1 • Hulu Laren di Unity 6 URP

**27 Desember 2026** — Build Windows dan APK v2 lokal dilaporkan berhasil. Folder ini berisi [skrip](HuluLarenP1.cs), belum berupa proyek lengkap. Saat mereproduksi APK, sertakan material URP Lit yang direferensikan di Resources seperti perbaikan lokal v2. Gunakan [WSA untuk siklus harian](../../automation/WSA.md). Pengujian fisik tambahan bersifat opsional di P1.

## Menjalankan

1. Buat proyek Unity 6 dari template Universal 3D. Pakai Input System dengan Active Input Handling yang mengaktifkan paket tersebut. Pertahankan Main Camera, Directional Light dan material URP Lit yang disertakan dalam build. Gunakan scene tanpa lantai tambahan agar lubang sungai tetap berfungsi.
2. Salin HuluLarenP1.cs ke Assets/Raveldis/P1. Buat satu Empty GameObject di titik nol, rotasi nol dan skala satu. Tambahkan HuluLarenP1. Simpan scene. Tekan Play. Objek hanya dibuat saat berjalan.
3. Uji WASD, tahan klik kanan untuk orbit dan Spasi untuk lompat. Untuk Android landscape gunakan seret kiri untuk gerak, seret kanan untuk kamera dan pojok kanan bawah untuk lompat. Gunakan dua jari untuk bergerak sambil melompat.
4. Masukkan scene dalam profil build Windows x64 dan Android ARM64. Uji development build dengan profiler lalu periksa lagi build tanpa profiler. Catat versi Editor, paket dan perangkat. Bila layar merah muda, periksa pipeline dan penyertaan shader URP Lit sebelum pengujian.

## Batas eksperimen

Satu lintasan lokal dengan kincir, jembatan barat, dua batu dan pulau tengah. Jatuh mengembalikan karakter ke sisi terakhir. Indikator pijakan hanya berlaku dalam satu perjalanan. Angka gerak, toleransi 90 ms setelah meninggalkan pijakan dan antrean lompat 120 ms adalah kandidat. Belum ada pasang surut, integrasi G10, sistem laporan bersama, progres tersimpan, monster atau sihir. Jangan membandingkan tingkat keberhasilan mentah dengan G10 karena geometri dan kontrol berbeda.

## Kriteria menerima P1

- Dari spawn, dokumentasikan apakah kincir dan kedua pilihan rute terlihat sebelum bergerak. Catat rute yang dipilih tanpa arahan. Setelah observasi bebas, lakukan uji terarah berikut.
- Lintasi jembatan dua arah. Pastikan tidak ada bukti batu. Lewati batu dan pulau sampai tepi seberang dari kedua arah. Pastikan hasil sah hanya setelah mendarat. Jatuh di tengah lintasan harus menghapus pijakan sementara dan mempertahankan sisi asal.
- Ulangi 10 kali per arah per perangkat. Catat input, pijakan terakhir, posisi jatuh, hasil dan pemahaman pemain. Periksa respons saat kedua jari bergerak, saat kehilangan fokus dan saat kamera terhalang. Hentikan perluasan bila input tersangkut, bukti salah, atau pemain tidak bisa menjelaskan kegagalan.
### Profil perangkat sasaran terpisah dari WSA

- Uji kandidat perangkat bawah Windows 10/11 x64, RAM 8 GB, grafis terintegrasi pada 1280×720 dan Android 12+ ARM64, RAM 4 GB, layar sekitar 720p. Ini target pengukuran awal. Spesifikasi minimum rilis belum diketahui.
- Setelah pemanasan, rekam 10 menit per perangkat. Usulan batas awal p95 waktu frame ≤ 16,7 ms Windows dan ≤ 33,3 ms Android. Catat juga p99, memori puncak, panas, ukuran build dan masalah visual. Ulangi setelah satu perubahan setiap kali. Jangan menerima P1 hanya berdasarkan Editor.

Bukti per percobaan memuat build, perangkat, rute, arah, jenis input, jumlah jatuh, hasil bukti, waktu frame dan komentar anonim. [Keputusan P0-A](../../docs/gameplay/p0-a-hulu-laren.md).
