# Our World / Bizim Dünyamız · İstanbul’da bir gün

Unity 6000.4.4f1 · URP 17.4.0 · Android ve iOS · 13 Aralık 2026

> **Canlı Entegrasyon Durumu (Güncel):**
> - **Önceki turda (temel entegrasyon):** `Assets/GRIDROAM/Scripts/Istanbul/` (`StreetRules`, `CrowdBudget`, `DriveResponse`, `HeatPolicy`, `HumanoidContact`, `SelmanCrossing`, `SurfacePalette`), `Editor/BlockLod.cs`, `Editor/IstanbulImports.cs`, sahne `mobileTargetFps=60` / `mediumShadowDistance=36`, `PlayerFootController`, `MixamoNpcSkin`, `SedanVehicleController`, `EngineAudio`, `DayNightCycle`, `NeighborhoodNightLighting`, `UrpRealismLightingOverhaul`.
> - **Bu turda tamamlananlar:**
>   1. `SelmanCrossing`: Tekrar oluşum (duplicate) koruması + sıfır-GC `OverlapBoxNonAlloc` yaya/oyuncu/hayvan doluluk sensörü (`0.35s` çıkış gecikmesi) + `AmbientTrafficManager` içine gerçek `occupied` bağlantısı (yeşilde yaya varken durma, kırmızıda/yayaya korna yok).
>   2. `AmbientTrafficManager`: Havuzlanan araçlar için `CachedVehicleVisuals` + `_agentPool` (sıcak yolda sıfır liste/materyal dizisi tahsisi, havuz dönüşünde ışık/gövde pitch/bekleme sıfırlaması).
>   3. `LivingNeighborhoodPopulator`: `OffDuty` durumunun saat atlamasında veya yaklaşmada kalıcı kilitlenmesini önleyen yeniden değerlendirme.
>   4. `SedanVehicleController`: Eski `hasTurboKit` ile yeni `carTurboStage` çift çarpan (double-count) çakışması giderildi; eski kayıt/ücretli yükseltmeler korundu.
>   5. `IstanbulLivingSoundscape`: `OnAudioFilterRead` ses thread'inde de `AmbienceGain` (-9 dB) ducking uygulanarak tüm mobil ses arka uçlarında (AAudio/CoreAudio) telefon + diyalog çakışmasında tutarlı kısılma sağlandı.
>   6. `GraphicsProfileManager` + `HeatPolicy`: 1 Hz ana-thread termal/kare yükü koruması bağlandı (menü/arka plan/ilk 12 sn ısınma hariç; 5 sn aşırı yük → geçici `Low`, ciddi yük → `30 FPS`, 45 sn temiz → kademeli geri dönüş; oyuncunun kayıtlı `Low`/`Medium` tercihi asla ezilmez). iOS Medium başlangıç `0.90 / 2× / 36 m`, Android Medium `0.85 / 2× / 32 m`.
>   7. Testler: `Docs/Istanbul60/Tests/RulesCheck.csproj` canlı `Assets/GRIDROAM/Scripts/Istanbul/` dosyalarına bağlandı; Unity EditMode testi (`IstanbulRulesEditTests.cs`) ve PlayMode doğrulama botu (`GridroamBotPlaytest.Istanbul.cs`, `-botMode istanbul` / `GRIDROAM → Debug → Run Istanbul Realism Audit`) eklendi.
> - **Henüz doğrulanamayan / dış bağımlılıklar:** Fiziksel Android/iOS cihaz bağlı olmadığı için gerçek cihaz GPU/PSS/termal 20 dakikalık saha ölçümleri (`Olcum.csv`) ve yeni `bundletool` / App Thinning paket çıktıları henüz alınmadı.

**İlk hedef** Hamidiye’de yaklaşık 150 metrelik bir sokakta, aynı kamerayla sabah işe gidişi, öğle yoğunluğunu, yağmurlu akşamı ve gece sessizliğini ayırt edebilmek. Bir ucunda simit fırını, diğerinde durak ve ışıklı geçit olsun. Aynı arabayla Aydos’a çıkıp parke, asfalt, çiftlik yolu ve gölet seslerini sınayalım. İlk iki haftanın kapsamı bu oynanabilir kesit ve tekrar kullanılabilir sistemlerdir.

Bu kit sahneyi veya kayıt verisini değiştirmez. Tablodaki sayılar aksi belirtilmedikçe **tasarım ve kabul hedefleri**. Cihazda ölçüm gerekir.

## 1. En yüksek gerçekçilik etkisi ve en düşük maliyet için ilk 10

| Sıra | Değişiklik | Oyuncunun fark edeceği sonuç | Ek maliyet sınırı veya kontrol |
|---|---|---|---|
| 1 | Deniz’in iki hareket yolunu aynı Speed ölçeğine getir | Yürüyüşte erken koşu ve ayak kayması azalır | Yeni klip yok. 2,25 m/s değerinde Walk baskın |
| 2 | Saatle mevcut figürleri ve araç kapasitesini yönet | Sabah kuyruk, öğlen esnaf, akşam park, gece boşalan durak | Yeni görev NPC’si yok. Trafik Medium’da en çok 6 |
| 3 | Cephede pencere ve vitrinleri grup grup yak | Akşam evler farklı saatlerde canlanır | İki paylaşılan materyal, pencere başına ışık yok |
| 4 | Temas noktasına tek yüzey kimliği ver | Taştan iskeleye geçiş hem duyulur hem hissedilir | Mevcut isabeti kullan, adım başına ek tarama yok |
| 5 | Gün batımı, sis ve ıslaklığı aynı saate bağla | Yağmur biter, yol bir süre daha parlar | SSR, ikinci kamera ve gerçek zamanlı probe yok |
| 6 | Geçide yaklaşırken ön tampon mesafesine göre yavaşlat | Ani fren ve yayanın üstüne yürüme azalır | Yakındaki geçit başına en çok 12,5 sorgu/sn |
| 7 | Araç izini arka tekerin gerçek temasına bağla | Drift izi virajı takip eder, havada kesilir | Var olan 44/80 ortak decal yuvası |
| 8 | Motor yükünü ve turbo dolumunu sese bağla | Gaz kesme ve yükseltme kulaktan anlaşılır | Oyuncuda 2 motor loop’u ve 1 ıslık |
| 9 | Modüler cepheyi derinleştir, kir ve gölgeyi atlasla | Balkon altı, söve, dükkân ve kaldırım ölçek kazanır | Blok başına ana kabukta 1–2 materyal |
| 10 | Yakında IK, uzakta seyrek karar ve sade siluet | Kaldırıma basan ayaklar ve doğal bakış | Oyuncu + en yakın 2 NPC, kare başına en çok 6 ayak ışını |

**Mobil hedefi ve ölçüm kaynağını doğrula.** [Ana sahnede](../../Assets/GRIDROAM/Scenes/GRIDROAM_GarageHarbor_Test.unity) `mobileTargetFps = 30`. [GraphicsProfileManager](../../Assets/GRIDROAM/Scripts/Core/GraphicsProfileManager.cs) editörde ayrı hedef kullanıyor. Eski `Logs/BotAuditReport.txt` kaydındaki 60 değeri cihaz performansını kanıtlamıyor. Aynı kayıtta 13.794 renderer, 5.583 gölge adayı ve 2.627 non-convex mesh collider sayılmış. Bunlar sahne envanteri. Karede çizilen sayıları Frame Debugger’dan al.

## 2. Yedi alanda C# ve entegrasyon

**Kurulum** — [Runtime](Runtime) klasörünü `Assets/GRIDROAM/Scripts/IstanbulPilot/Runtime`, [Editor](Editor) klasörünü `Assets/GRIDROAM/Scripts/IstanbulPilot/Editor` altına kopyala. Mevcut Assembly-CSharp içinde derle. Yeni içerik için ayrı kök `Assets/GRIDROAM/IstanbulPilot/`. Testler Unity dışında kalır. Aşağıdaki bağlantı parçaları ilgili mevcut sınıfın içine girer. Üste `using OurWorld.Istanbul;` ekle. Seri alanları Inspector’dan bağla. Aynı hareket, efekt veya ses için tek üretici bırak. Her özelliği pilot sahnede ayrı ayrı aç.

### 2.1 Mahalle, kavşak, ışık ve hava

[StreetRules.cs](Runtime/StreetRules.cs) saf saat ve yoğunluk fonksiyonlarını içerir. [StreetRhythm.cs](Runtime/StreetRhythm.cs) bir kez oluşturulmuş dekoratif grupları yönetir. Observer olarak ana kamerayı ver. Bir yuvaya bir sohbet çifti ya da küçük kuyruk ve grubun tüm renderer’larını ata. Aynı rolün örneklerini 0,20 / 0,45 / 0,70 / 0,92 eşiklerine dağıt. İlk yükleme sonrasında her 100 ms’de bir yuva değerlendirilir. 20 yuva iki saniyede taranır. 18 m içinde geçiş yapılmaz. Yeni gruplar kameranın arkasında açılır. Bu yüzden saat atlatılan testte köşeyi dönüp tekrar bak.

| Oyun saati | Yer ve davranış | Koşul ve ses |
|---|---|---|
| 05.30–10.00 | Fırında iki kişi, simit arabası, durağa yürüyenler | Commute yükselir. Vitrin sabah açılır, kepenk sesi bir kez |
| 11.30–14.30 | Bakkal önünde kasa, berber müşterisi, tamirhanede iş, çay ocağında iki komşu | Shop ve Tea zirvede. Usta sesi dükkândan gelir |
| 16.30–22.00 | Dolmuştan inenler, park yürüyüşü, gölet üstünde kuşlar | Stroll yağmurda azalır. Kedi tentenin altına geçer |
| 22.00–05.30 | Dükkânlar kapanır, az sayıda taksi, seyrek ev ışığı | Trafik tabanı %25. Gece böcekleri yalnız yeşil alanda |

`LivingNeighborhoodPopulator` içindeki kedi, güvercin ve kuğuları kullan. Kedide iki gölge noktası ve bir mama noktası arasında 8–20 sn bekleme seç. Martıda üç farklı yükseklikte elips ve 2–4 sn süzülme döngüsü yeterli. Gölette su kuşu, kıyıda daha sık martı kullan. Rol yoğunluğu hayvanın hareketini yönetmez. Mevcut hareket sisteminin hangi hedefi seçeceğini besler. Görev aktörünü, koltuk rezervasyonunu, gerçek hat aracını veya kayıtlı hayvanı dekor havuzuna koyma.

**Trafik.** [AmbientTrafficManager](../../Assets/GRIDROAM/Scripts/World/AmbientTrafficManager.cs) içinde yalnız doğum kontrolündeki üst sınırı değiştir. Saat düşünce fazla araçlar mevcut mesafe kuralıyla havuza döner. Saat başına `HandleGraphicsTierChanged` çağırmak görünür araçları silebilir.

```csharp
float hour = DayNightCycle.Instance ? DayNightCycle.Instance.CurrentHour : 12f;
int cap = StreetRules.TrafficLimit(_currentMaxActive, hour);
if (_spawnCheckTimer <= 0f && _activeAgents.Count < cap)
{
    _spawnCheckTimer = 1.2f;
    TrySpawnNearPlayer(playerPos);
}
```

Medium’da 08.00 için 6, 02.00 için 2 araç. Gün içinde 6 yuvanın örnek dağılımı 3 sivil, 1 taksi, 1 dolmuş, 1 otobüs. Mevcut hat yöneticisinin görünür aracı varsa o yuvayı tekrar üretme. Durakta sırayı kaldırım boyunca 0,75 m aralıkla tut. Kapı yaklaşınca ilk yolcuyu ayır, duruş tamamlanınca indirmeye öncelik ver, biniş sonunda sayacı bir kez güncelle.

[CrossingGate.cs](Runtime/CrossingGate.cs) için her yaklaşımda dur çizgisine ölçeği 1 olan bir nesne yerleştir. +Z gidiş yönü. Sinyali ve yalnız yaya gövdelerini kapsayan maskeyi bağla. Geçidi bekleyen yaya, çizgiye girmeden önce `Reserved` bayrağını alsın. Yaya yönetimi son yaya ayrılınca bıraksın. Çakışan araç kollarına ortak rezervasyon ve karşılıklı faz uygula. Sarı/kırmızı girişe kapanır. Geçidi geçmiş aracı içeride durdurma.

```csharp
// ActiveAgent için rota kurulurken cached Gate ve metre cinsinden FrontOffset ekle.
// Pilot şeritte mevcut redLight/mustStop ve hız adımının yerine. Engel testi kalsın.
float travelCap = float.PositiveInfinity;
float desiredSpeed = agent.TargetCruiseSpeed;
if (agent.Gate)
    desiredSpeed = agent.Gate.Limit(agent.Go.transform.position + dir * agent.FrontOffset,
                                   dir, desiredSpeed, out travelCap);
else if (redLight) desiredSpeed = 0f;
if (obstacle) desiredSpeed = 0f;
agent.PrevSpeed = agent.CurrentSpeed;
float rate = obstacle ? (blockedByPedOrAnimal ? 24f : 18f)
                      : desiredSpeed < agent.CurrentSpeed ? 4f : 7.5f;
agent.CurrentSpeed = Mathf.MoveTowards(agent.CurrentSpeed, desiredSpeed, rate * dt);
agent.CurrentSpeed = Mathf.Min(agent.CurrentSpeed, travelCap / dt); // mevcut dt > 0 kontrolünden sonra
bool brakingNow = agent.CurrentSpeed < agent.PrevSpeed || desiredSpeed <= 0f;
UpdateAgentBrakeLights(agent, brakingNow, isNight);
```

Kapıyı son dur çizgisi geçilene dek ilgili şeride bağlı tut. 55 m görüş için pilotta hız en çok 15 m/s. Hızlı yolda görüşü en az v²/(2a) + tampon + örnekleme payına çıkar. HasForwardObstacle acil engel yolunu korur. Dönüşten 15 m önce sonraki segmentin yönüyle `Vector3.SignedAngle` hesapla. ±25° üstünde ilgili kehribar grubu 0,45 sn aralıkla yakıp söndür, çıkışta ve havuza dönüşte sıfırla. Kırmızıda, yayada ve rezervasyonda korna yok. Oyuncu yeşilde yolu 1,5 sn kapatırsa tek kısa korna, 6 sn bekleme. Mevcut TR/EN korna metni dizilerini Update dışına al.

**Atmosfer.** [DayNightCycle](../../Assets/GRIDROAM/Scripts/World/DayNightCycle.cs) tek saat, güneş ve gökyüzü sahibi. `EvaluateAtmosphere` anahtarlarında 06.15 soluk gri-mavi, 12.30 nötr, 18.15 yumuşak kehribar, 19.30 mor-mavi, 22.00 koyu lacivert dene. `ApplyLightingImmediate` içinde yalnız su üstündeki mevcut sis atamasından sonra ekle.

```csharp
float dawn = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(_currentHour - 6.4f) / 1.5f);
RenderSettings.fogDensity *= 1f + 0.28f * dawn;
```

[NeighborhoodWeatherSystem](../../Assets/GRIDROAM/Scripts/World/NeighborhoodWeatherSystem.cs) yağışı ve kuruma süresini sürdürsün. Testte `SetWeather(NeighborhoodWeatherState.SummerShower)` ardından Clear kullan. [UrpRealismLightingOverhaul](../../Assets/GRIDROAM/Scripts/World/UrpRealismLightingOverhaul.cs) zaten Wetness01 okuyor. Yolun mevcut 0,88 ıslak parlaklığını ikinci kez çarpma. Kuru 0,24 → nemli 0,48 → ıslak 0,68 başlangıcıyla dene. Çukurlarda maske ile 0,82 ve albedoda en çok %10 koyulaşma. Fırınlanmış gökyüzü yansıması ve dar güneş vurgusu yeterli. Gölge altındaki kuru zemine ikinci bir materyal grubu ayır. Yağmur parçacıklarını kameraya yakın tut, kapalı alanda bastır.

### 2.2 Deniz, Mixamo ve kamera

[Oyuncu prefabı](../../Assets/GRIDROAM/Prefabs/Player_GRIDROAM.prefab) 2,25 ve 4,25 m/s kullanıyor. [Deniz ağacı](../../Assets/GRIDROAM/Art/Mixamo/Mixamo_Deniz_Controller.controller) eşikleri 0 / 0,5 / 1 ve otomatik eşik açık. [NPC ağacı](../../Assets/GRIDROAM/Art/Mixamo/NPC/Mixamo_NPC_Controller.controller) ise 0 / 1,35 / 3,8 m/s. İki controller’da da IK Pass kapalı. [Oluşturucu](../../Assets/GRIDROAM/Scripts/Editor/MixamoCharacterImporterTool.cs) Deniz için 2,25 ve 4,25 yazmaya çalışıyor. Yeniden üretirken `useAutomaticThresholds = false` ve açıkça 0 / 0,5 / 1 kullan.

[PlayerFootController](../../Assets/GRIDROAM/Scripts/Player/PlayerFootController.cs) içindeki iki Speed yazımını aşağıdaki gibi birleştir. NPC’ye normalizasyon uygulama. Ayakkabı bonusuyla 4,25 üstünde klip hızını en çok 1,22× yap ve diğer aksiyonlara girerken geri al.

```csharp
// Update içinde, Move sonrası yere paralel gerçek yol ölçülünce
characterAnimator.SetFloat(SpeedHash, StreetRules.DenizSpeed(actualSpeed), 0.08f, dt);
// SetExternalLocomotionVisual içinde, eski animNormSpeed hesabının yerine
characterAnimator.SetFloat(SpeedHash, StreetRules.DenizSpeed(speedMs), 0.08f, Time.deltaTime);
```

[HumanoidContact.cs](Runtime/HumanoidContact.cs) Animator nesnesine eklenir. Oyuncuda Near açık. Kökü CharacterController hareket ettirir, root motion kapalı. Mevcut 13,5 m/s² hızlanma, 15,5 yavaşlama ve 24 pivot başlangıç için yeterli. Yeni hız integratörü ekleme. `_planarVelocity = Vector3.MoveTowards(...)` öncesinde seri referans üzerinden `contact.Intent(_planarVelocity, targetPlanarVel, groundedNow, dt)` çağır. Move sonrasında Grounded değerini güncelle. Yüzme, oturma, tırmanma ve ışınlanmada IK’yi bırak.

- **Animasyon kurulumu.** Base Layer’da IK Pass aç. İki ayağın temasını PlantL / PlantR float eğrilerine 0–1 işle. Topuk değmeden ~50 ms önce artır, parmak kalkarken indir. Eğriler yoksa Use Plant Curves kapalı. Walkable maskesi sadece zemin ve kaldırım. Bilek yüksekliğini avatara göre ölç. Çözüm 19 cm üstündeki farkı atlar. Merdiven ve yüksek bordür için ayrı çıkış klibi kullan. [Unity OnAnimatorIK](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/MonoBehaviour.OnAnimatorIK.html)
- **Stop ve pivot.** İsteğe bağlı Stop ve Pivot trigger, Lean float ekle. Locomotion → Stop/Pivot 60–90 ms, girişte exit time kapalı, dönüşte 0,75 normalized time. Lean’i ayrı additive gövde ağacında −1 / 0 / +1 ile en çok 5° kullan. Use Stops ancak bu parametreler bağlanınca açılır.
- **Eller.** Upper adlı Override katmanı, omurga ve kollar açık, kök ve bacaklar kapalı Avatar Mask. Use Upper Layer aç. `Animator.StringToHash("Upper.Door")` değerini statik sakla. PlayUpper ile kapı kolunu hedefle. Yaklaşımda araç yavaş ve duruyor olsun, 0,18 sn’de HandWeight 1, 0,32 sn’de menteşe açılır, 0,52 sn’de el bırakılır. Oturma klibinde tam gövdeye geç, koltuk geçişinde mevcut SetSeatedState çalışsın. İnişte önce GetSafeExitPosition doğrula. İptal veya bitişte ReleaseUpper çağır. Harvest, Repair, ATM, Talk ve Pay aynı şekilde bağlanır. Ekonomi işlemi tek seferlik oyun olayıdır. Animasyon tekrarında ödeme yinelenmez.
- **NPC güvenliği.** [MixamoNpcSkin](../../Assets/GRIDROAM/Scripts/Player/MixamoNpcSkin.cs) oluştururken retargeter ilk referans pozu aldıktan sonra ilk `ApplyVisibility(true, ...)` yerine false kullan. Start’ta aşağıdaki sırayı uygula. İlk kare ve havuzdan dönüş için aynı doğrulamayı yap. Başarısızken sonraki LateUpdate görünürlüğü değiştirmemeli.

```csharp
_spawnTime = Time.time;
_started = HumanoidContact.PrimeNpc(_anim, Random.value);
if (!_started)
{
    if (_retargeter) _retargeter.enabled = false;
    ApplyVisibility(false, force: true);
    return;
}
AdoptLateAccessories();
ApplyVisibility(true, force: true);
```

Geçerli klibin içeriğinde T-pozu varsa durum kontrolü bunu algılayamaz. Her rig için ilk kare önizlemesi, eksik Avatar/clip ve 100 havuz dönüşü testi yap. 0–10 m’de en yakın iki NPC’ye IK, 10–72 m arasında görünürlüğe göre [CullUpdateTransforms](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AnimatorCullingMode.CullUpdateTransforms.html) uygula. Mesafe kontrolünü ayrıca sürdür. 72 m’de görünür hareketli insanı dondurmadan önce daha ucuz LOD’a geçir. Aynı kemiğe hem IK hem LateUpdate retarget yazdırma. [ThirdPersonCameraRig](../../Assets/GRIDROAM/Scripts/Camera/ThirdPersonCameraRig.cs) mevcut stride, landing ve sürüş kanallarını kullansın. Koşu salınımı 1–2 cm, iniş 4–8 cm, 0,25 sn toparlanma dene. Hareket azaltmada salınım ve titreşim sıfır.

### 2.3 Sedan, yol tutuşu ve modifiye

[SedanVehicleController](../../Assets/GRIDROAM/Scripts/Vehicle/SedanVehicleController.cs) WheelCollider, ABS, vites kesintisi, anti-roll, nitro, kapı salınımı, sinyal ve fren lambalarını zaten yönetiyor. `UpdateBodyRollPitch` görsel kökte boyuna ivmeyi ±3,2°, yana ivmeyi ±3,8° ile sınırlıyor. Fiziksel ağırlık transferini süspansiyon ve kütle merkezi belirler. Görsel köke ikinci dönüş veya Rigidbody’ye sahte ek kuvvet verme. Sabit hızlanma ve fren testinde ön/arka `WheelHit.force` toplamlarını karşılaştır. Frenle ön yük ve gazla arka yük artmalı. Kasis üzerinde tam sıkışma varsa basıklığı azalt.

[DriveResponse.cs](Runtime/DriveResponse.cs) mevcut tork hesabının içinden çağrılır. Seri alanlar duman için World simulation space, alev için egzoz ucunda Local, ikisi için de Emission ve Play On Awake kapalı. Duman en çok 24 parçacık, ömür 0,35–0,60 sn. Alev 3–6 parçacık, 60–90 ms, gerçek ışık yok.

```csharp
// Sedan sınıf alanları
readonly DriveResponse response = new DriveResponse();
[SerializeField] ParticleSystem smoke, flame;
[SerializeField] MotorMix motorMix;

// ApplyTuningFromSave içinde turboStage ve _tuningTurboMult hesaplandıktan sonra
response.Configure(turboStage, data.carHasSportExhaust);

// FixedUpdate içinde damageTorqueMult sonrasında, gaz koşulunun DIŞINDA
float liveFactor = response.TorqueFactor(_tuningTurboMult, EngineRpm, effectiveThrottle,
    !parked && hasFuel && _shiftTimer <= 0f && _waterFloodTimer <= 0f && !handbrake, dt);
if (motorMix) motorMix.Boost = response.Boost;
// Mevcut motor torku satırında yalnız _tuningTurboMult yerine liveFactor kullan.
// Oyuncunun vites büyütme dalında, genel egzoz pufu yerine
response.Upshift(flame, EngineRpm, effectiveThrottle);
```

`TeleportAndReset` ve havuza dönüşte `response.Reset()` çalıştır. Mevcut formülde motor kademe başına +%12, turbo tam dolumda +%11, spor egzoz +%4 toplamsal katkı verir. Örneğin motor 2, turbo 2 ve spor egzoz tam yükte 1,50×, boş turboda 1,28×. Ayrı `hasTurboKit` çarpanı 1,28× daha uygulayabiliyor. Eski satın alımın bağımsız hak olup olmadığını kayıt uyumluluğu ve `ComputeDynoStats` ile doğrula. Aynı kazanımı iki kez sayma. Stage 1–3 için nitro süresini aynı hız rotasında 1,2 / 1,6 / 2,0 sn hedefle. Mevcut şarj, yakıt ve vites sınırlamalarını koru. Cam filmi için iç kamera görünürlüğünü koruyan 3 ortak cam tonu kullan. Basıklıkta 10 / 20 / 30 mm başlangıç farkı dene. Tekerin çamurluğa girmesi veya tabanın sürtmesi red sebebi.

**İz ve lastik.** `ComputeAbsBrakeTorque` imzasında `ref float maxRearSlip` sonrasına `bool left, bool submerged, float wet` ekle. Mevcut iki çağrının sonuna sırayla `true, inWater, roadWetness` ve `false, inWater, roadWetness` geçir. İçeride `trackRearSlip` bloğunda aşağıdaki satırı çalıştır.

```csharp
if (_isPlayerDriving && !_inputLocked)
    response.Trace(left, in hit, _rb, CurrentRoadSurface, submerged, wet, smoke);
```

Eski `wantSkidMarks` ve sürüklenme `wantTireSmoke` üretimini pilotta kapat. Düşük hızlı burnout ve puan hesabı ayrı kalır. Hızın teker yönüne göre açısı ve WheelHit kayması birlikte ölçülür. 7°–24° aralığında iz koyulaşır. Sert boyuna kayma ayrıca iz bırakır. Su, havadaki teker ve aşırı eğimde iz atlanır. [Mevcut havuz](../../Assets/GRIDROAM/Scripts/World/WorldRealismAtmosphere.cs) yatay quad kullandığından çok eğimli yollarda normal hizası için PlaceDecal rotasyonuna yüzey normalini taşımak gerekir. Ayak izleriyle paylaşılan yuvalar dolunca en eskisi yeniden kullanılır.

[SurfacePalette.cs](Runtime/SurfacePalette.cs) için Create → OurWorld → Istanbul → Surface Palette. Özellikleri mevcut zeminle eşdeğer paylaşımlı PhysicsMaterial varlıklarını kod olarak kullan. Asfalt, parke, toprak/çim, iskele, su, kum ve iç mekânı tanımla. Farklı yüzeyleri aynı collider’da birleştirme. `SampleVehicleRoadSurface` içindeki isim ayrıştırmayı `CurrentRoadSurface = palette.Road(hit.collider);` ve return ile değiştir. `SampleGroundSurface` içinde de `palette.Resolve(hit.collider)` sonucunu sakla. Bilinmeyen zemin asfalt. Collider olmayan su birikintisinde mevcut inPuddle öncelikli. Eski Grass/Sand/Wood/Indoor toz efektleri için eşleştirmeyi koru.

| Zemin | Arka yanal tutuş katsayısı | Ses, iz ve kamera |
|---|---|---|
| Asfalt | 1,00 | Dar siyah iz, düşük titreşim |
| Parke | 0,92 | Tok ritim, daha kısa iz, hafif yüksek frekans |
| Toprak / çim | 0,78 | Kahverengi iz, lastik çığlığı yerine çakıl |
| Kum | 0,68 | Daha ağır yuvarlanma ve kısa iz |

Tablo mevcut `offroadGripMult` hesabının yerine geçer. Yağmur için 1,00 → 0,80 tek kez çarp. Ön aks ve fren mesafesini ayrı test et. İki aks arasındaki fark savrulmayı büyütüyorsa önce farkı azalt. `SetDrivingDynamics` ve mevcut 58° → 68° takip FOV’unu koru. Vites darbesi en çok +1,25°. Nitro ve hız aynı anda görüşü gereğinden fazla açarsa toplamı sınırla.

### 2.4 Cephe, yol, araç ve URP

**Sanat reçetesi.** Bir cephe modülü 3–3,3 m kat yüksekliği ve 2,8–3,6 m aksla başlasın. Aynı kitin sıva, tuğla ve zemin kat dükkân parçalarını dar ve geniş parsellerde farklı sırala. Yakın apartmanda pencereyi 8–12 cm içeri al. Balkon döşemesi ve üst korkuluğu geometri, ince dikmeleri atlas yap. Dış üniteyi her dairede tekrarlama. Altı gölgeli tente, tesisat, duvar dibi nemi, bina numarası ve elle yazılmış fiyat panosu zemine yakın ayrıntılardır. Uzaktan çatıda su deposu, baca ve anten silueti kalsın.

- 1024² sRGB trim atlasını sıva %35, söve/denizlik %20, dükkân/tente %25, korkuluk/metal %20 böl. Mip taşmasını azaltmak için 8–12 piksel kenar uzat. 1024² normal ve 512² doğrusal maske kullan. Maskede R occlusion, G kir, B emissive, A smoothness. Özel Shader Graph’ta kanalları açıkça bağla. URP/Lit bu özel paketlemeyi kendi başına çözmez.
- Vertex RGB tonu, alfa balkon altı ve pencere kenarı AO ağırlığı. `BaseColor = albedo × tint × lerp(0.72, 1, vertex.a)`. Rengi lineer alanda değerlendir. Kaldırım bordürüne 2–3 cm pah, gider oluğu, rögar ve çatlak ekle. [StreetSurfaceDetailer](../../Assets/GRIDROAM/Scripts/World/StreetSurfaceDetailer.cs) hücrelerini tekrar kullan. Alt alta çakışan şerit/decal yok. Yaya çizgisi gerçekten rampaya ve durağa çıksın.
- Bir kavşakta bank, konteyner, elektrik direği ve okunur sokak levhasını geçişi kapatmayacak şekilde yerleştir. Araçta teker yuvası, lastik yan yüzeyi, koyu panel aralığı, cam fitili ve far iç reflektörü öncelikli. Uzakta koltuk ve jant içlerini çıkar. Camları tek katman tut.
- [FacadeLight.cs](Runtime/FacadeLight.cs) ile bloktaki daire camlarını 2–4 gruba birleştir. Cold ve Warm aynı atlası kullansın. Warm materyalinde emission açık, sıcak açık sarı. Eşikler 0,12 / 0,38 / 0,65. Dükkân gruplarında Shop açık. Armatür gövdesini emissive yap, gerçek lambayı yalnız oyuncuya yakın iki noktada gölgesiz kullan. Durak sinyalini ev gruplarına katma.
- [BlockLod.cs](Editor/BlockLod.cs) sahnede seçili blok altında hazır LOD0, LOD1, LOD2 çocuklarını %28 / %9 / %1,8 ekran yüksekliğine bağlar. Menü **OurWorld → Istanbul → Bind selected LOD0 LOD1 LOD2**. Mesh sadeleştirmesi sanat aşamasıdır. Hedef apartman 6k / 2k / 350 üçgen, sivil araç 10k / 3k / 600, NPC 8k / 3k / 800. Son seviyede gölge kapalı. Ana silueti ve etkileşim collider’ını ayrı tut. Low profil LOD0’ı atlayabildiği için LOD1’de kapı ve vitrin okunmalı.
- Paylaşımlı materyal ve sınırlı shader varyantı kullan. Özel shader’da materyal sabitlerini UnityPerMaterial içinde tut. [SRP Batcher](https://docs.unity3d.com/6000.0/Documentation/Manual/SRPBatcher.html) CPU hazırlığını düşürür. Çizim sayısını bağımsız ölç. Geniş cephelerde [MaterialPropertyBlock](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/MaterialPropertyBlock.html) yerine vertex tint ve ortak materyaller seç. Aynı bank ve direk için GPU instancing ile hücre başına birleştirilmiş mesh’i A/B ölç. Aynı çizimde SRP Batcher ve klasik instancing kazançlarını toplama. Statik batching’i tekrarsız çevrede RAM farkıyla dene. Dynamic batching başlangıçta kapalı.
- Android’de yönetici post-processing’i kapatıyor, mobilde HDR kapalı. Temel görünümü güneş, sis, atlas rengi ve emission ile kur. iOS Medium’da grading için saturation −4, contrast +4 başlangıcı dene. Bloom’u HDR maliyetiyle birlikte ayrı ölç. Eşik 1,1 ve intensity 0,08 yalnız uygun HDR profilinde. GPU farkı 0,5 ms’yi aşarsa kapat. SSAO ve SSR kapalı.

### 2.5 Ses ve mekân

**Mixer** — Master altında UI, Voice, Vehicle, Foley ve Ambience. Ambience altında StreetDuck grubu oluştur. Grup ses düzeyini `StreetDuckDb` adıyla dışa aç, başlangıç 0 dB. Kullanıcı ses ayarı üst gruba ait. Hem Inspector kaynaklarını hem kodla üretilen AudioSource’ları `outputAudioMixerGroup` ile bağla. [IstanbulLivingSoundscape](../../Assets/GRIDROAM/Scripts/World/IstanbulLivingSoundscape.cs) şehir tabanı ve kuş seslerini, [CoastalAmbientAudio](../../Assets/GRIDROAM/Scripts/World/CoastalAmbientAudio.cs) kıyıyı üretiyor. Aynı sesin kaydını üstüne bindirme.

| Dosya | Bağlantı ve başlangıç ayarı |
|---|---|
| [DistrictMix.cs](Runtime/DistrictMix.cs) | Tek yönetici, listener aktif kamera. Kaynakları dünya konumuna yerleştir. Spatial Blend 1, Doppler 0, Play On Awake kapalı. Düz veya hafif mesafe eğrisiyle kodun geçişini iki kez zayıflatma. Diyalog ve telefon aç/kapa olayları Dialogue ve Phone alanlarını güncellesin. İkisi de kapanınca −9 dB’den 0,5 sn’de geri gelir. |
| [FootBank.cs](Runtime/FootBank.cs) | Her zorunlu yüzeye 3–4 farklı mono kayıt, 2 dönüşümlü AudioSource. 0,95–1,05 pitch, değişken kazanç, aynı yüzeyde son klip hariç. HandleFootstepContact içinde mevcut 0,23 sn kontrolünde eski PlayOneShot satırını aşağıdaki koşula al. İz ve su efektleri çalışmaya devam eder. |
| [MotorMix.cs](Runtime/MotorMix.cs) | Oyuncu sedanında ayrı çocuk nesne, low 1600 rpm, high 4300 rpm, turbo ve darbe için dört ayrı kaynak. Loop’ları 1–2 sn kesintisiz, DC ofsetsiz, ses şiddeti dengelenmiş hazırla. 1650–3800 rpm eşit güç geçişi. Boost değeri DriveResponse’tan. OnCollisionImpulse küçük darbeyi ayırır ve 170 ms tekrar engeli uygular. |

```csharp
// groundId = palette.Resolve(hit.collider) sonucu. Ray kaçırırsa Ground.Asphalt ile sıfırla.
Ground surface = inPuddle ? Ground.Water : groundId;
if (!footBank || !footBank.Step(surface, runBlend))
    _footstepAudio.PlayOneShot(clip, vol);
```

[EngineAudio](../../Assets/GRIDROAM/Scripts/Vehicle/EngineAudio.cs) sentez motoru yerine kayıt seçildiğinde sadece motor taşıyıcı kaynağını sustur. Mevcut vites, marş, korna ve kayma kanalları kalsın. Fren/kayma sesinde mevcut MaxRearSidewaysSlip değerine 0,30 eşiğinden sonra 50 ms giriş, 180 ms çıkış ver. Toprakta volümü azalt. Darbe efektini mevcut hasar sesiyle tekilleştir. Kayıt atanmamışsa sentezi açık tut.

**Bölgesel başlangıç miksleri** — Kaynak kazançları gündüz/gece. Çay ocağı 12 m, 0,18/0,04. Mahalle sohbeti 18 m, 0,14/0,02. Çiftlik 32 m, 0,17/0,04. Gölet suyu 24 m, 0,14/0,11. Park cırcırı 25 m, 0/0,12. Birbirine uzak bölgeler aynı anda çalmamalı. Çay kaşığı ve hayvan çağrısı aralıklı tekil olaylar olsun. 2–5 dk telefondan kayıtta yaklaşık −18 ±2 LUFS ve tepe ≤ −1 dBTP başlangıç hedefi. Küçük hoparlör ve kulaklıkta ayrı dinle. Maksimum 2 eşzamanlı uzun stream.

### 2.6 Mobil kare süresi, ısı ve batarya

[MobileSession.cs](Runtime/MobileSession.cs) mevcut kalite yöneticisini kullanır. [HeatPolicy.cs](Runtime/HeatPolicy.cs) her saniye veri alan bir karar kuralıdır. Fiziksel ısı sensörünü okumaz. Ana sahnenin pilot kopyasında `mobileTargetFps` alanını 60 yap. Sadece C# varsayılanını değiştirmek kayıtlı sahneyi güncellemez. GraphicsProfileManager.Start içinde mevcut ApplyTier sonrasında başlat.

```csharp
// GraphicsProfileManager sınıf alanı
MobileSession session;
// Start, kaydedilen tercih uygulandıktan sonra
if (isMobileDevice) session = new MobileSession(this, mobileTargetFps);
// Platform adaptöründen ana iş parçacığına, saniyede bir
public void ReportDeviceBudget(bool warning, bool severe, bool overBudget)
{
    session?.TickSecond(warning, severe, overBudget);
}
```

- **Sinyal.** Android termal durumunu veya iOS thermalState bilgisini mevcut yerel köprüden al. Köprü yoksa warning ve severe false kalır. Son saniyenin aktif CPU/GPU süresi p95 değeri 15 ms üstündeyse overBudget true gönder. Beklenen vSync süresini hesaplama. GPU ölçümü yoksa CPU ve kaçırılan sunumları ayrı izle. 30 FPS’e düşünce toparlanma için yine 60 FPS’in iş yükü eşiğini kullan. Pause, yükleme, uygulama arka planı ve ilk 30 sn örneklerini hariç tut.
- **Karar.** 5 ardışık kötü saniyede geçici Low, 5 daha sürerse 30 FPS, ciddi termal durumda doğrudan Low/30. 45 temiz saniyede tek kademe geri çık. Kullanıcı profil değiştirince tercihi kaydet ve PreferenceChanged ile bildir. Geçici kalite kayda yazılmaz. Profil değişiminde trafik yöneticisinin anlık silme davranışını sahne dışında geri dönüşe çevir. Geçişte shader takılmasını ayrıca ölç. 60 FPS testinde zorunlu kalite düşüşü varsa test başarısız sayılır.
- **Ekran.** 60/120 Hz’de 60 hedefle. Sabit 90 Hz’de 60 tam bölen olmadığı için 45’e düşebilir. Desteklenen 60/120 Hz modu veya ayrı 45 profili seç. Menüde 30, oyuna dönerken aktif termal kademeyi geri yükle. Mevcut NeverSleep ayarını yalnız aktif oyunla sınırla. [Unity hedef kare hızı](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Application-targetFrameRate.html)
- **İş dağıtımı.** [CrowdBudget.cs](Runtime/CrowdBudget.cs) örneğini her ajanda ayrı alan olarak sakla. Havuzdan alırken default yap. 0–15 m / 15–45 m / 45 m ötesi kozmetik kararlar 20 / 5 / 1,25 Hz. Seyrek kararın hedefini normal karelerde yumuşat. Oyuncu, fren, geçit, kapı, çarpışma ve görev süreleri bu süzgeçten geçmez.

```csharp
// Örnek entegrasyon. StableId, Budget ve görsel hedef ajanın alanlarıdır.
if (npc.Budget.Due(npc.StableId, distSq, Time.time, out float elapsed))
    UpdateConversationAndGaze(npc, elapsed);
// Profil / kamera değişiminde bir kere, Update içinde çağırma
CrowdBudget.SetCull(mainCam, smallPropsMask, backgroundCastMask);
```

TagManager’da iki boş kullanıcı katmanına küçük dekor ve arka plan figürü renderer’larını ayır. Mesafeler 38 ve 85 m. Maskeyi kökten tüm çocuklara uygulayıp fizik katmanlarını bozma. Kamera katman görünürlüğü tek başına script maliyetini kaldırmaz.

- **Sıcak yol.** Update, FixedUpdate ve LateUpdate içinde LINQ, metin birleştirme, isimle sınıflama, GetComponent, Find, yeni dizi ve renderer.material yok. Kamera referansını mod değişiminde enjekte et. Çarpışmalar için aktör kayıt tablosunu spawn sırasında doldur. İsim ve `ToLowerInvariant()` kullanan yüzey örneklerini SurfacePalette ile değiştir. Korna dizilerini statik yap. Bildirimleri olay kuyruğuna taşı. Eşya sayaçlarını TMP sayısal SetText ile yalnız değişince güncelle. Havuzun OnEnable/OnDisable maliyetini de ölç. Ses veya NPC havuzu dolduğunda önemsiz isteği atla, oyunda genişletme.
- **Fizik.** Sabit 0,02 sn adımı başlangıçta koru. Sadece oyuncu/araçta interpolasyonu ölç. Dekoratif balkon, klima, kablo ve rögar collider’larını kaldır. Bina dış kabuğunu birkaç box collider, kaldırımı basit yüzeyle çöz. İç mekân, merdiven, su ve görev tetiklerini otomatik silme. Gereksiz katman çarpışmalarını kapat. Raycast sayısı ve teker teması sorgularını ayrı sayaçla izle. `MobileShadowCasterOptimizer` üstüne ikinci tam sahne taraması ekleme.
- **Ölçüm.** CPU Timeline ve GC.Alloc çağrı yığınları için bağlı Development Player, son ısı ve paket testi için Release IL2CPP. Deep Profile kapalı. CPU işleri, render thread ve GPU kısmen paraleldir. Milisaniyeleri toplama. En geç biten bölümle başla.

### 2.7 Paket ve bellek kontrolü

[IstanbulImports.cs](Editor/IstanbulImports.cs) pilot klasörlerine taşınan veya yeniden içe aktarılan içerik için çalışır. Mevcut seslendirmelere dokunmaz. Büyük harf ve klasör isimlerini koru. Menüde **OurWorld → Istanbul → Report Resources sources** kaynak dosya toplamını ve 1 MiB üzerindeki dosyaları raporlar.

| `Assets/GRIDROAM/IstanbulPilot/` altı | İçe aktarma kuralı | Kalite kontrolü |
|---|---|---|
| Textures/Trim, Textures/Normal | En çok 1024², ASTC 6×6, mip açık, Read/Write kapalı | Normal doğrusal, kıyıda gökyüzü bantlaşması ve tabelalar |
| Textures/Small, Textures/Mask | En çok 512², ASTC 8×8, maske doğrusal | Kanal sızıntısı ve uzak mip |
| Audio/Short | Mono 22,05 kHz, ADPCM, Decompress On Load | Kısa ve sık efektler. Çay bardağında bozulma varsa Loop profili |
| Audio/Loop | Mono 32 kHz, Vorbis %50, Decompress On Load | Kısa motor loop’ları, sıfır geçişte kes, dikişi dinle |
| Audio/Ambience | Mono 32 kHz, Vorbis %50, Streaming | Uzun çevre katmanları, Streaming CPU ve eşzamanlı kaynak sayısı |
| Models/Props | High mesh compression, animasyon kapalı | Keskin köşe veya UV bozulursa Medium. Runtime mesh okuyan parçayı bu klasöre alma |
| Models/Clips | Medium, Keyframe Reduction | Humanoid ve kaynak Avatar uyumunu Inspector’da doğrula. Aynı iskelette Copy From Other Avatar, farklı Mixamo iskeletlerinde geçerli kendi Avatar’ı ve ortak klipler |

Pilot için 4K doku ve teslim paketinde 48 kHz stereo WAV kullanma. Ham kayıtları Assets dışında sakla. 1024² ASTC 6×6 tek harita tam mip zinciriyle yaklaşık 0,60 MiB, 512² 8×8 yaklaşık 0,083 MiB GPU verisidir. İki büyük harita ve bir maskenin toplamı yaklaşık 1,36 MiB. Android’de ASTC desteğini cihaz listesinden doğrula. Gerekiyorsa ETC2 hedefiyle ayrı varyantı ölç. Uzun sesi baştan açmak RAM’i artırır. [Unity doku formatları](https://docs.unity3d.com/6000.0/Documentation/Manual/texture-choose-format-by-platform.html) ve [ses içe aktarma seçenekleri](https://docs.unity3d.com/6000.0/Documentation/Manual/class-AudioClip.html)

**Mevcut içerikte ilk denetim**

1. Android ve iPhone için 1024 sınırında yapılan statik tarama her çalışmada 3.027 dosya, 10 uyarı ve 0 hata verdi. `Resources/OurWorldSky` altındaki Dawn, Day, Sunset ve Night 2048×1024. 1024×512 sürümlerini sırayla kıyasla. Kalan altı uyarı TownMap, OurWorldCartographicMap, LaunchScreen, iki dil logosu ve mağaza simgesi. Harita yazıları ve mağaza simgesine toplu sıkıştırma uygulama. Önce Build Report’ta gerçekten pakete gireni bul.
2. `Assets/GRIDROAM/Resources` yerelde yaklaşık 337 MiB disk alanı kaplıyor. Bunun 264 MiB kadarı Audio/Voice altında. Bu sayılar kaynak dosya sistemine ait. [Seslendirme içe aktarıcısı](../../Assets/GRIDROAM/Scripts/Editor/VoiceAudioImportPostprocessor.cs) zaten mono Vorbis %36 ve CompressedInMemory kullanıyor. Yeni efektler için %40–60 aralığını seç. Tüm sesi otomatik %50’ye yükseltmek mevcut paketi büyütebilir.
3. Resources adlı tüm klasörleri ve StreamingAssets’i tara. Dinamik Resources.Load anahtarları, dil varyantları ve NPC prefab adları için kullanım listesi oluştur. Kaldırma adayını önce Assets dışına alıp iki dilde soğuk başlatma, kayıt yükleme, NPC konuşması ve görev testini çalıştır. İsteğe bağlı dil paketlerini ancak çevrimdışı davranış ve gerçek boyut getirisi doğrulanırsa ayır.
4. Strip Engine Code projede açık. Her hedefin aktif Build Profile’ında IL2CPP Release ve Managed Stripping Medium dene. Refleksiyonla yüklenen kayıt, ödeme ve eklenti türlerinde yalnız gereken üyeleri link.xml veya Preserve ile tut. High ancak iki platformun kayıt ve satın alma testlerinden sonra. [Unity managed stripping](https://docs.unity3d.com/6000.0/Documentation/Manual/managed-code-stripping-configure.html)
5. URP Graphics ayarlarında Strip Unused Variants kullan. Build’e giren Low/Medium profillerinde kullanılmayan renderer feature ve gölge seçeneklerini tutarlı kapat. Gece emission, yağmur, sis, instancing ve runtime materyal değişimi varyantlarını cihazda aç. Bir sahnede görülmeyen shader’ı körlemesine silme. [URP varyant ayıklama](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/shader-stripping.html)

## 3. İstanbul görsel ve ses kontrol listesi

- [ ] Saat görünmeden 07.30, 12.45, 18.45 ve 01.30 çekimlerini ayırt edebiliyorum. Sabah simit sırası var, gece aynı dükkân kapalı.
- [ ] Bakkalın kasaları, berberin cam yazısı, çay ocağının tabureleri ve tamirhanenin kirli eşiği farklı. Türkçe İ, ı, Ş ve Ğ işaretleri doğru.
- [ ] Aynı sokakta iki komşu konuşurken biri dinliyor. Bakışlar oyuncuyu sürekli izlemiyor. Kediler duvar boyunca, martılar su üstünde davranıyor.
- [ ] Yolcu kaldırımda bekliyor. Dolmuşun ön kapısı durağa bakıyor. Otobüsten inenler önce çıkıyor. Kırmızıda ve yaya geçidinde korna yok.
- [ ] Sarı taksinin sinyali dönüşten önce, fren lambası hız düşerken yanıyor. Arka aks havadayken iz kesiliyor.
- [ ] Balkonda gölge, pencerede derinlik, tentede solma, kaldırımda onarım yaması var. Her daire aynı saniyede aydınlanmıyor.
- [ ] Yağmurda kapalı yerde damla az, asfalt koyu, su birikintisi daha parlak. Yol yağmur durduktan sonra yavaş kuruyor.
- [ ] Parke, asfalt, tarla, ahşap ve su göz kapalı ayırt ediliyor. Arka arkaya iki adımda aynı kayıt yok.
- [ ] Çay kaşığı dükkândan, hayvan sesi çiftlikten geliyor. Gölette şehir uğultusu geri çekiliyor. Telefon ve diyalog çakışınca ses erken yükselmiyor.
- [ ] Araç gazı kesilince yük azalıyor. Vites, turbo, fren ve darbe birbirini örtmüyor. Kabin kamerasında film gece görüşünü karartmıyor.
- [ ] 100 NPC etkinleştirmesinde T-pozu, 20 binme/inmede kapı içinden geçme ve üst gövde katmanında takılma gözlenmiyor. Beyaz kutu ve eksik materyal yok.

## 4. Android ve iOS performans ve build boyutu bütçesi

**Varsayım** Android için 6 GB RAM’li orta sınıf, iOS için iPhone 12 sınıfı veya benzeri bir alt test cihazı. İlk kabul profili Medium. Hedef modeller henüz kesinleşmedi. Birim MB = 1.000.000 bayt, MiB = 1.048.576 bayt.

| Ölçüt | Android | iOS |
|---|---:|---:|
| Oyun hedefi | 60 FPS / 16,67 ms | 60 FPS / 16,67 ms |
| Aktif ana iş parçacığı p95 / GPU p95 | ≤12 / 13 ms | ≤12 / 13 ms |
| Script / fizik p95, ana iş parçacığı içinde | ≤4 / 2,5 ms | ≤4 / 2,5 ms |
| Kare aralığı p95 / p99, 60 Hz | ≤17,5 / 25 ms | ≤17,5 / 25 ms |
| Toplam draw call p95, UI ve gölge dahil | ≤180 | ≤210 |
| Render edilen üçgen p95, tüm geçişler | ≤350 bin | ≤450 bin |
| Gölge veren görünür renderer / ek gölgeli ışık | ≤45 / 0 | ≤60 / 0 |
| Medium ilk deneme, Render Scale / MSAA / gölge | 0,85 / 2× / 32 m | 0,90 / 2× / 36 m |
| Low, Render Scale / MSAA / gölge | 0,72 / 1× / 20 m | 0,75 / 1× / 26 m |
| Sürekli oyun GC.Alloc, yeni sistemler | 0 B/kare | 0 B/kare |
| Tepe RAM, süreç | ≤1.100 MiB PSS | ≤1.000 MiB physical footprint |
| Yüklü doku / ses belleği | ≤260 / 40 MiB | ≤300 / 40 MiB |
| Gerçek ses kanalı / uzun stream | ≤24 / 2 | ≤24 / 2 |
| Yerel teslim arşivi, sembol düzeni sabit | AAB ≤150 MB | IPA ≤215 MB |
| Cihaz başına sıkıştırılmış indirme hedefi | ≤145 MB | ≤155 MB |
| Pilotun aynı cihazdaki indirme artışı | ≤8 MB | ≤8 MB |
| Kurulu ilk içerik, kullanıcı kaydı hariç | ≤420 MB | ≤450 MB |

Orta iOS profilinde sahne 45 m gölge mesafesi taşıyor. Tablodaki 36 m bir deneme. Android’de yönetici ölçeği ve gölgeyi platforma özel yazıyor. Ürün arşivinin ve indirme farkının ikisi de sınırı geçmemeli. 8 MB artışı yeni ses 2,5 MB, atlaslar 2 MB, mesh ve animasyon 2 MB, kod/varyant 0,5 MB, pay 1 MB olarak böl. Paket farkını A/B derlemesiyle ölç.

**Ölçülen yerel geçmiş** — `Builds/Android/OurWorld_GooglePlay.aab` 139.893.366 bayt (139,89 MB). `Builds/iOS/Export_b15/OurWorld.ipa` 202.002.108 bayt (202,00 MB). IPA içindeki tek bir sıkıştırılmış Symbols girdisi 85.891.374 bayt. Sembolleri çökme analizi için sakla. Eski çıktılar farklı tarihlerden ve mevcut kaynakla aynı sürüm oldukları doğrulanmadı. Bu rakamlardan mağaza indirmesi veya yeni kodun kazancı çıkarılamaz.

**Tekrarlanabilir kabul deneyi**

1. Aynı kaynak revizyonu, mağaza ayarları, mimari, cihaz, parlaklık, şarj durumu, hava, kayıt ve kamerayla temel sürüm ve pilot üret. Sabit 60 Hz veya uyumlu mod. Her koşulda üç tekrar. Soğuk başlangıç ve ilk shader derleme takılmalarını ayrı raporla.
2. 30 sn ısınmadan sonra 5 dk döngüyü 4 kez çalıştır. 0–60 sn fırın ve durak, 60–120 sn kaldırım/ATM/binme, 120–180 sn trafik ışığı ve viraj, 180–240 sn yağmur ve tarla, 240–300 sn gölet ve gece dönüşü. Saati SetTimeOfDay, havayı SetWeather ile aynı geçişlerde ayarla. İlk ve son beş dakikayı kıyasla.
3. Unity Profiler CPU, GPU, Rendering, Audio ve Memory örnekleri, Frame Debugger geçişleri, Android süreç PSS ve iOS Instruments footprint değerlerini ayrı tut. PSS ile footprint doğrudan eşdeğer ölçüler değildir. FPS penceresi, p95/p99 kare aralığı, 33,3 ms üstü kare sayısı, termal seviye, pil değişimi ve canlı renderer sayısını kaydet. İlk ve son tur aktif GPU p95 farkı en çok %10 olsun. Her tur sonunda bellekte sürekli yükseliş veya 30 FPS’e düşüş kabulü engeller.
4. Android’de aynı cihaz profili için bundletool ile APK seti oluşturup `get-size total` çıktısını kaydet. Yerel tek APK dağıtımında o APK’nın gerçek baytını ayrıca ölç. iOS’ta Archive → App Thinning → All compatible device variants, ardından `App Thinning Size Report.txt` içindeki ilgili cihazın sıkıştırılmış ve kurulu boyutu. Mağaza raporuyla teyit et. Yerel IPA’dan sembol boyutunu çıkarmak indirme tahmini vermez.
5. Sınır aşılırsa önce GPU’da gölge mesafesi, saydamlık ve render scale, CPU’da uzak aktör kararları ve collider’lar, pakette Build Report’un en büyük 20 girdisini incele. Tek değişkeni değiştir, aynı üç koşuyu tekrarla. [Ölçüm şablonu](Olcum.csv) her satırda bir tur tutar.

## 5. İki haftalık uygulama yol haritası

| Gün | Yapılacak iş | Gün sonu kabulü |
|---|---|---|
| 1 | Pilot kopya, iki gerçek cihaz, 30 ve 60 hedefli temel sürüm, AAB ve inceltilmiş iOS raporu | İlk rota ve maliyet kaydı mevcut |
| 2 | Speed eşlemesi, otomatik eşikleri kapatma, NPC doğrulama | 0 / 2,25 / 4,25 m/s doğru klip, bozuk Avatar’da prosedürel gövde |
| 3 | Stop, pivot, bakış, ayak IK ve mevcut kamera ayarı | Düz, yokuş ve 12 cm bordürde 10 geçiş, zıplamada ayak kilidi yok |
| 4 | Upper maskesi, kapı ve ATM etkileşimi, hasat ve tamir bağlantıları | İptal sonrası el serbest, işlem yalnız bir kez gerçekleşiyor |
| 5 | SurfacePalette ve beş yüzey için ses bankası | Yol ve adım aynı zemini tanıyor, isim taraması kalktı |
| 6 | Saat grupları, durak ve geçit, sinyal | Dört saat çekimi, kırmızı ve yaya için 20 yaklaşımda geçiş ihlali yok |
| 7 | Turbo, vites, lastik teması, egzoz ve süspansiyon | 0–80, 60–0 ve sabit yarıçaplı virajda stok ve Stage 1–3 kıyası |
| 8 | Bir apartman, bir dükkân ve üç sokak eşyası için trim/LOD | İki sokak açısından siluet korunuyor, Frame Debugger farkı kaydedildi |
| 9 | Pencere grupları, sis, gün batımı ve ıslak asfalt | Dört saat ve kuru/ıslak çiftinde zemin ve gökyüzü tutarlı |
| 10 | Mixer, motor loop’ları, çay ocağı ve gölet bölgeleri | Telefon ve diyalog testi, ani seviye değişimi ve çift motor sesi yok |
| 11 | Mesafe kararları, collider sadeleştirme, gölge ve katmanlar | Yakın trafik davranışı korunuyor, pilot sıcak yolunda 0 B/kare |
| 12 | Termal sinyal, Low geri dönüşü, cihazda 20 dk test | Geçici kalite kayıtlı ayarı bozmuyor, darboğazlar listelendi |
| 13 | İçe aktarma, Resources denetimi, stripping, iki Release build | Boyut farkı ve iki dilde açılış/kayıt/mağaza testi tamam |
| 14 | Üçer tekrar, önce/sonra video ve ölçüm, pilot kararı | Tüm eşikler geçerse diğer sokaklara yay. Aşım varsa en pahalı özelliği kapatıp tekrar ölç |

**Doğrulama kapsamı.** Runtime ve Editor örnekleri Unity 6000.4.4f1’in Roslyn derleyicisiyle projenin önceden üretilmiş referansları kullanılarak ayrı kütüphaneler halinde derlendi. Runtime ayrıca önbellekteki iOS Player referanslarıyla kontrol edildi. [Bağımsız test](Tests/RulesCheck.cs) .NET 10 ile aşağıdaki komutta 2.111 denetim çalıştırır. Bunlar kuralların sayısal sınırlarını ve durum değişimlerini denetler. Controller, geometri, klip, Mixer, native termal köprü ve Inspector bağlantıları pilotun üretim işleridir. Bu teslimatta sahneye kod eklenmedi, yeni cihaz derlemesi veya Play Mode testi yapılmadı.

```sh
dotnet run --project Docs/Istanbul60/Tests/RulesCheck.csproj --artifacts-path /private/tmp/istanbul60-tests
```
