# OurWorld — Firebase Remote Config (Soft Update / Force Update / Bakım)

Proje: **`ourworld-dd8dc`** (`firebase.json` → `remote_config.json`)  
Kube 2026 ve Daily Hydrate ile birebir aynı **22 parametreli** şema kullanılır.

---

## 1. Parametreler (`remote_config.json`)

### Android
| Parametre | Tip | Açıklama |
| --- | --- | --- |
| `update_android_latest_version_code` | Number | Google Play'deki en güncel `versionCode` |
| `update_android_min_required_version_code` | Number | Zorunlu güncelleme alt sınırı |
| `update_android_force_update` | Boolean | `true` + cihaz `< min_required` → Zorunlu güncelleme |
| `update_android_store_url` | String | Google Play linki |
| `maintenance_android_enabled` | Boolean | `true` → Android tam ekran bakım kapısı |

### iOS
| Parametre | Tip | Açıklama |
| --- | --- | --- |
| `update_ios_latest_version_code` | Number | App Store'daki en güncel `CFBundleVersion` (build no) |
| `update_ios_min_required_version_code` | Number | Zorunlu güncelleme alt sınırı |
| `update_ios_force_update` | Boolean | `true` + cihaz `< min_required` → Zorunlu güncelleme |
| `update_ios_store_url` | String | App Store linki (`https://apps.apple.com/app/id6838324963`) |
| `maintenance_ios_enabled` | Boolean | `true` → iOS tam ekran bakım kapısı |

### Metinler (TR / EN)
- `update_title_tr` / `update_title_en`
- `update_message_tr` / `update_message_en`
- `update_confirm_tr` / `update_confirm_en`
- `update_cancel_tr` / `update_cancel_en`
- `maintenance_title_tr` / `maintenance_title_en`
- `maintenance_message_tr` / `maintenance_message_en`

---

## 2. Karar Mantığı (Kube 2026 ile Birebir)

1. **`maintenance_*_enabled == true`** → Tam ekran **Bakım Ekranı** (kapatılamaz, sadece *Tekrar Dene* butonu Remote Config'i yeniden çeker).
2. **`latest_version_code > mevcut build`** → Güncelleme ekranı açılır:
   - **`force_update == true` VE `mevcut build < min_required_version_code`** → **Force Update** (*Sonra* butonu yok, oyun kilitlenir, sadece *Güncelle*).
   - **Aksi hâlde** → **Soft Update** (*Güncelle* + *Sonra* butonları; *Sonra* denince o oturumda aynı sürüm tekrar gösterilmez).
3. **`latest_version_code <= mevcut build`** → Ekran gösterilmez.

> Android ve iOS anahtarları tamamen bağımsızdır. iOS'ta sürüm kodu doğrudan native `CFBundleVersion` (`OurWorldVersionBridge.mm`) üzerinden, Android'de `PackageInfo.getLongVersionCode()` üzerinden, Unity Editor'da ise `OurWorldBuildInfoWriter` tarafından otomatik güncel tutulan `Resources/OurWorldBuildInfo.txt` üzerinden okunur.

---

## 3. Hızlı Senaryo Örnekleri (iOS Mevcut Build: `18`)

- **Eski iOS kullanıcılarına (`<= 17`) Soft Update göster, `18`'e gösterme:**
  - `update_ios_latest_version_code = 18`
  - `update_ios_min_required_version_code = 1`
  - `update_ios_force_update = false`
- **Eski iOS kullanıcılarını (`< 18`) Force Update ile zorla:**
  - `update_ios_latest_version_code = 18`
  - `update_ios_min_required_version_code = 18`
  - `update_ios_force_update = true`
- **iOS'ta bakım modunu aç:**
  - `maintenance_ios_enabled = true`

---

## 4. Firebase'e Yayınlama (Deploy)

```bash
npx -y firebase-tools@latest deploy --only remoteconfig --project ourworld-dd8dc
```

Yayın geçmişini doğrulama:

```bash
npx -y firebase-tools@latest remoteconfig:versions:list --project ourworld-dd8dc
```
