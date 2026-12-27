# Catatan Keputusan Refactor Modular (`P1.1-002`)

## 1. Masalah yang Diselesaikan
Mendokumentasikan keputusan arsitektur selama pemisahan `HuluLarenP1.cs` agar perubahan tetap transparan, dapat diaudit, dan tidak menimbulkan regresi tersembunyi.

## 2. Keputusan Utama & Alasannya
1. **Mempertahankan file dan GUID asli `HuluLarenP1.cs`:** Scene `HuluLarenP1.unity` mereferensikan `HuluLarenP1.cs` melalui GUID `.meta`. Mempertahankan berkasnya sebagai koordinator mencegah *missing script* di seluruh scene dan build lama.
2. **Properti baca-saja publik di `HuluLarenP1` (`Player`, `Yaw`, `Pitch`, `LeftTouchId`, `RightTouchId`, `Stick`, `ResultMessage`, `Falls`, `StoneFlag`, `IslandFlag`, `IsNorth`):** Menggantikan refleksi field privat di suite uji agar pengujian otomatis tahan terhadap refactor internal dan bebas alokasi refleksi.
3. **Namespace `Raveldis.P1.Cam` (bukan `Raveldis.P1.Camera`):** Menghindari tabrakan nama dengan tipe `UnityEngine.Camera` di C# sehingga kode tetap bersih tanpa kualifikasi penuh `UnityEngine.Camera` di setiap baris.
4. **Zero-allocation hot path:** `PlayerInputFrame` dibuat `readonly struct`, `DebugHUD` men-cache `GUIStyle`, dan `CharacterMotor.Step(in PlayerInputFrame ...)` meneruskan input secara `in` (*by-ref readonly*).
5. **Tanpa perubahan parameter gameplay:** Seluruh 15 parameter baseline dikunci identik agar `PhysicsEquivalence_234JumpSweep` dapat membuktikan kesetaraan 100% (`0` perbedaan baris dari 234 skenario) sebelum tuning P1.1-003 dimulai.

## 3. Aliran Data & Validasi
Setiap modul hanya menerima referensi yang dibutuhkan melalui konstruktor (*explicit dependency*), lalu diverifikasi melalui `RaveldisSourceIntegrityAudit`, 160 percobaan `REG-01`–`REG-16`, 234 skenario kesetaraan fisika, dan build Windows/Android.

## 4. Alternatif yang Dipertimbangkan
- **Memecah menjadi 6 `MonoBehaviour` terpisah:** Ditolak karena menambah kompleksitas setup scene dan risiko *script execution order*.

## 5. Keterbatasan
- `OnApplicationFocus` masih dipanggil via refleksi pada uji `REG-15`/`REG-16` karena merupakan callback pesan Unity.

## 6. Cara Menjalankan Pengujian
Jalankan `RaveldisSourceIntegrityAudit.RunAudit` diikuti PlayMode Test Runner (`160/160` + `234/234`).
