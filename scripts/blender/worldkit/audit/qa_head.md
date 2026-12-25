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
