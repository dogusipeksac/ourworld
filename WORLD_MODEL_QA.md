# GRIDROAM – Model kalite denetimi

> `scripts/blender/worldkit/world_docs.py` ile üretilir; metin `audit/qa_head.md` içindedir.

## Denetim ölçütleri

Her yeni model şu sırayla geçti: Blender önizlemesi (önden ve arkadan) → dışa aktarma → Unity'de ölçü karşılaştırması → oyun kamerasından gerçek ışıkta görüntü.

| Ölçüt | Yöntem | Sonuç |
|---|---|---|
| Boş ya da yer tutucu yüzey | 71 oyun görünümü, gözle | Dış dünyada, AVM katlarında ve havuzda kalan görülmedi |
| Ters yüz, delik | Arka yüz ayıklama açık önizleme ve oyun görüntüsü | Bulunanlar düzeltildi |
| Ölçek ve taban | `Verify WorldKit Bounds`: aynı adlı 45 modelde eski ve yeni kutu | 38 uyumlu, 7 fark (aşağıda) |
| Malzeme eksikliği | Tek malzeme; gölgelendirici hatası günlükten arandı | 0 hata |
| Kırık bağlantı | Eski FBX, prefab ve GUID yerinde; değişim sahne işlenirken yapılır | Eksik bağlantı yok |
| Çarpışma | `colliders` botu, eski ve yeni oyun | Görünür karşılığı olmayan çarpıştırıcı 58 → 57; yeni görünmez duvar yok |
| Gece görünümü | Saat 22.00'de 10 görünüm | Pencere, vitrin ve lambalar doğru |
| LOD | LOD1 ve Mesh LOD yakın/uzak görüntü | Duran görüntüde bozulma yok; hareketli geçiş cihazda izlenmeli |

## Ölçü farkı olan 7 model

BlueApartman81, GreyPinkHouse46, HalfBrickHouse, House66South_Hafsa, ModernApartman, PeachCornerHouse ve WhiteVillaEast 0,7–1,7 m **daha yüksek**. Sebep: eski düz kapağın yerine gerçek çatı, baca ya da parapet geldi. Taban alanı, kapı yeri ve çarpıştırıcılar aynı.

## Bilinçli bırakılanlar

- Market/mağaza raflarından sepete eklenen 24 ürün (`Item_<ShopPropVisual>`) ve oto servis / oto yıkama el aletlerinin 7'si de (`Tool_<ServiceTool>`) artık Blender 5.3 ile modellenmiş WorldKit parçalarıdır (`scripts/blender/worldkit/everyday_props.py`). Yalnız süpürge sapı, olta misinası, fıskiye su huzmesi gibi ince çizgisel efekt parçaları hafiflik için prosedürel kaldı.
- AVM'de cam korkuluk, cam duvar, tavan ışığı ve ince tavan kirişleri düz biçimde kaldı; gerçekte de düz levhalar. Tezgâh, raf, masa, koltuk, asansör, yürüyen merdiven, havuzlu fıskiye ve çatı katı yeni modellerle kuruluyor.
- `Istanbul_StreetCat.fbx` hâlâ bazı sahne kedilerinde kullanılıyor; davranış kodu parça adlarına bağlı olduğu için değiştirilmedi.

## Oyun testleri

Hepsi Unity editöründe, projenin kopyasında çalıştırıldı.

| Test | Sonuç |
|---|---|
| EditMode | Ana projeye aktarılan son hâlde 112/112 |
| Servis bölmesi, işletme | Aktarılan son hâlde baştan sona tamam |
| Çiftlik, traktör, modifiye, tünel yıkama, araç bakımı, simülasyon menüsü | Tamam, hata bildirimi yok |
| Simit tezgâhı ve sokak müziği | Botla baştan sona oynandı: 6 müşteri, 100 TL; 15 bahşiş, 84 TL |
| AVM, havuz ve ev deposu etkileşimleri | 149 nokta tek tek denendi: ölü düğme yok, hata yok |
| Otobüs | Son koşuda altı denemenin altısında yürüdü (yolcu ve şoför, üç yer). Önceden başlangıçta takılıyordu: Fatih Bulvarı atlayış rampası güzergâhtaydı; (44, 136) → (−106, 136) taşındı. Önünde trafik aracı durursa otobüs de bekler |
| Atlayış rampası | Yeni yerinde 72 ve 112 km/sa ile atlandı, ikisi de sayıldı. Önceden araç rampadan çıkmadan uçuş bitmiş sayılıyordu. Başka hiçbir rampa güzergâha değmiyor (en yakını 27 m) |
| Şehir | Son çarpışma düzeltmesiyle koştu; hata bildirimi yok, birkaç "etkileşim çıkmadı" notu eski oyunda da var (yerleri değişiyor) |
| Görevler | 200 saniyelik kısmi koşu; takıldığı yerler eski oyunla aynı. 38 görevin tamamı oynanmadı |
| Vale | Botun iki hatası eski oyunda da aynı; bu işten kaynaklanmıyor |
| Otopark, taksi ve dolmuş | Koştu, hata bildirimi yok |

Testlerin yakaladığı ve düzeltilen hata: genel çarpışma sistemi yeni modellerin çevresine tek büyük kutu koyuyordu; lift bölmesinde tamir başlamıyordu. Artık her modelin gerçek biçimine uyan kutuları var.

Kararsız test: `HudOverlapPlayTests.MainMenuOpen_NoGameplayHudGraphicIsVisible` beş koşunun birinde düştü (sürüş HUD'ında iki düğme çakışması), sonraki üç koşuda geçti.

## Doğrulanmayanlar

- Gerçek telefon ya da tablette hiçbir şey denenmedi.
- Hareket hâlindeyken LOD geçişi gözle izlenmedi; yalnız duran görüntülere bakıldı.
- İşletmede çalışan görevlinin yeni görünümü ekranda görülmedi.
- Taktik arena için ayrı oynanış botu çalıştırılmadı; yalnız görüntüsüne bakıldı.

## Gerçekçilik turu

| Sınama | Sonuç |
|---|---|
| EditMode | 112 testin 111'i ilk koşuda geçti. `SportLocomotion_MixamoFeet_DoNotSlide` düştü, tek başına tekrar koşunca geçti (kare hızına bağlı kararsız test) |
| Dalış, balık tutma, dalış canlıları | Tamam, hata bildirimi yok |
| Otopark, araç bakımı, tünel yıkama, işletme, modifiye | Tamam, hata bildirimi yok |
| Çarpışma (`solid`), yumuşak belirme (`softcull`), ev içleri | Tamam |
| Şehir | Hata yok. İki televizyonda botun "etkileşim çıkmadı" notu var; bu tür notlar eski oyunda da vardı, bu iki tanesi ayrıca karşılaştırılmadı |
| Gece (22.00), yağmur, Düşük grafik | Dörder görünüm gözle incelendi; pembe malzeme ya da siyah yüzey yok |
| Konsol | Oyun kodundan istisna yok. Her koşuda görülen tek istisna Unity editörünün arama dizininden (`UnityEditor.Search`) geliyor |

Bulunan ve düzeltilen: duvar kabartması lamba direğine de uygulanıyordu, metal buruşuk görünüyordu; boya ve metal artık düz.

Bu turda oynanmayanlar: görevler, çiftlik, otobüs, taktik arena, çok oyunculu, kayıt dosyası yükleme. Bu sistemlerin kodu değişmedi. Telefon denenmedi.

## Gerçekçilik turu 2 (24 Aralık 2026)

| Sınama | Sonuç |
|---|---|
| EditMode | Son kodla 137 testin 136'sı geçti. Kalan: `SportLocomotion_MixamoFeet_DoNotSlide` (paket derlenirken düştü; tek başına tekrar koşunca geçti, bilinen kararsız test) |
| İç içe geçen parça (`clash`) | 0 bulgu; minber ve vaaz kürsüsü taşındı |
| Dalış canlıları (`divelife`), ev içleri (`inside`) | Tamam |
| Android AAB | Derlendi; gölgelendirici hatası yok (GLES3 ve Vulkan) |

Test kopyaları artık kendi kayıt klasörünü kullanmalı: `ProjectSettings.asset` içindeki `companyName` kopyada değiştirilir. Yoksa bot, ana projedeki editörün kayıt dosyasına yazar.

Oynanmayanlar: çalınan polis arabasının yan yazısı, polis kovalamacası, traktör sürüşü, görevler, çok oyunculu. Telefon denenmedi.


## Görünmez engel taraması (24 Aralık 2026)

`unseen` botu oyuncunun gövdesini haritada her yarım metrede bir yürütür (61 + 62 durak, 4,66 milyon nokta) ve değdiği her yerde görünen bir yüzey arar.

| | Önce | Sonra |
|---|---|---|
| Yürüyeni durduran görünmez engel | 136 | 4 |
| Yalnız aracın takılacağı alçak engel | 26 | 1 |

Kalanlar: Gürsu Sokağı kalesinin eğik filesinin arkası (2 kayıt), deniz tabanındaki kumsal kenarı (2 kayıt), taktik arenadaki A platformunun kenarı (alçak).

Nedenler ve düzeltmeler:
- 17 kadar model dosyası boyunu kök düğümünde (100 kat) taşıyordu; yerleştirirken bu silindiği için model yüzde bir boyda çiziliyor, çarpışması tam boyda kalıyordu (simit arabası, çeşme, çay masası, çiçeklik, tente, tramplen, domates, ayçiçeği, atış hedefleri, spoyler, port bagaj). `OurWorldModelLibrary.InstantiateModel` artık boyu koruyor; `ModelsPlacedByName_KeepTheirRealSize` testi bunu denetliyor.
- Hamidiye binalarında eski modele göre konmuş, yeni binaya uymayan tek kutu vardı: ölçülmüş kutularla değişti (`WorldKitSceneSwap.DropOldBox`).
- Kutu ölçen araç (`colliders.py`) havuz, kum havuzu gibi üstü açık şeyleri dolduruyor, şemsiye ve balkon gibi çıkıntıları yere kadar indiriyordu.
- Tek tek: mahalle lambaları, köprü rampasının korkuluğu, yüksek gerilim direğinin ayak arası, kule ve dönme dolap kutuları, pist korkuluğu uçları, galeri döner tablası, camideki eski minber kutusu.

Sınama: EditMode 138/138, `clash` 0, `solid` denetiminde yeni geçilir hale gelen yapı yok, `solidwalk` ve ev içleri tamam. Telefonda denenmedi.

Çalıştırma: `-botMode unseen -part 0|1` ya da tek yer için `-at "x,z;x,z"`.

## Kapsamlı Görsel Kalite Yükseltmesi – Tur 3 (26 Aralık 2026)

Bu turda 62 yeni/yükseltilmiş WorldKit FBX modeli (`bridge_infra.py`, `everyday_props.py`, `civic.py`, `home.py`, `landmarks.py`, `sea.py`), 31 adet 3-LOD `Fleet` kara/iki teker/binilebilir deniz taşıtı (`Resources/Fleet/*.fbx` + 29 binilebilir gemi/tekne), merkezi 33-yüzeyli `PbrMaterialLibrary`, `_GlobalWetness` yağmur ıslaklığı, 13 kutu yansıtmalı bölge yansıma probu (`UrpRealismLightingOverhaul`) ve 4 grafik kalite profili (`Low`, `Medium`, `High`, `Ultra`) entegre edilip doğrulandı.

| Sınama | Sonuç |
|---|---|
| `WorldKitSceneSwap.VerifyBounds` | 462 WorldKit modelinin tamamında 0 derleyici hatası, 0 `[WKB] COLLIDER` taşması |
| EditMode NUnit Test Paketi | **144 / 144 geçti (%100, 0 hata)** — `BuiltWorld_NothingStandsInsideAnotherThing` (10.000+ sahne parçasında 0 çakışma), `FleetTests` (4/4), `HudOverlapPlayTests`, `SportLocomotion_MixamoFeet_DoNotSlide` dahil |
| Boğaz Köprüsü Botu (`-botMode bridge`) | **Tamamı geçti (0 BUG):** 5 şeridin tamamında en büyük yol basamağı 3,5 cm; 4 trafik aracı kesintisiz akıyor; doğu/batı yönlerinde 30 km/sa ve 95 km/sa sürüş testleri eksiksiz tamamlandı |
| Kara ve Deniz Filosu (`FleetDriveCheck.Run`) | **Çıkış kodu 0:** 5 araç şasi değişimi + **29 binilebilir gemi/tekne** canlı sahnede 0 oyun istisnası ile doğrulandı |
| Çoklu Işık, Hava ve Kalite Görüntü Denetimi | Öğle (`14:00`, 17 kamera + 4 yakın çekim), Altın Saat (`17:45`, 6 kamera), Gece (`22:00`, 7 kamera), Yaz Yağmuru (`SummerShower`, `_GlobalWetness=0,92`, 6 kamera) ve `Low` / `Ultra` kalite profilleri (4'er kamera) tek tek render edilip gözle incelendi |

Görsel denetimde yakalanıp aynı turda düzeltilen hatalar:
1. Eğik kiremit çatılı WorldKit binalarının düz `BoxCollider` tavanına ışın düşmesi yüzünden havada asılı duran su depoları ve güneş enerjisi panelleri (`FacadeDetailDresser`) kaldırıldı.
2. Boğaz Köprüsü ankraj odalarındaki (`Land_BridgeAnchorage`) dökme demir kablo manşetleri `+35°` kule açısına getirildi; ana taşıyıcı kablolar doğrudan manşet ağzına bağlandı.
3. Boğaz Köprüsü H-kuleleri ve HGS gantrileri için şeritleri tamamen açık bırakan özel ikiz ayak çarpışma kutuları (`CUSTOM_BOXES`) tanımlandı.
4. Kuzeyyaka Balıkçısı (`Shop_Fishmonger`) içine giren göl kenarı çınar ağacı dükkan arkasına taşındı; spor kompleksi şezlong/şemsiye ve projektör çevre boşlukları sıfır çakışmaya getirildi.
5. `OW_Weapon_Sniper.fbx` üzerindeki 9 cm ayrık duran bipod ayakları gövdeye çelik Picatinny/Harris boyunduruğu ile birleştirildi.

Doğrulanmayanlar: Gerçek fiziksel Android/iOS telefon üzerinde uzun süreli termal (20 dk) FPS ve bellek ölçümü henüz bağlı cihaz olmadığı için yapılmadı.

## Bütçeyi aşan yeni modeller

101 model (toplam 462). Gerekçesi olmayan aşım bırakılmadı.

| Model | Kategori | LOD0 | Son LOD | Gerekçe |
|---|---|---:|---:|---|
| Arena_Van | Araç | 1508 | 796 | içi gezilen ya da tek örnek taşıt |
| Beach_Bar | Sokak mobilyası | 1230 | 222 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Bld_Hotel | Bina | 5254 | 1312 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Bus_Body | Araç | 4076 | 1984 | koltuk, tutamak ve şoför bölümü olan içi gezilir otobüs; eskiden 100’den fazla ayrı parçaydı |
| City_3AS | Bina | 3593 | 626 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_3B | Bina | 3132 | 582 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_3D | Bina | 3206 | 658 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_3DS | Bina | 3553 | 656 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4A | Bina | 4162 | 842 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4AS | Bina | 4357 | 840 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4B | Bina | 4043 | 738 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4BS | Bina | 3724 | 736 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4C | Bina | 3610 | 766 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4CS | Bina | 3564 | 764 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4D | Bina | 4564 | 838 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4DS | Bina | 4415 | 836 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4E | Bina | 3921 | 868 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4ES | Bina | 4149 | 866 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5A | Bina | 4891 | 1038 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5AS | Bina | 5108 | 1036 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5B | Bina | 4649 | 894 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5BS | Bina | 5200 | 892 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5C | Bina | 4816 | 932 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5CS | Bina | 5520 | 930 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5D | Bina | 5977 | 1018 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5DS | Bina | 6006 | 1016 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5E | Bina | 4793 | 1076 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5ES | Bina | 4981 | 1074 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptA4 | Bina | 3540 | 696 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptA5 | Bina | 4312 | 872 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptB4 | Bina | 3368 | 780 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptB5 | Bina | 4152 | 972 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptC4 | Bina | 3072 | 608 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptC5 | Bina | 3750 | 724 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_CivicHall | Bina | 4032 | 1250 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_Mosque | Özel yapı | 7174 | 2478 | Abdurrahmangazi Merkez Camii: kubbe kasnağı, pandantif kubbeleri, üç gözlü son cemaat revakı ve çift şerefeli minareler; uzakta 2.478 üçgen |
| Dist_Stall | Sokak mobilyası | 1390 | 494 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Dist_TeaKiosk | Sokak mobilyası | 1116 | 276 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Fair_Stage | Lunapark | 3784 | 312 | tek örnek, silüeti belirleyen parça |
| Fair_Stall | Lunapark | 1010 | 167 | tek örnek, silüeti belirleyen parça |
| Fair_WheelRing | Lunapark | 3488 | 1272 | tek örnek, silüeti belirleyen parça |
| Farm_GreenhouseFrame | Çiftlik | 6750 | 706 | oyuncunun satın aldığı ana yapı, en çok 1–2 adet |
| Farm_House | Çiftlik | 1936 | 504 | oyuncunun satın aldığı ana yapı, en çok 1–2 adet |
| Farm_House2 | Çiftlik | 2130 | 618 | oyuncunun satın aldığı ana yapı, en çok 1–2 adet |
| Farm_Silo | Çiftlik | 2272 | 262 | nervürlü silindir gövde; uzakta 262 üçgen |
| Hamidiye_FatihCommercialBlock | Bina | 4204 | 1050 | eski hâli 19.676 üçgendi |
| Hamidiye_SeyyidKutupApt | Bina | 3354 | 810 | eski hâli 5.420 üçgendi |
| Ind_Workshop | Endüstriyel | 1264 | 350 | tek örnek, uzaktan LOD’a düşer |
| Interior_AcousticPiano | İç mekân | 2262 | 358 | 88 tuşlu konsol piyano ve tabure birleşik tek model; yalnız iç mekânda 1 örnek, uzakta 358 üçgen |
| Interior_BedroomSet | İç mekân | 3416 | 1534 | tek örnek, uzaktan LOD’a düşer |
| Interior_DiningSet | İç mekân | 3176 | 1532 | tek örnek, uzaktan LOD’a düşer |
| Interior_MarketShelf | İç mekân | 5074 | 2726 | market içi dolu çift yüzlü raf ünitesi; uzakta 2.726 üçgen |
| Interior_PlumberBench | İç mekân | 1880 | 744 | tek örnek, uzaktan LOD’a düşer |
| Interior_StudyDesk | İç mekân | 2314 | 863 | tek örnek, uzaktan LOD’a düşer |
| Interior_TurkishRugKilim | İç mekân | 1990 | 492 | tek örnek, uzaktan LOD’a düşer |
| Interior_TurkishSofaL | İç mekân | 2580 | 1234 | tek örnek, uzaktan LOD’a düşer |
| Interior_TurkishTeaTable | İç mekân | 2182 | 888 | tek örnek, uzaktan LOD’a düşer |
| Istanbul_SimitCart | Sokak mobilyası | 1586 | 418 | eski hâli 2.276 üçgen ve çok malzemeliydi |
| Land_AydosCastle | Özel yapı | 13380 | 3358 | Aydos Kalesi burç ve sur kompleksi, tek örnek; uzakta 3.358 üçgen |
| Land_BridgePortalGantry | Sokak mobilyası | 1576 | 224 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Mall_Bookcase | İç mekân | 1458 | 254 | raflardaki bütün kitaplar içinde; uzakta 254 üçgen |
| Mall_Chandelier | İç mekân | 1668 | 588 | atriyumun tek avizesi |
| Mall_Cooler | İç mekân | 3594 | 1032 | cam kapaklı dolap; içindeki ürünler tek mesh. Yakında LOD0, uzakta 1.032 üçgen |
| Mall_Escalator | İç mekân | 1142 | 174 | basamakları modellenmiş yürüyen merdiven |
| Mall_Fountain | İç mekân | 1318 | 335 | giriş salonunun odak noktası, tek örnek |
| Mall_Gondola | İç mekân | 1420 | 292 | iki yüzü dolu raf; uzakta 292 üçgen |
| Mall_LoungeBar | İç mekân | 1668 | 224 | çatı katındaki tek örnek bar |
| Mall_Planter | İç mekân | 1938 | 234 | tek örnek, uzaktan LOD’a düşer |
| Mall_RoofPlanter | İç mekân | 1582 | 132 | tek örnek, uzaktan LOD’a düşer |
| Mall_ShoeWall | İç mekân | 1746 | 422 | tek mesh hâlinde bütün ayakkabı duvarı |
| Mall_WallShelf | İç mekân | 1240 | 212 | dolu duvar rafı; uzakta 212 üçgen |
| Mosque_InteriorProps | İç mekân | 7500 | 2014 | cami içi mihrap, minber, vaaz kürsüsü ve avize tek paket; yalnız içeride görünür, uzakta 2.014 üçgen |
| Mosque_Sadirvan | Özel yapı | 6672 | 1968 | avlunun mermer şadırvanı, tek örnek; uzakta 1.968 üçgen |
| Nat_Islet | Doğa | 13376 | 1850 | ufuktaki adacık; yakına gidilmez, çoğunlukla son LOD |
| OW_HomeAquariumAndPlant | İç mekân | 1904 | 384 | tek örnek, uzaktan LOD’a düşer |
| OW_HomeBackyardMangal | İç mekân | 8034 | 2145 | oyuncunun bahçesindeki taş barbekü ve çardak, tek örnek; uzakta 2.145 üçgen |
| OW_HomeLuxurySofaSet | İç mekân | 5300 | 2058 | satın alınan salon koltuk takımı ve sehpa birleşik; yalnız ev içinde, uzakta 2.058 üçgen |
| OW_HomeMediaAndConsole | İç mekân | 1918 | 530 | tek örnek, uzaktan LOD’a düşer |
| Park_FlowerBed | Doğa | 2482 | 258 | tek örnek, uzaktan LOD’a düşer |
| Pier_Stone26 | Yol ve zemin | 910 | 562 | tek örnek, uzaktan LOD’a düşer |
| Pool_Deck | Sokak mobilyası | 2152 | 1096 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Prop_SimitCart | Sokak mobilyası | 1586 | 418 | Istanbul_SimitCart ile aynı aile |
| Race_Flood | Sokak mobilyası | 938 | 214 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Race_Gantry | Sokak mobilyası | 1788 | 476 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Ship_Aground | Araç | 1677 | 389 | içi gezilen ya da tek örnek taşıt |
| Ship_Cargo | Araç | 6281 | 782 | içi gezilen ya da tek örnek taşıt |
| Ship_Gulet | Araç | 2297 | 521 | içi gezilen ya da tek örnek taşıt |
| Ship_Trawler | Araç | 2139 | 359 | içi gezilen ya da tek örnek taşıt |
| Ship_Yacht | Araç | 1323 | 311 | içi gezilen ya da tek örnek taşıt |
| Street_HighwayGantry | Sokak mobilyası | 1156 | 452 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Street_Pylon | Sokak mobilyası | 2388 | 816 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Sultanbeyli_GreyPinkHouse46 | Ev | 4376 | 614 | Selman Sokağı çok katlı konut, tek örnek; uzakta 614 üçgen |
| Sultanbeyli_House66South_Hafsa | Ev | 3508 | 634 | Selman Sokağı bahçeli ev, tek örnek; uzakta 634 üçgen |
| Sultanbeyli_House66_Yellow | Ev | 5768 | 514 | Selman Sokağı köşe evi, tek örnek; uzakta 514 üçgen |
| Sultanbeyli_HzOsmanCamii | Özel yapı | 29459 | 7183 | mahallenin ana camisi, tek örnek; uzakta 7.183 üçgen |
| Sultanbeyli_ModernApartman | Bina | 5364 | 512 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Sultanbeyli_Selman48_House | Ev | 7856 | 762 | oyuncunun içine girilen ana evi, tek örnek; uzakta 762 üçgen |
| Sultanbeyli_YellowApartman | Bina | 5202 | 498 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Track_Gantry | Sokak mobilyası | 1312 | 336 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Tree_Bush | Doğa | 1056 | 60 | tek örnek, uzaktan LOD’a düşer |
| Vehicle_Ferry | Araç | 2718 | 595 | eski vapur 6.860 üçgendi |
