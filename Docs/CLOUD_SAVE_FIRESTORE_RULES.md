# Bulut Kayıt Yedeği – Firestore kuralları ve kurulum

Kod: `Assets/GRIDROAM/Scripts/Core/CloudSaveService.cs`, `CloudSaveCodec.cs`, `UI/CloudBackupOverlay.cs`.
Firebase projesi: `ourworld-dd8dc` (config `Assets/GRIDROAM/Resources/FirebaseConfig.json`).
Kimlik: Firebase Anonymous Auth (REST), `FeedbackService` ile aynı oturum.

## Veri modeli

Her yüklemede **aynı içerik** tek bir `documents:commit` isteğiyle atomik olarak iki dokümana yazılır:

| Doküman | Amaç |
|---|---|
| `saves/{uid}` | Anonim kullanıcının kendi kopyası (sadece sahibi okur/yazar) |
| `recovery/{sha256("gridroam-recovery-v1:" + kod)}` | Kurtarma koduyla başka cihazdan erişilen kopya |

Alanlar: `payloadVersion` (int), `saveJson` (string, `JsonUtility.ToJson(SaveData)`), `schemaVersion`, `savedAtTicks` (int, UTC ticks),
`savedAt` (timestamp), `playSeconds`, `money`, `missions` (int), `appVersion`, `platform`, `deviceId`, `ownerUid` (string).

Kurtarma kodu: 20 karakter Crockford base32 (CSPRNG, ~100 bit). Ham kod cihazdan çıkmaz; Firestore'da sadece SHA-256 özeti doküman kimliği olarak durur.
Kodu bilen herkes `recovery/…` dokümanını okuyup üzerine yazabilir — kod bir "taşıyıcı sır"dır (bearer secret). Oyuncuya da böyle anlatılıyor.

## Önerilen kurallar

Mevcut `feedback` kurallarınızı **koruyarak** aşağıdaki blokları ekleyin (Firebase Console → Firestore → Rules):

```
rules_version = '2';
service cloud.firestore {
  match /databases/{database}/documents {

    function validSave() {
      let d = request.resource.data;
      return d.keys().hasOnly(['payloadVersion','saveJson','schemaVersion','savedAtTicks','savedAt',
                               'playSeconds','money','missions','appVersion','platform','deviceId','ownerUid'])
        && d.saveJson is string && d.saveJson.size() < 900000
        && d.savedAtTicks is int && d.savedAt is timestamp
        && d.ownerUid == request.auth.uid;
    }

    // Sahibine özel kopya
    match /saves/{uid} {
      allow get: if request.auth != null && request.auth.uid == uid;
      allow create, update: if request.auth != null && request.auth.uid == uid && validSave();
      allow list, delete: if false;
    }

    // Kurtarma koduyla erişilen kopya: sadece doküman kimliğini (kodun özetini) bilen erişebilir.
    match /recovery/{codeHash} {
      allow get: if request.auth != null && codeHash.matches('^[0-9a-f]{64}$');
      allow create, update: if request.auth != null && codeHash.matches('^[0-9a-f]{64}$') && validSave();
      allow list, delete: if false;   // listeleme KAPALI olmalı, yoksa tüm yedekler okunur
    }

    // ... mevcut feedback kurallarınız burada kalsın ...
  }
}
```

Kritik noktalar:
- `recovery` için **`list` kesinlikle kapalı** olmalı; güvenlik tamamen doküman kimliğinin tahmin edilemezliğine dayanıyor.
- `update` kuralı bilerek "kodu bilen yazabilir" şeklinde: yeni cihaz kodu devralınca aynı dokümana yazmaya devam eder (`ownerUid` yeni uid olur).
- Firebase Console → Authentication → Sign-in method → **Anonymous** açık olmalı (Feedback için zaten açık).

## İstemci tarafı sınırlar (güvenlik vaadi değildir)

- İstemcideki "10 dakikada 5 kod denemesi" sınırı sadece kullanıcı deneyimi içindir; değiştirilmiş istemci bunu atlar.
  Gerçek koruma: 100 bit entropili kod + `list` kapalı kurallar. Ek olarak önerilir:
  - **Firebase App Check** (Play Integrity / App Attest) ile Firestore'u zorunlu tutmak,
  - Google Cloud'da Firestore okuma/yazma için **bütçe uyarısı** ve kota alarmı.
- Kayıt verisi (para, görevler) istemcide üretildiği için kurallar hile/manipülasyonu engellemez; bu sistem yalnızca yedek/taşıma içindir.

## Davranış özeti

- Yerel kayıt her zaman ana kaynaktır; bulut çağrıları başarısız olursa sessizce loglanır ve oyun devam eder.
- Yükleme: `SaveManager.OnSaveUpdated` ile "kirli" işaretlenir, en fazla 60 sn'de bir ve uygulama arka plana atılınca yüklenir.
- Açılış kontrolü: ~5 sn sonra bu cihazın kodundaki bulut kaydı okunur. Bulut kaydı başka bir cihaz tarafından, bu cihazın son senkronundan
  sonra yazılmışsa oyuncuya "Buluttakini Yükle / Bu Cihazdakini Koru" sorulur. Bu kontrol tamamlanana kadar yükleme yapılmaz
  (başka cihazın ilerlemesi sessizce ezilmesin diye). Çevrimdışıysa 45 sn'de bir yeniden denenir.
- Geri yüklemeden önce mevcut yerel kayıt `persistentDataPath/ourworld_save.pre_restore.json` olarak saklanır. Sonra kayıt, ana menüdeki "ilerlemeyi sıfırla" akışı gibi çalışan dünyaya yerinde uygulanır (aktif iş iptal, görünüm/araç ayarı, görev durumu yenilenir; oyuncu bulunduğu yerde kalır). Sahne yeniden yüklenmez, çünkü bazı kalıcı sistemler dünyayı yalnızca bir kez kurar.
- Yedeklenmeyenler: cihaz ayarları (ses, hassasiyet vb.) ve `ShootingRangeStore` (`ow_shoot_v1_*` PlayerPrefs) poligon rekorları SaveData dışında olduğu için buluta gitmez.
- **Yeni oyun koruması:** Yerel oynama süresi, bu cihazın buluta son yüklediğinden çok düşerse (≥10 dk yedek varken hem 5 dk'dan fazla
  hem yarıdan fazla düşüş) otomatik yedek durur, durum "Yeni oyun algılandı" olur. Oyuncu Bulut Yedek ekranından
  "Buluttakini Yükle" ile eski ilerlemeyi geri alabilir ya da "Şimdi Yedekle" → onay ile bilerek üzerine yazabilir.
- **Hata bekleme süresi:** Art arda başarısız yüklemelerde bekleme 60 sn → 2 dk → 4 dk … en fazla 15 dk (ör. kurallar ayarlı değilken
  sürekli 403 isteği atılmasın diye). Başarılı yüklemede sıfırlanır.
- **Geri yüklemeyi geri alma:** Geri yüklemeden sonraki 48 saat içinde "Geri Yüklemeyi Geri Al" butonu `pre_restore` dosyasını geri koyar.
- **Kod hatırlatması:** 30 dk'dan fazla oynamış ama Bulut Yedek ekranını hiç açmamış oyuncuya telefondaki butonda "!" gösterilir.
- Analytics olayları: `cloud_backup_upload`, `cloud_restore` (source: startup / recovery_code / regression_undo), `cloud_restore_undo`,
  `cloud_newer_found`, `cloud_keep_local`, `cloud_code_copied`.
