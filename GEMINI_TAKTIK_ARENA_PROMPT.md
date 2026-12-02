# GRIDROAM: "Poligon Taktik" 1. aşama (Gemini'ye verilecek prompt)

> Kullanım: aşağıdaki "PROMPT" bölümünün tamamını Gemini'ye (Antigravity `agy`) ver.
> Proje kökü `/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM`.
> Bu dosya Claude tarafından hazırlandı. Claude işin bir kısmını yaptıysa `git status` ile
> hangi dosyaların zaten var olduğuna bak ve yalnızca eksik maddeleri tamamla.
>
> **Durum (Claude):** 1. aşama `World/TacticalArenaMatch.cs` ve `UI/TacticalArenaHud.cs` olarak yazıldı ve derleniyor.
> Gemini'ye yalnızca oyunda bulunan hataları düzeltmesi ya da 2. aşama (bomba kur/çöz, takım arkadaşı botlar, el bombaları) için ver.

---

## PROMPT

Unity 6 (6000.4.4f1) projesi GRIDROAM'da, Aydos Atış Poligonu'nun yanına **özgün** bir taktik atış modu ekle.
Mod; oyuncunun yürüyerek nişan alıp ateş ettiği, bot düşmanlara karşı oynanan, turlu ve tur başı satın almalı bir moddur.
Bu bir CS:GO kopyası OLMAYACAK: CS:GO harita, isim, logo ve sesleri yok. Tamamen kendi tasarımımız olacak.
Tüm metinler TR + EN olacak (`LocalizationService.IsEnglish`).
Kodlar `Assets/GRIDROAM/Scripts/` altına yazılacak.
asmdef yok; namespace `OurWorld.World` (UI için `OurWorld.UI`).
Input System (yeni) kullanılıyor; `UnityEngine.Input` KULLANMA. Klavye için `Keyboard.current`, mouse için `Mouse.current` kullan.
Ortak giriş için `InputHub.Instance` kullan (`MoveInput`, `LookDelta`, `AttackHeld`, `SprintHeld`).

### Mevcut sistemler (değiştirmeden kullan)

**Silah verisi**
- `LiveShootingRange.Weapons[]` (World/ShootingRangeArena.cs). Her eleman bir `WeaponSpec`.
- `WeaponSpec` alanları: `ModelName`, `NameTr/NameEn`, `BaseMag`, `FireInterval`, `ReloadTime`, `RecoilPitch/Yaw`, `HipSpreadDeg`, `AdsSpreadDeg`, `AdsFov`, `AdsSensScale`, `IsFullAuto`, `IsLongGun`, `Pellets`, `GripLocalOffset`, `GripLocalEuler`, `Scale`.
- `ShootingWeaponId` değerleri: `Pistol9mm=0`, `TrapShotgun=1`, `TacticalCarbine=2`, `Sniper100m=3`.

**Silah modeli**
- Model oluşturma:
  ```
  OurWorldModelLibrary.InstantiateModel(spec.ModelName, parent, Vector3.zero, Quaternion.identity, spec.Scale, removeColliders:true)
  ```
- Parçalar: `OurWorldModelLibrary.FindPart(root, "Part_Muzzle")`.
- Model her karede elin üstüne konur:
  ```
  pos = hum.WeaponGripWorldPos + hum.WeaponGripWorldRot * spec.GripLocalOffset
  rot = hum.WeaponGripWorldRot * Quaternion.Euler(spec.GripLocalEuler)
  ```

**Karakter pozları**
- Nişan pozu: `hum.SetWeaponAimPose(true, spec.IsLongGun, pitchDeg, recoilKick01, reloadProgress01)`. Kapatmak için `SetWeaponAimPose(false,false,0,0,0)`.
- Yürüme animasyonu: `hum.SetLocomotion(speedMs, grounded:true, verticalVelocity:0f, travelDirection)`.
- Ölüm: `hum.PlayKnockdown(duration)`.

**Sesler (`GameFeelAudio`)**
- `PlayGunshotPistol(bool suppressed)`
- `PlayGunshotShotgun()`
- `PlayGunshotCarbine(bool brake)`
- `PlayGunshotSniper()`
- `PlayEmptyClick()`
- `PlayReloadClick(bool complete)`
- `PlayRangeBuzzer()`
- `PlayCoinChime()`
- `PlayUiClick()`
- `SpawnBurst(pos, color, count, spread)`

**Kamera (`ThirdPersonCameraRig`, `FindAnyObjectByType` ile bul)**
- Nişan kamerasını açar:
  ```
  SetAimCameraOverride(true, shoulder:(0.5,1.54,0), dist, fov, sens, minPitch:-35, maxPitch:35, yawCenterDeg:0, yawMaxHalfArcDeg:180)
  ```
  180 değeri dönüşü serbest bırakır. Kapatmak için `SetAimCameraOverride(false, Vector3.zero, 4.6f, 58f)`.
- Diğer çağrılar:
  - `Yaw`, `Pitch`, `FlatForward`, `FlatRight`
  - `GetAimRay()`
  - `ApplyAimKick(pitch,yaw)`
  - `AddShake(i,d)`
  - `SetAimAngles(yaw,pitch)`
  - `SnapBehindTargetImmediate()`
- Mouse ve dokunmatik bakış kamerada kendiliğinden işler (`InputHub.LookDelta`).

**Oyuncu (`PlayerFootController`)**
- `SetSeatedState(true)` kendi hareketini ve CharacterController'ını kapatır. Biz oyuncuyu transform ile kendimiz hareket ettiririz.
- `SetSeatedState(false)` geri açar.
- Diğer çağrılar: `TeleportTo(pos, rot)`, `.Humanoid`.
- Seated iken CharacterController kapalıdır, oyuncunun collider'ı yoktur. Bu yüzden duvar çarpışmasını kendimiz yaparız:
  ```
  Physics.CapsuleCast(r=0.32, yükseklik 0.3..1.6, QueryTriggerInteraction.Ignore)
  ```
  Kaydırarak (slide) hareket et.

**Spor sistemi**
- Spor sistemi `IPlayableSportArena` arayüzünü kullanır (World/LiveSportsArenas.cs).
- Arayüzü uygulayan MonoBehaviour'un altına `InteractableTrigger.Configure(InteractableKind.SportsArena, "sport_tactical_arena", "ui.btn.interact", 3.5f)` + `SetCustomPrompt(tr,en)` konursa, oyuncu etkileşince `PlayerModeController.StartArenaSport(arena)` çağrılır.
- Ardından `BeginPlayerMatch(foot)` çağrılır.
- Ateş (saldırı) tuşu `TriggerPrimaryAction()`, ikinci tuş `TriggerSecondaryAction()` çağırır. İkinci tuş = nişan (ADS) aç/kapa.
- Çıkış tuşu `EndPlayerMatch()` çağırır, oyuncu `ReturnPosition`'a ışınlanır.
- Örnek uygulama: World/ShootingRangeArena.cs `LiveShootingRange` (satır 539+), özellikle `BeginPlayerMatch` ve `UpdateCharacterAndWeaponPose`.

**Diğer**
- Para: `SaveManager.Instance.AddMoney(int)`, `SaveManager.Instance.Save()`.
- Mesaj: `PlayerModeController.Instance.RaiseStatusMessage(string)`.
- Poligon merkezi: `ShootingRangeInstaller.RangeCenter = (92,0,-222)`.

### Yapılacak dosyalar

**1. `World/TacticalArenaMatch.cs`**
- `TacticalArenaInstaller`: `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` ile kurulur. `PlayerModeController` yoksa çık.
  - Bir frame bekle.
  - Arena kökünü world `(150, y, -228)` konumuna kur. `y` = 9 noktadan aşağı raycast ile ölçülen zeminin EN YÜKSEK değeri + 0.05.
  - Kökün altına haritayı ve `TacticalArenaMatch` component'ini koy.
  - Poligon girişine, `RangeCenter + (14,0,4)` noktasına bir "TAKTİK ARENA" tabelası (direk + pano + TextMesh) koy. Tabelaya TacticalArenaMatch altındaki SportsArena trigger'ını ekle (`GetComponentInParent` arenayı bulmalı; tabela TacticalArenaMatch GameObject'inin çocuğu olsun).
  - Sonra `PlayerModeController.Instance.RefreshInteractablesCache()` çağır.

- **Harita**: 60×40 m, yerel x −30..30, z −20..20.
  - Zemin: beton slab (60×0.3×40). Çevre duvarları 4 m yüksek, 0.6 kalın.
  - Uzun ara duvarlar:
    - x=−10 ve x=+10'da, z −8..8 boyunca, 3 m yüksek.
    - Her birinin ortasında z=0'da 3 m geçit var: segmentler z −8..−1.5 ve 1.5..8.
  - Konteyner örtüleri (2.6 m yüksek):
    - (−24, 0) boyut 6×2.4, uzun kenarı x yönünde
    - (24, 0) aynı boyut
    - (−25,−12), (25,12), (−25,12), (25,−12) boyut 4×2.4
  - Sandıklar (1.2 küp):
    - (−12.5,−5), (−17.5,5), (12.5,5), (17.5,−5)
    - (3,−4), (−3,4), (3,10), (−3,−10)
    - (−12.5,13), (12.5,−13)
  - Yarı yükseklik beton bariyerler (2×1×0.5): (0,−13), (0,13), (−15,−9), (15,9).
  - Hepsine BoxCollider ekle (trigger değil). Renkli materyaller kullan (URP Lit `_BaseColor`). Konteynerler kırmızı / mavi / yeşil olsun.
  - Oyuncu doğuşu (0,−17), yönü kuzey. Düşman doğuşları: (−15,17), (0,17), (15,17), (−8,17), (8,17).

- **Yol düğümleri (waypoint grafı)**, yerel konumlar:
  - Şeritler x = −15, 0, 15. Her şeritte z = −17, −12, −6, 0, 6, 12, 17 düğümleri.
  - Kenarlar:
    - aynı şeritte ardışık z düğümleri;
    - z=±17 ve z=±12'de şeritler arası yatay bağlantı;
    - z=0'da (−15,0)–(0,0)–(15,0) (duvar geçitleri).
  - Botlar BFS/A* ile düğümden düğüme düz çizgide yürür.

- **TacticalArenaMatch : MonoBehaviour, IPlayableSportArena** durumları:
  - `Buy(15 sn)` → `Live(105 sn)` → `RoundEnd(4 sn)` → … → `MatchOver`.
  - Maç 9 tur, 5 alan kazanır.
  - Tur başında oyuncu doğuşa ışınlanır, can 100 olur. Zırh yalnızca o turda alındıysa kalır.
  - Tur başına bot sayısı: `min(2 + turIndex, 5)`.
  - Tur kazanma koşulları:
    - Tüm botlar ölünce tur kazanılır.
    - Oyuncu ölünce (can ≤ 0) tur kaybedilir.
    - Süre biterse tur kaybedilir.

- **Ekonomi** (maç içi, ana paradan ayrı): başlangıç 800.
  - Kazanılan tur +3250, kaybedilen tur +1400 (art arda kayıpta +500, en fazla 3400). Öldürme başına +300, kafadan +100 ekstra.
  - Fiyatlar: tabanca bedava; pompalı 1200, tüfek (karabina) 2700, keskin nişancı 4750, zırh 650 (hasarı %40 azaltır), kask+zırh 1000 (kafa vuruşu ×4 yerine ×2).
  - Satın alma: yalnızca Buy fazında, klavyede B ile menü aç/kapa, 1–4 silah, 5 zırh, 6 kask+zırh. Mobil için HUD'da butonlar.
  - Silah sahipliği tur sonunda yaşarsan korunur; ölürsen tabancaya düşer.

- **Oyuncu hareketi ve ateş** (Live fazında):
  - `MoveInput`'u kamera `FlatForward/FlatRight`'a göre uygula. Hızlar:
    - yürüme 4.2 m/s;
    - Sprint tutulursa 5.6 m/s;
    - ADS'de 2.4 m/s.
  - Gövde kamera yaw'ına döner. Yerçekimi yok, zemin y sabit.
  - Ateş: `TriggerPrimaryAction` (yarı otomatik). Tam otomatik silahta `AttackHeld` tutuldukça ateş.
  - Raycast `GetAimRay()` ile, menzil 120. Dağılım:
    - hipSpread (ADS'de adsSpread), hareket ediyorsa ×2.2, bloom ekle;
    - pompalıda `Pellets` kadar ışın.
  - Sekmeyi `ApplyAimKick` ile uygula. R ile şarjör değiştir. Yedek cephane sınırsız.
  - Namlu alevi için küçük sarı küre (0.05 sn), iz (tracer) için LineRenderer (0.07 sn).
  - Hasar: tabanca 28, pompalı saçma başına 16, karabina 33, keskin nişancı 120.
    - Kafa çarpanı ×4: vuruş noktası bot kökünden 1.45 m'den yüksekse kafa sayılır.
    - Mesafe düşüşü: 25 m'den sonra %0.6/m, en az %50.

- **TacticalBot** (ayrı sınıf, aynı dosyada olabilir):
  - Görünüş: `ProceduralHumanoid.Build(parent, skin, shirt, pants, shoes, hair)` + `MixamoNpcSkin.TryAttach(hum, CharacterArchetype.Worker, kırmızı, false)`.
  - Kökünde CapsuleCollider: r 0.35, h 1.8, center y 0.9, trigger değil.
  - Elinde karabina veya tabanca modeli, her kare `SetWeaponAimPose`.
  - Can 100. Ölünce `PlayKnockdown(99)`, collider'ı kapat, 4 sn sonra yok et.
  - Durum makinesi:
    - **Advance**: oyuncunun doğuş tarafına doğru rastgele bir düğüm hedefle ve yürü (3.4 m/s).
    - **Engage**: göz (y 1.55) ile oyuncu göğsü (y 1.3) arası linecast temizse ve mesafe < 40 ise:
      - dur ya da yan adım at;
      - tepki gecikmesi 0.45–0.8 sn;
      - 3'lü seri at, seriler arası 0.5–0.9 sn.
      - İsabet olasılığı: `0.55 - mesafe*0.008`. Oyuncu hareket ediyorsa ×0.7, eğiliyorsa/ADS'deyse etkisiz. Sınırlar [0.08, 0.6].
      - İsabet hasarı 14, zırh varsa ×0.6.
    - **Search**: görüşü kaybettiyse son görülen noktaya en yakın düğüme git (6 sn), sonra Advance'e dön.
  - Linecast kendi collider'ını yok saymalı. `RaycastNonAlloc` kullan, kendi ve diğer bot collider'larını atla.
  - Bot hasar aldığında oyuncuya döner ve Engage'e geçer.

- **Oyuncu hasarı**:
  - Kırmızı ekran flaşı.
  - `cameraRig.AddShake(0.12f, 0.15f)`.
  - Can ≤ 0 olunca oyuncu ölür, tur kaybedilir. Oyuncuya `hum.PlayKnockdown(3)` uygula.

**2. `UI/TacticalArenaHud.cs`** (Canvas ScreenSpaceOverlay, sortingOrder 180, referans çözünürlük 1920×1080)
- Üst ortada skor (SEN 3 – 2 BOT), tur numarası ve geri sayım.
- Ortada artı nişangâh. Hitmarker ve kafa vuruşu için kırmızı X göster.
- Sağ altta can, zırh, şarjör/mermi ve silah adı.
- Sol üstte öldürme listesi: son 4 satır, örn. "SEN ➜ Bot 3 (KAFA)".
- Buy fazında satın alma paneli: 6 buton, fiyatları ve para gösterilir.
- Tur sonu bandı: "TURU KAZANDIN" / "TURU KAYBETTİN".
- Maç sonu skor tablosu: öldürme / ölme / kafa vuruşu / MVP turu / kazanılan ödül. Butonlar: "Tekrar Oyna" ve "Çık".
- Maç sonu gerçek para ödülü: kazanırsa 600 + 40×öldürme, kaybederse 150 + 25×öldürme. `SaveManager.Instance.AddMoney` ile ödenir.

**3. `IPlayableSportArena` metodları**
- `HudText()` kısa durum metni döndürür.
- `PrimaryButtonLabel()` = "ATEŞ", `SecondaryButtonLabel()` = "NİŞAN".
- `ControlsHintKey()` = "sports.shooting.controls".
- `GetHudMeterState()` = `default`.
- `EndPlayerMatch()`:
  - botları ve silah modelini yok et;
  - kamera override'ını kapat;
  - `SetWeaponAimPose(false…)` çağır;
  - `SetSeatedState(false)` çağır;
  - HUD'u gizle.
- `ReturnPosition` = tabelanın önü.

### Yapma
- `ShootingRangeArena.cs`, `PlayerModeController*.cs`, `ThirdPersonCameraRig.cs`, `PlayerFootController.cs` dosyalarını DEĞİŞTİRME.
- Yeni InteractableKind ekleme. `SportsArena` yeterli.
- `UnityEngine.Input` kullanma. Editor scripti ekleme.

### Kontrol
Bitince derleme kontrolü yap. Unity açıkken batchmode çalışmaz; şu yöntemi kullan:
1. `Assembly-CSharp.csproj`'u `ZZ_Check.csproj` adıyla kopyala.
2. İlk `<ItemGroup>`'a yeni dosyaları `<Compile Include=...>` olarak ekle.
3. `<BaseIntermediateOutputPath>` ve `<OutputPath>` değerlerini /tmp'ye yönlendir.
4. `dotnet build ZZ_Check.csproj` çalıştır, ardından `ZZ_Check.csproj`'u sil.
5. 0 hata olmalı.
