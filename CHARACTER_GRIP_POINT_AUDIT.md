# El ve hedef temas denetimi

**Yöntem:** `HandGripLayer` her nesne için ayrı bir tutuş tanımı (`HandHold`) kullanır: Rod (sap), Ball (yuvarlak), Face (düz yüz), Press (bastırma), Fingers (parmak ucu). `Carried` nesneyi avuca oturtur, `Trigger` işaret parmağını tetiğe koyar, `Under` namlu altını avuç yukarı tutar. Tek bir standart el pozu yok.

Notlar: **S** kusursuz, **A** görüntü ve ölçümle iyi, **B** iyi ama bilinen bir sınırı var, **C** çalışıyor, yakın plan görülmedi, **D** bozuk. "Görüldü" yalnızca aşağıda yazan koşullar için geçerlidir. Hiçbir satıra S verilmedi, çünkü gerçek telefonda bakılmadı.

**Açık** durumundaki satırlar için fiziksel temas ve bilek açısı henüz görüntüyle doğrulanmadı. Öncelik avuç ile tutma noktası, ardından alet ucu ile yüzey arasındaki mesafeyi ayrı ölçmek. Zeminde duran destek nesneleri de ilgili satırda.

## Oyuncu işleri

Kaynaklar `Scripts/Player/PlayerActionAnimator.*Routines.cs` ve `PlayerActionAnimator.Props.cs`. Yordam adı eylem adının başına Run eklenerek bulunur.

| Eylem | Kaynak | Temas denetimi | Görsel test |
|---|---|---|---|
| WashFace | HomeRoutines | Lavabo ve yüz · ellerin yüz sınırında durması | A |
| Abdest | HomeRoutines | Su kaynağı · el, yüz ve ayak sırası | A |
| TypeComputer | HomeRoutines | Klavye · iki bileğin masa yüksekliği | A |
| AtmKeypad | HomeRoutines | Tuş takımı · ardışık dört tuş konumu | A |
| UseTvRemote | HomeRoutines | Sağ el · kumanda ucunun TV yönü | A |
| ChangeOutfit | HomeRoutines | Dolap · kıyafet değişim karesi | B · giysi nesnesi yok, yalnızca hareket |
| LoadWashingMachine | HomeRoutines | Makine · kapak ve tambur düzlemi | B · makinesiz sahnede görüldü |
| RefuelCar | HomeRoutines | Sağ el · yakıt tabancası ucu ve depo ağzı | A |
| InspectReach | HomeRoutines | Raf · alma anında ürünün avuca aktarımı | B · rafsız sahnede görüldü |
| WakeStretch | HomeRoutines | Germe · omuzların yukarı ve geri dönüşü | A |
| FarmPlantAndDig | FarmRoutines | Sağ el · üç kazma hareketi, sol el diz desteği | A |
| FarmWatering | FarmRoutines | Sağ el · suluk ağzı, akış ve toprak | A · suluk artık sapından tutuluyor |
| FarmHarvest | FarmRoutines | Sol sepet · sağ elin üründen sepete yolu | A |
| MilkCow | FarmRoutines | Tabure ve kova · sağım sonrası kovanın ele geçişi | B · ineksiz sahnede görüldü |
| ShearSheep | FarmRoutines | Sağ el · makasın iki bıçağı ve yün | B · koyunsuz sahnede görüldü |
| GrillMangal | FarmRoutines | Sağ el · maşa ucu ve ızgara yüzeyi | B · mangalsız sahnede görüldü |
| CollectEgg | FarmRoutines | Sağ yumurta · sol sepete tek görsel aktarım | A |
| FeedAndPetAnimal | FarmRoutines | Sol yem kabı · sağ el ve hayvanın başı | B · hayvansız sahnede görüldü |
| PaintHouseWall | WorkRoutines | Sağ rulo · duvar düzlemi ve yerdeki kova | B · duvarsız sahnede görüldü |
| DeliverDoorstep | WorkRoutines | Sol pizza kutusu · teslimde elden ayrılma | A |
| LoadHeavyCargo | WorkRoutines | Sol kola bağlı kasa · sağ kenarda ikinci el | A |
| QuickGrabLitter | WorkRoutines | Sağ çöp maşası · sol torba ağzı | A |
| GarageMechanicWork | WorkRoutines | Sağ darbeli anahtar · uç ve parça teması | B · araçsız sahnede görüldü |

## Mağaza ve tüketim

`PlayerShoppingCart.UsesTwoHandCarry` kararına göre raf çekişi sonrası tutuş. Tek elle alımdan iki ele geçerken nesnenin konumunu ve dönüşünü kare kare izle. Tüketimde mağazadan ve çantadan başlatılan yolları ayrı kaydet.

| Görsel | Taşıma | Test |
|---|---|---|
| WaterBottle | Sağ el | A · görüldü |
| AyranCup | Sağ el | A · görüldü |
| EnergyDrink | Sağ el | A · görüldü |
| TurkishTea | Sağ el | A · görüldü |
| TurkishCoffee | Sağ el | A · görüldü |
| IceCreamCone | Sağ el | A · görüldü |
| Simit | Sağ el | A · görüldü |
| ToastSandwich | İki el | A · görüldü |
| CheeseOlives | İki el | A · görüldü |
| FreshFruit | İki el | A · görüldü |
| BreadLoaf | İki el | A · görüldü |
| RunningShoes | İki el | A · görüldü |
| JacketFolded | İki el | A · görüldü |
| TurboKit | İki el | A · görüldü |
| FuelCan | İki el | A · görüldü |
| Sunglasses | Sağ el | A · görüldü |
| Wristwatch | Sağ el | A · görüldü |
| StreetCap | Sağ el | A · görüldü |
| PerfumeBottle | Sağ el | A · görüldü |
| TechGadget | Sağ el | A · görüldü |
| MedicineBox | Sağ el | A · görüldü |
| PorcelainSet | İki el | A · görüldü |
| BookStack | İki el | A · görüldü |
| MealTray | İki el | A · görüldü |


| Eylem | Kontrol | Test |
|---|---|---|
| DrinkWater | Şişe ağzı ve dudak | A · görüldü |
| DrinkHotCup | Bardak kenarı ve eğim | A · görüldü |
| EatFood | Atıştırmalık veya çanta meyvesi ve ısırık | A · görüldü |
| EatIceCream | Külahın dikliği ve üst uç | A · görüldü |

## Ayrı araç ve NPC sistemleri

Aynı görünümlü araç farklı bir bileşende tekrar üretilebilir. Bir yoldaki test diğerini doğrulamaz.

| Sistem | Nesne veya eylem | Kontrol | Test |
|---|---|---|---|
| HandTool | Hoe | Çapa ve toprak | A · 0 mm |
| HandTool | Seed | Tohum çıkışı | A · görüldü |
| HandTool | Fertilizer | Gübre dağılımı | A · görüldü |
| HandTool | Can | Su akışı | A · 0 mm |
| HandTool | Weeder | Ot temizleme noktası | A · 0 mm |
| HandTool | Basket | Sepet | A · görüldü |
| HandTool | Scythe | Tırpan yayı | A · 0 mm |
| HandTool | Fork | Dirgen ve balya | A · 0 mm |
| FarmToolKind | Trowel | Mala ucu | A · avuç 0 mm, bilek 46–61 derece |
| FarmToolKind | WateringCan | Suluk ağzı | A · avuç 0 mm, bilek 46–61 derece |
| FarmToolKind | SeedSack | Çuval çıkışı | A · avuç 0 mm, bilek 46–61 derece |
| FarmToolKind | HarvestBasket | Sepet sapı | A · avuç 0 mm, bilek 46–61 derece |
| ServiceTool | Ratchet | Cırcır ve bağlantı | A · uç 0 mm, avuç 4 mm |
| ServiceTool | Scanner | Tarayıcı ucu | B · iki elde dik. Bir karede sağ el 31 mm açık |
| ServiceTool | Paint | Boya püskürtme | A · görüldü |
| ServiceTool | Foam | Köpük akışı | A · görüldü |
| ServiceTool | Water | Su akışı | B · uç 0 mm. Çok yakın hedefte sol el bırakıyor |
| ServiceTool | Pad | Silme pedi | A · görüldü |
| ServiceTool | Lift | Lift kontrolü | C · oyun botunda çalıştı, yakın plan yok |
| ServiceTool | Inspection | İnceleme ucu | A · görüldü |
| CitizenWorkPose | Phone | Telefon ve bakış | A · 7 gövde |
| CitizenWorkPose | Sweep | İki el ve süpürge sapı | A · 7 gövde |
| CitizenWorkPose | Hammer | Çekiç vuruşu | A · 7 gövde |
| CitizenWorkPose | Carry | Kasanın yanları | A · 7 gövde |
| CitizenWorkPose | Arrange | Raf yüksekliği | A · 7 gövde |
| ShootingWeaponId | Pistol9mm | Kabza, destek ve nişan hattı | B · aynı modeller arena yolunda ölçüldü, poligon botu çalıştı |
| ShootingWeaponId | TrapShotgun | Kabza, destek ve nişan hattı | B · aynı modeller arena yolunda ölçüldü, poligon botu çalıştı |
| ShootingWeaponId | TacticalCarbine | Kabza, destek ve nişan hattı | B · aynı modeller arena yolunda ölçüldü, poligon botu çalıştı |
| ShootingWeaponId | Sniper100m | Kabza, destek ve nişan hattı | B · aynı modeller arena yolunda ölçüldü, poligon botu çalıştı |
| TacticalWeaponId | Pistol9mm | Kabza, destek ve nişan hattı | A · sol avuç 0 mm, bilek 31–51 derece. Silah artık ileri bakıyor |
| TacticalWeaponId | Shotgun12G | Kabza, destek ve nişan hattı | A · sol avuç 0 mm, bilek 31–51 derece. Silah artık ileri bakıyor |
| TacticalWeaponId | SmgMp7 | Kabza, destek ve nişan hattı | A · sol avuç 0 mm, bilek 31–51 derece. Silah artık ileri bakıyor |
| TacticalWeaponId | RifleAk | Kabza, destek ve nişan hattı | A · sol avuç 0 mm, bilek 31–51 derece. Silah artık ileri bakıyor |
| TacticalWeaponId | CarbineM4S | Kabza, destek ve nişan hattı | A · sol avuç 0 mm, bilek 31–51 derece. Silah artık ileri bakıyor |
| TacticalWeaponId | SniperAwp | Kabza, destek ve nişan hattı | B · tutuş iyi. Modelin çatal ayağı gövdeden kopuk duruyor (model kusuru) |
| TacticalGrenadeType | He | Atışta bırakma | B · arena botunda sol el atışı izliyor. Bomba modeli elde görünmüyor, oyuncu birinci şahısta |
| TacticalGrenadeType | Smoke | Atışta bırakma | B · arena botunda sol el atışı izliyor. Bomba modeli elde görünmüyor, oyuncu birinci şahısta |
| TacticalGrenadeType | Flash | Atışta bırakma | B · arena botunda sol el atışı izliyor. Bomba modeli elde görünmüyor, oyuncu birinci şahısta |
| CarryableProp | Taşınabilir yük | Kavrama, bırakma, atış ve iki elin ayrılması | A · damacana, manav kasası ve trafik konisinde al, taşı, bırak görüldü |
| FishingRodRig | Olta | Sap ve makara | A · balık botu görüntülerinde görüldü |
| DiveHarpoon | Zıpkın | El ile nişan ekseni | C · dalış botu çalıştı, el yakın planı yok |
| VehiclesAndPoses | Direksiyon | Dönüşte iki el | A · düz ve dönüşte görüldü |
| VehiclesAndPoses | Bisiklet | Gidon ve pedallar | A · eller 0–1 mm (önce 60–84 mm) |
| VehiclesAndPoses | Motosiklet | Gidon ve ayaklıklar | A · eller 0–1 mm (önce 60–84 mm) |
| VehiclesAndPoses | Tenis raketi | Servis, ters vuruş ve top | B · tutuş görüldü, topla vuruş anı ölçülmedi |
| SportAndIkOverlays | Kapı | Kol ve açılma anı | A · topuzlu deneme kapısında görüldü |
| SportAndIkOverlays | Hayvan | Okşama yüzeyi | B · hayvansız sahnede görüldü |
| SportAndIkOverlays | Engel | Destek eli ve kasa üstü | B · duruş görüldü, engelle birlikte izlenmedi |
| LiveBasketballMatch | Basketbol topu | Pas ve şut | C · maç botu çalıştı, temas yakından ölçülmedi |
| LiveVolleyballMatch | Voleybol topu | Manşet ve smaç | B · manşet 0–5 cm, pas 0 cm. Servis 36–71 cm yukarıda |
| IslandCitizensPopulator | Belediye süpürgesi | İki avuç ve sap | A · 2027-01-01: iki avuç 0 mm, fırça zeminde |
| CityLifeOrchestrator | Vardiya işçisinin süpürgesi, kasası, feneri | Gerçek eşya | B · görüldü, avuçta |
| NpcDailyMind | Telefon ve fotoğraf | Sağ avuç, fotoğrafta sol el alttan | B · avuç 0 mm, kesilmede 10–19 mm |
| TableTennisMiniGame | Masa tenisi | Raket yüzeyi ve vuruş | Uygulanmaz · raketler serbest nesne, tutan el yok |

## NPC denemesi

Emre için Sweep, Hammer, Carry ve Phone avuç hedefleri ile bırakma kontrolü geçti. Sweep sapında alt ve üst kavrama noktaları fırça merkezinden 1,07 ve 1,33 yerel birim. Hammer ve Phone için sağ avuç, Carry için iki yan yüzün merkezi kontrol edildi. Gerçek iş yüzeyi ve parmaklar ayrıca incelenmeli. PlayerShoppingCart ürünlerin yönünü ve konumunu görünür avuçlara göre güncelliyor. Mağaza içi görsel test açık.
