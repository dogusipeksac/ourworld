# GRIDROAM — Blender 5.3 + Unity 6 URP Asset Production Pipeline

Sahne profilinden kalibre edilmiş, mobil açık dünya (`Unity 6 URP`, `SRP Batcher`, `ASTC`) odaklı 3B varlık üretim ve çift katmanlı otomatik kalite kontrol (QA) sistemi.

## Dizin Yapısı

- `ART_DIRECTION_STANDARD.md` — 6 sütunlu oynanış kamerası sanat yönetimi standardı ve kategori yayılım sırası.
- `GEMINI.md` — Ajan çalışma sözleşmesi ve güvenlik sınırları.
- `config/pipeline.json` — 4 doğrulanmış GRIDROAM FBX profili (`worldkit`, `fleet`, `standard_urp_static`, `rigged_skeletal`) ve kategori/alt-seviye üçgen, malzeme, draw call, ASTC VRAM bütçeleri.
- `templates/asset_manifest.json` — Varlık üretim takip şablonu.
- `blender/scripts/studio_qa_render.py` — Sahneyi bozmayan (`try/finally`, `_QA_STUDIO_TMP`) gerçek `ORTHO` kil (`view_layer.material_override`) + `58°` FOV oynanış kamerası PBR/telkafes `2×2` pafta üreticisi.
- `blender/scripts/asset_qa.py` — Koleksiyon/nesne kapsamlı (`QA_TARGET_COLLECTION` / `QA_TARGET_OBJECTS`) geometri, dışa dönük normal, UV, vertex AO, pivot, 3-LOD monotonluk ve VRAM denetçisi.
- `blender/scripts/export_fbx.py` — Profil tabanlı, RNA doğrulamalı ve tahribatsız FBX dışa aktarıcı.
- `unity/Editor/AssetImportValidator.cs` (ve `Assets/GRIDROAM/Scripts/Editor/AssetImportValidator.cs`) — Tüm `0 .. subMeshCount - 1` alt-mesh üçgenlerini sayan, SRP Batcher / ASTC VRAM / LODGroup doğrulaması yapan Unity Editor & CLI aracı.
- `skills/` — Ortak standart (`common`) ve 6 uzmanlık becerisi (`environment`, `props`, `vehicles`, `characters`, `animals`, `machinery`).

## CLI Çalıştırma Örnekleri

### 1. Blender Headless Batch Üretim + QA + FBX Dışa Aktarım
```bash
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup --python Tools/BlenderPipeline/blender/tests/verify_pipeline_selfcheck.py
```

### 2. Unity Headless İçe Aktarım Doğrulaması (`~/GridroamArtTest` İzole Klonu Üzerinde)
```bash
/Applications/Unity/Hub/Editor/6000.4.4f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -quit -projectPath ~/GridroamArtTest \
  -executeMethod OurWorld.Editor.Pipeline.AssetImportValidator.RunCli \
  -validatePaths "Assets/GRIDROAM/Resources/WorldKit/Sultanbeyli_Shop58_ArchGate.fbx,Assets/GRIDROAM/Resources/WorldKit/Town_VendingMachine.fbx,Assets/GRIDROAM/Resources/Fleet/Coach_Classic.fbx" \
  -validateOut Art/_WIP/Pilot_Report/unity_import_qa.json
```
