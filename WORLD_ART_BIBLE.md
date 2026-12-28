# GRIDROAM – Dünya sanat rehberi

Bu rehber oyundaki en iyi modellerden (çınar ve fıstık çamı, Atlaspark cephesi, köprü, göl, Aydos Kalesi, yel değirmeni, araba gövdeleri) ölçülerek çıkarıldı. Yeni her model buna uyar.

## 1. Yön

- **Yarı gerçekçi, telefona uygun açık dünya.** Gerçek oran, gerçek malzeme, yaşanmış yüzey; fotoğraf değil, oyuncak da değil. İstanbul'un Sultanbeyli–Aydos dokusu ve kurgusal Kuzeyyaka adası.
- Öncelik sırası: silüet → oran → renk dağılımı → malzeme ayrımı → büyük ayrıntı → orta ayrıntı → vertex rengi ve pişmiş gölge → en son geometri.
- Her ayrıntının görevi vardır: su indiren boru, camı koruyan denizlik, tabelayı taşıyan konsol. Görevi olmayan kutu eklenmez.
- Zayıf model ışıkla saklanmaz.

## 2. Ölçü ve oran

| Öğe | Ölçü |
|---|---|
| Birim | 1 Unity birimi = 1 m; insan 1,75 m |
| Kat yüksekliği | 3,05–3,25 m; zemin kat 3,3–3,6 m |
| Kapı | 1,0–1,6 × 2,3–2,4 m |
| Pencere | 1,1–1,75 × 1,3–1,45 m, denizlik zeminden 0,9–1,1 m |
| Pencere derinliği | 12–22 cm (duvara gerçek oyuk) |
| Saçak | 45–105 cm taşar, 14–16 cm alın tahtası |
| Subasman | 40–50 cm, duvardan 6 cm önde |
| Balkon | 1,2–1,5 m derin, korkuluk 0,9–1,0 m |
| Kaldırım | 12–14 cm bordür |

- Köken noktası zeminde, modelin ön yüzü Blender'da **+Y**, Unity'de yerel **+Z**.
- Var olan bir modelin yerine geçen model aynı köken, ölçek ve taban alanını korur. Var olan çarpıştırıcılar yerinde kalır; açıkta duran yeni modeller `WK_Colliders.json` içindeki, gövde hizasına (0,28–2,0 m) göre hesaplanmış en çok 12 kutuyla katılaşır. Çatı, kiriş ve bordür yolu kapatmaz.

## 3. Palet

Orta doygunluk; duvarlar açık ve sıcak, vurgu rengi küçük alanda.

| Grup | Renkler |
|---|---|
| Sıva | `#DCCB9C` hardal, `#D9BBA6` şeftali, `#C48A80` gül, `#E8E1D2` krem, `#D3D3CE` açık gri, `#C9A890` pas pembesi; sokaktaki çeşitlilik `CityBlocks` renk tablosundan gelir |
| Kiremit / arduvaz | `#A8634D`, `#8E5A4C`, `#5B6470` |
| Beton, taş | `#A9A59B`, `#8C877D`, `#B9B4A8`, `#C9BFA9` |
| Ahşap | `#8A5A34`, `#573822`, `#B98B58` |
| Metal | `#A4AAAE` galvaniz, `#2E3236` koyu boya, `#C79A3C` pirinç |
| Vurgu | kırmızı `#B8362B`, mavi `#255F9E`, yeşil `#2F6B4A`, sarı `#DDA32C`, turkuaz `#2B8583` |
| Yaprak | `#557D3A`, `#3F632F`, `#7A9A48` |

- Bir modelde en çok 1 ana renk + 1 ikinci renk + 1 vurgu.
- Saf siyah ve saf beyaz yok. En koyu `#23252A`, en açık `#EFEEEA`.

## 4. Malzeme ve Aydınlatma Standartları

1. **WorldKit Ortak Malzemesi (`Resources/WorldKit/WK_Shared.mat` — `GRIDROAM/WorldKit`):**
   Yeni dünya, yapı, köprü parçası, iç mekân ve küçük eşya modellerinin tümü tek malzeme kullanır:

| Veri | Yeri |
|---|---|
| Renk | vertex rengi RGB (sRGB) |
| Pişmiş gölge (AO) | vertex rengi A, Blender'da ışın izlemeyle |
| Yüzey sınıfı | UV1.x: boya, sıva, beton, taş, tuğla, kiremit, ahşap, boyalı metal, metal, pencere, ışık, kumaş, lastik, yaprak, vitrin, toprak |
| Renk yuvası / pencere tohumu | UV1.y |
| Yüzey dokusu | 512 px tek doku (`WK_Detail`), kanallara paketli, ASTC, mipmap açık |
| Küresel yağmur ıslaklığı | `_GlobalWetness` (`0..1`, `NeighborhoodWeatherSystem` sürer; iç mekânda `_WorldIndoor=1` ile otomatik sıfırlanır) |

2. **Merkezi 33-Yüzeyli PBR Malzeme Kütüphanesi (`Scripts/World/PbrMaterialLibrary.cs`):**
   Kodla üretilen yol, köprü tabliyesi, rıhtım, iç mekân döşemesi ve özel yüzeyler yeni malzeme kopyası üretmek yerine `PbrMaterialLibrary.Get(PbrSurfaceId)` üzerinden paylaşımlı, GPU-instanced ve mevcut `Resources/OurWorldTheme/Textures/` dokularını kullanan (0 MB paket şişmesi) 33 fiziksel yüzeyden seçilir:
   - **Metaller (8):** `BrushedAluminum`, `StainlessSteel`, `PaintedMetal`, `GalvanizedSteel`, `Chrome`, `Iron`, `WeatheredMetal`, `Copper`.
   - **Yapı / İnşaat (9):** `Concrete`, `Plaster`, `Brick`, `NaturalStone`, `Marble`, `Granite`, `CeramicTiles`, `Asphalt`, `PavingStones`.
   - **Organik (8):** `NaturalWood`, `PaintedWood`, `Leather`, `Fabric`, `Carpet`, `Soil`, `Grass`, `TreeBark`.
   - **Üretim / Endüstriyel (8):** `Rubber`, `MattePlastic`, `GlossyPlastic`, `CarbonFiber`, `AutomotivePaint`, `Glass`, `Acrylic`, `ElectronicDisplay`.

3. **Aydınlatma, Hava Durumu ve Yansıma Probları (`UrpRealismLightingOverhaul.cs`):**
   - **6 Zaman Evresi:** Sabah (`05:30–08:30`), Öğle (`08:30–14:30`), İkindi (`14:30–16:48`), Altın Saat (`16:48–18:30`), Gün Batımı (`18:30–19:48`) ve Gece (`19:48–05:30`) + Bulutlu ve Yaz Yağmuru (`SummerShower`).
   - **13 Kutu Yansıtmalı (Box-Projected) Bölge Yansıma Probu + Dinamik Oyuncu/Araç Probu:** Doğu Adası (9 bölge) ve Boğaz Köprüsü + Batı Yakası (Üsküdar–Kadıköy, Galata–Beşiktaş, Sultanahmet–Kapalıçarşı, Boğaz Köprüsü) genelinde zaman dilimli (`IndividualFaces`) güncellenir.
   - **4 Grafik Kalite Profili (`GraphicsTier`):** `Low` (`Düşük`), `Medium` (`Orta`), `High` (`Yüksek`), `Ultra` (`Ultra`) — tüm kademelerde aynı sanatsal kimlik korunur; gölge mesafesi, kaskad sayısı, MSAA, LOD bias, `_WorldRich`, yansıma çözünürlüğü (128 / 256 px) ve trafik yoğunluğu donanıma göre ölçeklenir.

- Pürüzlülük sınıftan gelir; aynı malzeme her modelde aynı parlaklıktadır.
- Renk çeşidi yeni malzemeyle değil `MeshRenderer.SetShaderUserValue` ile verilir. Böylece SRP Batcher bozulmaz.
- Pencere, vitrin ve lamba gece kendiliğinden ışır.
- Saydamlık yalnız gerçekten içi görülen camda: araç, tekne ve otobüs camı, seranın camı.

## 5. Kenar

- Oyuncunun yakından gördüğü köşelerde 2–7 cm tek kırık pah.
- 40 m'den uzakta kalan yapılarda pah yok; saçak, söve ve kat silmesi yeter.
- Yuvarlak gövde: yakın eşyada 10–16, uzakta 6–8 kenar.

## 6. Aile kuralları

- **Konut:** subasman, kat silmesi, söveli ve denizlikli pencere, saçak ya da harpuşta, oluk ve iniş borusu, kapı üstü saçak. Arka ve yan cephe boş bırakılmaz.
- **Dükkân:** vitrin, eşik, tabela, tente. Tabela yazısı harf geometrisiyle; en az 28 cm.
- **Sanayi ve servis:** taşıyıcı dikme, sac cephe, kepenk, sarı-siyah çarpma koruması, zeminde derz ve kılavuz çizgi.
- **Çiftlik:** ahşap dikme ve çapraz, sac çatı, taş taban. Her hayvan barınağının silüeti farklıdır.
- **Araç:** tek parça eğri sac, kesilmiş çamurluk ve kıvrık dudağı, cam fitili, kapı ve kaput aralığı, far yuvası, ayna, plaka. Sac yüzeye yapıştırılmış kutu tampon ya da boru kemer yok.
- **Bitki:** gövdeden dala geçiş, katmanlı taç, altta koyu üstte açık ton, toprağa oturan taban.
- **Yol ve altyapı:** bordür, derz, çizgi, ızgara, konsol. Direk tabanda flanşla biter, tabela yüzünü delip geçmez.
- **AVM ve dükkân içi:** gövde + süpürgelik + tezgâh üstü (1,20 m); raflar dolu ve tek mesh. Ahşap açık meşe, metal koyu gri; mağaza rengi yalnız tezgâh cephesinde ve tabelada. Küçük nesne tezgâhın üstünde kalır.
- **Küçük eşya:** taşıyan parça + ana gövde + bağlantı noktası + tek vurgu.

## 7. Üçgen bütçesi (LOD0)

| Kategori | Bütçe | Not |
|---|---:|---|
| Küçük dekor | 20–150 | |
| Tabela | 20–100 | harfli tabelada 250'ye kadar |
| Lamba | 80–300 | |
| Sokak mobilyası | 50–300 | etkileşimli olanda (tezgâh, ATM, büfe) 900'e kadar |
| Kaya | 30–200 | |
| Ağaç | 100–500 | referans TR ağaçları LOD'lu olduğu için muaf |
| Araç | 300–1.200 | oynanabilir araba 9.000'e kadar (kokpit dahil, Mesh LOD açık); otobüs ve vapur özel sınıf |
| Deniz canlısı | 6.000–9.500 | aynı anda en çok bir ziyaretçi ve bir kaplumbağa görünür |
| Küçük bina | 200–800 | |
| Orta bina | 500–1.500 | içine girilen evde 2.600'e kadar |
| Büyük bina | 1.000–3.000 | |
| Özel yapı | 2.000–5.000 | yalnız birer kez bulunan anıtlarda daha fazla |

Bütçeyi aşan modellerin tam listesi `WORLD_MODEL_QA.md` içindedir.

## 8. LOD

- 6 m'den büyük: LOD0 ekranın %17'sine, LOD1 %5,5'ine kadar, sonra %1,2'de kaybolur.
- 2,5–6 m: %12 / %1,4. Daha küçük: %12 / %1,8 ve uzak LOD gölge düşürmez.
- LOD1 üçgeni %40–65 azaltır; silüet ve renk aynı kalır, iç ayrıntı ve küçük profil düşer.
- Dokunulmayan ağır modellerde (karakter, araba, hayvan) Unity Mesh LOD kullanılır. Hata eşiği 1 piksel olduğundan geçiş görünmez.

## 9. Yeni model eklemek

1. `scripts/blender/worldkit/` içinde uygun dosyaya `@model('Ad', cat='...')` ile bir işlev yaz.
2. Dışa aktar: `Blender -b --factory-startup --python scripts/blender/worldkit/export.py -- Ad`
   Ardından çarpışma kutularını üret: `Blender -b --factory-startup --python scripts/blender/worldkit/colliders.py -- Ad`
3. Oyunda `WorldKit.Place("Ad", parent, konum, açı)` ile yerleştir. Aynı adlı eski FBX sahnede varsa `WorldKitSceneSwap` yerini kendiliğinden alır.
4. `OurWorld/Art/Verify WorldKit Bounds` ile ölçüyü denetle, `-botMode artaudit` ile oyun kamerasından bak.
5. `python3 scripts/blender/worldkit/world_docs.py` ile belgeleri yenile.
