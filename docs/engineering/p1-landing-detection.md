# Deteksi Pendaratan, Tepi & Bukti Lintasan Raveldis (`P1.1-005`)

## 1. Pemisahan Tiga Status
1. **`IsGrounded` (`CharacterMotor`):** Karakter memiliki kontak dukungan bawah yang valid dari `CharacterController.isGrounded`.
2. **`JustLanded` (`CharacterMotor`):** Transisi eksplisit satu frame dari udara (`!wasGrounded`) menjadi `IsGrounded` dengan `vertical <= 0.05f`.
3. **Bukti Lintasan (`CrossingTracker.EvaluateGround`):** Hanya mencatat `Stone`, `Island`, atau `Bridge` jika:
   - `isGrounded == true`
   - `verticalVelocity <= 0.05f` (tidak sedang bergerak naik)
   - Downward raycast mengenai permukaan atas dengan `hit.normal.y >= 0.70f` (menolak kontak sisi vertikal batu).

## 2. Audit Perbedaan 191 vs 192 (`Responsive + LegacyAir`)
Audit baris demi baris antara `p1.1-003-jump-responsive.csv` (`191/234`) dan `p1.1-004-jump-1170.csv` (`192/234`) menemukan tepat **1 baris berbeda**:
- `North, 30 FPS, 60% speed, offset -0,6 m`: *takeoff* identik di `z = -6,37`, *landing* `-4,01` (`FAIL_TOO_SHORT`) vs `-3,85` (`PASS_STONE`).
- **Penyebab:** Pergeseran 1 frame pada fase *duty-cycle* (`guard % 5 < 3`) di 30 FPS menghasilkan selisih `4,7 m/s × 0,0333 s = 0,157 m` (`~0,16 m`), tepat di tepi batu `-3,80`. Tidak ada perubahan fisika tak disengaja pada `CharacterMotor`.

## 3. Batasan Anti-Bantuan Tersembunyi
Tidak ada *auto-snap*, teleportasi tersembunyi, magnetisme platform, pelebaran collider, atau perubahan ukuran/jarak batu. Keberhasilan sepenuhnya berasal dari input dan fisika nyata.
