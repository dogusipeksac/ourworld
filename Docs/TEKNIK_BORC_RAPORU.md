# GRIDROAM — Teknik Borç Raporu (Aralık 2026)

Kapsam: (1) açık dünya sistemleri için test, (2) runtime dünya yerleşiminin güvenliği, (3) mobil performans.
Doğrulama: Unity 6000.4.4f1 batchmode, `-runTests -testPlatform EditMode` → **37/37 yeşil**, derleme hatasız.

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

### Ayrıntılı ölçüm (2. tur) ve yapılan ek iyileştirmeler
Boot sonrası kırılım ölçümü ilk tahminleri düzeltti:
- **Işıklar sorun değil:** 210 Light'ın yalnızca 57'si açık, gölgeli tek ışık güneş (gece aydınlatma sistemi zaten yönetiyor).
- **Animator'lar zaten doğru:** 199'unun tamamı `CullUpdateTransforms` (görünmeyince güncellenmiyor).
- **Asıl yükler:** 13.600 renderer'ın **9.509'u gölge atıyor** (gölge mesafesi: düşük 26 m, orta 45 m — sahnede kayıtlı değer; koddaki 92 m varsayılanı kullanılmıyordu, 45'e eşitlendi); 1.576 runtime materyalin yalnızca 805'i farklı.

Yapılanlar:
- **Materyal kopyaları** (`OurWorldModelLibrary.TintMaterialByKeyword`): `r.materials` renderer'ın tüm materyallerini kopyalıyordu (61 krom, 41 lastik kopyası). Artık yalnızca boyanan slot kopyalanıyor ve aynı renk tonları tek materyali paylaşıyor. Runtime materyal: **1.576 → 1.212** (−%23). Testle korunuyor.
- **Küçük detay gölgeleri** (`MobileShadowCasterOptimizer`): açılıştan 5 sn sonra, kareye yayarak, 60 cm'den küçük ya da 5 cm'den ince (yol çizgisi, kilim) statik mesh'lerin gölgesini kapatıyor. Karakterler, Animator'lı, Rigidbody'li objeler hariç. Sonuç: **701 renderer** — beklenenden az, çünkü gölge atanların çoğu daha büyük; eşik görsel risk olmasın diye yükseltilmedi.

### Kalan en büyük riskler (öncelik sırasıyla)
1. **Gölge çizimi (~8.800 gölge atan renderer):** Gölge mesafesi zaten 26 m / 45 m; yalnızca bu mesafe içindekiler gölge geçişinde çiziliyor. Cihazda GPU-bound çıkarsa sonraki kol: fasad detaylarının (`FacadeDetailDresser`, `--- WORLD_ENVIRONMENT ---` altındaki 7.200 renderer) gölgesini kapat. Görsel karar gerektirdiği için yapılmadı.
2. **Renderer sayısı (~13.600) / draw call:** SRP Batcher aynı shader'ı topluyor ama 13k obje yine de culling ve gölge maliyeti. Öneri: builder'larda statik parçaları `StaticBatchingUtility.Combine` ya da mesh birleştirme ile azaltmak, uzak fasad detaylarına `LODGroup`.
3. **Kalan materyal kopyaları (~400):** karakter kıyafetleri (`MAT_Char_* (Instance)`) ve builder'ların `new Material(lit)` ile renk başına tekrar ürettikleri (321 adet isimsiz URP/Lit). Builder'lara ortak renk-materyal önbelleği eklemek düşük riskli ama dosya dosya yapılmalı (sonradan materyali değiştiren kod olmadığı tek tek doğrulanmalı).
4. **Collider sayısı (6.600, 2.518'i convex olmayan MeshCollider):** `UniversalColliderCoverage` ulaşılamayan dekorlara da collider ekliyor olabilir; fizik sorgu maliyeti.
5. **Dev dosyalar** (`LiveFootballMatch` ~1.700, `LocomotionAndStates` ~1.500 satır): bakım riski; maç sistemleri sadece maç aktifken çalışıyor mu cihaz profilinde teyit edilmeli.

### Cihazda profil alma adımları
1. Build Settings → *Development Build* + *Autoconnect Profiler* (+ iOS'ta *Script Debugging* kapalı) ile cihaza kur.
2. Unity Profiler → cihaz IP'sine bağlan; ana sahnede 60 sn serbest dolaş, 30 sn kalabalık meydanda dur, bir maç başlat.
3. CPU modülünde `PlayerLoop > LateUpdate > ProceduralHumanoid.LateUpdate`, `TownPedestrian.Update`, `Physics.*`, `Gfx.WaitForPresent` (GPU-bound göstergesi) sürelerini not et; Rendering modülünde *Batches / SetPass / Triangles*.
4. Memory Profiler paketiyle bir snapshot: Material/Mesh/Texture sayıları ve boyutları.
5. Xcode Instruments (iOS) → *Time Profiler* + *Metal System Trace* ile GPU zamanı; Android'de *Android GPU Inspector*.
6. Hedef: orta segment cihazda 30 FPS (33 ms), CPU ana iş parçacığı < 20 ms. Sonuçları bu dosyaya ekle.
