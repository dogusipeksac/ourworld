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

- Oyuncunun eline aldığı küçük eşya, animasyon parçaları ve mini oyun aletleri (yemek, bardak, fırça gibi) kodla kurulan basit biçimlerini korudu. Ekranda birkaç piksel kaplıyor ve kare kare hareket ettiriliyorlar.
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

## Bütçeyi aşan yeni modeller

54 model (toplam 366). Gerekçesi olmayan aşım bırakılmadı.

| Model | Kategori | LOD0 | Son LOD | Gerekçe |
|---|---|---:|---:|---|
| Arena_Van | Araç | 1508 | 796 | içi gezilen ya da tek örnek taşıt |
| Bld_Hotel | Bina | 4654 | 1312 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Bus_Body | Araç | 4076 | 1984 | koltuk, tutamak ve şoför bölümü olan içi gezilir otobüs; eskiden 100’den fazla ayrı parçaydı |
| City_4AS | Bina | 3106 | 840 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_4ES | Bina | 3114 | 866 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5A | Bina | 3720 | 1038 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5AS | Bina | 3882 | 1036 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5B | Bina | 3266 | 894 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5BS | Bina | 3402 | 892 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5CS | Bina | 3094 | 930 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5D | Bina | 3404 | 1018 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5DS | Bina | 3536 | 1016 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5E | Bina | 3704 | 1076 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| City_5ES | Bina | 3832 | 1074 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptA4 | Bina | 3540 | 696 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptA5 | Bina | 4312 | 872 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptB4 | Bina | 3368 | 780 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptB5 | Bina | 4152 | 972 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptC4 | Bina | 3072 | 608 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_AptC5 | Bina | 3750 | 724 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_CivicHall | Bina | 4032 | 1250 | dört cephesi de pencereli 4–5 katlı blok; yakında birkaç tanesi LOD0, uzakta 700–1.100 üçgen |
| Dist_Stall | Sokak mobilyası | 1390 | 494 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Dist_TeaKiosk | Sokak mobilyası | 1116 | 276 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Fair_Stage | Lunapark | 3784 | 312 | tek örnek, silüeti belirleyen parça |
| Fair_Stall | Lunapark | 1010 | 167 | tek örnek, silüeti belirleyen parça |
| Fair_WheelRing | Lunapark | 3488 | 1272 | tek örnek, silüeti belirleyen parça |
| Farm_GreenhouseFrame | Çiftlik | 1782 | 706 | oyuncunun satın aldığı ana yapı, en çok 1–2 adet |
| Farm_House | Çiftlik | 1936 | 504 | oyuncunun satın aldığı ana yapı, en çok 1–2 adet |
| Farm_House2 | Çiftlik | 2130 | 618 | oyuncunun satın aldığı ana yapı, en çok 1–2 adet |
| Farm_Silo | Çiftlik | 2272 | 262 | nervürlü silindir gövde; uzakta 262 üçgen |
| Hamidiye_FatihCommercialBlock | Bina | 4204 | 1050 | eski hâli 19.676 üçgendi |
| Hamidiye_SeyyidKutupApt | Bina | 3354 | 810 | eski hâli 5.420 üçgendi |
| Ind_Workshop | Endüstriyel | 1264 | 350 | tek örnek, uzaktan LOD’a düşer |
| Istanbul_SimitCart | Sokak mobilyası | 1586 | 418 | eski hâli 2.276 üçgen ve çok malzemeliydi |
| Mall_Bookcase | İç mekân | 1458 | 254 | raflardaki bütün kitaplar içinde; uzakta 254 üçgen |
| Mall_Chandelier | İç mekân | 1668 | 588 | atriyumun tek avizesi |
| Mall_Cooler | İç mekân | 3594 | 1032 | cam kapaklı dolap; içindeki ürünler tek mesh. Yakında LOD0, uzakta 1.032 üçgen |
| Mall_Escalator | İç mekân | 1142 | 174 | basamakları modellenmiş yürüyen merdiven |
| Mall_Fountain | İç mekân | 1318 | 335 | giriş salonunun odak noktası, tek örnek |
| Mall_Gondola | İç mekân | 1420 | 292 | iki yüzü dolu raf; uzakta 292 üçgen |
| Mall_LoungeBar | İç mekân | 1668 | 224 | çatı katındaki tek örnek bar |
| Mall_ShoeWall | İç mekân | 1746 | 422 | tek mesh hâlinde bütün ayakkabı duvarı |
| Mall_WallShelf | İç mekân | 1240 | 212 | dolu duvar rafı; uzakta 212 üçgen |
| Nat_Islet | Doğa | 800 | 200 | ufuktaki adacık; yakına gidilmez, çoğunlukla son LOD |
| Park_FlowerBed | Doğa | 866 | 258 | tek örnek, uzaktan LOD’a düşer |
| Pier_Stone26 | Yol ve zemin | 910 | 562 | tek örnek, uzaktan LOD’a düşer |
| Pool_Deck | Sokak mobilyası | 2152 | 1096 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Prop_SimitCart | Sokak mobilyası | 1586 | 418 | Istanbul_SimitCart ile aynı aile |
| Race_Flood | Sokak mobilyası | 938 | 214 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Race_Gantry | Sokak mobilyası | 1788 | 476 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Street_BuskSet | Sokak mobilyası | 930 | 462 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Street_HighwayGantry | Sokak mobilyası | 1156 | 452 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Track_Gantry | Sokak mobilyası | 1312 | 336 | etkileşimli ya da büyük taşıyıcı (gantri, tezgâh); mahallede birkaç adet |
| Vehicle_Ferry | Araç | 2718 | 595 | eski vapur 6.860 üçgendi |
