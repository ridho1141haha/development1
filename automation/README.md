# Raveldis DevOps • P1

Status awal **PAUSED**. Ini alat koordinasi Git dan protokol agen. Tidak ada daemon, pemicu per jam, akses laptop, penggabungan otomatis atau integrasi aplikasi yang dinyalakan oleh commit ini.

## Android lokal

P1-004 menggunakan [WSA melalui ADB](WSA.md) tanpa HP fisik. Jika target tidak terverifikasi, hentikan langkah Android. Tetap gunakan HP sebagai antarmuka kendali bila diinginkan.

## Kontrol dari HP

1. Buka [kontrol di main](https://github.com/ridho1141haha/development1/edit/main/automation/control.json). Ubah status menjadi RUNNING untuk mengizinkan klaim, PAUSED untuk jeda atau STOPPED untuk berhenti. emergencyStop bernilai true mengalahkan RUNNING. Simpan perubahan di main. Pulihkan dengan false dan RUNNING setelah kondisi aman.
2. Tambah permintaan melalui [Issue](https://github.com/ridho1141haha/development1/issues/new?template=agent-task.md). Pemilik atau wakil yang diberi instruksi langsung meninjau lalu menambahkan entri ke [antrean](backlog.json). Gunakan ID baru, tujuan, bukti selesai dan dependensi yang tercantum lebih dahulu. Jangan memakai ulang ID selesai. Prioritas normal mengikuti urutan. priorityOverride menerima ID siap atau null. Bersihkan setelah selesai, karena override yang tidak siap menghentikan klaim.
3. Baca [status runtime](https://github.com/ridho1141haha/development1/blob/ops-state/automation/state.json) setelah klaim pertama. Hanya state.json di branch ini yang menjadi acuan runtime. Kode dan kontrol selalu dari main. Riwayat commit menyimpan checkpoint terdahulu. Jangan hapus, force-push atau merge branch ops-state ke main.
4. Antigravity Mobile, Codex Remote atau HarnessMCP di Gemini Web boleh menjadi antarmuka bila koneksi dan izin tersedia. Gunakan satu runner penulis saja. Dari HP kirim misalnya “Baca status Raveldis dan laporkan tugas aktif”, “Jeda Raveldis di main lalu pastikan runner berhenti” atau “Buat Issue kamera, jangan mulai sebelum disetujui”. Verifikasi hasil dari commit dan status aktual. Tidak perlu membagi kredensial antaragen.

## Runner laptop

Butuh Node 22+, Git, clone tepercaya dengan origin mengarah ke repository ini, identitas commit serta akses baca main dan tulis ops-state. Gunakan checkout terpisah yang bersih dan mutakhir untuk koordinator. Jalankan dari akar clone. Uji sebelum menghubungkan jadwal.

    node automation/ops.cjs validate
    node automation/test.cjs
    node automation/ops.cjs status

Tes membuat remote lokal sementara. status membaca GitHub. Perintah berikut untuk runner yang sudah diizinkan. Ganti RUN_ID dengan state.active.token hasil claim. Nilai tersebut ID publik untuk mencegah salah sesi. Hak tulis Git adalah batas otorisasi.

| Tujuan | Perintah |
|---|---|
| Ambil satu tugas | node automation/ops.cjs claim |
| Periksa izin dan revisi main | node automation/ops.cjs check RUN_ID |
| Lepas setelah jeda | node automation/ops.cjs release RUN_ID "checkpoint dan sisa pekerjaan" |
| Catat satu kegagalan | node automation/ops.cjs retry RUN_ID "tes dan gejala" |
| Terhambat | node automation/ops.cjs block RUN_ID "kebutuhan pemilik" |
| Kriteria terpenuhi | node automation/ops.cjs finish RUN_ID "bukti tes dan referensi commit atau PR" |
| Pemilik membuka hambatan saat jeda tanpa tugas aktif | node automation/ops.cjs unblock P1-001 |

Tulis catatan publik maksimal 240 karakter. Simpan bukti mentah di luar repo. finish mencatat klaim penyelesaian oleh runner. Bukti perlu direview. Jika hasil bergantung pada merge, tunggu integrasi di main sebelum membuka tugas turunannya. Perubahan main memerlukan release dan klaim baru. Periksa checkpoint terdahulu agar tidak mengulang efek samping.

## Instruksi untuk Scheduled Action per jam

> Jalankan satu siklus Raveldis dari clone koordinator tepercaya. Baca AGENTS.md dan automation/README.md. Validasi remote, checkout dan kontrol. Jika pause, stop, ada penulis aktif, atau tidak ada tugas siap, keluar. Jalankan claim dan lanjutkan hanya jika push sukses. Periksa check segera sesudah claim, sebelum perubahan, sebelum publikasi, saat menerima interupsi dan setiap maksimal 60 detik jika alat memungkinkan. Jika perintah panjang tidak dapat diinterupsi, periksa sebelum dan sesudahnya. Kerjakan hanya acceptance tugas aktif. Catat bukti setiap tugas. Saat gagal gunakan retry, baca kembali state dan berhenti setelah tugas diblokir. Gunakan block untuk prasyarat yang tidak ada. Saat selesai gunakan finish. Ambil tugas berikutnya hanya bila waktu cukup. Batasi satu siklus sampai 50 menit dan maxTasksPerRun. Lepas tugas belum selesai dengan release dan checkpoint. Laporkan pekerjaan, tes, perubahan, hambatan dan langkah berikut. Jangan mengubah kontrol atau menyalakan jadwal lain.

Batas waktu dan jumlah tugas per siklus dijalankan oleh agen. CLI memeriksa penguncian, dependensi dan batas kegagalan. Tidak ada polling AI saat menganggur. Perintah jeda bersifat kooperatif. Untuk penghentian segera gunakan kontrol proses di host.

## Pemulihan

Push biasa ke ops-state menolak update bersaing yang bukan fast-forward. Bila push gagal atau respons hilang, berhenti dan cek status. Jangan melanjutkan berdasarkan salinan lama. Jika runner mati, pemilik mengatur PAUSED, memastikan proses lama benar-benar berhenti, memeriksa branch kerja dan menjalankan release dengan ID aktif. Tidak ada pengambilalihan otomatis. Bila JSON rusak, pulihkan konfigurasi valid melalui commit koreksi. Rollback perubahan game melalui PR revert setelah persetujuan.
