# Perbandingan Profil Movement Raveldis (`Legacy`, `Responsive`, `Weighted`)

## 1. Tabel Parameter Profil (`MovementSettings.cs`)

| Parameter | `Legacy` (Kontrol) | `Responsive` (Default) | `Weighted` |
| :--- | :---: | :---: | :---: |
| **Walk Speed** | — | `1,8 m/s` | `1,8 m/s` |
| **Jog Speed** | `4,7 m/s` | `4,7 m/s` | `4,7 m/s` |
| **Sprint Speed** | — | `6,2 m/s` | `6,2 m/s` |
| **Acceleration** | Instan | `24 m/s²` | `16 m/s²` |
| **Deceleration** | Instan | `32 m/s²` | `20 m/s²` |
| **Direction Reversal** | Instan | `38 m/s²` | `26 m/s²` |
| **Joystick Deadzone** | `0,00` | `0,12` | `0,12` |
| **Sprint Threshold / Release** | — | `0,90 / 0,78` | `0,90 / 0,78` |

## 2. Dampak pada Pengalaman Pemain & Rekomendasi
- **`Legacy`:** Dipertahankan murni sebagai kontrol eksperimen (`0/234` deviasi vs baseline P1, `160/160` REG-01..16).
- **`Responsive` (Direkomendasikan sebagai Default):** Memberikan keseimbangan terbaik antara rasa responsif *action RPG* (akselerasi ~183–200 ms, berhenti ~150–167 ms, jarak pengereman ~0,27–0,32 m) dan kontrol presisi di tepi batu (meningkatkan keberhasilan 234 skenario lompatan dari **73,5% → 81,6%**).
- **`Weighted`:** Memberikan bobot fisik lebih terasa (akselerasi ~267–300 ms, berhenti ~244–267 ms, jarak pengereman ~0,47–0,53 m) dengan tingkat keberhasilan lompatan **82,1%** (`192/234`), cocok sebagai opsi pembanding saat playtest manusia untuk menilai apakah pengereman ~0,5 m terasa terlalu berat saat manuver cepat.
