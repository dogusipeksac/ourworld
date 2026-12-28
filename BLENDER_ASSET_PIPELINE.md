# GRIDROAM – Blender model hattı

Bütün modeller Blender 5.3 ile, arayüz açılmadan, betikten üretilir. Aynı betik aynı modeli verir. Kaynak `.blend` dosyaları `Assets/` dışındadır ve pakete girmez.

`BL=/Applications/Blender.app/Contents/MacOS/Blender` kabul edilir; komutlar proje klasöründen çalışır.

| Ne | Betik | Komut | Çıktı |
|---|---|---|---|
| Bina, sokak, çiftlik, AVM, köprü, iç mekân, market eşyaları ve servis aletleri (462 WorldKit modeli) | `scripts/blender/worldkit/*.py` (`bridge_infra.py`, `everyday_props.py`, `civic.py`, `home.py`, `landmarks.py`, `sea.py` dahil) | `$BL -b --factory-startup --python scripts/blender/worldkit/export.py -- Ad` | `Resources/WorldKit/Ad.fbx` + `stats.json` |
| WorldKit çarpışma kutuları (özel köprü ayak/ankraj/gantri açıklıkları dahil) | `scripts/blender/worldkit/colliders.py` | `$BL -b --factory-startup --python scripts/blender/worldkit/colliders.py -- Ad` | `Resources/WorldKit/WK_Colliders.json` |
| Filo araçları, motosikletler, bisikletler, ticari/tarım araçları, 8 binilebilir gemi/tekne ve jant kütüphanesi (31 çok-LOD FBX) | `scripts/blender/fleetkit/*.py` | `$BL -b --factory-startup --python scripts/blender/fleetkit/export_fleet.py` | `Resources/Fleet/*.fbx` (L0/L1/L2) |
| Keskin nişancı tüfeği bipod bağlantı boyunduruğu onarımı | `scripts/blender/fix_weapon_sniper.py` | `$BL -b --factory-startup --python scripts/blender/fix_weapon_sniper.py` | `Resources/OurWorldLife/OW_Weapon_Sniper.fbx` |
| Eski uyumluluk araç gövdeleri | `scripts/blender/generate_cars_v2.py` | `$BL -b --factory-startup --python scripts/blender/generate_cars_v2.py -- <klasör> [Car_Sedan …]` | 6 gövde + `OW_CustomerCar.fbx` |
| Polis arabası, motosiklet, traktör, bisiklet (eski uyumluluk) | `scripts/blender/generate_vehicles_v2.py` | `$BL -b --factory-startup --python scripts/blender/generate_vehicles_v2.py -- <klasör> [OW_Bicycle …]` | `Resources/OurWorldLife/` |
| Deniz canlıları (sekiz tür) | `scripts/blender/generate_marine_life.py` | `$BL -b --factory-startup --python scripts/blender/generate_marine_life.py -- [önizleme klasörü] [Turtle …]` | `Resources/MarineLife/` |
| Ağaç, çalı, ot, yaprak atlası | `scripts/blender/generate_flora_v2.py` | `$BL -b --factory-startup --python scripts/blender/generate_flora_v2.py` | `Resources/OurWorldTrees/` |

`.blend` kaynakları: `scripts/blender/blend_sources/`.

## Değişmemesi gerekenler

- **Araç:** gövde nesnesi `Car_X`, çocukları `Car_Headlights`, `Car_Taillights`, `Car_ReverseLights`. Malzeme sırası BodyPaint, TrimDark, Glass, Chrome, (SUV'da WheelRubber), InteriorDark, ReverseLight. Unity alt mesh numarasını *ilk kullanılan yüze* göre verir; bu yüzden yüzler dışa aktarmadan önce malzeme sırasına dizilir. Sıra bozulursa koltuklar gövde rengine boyanır.
- **Araç mesh'i okunabilir** kalmalı (`isReadable: 1`); çarpışma hasarı köşeleri oynatır.
- **Aks yeri** prefab'daki tekerleklerle aynıdır; çamurluk oraya kesilir. Tekerlek, WheelCollider ve süspansiyon ayrı nesnedir, dokunulmaz.
- **Deniz canlısı:** boy 1 birim, burun +z, `uv.x` burundan kuyruğa 0–1 (ahtapot, ıstakoz, denizanasında kolun serbestliği). Yüzme dalgası bu değeri okur.
- **Ağaç kartı:** köşe rengi R = rüzgâr miktarı, G = ortam gölgesi.
- **City_\* binalar:** `colliders.py` bu modeller için yeniden çalıştırılmaz; balkon ve klima yalnız görüntüdür, çarpışma eskisiyle aynı kalır.
- `.meta` dosyaları korunur; GUID değişirse prefab bağlantısı kopar.

## Dışa aktarma ayarı

`FBX_SCALE_ALL`, `axis_forward='Z'`, `axis_up='Y'`, `bake_space_transform=True`. Boş kök altında parça taşıyan modelde (OW_CustomerCar) parçalar önce Blender eksenine çevrilir; yoksa model Unity'de burnunun üstüne dikilir.

## Denetim sırası

1. Blender önizlemesi, arka yüz ayıklama açık. Kapalıyken ters yüzler görünmez.
2. FBX kopyaya aktarılır, ana projedeki açık editöre dokunulmaz.
3. Oyundan yakın kare: `-botMode artaudit -artNear "n1:Vehicle_PlayerSedan:35:5.5:1.5"` (ad : açı : uzaklık : yükseklik).
4. Aynı kameradan önce/sonra ve `views.csv` ile üçgen, SetPass, çizim süresi karşılaştırması.
5. EditMode testleri ve ilgili oyun botu.
