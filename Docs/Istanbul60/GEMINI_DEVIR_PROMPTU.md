# Gemini için uygulama görevi — Our World / Bizim Dünyamız

Unity 6 URP mobil açık dünya geliştiricisi, teknik sanatçı, animasyon ve ses programcısı olarak bu projedeki **yarım kalmış İstanbul gerçekçilik entegrasyonunu tamamla**. Proje dosyalarını aç, mevcut kodu incele, gerekli düzeltmeleri doğrudan uygula, sahne ve prefab bağlantılarını kur, testleri çalıştır ve sonuçları Türkçe raporla. Sadece öneri veya örnek kod verip bırakma. Erişimin olmayan cihaz, dosya veya araç varsa hangi doğrulamayı engellediğini açıkça belirt ve bağımsız işleri tamamla.

## Projeyi aç ve mevcut çalışmayı koru

- Mac proje kökü `/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM`. Başka bilgisayarda `ProjectSettings/ProjectVersion.txt` bulunan proje kökünden ilerle.
- Unity **6000.4.4f1**, URP **17.4.0**, C#, hedefler Android ve iOS. Unity sürümünü ve paketleri bu görev için yükseltme.
- Ana sahne `Assets/GRIDROAM/Scenes/GRIDROAM_GarageHarbor_Test.unity`. Build Settings’te gerçekten etkin sahneyi doğrula. Aşağıdaki kısa kod yolları `Assets/GRIDROAM/Scripts/` altındadır.
- Önce proje talimatlarını, `Docs/Istanbul60/README.md`, `Docs/Istanbul60/Olcum.csv`, `git status --short -uall`, `git diff --stat` ve dokunacağın dosyaların güncel içeriğini oku. Proje talimatı yapısal keşif için codebase-memory becerisini istiyor. Kuruluysa kullan ve güncelliği kaynakla doğrula.
- Çalışma ağacında başka değişiklikler de var. Özellikle SedanVehicleController, PlayerModeController, SaveData, görevler, banka, garaj, çiftlik, UI, bot testleri, mağaza görselleri ve proje ayarlarında var olan çalışmayı koru. Dosyaları topluca geri alma, çalışma ağacını temizleme, sahneyi sıfırdan üretme, oyuncunun kaydını değiştirme. Kapsam dışı değişiklikleri kendi işin gibi raporlama. Doğrudan mağazaya gönderim yapma.
- Unity açık olabilir. Son kontrolde `Temp/UnityLockfile` vardı. Önce açık oturumu doğrula. Aynı projeye ikinci Unity başlatma, kilit dosyasını silme veya kaydedilmemiş sahneyi kapatma. Uygunsa mevcut Editor üzerinden test yap.
- **Medium bir yapay zekâ model seçimiyle ilgiliydi.** Oyuncunun Low/Medium tercihini kayıtta değiştirme ve oyunu Medium’a sabitleme. Varsayılan profili, kullanıcının seçimini ve termal önlemi ayrı yönet.
- `Docs/Istanbul60/` ilk tasarım ve örnek paketidir. README’deki “henüz entegre edilmedi”, “mobil hedef 30” gibi bilgiler ilk aşamaya aittir. Güncel kaynak kodu esas al. **Docs/Runtime veya Docs/Editor klasörlerini Assets’e tekrar kopyalama.** Aynı isimli sınıflar derleme çakışmasına ve çift efektlere yol açabilir. Yeni varlıkları .meta dosyalarıyla koru.

## Şu anda kodda bulunanlar

Aşağıdaki işler kısmen uygulanmış durumda. Önce gerçekten çalıştıklarını kontrol et. Doğru çalışanları yeniden yazma.

| Alan | Mevcut uygulama |
|---|---|
| Sahne | Ana sahnede mobileTargetFps 30’dan 60’a, mediumShadowDistance 45’ten 36’ya alındı. AmbientTrafficManager’a crossingPaint, crossingMetal ve crossingLens materyal referansları eklendi. Bunlar profil seçimini değiştirmiyor. |
| Yeni çalışma zamanı dosyaları | `Scripts/Istanbul/` altında StreetRules, CrowdBudget, DriveResponse, HeatPolicy, HumanoidContact, SelmanCrossing ve SurfacePalette var. HeatPolicy henüz gerçek mobil sinyale bağlı değil. |
| Oyuncu | Player/PlayerFootController içinde iki hız yolu StreetRules.DenizSpeed ile normalize ediliyor. Deniz controller’ında IK Pass açıldı, otomatik eşikler kapatıldı. Editor/MixamoCharacterImporterTool aynı ayarlarla üretim yapacak şekilde güncellendi. HumanoidContact eğim örneklemesine bağlandı. |
| NPC | Player/MixamoNpcSkin ilk pozu doğrulayıp başarısızsa prosedürel gövdeyi göstermeyi deniyor. World/LivingNeighborhoodPopulator saat ve yağmura göre yürüyüş hızını, bazı arka plan aktörlerinin etkinliğini ayarlıyor. |
| Trafik | World/AmbientTrafficManager saat bazlı araç tavanı ve fren mesafesi kullanıyor. Asıl rotada önceden stopLines boştu. Istanbul/SelmanCrossing, Selman üzerindeki x=38,75 ve z=0 civarında iki yön için çizgileri, direkleri ve lambaları çalışma anında oluşturuyor. |
| Araç | Vehicle/SedanVehicleController içinde turbo dolumu, nitro kademesi, spor egzoz tepkisi, yüzeye göre arka tutuş, ABS’deki gerçek WheelHit ile duman ve iz üretimi eklendi. Mevcut WorldRealismAtmosphere ve VisualEffectsManager havuzları kullanılıyor. Vehicle/EngineAudio içinde motor harmonikleri ve turbo sesi değiştirildi. |
| Çevre | World/DayNightCycle sabah sisi, World/UrpRealismLightingOverhaul daha düşük ıslak parlaklık, World/NeighborhoodNightLighting kademeli pencere ışıkları içeriyor. FacadeDetailDresser, StreetSurfaceDetailer ve MobileShadowCasterOptimizer önceden de vardı. |
| Ses | PlayerFootController yedi zemin sınıfı için üçer kısa sentez varyasyonu üretiyor. PlayerModeController.IsDialogueActive eklendi. IstanbulLivingSoundscape ve CoastalAmbientAudio telefon/diyalog sırasında ses azaltmayı deniyor. Tam AudioMixer bağlantısı henüz doğrulanmadı. |
| Editör | Editor/BlockLod.cs ve Editor/IstanbulImports.cs mevcut. Bunların projede bulunması her binanın LOD aldığı veya eski varlıkların yeniden sıkıştırıldığı anlamına gelmez. |

Önceki 2.111 kontrol yalnızca Docs altındaki saf sayısal kurallara aitti. İlk örneklerin Roslyn ile derlenmiş olması canlı oyunun test edildiğini göstermiyor. Son Editor.log’da Assembly-CSharp derleme ve Play Mode yükleme kayıtları görüldü. Son değişiklik setinin tamamı için kontrollü Play Mode, Android/iOS cihaz performansı ve paket doğrulaması yapılmadı.

## 1. Önce derleme ve regresyon kontrolü

1. Mevcut değişiklikleri envantere al, başta hangi hataların bulunduğunu kaydet. Unity Console ve Editor.log içindeki C# hatalarını, missing script, shader, avatar, materyal ve sahne referanslarını kontrol et. Runtime ile Editor kodlarının bağımlılıklarını ayır. Android ve iOS koşullu derleme dallarını da denetle.
2. `Docs/Istanbul60/Tests/RulesCheck.csproj` dosyasını incele. Eski örneklerle canlı kaynaklar ayrışmış olabilir. Testleri gerçekten `Assets/GRIDROAM/Scripts/Istanbul/StreetRules.cs` ve `HeatPolicy.cs` kaynaklarına bağla veya eşdeğer EditMode testleri oluştur. Unity bağımlı davranışlar için Play Mode testi ekle.
3. Var olan `Editor/GridroamBotPlaytest*.cs` altyapısını ve SaveManager.SuppressPersistence korumasını incele. Test sırasında kişisel kayıt, bulut, ödeme veya yayın işlemi yapma. Ayrı bir Istanbul testi ekleyebilirsin. Test modunun çalıştığını ve tamamlandığını rapor sonundan doğrula. Süre dolduğunda yanlış başarı verme.
4. Uygun bir ilk temel ölçüm al. Bu revizyonun başlangıç noktası zaten kısmen değiştirilmiş projedir. Öncesi bulunmuyorsa önce/sonra farkı uydurma.

## 2. Öncelikli düzeltmeler ve eksik sistemler

### A. Selman geçidi ve şehir trafiği

- Oyunu açıp geçidi iki yönden incele. Selman asfaltı yaklaşık y=0,024 üst yüzeyinde, trafik merkezi z=−1,2 ve +1,2 şeritlerinde. Aracın prefabındaki uzunluk 4,42 m. Ölçüleri dünya koordinatlarında yeniden kontrol et. Geçit sokak eşyasına, kaldırıma veya yaya yoluna çakışmasın. Çizgiler asfaltta titreşmesin. Işıklar doğru yöne baksın ve gündüz de okunsun. Paylaşılan materyali bozma.
- Eski Editor/OurWorldPrototypeSetup.Town.cs içindeki x≈24 kavşakları bu aktif rotayla örtüşmüyor. Körlemesine ekleme. SelmanCrossing.Build çalıştıktan sonra iki geçerli stop line ve çalışan TrafficLightCycler bulunduğunu test et. Sahne tekrar açılınca, objeler etkinleştirilince veya profil değişince mükerrer direk oluşmasın.
- Şu anda StreetRules.ApproachSpeed çağrısında yaya ve rezervasyon bilgileri false geçiliyor. Mevcut ileri engel taraması korunarak geçit işgalini ve yaklaşan yayayı gerçek yaya sistemiyle bağla. Tetik alanı veya NonAlloc sorgusu ile güvenilir doluluk üret. Oyuncu, NPC ve gerektiğinde hayvanı algıla. Yol, direk ve arabayı yaya sayma. Birden çok yaya, kapanan collider ve bölgeden çıkmadan devre dışı kalan NPC durumlarını yönet.
- Yeşilde yaya varsa dur. Son yaya çıkınca kısa gecikmeyle hareket et. Kırmızı/sarıda ön tampon çizgiyi geçmesin. Geçide girmiş aracı ışık değişince içeride kilitleme. Geçiş sırasında hız kesmenin son karede sert sıçramaya dönüşmediğini kontrol et. Kırmızıda ve yayaya korna yok. Oyuncu aracı yolu kapattığında bekleme süresiyle tek korna kullan.
- Mevcut loopWaypoints rotalarında dönüş öncesi sinyali planla. Hafif trafik prefabında gerekli amber lens yoksa düşük maliyetli ortak lens ekle. Trafik havuzundan yeniden alındığında sinyal, fren, far, bekleme, teker ve gövde durumları sıfırlansın.
- `TrySpawnNearPlayer` her kullanımda ActiveAgent ve renderer listeleri oluşturabiliyor. Pool nesnesiyle birlikte cache’le. `HasForwardObstacle` içindeki GetComponentInParent zincirlerini ve ışık güncellemesinde dizi döndüren sharedMaterials erişimlerini sıcak yoldan çıkar. İsimle aramayı doğumda bir kez yap. Görev arabasına dönüşümü ve araca binmeyi bozma.
- Taksi, sivil trafik, dolmuş ve otobüsün aynı noktada üst üste gelmesini önle. IstanbulBusSystem ve TransitAndDolmusManager ile otobüs/dolmuş durak kuyruğunu, iniş-biniş sırasını ve araç kapasitesini bağla. Gerçek hat araçlarını görsel araç havuzundan ikinci kez üretme.

### B. Mahalle, hava ve gerçek İstanbul görünümü

- LivingNeighborhoodPopulator içindeki OffDuty alanını kontrol et. Şu an etkin olmayan ve 32 m dışında kalan yürüyenlerin üzerinde hesaplanıyor. Saat atlayınca yakın bir aktör gereksiz yere kaybolmasın veya kapalı kalmasın. Kamera dışında, mesafe eşikleri ve geçiş gecikmesiyle yoğunluğu düzenle. Görev, etkileşim, konuşma ve yolcu aktörleri asla dekor olarak silinmesin.
- Sabah fırın/simit ve işe gidenler, öğlen bakkal-berber-çay ocağı-tamirhane, akşam park ve gölet, gece seyrek trafik ve kapanmış dükkânlar ayrı davranmalı. Çay bahçesinde komşular sırayla konuşsun. Yağmurda tenteye sığınma ve kedi için kuru hedef kullan. Mevcut kuş, kedi, çiftlik ve gölet sistemlerini genişlet. Yeni hareket kodu ve ses aynı olayı iki kez üretmesin.
- NeighborhoodNightLighting.AwakeWindowCount ve LitWindowRendererCount değerlerini gündüz, gün batımı, akşam, gece yarısı ve şafakta kaydet. Sayı sürekli sıfırsa WindowGlass isim filtresini gerçek materyallerle karşılaştır. Kademeli ışıkta gündüz materyallerinin geri geldiğini, zaman atlamasını ve geç yüklenen binaları test et. Her pencereye ayrı Light veya materyal üretme.
- İlk görsel kesit Selman Sokak ve Hamidiye çevresinde yaklaşık 150 m olsun. Oyuncu yüksekliğinden ve araç içinden önce/sonra görüntüler al. Kaldırım bordürü, yaya rampası, rögar, duvar dibi aşınması, balkon korkuluğu, içeri alınmış pencere, klima, tente, tabela, elektrik direği, bank ve konteyneri mekâna göre yerleştir. Zaten bulunan hücre tabanlı çevre detaylarını kopyalama. Yaya yolunu, görev tetiklerini ve kamera görüşünü açık tut. Türkçe karakterlerin doğru göründüğünü kontrol et.
- 512–1024 paylaşılan trim/atlas, vertex tint ve köşe kararması kullan. LOD0/1/2 için gerçekten farklı mesh’ler hazırla. Blok başına küçük materyal sayısı hedefle. Gece ve yağmurda emission, normal ve maskelerin cihazda çalıştığını doğrula. Gün doğumu hafif sis, gün batımı sıcak ışık, yağmur sonrası kademeli kuruma. SSR ve ağır SSAO kullanma. Mobilde HDR ve Android post-processing durumu GraphicsProfileManager tarafından değiştiriliyor. Bloom’u yalnız ölçülmüş bütçe içinde uygula.

### C. Oyuncu ve Mixamo

- Deniz ağacında 0 / 0,5 / 1 parametrelerini gerçek 0 / 2,25 / 4,25 m/s hareketle eşleştir. NPC ağacı 0 / 1,35 / 3,8 m/s olarak kalsın. Normal yürüyüş, otomatik yaklaşma, hızlı koşu, spor, ayakkabı bonusu, zıplama, ani durma ve 180° dönüşü test et. Animasyon oynatma hızının diğer aksiyonlara taşınmasını önle.
- HumanoidContact şu anda oyuncunun eğim örneklemesinde devreye giriyor. Avatar ölçeği, taban yüksekliği ve raycast’in kendi collider’ına çarpması durumunu denetle. Yürüyüşün havadaki ayağını yere kilitleme. 12 cm bordür, rampa ve basamakta topuk kaymasını kontrol et. Mevcut ProceduralHumanoid ve MixamoPoseRetargeter ile aynı kemiklere iki kez uygulama yapma. Gerekirse yakındaki en fazla iki NPC’ye IK bütçesi ayır.
- MixamoNpcSkin ilk karede, havuzdan dönüşte, görünürlük sınırında ve sahne geçişinde T-pozuna düşmesin. Animator PrimeNpc başarısızken prosedürel beden ve aksesuar görünürlüğü geri gelsin. 100 etkinleştirme testi yap. 72 m üzerindeki görünür karakterin donup kaymadığını kontrol et. CullUpdateTransforms tek başına mesafe seçimi sağlamaz.
- PlayerActionAnimator, ProceduralHumanoid.PlayDoorReach, mevcut retarget ve MixamoActionClipPlayer akışlarını incele. Gerçekten eksik olan stop-skid, pivot, lean ve üst gövde etkileşimlerini uygula. Maskeli üst gövde veya mevcut kemik çözümüyle ATM, alışveriş, sohbet, hasat ve tamir hareketlerinde el hedefi ve gövde yönü doğru olsun. Ödeme veya ödül bir kere tetiklensin.
- PlayerModeController.TryEnterVehicle ve TryExitVehicle içinde karakterin bir anda yok olması yerine uygun hızda kapı koluna uzanma, menteşe açılması, oturma ve güvenli iniş sırası ekle. Mevcut kayıt yükleme, anlık kamera geçişi, görev araçları ve hızlı araçtan atlama yollarını koru. İptal, hedefin silinmesi veya sahne kapanmasında kontrol kilidi kalmasın. 20 bin-in döngüsünü doğrula. Kamerada mevcut ThirdPersonCameraRig salınımı, iniş yayı ve FOV kanallarını ayarla.

### D. Sürüş ve ses

- SedanVehicleController içinde stok ve Stage 1–3 tork, turbo, nitro, egzoz, fren ve süspansiyon etkilerini aynı araç ve rotada ölç. Eski hasTurboKit ile carTurboStage/carHasTurboUpgrade çarpanlarının aynı hakkı iki kez sayıp saymadığını kayıt ve garaj satın alımıyla doğrula. ComputeDynoStats, UI ve fizik tutarlı olsun. Ücretli yükseltmeleri ve eski kayıtları koru.
- DriveResponse.Trace gerçek teker temasını kullanıyor. Zemine uyumlu iz, fren kilitlenmesi, su, eğim, havalanma ve toprakta duman davranışını kontrol et. Yatay quad yüzünden dik yokuşta iz kesiliyorsa WorldRealismAtmosphere decal havuzuna yüzey normali aktar. Burnout dumanı, drift dumanı ve egzoz ayrı olaylar olsun. Teleport, havuza dönüş ve araç değişiminde sayaçları temizle.
- SurfacePalette şu anda 512 yuvalı bir collider önbelleği ve ad tabanlı geçiş çözümü. Soğuk temaslarda hit.name hâlâ maliyet oluşturabilir. Sahne ve runtime üreticilerinde mümkün oldukça açık yüzey türü veya paylaşılan PhysicsMaterial eşlemesi yap. Özellikle KilitParke, Parking, asfalt, çim, tarla, kum, iskele, iç mekân ve su birikintisini ayrı test et. Yapay tutuş değişimi yaratmak için tüm fizik materyallerini değiştirme.
- Mevcut EngineAudio sentezi, turbo ıslığı ve RPM harmoniğini dinle. Vites ve fren sesiyle çakışmasın. Yüksek hızda lastik, zemin ve rüzgâr ayrışsın. Çarpışma şiddeti için var olan darbe üreticisini bul. Gerekirse OnCollisionImpulse üzerinden bağla. Kısa loop kaydı uygunsa sentez ile A/B test et ve aynı motoru iki kez çalma.
- Ayak sesinde üç varyasyon gerçekten ayırt ediliyor mu kontrol et. Yalnız gürültü seed’i değişen benzer örnekleri gerekirse topuk-vuruş zamanlaması ve rezonansla çeşitlendir. Adım, iniş ve dönüş yüzeyin sesini korusun.
- Telefon ve diyalog üst üste açılırsa ikisi de kapanmadan ambiyans yükselmesin. Mevcut doğrudan ses azaltmayı tek merkezde topla. Gerçek AudioMixer grupları, kullanıcı ses ayarı ve ayrı ducking katmanı kur. Hedef yaklaşık −9 dB, giriş 100 ms, geri dönüş 500 ms. OnAudioFilterRead çalışan kaynaklarda AudioSource.volume etkisini dinleyerek doğrula. Ses thread’inde Unity nesnesi veya tahsis kullanma. Gerçek 3D konumdan çay kaşığı, esnaf sohbeti, martı, çiftlik ve gölet katmanı ekle. Mevcut kuş ve su seslerini kopyalama.

### E. Mobil performans ve ısı

- Core/GraphicsProfileManager, ana sahne ve aktif URP profilinin **cihazda uygulanan** değerlerini karşılaştır. 60 FPS hedefi 16,67 ms. Kamera, gölge, ek ışık, MSAA, render scale ve post-processing maliyetlerini ayrı ölç. Başlangıç Medium Android 0,85 / 2× / 32 m, iOS 0,90 / 2× / 36 m. Mevcut Low ve kayıtlı grafik seçimini koru.
- Istanbul/HeatPolicy.cs henüz kullanılmıyor. Docs’taki MobileSession önerisini projeye uyarlayarak Android ve iOS termal sinyalleri veya desteklenmiyorsa doğru kare iş yükü ölçümüyle bağla. Ana thread’de saniyede bir örnekle. Menü, arka plan, yükleme ve ilk ısınmayı ayır. VSync beklemesini CPU işi sanma. 5 saniye sürekli baskıda geçici azaltım, ciddi ısıda 30 FPS koruması, 45 saniye temiz durumda kademeli dönüş uygula. Kullanıcı tercihini kayda geri yazma. Hızlı kalite değişim döngüsü oluşmasın.
- CrowdBudget.Due şu an sınırlı noktada kullanılıyor. Uzaktaki kozmetik kararları yay. Kamera katmanları tanımlanıp uygun renderer’lar atanmadıkça SetCull kendiliğinden etkili olmaz. Etkileşim, görev, fizik, UI ve Default katmanını yanlışlıkla kesme. Gölge veren dekoru azalt, collider ve raycast maliyetlerini ölç. Aktif araç güvenliği ve yakın yaya tepkisini seyrekleştirme.
- Update/FixedUpdate/LateUpdate sıcak yollarında LINQ, dizi üretimi, isim işleme, string birleştirme, GetComponent, Find ve renderer.material kopyalarını Profiler ile bul. Havuz açma/kapama dahil yeni sürekli sistemlerde hedef 0 B/kare. Sonucu gerçek GC.Alloc çağrı yığınıyla destekle.

### F. Paket boyutu

- Editor/IstanbulImports yalnız `Assets/GRIDROAM/IstanbulPilot/` altında tanımlı klasörleri kapsıyor. Var olan dosyalara otomatik olarak uygulanmış sayma. Kaynak çözünürlüğü ile platform import boyutunu ayır. Önce Build Report’un en büyük 20 girdisini bul.
- Önceki taramada platform başına 3.027 dosyada 10 uyarı vardı. Resources/OurWorldSky içindeki Dawn, Day, Sunset, Night 2048×1024 görsellerini 1024×512 ile karşılaştır. Haritalar, açılış görseli, iki logo ve mağaza simgesine toplu ayar uygulama. Yeni dokular 512–1024, Android ve iOS ASTC 6×6 / 8×8, 4K yok. Mono kısa efekt ADPCM, motor ve ortam Vorbis %40–60, uzun ortam Streaming. Önceden sıkıştırılmış Voice seslerine toplu yeniden kodlama yapma.
- FBX Medium/High, Keyframe Reduction, ortak klip ve uyumlu humanoid avatar kullan. Resources.Load anahtarlarını, TR/EN ve görev prefablarını doğrulamadan dosya kaldırma. Managed Stripping Medium ve URP varyant ayıklamayı gerçek build’de kaydet. Gece, sis, yağmur, yansıma, satın alım ve kayıt yükleme testlerini geçmeden agresif stripping uygulama.
- Tarihsel arşivler `Builds/Android/OurWorld_GooglePlay.aab` 139,89 MB, `Builds/iOS/Export_b15/OurWorld.ipa` 202,00 MB. IPA içinde tek bir sembol girdisi 85,89 MB. Bunlar eski sürümler, mağaza indirme boyutu ve güncel temel ölçüm sayılmaz. Yeni build’i ayrı klasöre çıkar. Android için bundletool, iOS için App Thinning Size Report kullan. Sembolleri sakla.

## 3. Test, bütçe ve teslim

Önce derle ve pilotu test et. Mevcut açık Unity oturumu yoksa örnek Mac komutları aşağıda. Bot Play Mode’a geçip kendi çıktığından bot çalıştırmasına -quit ekleme. Aktif hedefin import durumunu koru. Otomatik testlerin kayıt baskılamasını çalıştırmadan önce doğrula.

```sh
UNITY="/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -nographics -projectPath "$PWD" -quit -logFile "$PWD/Logs/IstanbulCompile.log"
"$UNITY" -batchmode -projectPath "$PWD" -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode city -botCityOnly time,drive -botDriveWaypoints 6 -botSeconds 300 -logFile "$PWD/Logs/IstanbulCity.log"
```

City botunun zaman ve sürüş testi tüm gereksinimleri kapsamaz. Özellikle geçidin kırmızı ve yeşil durumuna, boş/dolu yaya alanına, gündüz/gece pencere sayısına, ıslak ve kuru zemine, Animator’a, modifiye aktarımına ve termal geri dönüşe ayrı test ekle. Görsel doğrulamada render açık olsun. Editör FPS’sini mobil performans sonucu olarak sunma.

| Hedef | Orta sınıf Android | iOS |
|---|---:|---:|
| FPS | 60 | 60 |
| Ana thread aktif p95 / GPU p95 | ≤12 / 13 ms | ≤12 / 13 ms |
| Draw call p95, gölge ve UI dahil | ≤180 | ≤210 |
| Triangle p95 | ≤350 bin | ≤450 bin |
| Süreç belleği tepe | ≤1.100 MiB PSS | ≤1.000 MiB fiziksel footprint |
| Yeni sürekli sistemler GC | 0 B/kare | 0 B/kare |
| Yerel arşiv | AAB ≤150 MB | IPA ≤215 MB |
| Cihaza indirme | ≤145 MB | ≤155 MB |
| Aynı sürüme göre indirme artışı | ≤8 MB | ≤8 MB |

Bu değerler hedef. Gerçek cihaz varsa aynı kayıt, hava ve kamera ile 20 dakikalık rotayı üç kez tekrarla. Fırın/durak, yaya geçidi, ATM ve araca binme, yoğun sürüş, yağmur, çiftlik, gölet ve gece dönüşü. İlk ve son beş dakikayı karşılaştır. Cihaz yoksa yalnızca doğruladığın sonuçları yaz. `Docs/Istanbul60/Olcum.csv` şablonunu kullan. Sonuç olmadan başarılı işareti koyma.

**Son teslimde** doğrudan projeye yapılan değişiklikleri, hangi dosyaya ne bağlandığını, derleme ve test günlüklerini, gerçek ekran görüntülerini, varsa cihaz ve paket ölçümlerini, kalan riskleri yaz. Kılavuzu canlı durumla güncelle. Daha önce mevcut olan işlerle kendi eklediklerini ayır. Hata veya engel çıkarsa bağımsız maddeleri tamamla. Projeyi derlenebilir, oynanabilir ve tekrar test edilebilir bırak.
