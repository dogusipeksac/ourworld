# GRIDROAM karakter animasyonları • Opus devir notu

22 Aralık 2026. İlk devir sonrasında çalışmaya devam edildi. Değişiklikler çalışma ağacında, commit yapılmadı. Başlangıçta da çok sayıda kullanıcı değişikliği vardı. Özellikle diğer C# dosyalarını, FBX meta dosyalarını ve materyalleri geri alma. Önce git status ve hedef dosyalardaki diff'i incele. AGENTS.md gereği yapısal aramada codebase-memory kullan.

## Buradan devam et

16 C# dosyası değiştirildi. Unity derlemesi geçti, git diff --check hedeflerde temiz. Son test /private/tmp/grid-jobs3.log. Emre üzerinde dört NPC işinde avuç mesafesi ve iş bitiminde nesnenin gizlenmesi geçti. İlk turda süpürgede 7,11 cm hata çıkmıştı. İkinci turda düzeldi. Detaylar CHARACTER_INTERACTION_QA.md içinde.

Öncelik gerçek iş yüzeyleri. TownPedestrian.ApplyWorkPose içindeki Hammer için gerçek tezgâh veya duvar temas noktasını kullan, hedef erişilmezse havaya vuruş oynatma. Sweep için eğim ve farklı boylar, Arrange için raf teması, ardından mağaza ve görev geçişleri. Mevcut Play Mode testini diğer altı NPC'ye genişlet. Blender ölçümü yapıldı, parmak pozları ve klip düzenlemeleri açık. Mobil cihaz ölçümü yok.

Test görüntülerinin kalıcı çalışma kopyası
`/Users/dogusipeksac/.codex/visualizations/2026/12/22/01a29d68-0671-75c0-9095-5029d29b0b29/GRIDROAM`

## Son durum

İlk devirde açık olan BasketballJumpShot hatası çözüldü. Emre testinde kalça kamera çağrısından önce 1,517 m iken Camera.Render sonrasında 0,999 m oluyordu. MixamoPoseRetargeter özel hareket ve geçiş sırasında AlwaysAnimate kullanıyor, bitişte veya OnDisable'da önceki ayarı geri yüklüyor. PoseLabSportsPoseTest artık LateUpdate sırasında çekim yapıyor, kamera sonrası kalça hatası ve şut yüksekliğini denetliyor. 15 sporun Play Mode testi geçti. 5 faz × 2 açı. Kanıt /private/tmp/grid-sports-final.log ve aynı adlı görüntü dizini. Oyun içi maç ve mobil maliyet ayrıca doğrulanmalı.

İkinci çalışmada PlayerShoppingCart ürünleri görünür avuca, iki elli ürünleri iki avuç ortasına bağlandı. MixamoNpcSkin sonradan bağlanan aksesuarları bilekten avuca kaydırıyor. TownPedestrian içinde Sweep, Carry, Phone, Hammer için tekrar kullanılan görseller ve hedefler eklendi. Çekiç henüz gerçek duvara veya tezgâha kilitlenmiyor. Çalışma testi için aşağıdaki spor komutunda -poseLabKinds jobs kullan.

## Uygulanan değişiklikler

Kök dizin Assets/GRIDROAM/Scripts. İlk oturumda 12 C# dosyasında çalışıldı. Ek dosyalar yukarıda.

- Player/ProceduralHumanoid.cs ve ProceduralHumanoid.LocomotionAndStates.cs içinde prosedürel adım sıklığı, salınım, koşuda sıkışma, topuk ve parmak dönüşü, bekleme kayması ve bisiklet zamanlayıcısı düzenlendi. ProceduralHumanoid.SportAndIkOverlays.cs içindeki PlantFeet çağrısı güncellendi. Normal Mixamo yürüyüş ve koşu klipleri değişmedi.
- Player/ProceduralHumanoid.VehiclesAndPoses.cs içinde AimHand hedef ve dirsek yönünü kaydediyor. TickPose her pozda sıfırlıyor. Player/MixamoPoseRetargeter.cs görünür kolu avuç hedefine yeniden çözüyor. Avuç merkezi bilekten orta parmak köküne %70, kemik yoksa önkolun %20 uzantısı. Bu, parmakları nesneye göre kapatmıyor.
- Player/PlayerActionAnimator.cs ve .FarmRoutines, .HomeRoutines, .Props, .WorkRoutines parçaları ile PlayerConsumeAnimator.cs içinde görünür avuç takibi, taşıma, sulama kabı, hasat, iş aletlerinin temas ofsetleri, geçişler ve içme pivotu düzenlendi. Gerçek iş yüzeylerine temas henüz doğrulanmadı.
- Editor/PoseLabCapture.cs içine grips testi eklendi. Blender arka planında sekiz karakterin el ve kol kemikleri ölçüldü. FBX veya .blend düzenlenmedi, yeni animasyon bake edilmedi.

## Test kanıtı ve tekrarlama

Unity 6000.4.4f1 derlemesi ve iki batch komutu çıkış kodu 0 verdi. git diff --check hedef dosyalarda temiz. Geçici log ve görüntüler /private/tmp/grid-grip1222.log, /private/tmp/grid-grip1222/, /private/tmp/grid-sports1222.log, /private/tmp/grid-sports1222/ ve /private/tmp/gridbones.log içinde. Silinirse proje kökünden tekrar üret.

```sh
UNITY="/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -projectPath . -executeMethod OurWorld.EditorTools.PoseLabSportsPoseTest.RunBatch -poseLabKinds 3 -poseLabOut /private/tmp/grid-sport-next -logFile /private/tmp/grid-sport-next.log
"$UNITY" -batchmode -projectPath . -executeMethod OurWorld.EditorTools.PoseLabCapture.CaptureBatch -poseLabSet grips -poseLabOut /private/tmp/grid-grip-next -logFile /private/tmp/grid-grip-next.log
```

Tüm sporlar için -poseLabKinds 3 seçeneğini kaldır. Spor testi son avuç katsayısı ve test kodu düzenlemelerinden önce çalıştı. Grips testi ilk devir sürümünde geçti. Remy, Ayla, Baris, Defne, Elif, Emre, Kaan ve Selim için sabit duruşta hareketli kutu hedefiyle 90 kareden son 75'i ölçüldü. En büyük raporlanan avuç hedef hatası 0,000001 m. Bu sentetik test gerçek eşya geometrisini, parmakları veya oynanışta geçişleri ölçmüyor. Ayrıca 2,25 / 4,25 / 7 m/s hızlarda 12 prosedürel poz görüntüsü alındı. Görsel inceleme bekliyor.

## Kalan kapsam

1. Yukarıdaki spor sorunu ve görünür Mixamo hareket yolu. Gerçek oyuncu ve NPC yürüyüş, dönüş, koşu, fren, eğim, basamak ve ayak kaymasını oyun kamerasında kontrol et.
2. CHARACTER_GRIP_POINT_AUDIT.md üzerinden her nesne ve mesleği çalıştır. TownPedestrian.ApplyWorkPose için Sweep, Hammer, Carry, Arrange hedeflerini gerçek aksesuarlarla karşılaştır. MixamoNpcSkin.AdoptLateAccessories mevcut nesneleri taşıyabiliyor, çift nesne oluşturma. PlayerShoppingCart, AutoServiceLiveActionRunner, FarmLiveActionRunner, AgroHands bağımsız yollarını incele. Alıp bırakma, kesilme, araç, silah, yemek, oturma ve farklı boylarda parmak temasını doğrula.
3. Gereken Blender rig, deformasyon ve klip düzenlemelerini mevcut referansları koruyarak yap. Oyun sürelerini ve kayıt sistemini değiştirme. Önce ve sonra görüntüleri, yakın ve uzak NPC yükü, mobil CPU/GPU, GC, bellek, ısınma ve 30/60 FPS ölçümleri henüz yok.
4. CHARACTER_ANIMATION_INVENTORY.md, CHARACTER_ANIMATION_TRACKER.md, CHARACTER_INTERACTION_QA.md ve CHARACTER_ANIMATION_PERFORMANCE.md ile tutuş denetimini güncelle. Açık satırlar görsel kabul bekliyor. Tüm karakter ve animasyonlar tamamlanmış sayılmamalı.

## Üçüncü oturum (2026-12-22)

El tutuşu artık ortak bir katmanda: `Scripts/Player/HandGripLayer.cs`. Yeni bir nesne eklerken `Grip.Hold(sol mu, HandHold.Rod/Ball/Face/Press/Fingers(...))` çağrısı yeterli, hedefi ayrıca hesaplama. Adım hızı `GaitMatch.cs` içinde.

- `PlayerFootController`: kapsül zeminin 8 cm üstünde duruyordu (`skinWidth`), oyuncu havada görünüyordu. Kapsül merkezi düzeltildi.
- `OurWorldModelLibrary`: namlusu −Z yönüne bakan silah modelleri 180 derece döndürülüyor.
- `ProceduralHumanoid.MixamoBridge`: selam ve tekme prosedürel yoldan oynuyor. `PlayGrenadeLob` yalnızca görseldir, bombanın çıkış anını değiştirmez.
- `MixamoPoseRetargeter`: birkaç santim yetişmeyen elde gövde en çok 17 derece eğiliyor. Uzun silahta sol omuz öne geliyor.

Not ve açık kalanlar: [ilerleme](CHARACTER_ANIMATION_TRACKER.md), [test kipleri](CHARACTER_INTERACTION_QA.md). Commit yapılmadı.
