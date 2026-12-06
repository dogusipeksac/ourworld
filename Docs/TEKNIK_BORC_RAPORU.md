# GRIDROAM — Teknik Borç Raporu (Aralık 2026)

Kapsam: (1) açık dünya sistemleri için test, (2) runtime dünya yerleşiminin güvenliği, (3) mobil performans.
Doğrulama: Unity 6000.4.4f1 batchmode, `-runTests -testPlatform EditMode` → **35/35 yeşil**, derleme hatasız.

## 1. Testler

| Durum | Ne |
|---|---|
| Düzeltildi | `PrivacyAndReleaseMetadata_AreConsistentAndValid` kırıktı: ed19842'de Firebase Analytics bilinçli eklenmişti, test hâlâ "analytics olmasın" diyordu. Test artık analytics varsa `OurWorldAndroidPostprocess`'in AD_ID iznini sildiğini ve ADID / reklam kişiselleştirmesini kapattığını doğruluyor. |
| Yeni | `OpenWorldBootPlayTests.PrimaryScene_PlayMode_...`: ana sahneyi **gerçekten Play modunda** açar, 8 sn bekler. Açılış sırasında tek bir `Debug.LogError`/exception testi düşürür. 15 runtime sistemin (StreetHustle, CitizenLife, RealWorldDetails, HouseLock, AutoDealership, TaktikArena, Transit, LakeBoating, NightRacing, Parkour, Pet, Business, RealEstate, Social, DynamicStreetEvent) kurulduğunu, StoreAntiTheft'in tembel kurulumunu, sokak tezgahlarının yerleştiğini, oyuncunun spawn noktasının engelli olmadığını ve arenanın spawn'ın üstüne kurulmadığını kontrol eder. |
| Yeni | `WorldPlacementTests` (9 test): ayak izi matematiği, zemin/bordür/kendi collider'larını yok sayma, spawn koruması, engelden kaçıp en yakın boş alana taşıma, boş alan yoksa uyarıyla yerinde bırakma, farklı zemin seviyesine düşmeme, oyuncu kapsülü engel kontrolü, arena ayak izinin tüm kompleksi kapsaması. |
| Yeni | `ProceduralHumanoid_PoseLod_ThrottlesOnlyDistantRigs`. |

Not: Play modu testi EditMode test koşucusunda `EnterPlayMode` ile çalışır; ayrı bir PlayMode assembly'si gerekmez. Ayrıca XML çıktısına bir `[PerfCensus]` satırı yazar (aşağıda).

## 2. Runtime yerleşim doğrulaması

Yeni dosya: `Scripts/World/WorldPlacementValidator.cs`

- `WorldPlacementValidator.Evaluate(...)`: bir ayak izi kutusunu zemin üstündeki katı collider'lara (trigger, terrain, hareketli rigidbody, oyuncu, kendi kökü ve ≤0.35 m bordür/zemin hariç) ve oyuncu spawn'ına (2.5 m yarıçap) karşı test eder.
- `ResolveSite(...)`: istenen nokta geçersizse halkalar hâlinde yakın, düz ve boş yer arar; bulunca taşır + uyarı loglar; bulamazsa **istenen yerde bırakır** (yapı kaybolmasın) + uyarı loglar. Uyarılar `WorldPlacementValidator.Warnings` listesinde toplanır.
- `AuditBuilt(label, root)`: koordinatı başka kodlarca sabit kullanılan (taşınamayan) yapılar için sadece-uyarı denetimi.
- `PlayerSpawnGuard`: açılıştan 3.5 sn sonra bir kez çalışır; oyuncu bir runtime yapının içinde kaldıysa en yakın boş noktaya ışınlar ve uyarı loglar ("oyuna giremedim" sınıfı hataya son emniyet).

Bağlanan noktalar (en riskliden başlayarak):
- **Taktik Arena 4v4** (62×52 m + giriş kapısı): artık `ResolveSite` ile yerleşiyor; engel/spawn çakışmasında 64 m içinde boş alana kayar. Arena kodu yalnızca kendi `transform`'una göre çalıştığı için taşımak güvenli. Mevcut haritada temiz: `(96, -0.05, -240)`.
- **Sadece-uyarı denetimi (`AuditBuilt`)** — koordinatı teslimat/ışınlama kodunda sabit kullanılan yapılar: Oto Galeri, Gece Oto Buluşması, Oto Yıkama, Köpek Kulübesi, Hamidiye AVM, Göl Tekne İskelesi + Gizli Ada, Balık İskelesi, Ev Dekor Panosu, Yüzme Yarış Havuzu + Atlama Kulesi, Oto Tamirhane, Basketbol / Voleybol / Tenis sahaları, (devre dışı) Atış Poligonu. Denetim yapının her katı collider'ını ayrı ayrı yabancı katı geometriye karşı test eder (L şekilli binalarda sınır-kutusu sahte pozitiflerini önler) ve spawn'da duran oyuncuyla kesişip kesişmediğine bakar. Uyarıda ilk 5 engelin adı/konumu ve hangi parçayla çakıştığı yazılır.
- Sokak tezgahları (`StreetHustleGigs.FindSite`) zaten benzer bir kontrol yapıyordu; dokunulmadı.

Mevcut haritadaki sonuç: **çakışma yok.** İlk sürüm (tüm yapının tek sınır kutusu) iki uyarı vermişti: Oto Tamirhane ↔ `Selman_StreetLamp_N_No66Yellow` ve Hamidiye AVM ↔ 15 obje (`Flat11_*`, `Selman_No46S_GreyPinkHouse`). Collider bazlı denetimle ikisinin de sınır kutusunun boş köşesinden gelen sahte pozitif olduğu görüldü.

Boot testi, bu 14 yapının açılışta gerçekten denetlendiğini (`WorldPlacementValidator.AuditedStructures`) doğruluyor. Köpek kulübesi yalnızca oyuncu kulübe sahibiyse kurulduğu için listede yok.

Kalan riskler:
- Kurulum sırası: bir yapı doğrulandıktan **sonra** kurulan başka bir yapı onunla çakışabilir (doğrulama yalnızca o an var olanı görür). `PlayerSpawnGuard` oyuncu tarafını kapatır, yapı-yapı çakışması için boot testindeki uyarı listesine bakılmalı.
- Denetim sadece uyarır, yapıyı taşımaz. Yeni bir yapı/dekor eklendiğinde boot testinin `[Placement]` uyarılarına bakılmalı.

## 3. Mobil performans

### Ölçüm (boot sonrası, editörde sayım — `[PerfCensus]`)
| Kalem | Adet |
|---|---|
| Prosedürel insan rig'i (`ProceduralHumanoid`) | 125 |
| Yaya NPC (`TownPedestrian`) | 39 |
| Renderer | ~13.600 |
| Collider | ~6.600 (UniversalColliderCoverage tek başına +4.087) |
| Light | 210 |
| Animator | 199 |
| Yüklü Material / Mesh | 1.902 / 2.415 |

Açılışta ölçülen tek seferlik maliyetler: `FacadeDetailDresser` ~1,1 sn (70 bina / 900 parça).

### Yapılan düşük riskli iyileştirme
- **Rig poz LOD'u** (`ProceduralHumanoid.LateUpdate`): kameraya 30 m'den uzak NPC rig'leri 2 karede bir, 70 m'den uzaktakiler 4 karede bir pozlanıyor; atlanan süre biriktirilip bir sonraki tick'e veriliyor (yürüyüş hızı/aksiyon zamanlayıcıları gerçek zamanda kalır), NPC'ler karelere dağıtılıyor. Oyuncunun rig'i ve `AlwaysFullRatePose = true` olanlar her kare. 125 rig'in büyük kısmı her an uzakta olduğundan rig CPU maliyetinde kabaca %50–70 düşüş beklenir (cihazda doğrulanmalı).

### Taranan ama sorun olmayanlar
Update/LateUpdate/FixedUpdate gövdeleri tarandı: `Find*`/`GetComponent` çağrılarının hepsi null-kontrollü önbellek (ilk karede bir kez). `TownPedestrian` beyni zaten 48 m ötesinde kısılıyor ve 0.28–0.44 sn'de bir düşünüyor. `Camera.main` Unity 6'da önbellekli.

### Kalan en büyük riskler (öncelik sırasıyla)
1. **Draw call / renderer sayısı (~13.600)** ve **1.900 materyal**: runtime'da üretilen primitive'ler ve materyaller SRP Batcher'ı ve instancing'i bölüyor. Öneri: builder'larda renk başına tek paylaşılan materyal (cache), statik parçalar için `StaticBatchingUtility.Combine(root)` ya da mesh birleştirme, uzak fasad detayları için `LODGroup`/mesafe kapatma.
2. **210 Light**: URP mobilde nesne başına ışık limiti ve gece aydınlatması. Öneri: gece lambalarını emisyon + az sayıda gerçek ışık, uzaktakileri kapatma; gölgesi açık ışıkları sayıp sınırlama.
3. **199 Animator**: `MixamoPoseRetargeter` `CullCompletely`'yi `CullUpdateTransforms`'a çeviriyor; uzak/görünmeyen NPC'lerde Animator'ı tamamen kapatmak ek kazanç verir.
4. **Collider sayısı (6.600)**: `UniversalColliderCoverage` uzak/ulaşılmaz dekor parçalarına da collider ekliyor olabilir; fizik broadphase ve sorgu maliyeti.
5. **Dev dosyalar** (`LiveFootballMatch` ~1.700, `LocomotionAndStates` ~1.500 satır): doğrudan çalışma zamanı maliyeti değil, bakım riski; maç sistemleri sadece maç aktifken çalışıyor mu cihaz profilinde teyit edilmeli.

### Cihazda profil alma adımları
1. Build Settings → *Development Build* + *Autoconnect Profiler* (+ iOS'ta *Script Debugging* kapalı) ile cihaza kur.
2. Unity Profiler → cihaz IP'sine bağlan; ana sahnede 60 sn serbest dolaş, 30 sn kalabalık meydanda dur, bir maç başlat.
3. CPU modülünde `PlayerLoop > LateUpdate > ProceduralHumanoid.LateUpdate`, `TownPedestrian.Update`, `Physics.*`, `Gfx.WaitForPresent` (GPU-bound göstergesi) sürelerini not et; Rendering modülünde *Batches / SetPass / Triangles*.
4. Memory Profiler paketiyle bir snapshot: Material/Mesh/Texture sayıları ve boyutları.
5. Xcode Instruments (iOS) → *Time Profiler* + *Metal System Trace* ile GPU zamanı; Android'de *Android GPU Inspector*.
6. Hedef: orta segment cihazda 30 FPS (33 ms), CPU ana iş parçacığı < 20 ms. Sonuçları bu dosyaya ekle.
