# GRIDROAM — Gerçekçilik İş Paketleri (Gemini promptları)

Hazırlayan: Claude (plan) · Uygulayan: Gemini / Antigravity `agy` · Tarih: 2026-11-27

## Mevcut durum özeti (inceleme bulguları)

| Alan | Şu an | "Oyuncak" hissinin sebebi |
|---|---|---|
| Gökyüzü | `Skybox/Procedural` (`MAT_Skybox_EveningCoastal`), `venice_sunset_2k.hdr` içe aktarılmış ama gökyüzü olarak kullanılmıyor | Bulutsuz, düz gradyan gök; gündüz/gece arasında sadece exposure değişiyor |
| Post-processing | ACES tonemapping, Bloom, Vignette, ColorAdjustments; SSAO yalnız Medium (PC_Renderer) | Temel iyi; gökyüzü ve malzeme zayıf olduğu için etkisi sınırlı |
| Malzemeler | ambientCG 1K setleri (Asphalt012, Facade005/006/018A, PavingStones070, Concrete034…) — `CreatePbrMaterial` sadece BaseMap + Normal bağlıyor | Roughness/AO/Metalness haritaları **hiç kullanılmıyor** → her yüzey aynı parlaklıkta, plastik görünüyor; zeminde 22×64 tekrar desen belli oluyor |
| Binalar | Blender Python ile kutu + bevel; düz renkli malzemeler; runtime'da `IstanbulThemeOverhaul` sıva dokusu basıyor | Cephe boş: klima, kombi bacası, güneş enerjili su ısıtıcısı, çanak anten, iniş borusu, çamaşır ipi yok — İstanbul mahallesi hissi eksik |
| Yollar | Asphalt012 + şerit çizgileri | Çatlak, yama, rögar, yağ lekesi, ızgara yok → aşırı temiz |
| Ağaçlar | `Tree_PlaneTree.fbx`, `OW_PlaneTree/OW_CypressTree` (Resources), runtime alpha-cutout yükseltme | Kütlesel "top" taç; LOD yok |
| LOD | Projede hiç `LODGroup` yok | Uzak nesneler tam poly, yakın nesneler düşük detay |

## Öncelik ve sıra

1. **P1 — Gerçek gökyüzü (Blender fiziksel gök + bulut panoramaları) ve gün döngüsüne bağlama**
2. **P2 — PBR malzeme tamamlama (roughness/AO/metalness + anti-tiling detay)**
3. **P3 — İstanbul cephe detay kiti (klima, kombi bacası, güneş paneli/tank, anten, iniş borusu) + otomatik giydirme**
4. **P4 — Gerçekçi ağaçlar (yaprak kartları + LOD0/1/2) ve yakın çim**
5. **P5 — Yol yüzeyi detayları (çatlak, yama, rögar, ızgara, leke) — birleştirilmiş decal mesh'leri**

Karakter/NPC ve araç gerçekçiliği bu turun dışında (ayrı iş).

---

## ORTAK KURALLAR (her promptun başına eklenir)

```
ORTAK KURALLAR — GRIDROAM (Unity 6000.4.4f1, URP, iOS/Android mobil):
1. Proje kökü: /Users/dogusipeksac/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM. Unity Editor şu an AÇIK: Unity'yi batchmode dahil ASLA çalıştırma. .unity sahne dosyasını, ProjectSettings/, Packages/, Library/ klasörlerini DEĞİŞTİRME. Yeni paket ekleme. İnternetten dosya İNDİRME; tüm dokular Blender veya C# ile offline üretilecek.
2. DOKUNMA: Assets/GRIDROAM/Scripts/UI/**, MainMenuController*, OurWorldFontUpgrader, MenuCtaShine, OurWorldHudThemeApplier, Assets/GRIDROAM/Resources/UI/**, fontlar, logo. Mevcut runtime sistemlerin (DayNightCycle, UrpRealismLightingOverhaul, IstanbulThemeOverhaul, WorldRealismAtmosphere, NeighborhoodNightLighting, GraphicsProfileManager) davranışını bozma; sadece adımda yazan minimum değişikliği yap.
3. Yeni runtime C# dosyaları: namespace OurWorld.World, `public sealed class`, `public static X Instance`, `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)] ResetStatics()`, `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)] Bootstrap()` içinde `if (FindAnyObjectByType<PlayerModeController>() == null) return;` — WorldRealismAtmosphere.cs ile aynı desen. Update içinde Find/GetComponent/LINQ/new yok, sıfır GC. Ağır kurulumları coroutine ile karelere böl (kare başı ≤ 2 ms hedef).
4. Grafik kademesi: `GraphicsProfileManager.Instance?.CurrentTier` (GraphicsTier.Low / Medium) ve `OnTierChanged` olayı. Low kademede yoğunluk/özellik azaltılır; Instance null ise Medium varsay. DİKKAT: `using UnityEngine.Rendering;` ile `using OurWorld.Core;` birlikteyse GraphicsTier belirsiz olur (CS0104) — dosyaya `using GraphicsTier = OurWorld.Core.GraphicsTier;` ekle.
5. Mobil bütçe: doku en fazla 1024² (gökyüzü 2048×1024), import ayarları ASTC (renk 6x6, normal 5x5), mipmap açık. Yeni draw call toplamı her paket için ≤ 40. Malzemeleri paylaş (sharedMaterial), örnek başına Material kopyalama yok.
6. Blender: `/Applications/Blender.app/Contents/MacOS/Blender -b -P <script.py>` (Blender 5.3.0). Scriptler scripts/blender/ altına, .blend kaynakları scripts/blender/blend_sources/ altına. bpy enum/node adlarını kodda sabitlemeden önce çalışma anında kontrol et (Blender 5 API'si değişmiş olabilir) ve yoksa makul bir yedeğe düş. Blender'ı kendin çalıştıramıyorsan tam komutu raporuna yaz.
7. Doku import ayarlarını .meta dosyasını elle yazarak DEĞİL, Editor altındaki bir `AssetPostprocessor` (OnPreprocessTexture / OnPreprocessModel) ile, sadece ilgili klasör yolları için uygula.
8. İZİNLER (headless; izinsiz bir araç denersen oturum anında biter): İzinli kabuk komutları SADECE: ls, cat, head, tail, grep, rg, find, wc, sips, file, stat, du, diff, sort, uniq, awk, sed, cd, pwd, echo, mkdir, touch, cp, tree, which, git status/diff/log/show ve /Applications/Blender.app/Contents/MacOS/Blender (pipe ve && zincirlerinde her parça bu listede olmalı). İzinli MCP SADECE codebase-memory-mcp. unity, blender, chrome-devtools, firebase, mobile-mcp, context7 MCP'lerini ve başka hiçbir komutu (python3, dotnet, rm, mv, curl, git add/commit…) KULLANMA. Dosya oluşturma/düzenleme için dosya yazma/düzenleme araçlarını kullan. C# derleme kontrolünü Claude yapacak. Blender scriptlerini bpy API'sini hasattr/try ile savunmalı yaz ve Blender'ı çalıştırıp hatayı düzelt.
9. git commit/push YAPMA. Bitince: değişen/eklenen dosya listesi, Blender'ı çalıştırıp çalıştırmadığın, kullanıcının Unity'de yapması gereken adımlar ve bilinen riskleri kısa bir Türkçe raporla yaz.
```

---

## P1 — Gerçek gökyüzü ve gün döngüsü

```
GÖREV P1 — Fiziksel gökyüzü panoramaları + blend skybox + DayNightCycle entegrasyonu

1. scripts/blender/generate_sky_panoramas.py yaz. Cycles, kamera tipi panoramik equirectangular, çözünürlük 2048×1024, 64 sample + denoise, renk yönetimi AgX (yoksa Filmic), 8-bit sRGB PNG çıktı.
   - World shader: Sky Texture (önce 'NISHITA' veya Blender 5'teki çok saçılımlı yeni tip; enum'u node.bl_rna.properties['sky_type'].enum_items'tan oku; yoksa HOSEK_WILKIE). Hava yoğunluğu (air/dust) İstanbul yazına uygun hafif puslu: dust ≈ 1.5–2.0, ozone 1.0.
   - Prosedürel bulut katmanı: yön vektöründen türetilen çok oktavlı Noise Texture (scale 2–4, detail 8+, roughness ~0.6) → ColorRamp ile kümülüs maskesi; maske yükseklikle (z) ufka doğru incelsin (z<0.02'de 0), ufka yakın bulutlar daha yassı görünsün (yön.z'yi 3× ölçekleyerek örnekle). Bulut rengi güneş yönüne göre: güneşe bakan kenarlar sıcak/parlak, gölgeli taraf mavi-gri. Kaplama: Gündüz %35, Şafak %30, Gün batımı %40, Gece %25.
   - Ufkun altı (z<0): siyah olmasın; ufuk rengine göre %60 karartılmış puslu düz ton.
   - 4 preset, hepsinde güneş azimutu görüntünün yatay ortasında (u=0.5) olacak şekilde: Sky_Dawn (güneş yüksekliği 4°), Sky_Day (55°), Sky_Sunset (3°, daha turuncu/pembe), Sky_Night (güneş −18°: koyu lacivert gradyan + Voronoi ile küçük yıldızlar, ufukta çok hafif şehir ışığı turuncu parıltısı, ay yok).
   - Çıktı: Assets/GRIDROAM/Resources/OurWorldSky/Sky_Dawn.png, Sky_Day.png, Sky_Sunset.png, Sky_Night.png. .blend → scripts/blender/blend_sources/sky_panoramas.blend. Ek olarak scripts/blender/sky_panoramas_preview.png (4'ünü 2×2 küçük önizleme) üret.
2. Assets/GRIDROAM/Resources/OurWorldSky/OurWorldSkyboxBlend.shader yaz: Shader adı "OurWorld/Skybox/PanoramicBlend". HLSLPROGRAM, "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl" include. Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }, Cull Off, ZWrite Off.
   - Özellikler: _TexA, _TexB (2D), _Blend (0–1), _Exposure (0–8, varsayılan 1), _Tint (Color, beyaz), _Rotation (derece, 0–360), _HorizonColor (Color), _HorizonStrength (0–1, varsayılan 0).
   - Vertex'te nesne uzayı yönünü Y ekseni etrafında _Rotation kadar döndür. Fragment'te equirect UV: u = 0.5 + atan2(d.x, d.z)/(2π), v = 0.5 + asin(clamp(d.y,-1,1))/π. Dikiş çizgisi olmasın diye SAMPLE_TEXTURE2D_LOD(..., 0) kullan.
   - col = lerp(A, B, _Blend) * _Tint * _Exposure; ufuk karışımı: h = 1 - saturate(abs(d.y)*6); col = lerp(col, _HorizonColor.rgb, h*_HorizonStrength).
3. Editor/OurWorldSkyTexturePostprocessor.cs (AssetPostprocessor): yol "Assets/GRIDROAM/Resources/OurWorldSky/" ile başlayan dokular için: Default tip, sRGB açık, wrapModeU Repeat / wrapModeV Clamp, mipmap KAPALI, maxTextureSize 2048, filter Bilinear, iOS/Android override ASTC 6x6.
4. DayNightCycle.cs'de MİNİMUM değişiklik:
   a. _runtimeSkybox oluşturulan yerde (satır ~136): Resources.Load<Shader>("OurWorldSky/OurWorldSkyboxBlend") ve 4 doku yüklenebiliyorsa _runtimeSkybox = new Material(thatShader) ile oluştur, aksi halde mevcut kopyalama davranışı aynen kalsın (yedek).
   b. Mevcut _Exposure ataması (satır ~484) korunacak; shader _Exposure taşıdığı için çalışmaya devam eder. Gerekirse panorama için exposure çarpanı ekle (gündüz ~1.0, gece ~0.9) — mevcut sample.SkyExposure değerlerini hesaba katarak gece gökyüzünün simsiyah olmamasını sağla.
   c. Aynı ≤10 Hz aydınlatma güncellemesinde yeni private UpdatePanoramicSky() çağır: güneş yüksekliğini (sun light'ın -forward.y'sinden asin ile derece) hesapla. e < −8 → A=B=Night; −8..+2 → Night ↔ (saat < 12 ? Dawn : Sunset); +2..+14 → (Dawn|Sunset) ↔ Day; > 14 → Day. _Blend için SmoothStep. Doku/blend değeri sadece değiştiğinde (|Δ| > 0.002) Set et.
   d. _Rotation = güneş ışığının yaw açısı (Quaternion→euler.y) − 180 + sabit ofset (ofseti [SerializeField] float panoramaYawOffset = 0 olarak aç) → panoramadaki güneş, sahnedeki güneşle aynı yöne baksın.
   e. Yağmur/sis: mevcut kodda yağmur çarpanı (rainMistMul) veya NeighborhoodWeatherSystem yağış durumu nerede okunuyorsa aynı değeri kullanarak _Tint'i griye (0.62, 0.66, 0.72) doğru lerp et ve _HorizonColor = RenderSettings.fogColor, _HorizonStrength = 0.25 + yağmur*0.5.
   f. DynamicGI.UpdateEnvironment'ı her karede ÇAĞIRMA; yalnızca faz (Night/Dawn/Day/Sunset) değiştiğinde en fazla bir kez.
5. Bu paket DIŞINDA hiçbir runtime dosyayı değiştirme. MAT_Skybox_EveningCoastal asset'ine ve OurWorldPrototypeSetup'a dokunma.
DOĞRULAMA: Blender'ı çalıştır, 4 PNG + önizleme oluştuğunu ve her birinin 2048×1024 olduğunu `sips -g pixelWidth -g pixelHeight` ile göster. Önizlemede gece gökyüzü simsiyah olmamalı, gündüz bulutlar seçilmeli.
```

---

## P2 — PBR malzeme tamamlama

```
GÖREV P2 — Roughness/AO/Metalness haritalarını bağla + zemin anti-tiling detayı

Bağlam: Assets/GRIDROAM/Art/Textures/<Set>/<Set>_1K-JPG_{Color,NormalGL,Roughness,AmbientOcclusion,Metalness}.jpg (ambientCG). Assets/GRIDROAM/Scripts/Editor/OurWorldPrototypeSetup.cs içindeki CreatePbrMaterial(...) şu an sadece BaseMap+Normal bağlıyor; Art/Materials/*.mat dosyaları bu yolla üretilmiş. URP Lit metallic haritası: R = metallic, A = smoothness.

1. Assets/GRIDROAM/Scripts/Editor/OurWorldPbrMaterialUpgrader.cs (static class, namespace OurWorld.EditorTools veya mevcut editor namespace'i) yaz:
   a. public static Texture2D EnsureMetalSmoothMap(string setName): Art/Textures/<Set>/ içinde Roughness varsa <Set>_MetalSmooth.png üret (roughness çözünürlüğünde, RGBA32, linear): R = Metalness (yoksa 0), G = 0, B = 0, A = 1 − roughness. Kaynak dokuları okumak için importer'ı değiştirme: RenderTexture'a Graphics.Blit (linear RT, sRGB okuma hatasına dikkat) + ReadPixels kullan. Dosya zaten varsa ve kaynaklardan yeniyse yeniden üretme. AssetDatabase.ImportAsset sonrası importer: sRGB false, mipmap açık.
   b. public static void ApplyPbrMaps(Material mat, string setName): 
      - _BumpMap boşsa NormalGL'i ata, _NORMALMAP keyword'ü aç.
      - _MetallicGlossMap = MetalSmooth, _METALLICSPECGLOSSMAP keyword'ü aç, _Smoothness = 1.0 (URP'de harita varken çarpan), _SmoothnessTextureChannel = 0 (metallic alpha).
      - AO varsa _OcclusionMap = AO, _OcclusionStrength = 0.85, _OCCLUSIONMAP keyword'ü aç.
      - Değişiklikten önceki _Smoothness değerini Console'a yaz (raporlamak için), EditorUtility.SetDirty.
   c. Anti-tiling makro varyasyon: Art/Textures/Detail/Detail_MacroVariation.png üret — 512×512, tileable (periyodik value/gradient noise, 4 oktav, en büyük oktav 2 periyot), gri tonlu, ortalama tam 128 (nötr), kontrast ±22% (min ~100, max ~156), sRGB açık. public static void ApplyMacroVariation(Material mat, float macroTilingDivisor = 7f): _DetailAlbedoMap = bu doku, _DetailAlbedoMapScale = 1, _DetailAlbedoMap_ST tiling = ana _BaseMap tiling / macroTilingDivisor, _DETAIL_MULX2 keyword'ü aç. Detail normal kullanma.
   d. [MenuItem("OurWorld/Realism/Upgrade PBR Materials")] UpgradeAll(): Assets/GRIDROAM/Art/Materials altındaki tüm .mat'lerden shader'ı "Universal Render Pipeline/Lit" olanları dolaş; _BaseMap dokusunun klasörü Art/Textures/<Set>/ ise ApplyPbrMaps(mat, Set). Adı MAT_Road_*, MAT_Ground_*, MAT_Sidewalk_*, MAT_Town_Paving*, MAT_Harbor_Dock* olan ya da seti Grass001/Ground037 olanlara ApplyMacroVariation uygula. Sonunda AssetDatabase.SaveAssets ve "N malzeme güncellendi, M makro varyasyon" özetini logla. Diğer klasörlerdeki (Models/*/textures, Resources/**) malzemelere DOKUNMA.
2. Editor/OurWorldPbrTexturePostprocessor.cs (AssetPostprocessor, yalnız "Assets/GRIDROAM/Art/Textures/" altı): *_NormalGL* → NormalMap tipi; *_Roughness*, *_AmbientOcclusion*, *_Metalness*, *_MetalSmooth* → sRGB false; Asphalt012, PavingStones070, Concrete034, Ground037, Grass001 klasörleri için anisoLevel 4; hepsi maxTextureSize 1024, mipmap açık, iOS/Android override ASTC (renk/mask 6x6, normal 5x5). Weathering/ ve RealismPBR/ klasörlerindeki mevcut ayarları değiştirme.
3. OurWorldPrototypeSetup.cs'deki CreatePbrMaterial(...) fonksiyonunun SONUNA (mevcut satırları silmeden) OurWorldPbrMaterialUpgrader.ApplyPbrMaps(mat, setName) çağrısı ekle; sahne yeniden üretildiğinde de haritalar bağlansın. Parametre adı farklıysa uyarla. Başka hiçbir yeri değiştirme.
4. Runtime kontrolü (değişiklik değil, sadece oku ve raporla): IstanbulThemeOverhaul.cs ve UrpRealismLightingOverhaul.cs runtime'da bu malzemeleri klonlayıp _MetallicGlossMap/_OcclusionMap/_DetailAlbedoMap'i siliyor veya _Smoothness'ı sabit değere eziyor mu? Eziyorsa: sadece ilgili satırda, malzemede _MetallicGlossMap varsa _Smoothness'ı ezmeyecek tek bir koşul ekle (ıslak yol parlaklığı için WetSmoothness mantığı çalışmaya devam etsin: harita varken wet → _Smoothness çarpanını 1'den 1.25'e çıkar, ıslak koyulaştırma aynen kalsın).
DOĞRULAMA: Kod derlenebilir olmalı (UnityEditor API'leri sadece Editor klasöründe). Kullanıcı Unity'de menüden "OurWorld/Realism/Upgrade PBR Materials" çalıştıracak; raporuna bunu yaz.
```

---

## P3 — İstanbul cephe detay kiti + otomatik giydirme

```
GÖREV P3 — Mahalle cephe detayları (Blender kit + runtime yerleştirici)

1. scripts/blender/generate_facade_detail_kit.py yaz. Tüm parçalar TEK malzeme + TEK palet atlası kullanacak (birleştirilebilsin diye):
   - Palet atlası: 256×256, 4×4 = 16 renk kutucuğu, her kutucukta hafif gürültü ve kenara doğru %8 kir koyulaşması. Kutucuklar: kirli beyaz plastik, krem plastik, galvaniz gri metal, paslı metal, koyu kauçuk/siyah, cam tüp koyu lacivert (güneş kolektörü), alüminyum, beyaz boyalı sac, PVC gri boru, turuncu-kahve pas, bakır, koyu kahve ahşap, mavi çamaşır, kırmızı çamaşır, beyaz çamaşır, beton gri. Ayrıca aynı düzende MetalSmooth atlası (R=metallic, A=smoothness: plastik 0/0.35, metal 0.9/0.55, pas 0.3/0.15, cam 0/0.85 …).
   - Her yüzün UV'si kendi kutucuğunun ortasındaki küçük bir alana (kutucuğun ortadaki %60'ı) haritalansın; mipmap taşması olmasın.
   - Parçalar (gerçek ölçüler, metre; poly bütçesi üçgen olarak):
     a. FK_SplitAC: klima dış ünitesi 0.80×0.55×0.28, ön yüzde yuvarlak fan ızgarası (halka geometri), duvar konsolu iki L demir, yoğuşma borusu. ≤ 350.
     b. FK_SolarHeater: çatı tipi güneş enerjili su ısıtıcısı: 2 eğimli kolektör paneli 1.0×1.9 (45° eğim), üstte yatay silindir depo Ø0.5×1.9 (16 segment), alüminyum çerçeve ayaklar. ≤ 900.
     c. FK_Dish: çanak anten Ø0.6, LNB kolu, duvar ayağı. ≤ 260.
     d. FK_TvAntenna: çatı direği 2.2 m + 2 yagi çubuğu. ≤ 160.
     e. FK_BoilerFlue: kombi bacası — duvardan 0.35 m çıkan Ø0.1 boru + uç başlığı. ≤ 120.
     f. FK_Downpipe: 3.0 m düşey iniş borusu Ø0.09 + 2 kelepçe (yukarı istiflenebilir, pivot altta). ≤ 70.
     g. FK_LaundryLine: pencere altı çamaşır askısı 1.2 m, 2 demir kol + 3 ip + 4 asılı kumaş (düz quad, iki yüzlü üçgen). ≤ 220.
     h. FK_WindowGrille: zemin kat pencere demir korkuluğu 1.1×1.3, 6 düşey çubuk. ≤ 200.
     i. FK_WaterTank: çatı su deposu (silindir Ø0.9×1.2, 12 segment, beyaz plastik). ≤ 200.
   - Pivot: duvar parçalarında (a,c,e,f,g,h) pivot duvara değen yüzün ortası, yerel +Z duvardan DIŞARI bakar (Unity'de). Çatı parçalarında (b,d,i) pivot tabanın ortası.
   - Mevcut scriptlerdeki FBX export ayarlarını (ör. generate_hamidiye_8_avenues.py export_fbx) birebir kullan (eksen/ölçek tutarlı olsun). Çıktı: Assets/GRIDROAM/Resources/OurWorldFacadeKit/FK_*.fbx + FK_PaletteAlbedo.png + FK_PaletteMetalSmooth.png. .blend → scripts/blender/blend_sources/facade_detail_kit.blend. Önizleme render: scripts/blender/facade_kit_preview.png (tüm parçalar sıralı, 3/4 açı).
2. Editor/OurWorldFacadeKitPostprocessor.cs (AssetPostprocessor, yalnız "Assets/GRIDROAM/Resources/OurWorldFacadeKit/"): model import → materialImportMode None, isReadable TRUE (runtime CombineMeshes için), generate colliders kapalı, animasyon kapalı, normals Import; dokular → palet albedo sRGB açık, MetalSmooth sRGB kapalı, filter Point değil Bilinear, mipmap açık, max 256.
3. Assets/GRIDROAM/Scripts/World/FacadeDetailDresser.cs (ORTAK KURALLAR §3 deseni):
   a. Start'ta 1 kare bekle (diğer builder'lar bitsin), sonra coroutine ile bina adaylarını topla: FindObjectsByType<MeshRenderer>(Exclude) bir kez. Aday: GameObject veya üst ebeveyn adında (küçük harf) "apt", "apartment", "house", "building", "facade", "block", "konut", "ev_" geçen VE "interior", "mall", "store_", "camii", "mosque", "garage", "roof", "window", "door", "sign", "shop_counter" geçmeyen; bounds yüksekliği ≥ 5 m ve taban kenarlarından biri ≥ 6 m olan. Aynı kök binaya ait birden fazla renderer'ı tek bina say (en üst "Building/Apt" ebeveyni üzerinden grupla).
   b. Her bina için yönlü kutu (OBB): MeshFilter.sharedMesh.bounds'u renderer.localToWorldMatrix ile dönüştür; grup halinde ise birleşik dünyalık bounds + kök transform yönü. Kat sayısı = floor(yükseklik / 3.0).
   c. Duvar yerleştirme: en uzun 2 cephe (+ köşe binalarda 3.) için, her kat (k ≥ 1) ve her 3.2 m'lik "bay" için aday nokta = cephe düzleminin 1.5 m dışından içeri doğru Physics.Raycast (maks 2.5 m, QueryTriggerInteraction.Ignore). Isabet collider'ı o binaya (aynı kök) ait değilse veya |normal.y| > 0.2 ise atla. Olasılıklar (deterministik System.Random, seed = bina adının hash'i): FK_SplitAC %22 (pencere altı yüksekliği: kat tabanı + 0.9 m, yatayda bay ortasından ±0.6), FK_BoilerFlue %14 (kat tabanı + 2.3 m), FK_Dish %6, FK_LaundryLine %5 (yalnız k ≥ 1), FK_WindowGrille %35 (yalnız k = 0, ön cephe). Her binada en az 1 klima olsun. Parça yönü: rotation = LookRotation(isabet normali) (yerel +Z dışarı). Duvardan 0.01 m dışarı ofset.
   d. Bina köşeleri: her binanın ön cephesinin 1 köşesine FK_Downpipe yığını (kat sayısı kadar, üst üste 3 m).
   e. Çatı: bounds üstünden 2 m yukarıdan aşağı ray; isabet normal.y > 0.95 (düz çatı) ise: 2–6 katlı binalarda %60 ihtimalle 1–2 FK_SolarHeater (güneye, yani dünya −Z'ye değil; sahnedeki directional light'ın yatay yönünün tersine bakacak şekilde yönlendir), %50 FK_TvAntenna, %25 FK_WaterTank. Çatı kenarından ≥ 1 m içeride olsun. Düz değilse (eğimli kiremit) sadece %40 FK_TvAntenna, ray isabet noktasına normal'e hizalı değil dik koy.
   f. Çakışma: aynı binada yerleştirilen parçalar arasında min mesafe 0.9 m (basit liste kontrolü).
   g. Render: parçaları GameObject olarak üretme. 64×64 m hücrelere göre CombineInstance listesi biriktir; her hücre için TEK Mesh (IndexFormat.UInt32 gerekirse) + TEK paylaşılan Material (URP Lit, _BaseMap = palet albedo, _MetallicGlossMap = palet MetalSmooth, _METALLICSPECGLOSSMAP, _Smoothness 1, GPU instancing kapalı, SRP Batcher uyumlu) ile bir "FacadeKit_Cell_x_z" GameObject'i (MeshFilter+MeshRenderer, staticShadowCaster açık, shadowCastingMode On; Low kademede Off). Collider ekleme.
   h. Görünürlük: 4 Hz'de kamera mesafesi kontrolü — hücre merkezi kameradan > 140 m ise renderer.enabled = false (Low: > 90 m).
   i. Bütçe: toplam parça ≤ 900 (Low kademede ≤ 450 — olasılıkları 0.5 ile çarp), toplam hücre mesh'i ≤ 40. Kurulum kare başı en fazla 60 raycast. Bittiğinde Debug.Log ile "FacadeDetailDresser: B bina, P parça, C hücre, ms" yaz.
   j. OnTierChanged'de sadece gölge ve mesafe eşiğini güncelle (yeniden üretme).
4. Hiçbir mevcut dosyayı değiştirme (yeni dosyalar yeterli).
DOĞRULAMA: Blender'ı çalıştır, 9 FBX + 2 PNG + önizleme oluşsun; scriptte her parçanın üçgen sayısını yazdır ve bütçeyi aşan varsa hata ver.
```

---

## P4 — Gerçekçi ağaçlar + LOD + yakın çim

```
GÖREV P4 — Yaprak kartlı ağaçlar (LOD0/1/2) ve oyuncu çevresinde instanced çim

1. scripts/blender/generate_realistic_trees.py yaz. Mevcut dokuları kullan: Assets/GRIDROAM/Resources/OurWorldTheme/Textures/bark_tree_albedo/normal, foliage_plane_*, foliage_cypress_*, foliage_pine_*.
   - Önce bir yaprak kartı atlası üret: Assets/GRIDROAM/Resources/OurWorldTrees/TR_LeafAtlas_Albedo.png (1024², alfa kanallı) ve _Normal.png: 2×2 bölge = çınar yaprak kümesi, selvi pul dalı, fıstık çamı iğne kümesi, kuru/sarımsı çınar kümesi. Kümeleri Blender'da prosedürel yaprak geometrisi (her kümede 20–40 yaprak, hafif renk varyasyonu) ortografik üstten render ederek (transparent film) oluştur; mevcut foliage_* albedosunu yaprak yüzey dokusu olarak kullan.
   - 3 tür, her biri tek FBX içinde Unity'nin otomatik LOD isimlendirmesiyle (<Ad>_LOD0, _LOD1, _LOD2 mesh nesneleri):
     a. TR_Cinar (çınar, 11 m, geniş taç ~9 m): gövde + 3 seviye dal (eğimli, sivrilen silindirler, 8/6/4 segment) + dal uçlarında 380–480 çapraz yaprak kartı (her kart 2 quad çapraz, 0.9–1.4 m). LOD0 ≤ 4500 üçgen, LOD1 ≤ 1400 (dallar 1 seviye, kart sayısı %35 ama kartlar 1.6× büyük), LOD2 ≤ 24 (3 adet dikey çapraz billboard quad, Blender'da LOD0'ın yan render'ından üretilmiş TR_Cinar_Billboard.png kullanır — atlasa ayrı malzeme slotu olarak).
     b. TR_Selvi (selvi, 10 m, ince sütun ~1.6 m çap): gövde + yukarıya doğru sıkışık dal kartları. LOD0 ≤ 2500, LOD1 ≤ 800, LOD2 ≤ 24.
     c. TR_FistikCami (fıstık çamı, 9 m, şemsiye taç): eğik gövde + üstte yatay taç kümeleri. LOD0 ≤ 3500, LOD1 ≤ 1100, LOD2 ≤ 24.
   - Malzeme slotları: "Bark" ve "Leaves" (LOD2: "Billboard"). Yaprak kartlarının vertex normalleri taç merkezinden dışarı doğru küresel olarak hizalansın (yumuşak, hacimli ışık için) ve vertex color R kanalına rüzgar ağırlığı (gövdede 0, dal uçlarında 1) yazılsın.
   - Çıktı: Assets/GRIDROAM/Resources/OurWorldTrees/TR_*.fbx + atlas/billboard PNG'leri. .blend → scripts/blender/blend_sources/realistic_trees.blend. Önizleme: scripts/blender/trees_preview.png.
2. Editor/OurWorldTreeAssetPostprocessor.cs (yalnız "Assets/GRIDROAM/Resources/OurWorldTrees/"): model import'ta LOD ekran oranları LOD0 %35, LOD1 %10, LOD2 %1.5, sonra cull; materialImportMode None; generate colliders kapalı. Dokular: albedo alphaIsTransparency açık, mipmap açık + "mipMapsPreserveCoverage" açık (alfa cutoff 0.5) — uzaktan yaprakların erimesini önler; max 1024 (billboard 512).
3. Assets/GRIDROAM/Scripts/World/RealisticTreeUpgrader.cs (ORTAK KURALLAR §3):
   a. Sahnedeki mevcut ağaç köklerini bir kez bul: adı "OW_PlaneTree", "OW_CypressTree", "OW_AydosPineTree" ile başlayan ya da "BlenderPlaneTreeMesh" adlı çocuk barındıran nesneler (UrpRealismLightingOverhaul'daki "Tree_PlaneTree" arama mantığını oku ve aynı kökleri hedefle).
   b. Her kökte: mevcut MeshRenderer'ları kapat (Collider'lara DOKUNMA), türüne göre TR_Cinar/TR_Selvi/TR_FistikCami prefab'ını (Resources.Load<GameObject>("OurWorldTrees/…")) aynı pozisyon/yaw ile, eski ağacın bounds yüksekliğine göre ölçeklenmiş (0.8–1.25 aralığında sınırlı) ve konuma göre deterministik ±10° yaw + ±8% ölçek varyasyonuyla çocuk olarak instantiate et. LODGroup'u import otomatik oluşturduysa koru; oluşturmadıysa kodla kur (aynı oranlar).
   c. Paylaşılan 2 malzeme (runtime'da bir kez): Bark = URP Lit (bark albedo + normal), Leaves = URP Lit, _AlphaClip 1, _Cutoff 0.5, _Cull 0 (çift yüz), _ALPHATEST_ON, _NORMALMAP; Billboard = URP Lit alpha clip. Hiçbir ağaca örnek başına malzeme kopyası atanmasın.
   d. Rüzgar: WorldRealismAtmosphere'in sway sistemi adlarında "Canopy" geçen MeshRenderer çocuklarını salladığı için yaprak LOD nesnelerinin adını "<Tür>_Canopy_LODn" yap; ancak gövde+yaprak aynı mesh'teyse sallanmayacak — bu yüzden FBX'te Leaves ayrı nesne olsun (Bark_LODn ve Canopy_LODn ayrı mesh, aynı LOD seviyesinde ikisi birlikte). Sway sistemine ağaçların kaydı Bootstrap sırasından önce/sonra olabileceği için gerekirse WorldRealismAtmosphere'de public bir RegisterSway(Transform) yöntemi varsa onu çağır; yoksa WorldRealismAtmosphere'e SADECE böyle bir public yöntem ekle (mevcut kaydı kullanan, 5–10 satır).
   e. Low kademede: LODGroup.ForceLOD yerine QualitySettings'e dokunmadan, LOD1'den başlat (LODGroup.ForceLOD(1) yerine LOD0 renderer'larını kapatmak yeterli) ve gölgeyi sadece Bark'ta bırak.
4. Assets/GRIDROAM/Scripts/World/NearGrassRenderer.cs (sadece Medium kademede aktif):
   a. Blender scriptine ek: TR_GrassClump.fbx (çapraz 3 quad, 0.35–0.5 m, ≤ 12 üçgen, vertex color R = rüzgar ağırlığı üstte 1) ve TR_GrassAtlas.png (512², alfa, 4 çim tutamı varyasyonu). Aynı klasöre.
   b. Oyuncu etrafında 36 m yarıçap, 3 m ızgarada hücreler; her hücre için bir kez (hücre ilk kez menzile girdiğinde) aşağı Physics.Raycast — isabet edilen renderer'ın sharedMaterial adı veya nesne adı "grass", "meadow", "lawn", "park", "pasture" içeriyorsa hücreye 6–10 çim örneği (deterministik jitter, rastgele yaw, 0.8–1.3 ölçek). Hücre matrisleri sözlükte cache'lenir; menzil dışına çıkanlar düşer.
   c. Çizim: Graphics.RenderMeshInstanced (RenderParams, shadowCastingMode Off, receiveShadows true), tek malzeme (URP Lit alpha clip, çift yüz, enableInstancing = true), örnek sayısı ≤ 3500, Matrix4x4[] havuzu önceden ayrılmış — sıfır GC. Kamera mesafesine göre 28 m sonrası örnekleri %50 seyrelt.
5. Değiştirilebilecek mevcut dosya SADECE: WorldRealismAtmosphere.cs (madde 3d'deki küçük public yöntem, gerekirse). Diğer tüm mevcut dosyalara dokunma.
DOĞRULAMA: Blender'ı çalıştır, her FBX'in LOD üçgen sayılarını yazdır, bütçeyi aşan varsa hata ver. Önizleme PNG'de 3 tür yan yana görünsün.
```

---

## P5 — Yol yüzeyi detayları

```
GÖREV P5 — Asfalt çatlak/yama/rögar/ızgara/leke detayları (birleştirilmiş decal mesh)

1. scripts/blender/generate_street_decal_atlas.py: 2048×2048 RGBA albedo atlası + aynı düzende normal atlası (NormalGL değil Unity için OpenGL +Y: aynı), ızgara 4×4 = 16 kutucuk (her kutucuk 512², kenarda 16 px şeffaf boşluk). Kutucuklar prosedürel (Blender shader → Emit bake veya ortografik render, şeffaf film):
   1–3: asfalt çatlakları (ince dallanan, koyu, alfa kenarı yumuşak) 3 varyasyon; 4–6: asfalt yamaları (biraz daha koyu/yeni asfalt dikdörtgen, düzensiz kenar) 3 varyasyon; 7: dökme demir yuvarlak rögar kapağı (Ø 0.7 m, kabartma desen, normal haritada derinlik, etrafında 5 cm beton halka), 8: kare yağmur suyu ızgarası (paralel çubuklar, aralar siyah), 9–10: yağ/motor lekesi 2 varyasyon (koyu, düşük alfa, hafif parlak), 11: lastik izi kısa parça, 12: bordür dibi kir/toz şeridi (uzun yatay, alt kenar opak üst kenar sıfır), 13: kuru yaprak/çöp dağınıklığı, 14: su birikintisi lekesi (koyulaşma), 15–16: zebra/şerit boyasında aşınma maskesi (beyaz boya kırıntıları).
   Alfa kanalı kutucuk içeriğinin maskesi. Ayrıca her kutucuk için düz renk değil gerçekçi gürültü. Çıktı: Assets/GRIDROAM/Resources/OurWorldStreetDecals/SD_Atlas_Albedo.png, SD_Atlas_Normal.png. .blend → scripts/blender/blend_sources/street_decal_atlas.blend. Önizleme: scripts/blender/street_decals_preview.png.
2. Editor/OurWorldStreetDecalPostprocessor.cs (yalnız o klasör): albedo sRGB + alphaIsTransparency, normal → NormalMap, max 1024 (mobilde yeterli), mipmap açık, ASTC 6x6/5x5.
3. Assets/GRIDROAM/Scripts/World/StreetSurfaceDetailer.cs (ORTAK KURALLAR §3):
   a. Yol adayları: FindObjectsByType<MeshRenderer> bir kez; ad veya sharedMaterial adı (küçük harf) "road", "asphalt", "boulevard", "street", "avenue", "cadde" içeren, bounds.size.y < 1.0 ve yatay alanı ≥ 40 m² olanlar. "marking", "lane", "zebra", "line", "sidewalk", "curb" içerenleri hariç tut (bunlar ayrı).
   b. Her yol için OBB (MeshFilter.sharedMesh.bounds + transform): uzun eksen boyunca her 7 m'de bir aday dilim; her dilimde deterministik (seed = renderer adı hash) seçim: %30 çatlak, %12 yama, %8 yağ lekesi, %4 su birikintisi lekesi, %3 lastik izi; her 28–40 m'de yol orta hattından 1/4 genişlik kaymış bir rögar; yol kenarına yakın (kenardan 0.35 m) her 24 m'de bir ızgara ve bordür dibi kir şeridi (iki kenar). Boyutlar: çatlak 1.2–2.6 m, yama 1.5×1–3×2 m, rögar 0.75 m, ızgara 0.5×0.9 m, leke 0.8–1.6 m, şerit 3×0.35 m. Rastgele yaw (rögar/ızgara hariç: yola hizalı).
   c. Yüzey yüksekliği: her decal merkezi için yukarıdan aşağı Physics.Raycast (yalnız o yolun collider'ına isabet kabul; yoksa bounds.max.y kullan), quad'ı isabet normaline hizala, +0.015 m yukarı kaldır.
   d. Mesh: her decal 1 quad (4 vertex, UV = atlas kutucuğu), 64×64 m hücreye göre birleştir — vertex'leri doğrudan List<Vector3>'lere yaz (CombineMeshes gerekmez), hücre başı tek Mesh. Tek paylaşılan malzeme: URP Lit Transparent (_Surface 1, _Blend 0 alpha, _ZWrite 0, _SURFACE_TYPE_TRANSPARENT, renderQueue 2550 — opaklardan sonra, diğer transparanlardan önce), _BaseMap = atlas, _BumpMap = normal atlas (_NORMALMAP), _Smoothness 0.25, gölge düşürmez (ShadowCastingMode.Off), receiveShadows açık. Z-fighting için malzemede ayrıca "_ZTest LEqual" ve küçük depth offset gerekiyorsa shader değiştirmeden +0.015 m yükseklik yeterli olsun.
   e. Bütçe: toplam decal ≤ 1400 (Low: ≤ 600, olasılıklar 0.45 ile çarpılır), hücre mesh'i ≤ 30. Kurulum coroutine ile kare başı ≤ 80 raycast. 4 Hz mesafe kontrolü: hücre kameradan > 110 m ise kapat (Low: 70 m).
   f. Islak yol: UrpRealismLightingOverhaul yağmurda asfalt parlaklığını artırıyorsa, bu malzemeyi de aynı ıslaklık değeriyle (public bir değer varsa onu oku; yoksa NeighborhoodWeatherSystem'den yağış oranını oku) _Smoothness 0.25 → 0.6 arası güncelle, sadece değer değiştiğinde.
   g. Bittiğinde "StreetSurfaceDetailer: R yol, D decal, C hücre, ms" logla.
4. Mevcut hiçbir dosyayı değiştirme.
DOĞRULAMA: Blender'ı çalıştır, atlas 2048² ve önizleme oluşsun.
```

---

## Kullanıcının Unity'de yapacağı kontroller (tüm paketler sonrası)

1. Unity'ye dön, derleme bitsin; Console'da hata olmamalı.
2. Menü: **OurWorld → Realism → Upgrade PBR Materials** (P2) bir kez çalıştır, sahneyi kaydet.
3. Play: gündüz / gün batımı / gece (saat atlatarak) gökyüzünü, binalardaki klima/güneş paneli/anteni, ağaçları, yol detaylarını kontrol et; Graphics ayarından Low ↔ Medium geçişini dene.
4. Profiler: Medium'da yeni draw call ≤ ~120, GC alloc/frame ≈ 0 olmalı.
