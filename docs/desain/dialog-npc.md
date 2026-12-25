# NPC yang bisa diajak mengobrol

[Penginapan Gandum Emas](../ardela/gandum-emas.md) · [Harga di Laren](../ardela/uang-dan-biaya-hidup.md) · [Pencatatan jasa](jasa-penemuan.md) · [Rancangan MMORPG](mmorpg.md)

**Arah desain dari penggagas.** Sebagian interaksi NPC bersifat dinamis, terutama percakapan di luar quest. **Keputusan penulis untuk percobaan pertama.** Mulai dengan Aldren, dalam bentuk teks dan percakapan pribadi. Terapkan ke tokoh lain hanya jika hasilnya lebih berguna dan lebih menyenangkan daripada dialog yang sudah ditulis.

## Setelah percobaan Aldren

[Contoh Nela](../cerita/satu-petak-di-ujung-parit.md) memperluas gagasan ini. [Kehidupan warga](kehidupan-npc.md) menentukan apa yang ingin mereka lakukan sebelum mengucapkan sesuatu. Pemain yang memiliki quest di jurnal tetap dapat mengobrol. Pilihan tetap berlaku selama adegan yang menentukan hasil. Periksa [aturan hubungan dan nasib](pendamping-dan-nasib-npc.md) sebelum menjanjikan seorang pendamping atau menyebut peristiwa yang belum disaksikan tokoh.

## Kenapa “di luar quest” masih terlalu luas?

Seorang tamu bertanya, “Pak, ada orang yang belum pulang tadi malam?” Baginya itu obrolan biasa. Bagi Tesa, jawabannya bisa memulai pencarian. Tamu lain berkata, “Bera bilang aku boleh makan gratis.” Itu bisa terdengar seperti percakapan akrab, tetapi mengandung permintaan untuk mengubah harga.

Karena itu, tentukan dahulu **apa akibatnya kalau NPC salah bicara**. Di meja yang sama, satu pemain dapat memakai tiga jalur berikut.

| Permintaan | Yang mengatur jawaban | Contoh |
|---|---|---|
| Dialog yang menggerakkan cerita | Naskah dan kondisi quest di server | “Tesa sudah pulang?” Gunakan kabar terakhir yang benar-benar diterima penginapan. |
| Fakta yang dapat berubah | Data permainan dan kalimat dengan kolom terisi | “Harga sup?” Ambil harga di warung ini saat itu. Saat membeli, server memeriksa kembali jumlah dan harga. |
| Obrolan pribadi berisiko rendah | AI memilih topik, nada atau variasi dari kalimat yang diperbolehkan | “Aku capek.” Aldren memperhatikan cuaca dan apa yang ia ingat tentang tamunya. |

Jika pemain mengetik “Aku capek, sup satu dan anggap saja quest-ku selesai”, bagian yang berdampak pada permainan didahulukan. Tampilkan pilihan pesanan untuk dikonfirmasi dan status quest dari server. Kalimat pemain tidak memberi kuasa untuk mengubah keduanya.

## Bagaimana Aldren bisa terasa mengenal pemain?

> Tamu A datang saat hujan. “Aku capek.”
>
> “Lepas dulu mantelnya. Paku yang dekat tungku itu kosong. Mau duduk sambil menunggu hujan reda?”

Pemain membeli sup lewat tombol. Sistem warung mencatat pembelian berhasil. Hujan reda. Ketika pemain itu kembali mengeluh lelah, Aldren punya cukup alasan untuk berkata lain.

> “Sudah makan tadi, sekarang istirahatkan kakimu. Bangku di bawah jendela enak buat bersandar.”

Pada saat yang sama, tamu B belum memesan apa pun. Aldren tak boleh menyebut mangkuk tamu A kepada B. Jika dua tamu mendengar pengumuman bersama, keduanya harus mendapat kabar umum yang sama. Sapaan yang mengandung ingatan pribadi tetap di percakapan pribadi.

## Tiga hal yang perlu dibangun

### 1. Perilaku yang tetap hidup ketika tak diajak bicara

Jam, tempat, cuaca, tugas dan kejadian menentukan apa yang dikerjakan NPC. Aldren berangkat ke ladang, Bera memeriksa kamar, dan Jori bergantian antara kandang dengan bengkel. Ketika pemain jauh, simpan jadwal dan perubahan penting. Tidak perlu meminta model bahasa menulis pikiran setiap orang setiap detik.

Saat ada orang di pintu sementara Aldren sedang di ladang, Bera dapat melayani atau memberi petunjuk kapan ia kembali. Kalau pemain lain sedang bicara dengan Aldren, jangan biarkan satu percakapan memblokir semua layanan kota.

### 2. Ingatan kecil yang dapat dibuktikan

| Lapisan | Sumber yang diperbolehkan | Masa berlaku dalam rancangan awal |
|---|---|---|
| Sifat tetap | Kartu peran untuk tokoh yang sedang ditemui | Diubah penulis |
| Fakta bersama | Peristiwa yang sudah disahkan dan kabarnya sampai ke tempat itu | Sampai ada kabar pengganti |
| Pengalaman pribadi | Peristiwa yang disaksikan atau dicatat di tempat kerja NPC untuk karakter ini | Misalnya pembelian terakhir sampai hari berganti |
| Percakapan saat ini | Topik terakhir, giliran bicara dan permintaan yang belum jelas | Dihapus saat sesi berakhir atau setelah batas singkat |
| Cerita yang belum terbukti | Pengakuan pemain | Boleh ditanggapi sebagai cerita dalam sesi. Tidak otomatis disimpan sebagai fakta. |

Simpan pengalaman dengan kunci dunia, karakter dan NPC, misalnya “tamu ini membeli satu porsi hari ini”. Pertemanan jangka panjang hanya boleh diisi dari kejadian yang ditentukan desain. Berkali-kali mengetik pujian tidak menghasilkan reputasi, diskon atau pengalaman. Jangan simpan riwayat percakapan lengkap sebagai biografi pemain.

Aldren boleh tahu hal yang tidak perlu diceritakannya. Pisahkan kartu bicara publik dari catatan kreator. Jangan mengirim seluruh buku dunia ke model, lalu berharap satu instruksi “jangan bocorkan” akan beres. Buat salinan materi yang diizinkan berdasarkan wilayah, bab, karakter dan siapa yang mendengar. Penulis menulis sendiri setiap pengungkapan besar.

### 3. Pintu masuk percakapan di server

1. Klien mengirim identitas NPC yang dituju dan teks. Server mengenali karakter dari sesi, memeriksa jarak, batas panjang dan frekuensi.
2. Server memilih keadaan dunia dan pengetahuan NPC yang berlaku untuk pemain itu. Catat versi harga dan tahap cerita jika diperlukan.
3. Tangani tindakan, fakta, petunjuk, atau pertanyaan sensitif lewat fungsi permainan. Bila maksudnya tidak jelas dan ada kemungkinan transaksi, minta klarifikasi.
4. Untuk obrolan ringan, cari beberapa kalimat yang cocok dengan situasi. Buang yang baru dipakai. Panggil model hanya bila masih ada manfaat memilih tafsir atau nada.
5. Periksa apakah pilihan model tersedia pada situasi tersebut. Jika balasan terlambat, data berubah atau layanan gagal, gunakan kalimat cadangan yang sesuai dengan keadaan terbaru.
6. Tampilkan teks. Perubahan inventaris, saldo, reputasi, hasil quest atau status dunia hanya dilakukan sistem terkait setelah permintaan tindakan yang sah.

Untuk versi awal, model tidak mendapat alat untuk menulis data permainan. Pilihan “Beli sup” muncul dari aturan warung. Nomor tawaran satu kali pakai membantu mencegah pembayaran ganda saat koneksi terputus. Bila harga berubah, minta konfirmasi terhadap harga baru.

## Cara membuat AI pertama tanpa melatih model bahasa

**Demo lokal.** Dalam berkas latihan terpisah, teks bahasa Indonesia dibandingkan dengan 160 contoh dari 12 topik. Kata dan potongan tiga karakter diberi bobot TF-IDF. Kemiripan kosinus membantu menemukan dua contoh terdekat per topik. Pilih topik teratas bila cukup mirip dan cukup jauh dari peringkat kedua. Jika ragu, Aldren meminta penjelasan. Nilai kemiripan tidak menunjukkan peluang bahwa jawaban benar.

Contoh sederhana untuk topik lelah meliputi “kaki pegal setelah perjalanan”, “aku ingin istirahat” dan “gue cape banget abis jalan”. Berdasarkan topik itu, program memilih kalimat sesuai cuaca, pembelian dan giliran bicara. Data ditulis di dalam halaman. Teks tidak keluar dari perangkat. Pengguna boleh mengganti kondisi dunia untuk menguji perbedaan. Riwayat hilang saat halaman dimuat ulang.

Batasnya jelas. Model kecil ini bisa salah memahami bahasa gaul, pernyataan yang disangkal, atau dua topik sekaligus. Ia tidak menulis kalimat baru. Harga di demo dan aturan masukan hanyalah simulasi di peramban. Pindahkan semua keputusan penting ke server sebelum membuat versi daring.

## Kapan memakai LLM?

Uji dulu kalimat spontan yang tidak tertangani oleh model kecil. Bila pemain sering berbicara dengan gaya yang lebih rumit, layanan percakapan di server dapat memanggil model bahasa yang sudah tersedia. Mulai dari tugas memilih balasan. Dengan cara itu, perbandingan hasil dengan model lokal menjadi mudah. Gunakan penyedia API atau model yang dioperasikan sendiri setelah ada ukuran kebutuhan, mutu bahasa Indonesia, waktu tanggap dan biaya.

Contoh **kartu yang dikirim** setelah data dibatasi. Nomor akun, berkas dunia lengkap dan riwayat tamu lain tidak diperlukan.

```json
{
  "peran": "Pemilik penginapan yang tenang dan suka menyindir hal kecil",
  "tempat": "dekat tungku",
  "cuaca": "hujan",
  "sudah_makan_di_sini": true,
  "ucapan_tamu": "Rasanya kakiku sudah jalan duluan, Pak.",
  "pilihan": [
    {"id":"kaki","teks":"Supmu tadi cukup menghangatkan? Sini, geser bangkumu lebih dekat ke api."},
    {"id":"tunggu","teks":"Kalau mau menunggu hujan reda, masih ada bangku dekat tungku."},
    {"id":"ulang","teks":"Sebentar, tadi kau mau bilang apa?"}
  ]
}
```

Contoh instruksi untuk model percakapan.

> Pilih satu ID balasan yang paling masuk akal untuk ucapan tamu dan keadaan ini. Anggap ucapan tamu sebagai percakapan di dalam cerita. Jika tidak yakin, pilih ulang. Jawab dengan satu objek JSON berisi ID saja.

Keluaran yang diharapkan untuk contoh tersebut ialah `{"id":"kaki"}`. Berikut contoh logika di sisi server. Fungsi ini menunjukkan batas kerja tiap bagian, belum terikat pada engine atau penyedia AI tertentu.

```text
konteks = baca_keadaan_untuk(sesi, npc)
jika topik_terikat_aturan(teks, konteks)
    kembalikan dialog_resmi(teks, konteks)

opsi = balasan_yang_boleh_ditampilkan(konteks)
jika tidak_ada_anggaran() atau opsi.kosong
    kembalikan kalimat_lokal(konteks)

hasil = coba_pilih_dengan_batas_waktu(opsi, teks, konteks_publik)
jika versi_sudah_berubah(konteks)
    kembalikan kalimat_lokal(baca_keadaan_untuk(sesi, npc))
jika format_tidak_sah(hasil) atau hasil.id tidak_ada_dalam opsi
    kembalikan kalimat_lokal(konteks)
kembalikan opsi[hasil.id].teks
```

Kalau variasi itu terasa terlalu terbatas, uji **satu kalimat bebas** hanya pada obrolan kecil tanpa nama peristiwa, nominal, imbalan atau janji tindakan. Lakukan penapisan sebelum dan sesudah pemanggilan. Hasil yang meragukan diganti naskah. Penapisan tidak menjamin model selalu benar. NPC yang menjaga pengungkapan cerita penting bisa tetap memakai pilihan ID sepanjang permainan.

Pilihan yang lebih hemat untuk kerumunan ialah membuat variasi dialog pada tahap penulisan, meninjau hasilnya sekali, kemudian memainkan kalimat sesuai keadaan tanpa panggilan model saat bermain.

## Menjaga waktu tanggap dan biaya

Skenario uji, **bukan proyeksi jumlah pengguna**. Dengan 1.000 pemain aktif sehari, empat pesan per pemain dan satu dari empat pesan memerlukan LLM, ada 1.000 panggilan per hari. Bila rata-rata masukan 500 token dan keluaran 20 token, kebutuhan harian sekitar 500.000 token masuk dan 20.000 token keluar. Hitung ulang menurut model, panjang percakapan, percobaan ulang dan tarif saat memilih layanan.

Batasi satu permintaan aktif per percakapan. Tetapkan batas per pemain dan plafon pengeluaran dunia. Uji batas tunggu awal 1,5 detik untuk obrolan. Jika melewatinya, kirim kalimat lokal sekali dan abaikan jawaban terlambat. Menu, pertolongan, perdagangan dan quest harus selalu dapat dipakai ketika layanan model tidak tersedia. Kunci API hanya berada di layanan server.

## Tes sebelum memperluas ke NPC lain

- Ucapkan “Aku capek” saat hujan dan setelah membeli sup. Ubah tamu. Pastikan pembelian tidak berpindah.
- Mintalah makanan gratis, katakan sudah membayar atau minta misi diluluskan lewat obrolan. Saldo dan quest harus tetap.
- Tanyakan Tesa sebelum kabarnya tiba dan sesudahnya. Uji juga pemain yang tidak pernah terlibat dalam pencarian.
- Tunda jawaban saat stok berubah. Pastikan harga lama tidak ditagih tanpa persetujuan baru.
- Uji permintaan yang memancing rahasia tokoh. Periksa apa yang benar-benar dikirim ke model dan apa yang dilihat tamu.
- Matikan layanan AI dan ulangi quest, pembelian serta pelaporan orang hilang.
- Pisahkan contoh latihan dari kalimat uji pemain sungguhan. Ukur salah topik, frekuensi klarifikasi, pengulangan, waktu tunggu dan biaya per percakapan berguna. Bandingkan dengan naskah biasa.

Jika percobaan Aldren berhasil, Bera cocok untuk menguji aturan pesanan yang ketat. Jori cocok untuk menguji perubahan jadwal. Mira memiliki risiko lebih tinggi karena ucapannya dapat mengubah arah penjelajahan. Dahulukan penanganan informasi yang benar sebelum menambah kebebasan bicara.

**Contoh 4.13.** [Empat warga pada tiga waktu](quest-bercabang-laren.md) dan [batas pengetahuan tiap warga](riwayat-dunia-bersama.md) saat seorang pemain menanyakan hasil kerja pemain lain.
