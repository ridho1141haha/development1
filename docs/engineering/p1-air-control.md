# Air Control & Momentum Udara Raveldis (`P1.1-004`)

## 1. Masalah yang Diselesaikan
Pada `P1.1-003`, penambahan momentum ground movement menaikkan keberhasilan lompatan menjadi `81,6%`, tetapi menyebabkan kegagalan *overshoot* di tepi bank meningkat dari `14` menjadi `28`. Tanpa *air control* terpisah, kecepatan horizontal di udara menggunakan rate tanah yang terlalu keras atau instan.

## 2. Profil Eksperimen Air Control (`MovementSettings.cs`)
| Parameter | `LegacyAir` | `BalancedAir` (Default) | `AgileAir` |
| :--- | :---: | :---: | :---: |
| **Air Acceleration** | Rate tanah | `8 m/s²` | `12 m/s²` |
| **Air Deceleration** | Rate tanah | `6 m/s²` | `9 m/s²` |
| **Air Reversal** | Rate tanah | `8 m/s²` | `12 m/s²` |
| **Air Rotation** | Baseline | `270°/s` | `360°/s` |
| **Takeoff Momentum** | Baseline | `100%` | `100%` |

## 3. Prinsip Fisika Udara
1. **Pelestarian Momentum Lepas Landas:** Saat meninggalkan tanah, `horizontalVelocity` aktual dipertahankan 100% dan batas atas `maxAllowedAirSpeed` dikunci agar manipulasi *air-strafe* atau putaran kamera tidak pernah menghasilkan kecepatan melebihi batas sah (`<= 4,7 m/s` saat sprint nonaktif).
2. **Koreksi Bertahap:** Melepas input di udara memperlambat momentum dengan `AirDeceleration`, sementara input berlawanan mengerem dengan `AirReversal` — memungkinkan pemain menyelamatkan lompatan yang hampir *overshoot* tanpa *auto-landing* atau magnetisme platform.
3. **Independensi Kamera:** Memutar kamera di udara tanpa input gerak tidak mengubah arah momentum aktual.
4. **Pendaratan Halus:** Saat mendarat, `horizontalVelocity` aktual diteruskan langsung ke sistem *ground movement* tanpa lonjakan mendadak.
