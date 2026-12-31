# GÖREV: Oyunu baştan sona oynayan bot + bulduğu her hatayı düzeltme

Sen kıdemli bir Unity geliştiricisi ve oyun test mühendisisin. Proje: GRIDROAM / "Our World", Unity 6000.4.4f1, URP, mobil açık dünya oyunu.
Ana proje klasörü: `/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM`

İki işin var:

1. `omni` adında bir bot modu yaz. Bot haritada ulaşılabilen her yere gerçekten yürüyerek bassın, bütün görevleri, işleri ve etkinlikleri oynasın, bütün etkileşimleri denesin.
2. Botun bulduğu gerçek hataları oyunun kodunda düzelt ve düzeldiğini aynı testi tekrar koşarak kanıtla.

Döngü: **koş → raporu oku → kök nedeni bul → düzelt → aynı parçayı tekrar koş → sıradaki hata.** Aşağıdaki "Bitti sayılma şartları" sağlanana kadar devam et. Yalnızca plan ya da rapor yazıp durma. Benimle Türkçe konuş.

---

## 0. Kesin kurallar

1. **Unity'yi ana projede batch modda çalıştırma.** Ana proje editörde açık olabilir. Testleri ayrı bir kopyada koş (Bölüm 1). Açık olan Unity'yi kapatma, `Temp/UnityLockfile` dosyasını silme.
2. **Kodu ana projede değiştir**, sonra kopyaya eşitle. Kopyada düzeltme yapma, kaybolur.
3. Kopyada `companyName` mutlaka farklı olmalı. Aynı kalırsa testler benim kayıt dosyama yazar.
4. İşe `git switch -c bot/tam-oyun` ile başla. Her doğrulanmış düzeltmeyi ayrı ve küçük bir commit yap. **Push, merge, mağaza derlemesi ve yükleme yapma.** `release/` altındaki betikleri çalıştırma, sürüm numarasına dokunma.
5. `Assets/_Recovery` ve `Assets/_Recovery.meta` bana ait: silme, commit etme. `git add -A` kullanma, dosyaları adıyla ekle.
6. `.unity` sahnesini elle düzenleme, sahne üreticisini (`OurWorldPrototypeSetup`) yeniden çalıştırma. Gerekli görürsen önce bana sor.
7. **Testi geçirmek için hile yapma:** kontrolü silme, eşiği gevşetme, hatayı `try/catch` ile yutma, log'u susturma, özelliği ya da nesneyi kaldırma, "bilinen sorun" listesine atıp geçme yok. Test yanlışsa neden yanlış olduğunu kanıtla, sonra testi düzelt.
8. Oynanış dengesini (ödül, fiyat, süre, hız) hata olduğu kanıtlanmadıkça değiştirme. Tasarım kararı gerektiren şeyleri "Bana sorulacaklar" listesine yaz.
9. Satın alma tamamlama, reklam izleme, buluta yazma, Firebase kuralı yayınlama yok. Bu ekranlar yalnızca açılıp kapatılarak denenir.
10. Çalıştırmadığın bir testi "geçti" diye yazma. Telefonda denenmeyen şeyi telefonda çalışıyor sayma.
11. Yeni model ya da doku gerekirse `.agents/rules/realistic-world-art-and-water.md` kurallarına uy, paket boyutunu büyütme.

---

## 1. Test ortamı

Yeni kopya: `~/GridroamBotTest`. `~/GridroamArtTest` ve `~/GridroamArtTest2` klasörlerine dokunma.

```bash
SRC="/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM"
DST="$HOME/GridroamBotTest"
mkdir -p "$DST/Logs"
rsync -a --delete --exclude '_Recovery' --exclude '_Recovery.meta' "$SRC/Assets/" "$DST/Assets/"
rsync -a --delete "$SRC/Packages/" "$DST/Packages/"
rsync -a --delete "$SRC/ProjectSettings/" "$DST/ProjectSettings/"
cp "$SRC/remote_config.json" "$DST/"
[ -d "$DST/Library" ] || rsync -a "$SRC/Library/" "$DST/Library/"
sed -i '' 's/^  companyName:.*/  companyName: GridroamBotTest/' "$DST/ProjectSettings/ProjectSettings.asset"
grep companyName "$DST/ProjectSettings/ProjectSettings.asset"   # GridroamBotTest yazmalı
```

Bunu `scripts/bot/sync_copy.sh` olarak kaydet ve **her eşitlemeden sonra** `companyName` satırını tekrar denetle.

Bot koşusu (`-quit` verme, bot kendisi kapanır; ekran görüntüsü alındığı için `-nographics` de verme):

```bash
/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath "$HOME/GridroamBotTest" \
  -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch \
  -botMode omni -botPart walk -botSeconds 7200 \
  -logFile "$HOME/GridroamBotTest/Logs/omni_walk.log"
```

EditMode testleri: aynı Unity, `-batchmode -projectPath "$HOME/GridroamBotTest" -runTests -testPlatform EditMode -testResults <xml> -logFile <log>`.

Aynı kopyada aynı anda iki Unity çalıştırma. Uzun koşuları arka planda başlat, log'u izle.

---

## 2. Önce mevcut altyapıyı oku, sıfırdan yazma

Bot altyapısı hazır: `Assets/GRIDROAM/Scripts/Editor/GridroamBotPlaytest*.cs` (partial sınıf).

- `private static IEnumerator Play_<mod>()` yazan her metot `-botMode <mod>` ile kendiliğinden çalışır.
- Akış: `yield return 0.5f` saniye bekler, `yield return BaskaEnumerator()` iç içe çalışır. Süre `EditorApplication.timeSinceStartup` ile ölçülür, bu yüzden `Time.timeScale` ile hızlandırma yapma.
- Kullanacağın yardımcılar: `FishBoot`, `CloseEverything`, `WalkInto`, `DriveInto`, `DriveTo`, `EnsureOnFoot`, `EnsureDriving`, `Ground`, `PlayerDiag`, `Note`, `OnLog`, `Arg`, `FishShot`, `PlayOneMission`. (`FishBoot` balıkçılık kaydını sıfırlar; bunu bilerek kullan.)
- Oyuncu girdisi: `InputHub` (`SetTouchMove`, `SetTouchSprint`, `SetTouchGas`, `SetTouchBrake`, `SetTouchSteerLeft/Right`, `TriggerTouchInteract`, `TriggerTouchJump`, `TriggerTouchAttack`, `TriggerTouchExitVehicle`, `TriggerTouchPhone`...).
- Kaynak listeleri: `MissionManager.Instance.Catalog`, `ActivityDirectory.All`, `InteractableTrigger` ve `InteractableKind`, `JobManager`/`JobType`, `IPlayableSportArena`, `IslandRoads.Fixed/West/WestStreets`, `OurWorldCartographicMap.WorldMin/Max`.

Hazır modlar (önce koş, tekrar yazma): `missions city dispatch gigsdispatch valet police homes inside west strait bridge sea beach dive divelife divelake lake fishing fishmarket farm agro agrodrive football basketball volleyball racquet streetsports swimshoot racecar racemoto meetarch transport tablebus busleave vehiclecare tunnelwash tuning autobusiness parking parkhard parkrules fasttravel errands spread prompts rooms unseen solid solidwalk clash floors crash carscan npcwalk npclife softcull simmenu uitap abuse store economybalance framecap gcprofile perfaudit`

**Mevcut botların bildiğim açıkları, `omni` bunları kapatmalı:**

- `fullsweep` yalnızca x,z = −420..420 arasını 60 m aralıkla ışınlanarak yokluyor; her noktada 0,06 saniye duruyor. Harita ise x −1215..665, z −940..940. Yani harita gerçekte yürünmüyor.
- `missions` takılan adımı `ForceCompleteStep` ile geçiyor, `WalkInto` son 4 metreyi yürüyemezse ışınlanıyor. Bunlar başarı değil, hata sayılmalı.
- Birçok bot etkileşime bastıktan sonra **sonucu** denetlemiyor, sadece istisna çıkmadığına bakıyor.
- `Finish()` birçok modda aynı `BotPlaytestReport.txt` dosyasına yazıyor; sonraki koşu öncekini eziyor.
- Unity editörünün kendi `UnityEditor.Search` istisnası her koşuyu hatalı gösteriyor. Yalnızca yığını tamamen `UnityEditor.Search` olan bu istisnayı ayrı say, başka hiçbir şeyi eleme.

---

## 3. `omni` botu

Yeni dosyalar: `Editor/GridroamBotPlaytest.Omni.cs` (yönetim, rapor), `.OmniWalk.cs`, `.OmniDrive.cs`, `.OmniUse.cs`, `.OmniPlay.cs`. Hepsi `#if UNITY_EDITOR` içinde; oyuna giren derlemeye bot kodu ekleme.

Parametreler: `-botPart walk|drive|use|missions|activities|ui|save|all`, `-botHalf 0|1`, `-botBox "x0,z0,x1,z1"`, `-botResume 1`, `-botOnly <id>` (tek bulguyu tekrar oynatmak için).
İlerlemeyi en geç dakikada bir `Logs/Omni/<part>_progress.json` dosyasına yaz; Unity çökse de `-botResume 1` kaldığı yerden devam etsin.

### 3.1 walk: haritanın her yerine basmak

1. Haritayı `OurWorldCartographicMap` sınırlarında 8 × 8 m hücrelere böl. Kapsül yoklamasıyla (`unseen` botundaki sel yöntemi) her hücreyi sınıflandır: yürünür, su, yapı içi, ulaşılmaz.
2. Yürünür hücreleri komşuluğa göre gez. Oyuncu joystick ile, engellerin çevresinden yol bularak **gerçekten yürüsün**. Işınlanma yalnızca yeni bir bölgenin başına gitmek ve takılmadan kurtulmak için serbest. Her ışınlanmayı say ve nedenini yaz.
3. Bir hücre ancak oyuncunun ayağı yürüyerek içine bastıysa "basıldı" sayılır.
4. Uzak bölgeler oyuncudan uzakken kapalıdır. Bölgeye varınca 1 saniye bekle, `UniversalColliderCoverage.Instance.SweepNow()` çağır, sonra denetle.
5. Yolların iki kaldırımı, köprü, iskeleler, plajlar, parklar, çiftlikler, AVM'nin her katı, hapishane, spor alanları, merdivenler, girilebilen odalar ve batı yakası ayrı ayrı kapsansın. Su hücrelerinde yüzülsün, dalınsın ve kıyıya geri çıkılsın.
6. Yürürken yakala: zeminden düşme, zemine gömülme, havada durma, 2 saniyeden uzun takılma, görünmez engel, içinden geçilen duvar, çıkılamayan çukur/oda, kamera duvarın içinde, yürüme animasyonu olmadan kayma, pembe/eksik malzeme, eksik script, gözün önünde belirip kaybolan nesne.
7. Çıktı: `Logs/Omni/coverage.png` (yeşil basıldı, kırmızı basılamadı, mavi su, gri yapı) ve `coverage.tsv` (hücre, durum, neden).

### 3.2 drive

`IslandRoads` ve sokak düzenindeki bütün yolları iki yönde sür. Köprüyü, rampaları, otoparkları ve pistleri dahil et. Yakala: araç takılması, yolda basamak, devrilme, yoldan düşme, yolu kapatan nesne, trafiğin kilitlenmesi, yanlış yöne giden araç, yaya çarpınca duvara çarpmış gibi durma. Her araç türüne (araba, motor, bisiklet, tekne, traktör, otobüs, uçan araç varsa o da) bin, sür, dur, in; indikten sonra oyuncu serbest olmalı.

### 3.3 use: bütün etkileşimler

Sahnedeki **her** `InteractableTrigger` için: yanına yürü, ekranda ipucunun çıktığını doğrula, etkileşim düğmesine bas ve **durumun gerçekten değiştiğini** denetle. Örnekler: kapı açıldı ve geri kapandı; oturuldu ve kalkıldı; ürün sepete girdi, para doğru düştü; ATM bakiyesi tuttu; yakıt arttı; yatak saati ilerletti; NPC konuştu ve konuşma kapandı. Hiçbir şey değişmiyorsa "ölü etkileşim" hatasıdır. Her birinden sonra panel kilidi kalmamalı, oyuncu yürüyebilmeli.
Raporda `InteractableKind` başına toplam/denenen/başarılı sayısı olsun. Hiç örneği bulunmayan tür ayrıca yazılsın.

### 3.4 missions: bütün görevler

- Listeyi çalışma anındaki `Catalog.missions` içinden al (6., 7. ve 8. bölüm görevleri oyunda ekleniyor; sabit sayı yazma). Kuzeyyaka hikâye zincirini de oynat.
- İki geçiş yap: (a) temiz kayıtla baştan sona sırayla, kilitler doğal açılarak; (b) her görev tek başına.
- Her adımı oyuncu gibi yap. Zorla tamamlama ya da hedefe ışınlanma gerektiyse görev **BAŞARISIZ** sayılır.
- Denetle: hedef işareti doğru yerde ve ulaşılabilir, metin çevirisi eksik değil, süre yeterli, bütün diyalog seçenekleri deneniyor, ödül bir kez veriliyor, sonraki görev açılıyor.
- Her görevde ayrıca: bilerek başarısız ol → yeniden dene; ortasında iptal et → yeniden başlat.

### 3.5 activities: görev dışındaki her şey

`ActivityDirectory.All` içindeki her kaydı ve bütün işleri baştan ödüle kadar oynat: pizza, taksi, temizlik, boyama, kurye, yol yardım, nakliyat, vale, otobüs, simit, sokak müziği, mahalle istekleri, balık, dalış, tekne, plaj, çiftlik, oto servis, yatırım alımı, park sınavı, parkur, yarış, drift, bütün sporlar, masa tenisi, atış poligonu, taktik arena, polis kovalamacası, yakalanma ve hapishane. Uygun hazır modu çağır, eksik kalan kaydı kendin yaz. Her biri için: başla, bitir, ödülü doğrula, yarıda bırak, iki kez başlat, parasız dene, sırasında ışınlan.

### 3.6 ui ve save

- Ana menü, ayarlar, telefonun bütün sekmeleri, harita, mağaza, haberler, duraklatma: her düğmeye bas, geri dön. Türkçe ve İngilizce; 16:9, 20:9 ve 4:3. Yakala: açılıp kapanmayan panel, ekran dışına taşan ya da üst üste binen düğme, ham çeviri anahtarı, kesilen yazı.
- Kayıt: ilerle, kaydet, sahneyi yeniden yükle; para, envanter, görev, araç, ev ve çiftlik aynı kalmalı. Bot normalde `SaveManager.SuppressPersistence = true` ile kaydı kapatır. Bu parçada yalnızca `Application.companyName == "GridroamBotTest"` ise aç, değilse testi durdur.
- Gece, gündüz ve yağmurda en az birer kısa tur at.

### 3.7 Rapor

`Logs/Omni/report.md` ve `Logs/Omni/findings.json`. Her bulguda: kararlı `id`, önem (P0 çökme/ilerleme kilidi, P1 oynanış bozuk, P2 görsel/küçük), konum, bağlam, beklenen, olan, ekran görüntüsü, tekrar komutu (`-botOnly <id>`). Aynı kök nedenli bulguları tek kayıtta topla. Raporun başında kapsama tablosu olsun: hücre, yol, etkileşim, görev, etkinlik için toplam / denenen / geçen / atlanan ve atlanma nedeni.

---

## 4. Çalışma sırası

1. `git log -5` ve `git status` bak, dalı aç, Bölüm 2'deki dosyaları oku, kopyayı kur.
2. Hiçbir şeyi değiştirmeden başlangıç ölçümü al: EditMode testleri + hazır `missions`, `city`, `unseen`, `solid`, `clash`, `prompts`, `dive`, `homes`, `west`, `crash`, `abuse`. Sonuçları `Logs/Omni/baseline.md` dosyasına yaz.
3. `omni` parçalarını tek tek yaz. Her parçayı önce küçük bir kutuda (`-botBox`) dene. **Botun hata yakalayabildiğini kanıtla:** kopyada geçici bir hata yarat (bir zemini kapat, bir kapıyı boz), botun bulduğunu gör, geri al.
4. Bütün parçaları tam haritada koş.
5. Bulguları P0 → P1 → P2 sırasıyla düzelt. Her biri için:
   - `-botOnly` ile tekrar üret. Üretemiyorsan oyun hatası mı bot hatası mı olduğunu kanıtla.
   - Belirtiyi değil kök nedeni düzelt. Aynı neden başka yerde de varsa hepsini düzelt.
   - Ana projede düzelt → eşitle → aynı bulguyu ve o sistemin hazır botunu tekrar koş → EditMode testleri → commit.
   - Mümkünse bir EditMode testi ekle (`Editor/Tests`).
6. Çarpıştırıcı ya da model değiştiyse `unseen` (`-part 0` ve `1`), `solid`, `clash` mutlaka tekrar koşulur.
7. Bütün düzeltmelerden sonra `omni` parçalarının hepsini temiz kayıtla **baştan** koş. Yeni bulgu çıkarsa 5. adıma dön.

Bilmen gerekenler:

- Hareketli yeni modeller `UniversalColliderCoverage.IsMoving` içinde muaf tutulmazsa katı gövde alır (zıpkın bu yüzden çalışmamıştı).
- Çocuklara araba çarpmaz, kenara kaçarlar: bilinçli kural, "düzeltme".
- `marina_cove` için `prompts` botunun "ulaşılamıyor" demesi hata değil; iskele uzaktayken kapalı.
- Merdivenler ve rampa ölçüleri hem Blender betiğinde hem C#'ta tanımlı; birini değiştirirsen diğerini de değiştir.
- `SportLocomotion_MixamoFeet_DoNotSlide` ve `HudOverlapPlayTests.MainMenuOpen_NoGameplayHudGraphicIsVisible` zaman zaman düşebiliyor. Üç kez tek başına koş, sonucu olduğu gibi yaz.

---

## 5. Bitti sayılma şartları

- [ ] Ulaşılabilir hücrelerin %100'üne yürüyerek basıldı. Basılamayan her hücrenin nedeni `coverage.tsv` içinde yazılı.
- [ ] Bütün yollar iki yönde sürüldü.
- [ ] Bütün `InteractableTrigger` örnekleri denendi, ölü etkileşim kalmadı.
- [ ] Katalogdaki bütün görevler zorla geçme ve hedefe ışınlanma olmadan tamamlandı.
- [ ] `ActivityDirectory.All` içindeki her kayıt ödüle kadar oynandı.
- [ ] Oyun kodundan gelen istisna ve hata log'u 0.
- [ ] Açık P0 ve P1 yok. Kalan P2'ler nedeniyle birlikte listelendi.
- [ ] Son tam koşu, son kod değişikliğinden **sonra** yapıldı.
- [ ] EditMode testleri başlangıçtan kötü değil.

Bir şart sağlanamıyorsa bitti deme; hangisinin neden sağlanamadığını yaz.

## 6. Bana vereceğin son özet

Kısa ve Türkçe: kapsama tablosu (başlangıç → son), düzeltilen hatalar (belirti, kök neden, dosya, commit), kalanlar, bana sorulacaklar, denenmeyenler (telefon, gerçek satın alma, çok oyunculu gibi). `coverage.png` dosyasının yolunu ekle.

Oturumun yarıda kalırsa `Logs/Omni/DEVAM.md` dosyasına nerede kaldığını, sıradaki adımı ve açık bulguları yaz. Yeni oturumda önce bu dosyayı oku.

**Şimdi Bölüm 4, adım 1'den başla.**
