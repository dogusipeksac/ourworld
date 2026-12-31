# GÖREV: Emülatörlerde otomatik performans testi + bulunan yavaşlıkları düzeltme

Sen kıdemli bir Unity mobil performans mühendisisin. Proje: GRIDROAM / "Our World", Unity 6000.4.4f1, URP, IL2CPP ARM64, Android ve iOS.
Ana proje: `/Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM`
Paket adı: `com.dogusipeksac.ourworld`

İki işin var:

1. Tek komutla çalışan bir performans testi kur: oyunu derlesin, emülatörlere kursun, içindeki bot sabit bir rotayı oynasın, sonuçları toplayıp rapor çıkarsın.
2. Raporun gösterdiği darboğazları düzelt ve aynı testle iyileştiğini kanıtla.

Döngü: **ölç → en büyük darboğazı bul → tek bir şeyi düzelt → aynı koşulda tekrar ölç → sıradaki.** Benimle Türkçe konuş.

---

## 0. Kesin kurallar

1. **Emülatör telefon değildir.** Emülatör bu Mac'in (Apple M5) işlemcisini ve ekran kartını kullanır. Buradaki FPS'i "telefonda şu kadar FPS" diye yazma. Emülatörün gösterebildikleri: önce/sonra farkı, işlemci yükünün nereye gittiği, bellek kullanımı ve sızıntı, takılmalar, açılış süresi, az bellekte çökme. Gösteremedikleri: gerçek GPU hızı, ısınma, pil. Raporun başına bunu yaz.
2. Unity'yi ana projede batch modda çalıştırma, açık Unity'yi kapatma, `Temp/UnityLockfile` dosyasını silme. Derleme ve test ayrı kopyada: `~/GridroamPerfTest`. Diğer `~/Gridroam*` kopyalarına dokunma.
3. Kodu ana projede değiştir, kopyaya eşitle. Her eşitlemeden sonra kopyada `companyName: GridroamPerfTest` olduğunu denetle; aynı kalırsa editör testleri benim kayıt dosyama yazar.
4. `git switch -c bot/performans` ile başla. Çalışma ağacında başka bir dalın bitmemiş işi varsa dal değiştirme, bana sor. Her kanıtlanmış iyileştirme ayrı küçük commit. **Push, merge, mağaza derlemesi, yükleme yok.** `release/` betiklerini çalıştırma, sürüm numarasına dokunma.
5. `Assets/_Recovery*` bana ait: silme, commit etme. `git add -A` kullanma. `.unity` sahnesini elle düzenleme, sahne üreticisini çalıştırma.
6. **Emülatörü internete kapalı çalıştır** (`adb shell svc wifi disable`, `adb shell svc data disable`), her koşudan önce kapalı olduğunu doğrula. Yoksa test oturumları canlı Firebase/Crashlytics verime karışır.
7. `MyDiary_*`, `Pixel_9a`, `Pixel_Tablet` emülatörlerine ve mevcut iOS simülatörlerine dokunma. Kendininkileri oluştur. adb'de gerçek telefon görürsen ona hiçbir şey kurma, bana sor; bütün adb komutlarında `-s emulator-XXXX` kullan.
8. Yeni sistem imajı ya da araç indirmen gerekirse adını ve boyutunu yazıp önce bana sor.
9. **Sayıyı hileyle düzeltme:** görüntü kalitesini, çözünürlüğü, NPC/trafik sayısını, görüş mesafesini düşürmek ya da ölçülen sahneyi boşaltmak iyileştirme sayılmaz. Bunlardan biri tek çareyse yapma, "Bana sorulacaklar" listesine etkisiyle birlikte yaz.
10. Ölçmediğin şeyi yazma. Sayaç desteklenmiyorsa `0` değil `yok` yaz.

---

## 1. Önce oku

- `Scripts/Core/GraphicsProfileManager.cs`, `HeatPolicy` ve `WORLD_PERFORMANCE_REPORT.md`.
- Hazır editör botları: `Scripts/Editor/GridroamBotPlaytest.PerfAudit.cs` (`perfaudit`), `.GcProfile.cs` (`gcprofile`), `.FrameCap.cs` (`framecap`), `.SoftCull.cs` (`softcull`), `.ArtAudit.cs` (kamera noktaları ve sayaçlar).
- `Scripts/Editor/OurWorldBuildTools.cs` içindeki Android derleme metotları.

**Ölçümü yanıltacak şeyler, bunları bilmeden sayı alma:**

- Oyun zorlanınca kendini kısar: `_dynamicScaleFactor` çözünürlüğü 0,82'ye kadar düşürür, `HeatPolicy` Low'a ve daha düşük FPS sınırına iner. Bu yüzden yavaşlama FPS'te görünmeyebilir.
- Android'de kalite cihaza göre seçilir: 4500 MB ve altı RAM → 45 FPS hedefi; 6400 MB ve altı → Low. Grafik belleği, işlemci frekansı ve GPU adı da etkiler. Emülatörde hangisinin seçildiğini log'dan oku, varsayma.
- `FrameTiming.cpuFrameTime` FPS sınırını bekleme süresini de içerir. Gerçek iş = `max(cpuMainThreadFrameTime − cpuMainThreadPresentWaitTime, cpuRenderThreadFrameTime)`; GPU süresini ayrı yaz. Emülatörde GPU süresi gelmeyebilir.
- Development derlemesi daha yavaştır. Ana sayılar normal derlemeden, neden araştırması Development derlemesinden alınır; ikisi karşılaştırılmaz.

---

## 2. Emülatörler

`avdmanager` ile kurulu `android-36/google_apis_playstore/arm64-v8a` imajından oluştur. `hw.gpu.mode=host`, veri bölümü 12 GB.

| Ad | RAM | Çekirdek | Ekran | Amaç |
|---|---:|---:|---|---|
| `OW_Perf_Low` | 3072 MB | 2 | 720 × 1600 | Zayıf telefon: bellek, çökme, 45 FPS yolu |
| `OW_Perf_Mid` | 6144 MB | 4 | 1080 × 2400 | Low kalite, 60 FPS yolu |
| `OW_Perf_High` | 8192 MB | 6 | 1080 × 2400 | Medium ve üstü kalite |
| `OW_Perf_Tablet` | 4096 MB | 4 | 2560 × 1600 | Büyük ekran |

- Aynı anda **tek** emülatör çalıştır. Koşu sırasında Unity derlemesi ya da başka ağır iş çalışmasın. Mac prizde olsun; her koşunun başında ve sonunda `uptime` yükünü kaydet.
- Koşu başına temiz başlangıç: `emulator -avd <ad> -no-snapshot -no-boot-anim -gpu host`, `sys.boot_completed` 1 olana kadar bekle, sonra 60 saniye dinlendir.
- Eski Android (uygulama Android 8'den itibaren destekliyor) için imaj kurulu değil. İndirmek için bana sor; izin vermezsem "denenmedi" yaz.
- iOS: simülatör performans ölçümü için uygun değil. En sonda, istersem yalnızca açılış ve çökme denemesi yapılır.

---

## 3. Oyunun içinde çalışan ölçüm botu

Editör botları telefonda çalışmaz, bu yüzden oyuna giren küçük bir bot gerekli:

- `Assets/GRIDROAM/Scripts/Perf/PerfRunner.cs` ve gerekirse yanında birkaç dosya. **Tamamı `#if OURWORLD_PERF` içinde.** Tanım yalnızca performans derlemesinde `BuildPlayerOptions.extraScriptingDefines` ile verilir; mağaza derlemesine tek satır girmez. Bunu denetleyen bir EditMode testi ekle.
- `Assets/GRIDROAM/Scripts/Editor/PerfBuildTools.cs`: `BuildPerfApkBatchmode` (normal, IL2CPP ARM64) ve `BuildPerfDevApkBatchmode` (Development + profiler). Mağaza imza anahtarını kullanma, debug imzası yeter. Çıktı kopyadaki `Builds/Android/` altına.
- Parametreler: `adb shell am start -n <paket>/<activity> -e unity "-perf <senaryo> -perfTier Low -perfGovernor off -perfSeed 1"`. `Environment.GetCommandLineArgs()` ile geldiğini doğrula, gelmiyorsa intent değerini `AndroidJavaObject` ile oku. Activity adını tahmin etme, `cmd package resolve-activity` ile bul. Başlatmak için `monkey` kullanma.
- `-perfGovernor off`: dinamik çözünürlük ve `HeatPolicy` kapalı, kalite ve FPS hedefi sabit. `on`: oyuncunun yaşadığı gerçek hâl. İkisi de ölçülür.
- Rastgelelik sabit tohumlu, saat ve hava sabit, haberler/güncelleme/ilk açılış ekranları kapatılmış olsun. Botun kendi ölçüm maliyeti düşük olsun: döngü içinde bellek ayırma, her karede dosyaya yazma yok.
- Oyuncu girdisi `InputHub` üzerinden verilsin (`SetTouchMove`, `SetTouchGas`...). Rota zaman yerine yol noktalarına göre ilerlesin, takılırsa koşu "geçersiz" sayılsın.

### Senaryolar

| Kod | Ne yapar | Süre |
|---|---|---|
| `boot` | Soğuk açılış → menü → dünyada ilk oynanabilir kare | 5 tekrar |
| `idle` | Kalabalık meydanda durmak | 60 sn |
| `walk` | Mahalle, çarşı, AVM içinde koşmak | 120 sn |
| `drive` | Ana yol, köprü, batı yakasına hızlı sürüş (bölge yükleme takılmaları) | 180 sn |
| `views` | `WORLD_PERFORMANCE_REPORT.md` içindeki kamera noktaları; her birinde 5 sn | ~3 dk |
| `night_rain` | Gece + yağmur, aynı kısa rota | 90 sn |
| `sea` | Dalış, tekne | 90 sn |
| `sport` | Futbol ve taktik arena | 2 × 90 sn |
| `police` | Yüksek aranma seviyesinde kovalamaca | 90 sn |
| `ui` | Telefon, harita, mağaza ve menüleri aç/kapat | 60 sn |
| `teleport` | Haritanın uzak uçları arasında 30 kez ışınlan (sızıntı) | ~5 dk |
| `soak` | Karışık oynanış | 45 dk |
| `background` | Oyunu arka plana al, geri dön, 10 kez | - |

### Ölçülecekler

- Kare süresi: ortalama, medyan, p95, p99, en kötü; en yavaş %1 karelerin FPS'i; 50 ms ve 100 ms üstü kare sayısı ve **nerede, ne yaparken** olduğu.
- Ana iş parçacığı, çizim iş parçacığı, varsa GPU süresi; o anki kalite, çözünürlük çarpanı, FPS hedefi, `ThermalLevel`.
- `ProfilerRecorder`: çizim çağrısı, SetPass, üçgen, kullanılan bellek, GC. Her sayaçta `.Valid` denetle; normal derlemede olmayan sayacı Development koşusundan al ve öyle etiketle.
- Dışarıdan: `dumpsys meminfo <paket>` (toplam PSS) 5 saniyede bir, `logcat` (çökme, ANR, `lowmemorykiller`, Unity hataları), açılış için `am start -W`.
- Sayım: etkin NPC, araç, ses kaynağı, parçacık, renderer.
- APK boyutu ve en büyük 30 varlık.

Kare verisini bellekte tut, koşu bitince uygulamanın dış dosya klasörüne JSON/CSV yaz ve `[PERF] DONE <dosya>` log'la; betik bunu görünce `adb pull` yapsın.

---

## 4. Tek komut

`scripts/perf/run_perf.sh` (yardımcıları `scripts/perf/` altında):

```bash
scripts/perf/run_perf.sh --avd all --scenario all --repeat 3 --label baseline
scripts/perf/run_perf.sh --avd OW_Perf_Low --scenario drive --repeat 5 --label fix_01
scripts/perf/compare.py baseline fix_01
```

- Sırayla: kopyayı eşitle, `companyName` denetle, gerekiyorsa derle, emülatörü aç, interneti kapat, kur, koş, sonuçları çek, emülatörü kapat. Yarıda kesilirse açtığı emülatörü kapatsın (yalnızca kendi açtığını).
- adb: `~/Library/Android/sdk/platform-tools/adb`, emülatör: `~/Library/Android/sdk/emulator/emulator`. macOS'ta `timeout` yok; süre sınırını kendin koy.
- Çıktı ana projede `Logs/Perf/<etiket>/`: ham veri + `report.md` + grafikler (kare süresi, bellek).
- Her sonuç dosyasında: commit, derleme türü, emülatör, kalite, çözünürlük, kısma açık/kapalı, tekrar no, Mac yükü.
- Tekrarların medyanını ve yayılımını yaz. **Ölçüm gürültüsünü bul:** aynı derlemeyi iki kez koştur; aradaki fark gürültüdür. Bundan küçük değişime "iyileşti" ya da "kötüleşti" deme.

---

## 5. Hedefler

Bunlar emülatör için geçme sınırıdır, telefon garantisi değildir:

- Kısma kapalıyken her senaryoda işlemci işi p95 ≤ 16,6 ms (`OW_Perf_Low` için ≤ 22,2 ms).
- Isınma dışındaki oynanışta 100 ms üstü takılma 0; 50 ms üstü takılma dakikada en fazla 1.
- Boşta dururken kare başına GC ayırma sıfıra yakın. Eski editör ölçümü 56,5 KB; kaynakları `gcprofile` ile bul.
- `teleport` ve `soak`: ilk 5 dakikadan sonra bellek sürekli artmıyor; başlangıç ile bitiş farkı en fazla %5.
- `OW_Perf_Low` üzerinde bütün senaryolar çökme, ANR ve bellek yüzünden kapanma olmadan bitiyor.
- Mağaza paketi en fazla 181.969.779 bayt olabilir (1.3.7'nin %10 fazlası). Son AAB (1.7.0) 180.679.255 bayt, yani sınıra çok az kaldı: paketi büyüten çözüm seçme.

Bir hedef emülatör yüzünden anlamsız çıkarsa kanıtıyla yaz ve önce/sonra farkını kullan; hedefi kendi kendine gevşetme.

---

## 6. Çalışma sırası

1. Dosyaları oku, dalı aç, kopyayı ve emülatörleri kur.
2. `PerfRunner` ve betiği yaz. Önce `OW_Perf_Mid` + `idle` ile uçtan uca çalıştır.
3. **Testin yavaşlığı yakaladığını kanıtla:** kopyada bilerek her kareye 8 ms iş ve küçük bir bellek sızıntısı ekle, raporun ikisini de gösterdiğini gör, geri al.
4. Hiçbir şeyi düzeltmeden `baseline` al: bütün emülatörler, bütün senaryolar.
5. Development derlemesi ve Unity Profiler ile en pahalı 10 işi bul. Tahminle düzeltme yapma; her düzeltmenin önünde profil kanıtı olsun.
6. Kazancı en büyük olandan başla. Bir seferde **tek** değişiklik. Sık çıkan nedenler: her karede `FindObjectsByType`/`GetComponent`, her karede yazı/dizi/LINQ üretme, uzaktaki NPC ve araçların tam hızda güncellenmesi, tek karede çok nesne kurma (dilimlere böl ya da havuzla), oyun sırasında ilk kez derlenen gölgelendirici, UI'nin her karede yeniden çizilmesi, gereksiz gölge düşüren küçük nesneler, serbest bırakılmayan malzeme/doku/mesh.
7. Her düzeltmeden sonra: aynı senaryo en az 5 tekrar → `compare.py` → diğer senaryolarda kötüleşme yok → EditMode testleri → ilgili oyun botu → görsel değiştiyse önce/sonra ekran görüntüsü → commit. İşe yaramayan değişikliği geri al.
8. Çizim, görünürlük ya da çarpıştırıcı değiştiyse `softcull`, `unseen`, `solid` botlarını da koş.
9. Sonunda bütün matrisi **son kodla baştan** koş (`final`) ve `baseline` ile karşılaştır.

---

## 7. Bitti sayılma şartları

- [ ] `run_perf.sh` tek komutla baştan sona çalışıyor.
- [ ] Bütün emülatör × senaryo birleşimleri `baseline` ve `final` için ölçüldü; ölçülemeyenin nedeni yazılı.
- [ ] Bölüm 5 hedefleri tuttu ya da tutmayanlar kanıt ve nedeniyle listelendi.
- [ ] Her iyileştirmenin önce/sonra sayısı var ve fark gürültüden büyük.
- [ ] Hiçbir senaryoda gürültüyü aşan kötüleşme yok; görüntü kalitesi düşürülmedi.
- [ ] EditMode testleri başlangıçtan kötü değil.
- [ ] `OURWORLD_PERF` kodu mağaza derlemesine girmiyor.
- [ ] Yalnızca kendi açtığın emülatörler kapatıldı.

## 8. Bana vereceğin son özet

Kısa ve Türkçe: emülatör × senaryo tablosu (önce → sonra), bulunan darboğazlar ve düzeltmeler (neden, dosya, kazanç, commit), kalanlar, bana sorulacaklar, **gerçek telefonda mutlaka bakılması gerekenler**. `Logs/Perf/final/report.md` yolunu ekle.

Oturumun yarıda kalırsa `Logs/Perf/DEVAM.md` dosyasına nerede kaldığını ve sıradaki adımı yaz. Yeni oturumda önce onu oku.

**Şimdi Bölüm 6, adım 1'den başla.**
