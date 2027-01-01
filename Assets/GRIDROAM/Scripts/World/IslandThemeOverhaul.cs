using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Transforms the flat prototype surfaces into a tactile, warm, lived-in
    /// Istanbul · Sultanbeyli · Hamidiye Mahallesi visual theme at runtime (zero scene rebuild required):
    /// 1. Upgrades flat scene materials with commercial-safe Poly Haven CC0 PBR Albedo + Normal Maps
    ///    (grass meadow, warm Istanbul stucco plaster, kilit parke cobblestones, asphalt, sand, terracotta roof tiles, oak planks)
    ///    using a compact shared material cache to preserve SRP Batcher & iOS 60 FPS performance.
    /// 2. Populates iconic Istanbul streetscape hero props crafted in Blender 5.3.0 & Poly Haven CC0:
    ///    interactive Simit Carts, Turkish Tea Garden tables (sittable + hot tea!), carved Mahalle Cesmesi fountains,
    ///    multi-branch Cinar (Plane) & Selvi (Cypress) trees, travertine tulip planters, striped shop awnings,
    ///    park benches, and dusk-glowing catenary cafe festoon string lights.
    /// 3. Applies subtle, sunlit Mediterranean atmospheric horizon depth synced smoothly to DayNightCycle.
    /// </summary>
    public sealed class IslandThemeOverhaul : MonoBehaviour
    {
        public static IslandThemeOverhaul Instance { get; private set; }

        private const string TexRoot = "OurWorldTheme/Textures/";
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private enum SurfaceClass
        {
            None,
            Grass,
            Plaster,
            Cobblestone,
            SidewalkKilit,
            Asphalt,
            Sand,
            RoofTiles,
            WoodPlanks
        }

        private struct PbrTexSet
        {
            public Texture2D Albedo;
            public Texture2D Normal;
        }

        private struct WettableMatEntry
        {
            public Material Mat;
            public Color DryColor;
            public float DrySmoothness;
            public float WetSmoothness;
            public float WetDarkenMul;
        }

        private struct RainPuddleSpot
        {
            public Vector3 Center;
            public float Radius;
            public GameObject Go;
        }

        private readonly Dictionary<SurfaceClass, PbrTexSet> _textures = new Dictionary<SurfaceClass, PbrTexSet>(8);
        private readonly Dictionary<string, Material> _upgradedMatCache = new Dictionary<string, Material>(64);
        private readonly List<Material> _ownedMaterials = new List<Material>(64);
        private readonly List<WettableMatEntry> _wettableMats = new List<WettableMatEntry>(32);
        private readonly List<RainPuddleSpot> _rainPuddles = new List<RainPuddleSpot>(18);
        private Material _puddleMat;
        private Texture2D _puddleTex;
        private float _appliedWetness = -1f;
        private bool _puddlesVisible;
        private readonly List<Transform> _fountainStreams = new List<Transform>(4);
        private readonly List<Renderer> _festoonBulbs = new List<Renderer>(64);
        private Material _festoonLitMat;
        private Material _festoonDayMat;
        private Material _wireMat;
        private Material _fountainWaterMat;
        private bool _subscribed;
        private bool _festoonsCurrentlyLit;
        private float _lastPurchaseTime = -9f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_IstanbulThemeOverhaul");
            go.AddComponent<IslandThemeOverhaul>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private IEnumerator Start()
        {
            // Wait 1 frame so WorldExpansionAndFarmBuilder & NeighborhoodSports finish creating runtime meshes
            yield return null;

            LoadPolyHavenTextures();
            UpgradeWorldSurfaceMaterials();
            RegisterHamidiyeNetworkWettableMaterials();
            BuildIstanbulStreetscapeHeroProps();
            ApplyShop58AndStreetAtmPolish();
            BuildRainPuddles();
            ConfigureAtmosphericDepth();

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleThemePropInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleThemePropInteracted;
            }
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            if (_puddleTex != null) Destroy(_puddleTex);
            _ownedMaterials.Clear();
            _wettableMats.Clear();
            _rainPuddles.Clear();
            _upgradedMatCache.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // Shimmering animated water streams on the Istanbul Mahalle Fountains
            if (_fountainStreams.Count > 0)
            {
                float t = Time.time;
                for (int i = 0; i < _fountainStreams.Count; i++)
                {
                    Transform st = _fountainStreams[i];
                    if (st == null) continue;
                    float pulse = 0.88f + Mathf.Sin(t * 11f + i * 2.1f) * 0.14f;
                    st.localScale = new Vector3(0.022f * pulse, 0.25f, 0.022f * pulse);
                }
            }

            // Sync festoon cafe string lights, rain-wet PBR gloss, puddles & subtle atmospheric depth
            if (Time.frameCount % 12 == 0)
            {
                UpdateAtmosphereAndFestoonLights();
                UpdateRainWetnessAndPuddles();
            }
        }

        // =====================================================================
        // 1. POLY HAVEN CC0 PBR TEXTURE LOADING & SCENE MATERIAL ENRICHMENT
        // =====================================================================
        private void LoadPolyHavenTextures()
        {
            LoadSet(SurfaceClass.Grass, "ph_grass");
            LoadSet(SurfaceClass.Plaster, "ph_plaster");
            LoadSet(SurfaceClass.Cobblestone, "gr_paving");
            LoadSet(SurfaceClass.SidewalkKilit, "hamidiye_kilitparke_red");
            if (!_textures.ContainsKey(SurfaceClass.SidewalkKilit))
            {
                LoadSet(SurfaceClass.SidewalkKilit, "gr_sett");
            }
            // Prefer photo-matched Sultanbeyli Hamidiye sun-baked asphalt so core & outer streets blend seamlessly!
            LoadSet(SurfaceClass.Asphalt, "hamidiye_asphalt");
            if (!_textures.ContainsKey(SurfaceClass.Asphalt))
            {
                LoadSet(SurfaceClass.Asphalt, "ph_asphalt");
            }
            LoadSet(SurfaceClass.Sand, "ph_sand");
            LoadSet(SurfaceClass.RoofTiles, "ph_rooftiles");
            LoadSet(SurfaceClass.WoodPlanks, "ph_woodplanks");
        }

        private void RegisterHamidiyeNetworkWettableMaterials()
        {
            KuzeyyakaStreetNetworkBuilder net = KuzeyyakaStreetNetworkBuilder.Instance;
            if (net == null) return;
            RegisterWettable(net.RoadAsphaltMaterial, 0.86f, 0.70f);
            RegisterWettable(net.RoadSidewalkConcreteMaterial, 0.78f, 0.76f);
            RegisterWettable(net.RoadSidewalkKilitMaterial, 0.82f, 0.74f);
            if (KuzeyyakaMotorsportCircuitsBuilder.Instance != null)
                RegisterWettable(KuzeyyakaMotorsportCircuitsBuilder.Instance.AsphaltMaterial, 0.58f, 0.62f);
        }

        private void RegisterWettable(Material m, float wetSmooth, float wetDarken)
        {
            if (m == null) return;
            Color dryCol = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : (m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white);
            float drySmooth = m.HasProperty(SmoothnessId) ? m.GetFloat(SmoothnessId) : 0.16f;
            _wettableMats.Add(new WettableMatEntry
            {
                Mat = m,
                DryColor = dryCol,
                DrySmoothness = drySmooth,
                WetSmoothness = wetSmooth,
                WetDarkenMul = wetDarken
            });
        }

        private void LoadSet(SurfaceClass sc, string prefix)
        {
            Texture2D alb = Resources.Load<Texture2D>(TexRoot + prefix + "_albedo");
            Texture2D nor = Resources.Load<Texture2D>(TexRoot + prefix + "_normal");
            if (alb != null)
            {
                alb.filterMode = FilterMode.Trilinear;
                if (alb.anisoLevel < 9) alb.anisoLevel = 9;
            }
            if (nor != null)
            {
                nor.filterMode = FilterMode.Trilinear;
                if (nor.anisoLevel < 9) nor.anisoLevel = 9;
                if (nor.mipMapBias < 0.22f) nor.mipMapBias = 0.25f;
            }
            if (alb != null || nor != null)
            {
                _textures[sc] = new PbrTexSet { Albedo = alb, Normal = nor };
            }
        }

        private void UpgradeWorldSurfaceMaterials()
        {
            if (_textures.Count == 0) return;

            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>();
            int upgradedCount = 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || !mr.gameObject.activeInHierarchy) continue;
                if (ShouldSkipRenderer(mr)) continue;

                Material[] mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                Vector3 size = mr.bounds.size;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null || src.shader == null) continue;
                    if (!src.shader.name.Contains("Lit")) continue;

                    // Preserve materials that ALREADY have a custom authored texture
                    Texture existingTex = src.HasProperty(BaseMapId) ? src.GetTexture(BaseMapId) : null;
                    if (existingTex == null && src.HasProperty(MainTexId)) existingTex = src.GetTexture(MainTexId);
                    if (existingTex != null) continue;

                    SurfaceClass cls = ClassifySurface(mr.gameObject.name, src.name, src, size);
                    if (cls == SurfaceClass.None || !_textures.TryGetValue(cls, out PbrTexSet texSet)) continue;

                    Vector2 tiling = ComputeTilingBucket(cls, size);
                    Material enriched = GetOrBuildEnrichedMaterial(src, cls, texSet, tiling);
                    if (enriched != null)
                    {
                        mats[m] = enriched;
                        changed = true;
                        upgradedCount++;
                    }
                }

                if (changed)
                {
                    mr.sharedMaterials = mats;
                }
            }

            Debug.Log($"[Kuzeyyaka IslandThemeOverhaul] Upgraded {upgradedCount} flat scene surfaces using {_upgradedMatCache.Count} cached Poly Haven CC0 PBR materials.");
        }

        private static bool ShouldSkipRenderer(MeshRenderer mr)
        {
            Transform tr = mr.transform;
            string n = tr.name;
            // Skip sports lines/balls/rings, vehicles, characters, custom Blender OurWorldLife prefabs, water, glass
            if (n.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Ball", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Reticle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Ring", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Net", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Sign", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Stripes", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Court", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Pitch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Turf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("ÇamtepeHill", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            // Skip dynamic actors / vehicles / sports arenas / interior zones
            Transform p = tr;
            int depth = 0;
            while (p != null && depth < 5)
            {
                string pn = p.name;
                if (pn.StartsWith("OW_", StringComparison.Ordinal) ||
                    pn.StartsWith("HamChunk_", StringComparison.Ordinal) ||
                    pn.StartsWith("OurWorld_HamidiyeFullStreetNetwork", StringComparison.Ordinal) ||
                    pn.StartsWith("Hamidiye_GoogleMaps_Landmarks", StringComparison.Ordinal) ||
                    pn.IndexOf("Player", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("NPC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Pedestrian", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Vehicle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Football", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Basketball", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Tennis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Interior", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                p = p.parent;
                depth++;
            }
            return false;
        }

        private static SurfaceClass ClassifySurface(string objName, string matName, Material mat, Vector3 size)
        {
            string objLow = objName.ToLowerInvariant();
            string matLow = matName.ToLowerInvariant();
            string combined = objLow + " " + matLow;
            Color col = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : (mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.gray);

            // Never overwrite fabric umbrellas, canopies, awnings, cushions, seats, or vehicles
            if (combined.Contains("umbrella") || combined.Contains("canopy") || combined.Contains("awning") ||
                combined.Contains("fabric") || combined.Contains("cushion") || combined.Contains("lounger") ||
                combined.Contains("chair") || combined.Contains("bench") || combined.Contains("post") ||
                combined.Contains("pole") || combined.Contains("rail") || combined.Contains("frame"))
            {
                return SurfaceClass.None;
            }

            // Volleyball beach sand & lake sandy shore
            if (combined.Contains("sand") || combined.Contains("beach") || combined.Contains("volleysand") || combined.Contains("lakeshore"))
            {
                return SurfaceClass.Sand;
            }

            // Grass, meadows, hills, park lawns
            if (combined.Contains("grass") || combined.Contains("meadow") || combined.Contains("lawn") ||
                combined.Contains("valleyground") || combined.Contains("aydoshill") || combined.Contains("pasture"))
            {
                return SurfaceClass.Grass;
            }

            // Asphalt roadways
            if (combined.Contains("asphalt") || combined.Contains("road") || combined.Contains("boulevard") || combined.Contains("street"))
            {
                return SurfaceClass.Asphalt;
            }

            // Street sidewalks & Turkish kilit parke walkways use photo-matched red-grey Kilit Taşı
            if (combined.Contains("parke") || combined.Contains("sidewalk") || combined.Contains("kilit"))
            {
                return SurfaceClass.SidewalkKilit;
            }

            // Stone plazas, promenades & historic stone fortresses keep classic grey cobblestone
            if (combined.Contains("plaza") || combined.Contains("promenade") || combined.Contains("walkway") ||
                combined.Contains("cobble") || combined.Contains("travertine") || combined.Contains("pavement") ||
                combined.Contains("stonepath") || combined.Contains("fortress") || combined.Contains("castlewall") ||
                combined.Contains("watchtower"))
            {
                return SurfaceClass.Cobblestone;
            }

            // Only actual roof geometry receives terracotta roof tiles (never walls or umbrellas!)
            if ((objLow.Contains("roof") || objLow.Contains("kiremit") || matLow.Contains("rooftile")) &&
                !objLow.Contains("wall") && !objLow.Contains("facade"))
            {
                return SurfaceClass.RoofTiles;
            }

            // Only actual wooden piers, fences, pergolas & barns receive wood planks (never residential buildings!)
            if ((objLow.Contains("pier") || objLow.Contains("fence") || objLow.Contains("barn") ||
                 objLow.Contains("pergola") || objLow.Contains("plank") || objLow.Contains("deck")) &&
                !objLow.Contains("pool_deck"))
            {
                return SurfaceClass.WoodPlanks;
            }

            // Building facades & neighborhood plaster walls (bright Mediterranean plaster)
            if (combined.Contains("facade") || combined.Contains("plaster") || combined.Contains("building") ||
                combined.Contains("apt") || combined.Contains("house") || combined.Contains("wall") ||
                combined.Contains("block") || combined.Contains("shop") || combined.Contains("camii") ||
                (size.y >= 3.2f && Mathf.Max(size.x, size.z) >= 3.5f))
            {
                if (col.g > col.r * 1.18f && col.g > col.b * 1.18f) return SurfaceClass.None;
                return SurfaceClass.Plaster;
            }

            return SurfaceClass.None;
        }

        private static Vector2 ComputeTilingBucket(SurfaceClass cls, Vector3 size)
        {
            float spanX = Mathf.Max(size.x, size.z);
            float spanY = cls == SurfaceClass.Plaster ? Mathf.Max(2f, size.y) : Mathf.Min(size.x, size.z);
            if (spanY < 0.5f) spanY = spanX;

            float unit = cls switch
            {
                SurfaceClass.Grass => 7.5f,
                SurfaceClass.Asphalt => 5.5f,
                SurfaceClass.SidewalkKilit => 2.5f,
                SurfaceClass.Cobblestone => 3.0f,
                SurfaceClass.Sand => 4.2f,
                SurfaceClass.RoofTiles => 3.0f,
                SurfaceClass.WoodPlanks => 2.4f,
                _ => 4.0f
            };

            // Quantize into clean power-ish buckets to keep material cache small & SRP-batched!
            float tx = QuantizeTile(spanX / unit);
            float ty = QuantizeTile(spanY / unit);
            return new Vector2(tx, ty);
        }

        private static float QuantizeTile(float raw)
        {
            if (raw <= 1.5f) return 1f;
            if (raw <= 3.0f) return 2f;
            if (raw <= 6.0f) return 4f;
            if (raw <= 12.0f) return 8f;
            if (raw <= 26.0f) return 16f;
            if (raw <= 56.0f) return 32f;
            return 64f;
        }

        private Material GetOrBuildEnrichedMaterial(Material src, SurfaceClass cls, PbrTexSet texSet, Vector2 tiling)
        {
            string key = $"{src.GetEntityId()}_{cls}_{tiling.x:0}_{tiling.y:0}";
            if (_upgradedMatCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material m = new Material(src);
            m.name = $"{src.name}_Theme_{cls}";

            Color orig = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : (m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white);
            // Gently lift luminance when multiplying over a photo-scanned Poly Haven albedo so scenes look brighter & richer, never muddy!
            Color lifted = cls switch
            {
                SurfaceClass.Grass => new Color(
                    Mathf.Clamp01(orig.r * 1.18f + 0.14f),
                    Mathf.Clamp01(orig.g * 1.24f + 0.14f),
                    Mathf.Clamp01(orig.b * 1.08f + 0.08f),
                    1f),
                SurfaceClass.Plaster => new Color(
                    Mathf.Clamp01(orig.r * 1.18f + 0.10f),
                    Mathf.Clamp01(orig.g * 1.16f + 0.09f),
                    Mathf.Clamp01(orig.b * 1.12f + 0.07f),
                    1f),
                SurfaceClass.Cobblestone => new Color(
                    Mathf.Clamp01(orig.r * 1.24f + 0.16f),
                    Mathf.Clamp01(orig.g * 1.22f + 0.14f),
                    Mathf.Clamp01(orig.b * 1.18f + 0.12f),
                    1f),
                SurfaceClass.SidewalkKilit => new Color(0.96f, 0.94f, 0.93f, 1f),
                SurfaceClass.Asphalt => new Color(0.90f, 0.89f, 0.87f, 1f),
                SurfaceClass.Sand => new Color(1.0f, 0.96f, 0.88f, 1f),
                SurfaceClass.RoofTiles => new Color(
                    Mathf.Clamp01(orig.r * 1.22f + 0.12f),
                    Mathf.Clamp01(orig.g * 1.12f + 0.06f),
                    Mathf.Clamp01(orig.b * 1.06f + 0.04f),
                    1f),
                SurfaceClass.WoodPlanks => new Color(
                    Mathf.Clamp01(orig.r * 1.22f + 0.10f),
                    Mathf.Clamp01(orig.g * 1.16f + 0.08f),
                    Mathf.Clamp01(orig.b * 1.10f + 0.06f),
                    1f),
                _ => orig
            };

            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, lifted);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, lifted);

            if (texSet.Albedo != null)
            {
                if (m.HasProperty(BaseMapId))
                {
                    m.SetTexture(BaseMapId, texSet.Albedo);
                    m.SetTextureScale(BaseMapId, tiling);
                }
                if (m.HasProperty(MainTexId))
                {
                    m.SetTexture(MainTexId, texSet.Albedo);
                    m.SetTextureScale(MainTexId, tiling);
                }
            }

            if (texSet.Normal != null && m.HasProperty(BumpMapId))
            {
                m.SetTexture(BumpMapId, texSet.Normal);
                m.SetTextureScale(BumpMapId, tiling);
                m.EnableKeyword("_NORMALMAP");
                if (m.HasProperty(BumpScaleId))
                {
                    m.SetFloat(BumpScaleId, cls == SurfaceClass.Plaster ? 0.28f : 0.35f);
                }
            }

            float drySmooth = cls == SurfaceClass.Asphalt ? 0.18f : (cls == SurfaceClass.Cobblestone || cls == SurfaceClass.SidewalkKilit ? 0.22f : 0.16f);
            if (m.HasProperty(SmoothnessId))
            {
                m.SetFloat(SmoothnessId, drySmooth);
            }

            if (cls == SurfaceClass.Asphalt || cls == SurfaceClass.Cobblestone || cls == SurfaceClass.SidewalkKilit ||
                cls == SurfaceClass.WoodPlanks || cls == SurfaceClass.RoofTiles || cls == SurfaceClass.Sand)
            {
                float wetSmooth = cls switch
                {
                    SurfaceClass.Asphalt => 0.86f,
                    SurfaceClass.Cobblestone => 0.82f,
                    SurfaceClass.SidewalkKilit => 0.82f,
                    SurfaceClass.WoodPlanks => 0.72f,
                    SurfaceClass.RoofTiles => 0.68f,
                    _ => 0.44f
                };
                float wetDarken = cls == SurfaceClass.Asphalt ? 0.70f : (cls == SurfaceClass.Cobblestone || cls == SurfaceClass.SidewalkKilit ? 0.74f : 0.80f);
                _wettableMats.Add(new WettableMatEntry
                {
                    Mat = m,
                    DryColor = lifted,
                    DrySmoothness = drySmooth,
                    WetSmoothness = wetSmooth,
                    WetDarkenMul = wetDarken
                });
            }

            _upgradedMatCache[key] = m;
            _ownedMaterials.Add(m);
            return WorldSurface.Adapt(m);
        }

        // =====================================================================
        // 2. ICONIC ISTANBUL STREETSCAPE HERO PROPS (BLENDER 5.3 + POLY HAVEN CC0)
        // =====================================================================
        private void BuildIstanbulStreetscapeHeroProps()
        {
            Transform root = new GameObject("Istanbul_Streetscape_Props").transform;
            root.SetParent(transform, false);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            _festoonLitMat = new Material(lit) { color = new Color(1.0f, 0.88f, 0.52f, 1f) };
            _festoonLitMat.EnableKeyword("_EMISSION");
            _festoonLitMat.SetColor(EmissionColorId, new Color(1.0f, 0.78f, 0.32f) * 2.6f);
            _festoonDayMat = new Material(lit) { color = new Color(0.96f, 0.94f, 0.86f, 1f) };
            _wireMat = new Material(lit) { color = new Color(0.14f, 0.15f, 0.17f, 1f) };
            _fountainWaterMat = new Material(Resources.Load<Shader>("FountainFlow") ?? lit);
            _ownedMaterials.Add(_festoonLitMat);
            _ownedMaterials.Add(_festoonDayMat);
            _ownedMaterials.Add(_wireMat);
            _ownedMaterials.Add(_fountainWaterMat);

            // A. 4 Interactive Istanbul Simit Carts (buy fresh hot sesame simit!)
            (Vector3 pos, float yaw, string id)[] simitCarts =
            {
                (new Vector3(6.8f, 0.04f, 13.8f), 195f, "istanbul_simit_square"),
                (new Vector3(-25.5f, 0.04f, -21.8f), 30f, "istanbul_simit_sports"),
                (new Vector3(-9.5f, 0.04f, 8.2f), 175f, "istanbul_simit_selman"),
                (new Vector3(-165.0f, 0.05f, -5.2f), -90f, "istanbul_simit_lake")
            };
            for (int i = 0; i < simitCarts.Length; i++)
            {
                var sc = simitCarts[i];
                GameObject cart = OurWorldModelLibrary.InstantiateModel("OW_SimitCart", root, sc.pos, Quaternion.Euler(0f, sc.yaw, 0f), Vector3.one * 1.05f);
                if (cart != null)
                {
                    BoxCollider bc = cart.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.85f, 0f);
                    bc.size = new Vector3(1.55f, 1.70f, 0.85f);

                    InteractableTrigger trig = cart.AddComponent<InteractableTrigger>();
                    trig.Configure(InteractableKind.InspectObject, sc.id, "ui.btn.interact", 2.8f);
                    trig.SetCustomPrompt("Sıcak Simit Al (10 ₺ · +28 Enerji)", "Buy Fresh Hot Simit (10 ₺ · +28 Energy)");
                }
            }

            // B. 7 Authentic Turkish Tea Garden Sets (Çay Bahçesi) — sittable + drink hot çay!
            (Vector3 pos, float yaw, string id)[] teaSets =
            {
                // Town Square Tea Garden under Cinar shade
                (new Vector3(14.5f, 0.04f, 15.2f), 15f, "istanbul_tea_sq1"),
                (new Vector3(18.6f, 0.04f, 15.5f), -20f, "istanbul_tea_sq2"),
                (new Vector3(16.5f, 0.04f, 19.2f), 8f, "istanbul_tea_sq3"),
                // Sports Complex Overlook Tea Deck (between Football & Pool!)
                (new Vector3(-2.5f, 0.04f, -23.5f), 0f, "istanbul_tea_sport1"),
                (new Vector3(2.2f, 0.04f, -23.5f), 18f, "istanbul_tea_sport2"),
                // Sultanbeyli Lake Lakeside Tea Patio
                (new Vector3(-164.5f, 0.05f, 7.2f), -85f, "istanbul_tea_lake1"),
                (new Vector3(-164.5f, 0.05f, 11.4f), -95f, "istanbul_tea_lake2")
            };
            for (int i = 0; i < teaSets.Length; i++)
            {
                var ts = teaSets[i];
                GameObject set = OurWorldModelLibrary.InstantiateModel("OW_TeaGardenSet", root, ts.pos, Quaternion.Euler(0f, ts.yaw, 0f), Vector3.one);
                if (set != null)
                {
                    // Vary umbrella colors (terracotta & turquoise) for lively Istanbul cafe rhythm!
                    if (i % 2 == 1)
                    {
                        WorldKit.SetAccent(set, 5);
                    }

                    // Solid center bistro table + umbrella pole collider (keeps left/right chair sit zones clear!)
                    WorldPhysicsSolidifier.EnsureBoxCollider(set, new Vector3(0f, 0.52f, 0f), new Vector3(0.92f, 1.04f, 0.92f));

                    // Hot Turkish Tea interactable on the table
                    InteractableTrigger teaTrig = set.AddComponent<InteractableTrigger>();
                    teaTrig.Configure(InteractableKind.InspectObject, ts.id, "ui.btn.interact", 2.6f);
                    teaTrig.SetCustomPrompt("Tavşan Kanı Çay İç (8 ₺ · +22 Enerji)", "Drink Hot Turkish Tea (8 ₺ · +22 Energy)");

                    // Sitting slot on left chair
                    GameObject seatGo = new GameObject($"TeaChairSeat_{i}");
                    seatGo.transform.SetParent(set.transform, false);
                    seatGo.transform.localPosition = new Vector3(-0.88f, 0.48f, 0f);
                    seatGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    SeatInteractable seat = seatGo.AddComponent<SeatInteractable>();
                    InteractableTrigger seatTrig = seatGo.AddComponent<InteractableTrigger>();
                    seatTrig.Configure(InteractableKind.Seat, $"tea_seat_{i}", "ui.btn.sit", 1.8f);
                    seat.Configure(seatGo.transform, seatTrig, false);
                }
            }

            // C. 2 Carved Limestone Ottoman/Istanbul Mahalle Çeşmeleri with Shimmering Water Jets!
            (Vector3 pos, float yaw)[] fountains =
            {
                (new Vector3(47.5f, 0.04f, -15.0f), 180f),
                (new Vector3(-8.5f, 0.04f, -22.5f), 0f)
            };
            for (int i = 0; i < fountains.Length; i++)
            {
                var fn = fountains[i];
                GameObject f = OurWorldModelLibrary.InstantiateModel("OW_IstanbulFountain", root, fn.pos, Quaternion.Euler(0f, fn.yaw, 0f), Vector3.one);
                if (f != null)
                {
                    BoxCollider bc = f.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 1.5f, 0f);
                    bc.size = new Vector3(2.2f, 3.0f, 2.0f);

                    // Twin animated sparkling water streams falling from the brass taps into the marble trough
                    for (int s = -1; s <= 1; s += 2)
                    {
                        GameObject stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        stream.name = $"FountainWaterStream_{s}";
                        Destroy(stream.GetComponent<Collider>());
                        stream.transform.SetParent(f.transform, false);
                        stream.transform.localPosition = new Vector3(s * 0.28f, 0.855f, 0.80f); // tap mouth 1.11, trough water .60
                        stream.transform.localScale = new Vector3(0.022f, 0.25f, 0.022f);
                        MeshRenderer mr = stream.GetComponent<MeshRenderer>();
                        if (mr != null)
                        {
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            mr.sharedMaterial = _fountainWaterMat;
                        }
                        _fountainStreams.Add(stream.transform);
                    }

                    InteractableTrigger trig = f.AddComponent<InteractableTrigger>();
                    trig.Configure(InteractableKind.InspectObject, $"istanbul_fountain_{i}", "ui.btn.interact", 3.0f);
                    trig.SetCustomPrompt("Mahalle Çeşmesinden Su İç (+16 Enerji)", "Drink from Neighborhood Fountain (+16 Energy)");
                }
            }

            // D. 8 Sculpted Istanbul Cast-Iron & Oak Slat Park Benches (replaces old workbench-shaped OW_ParkBench so seated players sit cleanly ON the slats!)
            (Vector3 pos, float yaw)[] benches =
            {
                (new Vector3(-28.5f, 0.04f, -22.4f), 180f),
                (new Vector3(-19.0f, 0.04f, -25.0f), 180f),
                (new Vector3(31.0f, 0.04f, -24.5f), 180f),
                (new Vector3(48.5f, 0.04f, -24.5f), 180f),
                (new Vector3(-22.8f, 0.04f, 5.6f), 180f),
                (new Vector3(13.75f, 0.04f, 5.6f), 180f), // Tur 3: shifted +0.55 m east of Selman_Vending_58 (+12 cm gap, clear sidewalk)
                (new Vector3(-164.5f, 0.05f, -9.5f), -90f),
                (new Vector3(-164.5f, 0.05f, 15.5f), -90f)
            };
            Shader benchSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material benchWoodMat = new Material(benchSh) { name = "MAT_IstanbulBenchOak" };
            if (benchWoodMat.HasProperty("_BaseColor")) benchWoodMat.SetColor("_BaseColor", new Color(0.56f, 0.38f, 0.22f));
            if (benchWoodMat.HasProperty("_Smoothness")) benchWoodMat.SetFloat("_Smoothness", 0.34f);
            Texture2D oakAlb = Resources.Load<Texture2D>("OurWorldTheme/Textures/wood_oak_albedo");
            Texture2D oakNrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/wood_oak_normal");
            if (oakAlb != null && benchWoodMat.HasProperty("_BaseMap")) benchWoodMat.SetTexture("_BaseMap", oakAlb);
            if (oakNrm != null && benchWoodMat.HasProperty("_BumpMap")) { benchWoodMat.SetTexture("_BumpMap", oakNrm); benchWoodMat.EnableKeyword("_NORMALMAP"); }
            Material benchIronMat = new Material(benchSh) { name = "MAT_IstanbulBenchIron" };
            if (benchIronMat.HasProperty("_BaseColor")) benchIronMat.SetColor("_BaseColor", new Color(0.14f, 0.16f, 0.18f));
            if (benchIronMat.HasProperty("_Metallic")) benchIronMat.SetFloat("_Metallic", 0.65f);
            if (benchIronMat.HasProperty("_Smoothness")) benchIronMat.SetFloat("_Smoothness", 0.48f);

            for (int i = 0; i < benches.Length; i++)
            {
                var bn = benches[i];
                GameObject bench = BuildIstanbulParkBench($"IstanbulParkBench_{i}", root, bn.pos, bn.yaw, benchWoodMat, benchIronMat);
                WorldPhysicsSolidifier.EnsureBoxCollider(bench, new Vector3(0f, 0.44f, -0.04f), new Vector3(1.84f, 0.88f, 0.64f));

                GameObject seatGo = new GameObject($"CC0BenchSeat_{i}");
                seatGo.transform.SetParent(bench.transform, false);
                seatGo.transform.localPosition = new Vector3(0f, 0.48f, 0.07f);
                seatGo.transform.localRotation = Quaternion.identity;
                SeatInteractable seat = seatGo.AddComponent<SeatInteractable>();
                InteractableTrigger seatTrig = seatGo.AddComponent<InteractableTrigger>();
                seatTrig.Configure(InteractableKind.Seat, $"istanbul_bench_{i}", "ui.btn.sit", 2.2f);
                seat.Configure(seatGo.transform, seatTrig, false);
            }

            // E. 26 Sculpted Multi-Branch Istanbul Çınar (Plane) & Selvi (Cypress) Trees!
            (Vector3 pos, float scale, bool cypress)[] trees =
            {
                // Sports Complex lush perimeter framing (Tennis, Football, Pool, Basketball, Volleyball!)
                (new Vector3(-31.0f, 0.02f, -22.5f), 1.08f, false),
                (new Vector3(-5.0f,  0.02f, -21.5f), 1.15f, false),
                (new Vector3(28.5f,  0.02f, -22.5f), 1.05f, false),
                (new Vector3(52.5f,  0.02f, -22.5f), 1.12f, false),
                (new Vector3(71.5f,  0.02f, -34.0f), 1.10f, false),
                (new Vector3(-53.5f, 0.02f, -38.0f), 1.18f, false),
                (new Vector3(3.5f,   0.02f, -44.0f), 1.05f, true),
                (new Vector3(29.0f,  0.02f, -46.0f), 1.10f, true),
                (new Vector3(-28.0f, 0.02f, -49.5f), 1.12f, true),
                (new Vector3(51.0f,  0.02f, -49.5f), 1.08f, true),
                // Town Square & Tea Garden Shade Canopy!
                (new Vector3(11.5f,  0.02f, 18.5f), 1.25f, false),
                (new Vector3(21.5f,  0.02f, 18.8f), 1.20f, false),
                (new Vector3(16.5f,  0.02f, 23.5f), 1.10f, true),
                (new Vector3(-14.5f, 0.02f, 16.0f), 1.12f, false),
                (new Vector3(-24.0f, 0.02f, 12.0f), 1.05f, true),
                // Mosque Courtyard & Selman Sokağı Boulevard (safely clear of house walls & garden fences!)
                (new Vector3(68.0f,  0.02f, -20.5f), 1.18f, true),
                (new Vector3(74.5f,  0.02f, -20.5f), 1.24f, true),
                (new Vector3(58.0f,  0.02f, -15.0f), 1.14f, false),
                (new Vector3(35.0f,  0.02f, 10.5f),  1.05f, false),
                (new Vector3(-39.2f, 0.02f, 10.5f),  1.08f, false),
                (new Vector3(-55.2f, 0.02f, 15.0f),  1.12f, true),
                // Sultanbeyli Lake Scenic Promenade & Aydos Farm Entrance
                (new Vector3(-160.0f, 0.02f, 18.0f), 1.22f, false),
                (new Vector3(-160.0f, 0.02f, -18.0f),1.18f, false),
                (new Vector3(-174.0f, 0.02f, 22.0f), 1.15f, true),
                (new Vector3(111.0f,  0.02f, 34.0f),  1.20f, false),
                (new Vector3(132.0f,  0.02f, -8.5f), 1.16f, true)
            };
            for (int i = 0; i < trees.Length; i++)
            {
                var tr = trees[i];
                string model = tr.cypress ? "OW_CypressTree" : "OW_PlaneTree";
                GameObject treeGo = OurWorldModelLibrary.InstantiateModel(model, root, tr.pos, Quaternion.Euler(0f, i * 47f, 0f), Vector3.one * tr.scale);
                WorldPhysicsSolidifier.EnsureTrunkCollider(treeGo, radius: tr.cypress ? 0.36f : 0.46f, height: 3.4f);
            }

            // F. 14 Carved Travertine Tulip & Lavender Flower Planters!
            (Vector3 pos, float yaw)[] planters =
            {
                (new Vector3(-17.5f, 0.03f, -26.5f), 0f),
                (new Vector3(-10.5f, 0.03f, -26.5f), 0f),
                (new Vector3(11.5f,  0.03f, -28.0f), 0f),
                (new Vector3(20.5f,  0.03f, -28.0f), 0f),
                (new Vector3(36.5f,  0.03f, -26.5f), 0f),
                (new Vector3(45.5f,  0.03f, -26.5f), 0f),
                (new Vector3(55.5f,  0.03f, -27.0f), 0f),
                (new Vector3(62.5f,  0.03f, -27.0f), 0f),
                (new Vector3(9.6f,   0.03f, 7.6f),   90f),
                (new Vector3(11.0f,  0.03f, 11.5f),  0f),
                (new Vector3(16.6f,  0.03f, 6.4f),   0f),
                (new Vector3(-6.0f,  0.03f, 8.5f),   0f),
                (new Vector3(-165.5f, 0.04f, 3.2f),  90f),
                (new Vector3(-165.5f, 0.04f, -3.2f), 90f)
            };
            for (int i = 0; i < planters.Length; i++)
            {
                Quaternion plRot = Quaternion.Euler(0f, planters[i].yaw, 0f);
                GameObject plGo = WorldKit.Place("Prop_Planter", root, root.InverseTransformPoint(planters[i].pos), plRot, Vector3.one);
                if (plGo == null)
                    plGo = OurWorldModelLibrary.InstantiateModel("OW_FlowerPlanter", root, planters[i].pos, plRot, Vector3.one);
                else
                    plGo.name = $"OW_FlowerPlanter_{i}";
                WorldPhysicsSolidifier.EnsureBoxCollider(plGo, new Vector3(0f, 0.36f, 0f), new Vector3(1.62f, 0.72f, 0.80f));
            }

            // F2. Sculpted Botanical Bushes, Flowering Shrubs & Lakeside Mossy Rocks (Phase 4 Batch 8)
            (string model, Vector3 pos, float yaw, float scale)[] homeNature =
            {
                // Sultanbeyli Lake promenade & shoreline rocks
                ("OW_MossyRockCluster", new Vector3(-164.5f, 0.01f,  15.5f),  25f, 1.30f),
                ("OW_MossyRockCluster", new Vector3(-164.5f, 0.01f, -15.5f), 145f, 1.25f),
                ("OW_BushCluster",      new Vector3(-158.0f, 0.02f,  21.0f),  60f, 1.25f),
                ("OW_FloweringShrub",   new Vector3(-158.0f, 0.02f, -21.0f), 205f, 1.15f),
                ("OW_BushCluster",      new Vector3(-172.0f, 0.02f,  19.0f), 110f, 1.20f),
                ("OW_GrassTuft",        new Vector3(-163.0f, 0.01f,  12.0f),  35f, 1.40f),
                ("OW_GrassTuft",        new Vector3(-163.0f, 0.01f, -12.0f), 190f, 1.40f),
                // Aydos Farm Entrance & Home Courtyard Borders
                ("OW_FloweringShrub",   new Vector3( 135.6f, 0.02f,   9.5f),  40f, 1.20f),
                ("OW_BushCluster",      new Vector3( 129.7f, 0.02f, -11.0f), 130f, 1.25f),
                ("OW_MossyRockCluster", new Vector3( 135.0f, 0.01f,  12.5f),  80f, 1.15f)
            };
            for (int i = 0; i < homeNature.Length; i++)
            {
                var hn = homeNature[i];
                GameObject nGo = OurWorldModelLibrary.InstantiateModel(hn.model, root, hn.pos, Quaternion.Euler(0f, hn.yaw, 0f), Vector3.one * hn.scale, removeColliders: true);
                if (nGo != null && hn.model == "OW_MossyRockCluster")
                {
                    WorldPhysicsSolidifier.EnsureSolidBoundsCollider(nGo, minSize: 0.65f, shrinkXZ: 0.86f);
                }
            }

            // G. Decorative Striped Turkish Shop Awnings (Tente) & Brass Lanterns on Tea Garden Posts!
            BuildFestoonStringLights(root, new Vector3(11.5f, 3.4f, 14.0f), new Vector3(21.5f, 3.4f, 14.0f), 8);
            BuildFestoonStringLights(root, new Vector3(11.5f, 3.4f, 19.5f), new Vector3(21.5f, 3.4f, 19.5f), 8);
            BuildFestoonStringLights(root, new Vector3(-5.5f, 3.5f, -22.5f), new Vector3(5.5f, 3.5f, -22.5f), 8);
            BuildFestoonStringLights(root, new Vector3(-166.5f, 3.2f, 4.5f), new Vector3(-166.5f, 3.2f, 14.5f), 8);

            // Hang 6 Poly Haven CC0 Ornate Brass Lanterns beside Tea Gardens & Fountains
            Vector3[] lanternSpots =
            {
                new Vector3(11.5f, 2.85f, 14.0f),
                new Vector3(21.5f, 2.85f, 14.0f),
                new Vector3(-5.5f, 2.95f, -22.5f),
                new Vector3(5.5f,  2.95f, -22.5f),
                new Vector3(-166.5f, 2.65f, 4.5f),
                new Vector3(-166.5f, 2.65f, 14.5f)
            };
            for (int i = 0; i < lanternSpots.Length; i++)
            {
                // Timber post supporting festoon wire + hanging brass lantern (keep solid CapsuleCollider!)
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = $"FestoonPost_{i}";
                post.transform.SetParent(root, false);
                post.transform.position = new Vector3(lanternSpots[i].x, lanternSpots[i].y * 0.56f, lanternSpots[i].z);
                post.transform.localScale = new Vector3(0.11f, lanternSpots[i].y * 0.58f, 0.11f);
                Destroy(post.GetComponent<MeshRenderer>());
                WorldKit.Place("Prop_FestoonPost", root, root.InverseTransformPoint(new Vector3(lanternSpots[i].x, 0f, lanternSpots[i].z)), Quaternion.identity, new Vector3(1f, lanternSpots[i].y * 1.14f / 3.3f, 1f));

                OurWorldModelLibrary.InstantiateModel("OW_IstanbulLantern", root, lanternSpots[i], Quaternion.identity, Vector3.one, removeColliders: true);
            }

            // Striped Shop Awnings (Tente) mounted flush on Selman Sokağı shopfront facades
            // (Shop 58 & Garage 73 have their own integrated architectural eaves/signboards on their WorldKit FBXs.)
            (Vector3 pos, float yaw, bool teal)[] awnings =
            {
                (new Vector3(-32.5f, 3.05f, 6.45f),  180f, false),
                (new Vector3(-15.8f, 3.05f, 6.25f),  180f, true),
                (new Vector3(-31.2f, 3.05f, -6.45f), 0f, true),
                (new Vector3(44.0f,  3.05f, -6.85f), 0f, false)
            };
            for (int i = 0; i < awnings.Length; i++)
            {
                var aw = awnings[i];
                GameObject aGo = OurWorldModelLibrary.InstantiateModel("OW_ShopAwning", root, aw.pos, Quaternion.Euler(0f, aw.yaw, 0f), Vector3.one);
                if (aGo != null && aw.teal)
                {
                    WorldKit.SetAccent(aGo, 5);
                }
            }
        }

        /// <summary>
        /// Hides Shop 58's legacy blue primitive storefront overlay while preserving its window colliders,
        /// swaps Selman_Vending_58 onto the 3-LOD WorldKit Town_VendingMachine, and softens street ATM
        /// screen glow lights so ATMs never wash out into neon-blue blocks at night.
        /// </summary>
        private static void ApplyShop58AndStreetAtmPolish()
        {
            // Night QA Fix: NPC_Mechanic stood dead-center in front of OTO TAMIR NO:73 bay (X=24.50, Z=5.20),
            // blocking walk-in access to Garage 73. Shift +1.35 m east to flank the doorway cleanly while preserving npc_mechanic trigger.
            GameObject mech = GameObject.Find("NPC_Mechanic");
            if (mech != null && Mathf.Abs(mech.transform.position.x - 24.50f) < 0.35f && Mathf.Abs(mech.transform.position.z - 5.20f) < 0.80f)
            {
                Vector3 mp = mech.transform.position;
                mech.transform.position = new Vector3(25.85f, mp.y, mp.z);
            }

            // The bin's handle bar ran through the power pole beside it.
            GameObject bin = GameObject.Find("Dumpster_SeyyidKutup_02");
            if (bin != null) bin.transform.position += new Vector3(0f, 0f, bin.transform.position.z > 5.3f ? 0.15f : -0.15f);

            GameObject shop58 = GameObject.Find("Selman_No58_OrangeShop_ArchGate");
            if (shop58 != null)
            {
                Transform vitrin = shop58.transform.Find("Bakkal_VitrinFront");
                if (vitrin != null)
                {
                    MeshRenderer[] vRends = vitrin.GetComponentsInChildren<MeshRenderer>(true);
                    for (int i = 0; i < vRends.Length; i++)
                    {
                        if (vRends[i] != null) vRends[i].enabled = false;
                    }
                }
            }

            // Swap legacy Selman_Vending_58 mesh with the 3-LOD WorldKit Town_VendingMachine (preserving collider & trigger)
            GameObject vm58 = GameObject.Find("Selman_Vending_58");
            if (vm58 != null && vm58.transform.Find("WK_Town_VendingMachine") == null)
            {
                GameObject wkVm = WorldKit.Place("Town_VendingMachine", vm58.transform, Vector3.zero, 0f);
                if (wkVm != null)
                {
                    Transform oldVm = vm58.transform.Find("VendingMachineMesh");
                    if (oldVm != null)
                    {
                        MeshRenderer[] oldRends = oldVm.GetComponentsInChildren<MeshRenderer>(true);
                        for (int i = 0; i < oldRends.Length; i++)
                        {
                            if (oldRends[i] != null) oldRends[i].enabled = false;
                        }
                    }
                }
            }

            AtmTerminalInteractable[] atms = FindObjectsByType<AtmTerminalInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Color softLcdColor = new Color(0.76f, 0.88f, 0.96f);
            for (int i = 0; i < atms.Length; i++)
            {
                if (atms[i] == null) continue;
                Transform glowTf = atms[i].transform.Find("ATM_ScreenGlow");
                if (glowTf == null) continue;
                glowTf.localPosition = new Vector3(0f, 1.48f, -0.56f);
                Light al = glowTf.GetComponent<Light>();
                if (al != null)
                {
                    al.color = softLcdColor;
                    al.range = 2.6f;
                    al.intensity = 0.38f;
                }
                NightLight nl = glowTf.GetComponent<NightLight>();
                if (nl != null && al != null)
                {
                    nl.Configure(al, null, softLcdColor * 0.42f);
                }
            }
        }

        private void BuildFestoonStringLights(Transform parent, Vector3 start, Vector3 end, int bulbs)
        {
            GameObject strand = new GameObject("FestoonLightStrand");
            strand.transform.SetParent(parent, false);

            Vector3 mid = (start + end) * 0.5f;
            float dist = Vector3.Distance(start, end);
            GameObject wire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wire.name = "Wire";
            Destroy(wire.GetComponent<Collider>());
            wire.transform.SetParent(strand.transform, false);
            wire.transform.position = mid + Vector3.down * 0.14f;
            wire.transform.rotation = Quaternion.LookRotation((end - start).normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            wire.transform.localScale = new Vector3(0.018f, dist * 0.5f, 0.018f);
            MeshRenderer wmr = wire.GetComponent<MeshRenderer>();
            if (wmr != null) { wmr.shadowCastingMode = ShadowCastingMode.Off; wmr.sharedMaterial = _wireMat; }

            for (int i = 1; i < bulbs; i++)
            {
                float u = i / (float)bulbs;
                Vector3 p = Vector3.Lerp(start, end, u);
                // Natural catenary sag
                p.y -= Mathf.Sin(u * Mathf.PI) * 0.34f;
                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = $"FestoonBulb_{i}";
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(strand.transform, false);
                bulb.transform.position = p;
                bulb.transform.localScale = Vector3.one * 0.13f;
                MeshRenderer bmr = bulb.GetComponent<MeshRenderer>();
                if (bmr != null)
                {
                    bmr.shadowCastingMode = ShadowCastingMode.Off;
                    bmr.sharedMaterial = _festoonDayMat;
                    _festoonBulbs.Add(bmr);
                }
            }
        }

        // =====================================================================
        // 3. ATMOSPHERIC DEPTH & INTERACTIVE STREETSCAPE ACTIONS
        // =====================================================================
        private void ConfigureAtmosphericDepth()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (DayNightCycle.Instance == null)
            {
                RenderSettings.fogColor = new Color(0.68f, 0.77f, 0.85f, 1f);
                RenderSettings.fogDensity = 0.0016f;
            }
            UpdateAtmosphereAndFestoonLights();
        }

        private void UpdateAtmosphereAndFestoonLights()
        {
            // DayNightCycle owns RenderSettings.fogColor and RenderSettings.fogDensity smoothly;
            // never overwrite fog here or distant Aydos hills will strobe-flicker between the two values!
            float hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 11f;
            bool isNightOrDusk = hour >= 18.2f || hour < 6.5f;

            if (isNightOrDusk != _festoonsCurrentlyLit)
            {
                _festoonsCurrentlyLit = isNightOrDusk;
                Material target = isNightOrDusk ? _festoonLitMat : _festoonDayMat;
                for (int i = 0; i < _festoonBulbs.Count; i++)
                {
                    if (_festoonBulbs[i] != null) _festoonBulbs[i].sharedMaterial = target;
                }
            }
        }

        /// <summary>
        /// Returns true if worldPos is currently inside a rain-formed street puddle (Wetness01 > 0.22).
        /// </summary>
        public static bool IsPositionInPuddle(Vector3 worldPos)
        {
            if (Instance == null || !Instance._puddlesVisible) return false;
            var list = Instance._rainPuddles;
            for (int i = 0; i < list.Count; i++)
            {
                Vector3 d = worldPos - list[i].Center;
                if (Mathf.Abs(d.y) > 0.85f) continue;
                float r = list[i].Radius;
                if (d.x * d.x + d.z * d.z <= r * r) return true;
            }
            return false;
        }

        private void BuildRainPuddles()
        {
            _puddleTex = BuildPuddleTexture(64);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            _puddleMat = new Material(lit);
            if (_puddleMat.HasProperty(BaseMapId)) _puddleMat.SetTexture(BaseMapId, _puddleTex);
            if (_puddleMat.HasProperty(MainTexId)) _puddleMat.SetTexture(MainTexId, _puddleTex);
            if (_puddleMat.HasProperty("_Surface")) _puddleMat.SetFloat("_Surface", 1f);
            if (_puddleMat.HasProperty("_Blend")) _puddleMat.SetFloat("_Blend", 0f);
            if (_puddleMat.HasProperty("_ZWrite")) _puddleMat.SetFloat("_ZWrite", 0f);
            if (_puddleMat.HasProperty("_Metallic")) _puddleMat.SetFloat("_Metallic", 0.14f);
            if (_puddleMat.HasProperty(SmoothnessId)) _puddleMat.SetFloat(SmoothnessId, 0.96f);
            _puddleMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            _puddleMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            _puddleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _puddleMat.renderQueue = (int)RenderQueue.Transparent - 15;
            _puddleMat.SetColor(BaseColorId, new Color(0.24f, 0.31f, 0.38f, 0f));
            _ownedMaterials.Add(_puddleMat);

            Transform puddleRoot = new GameObject("Istanbul_RainPuddles").transform;
            puddleRoot.SetParent(transform, false);

            GameObject tmpQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Mesh quadMesh = tmpQuad.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmpQuad);

            // Grounded rain puddle depressions along main Istanbul avenues, plazas & sidewalks
            (Vector2 xz, float radius, float stretch)[] spots =
            {
                (new Vector2(2.5f, 10.5f), 2.3f, 1.35f),
                (new Vector2(-6.2f, 4.0f), 1.9f, 1.25f),
                (new Vector2(12.5f, -3.5f), 2.5f, 1.40f),
                (new Vector2(-18.0f, 14.5f), 2.1f, 1.20f),
                (new Vector2(21.0f, 18.0f), 2.4f, 1.30f),
                (new Vector2(-14.5f, -18.5f), 2.2f, 1.35f),
                (new Vector2(8.0f, -26.0f), 2.0f, 1.25f),
                (new Vector2(-34.0f, 6.5f), 2.6f, 1.45f),
                (new Vector2(30.5f, 8.0f), 2.1f, 1.20f),
                (new Vector2(-52.0f, -12.0f), 2.5f, 1.35f),
                (new Vector2(-78.0f, 12.0f), 2.7f, 1.40f),
                (new Vector2(-95.0f, -24.0f), 2.3f, 1.25f),
                (new Vector2(18.0f, 42.0f), 2.4f, 1.30f),
                (new Vector2(-22.0f, 44.0f), 2.2f, 1.25f),
                (new Vector2(46.0f, -14.0f), 2.4f, 1.30f),
                (new Vector2(-142.0f, -4.0f), 2.6f, 1.35f)
            };

            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 probe = new Vector3(spots[i].xz.x, 2.2f, spots[i].xz.y);
                if (!Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < 0.94f || hit.point.y > 0.65f)
                {
                    continue;
                }
                float groundY = hit.point.y > -0.01f ? hit.point.y + 0.008f : hit.point.y + 0.032f;

                GameObject go = new GameObject($"RainPuddle_{i:00}");
                go.transform.SetParent(puddleRoot, false);
                go.transform.SetPositionAndRotation(
                    new Vector3(spots[i].xz.x, groundY, spots[i].xz.y),
                    Quaternion.Euler(90f, (i * 47f) % 360f, 0f));
                go.transform.localScale = new Vector3(spots[i].radius * 2f * spots[i].stretch, spots[i].radius * 2f, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _puddleMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                go.SetActive(false);

                _rainPuddles.Add(new RainPuddleSpot
                {
                    Center = new Vector3(spots[i].xz.x, groundY, spots[i].xz.y),
                    Radius = spots[i].radius * 0.92f,
                    Go = go
                });
            }
        }

        private void UpdateRainWetnessAndPuddles()
        {
            float wet = NeighborhoodWeatherSystem.Instance != null ? NeighborhoodWeatherSystem.Instance.Wetness01 : 0f;
            if (Mathf.Abs(wet - _appliedWetness) < 0.015f) return;
            _appliedWetness = wet;

            for (int i = 0; i < _wettableMats.Count; i++)
            {
                WettableMatEntry e = _wettableMats[i];
                if (e.Mat == null) continue;
                float dark = Mathf.Lerp(1f, e.WetDarkenMul, wet);
                Color c = new Color(e.DryColor.r * dark, e.DryColor.g * dark, e.DryColor.b * dark, 1f);
                if (e.Mat.HasProperty(BaseColorId)) e.Mat.SetColor(BaseColorId, c);
                if (e.Mat.HasProperty(ColorId)) e.Mat.SetColor(ColorId, c);
                if (e.Mat.HasProperty(SmoothnessId))
                {
                    e.Mat.SetFloat(SmoothnessId, Mathf.Lerp(e.DrySmoothness, e.WetSmoothness, wet));
                }
            }

            bool showPuddles = wet > 0.22f;
            if (showPuddles != _puddlesVisible)
            {
                _puddlesVisible = showPuddles;
                for (int i = 0; i < _rainPuddles.Count; i++)
                {
                    if (_rainPuddles[i].Go != null) _rainPuddles[i].Go.SetActive(showPuddles);
                }
            }

            if (showPuddles && _puddleMat != null)
            {
                float alpha = Mathf.InverseLerp(0.22f, 0.85f, wet) * 0.56f;
                float nightF = DayNightCycle.Instance != null ? DayNightCycle.Instance.NightFactor : 0f;
                Color skyTint = Color.Lerp(new Color(0.32f, 0.42f, 0.52f, alpha), new Color(0.14f, 0.20f, 0.30f, alpha * 1.15f), nightF);
                _puddleMat.SetColor(BaseColorId, skyTint);
            }
        }

        private static Texture2D BuildPuddleTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "ProceduralRainPuddle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float ang = Mathf.Atan2(ny, nx);
                    float organicEdge = 0.84f + 0.10f * Mathf.Sin(ang * 3f + 0.6f) + 0.06f * Mathf.Cos(ang * 5f - 1.1f);
                    float r = Mathf.Sqrt(nx * nx + ny * ny) / organicEdge;
                    float a = 1f - Mathf.SmoothStep(0.58f, 1.0f, r);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private void HandleThemePropInteracted(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return;
            if (Time.time - _lastPurchaseTime < 1.1f) return;

            string id = trig.InteractableId;
            bool en = LocalizationService.IsEnglish;
            if (id.StartsWith("istanbul_simit_", StringComparison.Ordinal))
            {
                _lastPurchaseTime = Time.time;
                if (SaveManager.Instance != null && !SaveManager.Instance.TrySpend(10))
                {
                    PlayerModeController.Instance?.RaiseStatusMessage(en ? "Insufficient funds! (Hot Simit: 10 ₺)" : "Yetersiz bakiye! (Sıcak Simit: 10 ₺)");
                    return;
                }
                PlayerNeedsController.Instance?.RestoreEnergy(28f);
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(trig.transform.position + Vector3.up * 1.35f, new Color(0.98f, 0.78f, 0.26f), count: 10, spread: 0.42f);
                PlayerModeController.Instance?.RaiseStatusMessage(en ? "Warm crispy sesame Kuzeyyaka Island simit! (+28 Energy)" : "Sıcacık susamlı Kuzeyyaka Adası simidi! (+28 Enerji)");
            }
            else if (id.StartsWith("istanbul_tea_", StringComparison.Ordinal))
            {
                _lastPurchaseTime = Time.time;
                if (SaveManager.Instance != null && !SaveManager.Instance.TrySpend(8))
                {
                    PlayerModeController.Instance?.RaiseStatusMessage(en ? "Insufficient funds! (Turkish Tea: 8 ₺)" : "Yetersiz bakiye! (Çay: 8 ₺)");
                    return;
                }
                PlayerNeedsController.Instance?.RestoreEnergy(22f);
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.SpawnBurst(trig.transform.position + Vector3.up * 1.10f, new Color(0.94f, 0.42f, 0.16f), count: 8, spread: 0.35f);
                PlayerModeController.Instance?.RaiseStatusMessage(en ? "Freshly brewed Turkish tea! (+22 Energy)" : "Tavşan kanı ince belli çay! (+22 Enerji)");
            }
            else if (id.StartsWith("istanbul_fountain_", StringComparison.Ordinal))
            {
                _lastPurchaseTime = Time.time;
                PlayerNeedsController.Instance?.RestoreEnergy(16f);
                GameFeelAudio.PlayWaterSplash();
                GameFeelAudio.SpawnBurst(trig.transform.position + Vector3.up * 1.15f, new Color(0.45f, 0.88f, 0.98f), count: 10, spread: 0.42f);
                PlayerModeController.Instance?.RaiseStatusMessage(en ? "Refreshing cold water from the neighborhood fountain! (+16 Energy)" : "Mahalle çeşmesinden buz gibi su! (+16 Enerji)");
            }
        }

        private static GameObject BuildIstanbulParkBench(string name, Transform parent, Vector3 pos, float yaw, Material woodMat, Material ironMat)
        {
            GameObject bench = new GameObject(name);
            bench.transform.SetParent(parent, false);
            bench.transform.position = pos;
            bench.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (WorldKit.Place("Town_ParkBench", bench.transform, Vector3.zero, 0f) == null)
                WorldKit.Place("Prop_Bench", bench.transform, Vector3.zero);
            return bench;
        }

        private static void AddBenchPart(string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localRotation = rot;
            p.transform.localScale = scale;
            Collider c = p.GetComponent<Collider>();
            if (c != null) Destroy(c);
            MeshRenderer mr = p.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
