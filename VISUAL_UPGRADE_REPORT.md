# GRIDROAM – Gerçekçilik turu raporu

Tarih: 23 Aralık 2026. Karşılaştırma tabanı: 1.3.7 sürümü. Durum: **birinci (23 Aralık) ve ikinci tur (24 Aralık) bitti; telefon ölçümü yapılmadı** (aşağıda "Kalan işler").

## Yapılanlar

| Alan | Değişen | Oyunda kontrol |
|---|---|---|
| Binalar | 35 `City_*` binası ayrıntılandırıldı; bütün WorldKit duvarlarında kabartma, yağmur izi, solma | sokak, kuşbakışı, gece, yağmur |
| Araçlar | Altı oyuncu gövdesi ve galeri arabası yeniden kuruldu; kokpit, aks ve malzeme sırası aynı | sedan ve pikap; diğer dört gövde yalnız Blender önizlemesinde |
| Doğa | Üç ağaç, ot, iki çalı, yaprak atlası, uzak resimler | sokak, göl |
| Zemin ve yol | Ortak çim/asfalt gölgelendiricisi, W kesitli bariyer, yuvarlak direk, yeni cadde lambası ve yüksek gerilim direği, yapraklı çit | sokak, sanayi |
| Deniz | Yunus, köpekbalığı, balina, kaplumbağa; mercan renkleri | dalış botu |
| Işık | Doğal ton eşleme, ölçülü renk düzeltme | gündüz, gece, yağmur |

Düzeltilen eski hata: galeri ve yarış arabalarının lastik, krom ve plastik parçaları gövde rengine boyanıyordu.

## Ölçüm

Android AAB 165,4 MB → 164,8 MB. Kamera ölçümleri: [WORLD_PERFORMANCE_REPORT.md](WORLD_PERFORMANCE_REPORT.md). Testler: [WORLD_MODEL_QA.md](WORLD_MODEL_QA.md). **Telefonda FPS, ısınma ve bellek ölçülmedi.**

## Önce / sonra

![Sokak ve doğa](docs/world-art/gercekci_1_sokak_doga.jpg)
![Araç ve yol](docs/world-art/gercekci_2_arac_yol.jpg)

Resimler lamba direği düzeltmesinden önce çekildi; ikinci resimdeki buruşuk direk artık düz.

## İkinci tur (24 Aralık 2026)

| Alan | Değişen | Oyunda kontrol |
|---|---|---|
| Karakterler | Ten, kumaş, deri ve saç için ayrı ışık hesabı (`Resources/Characters/Character.shader`). Yayaların ten, saç ve kıyafet rengi kişiye göre değişir (`CharacterLook.cs`). Oyuncu da aynı gölgelendiriciyi kullanır. Yüz ve vücut modeli, iskelet ve animasyon **aynı** | yayalar yakından, oyuncu arkadan görüldü; polis üniforması görülmedi |
| Araçlar | Polis arabası, motosiklet, traktör, bisiklet yeniden modellendi | üçü görüldü; traktör yalnız Blender önizlemesinde |
| Ev içleri | 8 mobilya, 4 satın alınan dekor ve akvaryum balığı; odadayken duvarda yağmur izi yok | koltuk, masa, çay sehpası, dekorların dördü; diğerleri yalnız Blender önizlemesinde ya da uzaktan |
| Deniz | Ahtapot, ıstakoz, kılıç balığı, denizanası artık modellenmiş | dalış botu |
| Cami ve kale | Hz. Osman Camii (dış, iç, şadırvan) ve Aydos Kalesi | dıştan ve cami içinden |

![İkinci tur, önce ve sonra](docs/world-art/gercekci_3_ikinci_tur.jpg)
![Karakterler ve deniz](docs/world-art/gercekci_4_karakter_deniz.jpg)

Android AAB: 167.969.421 bayt, 1.3.7'ye göre +%1,5 (sınır +%10).

Bulunan ve düzeltilen: karakter gölgelendiricisi önce Metal'de, sonra yalnız GLES3'te derlenmiyordu; minber ve vaaz kürsüsü sütunlara giriyordu; satın alınan koltuk takımının sehpası eski sehpanın içinde duruyordu.

## Kalan işler (yapılmadı)

1. **Telefon ölçümü:** ortalama ve %1 düşük FPS, GPU süresi, ısınma, bellek. Bağlı telefon yoktu. Yayından önce gerekli.
2. **Karakter modeli:** yüz ve vücut ağları aynı; ayrı model ister.
3. **Eşya:** oyun tekerlekleri, raf ürünleri ve tezgâhtaki yiyecekler, silahlar, olta takımı.
4. **Batık:** kodla kurulan hâli korundu.
5. **Diğer yapılar:** Abdurrahmangazi Merkez Camii ve öteki tekil yapılar birinci turdaki yüzeyle duruyor.

Devam etmek için: [BLENDER_ASSET_PIPELINE.md](BLENDER_ASSET_PIPELINE.md), [MATERIAL_LIBRARY.md](MATERIAL_LIBRARY.md); model tablosu [WORLD_MODEL_UPGRADE_TRACKER.md](WORLD_MODEL_UPGRADE_TRACKER.md) sonunda.
