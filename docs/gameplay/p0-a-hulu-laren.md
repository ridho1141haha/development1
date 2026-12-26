# P0-A • Hulu Laren

26 Desember 2026 · [Progres](../progres.md) · [Uji manusia P0-B](g10-uji-pemain.md) · [P1](../../unity/P1/README.md)

**Keputusan** — lanjutkan graybox terbatas untuk menguji gerak, kamera dan pemahaman pijakan. Belum ada bukti tentang kesenangan pemain manusia atau manfaat aktual bagi pemain kedua.

Antigravity menguji HTML mandiri [8ccfcc3](https://github.com/ridho1141haha/development1/blob/8ccfcc322ff0f2f74eee1b67684bf592414c0001/prototipe/laren/standalone.html) dengan 15 persona dari model yang sama, dalam lima gelombang. Ringkasan bersumber dari manifest, sessions.csv, events.csv dan pemeriksaan sampel screenshot. Arsip mentah tetap privat.

| Pengamatan | Batas interpretasi |
|---|---|
| 14 sesi desktop dilabeli valid oleh penguji | A06, A13, A14 dan A15 melewati 900 detik. Hanya 10 sesi desktop selesai dalam durasi protokol. |
| A09 sentuh terhambat | Mouse 844×390 tidak membuktikan dukungan sentuh. W1 dan W4 memakai pengganti. W3 menghitung percobaan mouse untuk irisan tiga sesi. |
| 14/14 dilaporkan menyelidiki dan mencoba kegiatan kedua | Pada 12 sesi, waktu interaksi, dugaan dan uji pertama sama. Bukti niat perlu diperiksa terpisah. |
| 14 mencoba batu, 4 dilaporkan sampai seberang, 1 mendapat kredit | Total 168 jatuh ke air mencakup sungai. Jangan menganggap seluruhnya sebagai kegagalan di batu. |
| A14 satu-satunya dengan kredit | Screenshot 130 memperlihatkan bukti selatan sekitar 14m26d. Screenshot 136 memperlihatkan kedua arah sekitar 15m27d. Screenshot 138 memperlihatkan nama penemu sekitar 15m47d. Itu waktu pengamatan, bukan waktu kejadian persis. |

**Hambatan utama** — A11 dan A12 tidak memperoleh kejelasan mengapa laporan belum tersedia. Mencapai seberang berbeda dari memiliki bukti sah. Belum cukup data untuk mengisolasi pengaruh arus, input atau keterlambatan alat.

[Hotfix c08c761](https://github.com/ridho1141haha/development1/commit/c08c7613075b82f22663b6990acae4225dd4688e) memberi keterangan di papan, mengembalikan fokus setelah pemilihan, mengenali kode Spasi dan menambahkan respons pada sebagian sasaran E. Fisika dan syarat bukti tidak diubah. Masalah scroll asli belum direproduksi pada mesin agen. Uji ulang pada layar pendek dan ponsel fisik.

**P0-B** tetap memakai 8ccfcc3 untuk baseline 3–5 peserta baru sesuai protokol. Jangan gabungkan dengan sesi hotfix. Setelah baseline, gunakan kelompok baru untuk memeriksa apakah alasan tombol nonaktif dipahami tanpa bantuan. Jika pemahaman membaik tetapi pendaratan tetap sulit, uji kontrol terpisah di P1. Jangan mengubah dua variabel sekaligus.
