# GRIDROAM – Kapsamlı Görsel Kalite Yükseltmesi Raporu (Tur 1–3)

Son güncelleme: **26 Aralık 2026**. Karşılaştırma tabanı: 1.3.7 sürümü ve Tur 3 öncesi `before_v3` referans çekimleri.
Durum: **11 uygulama fazının tamamı (envanter, merkezi PBR malzeme kütüphanesi, binalar/iç mekânlar, Boğaz Köprüsü ve yol altyapısı, günlük eşyalar/aletler, kara ve binilebilir deniz filosu, kıyı/su/batıklar, karakter yağmur tepkisi ve kıyafet çeşitliliği, 13 bölge yansıma probu ve ışık/hava durumu, 4 grafik kalite profili ve tam regresyon testleri) tamamlandı ve Unity içinde görsel olarak doğrulandı.** Fiziksel telefon üzerinde 20 dakikalık termal saha ölçümü bağlı cihaz olmadığı için yayın öncesi yapılmalıdır.

---

## Tur 3 Özeti (26 Aralık 2026 — Tam Oyun Görsel Kalite Yenilemesi)

| Faz / Kategori | Uygulanan İyileştirmeler | Doğrulama |
|---|---|---|
| **Binalar, Anıtlar ve İç Mekânlar** | `Dist_Mosque` (Abdurrahmangazi Merkez Camii: kurşun ana kubbe, kasnak pencereleri, 4 pandantif kubbesi, 3 gözlü son cemaat revakı, çift şerefeli minareler ve altın alem), `Shop_Fishmonger` (seramik balık tezgâhı, buz yatağı, meşe raflar, çizgili tente), `Land_CastleWatchtower`, gezilebilir ev içlerinde tavan armatürleri (`Interior_CeilingLamp`), perde/korniş (`Interior_WindowCurtain`), priz/anahtar (`Interior_WallSwitchSet`), konsol piyano (`Interior_AcousticPiano`), şövale (`Interior_ArtEasel`) ve çay bahçesi sandalyeleri (`Prop_TeaChair`). Eğik çatılar üzerinde havada kalan su deposu/güneş paneli hatası (`FacadeDetailDresser`) giderildi. | `63_mosque`, `near_fishshop`, `13_dealership`, `BuiltWorldTests` (0 çakışma) |
| **Boğaz Asma Köprüsü ve Yol Altyapısı** | `WestShoreIslandExpansion.BuildBosphorusSuspensionBridge()` baştan kuruldu: 44 m ikiz çelik H-kuleler ve granit keson ayaklar (`Land_BosphorusPylon`), `+35°` dökme demir kablo manşetli beton ankraj odaları (`Land_BridgeAnchorage`), 3B kafes kirişli HGS/otoyol portal gantrileri (`Land_BridgePortalGantry`), tam boy aerodinamik altıgen çelik kutu kiriş tabliye (vapur geçişi için 7,80 m temiz alt kot), deniz tabanına (`-2,45 m`) oturan çekiç başlı viyadük ayakları, kelepçeli 40 segmentli parabolik ana kablolar ve gerçek yönlü gölgeler. Şehir caddelerine hemzemin rögar kapakları (`Road_ManholeCover`), yağmur mazgalları (`Road_StormDrain`), asfalt yamaları (`Road_AsphaltPatch`) ve hissedilebilir engelli rampaları (`Road_TactileRamp`) eklendi (`StreetInfrastructureDressing.cs`). Spor kompleksine 3 katlı tribünler (`Sport_Bleacher3Tier`), yedek kulübeleri (`Sport_TeamDugout`) ve top rafları (`Sport_BallRack`) yerleştirildi. | `61_bridge`, `near_pylon`, `near_anchorage`, `near_gantry`, `15_sports`, `-botMode bridge` (5/5 şerit maks. 3,5 cm adım, 95 km/sa sürüş 0 hata) |
| **Günlük Eşyalar, Elektronik, Aletler ve Silah** | Mağaza/market alışveriş sistemindeki 24 ürünün tamamı (`Item_BreadLoaf` .. `Item_SimitBox`), oto servis ve yıkamadaki 7 el aletinin tamamı (`Tool_PressureLance`, `Tool_FoamCannon`, `Tool_SprayGun`, `Tool_PolisherPad`, `Tool_RatchetWrench`, `Tool_ObdScanner`, `Tool_WorkLamp`), evcil hayvan kulübesi/mama kabı (`Prop_PetDoghouse`, `Prop_PetBowl`), kurye pizza kutusu (`Item_PizzaBox`), ilk yardım çantası (`Item_FirstAidCase`), üçgen reflektör (`Prop_WarningTriangle`), sokak müzisyeni seti (`Street_BuskSet`) ve çöp toplama nesneleri Blender 5.3 ile modellendi (`everyday_props.py`). `OW_Weapon_Sniper.fbx` üzerindeki ayrık bipod ayakları çelik boyundurukla gövdeye birleştirildi (`fix_weapon_sniper.py`). | `VerifyBounds` (0 hata), `EditMode` 144/144 |
| **Kara, İki Teker ve Binilebilir Deniz Filosu** | 31 adet 3-LOD Blender 5.3 `Fleet` modeli (`Resources/Fleet/*.fbx`: 9 otomobil `Coach_*`, 5 motosiklet `Moto_*`, 5 bisiklet `Bike_*`, 3 ticari/tarım aracı `Comm_*`, 8 binilebilir gemi/tekne `Marine_*`, 13 jant ve kaliper `Wheels_Fleet.fbx`) + 4 yeni gövde modifiye parçası (`Mod_AeroSplitter`, `Mod_SideSkirt`, `Mod_DualExhaust`, `Mod_HoodCrest`) + sahnede 29 binilebilir gemi (`NavalFleetManager`). | `FleetTests` (4/4), `FleetDriveCheck` (151 araç + 29 gemi, 0 hata) |
| **Merkezi PBR Kütüphanesi, Işık, Yağmur ve Su** | 33 fiziksel malzemeli `PbrMaterialLibrary.cs` (8 metal, 9 inşaat, 8 organik, 8 üretim; mevcut dokularla 0 MB şişme), küresel `_GlobalWetness` yağmur ıslaklığı (`WorldKit.shader`, `Ground.shader`, `GridroamLit.hlsl`, `Character.shader`, `GridroamSea.hlsl`), Boğaz Köprüsü kesonları çevresinde su köpüğü (`BosphorusSurface.shader`), geliştirilmiş kıyı batıkları (`Ship_Aground`) ve iki yakayı kapsayan **13 kutu yansıtmalı bölge yansıma probu + dinamik oyuncu/araç probu** (`UrpRealismLightingOverhaul.cs`). | Öğle (`14:00`), Altın Saat (`17:45`), Gece (`22:00`), Yaz Yağmuru (`_GlobalWetness=0,92`) renderları |
| **Mobil Optimizasyon ve 4 Kalite Profili** | `GraphicsTier` 4 kademeye çıkarıldı (`Low`, `Medium`, `High`, `Ultra`) ve HUD + Ana Menü Ayarlar çekmecesine bağlandı. 462 WorldKit modelinde 2-LOD + `WK_Shared` tek malzeme, 31 Fleet modelinde 3-LOD zinciri aktif. | 16 kamerada çizim süresi **3,40 → 3,14 ms (−%7,6)**, malzeme **−%9,1**, üçgen **−%2,3** |

---

## Tur 3 Görsel Karşılaştırma Galerisi

### 1. Boğaz Asma Köprüsü, Merkez Camii, Spor Kompleksi ve Oto Galeri (`Önce | Sonra`)
![Boğaz Köprüsü ve Cami Önce Sonra](docs/world-art/tur3_1_kopru_ve_cami.jpg)

### 2. Mahalle Sokak Altyapısı, Meydanlar, Gölet ve Batı Yakası (`Önce | Sonra`)
![Mahalle ve Kıyılar Önce Sonra](docs/world-art/tur3_2_mahalle_ve_kiyilar.jpg)

### 3. Mimari ve Yapısal Yakın Çekimler (H-Kule Kesonları, Kablo Ankrajları, Balıkçı Dükkânı, Kuşbakışı)
![Mimari Yakın Çekimler](docs/world-art/tur3_3_yakin_cekimler.jpg)

### 4. Aydınlatma Evreleri (Altın Saat, Gece), Yaz Yağmuru Islaklığı ve `Low` vs `Ultra` Kalite Profilleri
![Işık Hava ve Kalite Profilleri](docs/world-art/tur3_4_isik_hava_ve_kalite.jpg)

---

## Önceki Turlar (Tur 1 & Tur 2 Özeti — 23–24 Aralık 2026)

- **Tur 1 (23 Aralık 2026):** 35 `City_*` binası, 6 oyuncu aracı, 3 referans ağaç ailesi (`TR_Cinar`, `TR_FistikCami`, `TR_Selvi`), ortak `GRIDROAM/Ground` gölgelendiricisi ve 4 büyük deniz canlısı yenilendi.
  - ![Sokak ve doğa](docs/world-art/gercekci_1_sokak_doga.jpg)
  - ![Araç ve yol](docs/world-art/gercekci_2_arac_yol.jpg)
- **Tur 2 (24 Aralık 2026):** `GRIDROAM/Character` ten/kumaş/deri/saç gölgelendiricisi, `CharacterLook` vatandaş çeşitliliği, 12 ev mobilyası/dekoru, 4 ek deniz canlısı, `Sultanbeyli_HzOsmanCamii` ve `Land_AydosCastle` tamamlandı.
  - ![İkinci tur, önce ve sonra](docs/world-art/gercekci_3_ikinci_tur.jpg)
  - ![Karakterler ve deniz](docs/world-art/gercekci_4_karakter_deniz.jpg)

---

## Doğrulanan Test ve Performans Sonuçları

- **Derleme ve Sınır Denetimi (`WorldKitSceneSwap.VerifyBounds`):** 0 derleyici hatası, 0 `[WKB] COLLIDER` uyarısı (462 WorldKit modeli + 31 Fleet FBX).
- **EditMode NUnit Testleri:** **144 / 144 geçti (0 hata)** (`BuiltWorld_NothingStandsInsideAnotherThing`, `FleetTests`, `HudOverlapPlayTests`, `SportLocomotion_MixamoFeet_DoNotSlide` dahil).
- **Boğaz Köprüsü Sürüş ve Trafik Botu (`-botMode bridge`):** 5 şeritte maks. 3,5 cm yol adımı, 4/4 trafik akışı, 30 km/sa ve 95 km/sa çift yönlü sürüş 0 hata.
- **Filo Sürüş ve Denizcilik Denetimi (`FleetDriveCheck.Run`):** Çıkış kodu 0; tüm araç şasileri ve 29 binilebilir gemi/tekne doğrulandı.
- **Performans Raporu:** [WORLD_PERFORMANCE_REPORT.md](WORLD_PERFORMANCE_REPORT.md) (16 görünüm ortalaması: `3,40 ms → 3,14 ms`, `SetPass 114,2 → 113,9`, `Görünen malzeme 165,9 → 150,8`).

## Kalan Sınırlamalar

1. **Fiziksel Cihaz Termal ve FPS Ölçümü:** Tüm performans sayıları Apple Silicon üzerinde Unity batchmode ile ölçülmüştür; bağlı fiziksel Android/iOS cihaz bulunmadığından 20 dakikalık termal kararlılık, gerçek mobil GPU kare süresi ve düşük RAM (3–4 GB) cihaz açılış bellek ölçümü yayın öncesi gerçek telefonda doğrulanmalıdır.
2. **Karakter İskelet ve Baz Yüz Topolojisi:** Mevcut Mixamo karakter topolojisi ve animasyon bağları oyun içi sinematik/oturma/tutuş uyumluluğunu korumak amacıyla muhafaza edilmiş; görsel kalite `Character.shader` (ten altı saçılım, kumaş dokusu, saç çift bant parlaması ve dış mekân yağmur ıslaklığı) ile `CharacterLook.cs` gardırop çeşitliliği üzerinden yükseltilmiştir.

İlgili belgeler: [WORLD_ART_BIBLE.md](WORLD_ART_BIBLE.md), [WORLD_ASSET_INVENTORY.md](WORLD_ASSET_INVENTORY.md), [WORLD_MODEL_UPGRADE_TRACKER.md](WORLD_MODEL_UPGRADE_TRACKER.md), [MATERIAL_LIBRARY.md](MATERIAL_LIBRARY.md), [BLENDER_ASSET_PIPELINE.md](BLENDER_ASSET_PIPELINE.md), [WORLD_MODEL_QA.md](WORLD_MODEL_QA.md), [WORLD_PERFORMANCE_REPORT.md](WORLD_PERFORMANCE_REPORT.md).
