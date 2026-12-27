# Android harian • WSA lokal melalui ADB

**Target P1-004 adalah WSABuild di laptop Windows.** HP boleh tidak terhubung sepanjang siklus. Saat WSA gagal, laporkan BLOCKED atau PARTIAL dan lanjutkan pekerjaan Windows yang independen. Jangan beralih ke HP, mengaktifkan debugging perangkat fisik atau menunggu pemilik membuka HP. Jangan buka port publik.

## Instruksi untuk Antigravity

Gunakan checkout tepercaya dari main yang berisi automation/wsa.cjs. Hormati kontrol scheduler dan izin pemilik. Hanya satu penulis. Untuk audit manual saat PAUSED, jangan mengambil klaim produksi. Jangan menghapus, memindahkan, mengganti file atau aplikasi tanpa persetujuan pemilik. Semua hasil lokal privat.

1. Buka WSA. Baca alamat dan port ADB dari konfigurasi lokal. Gunakan hanya 127.0.0.1 dengan port yang ditampilkan dan dikonfirmasi milik WSA. Jangan memindai port, memakai alamat LAN atau mengandalkan urutan adb devices. Pastikan tidak ada penerusan port ke HP. Jika ada keraguan, berhenti.
2. Gunakan adb.exe tepercaya yang sama sepanjang sesi. Atur variabel PowerShell untuk sesi ini saja. Pilih folder laporan privat yang sudah ada. Jangan ambil screenshot jika layar virtual memuat data lain.
3. Jalankan pemeriksaan berikut. Jika perintah gagal, hentikan langkah yang bergantung padanya. probe memeriksa identitas dan mencetak ABI. Build kustom yang mengganti properti identitas bisa ditolak. Laporkan model, produsen dan produk tanpa serial, jangan longgarkan pemeriksaan otomatis.

~~~powershell
$adb = (Get-Command adb.exe -ErrorAction Stop).Source
$env:RAVELDIS_ADB = $adb
$port = [int](Read-Host 'Port lokal WSA yang terverifikasi')
if ($port -lt 1 -or $port -gt 65535) { throw 'Port tidak valid' }
$wsa = "127.0.0.1:$port"
& $adb connect $wsa
if ($LASTEXITCODE) { throw 'ADB gagal' }
node automation/wsa.cjs probe $wsa
if ($LASTEXITCODE) { throw 'WSA belum terverifikasi' }
~~~

Jika adb belum di PATH, gunakan jalur absolut adb.exe dari Android SDK bawaan Unity untuk $adb. Setelah konfigurasi sekali, runner boleh memakai nilai port dan jalur yang sudah diverifikasi selama sesi yang sama. Periksa ulang jika WSA restart atau port berubah.

## Pilih APK dan pastikan identitas

- Ambil SHA-256 APK v2 dari folder build lokal run-20261227-1616. Periksa application ID, activity, ABI dan minSdk melalui alat SDK lokal. Jangan mengasumsikan ID dari nama file, log lama atau nama proyek. APK v1 memiliki masalah shader. Jaga URPLitKeep.mat beserta metadata pada build berikutnya.
- Jika API atau ABI tidak cocok, tandai BLOCKED_COMPATIBILITY. Jika arm64-v8a diiklankan, tetap periksa hasil startup. Jalur translasi CPU maupun grafis virtual dapat menghasilkan perilaku berbeda. Jangan mengubah konfigurasi sistem atau driver. Build terpisah yang kompatibel hanya jika toolchain mendukungnya dan pemilik mengizinkan.
- Periksa paket dengan adb -s TARGET shell pm path APP_ID setelah probe sukses. Untuk instalasi baru, pastikan APK lokal milik proyek, izin instalasi tersedia dan paket belum ada. Gunakan adb -s TARGET install APK_PATH tanpa -r, -d atau uninstall. Bila sudah ada, cocokkan hash base APK terpasang dengan APK lokal untuk APK tunggal, misalnya lewat adb -s TARGET shell sha256sum BASE_APK_PATH. Bila berbeda atau asalnya tidak jelas, minta izin pemilik sebelum penggantian. Jangan menimpa paket lain dengan ID template yang sama. Jangan mengklaim versi tertentu jika identitas belum terbukti.

## Jalankan dan simpan bukti

~~~powershell
$app = Read-Host 'Application ID yang diverifikasi dari APK'
node automation/wsa.cjs capture $wsa $app 'D:\Raveldis-Reports'
if ($LASTEXITCODE) { throw 'Capture terhambat, cek laporan sebelum mengulang' }
~~~

Helper ini hanya memeriksa, membuka launcher game dan merekam dua PNG sekitar 8 dan 15 detik setelah perintah launch selesai. Ia tidak memasang APK, mengirim input, menghapus data, mengunggah apa pun atau memutus ADB. Jika aplikasi sudah hidup, catat sebagai resume. Jangan sebut cold start tanpa bukti. Jika fokus tidak bisa diverifikasi, jangan menangkap seluruh desktop. Folder unik berisi run.json dan PNG. CAPTURED_NEEDS_REVIEW memerlukan pemeriksaan visual. Periksa privasi sebelum membagikan bukti.

## Kriteria dan laporan

- Buka gambar. Periksa karakter, kincir, sungai, kedua rute, HUD, tombol lompat dan warna material. Periksa log Unity khusus proses sesi ini bila tersedia. Catat crash, layar hitam, shader hilang atau game gagal mendapat fokus. Simpan log tersaring terpisah. Screenshot dan inisialisasi Vulkan saja tidak membuktikan kontrol berhasil.
- Coba input keyboard/mouse, lalu sentuhan virtual jika tersedia. Catat backend aktual. Jangan menganggap klik mouse adalah sentuhan dua jari. Periksa jalan, kamera, lompat, kehilangan fokus, pemulihan setelah jatuh, bukti jembatan dan batu. Lakukan 10 percobaan per arah untuk tiap rute bila alat mendukung. Tandai keterbatasan input secara terpisah. Jangan mengubah gameplay agar tes lulus.
- PASS untuk smoke WSA memerlukan identitas build, launch, render dan bukti yang ditinjau. Laporkan traversal dan kontrol secara terpisah. Bila tidak bisa menguji input, tandai PARTIAL, jangan centang uji tersebut. Laporkan pada P1-005 sebagai keterbatasan. Profil 10 menit WSA bila tersedia hanya untuk membandingkan perubahan pada host yang sama.
- Format laporan AG-INITIAL-001-WSA mencakup versi WSA dan Android, ABI, SHA APK, API grafis, ukuran layar, jenis input, status per tes, jumlah percobaan, dua screenshot terpilih, anomali dan tindakan berikut. Jangan mencampur dengan hasil Android SM-A057F.
- Uji fisik bersifat opsional untuk siklus P1 dan hanya atas permintaan pemilik. Sebelum menyatakan dukungan perangkat nyata, verifikasi multitouch, panas, konsumsi daya, stabilitas dan frame time pada perangkat terkait. Jangan memulai P2 tanpa keputusan pemilik.

## CI

node automation/wsa-test.cjs menguji pengaman target dan alur capture dengan ADB tiruan tanpa mengakses perangkat. GitHub Actions tidak mengendalikan WSA di laptop.
