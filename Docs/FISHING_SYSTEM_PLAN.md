# Balıkçılık Simülasyonu — Analiz ve Uygulama Planı

## 1. Projede bulunanlar

| Alan | Bulgu |
|---|---|
| Motor | Unity 6000.4.4f1, URP 17.4, Input System 1.19, uGUI, C# (tek `Assembly-CSharp`) |
| Oyuncu etkileşimi | `PlayerModeController` + `InteractableTrigger` (`InteractableKind.FishingPier` zaten var); hareket kilidi `SetModalLock` |
| Karakter | `ProceduralHumanoid.SetDualHandAction` (iki el IK), `SetSitting` |
| Su | `WaterZone.TrySampleWater` (gölet, boğaz, koy) ve `IslandDesertedOceanBuilder` (kıyı matematiği, okyanus) |
| Çevre | `DayNightCycle`, `NeighborhoodWeatherSystem`, `IslandLivingSoundscape` (rüzgâr), `FarmRealism.Season`, `SaveData.gameDayCount` |
| Kayıt | `SaveManager` → `JsonUtility` ile tek `SaveData` (partial); bulut yedeği aynı JSON'u taşır |
| Ekonomi | `FishingSimulationEconomy` (zıpkın/dalış, pazar, XP), `FishmongerShopSystem`, `HomeDecorManager` mangalı |
| Eski olta | `LakeFishingController`: tek nokta, süreyle gelen ısırık, soyut "çekme çubuğu". Balık yapay zekâsı yok, oyuncu bırakınca durur. **Yerini yeni modül alır.** |

## 2. Mimari — `Assets/GRIDROAM/Scripts/Fishing/` (`OurWorld.Fishing`)

| Modül | Dosya | Sorumluluk |
|---|---|---|
| Veri | `Resources/Fishing/FishingConfig.json`, `FishingCatalog.cs` | Tür, ekipman, yem, bölge ve ayar değerleri; doğrulama |
| Çevre | `FishingEnvironment.cs` | Sıcaklık, berraklık, akıntı, ay, mevsim, derinlik |
| Ekipman | `FishingGear.cs` | Kuşanılan takımdan türetilen fizik değerleri |
| Balık YZ | `FishAgent.cs`, `FishPopulation.cs` | Bağımsız balıklar: gezinme, yem arama, inceleme, vazgeçme, kaçma, avlanma |
| Fizik | `FishingPhysics.cs` | Atış yörüngesi, Verlet misina, mücadele modeli (N cinsinden) |
| Akış | `FishingSession.cs` | Durum makinesi ve olaylar; oyuncu uzaklaşsa da çalışır |
| Görsel | `FishingRodRig.cs`, `FishVisual.cs`, `FishingPoseDriver.cs`, `FishBody.shader` | Esneyen kamış, prosedürel balıklar, IK animasyonları |
| İlerleme | `FishingProgress.cs`, `SaveData.FishingSim.cs` | Livar, rekor, görev, başarım, dükkân, kayıt |
| Dünya | `FishingSpots.cs`, `FishingSkiff.cs` | Av noktaları, Çamtepe Deresi, deniz sandalı |
| Arayüz | `FishingHud.cs`, `FishingPanel.cs` | Sade av göstergesi; çanta, dükkân, livar, ansiklopedi, görevler |

Mantık katmanı (`Catalog`, `Environment`, `Gear`, `FishAgent`, `Physics`) sahneden bağımsızdır; EditMode testleriyle doğrulanır.

## 3. Mevcut sistemlere dokunuş (küçük kancalar)

- `PlayerModeController.Interactions`, `LakeBoatingManager`, `MainMenuController`, `ScreenTimeTracker`: eski sınıf yerine `FishingSession`.
- `FishmongerShopSystem` ve mangal: yeni livardaki balığı da kabul eder.
- `FishMarketPanelController`: olta/yem/misina/makara düğmeleri yeni dükkâna gider; zıpkın, tüp ve kasa aynen kalır.
- Eski kayıt göçü: olta seviyesi, misina/makara kademesi ve yemler (mağazadan satın alınan sandık dahil) yeni ekipmana çevrilir.

## 4. Aşamalar ve doğrulama

1. Veri + doğrulama testi → 2. Çevre + balık YZ + dağılım testi → 3. Fizik + mücadele testleri → 4. İlerleme + kayıt testi →
5. Oturum + görseller + arayüz → 6. Entegrasyon → 7. Play Mode botu ve ekran görüntüleri.
