# GRIDROAM – Malzeme kütüphanesi

Amaç: az malzeme, az doku, çok çeşit. Yeni malzeme açmadan önce buradan seç.

| Malzeme / gölgelendirici | Nerede | Doku | Not |
|---|---|---|---|
| `WK_Shared` (`GRIDROAM/WorldKit`) | 462 WorldKit modeli (bina, köprü kulesi/ankrajı, cami, iç mekân, sokak altyapısı, 24 market eşyası, 7 servis aleti) | `WK_Detail` 512, dört kanala paketli: R sıva gürültüsü, G tuğla, B ahşap, A kiremit | Renk ve ortam gölgesi köşe renginde, yüzey sınıfı UV1.x. Kabartma aynı dokudan hesaplanır. `_GlobalWetness` ile açık havada gözenekli yüzey koyulaşması ve ıslak film parlaklığı |
| `PbrMaterialLibrary` (`Scripts/World/PbrMaterialLibrary.cs`) | 33 paylaşımlı PBR yüzey kimliği (`PbrSurfaceId`) | `Resources/OurWorldTheme/Textures/` içindeki mevcut albedo + normal dokuları (0 MB ek boyut) | 8 Metal (`BrushedAluminum`, `StainlessSteel`, `PaintedMetal`, `GalvanizedSteel`, `Chrome`, `Iron`, `WeatheredMetal`, `Copper`), 9 İnşaat (`Concrete`, `Plaster`, `Brick`, `NaturalStone`, `Marble`, `Granite`, `CeramicTiles`, `Asphalt`, `PavingStones`), 8 Organik (`NaturalWood`, `PaintedWood`, `Leather`, `Fabric`, `Carpet`, `Soil`, `Grass`, `TreeBark`), 8 Üretim (`Rubber`, `MattePlastic`, `GlossyPlastic`, `CarbonFiber`, `AutomotivePaint`, `Glass`, `Acrylic`, `ElectronicDisplay`). Statik önbellekli ve GPU Instancing açık |
| `GRIDROAM/Ground` | çim, asfalt, şehir ve ilçe yolları | var olan çim ve asfalt dokuları + `WK_Detail` R | Dünya koordinatından kaplanır; ikinci döndürülmüş ölçek döşeme tekrarını kırar. `_GlobalWetness` ile yağmurda koyu asfalt ve mikro su birikintisi aynası |
| `GRIDROAM/Foliage` | ağaç, çalı, ot | `TR_LeafAtlas_Albedo` 1024, `TR_GrassAtlas`, uzak resimler | Rüzgâr ekran kartında; her ağaçta küçük renk farkı; yumuşak LOD geçişi |
| `GRIDROAM/Coachwork` (`Automotive/Coachwork.shader`) | 31 `Resources/Fleet/*.fbx` kara, iki teker ve deniz taşıtı | yok (metalik pul + vernik + cam yansıması) | 9 araba, 5 motosiklet, 5 bisiklet, 3 ticari/tarım aracı, 8 binilebilir gemi/tekne ve 13 jant/lastik ailesi; 3 kademeli LOD ile tek paylaşımlı otomotiv gölgelendiricisi |
| `GRIDROAM/BosphorusSurface` ve `GRIDROAM/LakeSurface` | Boğaz, koylar, Zümrüt Göleti | prosedürel çift katmanlı dalga eğimi (`_Waves`) | Fresnel gökyüzü yansıması, güneş/ay parıltısı, kıyı ve Boğaz Köprüsü keson ayakları çevresinde köpük/sığlık geçişi, yağmurda kapalı gökyüzü yansıma uyumu |
| `GRIDROAM/Character` (`Characters/Character.shader`) | oyuncu ve tüm şehir vatandaşları | karakter fotoğraf atlası + normal haritası | Tek malzeme üzerinde `SetShaderUserValue` ile ten, kumaş, deri ve saç ayrımı; açık havada `_GlobalWetness * (1 - _WorldIndoor)` ile ıslak kumaş/deri/saç tepkisi |
| `MAT_Sedan_*`, `MAT_Car_*` | eski prefab araç uyumluluk katmanı | yok | Boya, cam, krom, koyu plastik, lamba. Oyuncunun boyası yalnız BodyPaint yuvasına uygulanır |
| Dalış malzemesi (`GRIDROAM/DiveCreature`) | balık, resif, 8 deniz canlısı | yok | Köşe rengi + kıvrılma dalgası |
| `MAT_OW_*` | kod kütüphanesinin eski modelleri | ortak küçük normal dokular | `OurWorldModelLibrary` addan seçer |

## Kurallar

- `_WorldRich` genel anahtarı Düşük grafikte 0'dır: duvar kabartması, yağmur izi ve asfalt çatlağı kapanır, doku okuması azalır.
- `WorldSurface.Adapt(material)` kodla kurulan çim ve asfaltı ortak zemin malzemesine çevirir. Yeni zemin kuran kod bunu çağırır.
- 4K doku yok. Büyük yüzey 1024, ortak ayrıntı 512, küçük eşya dokusuz (köşe rengi).
- Her modele ayrı malzeme açılmaz; renk çeşidi köşe rengi ya da `SetShaderUserValue` ile verilir.
- Malzeme adında "Car" geçerse eski boyama kodu onu gövde boyası sanır. Lastik, krom ve plastik adlarından bu yüzden "Car" kaldırıldı.
