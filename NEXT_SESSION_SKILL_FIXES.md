# Sonraki oturum promptu — skill taramasına göre düzeltmeler

> Aşağıdaki "PROMPT" bölümünü olduğu gibi yeni oturuma yapıştır.
> Tarama tarihi: 2026-12-09, commit 090662e. Tarama `.claude/skills/` altındaki 29 skilin
> "pitfalls / verify" listelerine göre 228 runtime C# dosyasında (≈140k satır) yapıldı.

## Taramada zaten SAĞLAM çıkanlar (dokunma)
- Kayıt: SaveManager `.tmp` → `File.Replace` + `.bak`, ileri sürüm koruması var (save-systems ✔).
- Hit-stop: `WaitForSecondsRealtime`, menü açıkken timeScale'e dokunmuyor (game-feel ✔).
- Kamera: `LateUpdate`, `1-exp(-k·dt)` yumuşatma, SphereCast duvar çarpışması, teleport snap fonksiyonları (camera-systems ✔).
- Araba: `Interpolate` + `ContinuousDynamic`, kuvvetler `FixedUpdate`'te (unity-physics / physics-tuning ✔).
- Eski API yok: `FindObjectOfType`, `rb.velocity`, `drag`, legacy `Input.Get*` = 0 (unity-csharp-scripting ✔).
- Safe area: `SafeAreaFitter` var (game-ui-ux ✔).

---

## PROMPT

GRIDROAM (Unity 6000.4.4f1 URP, mobil) projesinde `.claude/skills/` altındaki skillere göre yaptığım
taramada çıkan sorunları düzelt. Kuralları uygula: kodu sen yaz (Gemini'ye devretme), her maddeden önce
ilgili skili yükle, `.mat` dosyalarındaki runtime yan etkilerini commit'leme, sadece ben istersem commit'le.
Türkçe raporla. Maddeleri öncelik sırasıyla yap; her maddeden sonra derle.

### 1. Zaman ölçeği çakışması (YÜKSEK) — skill: `game-feel`, `physics-tuning`
- `World/GtaSandboxActivities.cs:363-364` stunt slow-mo `Time.timeScale = 0.44f` ve
  `Time.fixedDeltaTime = 0.02f*0.44f` yazıyor. `Core/GameFeelAudio.cs:476-485` HitstopRoutine bitince
  koşulsuz `Time.timeScale = 1f` yapıyor → slow-mo sırasında bir çarpma hit-stop'u slow-mo'yu erken
  bitiriyor, `fixedDeltaTime` 0.0088'de kalıyor (fizik 113 Hz'de dönüyor, CPU yükü ↑).
  `World/TacticalArenaMatch.cs:1077` de 2.2x hızlandırma yazıyor.
- Yap: `Core/TimeScaleService.cs` (static) oluştur: istek yığını/öncelik (Pause=0 > Hitstop > SlowMo >
  FastForward), `Push(id, scale)` / `Pop(id)`, uygulanan ölçeği hesaplayıp `Time.timeScale` ve
  `Time.fixedDeltaTime = 0.02f * Mathf.Min(1, scale)` (scale>0 iken) yazsın. Üç yeri buna geçir;
  menü pause'u (MainMenuController) da varsa aynı servise bağla. Hit-stop çakışırsa önceki ölçeğe dönsün.
- Doğrula: bot ile stunt rampasından atlayıp havada bir şeye çarptır (veya editor testinde Push/Pop
  sırasını simüle et); sonunda `timeScale==1` ve `fixedDeltaTime==0.02` olmalı.

### 2. Mobilde 30 FPS kilidi (YÜKSEK) — skill: `performance-optimization`
- `Core/GraphicsProfileManager.cs:28` `mobileTargetFps = 30`. Skill: yüksek tier cihazlarda 60.
- Yap: tier'a göre hedef: High → 60, Medium → 60 (termal düşüşte 30'a in), Low → 30. Ayarlara
  "60 FPS" anahtarı ekle (MainMenuController ayarlar sekmesi, kayda yaz). `PerformanceMonitor` varsa
  ortalama frame time 2 dakika 20 ms'yi aşarsa otomatik 30'a düşsün ve bir kez mesaj göstersin.
- Doğrula: derle; editor'da tier değiştirince `Application.targetFrameRate` doğru yazılıyor mu logla.
  Cihazda 15 dk test etmesini bana söyle (termal).

### 3. Build'de shader kaybolma riski (YÜKSEK) — skill: `unity-build-size`, `shader-programming`
- 139 runtime `Shader.Find` çağrısı var. `Universal Render Pipeline/Particles/Unlit` (6 çağrı) hiçbir
  `.mat` tarafından referanslanmıyor ve GraphicsSettings Always Included listesinde de görünmüyor →
  build'de stripping ile `null` dönebilir (pembe/görünmez efekt). `Universal Render Pipeline/Simple Lit`
  ve `Unlit` için de aynı kontrolü yap. 40 adet `Shader.Find("Standard")` fallback'i URP'de pembe
  render eder; anlamı yok.
- Yap: `Core/RuntimeShaders.cs` static cache: `Lit`, `SimpleLit`, `Unlit`, `ParticlesUnlit`,
  `SpritesDefault` property'leri; null ise `Lit`'e düş ve bir kez `Debug.LogError` yaz. Shader'ları
  garanti etmek için `Assets/GRIDROAM/Resources/RuntimeShaderRefs` altında her shader'dan birer küçük
  `.mat` oluştur (editor script ile, bir kere) VEYA GraphicsSettings Always Included'a ekle — hangisi
  build boyutuna daha az ekliyorsa. `?? Shader.Find("Standard")` fallback'lerini kaldır. Çağrıları
  toplu olarak `RuntimeShaders.X`'e çevir (sed/python ile mekanik; davranış değişmesin).
- Doğrula: derle; `-botMode explore` çalıştır, logda shader null hatası olmamalı.

### 4. Runtime material sızıntıları (ORTA) — skill: `performance-optimization`, `unity-csharp-scripting`
- `renderer.material` her erişimde kopya üretir: `Vehicle/SedanVehicleController.cs:641, 2394`,
  `World/AutoGarageWorkshopManager.cs:316`, `World/PoolWaterAnimator.cs:28`,
  `World/SeaWaveAnimator.cs:34`. 141 `new Material(` var; sahibi yok edilince `Destroy` edilmeyenleri bul.
- Yap: renk/parametre değişimi için `MaterialPropertyBlock` kullan (SedanVehicleController ve
  AutoGarage); tek seferlik kopyalarda kopyayı alana kaydet ve `OnDestroy`'da `Destroy` et. Spawn/despawn
  edilen nesnelerde (trafik arabaları, yayalar, vale arabaları) özellikle kontrol et. Daha önce düzelttiğim
  kural: paylaşılan `.mat` asset'ine asla `EnableKeyword`/`SetColor` yazma.
- Doğrula: bot explore 10 dk; başta ve sonda `Resources.FindObjectsOfTypeAll<Material>().Length`
  logla — sürekli artmamalı.

### 5. Ses mikseri yok (ORTA) — skill: `audio-design`
- Projede `AudioMixer` yok; 24 `AddComponent<AudioSource>` hiçbir bus'a bağlı değil
  (`outputAudioMixerGroup` = 0). Ayarlardaki ses kaydırıcıları kaynakları tek tek geziyor olabilir;
  diyalog sırasında müzik kısma (ducking) yok.
- Yap: `Resources/Audio/GridroamMixer.mixer` (Master → Music, SFX, Voice, Ambience, UI). Kaydırıcı
  0..1 → dB: `20*log10(max(v,0.0001))`. `Core/AudioBus.cs` static yardımcı: `Route(AudioSource, Bus)`.
  Tüm `AddComponent<AudioSource>` noktalarını uygun bus'a yönlendir (radyo/müzik → Music,
  VoiceoverManager → Voice, IstanbulLivingSoundscape → Ambience, GameFeelAudio → SFX/UI). Voice
  çalarken Music'i -8 dB'ye kıs (snapshot veya exposed param, kaydırıcı değerini ezmeden).
- Doğrula: derle; ayarlardaki kaydırıcılar mikser parametresini değiştiriyor mu editor testinde kontrol et.

### 6. Kayıt dışında kalan ilerleme (ORTA) — skill: `save-systems`
- 74 `PlayerPrefs` kullanımı: `World/ShootingRangeArena.cs` (13) rekorları, ve diğerleri SaveData dışında
  → bulut kaydına gitmiyor, cihaz değişince kayboluyor. (`CloudSaveService` ve `FeedbackService`
  PlayerPrefs'i meta veri için kullanıyorsa dokunma.)
- Yap: oyuncu ilerlemesi sayılan PlayerPrefs anahtarlarını listele (bana tabloyu göster), bunları
  `SaveData`'ya alan olarak taşı, ilk açılışta PlayerPrefs'ten bir kez migrate et, sonra sil.
  SaveData sürüm numarasını artır ve migration yaz.
- Doğrula: round-trip: kaydet → SaveManager'ı yeniden yükle → değerler aynı.

### 7. IAP `async void` (DÜŞÜK) — skill: `unity-csharp-scripting`
- `Core/OurWorldIapManager.cs:68` `async void InitializeStore()`: istisna yakalanmazsa sessizce kaybolur,
  nesne yok edildikten sonra devam eder. `try` var ama `catch`'in tüm yolları kapsadığını kontrol et;
  `async Task` yap, çağıranda `_ = InitializeStore()` + `destroyCancellationToken` kullan.

### 8. Küçük temizlikler (DÜŞÜK)
- `Camera.main` 38 kullanım, bir kısmı her karede (`ValetParkingJob.Update`, `TacticalBot`, `TennisCourt`):
  `Awake/Start`'ta cache'le (Unity 6'da ucuz ama null kontrolüyle tutarlı olsun).
- `FindAnyObjectByType<ThirdPersonCameraRig>()` Update içinde tembel cache'leniyor
  (`SedanVehicleController.cs:1741, 2157`, `InteriorZone.cs:118`, `PlayerFootController.cs:1936`):
  rig yoksa her kare arıyor — bir kez denedikten sonra 2 sn bekleme koy.

### Bitiş kontrolü
1. `-botMode missions` (tüm zincir) ve `-botMode explore -botSeconds 600` çalıştır; önceki sonuçla kıyasla
   (36–37/38 görev, explore 0 sorun). `-botMode colliders` → uncovered=0, `-botMode valet` geçmeli.
2. `git status`'ta `.mat` değişikliği varsa geri al.
3. Değişiklikleri madde madde Türkçe özetle; commit için bana sor.

Bot komutu (arka planda, sandbox dışında):
`/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath "$PWD" -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode <missions|explore|colliders|valet> -botSeconds N -logFile <scratchpad>/x.log`
Raporlar: `Logs/BotMissionReport.txt`, `Logs/BotPlaytestReport.txt`.
