# G8 — Eksplorasi aktif dan penemuan

[Indeks integrasi](g10-vertical-slice.md) · [G7](g7-skill-profesi-build.md) · [G9](g9-monster-ai.md)

Prototipe `prototipe/laren/` → Uji tahap G8. G1/G2 ditransplantasikan ke area tunggal, bukan kode browser lama yang ditempel. Perahu adalah pilihan, bukan syarat perjalanan. Peta dan peristiwa merupakan fixture uji, bukan kronologi canon.

## Aturan bukti dan dunia bersama

Sungai selebar 3,4 m: jembatan x=-7 selalu aman. Tepi |z|≥1,7. Batu rendah berada |z| .69–1.34 dan |x|≤.90; pulau tengah |z|≤.36. Siklus 12 s, air tinggi 4 s terakhir, sisi utara bergeser 1,2 s. Buih dan tampilan status memberi petunjuk. Lompat menghabiskan stamina, air mengembalikan karakter ke tepi aman terakhir dan menggugurkan percobaan lintasan. Server memeriksa landasan, bukan laporan koordinat klien.

1. Bukti arah utara: mendarat pada setidaknya satu batu surut dan pulau tengah dalam satu lintasan, lalu mencapai tepi seberang. Lewat jembatan atau melompati seluruh sungai tidak memenuhi bukti. XP pribadi tetap tersedia untuk rute lama atau jalur yang telah diperbaiki.
2. Dekati papan utara, laporkan bukti. Server mencatat satu peristiwa yang dapat memuat beberapa penemu. Orang lain tetap mendapat bukti pribadi dan kesempatan kontribusi lain. Nama publik tidak memberikan monopoli, biaya abadi atau kunci akses.
3. Buktikan arah pulang lewat batu dan pulau, laporkan di papan selatan setelah ada penemu. Siapa pun dengan bukti sah dapat memeriksa. Verifikasi sendiri diizinkan untuk dunia sepi, tetapi dua-klien diuji.
4. Setelah verifikasi, pemain berkepemilikan kit memasang jalur tali dari papan selatan. Hanya satu kit dikonsumsi dan satu peristiwa tercatat. Jalur tengah benar-benar berubah menjadi lantai yang dapat dilalui saat air tinggi; kurir visual berpindah rute. Pemain baru tidak harus mengulang penemuan.
5. Perahu ketiga awal cap gandum Aldren. Satu pemain dapat mengirim cap bawaan saat kisi surut. Kiriman valid terakhir muncul bagi pendatang berikutnya; satu kirim per karakter, tanpa teks bebas atau upah berulang.

### Konflik dan keputusan yang disengaja

Setiap jenis aksi publik membuka jendela sendiri ketika server menerima kontribusi sah pertama. Selama **18 langkah pada 60 Hz** (nominal 300 ms), aksi sah yang sejenis masuk satu catatan. Offset 0–17 diterima bersama. Setelah langkah ke-18, riwayat lama tidak ditulis ulang. Urutan nama mengikuti ID. Jam klien tidak menentukan kredit. Jendela tidak memanjang saat ada pengulangan. Mode lokal langsung menyelesaikan aksi.

- Laporan perlu bukti utara di papan utara. Verifikasi harus menunggu laporan selesai dan memerlukan bukti selatan di papan selatan. Perbaikan memerlukan verifikasi selesai dan tawaran kit di papan selatan.
- Tiap peserta sah mendapat 20 XP sekali per peran. Pelapor memperoleh 5 keping dan pemeriksa 4 keping per orang. Untuk perbaikan, undian server yang disimpan memilih satu pemasok di antara peserta yang menawarkan kit. Hanya pemasok kehilangan satu kit dan memperoleh 4 keping. Perajin lain yang ikut menawarkan kit mendapat XP. Insentif serta kenaikan total XP dan keping per kelompok perlu diuji sebelum produksi.
- Server menyimpan kandidat dan sisa langkah. Riwayat publik memuat anggota sesudah penutupan. Catatan tunggal format lama tetap berlaku. Laporan terlambat tidak mengubah penghargaan. Batas 300 ms mengurangi pengaruh selisih waktu kecil, tetapi keterlambatan yang lebih besar tetap berpengaruh.

## Acceptance criteria

| Kriteria | Bukti | Status |
|---|---|---|
| Tidak bisa mengklaim hanya tiba lewat jembatan; fall kembali ke tepi | Model legal | Lulus |
| Bukti lintasan benar-benar diperoleh melalui input | Model + dua klien HTTP melompat di batu/pulau | Lulus |
| Dua pelapor sah mendapat kredit, satu riwayat, replay tanpa imbalan tambahan | `tests/network.cjs` | Lulus |
| Dua verify/repair tidak menduplikasi efek dan material | Kedua kontributor diakui, satu kit terpakai, riwayat konsisten | Lulus |
| Pendatang memakai manfaat pada arus tinggi tanpa klaim lama | Klien ketiga sesudah SIGKILL/restart: 0 jatuh, 32 XP, 3 keping setelah antar paket | Lulus localhost |
| Ukuran fairness kompetisi internet dan pemain memahami perubahan | Belum ada playtest/latency test | Terbuka |

## Kritik

Jalur sangat pendek dan aturan batu masih memerlukan input presisi; satu petunjuk salah dapat membuat pemain frustasi. Proof menerima minimal satu batu, bukan verifikasi setiap titik keselamatan. Kiriman perahu terakhir tidak adil untuk ribuan pemain. Courier hanya ilustrasi visual rute, belum agen NPC dengan persediaan, jadwal dan ekonomi. Tidak ada server cluster, pihak berwenang NPC mandiri atau laporan rahasia lengkap. Pengujian ini membuktikan satu perubahan persisten yang dapat dipakai, bukan sistem penemuan seluruh Mirvaska.
