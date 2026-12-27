# Jump Timing Profiles & Invarian Lompatan Raveldis (`P1.1-005`)

## 1. Masalah yang Diselesaikan
Pemain sering menekan tombol lompat beberapa puluh milidetik *sebelum* menyentuh tanah (*early press*) atau beberapa puluh milidetik *sesudah* melewati tepi pijakan (*late press*). Tanpa *jump buffer* dan *coyote time* yang terukur, input tersebut terasa "hilang".

## 2. Empat Profil Jump Timing (`MovementSettings.cs`)
| Profil | Coyote Time | Jump Buffer | Jump Velocity | Gravity |
| :--- | :---: | :---: | :---: | :---: |
| **`Baseline`** *(kontrol)* | `90 ms` | `120 ms` | `6,8 m/s` | `20 m/s²` |
| **`TimingA`** | `110 ms` | `120 ms` | `6,8 m/s` | `20 m/s²` |
| **`TimingB`** | `90 ms` | `140 ms` | `6,8 m/s` | `20 m/s²` |
| **`Forgiving`** | `110 ms` | `140 ms` | `6,8 m/s` | `20 m/s²` |

## 3. Invarian Keamanan Lompatan (`CharacterMotor.cs`)
1. **Satu tekanan = maksimal satu lompatan** (`hasJumpedSinceGrounded` mencegah *double jump* ilegal saat spam tombol di udara).
2. **Menahan tombol tidak memicu auto-jump** (`spaceKey.wasPressedThisFrame` / `TouchPhase.Began`).
3. **Jump buffer dikonsumsi sekali** saat lompatan tereksekusi.
4. **Coyote time hanya di-refresh saat menapak tanah sah** (`groundedNow && vertical <= 0.05f`), tidak pernah di-refresh saat melayang.
5. **Reset penuh** saat respawn, `OnDisable()`, dan `OnApplicationFocus(false)`.
6. **Kesetaraan Keyboard & Touchscreen:** Keduanya masuk ke `PlayerInputFrame.JumpPressed` dan mengikuti aturan waktu yang identik.
