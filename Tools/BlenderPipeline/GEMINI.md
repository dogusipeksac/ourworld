# GRIDROAM — Blender 5.3 + Unity 6 URP Mobile Asset Production Pipeline

Bu dizin (`Tools/BlenderPipeline/`), GRIDROAM açık dünya mobil simülasyonu için sahne profilinden kalibre edilmiş **Blender 5.3 → Unity URP** üretim, görsel standart ve otomatik kalite kontrol (QA) hattıdır.

## Bağlayıcı Kurallar

1. **Önce Sanat Yönetimi Standardı:** Her modelleme işinden önce `Tools/BlenderPipeline/ART_DIRECTION_STANDARD.md` ve `Tools/BlenderPipeline/config/pipeline.json` okunur. Başarı ölçütü yalnızca yakın stüdyo renderı değil, **GRIDROAM'un `58°` FOV üçüncü şahıs oynanış kamerasında** gündüz (`14:00`) ve gece (`22:00`) okunabilirliktir.
2. **Mevcut Sahne ve Eklenti Güvenliği:**
   - Açık kullanıcı Blender sahnesi veya kurulu `blender_mcp.py` eklentisi **değiştirilmez**.
   - Blender MCP (`localhost:9876`) aktifse canlı sahne izolasyonu ile, bağlı değilse `/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup` headless batch modu ile çalışılır.
   - Yeni veya pilot varlıklar önce `Art/_WIP/<Category>/<asset_id>/` ve `Art/_Exports/<Category>/` altında üretilir; ana repodaki canlı oyun varlıkları kullanıcı açıkça onaylamadan üzerine yazılmaz.
3. **4 Doğrulanmış GRIDROAM FBX Profili (`export_presets`):**
   - `worldkit`: Bina, cephe modülü ve sokak eşyaları (`+Y` ön, `+Z` yukarı → `axis_forward='Z'`, `axis_up='Y'`, `bake_space_transform=True`, `WK_Shared.mat`, `UV0` metre, `UV1` yüzey sınıfı, `Col` sRGB + ışın izlemeli AO, 3 LOD).
   - `fleet`: Sürülebilir araç, motosiklet, bisiklet ve gemiler (`u2b(-x,-z,y)`, `<Group>_L<0|1|2>_<Finish>`, `axis_forward='-Z'`, `axis_up='Y'`, `bake_space_transform=False`, `Coachwork.shader` 4D `TEXCOORD0`).
   - `standard_urp_static`: Standart `URP/Lit` veya `PbrMaterialLibrary` statik modeller (`mesh_smooth_type='FACE'`, `use_tspace=True`, malzeme sırasına göre deterministik yüzey dizilimi).
   - `rigged_skeletal`: Karakter (`Humanoid`) ve hayvan (`Generic`) iskeletli modeller (`bake_space_transform=False`, `apply_scale_options='FBX_SCALE_NONE'`, `add_leaf_bones=False`).
4. **Çift Katmanlı Otomatik QA:**
   - **Blender Katmanı:** `studio_qa_render.py` (`ORTHO` + nötr kil `material_override` + `58°` oynanış mesafesi PBR paftası, `try/finally` sahne koruma) ve `asset_qa.py` (`QA_TARGET_COLLECTION` / `QA_TARGET_OBJECTS` kapsamlı geometri, normal yönü, UV, pivot, LOD monotonluğu ve bütçe denetimi).
   - **Unity Katmanı:** `Assets/GRIDROAM/Scripts/Editor/AssetImportValidator.cs` (tüm `0 .. subMeshCount - 1` alt-mesh üçgen toplamı, birim normal kontrolü, SRP Batcher uyumu, paylaşımlı vs yeni ASTC VRAM hesabı, LOD geçiş/draw-call denetimi ve `-executeMethod OurWorld.Editor.Pipeline.AssetImportValidator.RunCli` JSON raporu).
