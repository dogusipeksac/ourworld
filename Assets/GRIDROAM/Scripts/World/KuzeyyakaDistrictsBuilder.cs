using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Builds 6 authentic neighboring Sultanbeyli, Istanbul districts surrounding Hamidiye Mahallesi
    /// modeled after real Sultanbeyli geography, landmarks & architectural character (zero scene edits):
    ///
    /// 1. ABDURRAHMANGAZİ MAHALLESİ (NE · +180, +195):
    ///    Sultanbeyli Kent Meydanı pedestrian plaza, Sultanbeyli Belediyesi modern glass-travertine civic building,
    ///    Abdurrahmangazi Merkez Camii (domed mosque, twin minarets, interactive Şadırvan), central animated fountain,
    ///    Meydan Çay & Simit stand, surrounding commercial/residential apartment blocks.
    ///
    /// 2. MEHMET AKİF MAHALLESİ (N · -6, +285):
    ///    Fatih Bulvarı north spine, iconic M5 Sultanbeyli Metro Station (red-white 'M' pylon totem, glass canopy,
    ///    escalator stairs & IETT stop), Erdoğan Caddesi retail strip (interactive Pastane bakery, Eczane, Kırtasiye, Kafe),
    ///    Mehmet Akif Ersoy İlkokulu schoolyard & basketball hoop.
    ///
    /// 3. HASANPAŞA MAHALLESİ (NW · -185, +195):
    ///    M5 Hasanpaşa Metro Station entrance, Hasanpaşa Millet Parkı (terracotta jogging track, outdoor yellow-blue
    ///    fitness gear, shade pergolas, kids' swings & slide, interactive park kiosk), modern urban-renewal residences.
    ///
    /// 4. BATTALGAZİ MAHALLESİ (SW · -185, -185):
    ///    Bosna Bulvarı, vibrant Battalgazi Semt Pazarı (8 colorful striped produce stalls with interactive fresh
    ///    fruit/veggie bag packed into PlayerBackpackInventory!), Battalgazi Kültür Merkezi, fenced neighborhood
    ///    street football mini-pitch with playable StreetFootball & FootballGoal nets.
    ///
    /// 5. MİMAR SİNAN MAHALLESİ (S · -52, -282):
    ///    Mimar Sinan Kültür Parkı (full kids' playground: twin swings, slide tower, seesaw, sandbox & parent benches),
    ///    historic arched stone Mimar Sinan Çeşmesi (interactive cold water), Maraş ice-cream cart, Mimar Sinan İlkokulu & Mescit.
    ///
    /// 6. TURGUT REİS MAHALLESİ & AYDOS KALESİ (SE · +238, -138):
    ///    Demokrasi Caddesi, walkable green pine hill rising to historic stone Aydos Kalesi (Byzantine/Ottoman fortress walls,
    ///    crenellated battlements, 2 watchtowers, arched gate, panoramic viewing deck & interactive viewpoint!),
    ///    pine picnic grove & Kale Çay Bahçesi, plus Turgut Reis Fuel Station (real working FuelPump!).
    ///
    /// Also connects all 6 districts with drivable paved ring/radial boulevards, Istanbul neighborhood welcome arches,
    /// night-lit streetlamps, and a live GTA/Forza-style Neighborhood Entry announcement banner!
    /// </summary>
    public sealed class KuzeyyakaDistrictsBuilder : MonoBehaviour
    {
        public static KuzeyyakaDistrictsBuilder Instance { get; private set; }

        private struct DistrictZone
        {
            public string Id;
            public string TitleTr;
            public string TitleEn;
            public Vector3 Center;
            public float Radius;
        }

        private static readonly DistrictZone[] DistrictZones =
        {
            new DistrictZone { Id = "hamidiye",        TitleTr = "Çınarlı Mahallesi · Merkez",              TitleEn = "Çınarlı District · Center",            Center = new Vector3(   0f, 0f,    0f), Radius = 128f },
            new DistrictZone { Id = "abdurrahmangazi", TitleTr = "Kuzeyyaka · Kent Meydanı",                TitleEn = "Kuzeyyaka · Civic Square",             Center = new Vector3( 180f, 0f,  195f), Radius =  64f },
            new DistrictZone { Id = "mehmetakif",      TitleTr = "Kuzey Raylı · Merkez İstasyonu",          TitleEn = "North Rail · Central Station",         Center = new Vector3(  -6f, 0f,  285f), Radius =  66f },
            new DistrictZone { Id = "hasanpasa",       TitleTr = "Zeytinlik Mah. · Millet Parkı & Raylı",   TitleEn = "Zeytinlik · Millet Park & Rail",       Center = new Vector3(-185f, 0f,  195f), Radius =  64f },
            new DistrictZone { Id = "battalgazi",      TitleTr = "Taşköprü Mah. · Semt Pazarı",             TitleEn = "Taşköprü · Neighborhood Bazaar",       Center = new Vector3(-185f, 0f, -185f), Radius =  64f },
            new DistrictZone { Id = "mimarsinan",      TitleTr = "Defne Mah. · Kültür Parkı",               TitleEn = "Defne · Culture Park",                 Center = new Vector3( -52f, 0f, -282f), Radius =  64f },
            new DistrictZone { Id = "turgutreis",      TitleTr = "Çamtepe Vadisi · Tarihi Fener Kalesi",    TitleEn = "Çamtepe Valley · Historic Fener Fort", Center = new Vector3( 238f, 0f, -138f), Radius =  68f },
            new DistrictZone { Id = "aydos_seyir",     TitleTr = "Çamtepe Korusu · Fener Seyir Tepesi",     TitleEn = "Çamtepe Woods · Fener Scenic Lookout", Center = new Vector3( 376f, 0f,  362f), Radius =  80f },
            new DistrictZone { Id = "sanayi_drift",    TitleTr = "Kuzeyyaka Oto Sanayi & Drift Pisti",      TitleEn = "Kuzeyyaka Auto Estate & Drift Track",  Center = new Vector3(-384f, 0f,  384f), Radius =  86f },
            new DistrictZone { Id = "pasakoy_marina",  TitleTr = "Mercan Koyu · Sahil Kordonu & Marina",    TitleEn = "Mercan Cove · Waterfront & Marina",    Center = new Vector3(-386f, 0f, -380f), Radius =  84f },
            new DistrictZone { Id = "yavuzselim_fuar", TitleTr = "Güneydoğu Yaka · Fuar & Festival Meydanı",TitleEn = "Southeast Shore · Fair & Festival",    Center = new Vector3( 384f, 0f, -376f), Radius =  82f },
            new DistrictZone { Id = "ist_bridge",      TitleTr = "Kuzeyyaka · Göksu Köprüsü",               TitleEn = "Kuzeyyaka · Göksu Bridge",             Center = new Vector3(-660f, 0f,    0f), Radius =  96f },
            new DistrictZone { Id = "ist_uskudar",     TitleTr = "Sazlık Sahili · Fener Adacığı",           TitleEn = "Sazlık Shore · Lantern Islet",         Center = new Vector3(-550f, 0f, -170f), Radius =  84f },
            new DistrictZone { Id = "ist_kadikoy",     TitleTr = "Yelkenli · Tunç Boğa Meydanı",            TitleEn = "Yelkenli · Bronze Bull Square",        Center = new Vector3(-530f, 0f,  210f), Radius =  84f },
            new DistrictZone { Id = "ist_galata",      TitleTr = "Batı Yaka · Gözcü Kulesi & Çarşı",        TitleEn = "West Shore · Watchtower & Promenade",  Center = new Vector3(-855f, 0f,  195f), Radius =  92f },
            new DistrictZone { Id = "ist_sultanahmet", TitleTr = "Batı Yaka · Eski Meydan",                 TitleEn = "West Shore · Old Historic Square",     Center = new Vector3(-855f, 0f, -195f), Radius =  82f },
            new DistrictZone { Id = "ist_moda",        TitleTr = "Yelkenli · Kumsal Sahili & Tarihi İskele",TitleEn = "Yelkenli · Kumsal Waterfront & Pier",  Center = new Vector3(-552f, 0f,  280f), Radius =  74f },
            new DistrictZone { Id = "ist_besiktas",    TitleTr = "Martı Limanı · Sahil Meydanı & Çarşı",    TitleEn = "Martı Harbor · Waterfront Square",     Center = new Vector3(-805f, 0f,  100f), Radius =  76f },
            new DistrictZone { Id = "ist_kapalicarsi", TitleTr = "Batı Yaka · Tarihi Kemerli Çarşı",        TitleEn = "West Shore · Historic Arched Bazaar",  Center = new Vector3(-938f, 0f, -195f), Radius =  74f }
        };

        private const string PbrTexRoot = "OurWorldTheme/Textures/";
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private readonly List<Material> _mats = new List<Material>(96);
        private readonly Dictionary<string, Material> _tiledMatCache = new Dictionary<string, Material>(64);
        private readonly List<Texture2D> _textures = new List<Texture2D>(24);
        private readonly List<Mesh> _meshes = new List<Mesh>(8);
        private readonly List<Transform> _flags = new List<Transform>(10);
        private readonly List<Transform> _fountainJets = new List<Transform>(8);
        private readonly List<(GameObject root, Vector3 center)> _culledDistrictRoots = new List<(GameObject, Vector3)>(8);

        // Shared PBR materials
        private Material _asphaltMat;
        private Material _laneWhiteMat;
        private Material _sidewalkMat;
        private Material _plazaTravertineMat;
        private Material _parkGrassMat;
        private Material _joggingTrackMat;
        private Material _stoneFortressMat;
        private Material _stoneDarkMat;
        private Material _roofTileMat;
        private Material _mosqueDomeMat;
        private Material _glassBlueMat;
        private Material _windowLitMat;
        private Material _woodMat;
        private Material _darkMetalMat;
        private Material _whiteTrimMat;
        private Material _metroRedMat;
        private Material _istanbulBlueMat;
        private Material _turkishRedMat;
        private Material _goldAccentMat;
        private Material _waterBlueMat, _basinWater;
        private Material _pineMat;
        private Material _planeLeafMat;
        private Material _trunkMat;
        private Material _sandMat;
        private Material _lampBulbMat;
        private Material[] _plasterPalette;
        private Material[] _canopyPalette;
        private Material[] _producePalette;

        private string _currentDistrictId = "hamidiye";
        private float _districtCheckTimer = 1.5f;
        private float _lastDistrictToastTime = -20f;
        private float _lastInteractTime = -5f;
        private bool _subscribed;

        public string CurrentDistrictId => _currentDistrictId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_SultanbeyliDistricts");
            go.AddComponent<KuzeyyakaDistrictsBuilder>();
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

        private void Start()
        {
            BuildMaterials();

            Transform worldRoot = new GameObject("Sultanbeyli_6_Districts_World").transform;
            worldRoot.SetParent(transform, false);

            // Connect Hamidiye cleanly to all 6 surrounding neighborhoods with drivable roads
            BuildConnectingBoulevardNetwork(worldRoot);

            // Build all 6 authentic Sultanbeyli districts under distance-culled roots for 60 FPS Android performance!
            Transform MakeDistRoot(string name, Vector3 center)
            {
                GameObject dGo = new GameObject(name);
                dGo.transform.SetParent(worldRoot, false);
                _culledDistrictRoots.Add((dGo, center));
                return dGo.transform;
            }
            BuildAbdurrahmangaziDistrict(MakeDistRoot("Dist_Abdurrahmangazi", new Vector3( 180f, 0f,  195f)));
            BuildMehmetAkifDistrict(MakeDistRoot("Dist_MehmetAkif",           new Vector3(  -6f, 0f,  285f)));
            BuildHasanpasaDistrict(MakeDistRoot("Dist_Hasanpasa",             new Vector3(-185f, 0f,  195f)));
            BuildBattalgaziDistrict(MakeDistRoot("Dist_Battalgazi",           new Vector3(-185f, 0f, -185f)));
            BuildMimarSinanDistrict(MakeDistRoot("Dist_MimarSinan",           new Vector3( -52f, 0f, -282f)));
            BuildTurgutReisAndAydosCastleDistrict(MakeDistRoot("Dist_TurgutReis", new Vector3( 238f, 0f, -138f)));
            BuildDistrictHeroBlenderProps(worldRoot);

            // Immediately distance-cull far districts on frame 1 so Android doesn't render all 6 outer districts at launch
            if (PlayerModeController.Instance != null)
            {
                Vector3 p0 = PlayerModeController.Instance.ActiveWorldPosition;
                bool isAnd0 = Application.platform == RuntimePlatform.Android;
                bool isLow0 = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
                float r0 = isAnd0 ? (isLow0 ? 175f : 225f) : 350f;
                float r0Sq = r0 * r0;
                for (int i = 0; i < _culledDistrictRoots.Count; i++)
                {
                    var d = _culledDistrictRoots[i];
                    if (d.root == null) continue;
                    float dx = p0.x - d.center.x;
                    float dz = p0.z - d.center.z;
                    d.root.SetActive((dx * dx + dz * dz) <= r0Sq);
                }
            }

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleDistrictInteracted;
                PlayerModeController.Instance.RefreshInteractablesCache();
                _subscribed = true;
            }

            Debug.Log("[KuzeyyakaDistrictsBuilder] Built 6 authentic neighboring Kuzeyyaka districts (Büyük Meydan, Rüzgarlı, Zeytinlik, Taşköprü, Defne, Fenerburnu & Fener Kalesi) + connecting boulevards.");
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleDistrictInteracted;
            }
            for (int i = 0; i < _mats.Count; i++)
            {
                if (_mats[i] != null) Destroy(_mats[i]);
            }
            for (int i = 0; i < _textures.Count; i++)
            {
                if (_textures[i] != null) Destroy(_textures[i]);
            }
            for (int i = 0; i < _meshes.Count; i++)
            {
                if (_meshes[i] != null) Destroy(_meshes[i]);
            }
            _mats.Clear();
            _tiledMatCache.Clear();
            _textures.Clear();
            _meshes.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerModeController mode = PlayerModeController.Instance;
            Vector3 p = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
            const float propAnimRadiusSq = 90f * 90f;

            // Animate waving flags & plaza fountain jets only within 90m of the player (throttled to 30 Hz)
            if ((Time.frameCount & 1) == 0)
            {
                float wind = 0.6f + IslandLivingSoundscape.WindStrength01 * 1.4f;
                for (int i = 0; i < _flags.Count; i++)
                {
                    Transform f = _flags[i];
                    if (f == null || !f.gameObject.activeInHierarchy) continue;
                    if ((f.position - p).sqrMagnitude > propAnimRadiusSq) continue;
                    float sway = Mathf.Sin(Time.time * (2.8f + wind) + i * 1.3f) * (8f * wind);
                    f.localRotation = Quaternion.Euler(0f, sway, Mathf.Sin(Time.time * 4.2f + i) * 3f);
                }

                for (int i = 0; i < _fountainJets.Count; i++)
                {
                    Transform j = _fountainJets[i];
                    if (j == null || !j.gameObject.activeInHierarchy) continue;
                    if ((j.position - p).sqrMagnitude > propAnimRadiusSq) continue;
                    Vector3 sc = j.localScale;
                    // The short tap streams must stay attached to their spouts.
                    if (sc.x < .05f)
                        sc.x = sc.z = .036f + Mathf.Sin(Time.time * 9f + i) * .004f;
                    else
                        sc.y = 1.05f + Mathf.Sin(Time.time * 4.6f + i * 1.1f) * 0.16f;
                    j.localScale = sc;
                }
            }

            // Live GTA/Forza-style Neighborhood Transition Banner Tracker + Per-District Distance Culling
            _districtCheckTimer -= dt;
            if (_districtCheckTimer > 0f) return;
            _districtCheckTimer = 0.65f;

            if (mode == null) return;

            bool isLow = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            float distCullR = isLow ? 185f : 235f;
            for (int i = 0; i < _culledDistrictRoots.Count; i++)
            {
                var d = _culledDistrictRoots[i];
                if (d.root == null) continue;
                bool show = SoftCull.Show(d.root, d.center, mode.ViewDistanceSq(d.center), distCullR);
                if (d.root.activeSelf != show) d.root.SetActive(show);
            }

            if (mode.IsModalLocked) return;
            string detected = ResolveDistrictAt(p, out DistrictZone matched);
            if (!string.IsNullOrEmpty(detected) && detected != _currentDistrictId)
            {
                _currentDistrictId = detected;
                if (Time.time - _lastDistrictToastTime >= 7.0f)
                {
                    _lastDistrictToastTime = Time.time;
                    bool en = LocalizationService.IsEnglish;
                    string label = en ? matched.TitleEn : matched.TitleTr;
                    mode.RaiseStatusMessage($"📍 {label}");
                    GameFeelAudio.PlayUiClick();
                }
            }
        }

        private static string ResolveDistrictAt(Vector3 pos, out DistrictZone matched)
        {
            matched = default;
            float bestDistSq = float.MaxValue;
            string bestId = null;
            for (int i = 0; i < DistrictZones.Length; i++)
            {
                DistrictZone z = DistrictZones[i];
                float dx = pos.x - z.Center.x;
                float dz = pos.z - z.Center.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= z.Radius * z.Radius && dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestId = z.Id;
                    matched = z;
                }
            }
            return bestId;
        }

        // =====================================================================
        // MATERIALS (POLY HAVEN CC0 PBR ALBEDO + NORMAL MAPS · 0 MB EXTRA!)
        // =====================================================================
        private Material CreateMat(
            Shader sh,
            string name,
            Color col,
            float smoothness = 0.22f,
            float metallic = 0f,
            Color? emission = null,
            string pbrPrefix = null,
            float bumpScale = 0.85f)
        {
            Material m = new Material(sh) { name = name, enableInstancing = true };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, col);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metallic);
            if (emission.HasValue && m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, emission.Value);
            }

            if (!string.IsNullOrEmpty(pbrPrefix))
            {
                Texture2D alb = Resources.Load<Texture2D>(PbrTexRoot + pbrPrefix + "_albedo");
                Texture2D nor = Resources.Load<Texture2D>(PbrTexRoot + pbrPrefix + "_normal");
                if (alb != null)
                {
                    if (m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, alb);
                    if (m.HasProperty(MainTexId)) m.SetTexture(MainTexId, alb);
                }
                if (nor != null && m.HasProperty(BumpMapId))
                {
                    m.SetTexture(BumpMapId, nor);
                    m.EnableKeyword("_NORMALMAP");
                    if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, bumpScale);
                }
            }

            _mats.Add(m);
            return WorldSurface.Adapt(m);
        }

        /// <summary>Few repeat counts keep the material count low, close enough together that stones stay square.</summary>
        private static int RepeatBucket(int n)
        {
            int best = 1;
            foreach (int b in new[] { 1, 2, 3, 4, 6, 8, 12, 16, 24 })
                if (Mathf.Abs(b - n) < Mathf.Abs(best - n)) best = b;
            return best;
        }

        private Material GetWorldTiledMaterial(Material baseMat, Vector3 scale)
        {
            if (baseMat == null || !baseMat.HasProperty(BaseMapId) || baseMat.GetTexture(BaseMapId) == null)
            {
                return baseMat;
            }

            // Determine clean world-space repeat density based on material role (bucketed to preserve SRP Batcher!)
            float tileMeters = 4.2f;
            string n = baseMat.name;
            if (n.Contains("Asphalt")) tileMeters = 6.5f;
            else if (n.Contains("Plaza")) tileMeters = 3.0f;      // real size of the slabs in gr_paving
            else if (n.Contains("Sidewalk")) tileMeters = 2.5f;
            else if (n.Contains("Grass")) tileMeters = 8.0f;
            else if (n.Contains("Plaster")) tileMeters = 5.5f;
            else if (n.Contains("Wood")) tileMeters = 2.6f;
            else if (n.Contains("RoofTile")) tileMeters = 3.2f;
            else if (n.Contains("Fortress") || n.Contains("Stone")) tileMeters = 3.0f;

            // For vertical walls (height > depth or width), tile across width x height; for slabs, width x depth
            bool isWall = scale.y > Mathf.Min(scale.x, scale.z) * 1.4f && scale.y > 1.2f;
            float spanU = isWall ? Mathf.Max(scale.x, scale.z) : scale.x;
            float spanV = isWall ? scale.y : scale.z;

            int tx = Mathf.Clamp(Mathf.RoundToInt(spanU / tileMeters), 1, 24);
            int ty = Mathf.Clamp(Mathf.RoundToInt(spanV / tileMeters), 1, 24);
            if (Application.platform == RuntimePlatform.Android)
            {
                // Quantize UV repeat buckets on Android so GPU Instancing & SRP Batcher merge 5x more walls/roads!
                tx = RepeatBucket(tx);
                ty = RepeatBucket(ty);
            }
            if (tx == 1 && ty == 1) return baseMat;

            string key = $"{baseMat.name}_{tx}x{ty}";
            if (_tiledMatCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material clone = new Material(baseMat) { name = key, enableInstancing = true };
            Vector2 tiling = new Vector2(tx, ty);
            if (clone.HasProperty(BaseMapId)) clone.SetTextureScale(BaseMapId, tiling);
            if (clone.HasProperty(MainTexId)) clone.SetTextureScale(MainTexId, tiling);
            if (clone.HasProperty(BumpMapId)) clone.SetTextureScale(BumpMapId, tiling);
            _tiledMatCache[key] = clone;
            _mats.Add(clone);
            return clone;
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (lit == null) return;

            _asphaltMat         = CreateMat(lit, "MAT_Dist_Asphalt",          new Color(0.76f, 0.78f, 0.80f), 0.28f, 0.02f, null, "ph_asphalt",     0.85f);
            _laneWhiteMat       = CreateMat(lit, "MAT_Dist_LaneMark",         new Color(0.93f, 0.93f, 0.91f), 0.16f);
            _sidewalkMat        = CreateMat(lit, "MAT_Dist_Sidewalk_Parke",   new Color(0.97f, 0.95f, 0.94f), 0.18f, 0.00f, null, "hamidiye_kilitparke_red", 0.80f);
            _plazaTravertineMat = CreateMat(lit, "MAT_Dist_Plaza_Travertine", new Color(0.98f, 0.96f, 0.92f), 0.28f, 0.00f, null, "gr_paving", 0.85f);
            _parkGrassMat       = CreateMat(lit, "MAT_Dist_Park_Grass",       new Color(0.80f, 0.92f, 0.72f), 0.12f, 0.00f, null, "ph_grass",       0.85f);
            _joggingTrackMat    = CreateMat(lit, "MAT_Dist_Track",            new Color(0.78f, 0.34f, 0.26f), 0.24f, 0.00f, null, "ph_asphalt",     0.45f);
            _stoneFortressMat   = CreateMat(lit, "MAT_Dist_Fortress_Stone",   new Color(0.92f, 0.89f, 0.84f), 0.14f, 0.00f, null, "gr_ashlar", 1.05f);
            _stoneDarkMat       = CreateMat(lit, "MAT_Dist_StoneDark",        new Color(0.68f, 0.66f, 0.63f), 0.16f, 0.00f, null, "gr_ashlar", 1.05f);
            _roofTileMat        = CreateMat(lit, "MAT_Dist_RoofTile_Kiremit", new Color(0.92f, 0.68f, 0.56f), 0.24f, 0.00f, null, "ph_rooftiles",   1.15f);
            _mosqueDomeMat      = CreateMat(lit, "MAT_Dist_MosqueDome",       new Color(0.58f, 0.62f, 0.67f), 0.52f, 0.42f);
            _glassBlueMat       = CreateMat(lit, "MAT_Dist_Glass",            new Color(0.18f, 0.42f, 0.62f), 0.92f, 0.34f);
            _windowLitMat       = CreateMat(lit, "MAT_Dist_WindowGlass",      new Color(0.20f, 0.32f, 0.46f), 0.88f, 0.24f);
            _woodMat            = CreateMat(lit, "MAT_Dist_Wood_Pergola",     new Color(0.84f, 0.68f, 0.52f), 0.26f, 0.00f, null, "ph_woodplanks",  0.95f);
            _darkMetalMat       = CreateMat(lit, "MAT_Dist_DarkMetal",        new Color(0.17f, 0.19f, 0.23f), 0.62f, 0.72f);
            _whiteTrimMat       = CreateMat(lit, "MAT_Dist_WhiteTrim",        new Color(0.95f, 0.94f, 0.91f), 0.26f, 0.00f, null, "ph_plaster",     0.45f);
            _metroRedMat        = CreateMat(lit, "MAT_Dist_MetroRed",         new Color(0.84f, 0.14f, 0.16f), 0.52f, 0.18f);
            _istanbulBlueMat    = CreateMat(lit, "MAT_Dist_IstanbulBlue",     new Color(0.10f, 0.34f, 0.68f), 0.46f, 0.14f);
            _turkishRedMat      = CreateMat(lit, "MAT_Dist_TurkishRed",       new Color(0.86f, 0.08f, 0.12f), 0.22f);
            _goldAccentMat      = CreateMat(lit, "MAT_Dist_Gold",             new Color(0.92f, 0.74f, 0.24f), 0.82f, 0.78f);
            _basinWater = CreateMat(Resources.Load<Shader>("ClearPoolSurface") ?? lit, "Basin", Color.cyan);
            _basinWater.SetVector("_Size", new Vector4(1.5f, .45f, 0, 1));
            _basinWater.SetFloat("_Depth", .13f);
            _waterBlueMat = CreateMat(Resources.Load<Shader>("FountainFlow") ?? lit, "MAT_Dist_FountainWater",    new Color(0.22f, 0.72f, 0.92f), 0.92f, 0.10f, new Color(0.08f, 0.26f, 0.36f));
            _pineMat            = CreateMat(lit, "MAT_Dist_PineLeaf",         new Color(0.16f, 0.38f, 0.20f), 0.14f);
            _planeLeafMat       = CreateMat(lit, "MAT_Dist_PlaneLeaf",        new Color(0.26f, 0.52f, 0.22f), 0.16f);
            _trunkMat           = CreateMat(lit, "MAT_Dist_Trunk",            new Color(0.58f, 0.46f, 0.34f), 0.14f, 0.00f, null, "ph_woodplanks",  0.85f);
            _sandMat            = CreateMat(lit, "MAT_Dist_Sandbox_Sand",     new Color(0.96f, 0.92f, 0.82f), 0.14f, 0.00f, null, "ph_sand",        0.80f);
            _lampBulbMat        = CreateMat(lit, "MAT_Dist_LampBulb",         new Color(1.0f, 0.90f, 0.64f), 0.5f, 0f, new Color(1.0f, 0.84f, 0.46f) * 1.4f);

            // Warm authentic Sultanbeyli apartment facade stucco plaster (with real PolyHaven Plaster Albedo + Normal Map!)
            _plasterPalette = new[]
            {
                CreateMat(lit, "MAT_Dist_Plaster_Cream",     new Color(0.96f, 0.92f, 0.84f), 0.16f, 0f, null, "ph_plaster", 0.68f),
                CreateMat(lit, "MAT_Dist_Plaster_Apricot",   new Color(0.95f, 0.80f, 0.66f), 0.16f, 0f, null, "ph_plaster", 0.68f),
                CreateMat(lit, "MAT_Dist_Plaster_Terracotta",new Color(0.88f, 0.62f, 0.50f), 0.16f, 0f, null, "ph_plaster", 0.68f),
                CreateMat(lit, "MAT_Dist_Plaster_Sage",      new Color(0.80f, 0.87f, 0.79f), 0.16f, 0f, null, "ph_plaster", 0.68f),
                CreateMat(lit, "MAT_Dist_Plaster_SkyGrey",   new Color(0.82f, 0.85f, 0.89f), 0.18f, 0f, null, "ph_plaster", 0.62f),
                CreateMat(lit, "MAT_Dist_Plaster_Anthracite",new Color(0.42f, 0.45f, 0.50f), 0.24f, 0f, null, "ph_plaster", 0.58f)
            };

            _canopyPalette = new[]
            {
                CreateMat(lit, "MAT_Dist_Canopy_Red",    new Color(0.84f, 0.22f, 0.20f), 0.18f),
                CreateMat(lit, "MAT_Dist_Canopy_Orange", new Color(0.94f, 0.52f, 0.14f), 0.18f),
                CreateMat(lit, "MAT_Dist_Canopy_Blue",   new Color(0.18f, 0.46f, 0.82f), 0.18f),
                CreateMat(lit, "MAT_Dist_Canopy_Green",  new Color(0.18f, 0.60f, 0.34f), 0.18f),
                CreateMat(lit, "MAT_Dist_Canopy_Yellow", new Color(0.94f, 0.76f, 0.16f), 0.18f)
            };

            _producePalette = new[]
            {
                CreateMat(lit, "MAT_Dist_Prod_Tomato", new Color(0.88f, 0.18f, 0.14f), 0.38f),
                CreateMat(lit, "MAT_Dist_Prod_Orange", new Color(0.96f, 0.54f, 0.08f), 0.36f),
                CreateMat(lit, "MAT_Dist_Prod_Apple",  new Color(0.34f, 0.76f, 0.22f), 0.42f),
                CreateMat(lit, "MAT_Dist_Prod_Lemon",  new Color(0.96f, 0.86f, 0.18f), 0.36f)
            };
        }

        // =====================================================================
        // CONNECTING SULTANBEYLİ BOULEVARD & RING ROAD NETWORK
        // =====================================================================
        private void BuildConnectingBoulevardNetwork(Transform root)
        {
            Transform roadRoot = new GameObject("Sultanbeyli_Connecting_Boulevards").transform;
            roadRoot.SetParent(root, false);

            // 1. Fatih Bulvarı North Extension (Havadis Z=186 -> Mehmet Akif Z=276)
            BuildRoadSegment(roadRoot, "Road_FatihBlvd_North", new Vector3(-6f, 0f, 232f), 11.5f, 88f, alongZ: true);

            // 7. Kadife Sk. -> Battalgazi Bosna Bulvarı (X=-186 -> X=-64 along Z=-186)
            BuildRoadSegment(roadRoot, "Road_BosnaBlvd_East", new Vector3(-159f, 0f, -186f), 11.0f, 14f, alongZ: false);

            // 8. Kadife Sk. -> Mimar Sinan South Connector (X=-52, Z=-262 -> Z=-186)
            BuildRoadSegment(roadRoot, "Road_MimarSinan_North", new Vector3(-52f, 0f, -237f), 10.5f, 50f, alongZ: true);

            // 9. Aydos Çiftlik -> Turgut Reis SE Boulevard (X=214, Z=-148 -> Z=-46)
            BuildRoadSegment(roadRoot, "Road_TurgutReis_North", new Vector3(214f, 0f, -97f), 10.5f, 102f, alongZ: true);

            // 10. Turgut Reis -> Hamidiye East Connector (X=146 -> X=214 along Z=-148, clear of Shooting Range X<=140!)
            BuildRoadSegment(roadRoot, "Road_Demokrasi_West", new Vector3(172f, 0f, -148f), 10.5f, 40f, alongZ: false);
        }

        // =====================================================================
        // DISTRICT 1: ABDURRAHMANGAZİ MAHALLESİ (NE · +180, +195)
        // Sultanbeyli Kent Meydanı · Belediye Binası · Abdurrahmangazi Merkez Camii
        // =====================================================================
        private void BuildAbdurrahmangaziDistrict(Transform root)
        {
            Transform d = new GameObject("District_01_Abdurrahmangazi").transform;
            d.SetParent(root, false);

            // Neighborhood Welcome Arch at West Entry
            BuildWelcomeArch(d, new Vector3(144f, 0f, 186f), 90f, "ABDURRAHMANGAZİ MAH.", "KUZEYYAKA KENT MEYDANI", AccBlue);

            // Main Boulevard & Central Pedestrian Kent Meydanı Plaza
            BuildRoadSegment(d, "Road_Abdurrahman_Main", new Vector3(189f, 0f, 174f), 10.5f, 74f, alongZ: false);
            BuildSlab(d, "Abdurrahman_KentMeydani_Plaza", new Vector3(180f, 0.068f, 198f), new Vector3(54f, 0.10f, 36f), _plazaTravertineMat, solid: true);

            // Illuminated Central Tiered Marble Fountain at (180, 196)
            BuildPlazaFountain(d, new Vector3(180f, 0.10f, 196f), radius: 4.4f);

            // Sultanbeyli Belediyesi Modern 4-Story Civic Building (180, 224)
            BuildCivicHall(d, new Vector3(180f, 0.05f, 224f), 180f, "KUZEYYAKA BELEDİYESİ", "T.C. KUZEYYAKA");
            BuildFlagpole(d, new Vector3(167f, 0.10f, 213f), 8.2f);
            BuildFlagpole(d, new Vector3(193f, 0.10f, 213f), 8.2f);

            // Abdurrahmangazi Merkez Camii (218, 198) + Interactive Şadırvan
            BuildOttomanMosque(d, new Vector3(218f, 0.05f, 198f), -90f, "ABDURRAHMANGAZİ MERKEZ CAMİİ");
            BuildInteractiveFountain(d, new Vector3(204f, 0.10f, 198f), -90f,
                "district_abdurrahman_fountain", "Şadırvandan Su İç (Ücretsiz)", "Drink Cold Fountain Water (Free)");

            // Interactive Meydan Çay & Simit Köşkü (158, 188)
            BuildInteractiveKiosk(d, new Vector3(155f, 0.10f, 188f), 90f,
                "MEYDAN ÇAY & SİMİT", AccRed,
                "district_abdurrahman_tea", "Taze Çay & Çıtır Simit Al (15 ₺)", "Buy Hot Tea & Simit (15 ₺)");

            // Surrounding 4–5 Story Istanbul Residential & Commercial Apartment Blocks
            BuildIstanbulApartment(d, new Vector3(148f, 0f, 216f),   0f, 14f, 14.5f, 11f, 0, "ECZANE");
            BuildIstanbulApartment(d, new Vector3(164.4f, 0f, 160.2f), 270f, 15f, 12.5f, 11f, 1, "KUYUMCU");
            BuildIstanbulApartment(d, new Vector3(180f, 0f, 158f),   0f, 16f, 15.0f, 11f, 2, "MEYDAN KAFE");
            BuildIstanbulApartment(d, new Vector3(206f, 0f, 158f),   0f, 14f, 13.0f, 11f, 3, "BÖREKÇİ");
            BuildIstanbulApartment(d, new Vector3(212f, 0f, 224f), 180f, 15f, 14.0f, 11f, 4, "SULTAN MARKET");

            // Park Benches (Sittable!), Plane Trees & Night Streetlamps
            BuildSittableBench(d, new Vector3(170f, 0.10f, 196f),  90f, "abdurrahman_0");
            BuildSittableBench(d, new Vector3(190f, 0.10f, 196f), -90f, "abdurrahman_1");
            BuildSittableBench(d, new Vector3(180f, 0.10f, 184f),   0f, "abdurrahman_2");
            BuildSittableBench(d, new Vector3(180f, 0.10f, 208f), 180f, "abdurrahman_3");

            Vector3[] trees = { new(161f, 0.1f, 206f), new(199f, 0.1f, 206f), new(162f, 0.1f, 182f), new(198f, 0.1f, 182f), new(202f, 0.1f, 168f) };
            for (int i = 0; i < trees.Length; i++) BuildPlaneTree(d, trees[i], 1.0f + (i % 2) * 0.18f);

            BuildStreetLamp(d, new Vector3(165f, 0.1f, 181f));
            BuildStreetLamp(d, new Vector3(195f, 0.1f, 181f));
            BuildStreetLamp(d, new Vector3(180f, 0.1f, 211f));
            BuildStreetLamp(d, new Vector3(205.4f, 0.1f, 194.6f));
        }

        // =====================================================================
        // DISTRICT 2: MEHMET AKİF MAHALLESİ (N · -6, +285)
        // M5 Sultanbeyli Metro · Erdoğan Caddesi Çarşı · Mehmet Akif Ersoy İlkokulu
        // =====================================================================
        private void BuildMehmetAkifDistrict(Transform root)
        {
            Transform d = new GameObject("District_02_MehmetAkif").transform;
            d.SetParent(root, false);

            BuildWelcomeArch(d, new Vector3(-6f, 0f, 244f), 0f, "MEHMET AKİF MAH.", "ADA BULVARI & M5 METRO", AccRed);

            // Erdoğan Caddesi East-West Commercial Avenue + North Spine
            BuildRoadSegment(d, "Road_ErdoganCd_Main", new Vector3(-6f, 0f, 276f), 11.0f, 108f, alongZ: false);
            // Square and pavements lie on both sides of the boulevard, not across it
            foreach (float side in new[] { -1f, 1f })
            {
                BuildSlab(d, "MehmetAkif_Metro_Plaza", new Vector3(-6f + side * 12.5f, 0.068f, 258f), new Vector3(13f, 0.10f, 18f), _plazaTravertineMat, solid: true);
                BuildSlab(d, "ErdoganCd_Sidewalk_North", new Vector3(-6f + side * 29.25f, 0.05f, 284f), new Vector3(47.5f, 0.10f, 5.5f), _sidewalkMat, solid: true);
                BuildSlab(d, "ErdoganCd_Sidewalk_South", new Vector3(-6f + side * 29.5f, 0.05f, 268f), new Vector3(47f, 0.10f, 5.5f), _sidewalkMat, solid: true);
            }

            // Iconic M5 Sultanbeyli Metro Station Entrance + Red-White 'M' Totem + IETT Bus Stop
            BuildMetroStationEntrance(d, new Vector3(-24f, 0.10f, 256f), 0f, "M5 KUZEYYAKA METROSU");
            BuildBusStopShelter(d, new Vector3(-26f, 0.10f, 267f), 0f, "ADA HATTI · KUZEYYAKA MERKEZ");

            // Erdoğan Caddesi Retail Apartments & Interactive Stone Bakery / Pastane!
            BuildIstanbulApartment(d, new Vector3(-44f, 0f, 294f), 180f, 15f, 13.5f, 11f, 1, "KIRTASİYE");
            BuildIstanbulApartment(d, new Vector3(-24f, 0f, 294f), 180f, 16f, 15.0f, 11f, 0, "MEHMET AKİF PASTANE");
            BuildIstanbulApartment(d, new Vector3( 10f, 0f, 294f), 180f, 15f, 14.0f, 11f, 4, "NÖBETÇİ ECZANE");
            BuildIstanbulApartment(d, new Vector3(-42f, 0f, 254f),   0f, 15f, 12.5f, 11f, 2, "ERDOĞAN KAFE");
            BuildIstanbulApartment(d, new Vector3( 28f, 0f, 258f),   0f, 16f, 14.0f, 11f, 3, "FATİH MANAV");

            // Interactive Pastane Counter outside Mehmet Akif Pastane
            BuildInteractiveKiosk(d, new Vector3(-24f, 0.10f, 285.5f), 180f,
                "TAZE POĞAÇA & BÖREK", AccOrange,
                "district_mehmetakif_bakery", "Sıcak Poğaça Paketi Al (25 ₺ · Çantaya)", "Buy Warm Pastry Pack (25 ₺ · Backpack)");

            // Mehmet Akif Ersoy İlkokulu (+24, +316) with Schoolyard, Flagpole & Basketball Hoop!
            BuildTurkishSchool(d, new Vector3(24f, 0.05f, 318f), 180f, "MEHMET AKİF ERSOY İLKOKULU");
            BuildSlab(d, "MehmetAkif_Schoolyard_Parke", new Vector3(24f, 0.05f, 304f), new Vector3(28f, 0.10f, 18f), _sidewalkMat, solid: true);
            BuildFlagpole(d, new Vector3(13f, 0.10f, 306f), 7.5f);
            BuildMiniBasketballHoop(d, new Vector3(34f, 0.10f, 304f), -90f);

            BuildSittableBench(d, new Vector3(-16f, 0.10f, 261f), 0f, "mehmetakif_0");
            BuildSittableBench(d, new Vector3(  4f, 0.10f, 261f), 0f, "mehmetakif_1");
            BuildSittableBench(d, new Vector3( 21f, 0.10f, 298f), 0f, "mehmetakif_2");

            Vector3[] trees = { new(-34f, 0.1f, 267f), new(14f, 0.1f, 267f), new(38f, 0.1f, 285f), new(-52f, 0.1f, 285f), new(10f, 0.1f, 310f) };
            for (int i = 0; i < trees.Length; i++) BuildPlaneTree(d, trees[i], 0.96f + (i % 2) * 0.16f);

            BuildStreetLamp(d, new Vector3(-26f, 0.1f, 270f));
            BuildStreetLamp(d, new Vector3(  8f, 0.1f, 270f));
            BuildStreetLamp(d, new Vector3(  2f, 0.1f, 250f));
            BuildStreetLamp(d, new Vector3( 24f, 0.1f, 295f));
        }

        // =====================================================================
        // DISTRICT 3: HASANPAŞA MAHALLESİ (NW · -185, +195)
        // M5 Hasanpaşa Metro · Hasanpaşa Millet Parkı · Kentsel Dönüşüm Konutları
        // =====================================================================
        private void BuildHasanpasaDistrict(Transform root)
        {
            Transform d = new GameObject("District_03_Hasanpasa").transform;
            d.SetParent(root, false);

            BuildWelcomeArch(d, new Vector3(-148f, 0f, 186f), -90f, "HASANPAŞA MAH.", "MİLLET PARKI & M5 METRO", AccGreen);

            BuildRoadSegment(d, "Road_HasanpasaBlvd", new Vector3(-185f, 0f, 184f), 10.5f, 92f, alongZ: false);
            BuildSlab(d, "Hasanpasa_Metro_Plaza", new Vector3(-158f, 0.068f, 174f), new Vector3(24f, 0.10f, 16f), _plazaTravertineMat, solid: true);

            // Second M5 Metro Station (Hasanpaşa)
            BuildMetroStationEntrance(d, new Vector3(-158f, 0.10f, 171f), 0f, "M5 HASANPAŞA İSTASYONU");

            // Hasanpaşa Millet Parkı (-185, +208): Green Lawn + Rubberized Jogging Track + Fitness + Playground + Pergolas!
            BuildSlab(d, "Hasanpasa_Park_Lawn", new Vector3(-185f, 0.04f, 208f), new Vector3(48f, 0.08f, 34f), _parkGrassMat, solid: true);
            // Terracotta jogging track perimeter strips (non-overlapping corners cleanly above park lawn Y=0.08)
            BuildSlab(d, "Hasanpasa_Track_N", new Vector3(-185f, 0.088f, 222f), new Vector3(42.8f, 0.036f, 2.8f), _joggingTrackMat, solid: true);
            BuildSlab(d, "Hasanpasa_Track_S", new Vector3(-185f, 0.088f, 194f), new Vector3(42.8f, 0.036f, 2.8f), _joggingTrackMat, solid: true);
            BuildSlab(d, "Hasanpasa_Track_W", new Vector3(-205f, 0.088f, 208f), new Vector3(2.8f, 0.036f, 25.2f), _joggingTrackMat, solid: true);
            BuildSlab(d, "Hasanpasa_Track_E", new Vector3(-165f, 0.088f, 208f), new Vector3(2.8f, 0.036f, 25.2f), _joggingTrackMat, solid: true);

            // Kids' Playground & Outdoor Fitness Equipment inside Millet Parkı
            BuildKidsPlayground(d, new Vector3(-192f, 0.08f, 208f));
            BuildOutdoorFitnessArea(d, new Vector3(-174f, 0.08f, 208f));
            BuildWoodenPergola(d, new Vector3(-185f, 0.08f, 198f), 0f, "hasanpasa_p0");

            // Interactive Park Büfesi
            BuildInteractiveKiosk(d, new Vector3(-168f, 0.08f, 194f), 180f,
                "MİLLET PARKI BÜFE", AccBlue,
                "district_hasanpasa_kiosk", "Soğuk Ayran & Meyve Çantası Al (30 ₺)", "Buy Cold Ayran & Fruit Bag (30 ₺)");

            // Modern Urban-Renewal Anthracite & Cream Residence Towers
            BuildIstanbulApartment(d, new Vector3(-220f, 0f, 208f),  90f, 15f, 16.5f, 12f, 5, "HASANPAŞA KONUTLARI");
            BuildIstanbulApartment(d, new Vector3(-214f, 0f, 166f),   0f, 15f, 15.5f, 11f, 0, "FİTNESS & MARKET");
            BuildIstanbulApartment(d, new Vector3(-188f, 0f, 166f),   0f, 16f, 15.0f, 11f, 5, "MİLLET KAFE");
            BuildIstanbulApartment(d, new Vector3(-185f, 0f, 236f), 180f, 18f, 16.0f, 12f, 4, "AYDOS REZİDANS");
            BuildIstanbulApartment(d, new Vector3(-156f, 0f, 224f), -90f, 14f, 14.5f, 11f, 3, "ECZANE");

            BuildSittableBench(d, new Vector3(-176f, 0.08f, 198f),   0f, "hasanpasa_0");
            BuildSittableBench(d, new Vector3(-194f, 0.08f, 198f),   0f, "hasanpasa_1");

            Vector3[] pines = { new(-202f, 0.08f, 218f), new(-168f, 0.08f, 218f), new(-202f, 0.08f, 196f), new(-172f, 0.08f, 174f) };
            for (int i = 0; i < pines.Length; i++) BuildPineTree(d, pines[i], 1.05f + (i % 2) * 0.18f);

            BuildStreetLamp(d, new Vector3(-164f, 0.08f, 190.4f));
            BuildStreetLamp(d, new Vector3(-185f, 0.08f, 190.4f));
            BuildStreetLamp(d, new Vector3(-204f, 0.08f, 190.4f));
            BuildStreetLamp(d, new Vector3(-185f, 0.08f, 216f));
        }

        // =====================================================================
        // DISTRICT 4: BATTALGAZİ MAHALLESİ (SW · -185, -185)
        // Bosna Bulvarı · Battalgazi Semt Pazarı · Sokak Futbolu Sahası · Kültür Merkezi
        // =====================================================================
        private void BuildBattalgaziDistrict(Transform root)
        {
            Transform d = new GameObject("District_04_Battalgazi").transform;
            d.SetParent(root, false);

            BuildWelcomeArch(d, new Vector3(-148f, 0f, -186f), -90f, "BATTALGAZİ MAH.", "BOSNA BULVARI & SEMT PAZARI", AccOrange);

            BuildRoadSegment(d, "Road_BosnaBlvd_Main", new Vector3(-185f, 0f, -170f), 11.0f, 92f, alongZ: false);
            BuildSlab(d, "Battalgazi_Pazar_Plaza", new Vector3(-186f, 0.068f, -186f), new Vector3(44f, 0.10f, 22f), _sidewalkMat, solid: true);

            // Vibrant Battalgazi Semt Pazarı — 8 Colorful Striped Canopies with Produce Crates!
            for (int row = 0; row < 2; row++)
            {
                float z = row == 0 ? -180f : -191f;
                for (int col = 0; col < 4; col++)
                {
                    float x = -202f + col * 10.5f;
                    BuildPazarStall(d, new Vector3(x, 0.10f, z), row == 0 ? 180f : 0f, (row * 4 + col));
                }
            }

            // Interactive Fresh Market Produce Stand right in the heart of Semt Pazarı!
            InteractableTrigger pazarTrig = BuildInvisibleInteractPoint(
                d, "Battalgazi_Pazar_FreshStall", new Vector3(-186f, 0.10f, -185.5f),
                InteractableKind.InspectObject, "district_battalgazi_pazar", 3.4f,
                "Taze Semt Pazarı Meyve Çantası Al (35 ₺ · 3 Porsiyon)",
                "Buy Fresh Bazaar Fruit Bag (35 ₺ · 3 Servings)");
            if (pazarTrig != null)
            {
                BuildSignBoard(d, new Vector3(-186f, 3.95f, -180.0f), 180f, "BATTALGAZİ SEMT PAZARI", "TAZE MEYVE & SEBZE", AccRed);
            }

            // Neighborhood Street Football Mini-Pitch (-164, -206) with REAL Playable StreetFootball + 2 Goals!
            BuildStreetFootballMiniPitch(d, new Vector3(-164f, 0.06f, -206f));

            // Battalgazi Kültür Merkezi & Lively Family Apartments
            BuildCivicHall(d, new Vector3(-216f, 0.05f, -152f), 180f, "BATTALGAZİ KÜLTÜR MERKEZİ", "KÜTÜPHANE & SPOR");
            BuildIstanbulApartment(d, new Vector3(-186f, 0f, -152f), 180f, 16f, 14.0f, 11f, 2, "BOSNA FIRINI");
            BuildIstanbulApartment(d, new Vector3(-163.4f, 0f, -152f), 180f, 15f, 13.5f, 11f, 1, "BERBER & MANAV");
            BuildIstanbulApartment(d, new Vector3(-220f, 0f, -196f),  90f, 15f, 15.0f, 11f, 0, "BATTALGAZİ ÇARŞI");
            BuildIstanbulApartment(d, new Vector3(-196f, 0f, -214f),   0f, 16f, 13.0f, 11f, 3, "GÜL PASTANE");

            BuildSittableBench(d, new Vector3(-174f, 0.10f, -175f), 180f, "battalgazi_0");
            BuildSittableBench(d, new Vector3(-198f, 0.10f, -175f), 180f, "battalgazi_1");

            Vector3[] trees = { new(-212f, 0.1f, -175f), new(-160f, 0.1f, -175f), new(-182f, 0.1f, -208f), new(-146f, 0.1f, -206f) };
            for (int i = 0; i < trees.Length; i++) BuildPlaneTree(d, trees[i], 0.98f);

            BuildStreetLamp(d, new Vector3(-204f, 0.1f, -175f));
            BuildStreetLamp(d, new Vector3(-168f, 0.1f, -175f));
            BuildStreetLamp(d, new Vector3(-164f, 0.1f, -196f));
            BuildStreetLamp(d, new Vector3(-186f, 0.1f, -196f));
        }

        // =====================================================================
        // DISTRICT 5: MİMAR SİNAN MAHALLESİ (S · -52, -282)
        // Mimar Sinan Kültür Parkı · Çocuk Oyun Alanı · Tarihi Çeşme · İlkokul & Mescit
        // =====================================================================
        private void BuildMimarSinanDistrict(Transform root)
        {
            Transform d = new GameObject("District_05_MimarSinan").transform;
            d.SetParent(root, false);

            BuildWelcomeArch(d, new Vector3(-52f, 0f, -242f), 180f, "MİMAR SİNAN MAH.", "KÜLTÜR PARKI & ÇOCUK ALANI", AccBlue);

            BuildRoadSegment(d, "Road_MimarSinanCd", new Vector3(-52f, 0f, -262f), 10.5f, 94f, alongZ: false);

            // Mimar Sinan Kültür Parkı (-52, -286)
            BuildSlab(d, "MimarSinan_Park_Lawn", new Vector3(-47.4f, 0.04f, -286f), new Vector3(32.8f, 0.08f, 34f), _parkGrassMat, solid: true);
            BuildSlab(d, "MimarSinan_Park_Walkway", new Vector3(-52f, 0.07f, -286f), new Vector3(4.5f, 0.04f, 34f), _plazaTravertineMat, solid: true);

            // Full Colorful Kids' Playground + Sandbox + Wooden Pergola!
            BuildKidsPlayground(d, new Vector3(-56f, 0.08f, -282f));
            BuildSandbox(d, new Vector3(-42f, 0.08f, -282f));
            BuildWoodenPergola(d, new Vector3(-42f, 0.08f, -296f), 180f, "mimarsinan_p0");

            // Historic Ottoman Arched Stone Mimar Sinan Çeşmesi (Interactive!)
            BuildInteractiveFountain(d, new Vector3(-52f, 0.08f, -300f), 0f,
                "district_mimarsinan_fountain", "Defne Çeşmesinden Su İç (Ücretsiz)", "Drink from Defne Fountain (Free)");

            // Interactive Maraş Dondurmacısı (Ice Cream Cart!)
            BuildInteractiveKiosk(d, new Vector3(-38f, 0.08f, -271f), 180f,
                "MARAŞ DONDURMACISI", AccOrange,
                "district_mimarsinan_icecream", "Maraş Dondurması Al (20 ₺)", "Buy Maraş Ice Cream (20 ₺)");

            // Mimar Sinan İlkokulu (-88, -284) & Mimar Sinan Mescidi (-14, -290)
            BuildTurkishSchool(d, new Vector3(-88f, 0.05f, -284f), 90f, "MİMAR SİNAN İLKOKULU");
            BuildFlagpole(d, new Vector3(-76f, 0.08f, -274f), 7.2f);
            BuildOttomanMosque(d, new Vector3(-14f, 0.05f, -290f), -90f, "MİMAR SİNAN MESCİDİ", scale: 0.78f);

            // Warm Pastel Family Apartment Blocks
            BuildIstanbulApartment(d, new Vector3(-84f, 0f, -248f), 180f, 15f, 13.0f, 11f, 0, "SİNAN KIRTASİYE");
            BuildIstanbulApartment(d, new Vector3(-22f, 0f, -248f), 180f, 15f, 14.0f, 11f, 1, "MAHALLE FIRINI");
            BuildIstanbulApartment(d, new Vector3(-52f, 0f, -318f),   0f, 17f, 14.5f, 11f, 3, "KÜLTÜR APARTMANI");
            BuildIstanbulApartment(d, new Vector3(-82f, 0f, -316f),   0f, 15f, 13.0f, 11f, 2, "MİMAR MARKET");

            BuildSittableBench(d, new Vector3(-62f, 0.08f, -273f), 180f, "mimarsinan_0");
            BuildSittableBench(d, new Vector3(-46f, 0.08f, -273f), 180f, "mimarsinan_1");
            BuildSittableBench(d, new Vector3(-58f, 0.08f, -296f),   0f, "mimarsinan_2");

            Vector3[] trees = { new(-62f, 0.08f, -277f), new(-34f, 0.08f, -274f), new(-62f, 0.08f, -301f), new(-34f, 0.08f, -298f) };
            for (int i = 0; i < trees.Length; i++) BuildPlaneTree(d, trees[i], 1.05f);

            BuildStreetLamp(d, new Vector3(-62f, 0.08f, -268.5f));
            BuildStreetLamp(d, new Vector3(-36f, 0.08f, -267f));
            BuildStreetLamp(d, new Vector3(-52f, 0.08f, -288f));
        }

        // =====================================================================
        // DISTRICT 6: TURGUT REİS MAHALLESİ & TARİHİ AYDOS KALESİ (SE · +238, -138)
        // Walkable Historic Stone Aydos Fortress · Panoramic Deck · Pine Grove · Fuel Station
        // =====================================================================
        private void BuildTurgutReisAndAydosCastleDistrict(Transform root)
        {
            Transform d = new GameObject("District_06_TurgutReis_AydosKalesi").transform;
            d.SetParent(root, false);

            BuildWelcomeArch(d, new Vector3(214f, 0f, -92f), 180f, "TURGUT REİS MAH.", "TARİHİ AYDOS KALESİ & ORMAN", AccDark);

            BuildRoadSegment(d, "Road_DemokrasiCd", new Vector3(236f, 0f, -148f), 10.5f, 88f, alongZ: false);

            // HISTORIC AYDOS KALESİ (+264, -118) — Iconic Walkable Stepped Stone Fortress!
            BuildHistoricAydosCastle(d, new Vector3(264f, 0f, -118f));

            // Turgut Reis Pine Picnic Grove & Kale Çay Bahçesi (+230, -118)
            BuildSlab(d, "TurgutReis_PineGrove_Lawn", new Vector3(230f, 0.04f, -118f), new Vector3(32f, 0.08f, 34f), _parkGrassMat, solid: true);
            BuildWoodenPergola(d, new Vector3(226f, 0.08f, -124f), 0f, "turgutreis_p0");
            BuildInteractiveKiosk(d, new Vector3(234f, 0.08f, -132f), 180f,
                "AYDOS KALE ÇAY BAHÇESİ", AccGreen,
                "district_turgutreis_tea", "Semaver Çayı & Gözleme Al (30 ₺)", "Buy Samovar Tea & Gözleme (30 ₺)");

            // Turgut Reis Akaryakıt İstasyonu (+214, -166) with REAL working FuelPump!
            BuildDistrictFuelStation(d, new Vector3(214f, 0.05f, -166f));

            // Demokrasi Caddesi Residential Buildings
            BuildIstanbulApartment(d, new Vector3(244f, 0f, -168f), 0f, 15f, 13.5f, 11f, 0, "TURGUT REİS MARKET");
            BuildIstanbulApartment(d, new Vector3(268f, 0f, -168f), 0f, 16f, 14.5f, 11f, 2, "KALE FIRINI");
            BuildIstanbulApartment(d, new Vector3(196f, 0f, -124f), 90f, 14f, 13.0f, 11f, 1, "AYDOS KAFE");
            BuildIstanbulApartment(d, new Vector3(196f, 0f, -164f), 90f, 14f, 12.5f, 11f, 4, "OTO LASTİK");

            BuildSittableBench(d, new Vector3(222f, 0.08f, -112f),  90f, "turgutreis_0");
            BuildSittableBench(d, new Vector3(238f, 0.08f, -112f), -90f, "turgutreis_1");

            // Dense Aydos Pine Grove surrounding the castle hill!
            Vector3[] pines =
            {
                new(220f, 0.08f, -104f), new(232f, 0.08f, -102f), new(244f, 0.08f, -98f),
                new(278f, 0.08f, -98f),  new(284f, 0.08f, -118f), new(280f, 0.08f, -138f),
                new(218f, 0.08f, -134f), new(242f, 0.08f, -134f)
            };
            for (int i = 0; i < pines.Length; i++) BuildPineTree(d, pines[i], 1.15f + (i % 3) * 0.22f);

            BuildStreetLamp(d, new Vector3(224f, 0.08f, -142f));
            BuildStreetLamp(d, new Vector3(250f, 0.08f, -142f));
            BuildStreetLamp(d, new Vector3(241.5f, 0.08f, -113.4f));
        }

        private void BuildDistrictHeroBlenderProps(Transform root)
        {
            Transform propsRoot = new GameObject("District_Blender_HeroProps").transform;
            propsRoot.SetParent(root, false);

            // 1. Sculpted Travertine Tulip Planters (OW_FlowerPlanter) across all plazas & metro squares
            (Vector3 pos, float yaw)[] planters =
            {
                (new Vector3( 168f, 0.10f,  188f),   0f), // Abdurrahmangazi Kent Meydanı
                (new Vector3( 192f, 0.10f,  188f),   0f),
                (new Vector3( 168f, 0.10f,  204f), 180f),
                (new Vector3( 192f, 0.10f,  204f), 180f),
                (new Vector3( -18f, 0.10f,  261f),   0f), // Mehmet Akif M5 Metro Plaza
                (new Vector3(   6f, 0.10f,  261f),   0f),
                (new Vector3(-162.4f, 0.10f, 176f),  0f), // Hasanpaşa M5 Metro
                (new Vector3(-152f, 0.10f,  176f),   0f),
                (new Vector3( -47f, 0.08f, -299f),   0f), // Mimar Sinan Park Fountain
                (new Vector3( -57f, 0.08f, -299f),   0f)
            };
            for (int i = 0; i < planters.Length; i++)
            {
                GameObject pl = OurWorldModelLibrary.InstantiateModel("OW_FlowerPlanter", propsRoot, planters[i].pos, Quaternion.Euler(0f, planters[i].yaw, 0f), Vector3.one, removeColliders: true);
                if (pl != null) WorldPhysicsSolidifier.EnsureBoxCollider(pl, new Vector3(0f, 0.36f, 0f), new Vector3(1.62f, 0.72f, 0.80f));
            }

            // 2. Sculpted Turkish Tea Garden Umbrella Tables (OW_TeaGardenSet) at Kent Meydanı, Millet Parkı & Aydos Kale!
            (Vector3 pos, float yaw)[] teaSets =
            {
                (new Vector3( 162f, 0.10f,  193f),  15f), // Kent Meydanı Tea Corner
                (new Vector3( 162f, 0.10f,  198f), -12f),
                (new Vector3(-172f, 0.08f,  198f),  20f), // Hasanpaşa Millet Parkı
                (new Vector3( 228f, 0.08f, -130f),  10f), // Aydos Kale Çay Bahçesi
                (new Vector3( 233f, 0.08f, -126f), -18f),
                (new Vector3( 224f, 0.08f, -118f),  25f)
            };
            for (int i = 0; i < teaSets.Length; i++)
            {
                GameObject set = OurWorldModelLibrary.InstantiateModel("OW_TeaGardenSet", propsRoot, teaSets[i].pos, Quaternion.Euler(0f, teaSets[i].yaw, 0f), Vector3.one, removeColliders: true);
                if (set != null)
                {
                    if (i % 2 == 1) WorldKit.SetAccent(set, 5);
                    WorldPhysicsSolidifier.EnsureBoxCollider(set, new Vector3(0f, 0.52f, 0f), new Vector3(0.92f, 1.04f, 0.92f));
                }
            }

            // 3. Iconic Istanbul Simit Carts (OW_SimitCart) outside M5 Metro & Kent Meydanı!
            (Vector3 pos, float yaw)[] simitCarts =
            {
                (new Vector3( 175f, 0.10f,  183f), -15f), // Kent Meydanı entrance
                (new Vector3( -12f, 0.10f,  264f),  18f)  // M5 Sultanbeyli Metro exit
            };
            for (int i = 0; i < simitCarts.Length; i++)
            {
                GameObject cart = OurWorldModelLibrary.InstantiateModel("OW_SimitCart", propsRoot, simitCarts[i].pos, Quaternion.Euler(0f, simitCarts[i].yaw, 0f), Vector3.one * 1.05f, removeColliders: true);
                if (cart != null) WorldPhysicsSolidifier.EnsureBoxCollider(cart, new Vector3(0f, 0.85f, 0f), new Vector3(1.55f, 1.70f, 0.85f));
            }

            // 4. Sculpted Botanical Shrubs, Flowering Bushes & Mossy Limestone Rocks (Phase 4 Batch 8 Nature Dressing)
            (string model, Vector3 pos, float yaw, float scale)[] natureClusters =
            {
                // Abdurrahmangazi Kent Meydanı park borders
                ("OW_FloweringShrub",   new Vector3( 159f, 0.04f,  183.2f),  18f, 1.15f),
                ("OW_BushCluster",      new Vector3( 159f, 0.04f,  208f),  85f, 1.25f),
                ("OW_FloweringShrub",   new Vector3( 200.5f, 0.04f,  183.2f), 140f, 1.10f),
                ("OW_BushCluster",      new Vector3( 200.5f, 0.04f,  208f), 220f, 1.20f),
                // Hasanpaşa Millet Parkı greenery (placed on inner lawn clear of Dist_TeaKiosk at -168,194 & jogging track)
                ("OW_BushCluster",      new Vector3(-169.2f, 0.08f, 202.0f),  32f, 1.30f),
                ("OW_FloweringShrub",   new Vector3(-178f, 0.04f,  203f), 115f, 1.18f),
                ("OW_MossyRockCluster", new Vector3(-176f, 0.02f,  191f),  48f, 1.20f),
                // Mimar Sinan Park Fountain corners
                ("OW_FloweringShrub",   new Vector3( -42f, 0.04f, -295f),  65f, 1.15f),
                ("OW_BushCluster",      new Vector3( -62f, 0.04f, -295f), 195f, 1.22f),
                ("OW_MossyRockCluster", new Vector3( -52f, 0.02f, -307f),  12f, 1.15f),
                // Aydos Kale hilltop limestone boulders & wild shrubs
                ("OW_MossyRockCluster", new Vector3( 221f, 0.02f, -133f),  24f, 1.45f),
                ("OW_MossyRockCluster", new Vector3( 238f, 0.02f, -122f), 142f, 1.35f),
                ("OW_BushCluster",      new Vector3( 219f, 0.04f, -121f),  78f, 1.30f),
                ("OW_FloweringShrub",   new Vector3( 233.4f, 0.04f, -135.4f), 210f, 1.15f),
                // M5 Metro green plaza edges
                ("OW_FloweringShrub",   new Vector3( -23f, 0.04f,  265f),  45f, 1.05f),
                ("OW_BushCluster",      new Vector3(  11f, 0.04f,  265f), 160f, 1.10f)
            };
            for (int i = 0; i < natureClusters.Length; i++)
            {
                var nc = natureClusters[i];
                GameObject nGo = OurWorldModelLibrary.InstantiateModel(nc.model, propsRoot, nc.pos, Quaternion.Euler(0f, nc.yaw, 0f), Vector3.one * nc.scale, removeColliders: true);
                if (nGo != null && nc.model == "OW_MossyRockCluster")
                {
                    WorldPhysicsSolidifier.EnsureSolidBoundsCollider(nGo, minSize: 0.65f, shrinkXZ: 0.86f);
                }
            }
        }

        // =====================================================================
        // ARCHITECTURAL & STREETSCAPE BUILDERS (CLEAN, SOLID, MOBILE-OPTIMIZED)
        // =====================================================================
        private void BuildHistoricAydosCastle(Transform parent, Vector3 center)
        {
            GameObject castle = new GameObject("Aydos_Kalesi_HistoricFortress");
            castle.transform.SetParent(parent, false);
            castle.transform.position = center;

            // 1. Walkable 4-sided sloped hillside terraces (28.8° grassy base + 26.9° stone glacis, clear of surrounding pines & lamps)
            BuildSlopedTerraceFrustum(castle.transform, "AydosHill_Terrace1_Grass", 0.0f, 1.65f, 39.6f, 38.4f, 33.6f, 32.4f, _parkGrassMat, uvScale: 0.22f);
            BuildSlopedTerraceFrustum(castle.transform, "AydosHill_Terrace2_Stone", 1.60f, 2.92f, 29.6f, 27.6f, 24.4f, 22.4f, _stoneFortressMat, uvScale: 0.28f);

            // Smooth walkable stone approach ramp from West side (X=-25.2..X=-10.6, Y=0.06 -> Y=3.175m flush with courtyard, with walkable sloped cheeks!)
            BuildSlopedRampWithCheeks(castle.transform, "Aydos_Castle_WalkRamp", -25.2f, -11.4f, -10.6f, 0.06f, 3.175f, 2.7f, 1.85f, _stoneDarkMat, uvScale: 0.30f);

            // 2. Fortress Courtyard Floor at Y = 3.175m
            BuildSlab(castle.transform, "Aydos_Castle_Courtyard_Plaza", new Vector3(0f, 3.05f, 0f), new Vector3(22f, 0.25f, 20f), _plazaTravertineMat, solid: true);

            // 3. High-Detail Sculpted Blender 5.3.0 Historic Byzantine/Ottoman Aydos Kalesi (OW_AydosCastle.fbx):
            //    4 stone watchtowers (NE Keep + SE Octagonal Conical Bastion + NW/SW Gate Towers) w/ machicolations,
            //    voussoir arched West gateway w/ raised iron portcullis & swung-open oak doors, buttressed curtain walls & ramparts!
            GameObject castleFbx = OurWorldModelLibrary.InstantiateModel("OW_AydosCastle", castle.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (castleFbx != null)
            {
                // Clean invisible solid colliders matching perimeter curtain walls & 4 corner towers (West Gate X=-10.5, Z=-2.7..+2.7 stays WIDE OPEN!)
                AddInvisibleColliderBox(castle.transform, "Col_CastleWall_North", new Vector3(0f, 5.25f,  9.5f), new Vector3(22f, 4.6f, 1.6f));
                AddInvisibleColliderBox(castle.transform, "Col_CastleWall_South", new Vector3(0f, 5.25f, -9.5f), new Vector3(22f, 4.6f, 1.6f));
                AddInvisibleColliderBox(castle.transform, "Col_CastleWall_East",  new Vector3(10.5f, 5.25f, 0f), new Vector3(1.6f, 4.6f, 20f));
                AddInvisibleColliderBox(castle.transform, "Col_CastleWall_WestN", new Vector3(-10.5f, 5.25f,  6.2f), new Vector3(1.8f, 4.6f, 6.6f));
                AddInvisibleColliderBox(castle.transform, "Col_CastleWall_WestS", new Vector3(-10.5f, 5.25f, -6.2f), new Vector3(1.8f, 4.6f, 6.6f));
                AddInvisibleColliderBox(castle.transform, "Col_Tower_NE", new Vector3( 10.5f, 7.2f,  9.5f), new Vector3(5.2f, 8.6f, 5.2f));
                AddInvisibleColliderBox(castle.transform, "Col_Tower_SE", new Vector3( 10.5f, 6.8f, -9.5f), new Vector3(4.8f, 7.8f, 4.8f));
                AddInvisibleColliderBox(castle.transform, "Col_Tower_NW", new Vector3(-10.5f, 6.4f,  9.5f), new Vector3(4.4f, 7.0f, 4.4f));
                AddInvisibleColliderBox(castle.transform, "Col_Tower_SW", new Vector3(-10.5f, 6.2f, -9.5f), new Vector3(4.4f, 6.6f, 4.4f));
            }
            else
            {
                // Fallback primitive curtain walls & cylindrical towers
                BuildWall(castle.transform, "CastleWall_North", new Vector3(0f, 5.2f,  9.5f), new Vector3(22f, 4.4f, 1.4f), _stoneFortressMat);
                BuildWall(castle.transform, "CastleWall_South", new Vector3(0f, 5.2f, -9.5f), new Vector3(22f, 4.4f, 1.4f), _stoneFortressMat);
                BuildWall(castle.transform, "CastleWall_East",  new Vector3(10.5f, 5.2f, 0f), new Vector3(1.4f, 4.4f, 20f), _stoneFortressMat);
                BuildWall(castle.transform, "CastleWall_WestN", new Vector3(-10.5f, 5.2f,  6.2f), new Vector3(1.4f, 4.4f, 6.6f), _stoneFortressMat);
                BuildWall(castle.transform, "CastleWall_WestS", new Vector3(-10.5f, 5.2f, -6.2f), new Vector3(1.4f, 4.4f, 6.6f), _stoneFortressMat);
                BuildWall(castle.transform, "CastleGate_Arch",  new Vector3(-10.5f, 6.7f,  0.0f), new Vector3(1.6f, 1.4f, 6.2f), _stoneDarkMat);

                for (int b = -8; b <= 8; b += 4)
                {
                    BuildDecorativeBox(castle.transform, "Merlon_N", new Vector3(b, 7.8f,  9.5f), new Vector3(1.6f, 0.9f, 1.5f), _stoneDarkMat);
                    BuildDecorativeBox(castle.transform, "Merlon_S", new Vector3(b, 7.8f, -9.5f), new Vector3(1.6f, 0.9f, 1.5f), _stoneDarkMat);
                }

                BuildWatchtower(castle.transform, new Vector3( 10.5f, 3.0f,  9.5f), 8.5f);
                BuildWatchtower(castle.transform, new Vector3( 10.5f, 3.0f, -9.5f), 7.5f);
                BuildWatchtower(castle.transform, new Vector3(-10.5f, 3.0f,  9.5f), 6.5f);
            }

            // 5. Giant Turkish Flag flying high above Aydos Castle!
            BuildFlagpole(castle.transform, new Vector3(10.5f, 11.4f, 9.5f), 6.2f);
            BuildSignBoard(castle.transform, new Vector3(-11.75f, 7.8f, 0f), -90f, "TARİHİ AYDOS KALESİ", "325M · KUZEYYAKA", AccDark);

            // 6. Panoramic Wooden Viewing Deck + Interactive Viewpoint overlooking all of Sultanbeyli!
            BuildSlab(castle.transform, "Aydos_Panoramic_Deck", new Vector3(-4.5f, 3.22f, -4.5f), new Vector3(6.5f, 0.16f, 5.2f), _woodMat, solid: true);
            BuildSittableBench(castle.transform, new Vector3(-4.5f, 3.30f, -5.5f), -90f, "aydos_castle_0");
            BuildInvisibleInteractPoint(
                castle.transform, "Aydos_Castle_Viewpoint", new Vector3(-3.5f, 3.30f, 0.0f),
                InteractableKind.InspectObject, "district_aydos_viewpoint", 3.4f,
                "Fener Kalesi'nden Kuzeyyaka Adası Manzarasına Bak", "Admire Kuzeyyaka Panorama from Fener Castle");

            BuildStreetLamp(castle.transform, new Vector3(-8.5f, 3.15f,  4.0f));
            BuildStreetLamp(castle.transform, new Vector3( 6.5f, 3.15f, -4.0f));
        }

        private void BuildWatchtower(Transform parent, Vector3 localPos, float height)
        {
            GameObject kit = WorldKit.Place(
                "Land_CastleWatchtower",
                parent,
                localPos,
                Quaternion.identity,
                new Vector3(1f, height / 8.0f, 1f),
                name: "Castle_Watchtower");
            if (kit != null)
            {
                if (!WorldKit.AddShapeColliders(kit, "Land_CastleWatchtower"))
                {
                    CapsuleCollider cap = kit.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 4.0f, 0f);
                    cap.radius = 2.35f;
                    cap.height = 8.4f;
                }
                return;
            }

            GameObject t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            t.name = "Castle_Watchtower";
            t.transform.SetParent(parent, false);
            t.transform.localPosition = localPos + Vector3.up * (height * 0.5f);
            t.transform.localScale = new Vector3(4.6f, height * 0.5f, 4.6f);
            SetupMeshMat(t, GetWorldTiledMaterial(_stoneFortressMat, new Vector3(14f, height, 14f)), castShadows: true);
        }

        private void BuildRoadSegment(Transform parent, string name, Vector3 center, float width, float length, bool alongZ)
        {
            float roadH = alongZ ? 0.052f : 0.062f;
            Vector3 size = alongZ ? new Vector3(width, roadH, length) : new Vector3(length, roadH, width);
            BuildSlab(parent, name + "_Asphalt", new Vector3(center.x, roadH * 0.5f, center.z), size, _asphaltMat, solid: true);

            // Dashed center lane markings
            int dashes = Mathf.Max(2, Mathf.FloorToInt(length / 9f));
            float start = -length * 0.5f + 4.5f;
            float dashY = roadH + 0.008f;
            for (int i = 0; i < dashes; i++)
            {
                float offset = start + i * 9f;
                Vector3 p = alongZ
                    ? new Vector3(center.x, dashY, center.z + offset)
                    : new Vector3(center.x + offset, dashY, center.z);
                Vector3 sc = alongZ ? new Vector3(0.24f, 0.012f, 4.2f) : new Vector3(4.2f, 0.012f, 0.24f);
                BuildDecorativeBox(parent, "LaneDash", p, sc, _laneWhiteMat);
            }
        }

        // Panel colours of the kit shader (kAccent).
        private const int AccRed = 0, AccBlue = 1, AccGreen = 2, AccOrange = 3, AccDark = 7;

        private void BuildWelcomeArch(Transform parent, Vector3 pos, float yaw, string titleTop, string subtitle, int accent)
        {
            GameObject arch = new GameObject($"WelcomeArch_{titleTop}");
            arch.transform.SetParent(parent, false);
            arch.transform.position = pos;
            arch.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Left & right structural columns clear of road width (span = 12.6m)
            WorldKit.Place("Dist_Arch", arch.transform, Vector3.zero, 0f, WorldKit.Accent(accent));
            WorldKit.Solid("ArchPillarL", arch.transform, new Vector3(-6.3f, 2.75f, 0f), new Vector3(0.55f, 5.5f, 0.55f));
            WorldKit.Solid("ArchPillarR", arch.transform, new Vector3( 6.3f, 2.75f, 0f), new Vector3(0.55f, 5.5f, 0.55f));

            // Both front & back crisp readable labels
            BuildSignTextMesh(arch.transform, new Vector3(0f, 5.56f, -0.28f), Quaternion.identity, titleTop, 0.14f, 46, Color.white);
            BuildSignTextMesh(arch.transform, new Vector3(0f, 5.10f, -0.28f), Quaternion.identity, subtitle, 0.10f, 34, new Color(0.96f, 0.90f, 0.65f));
            BuildSignTextMesh(arch.transform, new Vector3(0f, 5.56f,  0.28f), Quaternion.Euler(0f, 180f, 0f), titleTop, 0.14f, 46, Color.white);
            BuildSignTextMesh(arch.transform, new Vector3(0f, 5.10f,  0.28f), Quaternion.Euler(0f, 180f, 0f), subtitle, 0.10f, 34, new Color(0.96f, 0.90f, 0.65f));
        }

        private void BuildCivicHall(Transform parent, Vector3 pos, float yaw, string title, string sub)
        {
            GameObject g = new GameObject($"CivicHall_{title}");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Main travertine civic mass + blue modern glass atrium centerpiece
            WorldKit.Place("Dist_CivicHall", g.transform, Vector3.zero);
            WorldKit.Solid("Civic_Main_Facade", g.transform, new Vector3(0f, 6.5f, 0f), new Vector3(26f, 13f, 13f));
            // Entrance portico canopy & columns
            WorldKit.Solid("Civic_ColL", g.transform, new Vector3(-4.8f, 1.8f, 8.9f), new Vector3(0.55f, 3.6f, 0.55f));
            WorldKit.Solid("Civic_ColR", g.transform, new Vector3( 4.8f, 1.8f, 8.9f), new Vector3(0.55f, 3.6f, 0.55f));

            BuildSignBoard(g.transform, new Vector3(0f, 4.55f, 9.35f), 180f, title, sub, AccBlue);
        }

        private void BuildOttomanMosque(Transform parent, Vector3 pos, float yaw, string title, float scale = 1f)
        {
            GameObject m = new GameObject($"Camii_{title}");
            m.transform.SetParent(parent, false);
            m.transform.position = pos;
            m.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            m.transform.localScale = Vector3.one * scale;

            WorldKit.Place("Dist_Mosque", m.transform, Vector3.zero);
            WorldKit.Solid("Camii_Sanctuary_Facade", m.transform, new Vector3(0f, 4.8f, 0f), new Vector3(16f, 9.6f, 16f));
            foreach (float x in new[] { -6.4f, -2.15f, 2.15f, 6.4f }) WorldKit.Solid("Camii_Col", m.transform, new Vector3(x, 2.2f, 11.1f), new Vector3(0.45f, 4.4f, 0.45f));
            foreach (float x in new[] { -8.8f, 8.8f }) WorldKit.Solid("Camii_Minaret", m.transform, new Vector3(x, 5f, 7.8f), new Vector3(1.9f, 10f, 1.9f));

            BuildKitabe(m.transform, new Vector3(0f, 5.5f, 11.45f), 180f, title);
        }

        private static void AddInvisibleColliderBox(Transform parent, string name, Vector3 localPos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private void BuildMetroStationEntrance(Transform parent, Vector3 pos, float yaw, string stationTitle)
        {
            GameObject metro = new GameObject($"Metro_{stationTitle}");
            metro.transform.SetParent(parent, false);
            metro.transform.position = pos;
            metro.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Authentic Sculpted Blender 5.3.0 Istanbul M5 Metro Entrance (OW_M5MetroEntrance.fbx):
            // Curved transparent glass barrel-vault canopy, 5 brushed steel ribs, twin escalators, glass railings & red M totem!
            GameObject metroFbx = OurWorldModelLibrary.InstantiateModel("OW_M5MetroEntrance", metro.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (metroFbx != null)
            {
                AddInvisibleColliderBox(metro.transform, "Col_MetroRearWall", new Vector3(0f, 1.55f, -3.02f), new Vector3(11.1f, 3.1f, 0.35f));
                AddInvisibleColliderBox(metro.transform, "Col_MetroSideL",    new Vector3(-5.25f, 0.90f, -0.15f), new Vector3(0.40f, 1.8f, 5.85f));
                AddInvisibleColliderBox(metro.transform, "Col_MetroSideR",    new Vector3( 5.25f, 0.90f, -0.15f), new Vector3(0.40f, 1.8f, 5.85f));
                AddInvisibleColliderBox(metro.transform, "Col_MetroTotem",    new Vector3(-7.40f, 3.40f,  2.20f), new Vector3(0.75f, 6.8f, 0.65f));
                AddInvisibleColliderBox(metro.transform, "Col_MetroTickets",  new Vector3(3.95f, 0.90f, -2.67f), new Vector3(1.90f, 1.8f, 0.50f)); // ticket machines
            }
            else
            {
                // Fallback primitive canopy
                BuildDecorativeBox(metro.transform, "Metro_CanopyTop", new Vector3(0f, 3.85f, 0f), new Vector3(11.5f, 0.36f, 6.4f), _glassBlueMat);
                BuildDecorativeBox(metro.transform, "Metro_FasciaRed", new Vector3(0f, 3.88f, 3.24f), new Vector3(11.6f, 0.56f, 0.18f), _metroRedMat);
                BuildWall(metro.transform, "Metro_PostFL", new Vector3(-5.4f, 1.9f,  2.9f), new Vector3(0.32f, 3.8f, 0.32f), _darkMetalMat);
                BuildWall(metro.transform, "Metro_PostFR", new Vector3( 5.4f, 1.9f,  2.9f), new Vector3(0.32f, 3.8f, 0.32f), _darkMetalMat);
                BuildWall(metro.transform, "Metro_PostBL", new Vector3(-5.4f, 1.9f, -2.9f), new Vector3(0.32f, 3.8f, 0.32f), _darkMetalMat);
                BuildWall(metro.transform, "Metro_PostBR", new Vector3( 5.4f, 1.9f, -2.9f), new Vector3(0.32f, 3.8f, 0.32f), _darkMetalMat);
                BuildWall(metro.transform, "Metro_BackWall", new Vector3(0f, 1.6f, -2.9f), new Vector3(10.8f, 3.2f, 0.35f), _stoneDarkMat);
                BuildDecorativeBox(metro.transform, "Metro_EscalatorOpening", new Vector3(0f, 0.08f, -0.5f), new Vector3(7.4f, 0.06f, 4.2f), _darkMetalMat);
                BuildWall(metro.transform, "Metro_TotemPole", new Vector3(-7.4f, 3.4f, 2.2f), new Vector3(0.45f, 6.8f, 0.45f), _darkMetalMat);
                BuildDecorativeBox(metro.transform, "Metro_TotemBox", new Vector3(-7.4f, 6.4f, 2.2f), new Vector3(1.85f, 1.85f, 0.55f), _metroRedMat);
            }

            // Crisp Illuminated 'M' Emblem on Totem Pylon + Station Name Fascia!
            BuildSignTextMesh(metro.transform, new Vector3(-7.4f, 6.42f, 2.55f), Quaternion.Euler(0f, 180f, 0f), "M", 0.34f, 68, Color.white);
            BuildSignTextMesh(metro.transform, new Vector3(-7.4f, 6.42f, 1.85f), Quaternion.identity, "M", 0.34f, 68, Color.white);
            BuildSignTextMesh(metro.transform, new Vector3(0f, 3.86f, 3.40f), Quaternion.Euler(0f, 180f, 0f), stationTitle, 0.11f, 40, Color.white);
            BuildSignTextMesh(metro.transform, new Vector3(0f, 3.86f, -3.40f), Quaternion.identity, stationTitle, 0.11f, 40, Color.white);
        }

        private void BuildBusStopShelter(Transform parent, Vector3 pos, float yaw, string stopName)
        {
            GameObject s = new GameObject($"BusStop_{stopName}");
            s.transform.SetParent(parent, false);
            s.transform.position = pos;
            s.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            WorldKit.Place("Prop_BusShelter", s.transform, Vector3.zero);
            WorldKit.Solid("StopBackGlass", s.transform, new Vector3(0f, 1.35f, -0.75f), new Vector3(4.2f, 2.5f, 0.14f));
            WorldKit.Solid("StopBench", s.transform, new Vector3(0f, 0.45f, -0.35f), new Vector3(3.2f, 0.12f, 0.45f));
            BuildSignTextMesh(s.transform, new Vector3(0f, 2.49f, 0.99f), Quaternion.Euler(0f, 180f, 0f), stopName, 0.045f, 32, Color.white);
        }

        private void BuildTurkishSchool(Transform parent, Vector3 pos, float yaw, string schoolName)
        {
            GameObject sc = new GameObject($"School_{schoolName}");
            sc.transform.SetParent(parent, false);
            sc.transform.position = pos;
            sc.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Warm cream & terracotta 3-story Turkish school facade
            WorldKit.Place("Dist_School", sc.transform, Vector3.zero);
            WorldKit.Solid("School_Entrance", sc.transform, new Vector3(0f, 5f, 6.1f), new Vector3(6.8f, 10f, 1.2f));
            WorldKit.Solid("School_Main_Facade", sc.transform, new Vector3(0f, 4.8f, 0f), new Vector3(24f, 9.6f, 11f));

            BuildSignBoard(sc.transform, new Vector3(0f, 5.35f, 6.95f), 180f, schoolName, "T.C. MİLLİ EĞİTİM BAKANLIĞI", AccRed);
        }

        private static readonly Color32[] AptWalls =
        {
            new Color32(230, 214, 184, 255), new Color32(214, 172, 140, 255), new Color32(196, 206, 196, 255),
            new Color32(224, 196, 132, 255), new Color32(206, 160, 146, 255), new Color32(190, 200, 212, 255)
        };

        private void BuildIstanbulApartment(Transform parent, Vector3 pos, float yaw, float width, float height, float depth, int plasterIdx, string shopLabel)
        {
            GameObject apt = new GameObject($"DistrictApt_{shopLabel}");
            apt.transform.SetParent(parent, false);
            apt.transform.position = pos;
            apt.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Shop block from the kit: 15 x 11 m, four or five storeys, stretched a little to the plot.
            int storeys = height < 14.8f ? 4 : 5;
            float top = 3.8f + 3.1f * (storeys - 1);
            string look = "Dist_Apt" + "ABC"[(plasterIdx + shopLabel.Length) % 3] + storeys;
            Vector3 stretch = new Vector3(width / 15f, height / top, depth / 11f);
            CityHomes.Register(look, apt.transform.position, apt.transform.eulerAngles.y, width, depth, stretch, shopLabel);
            WorldKit.Place(look, apt.transform, Vector3.zero, Quaternion.identity, stretch, WorldKit.Tint(AptWalls[plasterIdx % AptWalls.Length], shopLabel.Length + plasterIdx));
            WorldKit.Solid("Apt_Building_Facade", apt.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth));
            BuildSignTextMesh(apt.transform, new Vector3(3.9f * stretch.x, 3.37f * stretch.y, depth * 0.5f + 0.18f), Quaternion.Euler(0f, 180f, 0f), shopLabel, 0.075f, 36, Color.white);
        }

        private void BuildPlazaFountain(Transform parent, Vector3 pos, float radius)
        {
            GameObject f = new GameObject("Sultanbeyli_Square_Fountain");
            f.transform.SetParent(parent, false);
            f.transform.position = pos;

            WorldKit.Place("Dist_Fountain", f.transform, Vector3.zero, Quaternion.identity, new Vector3(radius / 4.4f, 1f, radius / 4.4f));
            for (int i = 0; i < 4; i++) WorldKit.Solid("Fountain_Basin", f.transform, new Vector3(0f, 0.42f, 0f), new Vector3(radius * 1.95f, 0.84f, radius * 0.8f)).transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f);

            // Animated sparkling water jets
            for (int i = 0; i < 4; i++)
            {
                float ang = (i + 0.5f) * Mathf.PI * 0.5f;
                GameObject jet = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                jet.name = $"Fountain_Jet_{i}";
                jet.transform.SetParent(f.transform, false);
                jet.transform.localPosition = new Vector3(Mathf.Cos(ang) * 2.7f, 1.2f, Mathf.Sin(ang) * 2.7f);
                jet.transform.localScale = new Vector3(0.07f, 1.05f, 0.07f);
                Destroy(jet.GetComponent<Collider>());
                SetupMeshMat(jet, _waterBlueMat, castShadows: false);
                _fountainJets.Add(jet.transform);
            }
        }

        private void BuildInteractiveFountain(Transform parent, Vector3 pos, float yaw, string id, string promptTr, string promptEn)
        {
            GameObject f = new GameObject($"Cesme_{id}");
            f.transform.SetParent(parent, false);
            f.transform.position = pos;
            f.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Real sculpted Ottoman stone fountain Blender FBX (OW_IstanbulFountain) with clean fallback
            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_IstanbulFountain", f.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (fbx != null)
            {
                WorldPhysicsSolidifier.EnsureBoxCollider(f, new Vector3(0f, 1.45f, 0f), new Vector3(2.2f, 2.9f, 2.0f));
                for (int s = -1; s <= 1; s += 2)
                {
                    GameObject stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stream.name = $"Cesme_Stream_{s}";
                    stream.transform.SetParent(f.transform, false);
                    stream.transform.localPosition = new Vector3(s * 0.28f, 0.855f, 0.80f); // tap mouth 1.11, trough water .60
                    stream.transform.localScale = new Vector3(0.022f, 0.25f, 0.022f);
                    Destroy(stream.GetComponent<Collider>());
                    SetupMeshMat(stream, _waterBlueMat, castShadows: false);
                    _fountainJets.Add(stream.transform);
                }
            }
            else
            {
                BuildWall(f.transform, "Cesme_StoneBody", new Vector3(0f, 1.35f, 0f), new Vector3(2.4f, 2.7f, 1.2f), _stoneFortressMat);
                BuildDecorativeBox(f.transform, "Cesme_Roof", new Vector3(0f, 2.85f, 0f), new Vector3(2.8f, 0.35f, 1.6f), _roofTileMat);
                BuildDecorativeBox(f.transform, "Cesme_Basin", new Vector3(0f, 0.42f, 0.85f), new Vector3(1.8f, 0.55f, 0.65f), _stoneDarkMat);
                BuildDecorativeBox(f.transform, "Cesme_Water", new Vector3(0f, 0.68f, 0.85f), new Vector3(1.5f, 0.08f, 0.45f), _basinWater);
            }

            InteractableTrigger trig = f.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, id, "ui.btn.interact", 2.9f);
            trig.SetCustomPrompt(promptTr, promptEn);
        }

        private void BuildInteractiveKiosk(Transform parent, Vector3 pos, float yaw, string signText, int accent, string id, string promptTr, string promptEn)
        {
            GameObject k = new GameObject($"Kiosk_{id}");
            k.transform.SetParent(parent, false);
            k.transform.position = pos;
            k.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            WorldKit.Place("Dist_TeaKiosk", k.transform, Vector3.zero, 0f, WorldKit.Accent(accent));
            WorldKit.Solid("Kiosk_Counter", k.transform, new Vector3(0f, 0.60f, 0f), new Vector3(3.2f, 1.2f, 1.8f));
            BuildSignTextMesh(k.transform, new Vector3(0f, 2.66f, 1.25f), Quaternion.Euler(0f, 180f, 0f), signText, 0.08f, 34, Color.white);

            InteractableTrigger trig = k.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, id, "ui.btn.interact", 3.1f);
            trig.SetCustomPrompt(promptTr, promptEn);
        }

        private void BuildPazarStall(Transform parent, Vector3 pos, float yaw, int idx)
        {
            GameObject st = new GameObject($"PazarStall_{idx:00}");
            st.transform.SetParent(parent, false);
            st.transform.position = pos;
            st.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            WorldKit.Place("Dist_Stall", st.transform, Vector3.zero, 0f, WorldKit.Accent(idx));
            WorldKit.Solid("Stall_Table", st.transform, new Vector3(0f, 0.52f, 0f), new Vector3(5.6f, 1.04f, 1.6f));

        }

        private void BuildKidsPlayground(Transform parent, Vector3 pos)
        {
            GameObject pg = new GameObject("Kids_Playground");
            pg.transform.SetParent(parent, false);
            pg.transform.position = pos;

            WorldKit.Place("Dist_Playground", pg.transform, Vector3.zero);
            WorldKit.Solid("Swing_PoleL", pg.transform, new Vector3(-3.2f, 1.4f, 0f), new Vector3(0.14f, 2.8f, 0.14f));
            WorldKit.Solid("Swing_PoleR", pg.transform, new Vector3(0.4f, 1.4f, 0f), new Vector3(0.14f, 2.8f, 0.14f));
            WorldKit.Solid("Slide_Tower", pg.transform, new Vector3(3.4f, 1.25f, 0f), new Vector3(1.5f, 2.5f, 1.5f));
            WorldKit.Solid("Slide_Chute", pg.transform, new Vector3(3.4f, 0.95f, 2.0f), new Vector3(0.85f, 0.12f, 3.2f)).transform.localRotation = Quaternion.Euler(34f, 0f, 0f);
            WorldKit.Solid("Seesaw_Base", pg.transform, new Vector3(0.8f, 0.32f, 3.2f), new Vector3(0.35f, 0.64f, 0.35f));
            WorldKit.Solid("Seesaw_Plank", pg.transform, new Vector3(0.8f, 0.68f, 3.2f), new Vector3(3.4f, 0.10f, 0.34f)).transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
        }

        private void BuildSandbox(Transform parent, Vector3 pos)
        {
            GameObject sb = new GameObject("Playground_Sandbox");
            sb.transform.SetParent(parent, false);
            sb.transform.position = pos;
            WorldKit.Solid("Sandbox_Sand", sb.transform, new Vector3(0f, 0.12f, 0f), new Vector3(4.6f, 0.24f, 4.6f));
            WorldKit.Place("Dist_Sandbox", sb.transform, Vector3.zero);
            WorldKit.Solid("Sandbox_RimN", sb.transform, new Vector3(0f, 0.22f,  2.35f), new Vector3(4.9f, 0.32f, 0.22f));
            WorldKit.Solid("Sandbox_RimS", sb.transform, new Vector3(0f, 0.22f, -2.35f), new Vector3(4.9f, 0.32f, 0.22f));
            WorldKit.Solid("Sandbox_RimE", sb.transform, new Vector3( 2.35f, 0.22f, 0f), new Vector3(0.22f, 0.32f, 4.7f));
            WorldKit.Solid("Sandbox_RimW", sb.transform, new Vector3(-2.35f, 0.22f, 0f), new Vector3(0.22f, 0.32f, 4.7f));
        }

        private void BuildOutdoorFitnessArea(Transform parent, Vector3 pos)
        {
            GameObject fit = new GameObject("Outdoor_Fitness_Station");
            fit.transform.SetParent(parent, false);
            fit.transform.position = pos;
            // Pull-up bar + elliptical + parallel bars in classic municipal yellow/blue steel
            WorldKit.Place("Dist_Fitness", fit.transform, Vector3.zero);
            WorldKit.Solid("PullupL", fit.transform, new Vector3(-2.2f, 1.25f, 0f), new Vector3(0.14f, 2.5f, 0.14f));
            WorldKit.Solid("PullupR", fit.transform, new Vector3( 0.0f, 1.25f, 0f), new Vector3(0.14f, 2.5f, 0.14f));
            WorldKit.Solid("StepperPost", fit.transform, new Vector3(2.2f, 0.85f, 0f), new Vector3(0.22f, 1.7f, 0.22f));
        }

        private void BuildWoodenPergola(Transform parent, Vector3 pos, float yaw, string idTag)
        {
            GameObject p = new GameObject($"Pergola_{idTag}");
            p.transform.SetParent(parent, false);
            p.transform.position = pos;
            p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            WorldKit.Place("Dist_Pergola", p.transform, Vector3.zero);
            WorldKit.Solid("Pergola_PostFL", p.transform, new Vector3(-2.1f, 1.45f,  1.5f), new Vector3(0.22f, 2.9f, 0.22f));
            WorldKit.Solid("Pergola_PostFR", p.transform, new Vector3( 2.1f, 1.45f,  1.5f), new Vector3(0.22f, 2.9f, 0.22f));
            WorldKit.Solid("Pergola_PostBL", p.transform, new Vector3(-2.1f, 1.45f, -1.5f), new Vector3(0.22f, 2.9f, 0.22f));
            WorldKit.Solid("Pergola_PostBR", p.transform, new Vector3( 2.1f, 1.45f, -1.5f), new Vector3(0.22f, 2.9f, 0.22f));
            BuildSittableBench(p.transform, Vector3.zero, 0f, idTag);
        }

        private void BuildStreetFootballMiniPitch(Transform parent, Vector3 center)
        {
            GameObject pitch = new GameObject("Battalgazi_StreetFootball_Pitch");
            pitch.transform.SetParent(parent, false);
            pitch.transform.position = center;

            BuildSlab(pitch.transform, "Pitch_Turf", new Vector3(0f, 0.04f, 0f), new Vector3(22f, 0.08f, 14f), _parkGrassMat, solid: true);
            BuildDecorativeBox(pitch.transform, "Pitch_MidLine", new Vector3(0f, 0.09f, 0f), new Vector3(0.14f, 0.012f, 13.6f), _laneWhiteMat);

            // West & East Football Goals with real FootballGoal scoring trigger!
            for (int side = -1; side <= 1; side += 2)
            {
                float gx = side * 10.2f;
                GameObject goal = new GameObject(side < 0 ? "Battalgazi_Goal_West" : "Battalgazi_Goal_East");
                goal.transform.SetParent(pitch.transform, false);
                goal.transform.localPosition = new Vector3(gx, 0.08f, 0f);
                WorldKit.Solid("PostL", goal.transform, new Vector3(0f, 1.15f, -1.9f), new Vector3(0.14f, 2.3f, 0.14f));
                WorldKit.Solid("PostR", goal.transform, new Vector3(0f, 1.15f,  1.9f), new Vector3(0.14f, 2.3f, 0.14f));
                WorldKit.Place("Dist_Goal", goal.transform, Vector3.zero, side > 0 ? 0f : 180f);

                GameObject trigGo = new GameObject("GoalScoreTrigger");
                trigGo.transform.SetParent(goal.transform, false);
                trigGo.transform.localPosition = new Vector3(side * 0.55f, 1.1f, 0f);
                BoxCollider bc = trigGo.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(1.1f, 2.2f, 3.6f);
                trigGo.AddComponent<FootballGoal>();
            }

            // Real kickable StreetFootball at center spot!
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Battalgazi_StreetFootball";
            ball.transform.SetParent(pitch.transform, false);
            ball.transform.localPosition = new Vector3(0f, 0.30f, 0f);
            ball.transform.localScale = Vector3.one * 0.38f;
            SetupMeshMat(ball, _whiteTrimMat, castShadows: true);
            ball.AddComponent<StreetFootball>();
            InteractableTrigger ballTrig = ball.AddComponent<InteractableTrigger>();
            ballTrig.Configure(InteractableKind.Football, "battalgazi_street_ball", "ui.btn.kick", 2.3f);
            ballTrig.SetCustomPrompt("Şut Çek (Taşköprü Sahası)", "Kick Ball (Taşköprü Pitch)");
        }

        private void BuildDistrictFuelStation(Transform parent, Vector3 pos)
        {
            GameObject st = new GameObject("TurgutReis_FuelStation");
            st.transform.SetParent(parent, false);
            st.transform.position = pos;

            BuildSlab(st.transform, "FuelForecourt_Asphalt", new Vector3(0f, 0.04f, 0f), new Vector3(18f, 0.08f, 14f), _asphaltMat, solid: true);
            WorldKit.Place("Dist_FuelCanopy", st.transform, Vector3.zero);
            WorldKit.Solid("FuelColL", st.transform, new Vector3(-5.2f, 2.4f, 0f), new Vector3(0.55f, 4.8f, 0.55f));
            WorldKit.Solid("FuelColR", st.transform, new Vector3( 5.2f, 2.4f, 0f), new Vector3(0.55f, 4.8f, 0.55f));

            // Central Pump Island + Real Working FuelPump Trigger!
            WorldKit.Solid("PumpIsland", st.transform, new Vector3(0f, 0.95f, 0f), new Vector3(1.1f, 1.9f, 0.85f));
            BuildSignTextMesh(st.transform, new Vector3(0f, 4.81f, 4.40f), Quaternion.Euler(0f, 180f, 0f), "AYDOS PETROL · 7/24", 0.12f, 40, Color.white);

            GameObject pumpTrigGo = new GameObject("TurgutReis_FuelPump");
            pumpTrigGo.transform.SetParent(st.transform, false);
            pumpTrigGo.transform.localPosition = new Vector3(0f, 0.9f, 2.0f);
            InteractableTrigger trig = pumpTrigGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.FuelPump, "fuel_pump_turgutreis", "ui.btn.refuel", 5.2f);
            trig.SetCustomPrompt("Yakıt Doldur (Fenerburnu Petrol)", "Refuel Vehicle (Fenerburnu Fuel)");
        }

        private void BuildMiniBasketballHoop(Transform parent, Vector3 pos, float yaw)
        {
            GameObject h = new GameObject("School_BasketballHoop");
            h.transform.SetParent(parent, false);
            h.transform.position = pos;
            h.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            WorldKit.Place("Dist_Hoop", h.transform, Vector3.zero);
            WorldKit.Solid("HoopPole", h.transform, new Vector3(0f, 1.8f, 0f), new Vector3(0.18f, 3.6f, 0.18f));
        }

        private void BuildFlagpole(Transform parent, Vector3 localPos, float height)
        {
            GameObject pole = new GameObject("Turkish_Flagpole");
            pole.transform.SetParent(parent, false);
            pole.transform.localPosition = localPos;
            WorldKit.Place("Dist_Pole", pole.transform, Vector3.zero, Quaternion.identity, new Vector3(1f, height / 8f, 1f));
            WorldKit.Solid("Pole", pole.transform, new Vector3(0f, height * 0.5f, 0f), new Vector3(0.14f, height, 0.14f));

            GameObject flagPivot = new GameObject("TurkishFlag_Pivot");
            flagPivot.transform.SetParent(parent, false);
            flagPivot.transform.localPosition = localPos + Vector3.up * (height - 0.65f);
            WorldKit.Place("Dist_Flag", flagPivot.transform, Vector3.zero);
            _flags.Add(flagPivot.transform);
        }

        private void BuildSittableBench(Transform parent, Vector3 pos, float yaw, string idTag)
        {
            GameObject bench = new GameObject($"DistrictBench_{idTag}");
            bench.transform.SetParent(parent, false);
            bench.transform.localPosition = pos;
            bench.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Real sculpted cast-iron & wood Blender Park Bench (OW_ParkBench) with fallback
            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_ParkBench", bench.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (fbx != null)
            {
                WorldPhysicsSolidifier.EnsureBoxCollider(bench, new Vector3(0f, 0.46f, -0.04f), new Vector3(1.82f, 0.92f, 0.66f));
            }
            else
            {
                BuildWall(bench.transform, "BenchSeat", new Vector3(0f, 0.45f, 0f), new Vector3(1.95f, 0.08f, 0.52f), _woodMat);
                BuildDecorativeBox(bench.transform, "BenchBack", new Vector3(0f, 0.80f, -0.22f), new Vector3(1.95f, 0.42f, 0.07f), _woodMat);
                BuildDecorativeBox(bench.transform, "LegL", new Vector3(-0.82f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.46f), _darkMetalMat);
                BuildDecorativeBox(bench.transform, "LegR", new Vector3( 0.82f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.46f), _darkMetalMat);
            }

            GameObject sitPt = new GameObject("SitPoint");
            sitPt.transform.SetParent(bench.transform, false);
            sitPt.transform.localPosition = new Vector3(0f, 0.48f, 0.02f);
            sitPt.transform.localRotation = Quaternion.identity;

            InteractableTrigger trig = bench.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Seat, $"seat_dist_{idTag}", "ui.btn.sit", 2.3f);
            SeatInteractable seat = bench.AddComponent<SeatInteractable>();
            seat.Configure(sitPt.transform, trig, occupied: false);
        }

        private void BuildPlaneTree(Transform parent, Vector3 pos, float scale)
        {
            GameObject tree = new GameObject("District_CinarTree");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.rotation = Quaternion.Euler(0f, (pos.x * 13f + pos.z * 7f) % 360f, 0f);
            tree.transform.localScale = Vector3.one * scale;

            // Real multi-branch Blender Istanbul Çınar Tree (OW_PlaneTree) with fallback!
            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_PlaneTree", tree.transform, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);
            if (fbx == null)
            {
                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Trunk";
                trunk.transform.SetParent(tree.transform, false);
                trunk.transform.localPosition = new Vector3(0f, 1.8f, 0f);
                trunk.transform.localScale = new Vector3(0.46f, 1.8f, 0.46f);
                Destroy(trunk.GetComponent<Collider>());
                SetupMeshMat(trunk, _trunkMat, castShadows: false);

                GameObject crown1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                crown1.name = "CrownMain";
                crown1.transform.SetParent(tree.transform, false);
                crown1.transform.localPosition = new Vector3(0f, 4.6f, 0f);
                crown1.transform.localScale = new Vector3(4.2f, 3.2f, 4.2f);
                Destroy(crown1.GetComponent<Collider>());
                SetupMeshMat(crown1, _planeLeafMat, castShadows: true);
            }

            WorldPhysicsSolidifier.EnsureTrunkCollider(tree, radius: 0.36f, height: 3.4f);
        }

        private void BuildPineTree(Transform parent, Vector3 pos, float scale)
        {
            GameObject tree = new GameObject("District_AydosPine");
            tree.transform.SetParent(parent, false);
            tree.transform.position = pos;
            tree.transform.rotation = Quaternion.Euler(0f, (pos.x * 17f - pos.z * 11f) % 360f, 0f);
            tree.transform.localScale = Vector3.one * scale;

            // Authentic Aydos Kızılçam / Mediterranean Umbrella Pine with alpha-cutout radiating pine needle rosettes!
            GameObject fbx = OurWorldModelLibrary.InstantiateModel("OW_AydosPineTree", tree.transform, Vector3.zero, Quaternion.identity, Vector3.one * 1.05f, removeColliders: true);
            if (fbx == null) fbx = OurWorldModelLibrary.InstantiateModel("OW_CypressTree", tree.transform, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, removeColliders: true);
            if (fbx == null)
            {
                GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = "Trunk";
                trunk.transform.SetParent(tree.transform, false);
                trunk.transform.localPosition = new Vector3(0f, 1.4f, 0f);
                trunk.transform.localScale = new Vector3(0.38f, 1.4f, 0.38f);
                Destroy(trunk.GetComponent<Collider>());
                SetupMeshMat(trunk, _trunkMat, castShadows: false);

                for (int tier = 0; tier < 2; tier++)
                {
                    GameObject foliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    foliage.name = $"PineTier_{tier}";
                    foliage.transform.SetParent(tree.transform, false);
                    foliage.transform.localPosition = new Vector3(0f, 3.5f + tier * 1.9f, 0f);
                    float r = tier == 0 ? 3.2f : 2.2f;
                    foliage.transform.localScale = new Vector3(r, 2.5f, r);
                    Destroy(foliage.GetComponent<Collider>());
                    SetupMeshMat(foliage, _pineMat, castShadows: tier == 0);
                }
            }

            WorldPhysicsSolidifier.EnsureTrunkCollider(tree, radius: 0.32f, height: 3.0f);
        }

        private void BuildStreetLamp(Transform parent, Vector3 localPos)
        {
            GameObject lamp = new GameObject("District_StreetLamp");
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = localPos;

            // Three-armed cast-iron lamp. (OW_IstanbulLantern is a hand lantern of half a metre: it lay on the ground under a
            // bulb in mid-air, and the post existed only as collision.)
            GameObject post = WorldKit.Place("Prop_QuayLamp", lamp.transform, Vector3.zero);
            MeshRenderer mr = null;
            float lightY = 4.2f;

            if (post != null)
            {
                WorldPhysicsSolidifier.EnsureTrunkCollider(lamp, radius: 0.16f, height: 3.6f);
                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "LampBulb";
                bulb.transform.SetParent(lamp.transform, false);
                bulb.transform.localPosition = new Vector3(0f, lightY, 0f);
                bulb.transform.localScale = new Vector3(0.16f, 0.2f, 0.16f);
                Destroy(bulb.GetComponent<Collider>());
                mr = SetupMeshMat(bulb, _lampBulbMat, castShadows: false);
            }
            else
            {
                lightY = 5.7f;
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = "LampPole";
                pole.transform.SetParent(lamp.transform, false);
                pole.transform.localPosition = new Vector3(0f, 2.8f, 0f);
                pole.transform.localScale = new Vector3(0.14f, 2.8f, 0.14f);
                SetupMeshMat(pole, _darkMetalMat, castShadows: false);

                GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bulb.name = "LampBulb";
                bulb.transform.SetParent(lamp.transform, false);
                bulb.transform.localPosition = new Vector3(0f, lightY, 0f);
                bulb.transform.localScale = new Vector3(0.46f, 0.34f, 0.46f);
                Destroy(bulb.GetComponent<Collider>());
                mr = SetupMeshMat(bulb, _lampBulbMat, castShadows: false);
            }

            GameObject ptGo = new GameObject("LampLight");
            ptGo.transform.SetParent(lamp.transform, false);
            ptGo.transform.localPosition = new Vector3(0f, lightY - 0.15f, 0f);
            Light pt = ptGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.84f, 0.56f);
            pt.intensity = 38f;
            pt.range = 38f;
            pt.shadows = LightShadows.None;

            NightLight nl = lamp.AddComponent<NightLight>();
            nl.Configure(pt, mr != null ? new Renderer[] { mr } : Array.Empty<Renderer>(), new Color(1.0f, 0.82f, 0.48f) * 2.2f);
        }

        /// <summary>Inscription slab of a mosque: gilded letters on dark green marble in a moulded frame.</summary>
        private void BuildKitabe(Transform parent, Vector3 localPos, float yaw, string line)
        {
            GameObject board = new GameObject($"Sign_{line}");
            board.transform.SetParent(parent, false);
            board.transform.localPosition = localPos;
            board.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            WorldKit.Place("Dist_Kitabe", board.transform, Vector3.zero, 180f);
            BuildSignTextMesh(board.transform, new Vector3(0f, 0f, -0.10f), Quaternion.identity, line, 0.068f, 44, new Color(0.86f, 0.72f, 0.42f));
        }

        private void BuildSignBoard(Transform parent, Vector3 localPos, float yaw, string line1, string line2, int accent)
        {
            GameObject board = new GameObject($"Sign_{line1}");
            board.transform.SetParent(parent, false);
            board.transform.localPosition = localPos;
            board.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            WorldKit.Place("Dist_Board", board.transform, Vector3.zero, 0f, WorldKit.Accent(accent));
            BuildSignTextMesh(board.transform, new Vector3(0f, 0.22f, -0.14f), Quaternion.identity, line1, 0.10f, 40, Color.white);
            BuildSignTextMesh(board.transform, new Vector3(0f, -0.26f, -0.14f), Quaternion.identity, line2, 0.07f, 30, new Color(0.96f, 0.90f, 0.65f));
        }

        private static Material _sharedDistrictLetteringMat;

        private static void BuildSignTextMesh(Transform parent, Vector3 localPos, Quaternion rot, string text, float charSize, int fontSize, Color col)
        {
            GameObject go = new GameObject("SignText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = charSize;
            tm.fontSize = fontSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = col;

            // Use depth-tested, backface-culled AtlasLettering shader so back-side arch text never bleeds through!
            if (_sharedDistrictLetteringMat == null)
            {
                Shader ls = Resources.Load<Shader>("AtlasLettering");
                if (ls != null && tm.font != null && tm.font.material != null)
                {
                    _sharedDistrictLetteringMat = new Material(ls) { name = "MAT_DistrictLettering" };
                    _sharedDistrictLetteringMat.mainTexture = tm.font.material.mainTexture;
                }
            }
            if (_sharedDistrictLetteringMat != null)
            {
                MeshRenderer mr = tm.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = _sharedDistrictLetteringMat;
            }
        }

        private static InteractableTrigger BuildInvisibleInteractPoint(
            Transform parent, string name, Vector3 localPos, InteractableKind kind, string id, float radius, string promptTr, string promptEn)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            InteractableTrigger trig = go.AddComponent<InteractableTrigger>();
            trig.Configure(kind, id, "ui.btn.interact", radius);
            trig.SetCustomPrompt(promptTr, promptEn);
            return trig;
        }

        private void BuildSlab(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool solid)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!solid)
            {
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
            }
            SetupMeshMat(go, GetWorldTiledMaterial(mat, scale), castShadows: false);
        }

        private void BuildSlopedTerraceFrustum(
            Transform parent, string name, float yBottom, float yTop,
            float bottomW, float bottomD, float topW, float topD, Material mat, float uvScale)
        {
            float bx = bottomW * 0.5f, bz = bottomD * 0.5f;
            float tx = topW * 0.5f, tz = topD * 0.5f;
            Vector3 b0 = new Vector3(-bx, yBottom, -bz), b1 = new Vector3(bx, yBottom, -bz);
            Vector3 b2 = new Vector3(bx, yBottom, bz), b3 = new Vector3(-bx, yBottom, bz);
            Vector3 t0 = new Vector3(-tx, yTop, -tz), t1 = new Vector3(tx, yTop, -tz);
            Vector3 t2 = new Vector3(tx, yTop, tz), t3 = new Vector3(-tx, yTop, tz);

            var verts = new List<Vector3>(20);
            var uvs = new List<Vector2>(20);
            var tris = new List<int>(30);

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool planarXZ)
            {
                int i0 = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                if (planarXZ)
                {
                    uvs.Add(new Vector2(a.x * uvScale, a.z * uvScale));
                    uvs.Add(new Vector2(b.x * uvScale, b.z * uvScale));
                    uvs.Add(new Vector2(c.x * uvScale, c.z * uvScale));
                    uvs.Add(new Vector2(d.x * uvScale, d.z * uvScale));
                }
                else
                {
                    float runW = Vector3.Distance(a, d);
                    float runH = Vector3.Distance(a, b);
                    uvs.Add(new Vector2(0f, 0f));
                    uvs.Add(new Vector2(0f, runH * uvScale));
                    uvs.Add(new Vector2(runW * uvScale, runH * uvScale));
                    uvs.Add(new Vector2(runW * uvScale, 0f));
                }
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
            }

            AddQuad(t0, t3, t2, t1, planarXZ: true);
            AddQuad(b0, t0, t1, b1, planarXZ: false);
            AddQuad(b1, t1, t2, b2, planarXZ: false);
            AddQuad(b2, t2, t3, b3, planarXZ: false);
            AddQuad(b3, t3, t0, b0, planarXZ: false);

            Mesh mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _meshes.Add(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void BuildSlopedRampWithCheeks(
            Transform parent, string name, float xStart, float xSlopeEnd, float xLandEnd,
            float yStart, float yEnd, float halfWidth, float cheekRunPerMeter, Material mat, float uvScale)
        {
            float zStart = halfWidth + yStart * cheekRunPerMeter;
            float zEnd = halfWidth + yEnd * cheekRunPerMeter;

            Vector3 r0L = new Vector3(xStart, yStart, -halfWidth);
            Vector3 r0R = new Vector3(xStart, yStart, halfWidth);
            Vector3 r1L = new Vector3(xSlopeEnd, yEnd, -halfWidth);
            Vector3 r1R = new Vector3(xSlopeEnd, yEnd, halfWidth);
            Vector3 r2L = new Vector3(xLandEnd, yEnd, -halfWidth);
            Vector3 r2R = new Vector3(xLandEnd, yEnd, halfWidth);

            Vector3 g0L = new Vector3(xStart, 0f, -zStart);
            Vector3 g0R = new Vector3(xStart, 0f, zStart);
            Vector3 g1L = new Vector3(xSlopeEnd, 0f, -zEnd);
            Vector3 g1R = new Vector3(xSlopeEnd, 0f, zEnd);
            Vector3 g2L = new Vector3(xLandEnd, 0f, -zEnd);
            Vector3 g2R = new Vector3(xLandEnd, 0f, zEnd);

            var verts = new List<Vector3>(32);
            var uvs = new List<Vector2>(32);
            var tris = new List<int>(48);

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i0 = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(a.x * uvScale, a.z * uvScale));
                uvs.Add(new Vector2(b.x * uvScale, b.z * uvScale));
                uvs.Add(new Vector2(c.x * uvScale, c.z * uvScale));
                uvs.Add(new Vector2(d.x * uvScale, d.z * uvScale));
                tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
            }

            AddQuad(r0L, r0R, r1R, r1L); // Main sloped approach (~12.7°)
            AddQuad(r1L, r1R, r2R, r2L); // Flush gate landing
            AddQuad(r0R, g0R, g1R, r1R); // North walkable stone cheek (~30.4°)
            AddQuad(r1R, g1R, g2R, r2R); // North landing cheek (~28.4°)
            AddQuad(r1L, g1L, g0L, r0L); // South walkable stone cheek (~30.4°)
            AddQuad(r2L, g2L, g1L, r1L); // South landing cheek (~28.4°)
            AddQuad(g0R, r0R, r0L, g0L); // West toe bevel (0.06 m flush step)
            AddQuad(g2L, r2L, r2R, g2R); // East end cap (embedded in courtyard slab)

            Mesh mesh = new Mesh { name = name + "_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _meshes.Add(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void BuildWall(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            SetupMeshMat(go, GetWorldTiledMaterial(mat, scale), castShadows: true);
        }

        private void BuildDecorativeBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            SetupMeshMat(go, GetWorldTiledMaterial(mat, scale), castShadows: false);
        }

        private static MeshRenderer SetupMeshMat(GameObject go, Material mat, bool castShadows)
        {
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return mr;
        }

        // =====================================================================
        // INTERACTIVE STALLS, FOUNTAINS, BAKERY, MARKET & VIEWPOINT HANDLER
        // =====================================================================
        private void HandleDistrictInteracted(InteractableTrigger trig)
        {
            if (trig == null || string.IsNullOrEmpty(trig.InteractableId)) return;
            if (!trig.InteractableId.StartsWith("district_", StringComparison.Ordinal)) return;
            if (Time.time - _lastInteractTime < 0.65f) return;
            _lastInteractTime = Time.time;

            bool en = LocalizationService.IsEnglish;
            PlayerModeController mode = PlayerModeController.Instance;
            SaveManager sm = SaveManager.Instance;
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            Vector3 p = mode != null ? mode.ActiveWorldPosition : Vector3.zero;

            switch (trig.InteractableId)
            {
                case "district_abdurrahman_fountain":
                case "district_mimarsinan_fountain":
                    needs?.ApplyMealRestore(12f, 22f, 10f);
                    GameFeelAudio.PlayUiClick();
                    GameFeelAudio.SpawnBurst(p + Vector3.up * 1.2f, new Color(0.28f, 0.80f, 0.98f), count: 8, spread: 0.4f);
                    mode?.RaiseStatusMessage(en
                        ? "💧 Refreshed with ice-cold Kuzeyyaka Island fountain water! (+22 Energy)"
                        : "💧 Buz gibi çeşme suyundan ferahladın! (+22 Enerji)");
                    break;

                case "district_abdurrahman_tea":
                    if (sm != null && !sm.TrySpend(15))
                    {
                        mode?.RaiseStatusMessage(en ? "Hot tea & simit costs 15 ₺!" : "Çay & simit 15 ₺!");
                        return;
                    }
                    needs?.ApplyMealRestore(30f, 26f, 10f);
                    GameFeelAudio.PlayCoinChime();
                    mode?.RaiseStatusMessage(en
                        ? "🫖 Enjoyed hot Turkish tea & crispy simit at Kent Meydanı! (-15 ₺)"
                        : "🫖 Kent Meydanı'nda taze çay & çıtır simit keyfi! (-15 ₺)");
                    break;

                case "district_mehmetakif_bakery":
                    if (sm != null && !sm.TrySpend(25))
                    {
                        mode?.RaiseStatusMessage(en ? "Warm pastry pack costs 25 ₺!" : "Sıcak poğaça paketi 25 ₺!");
                        return;
                    }
                    PlayerBackpackInventory.EnsureInstance().AddItem(
                        "item_pogaca_pack", "Sıcak Poğaça Paketi", "Warm Pastry Pack", 2,
                        hungerRestore: 38f, energyRestore: 28f, healthRestore: 12f,
                        ConsumeAnimKind.EatFood, ShopPropVisual.FreshFruit);
                    GameFeelAudio.PlayCoinChime();
                    mode?.RaiseStatusMessage(en
                        ? "🥐 Packed 2 warm pastries into your Backpack! (-25 ₺)"
                        : "🥐 2 adet sıcak poğaça çantana eklendi! (-25 ₺)");
                    break;

                case "district_hasanpasa_kiosk":
                    if (sm != null && !sm.TrySpend(30))
                    {
                        mode?.RaiseStatusMessage(en ? "Ayran & Fruit Bag costs 30 ₺!" : "Ayran & Meyve Çantası 30 ₺!");
                        return;
                    }
                    PlayerBackpackInventory.EnsureInstance().AddItem(
                        "item_fruit_bag", "Meyve Çantası", "Fruit Bag", 2,
                        hungerRestore: 36f, energyRestore: 28f, healthRestore: 14f,
                        ConsumeAnimKind.EatFood, ShopPropVisual.FreshFruit);
                    needs?.ApplyMealRestore(14f, 20f, 8f);
                    GameFeelAudio.PlayCoinChime();
                    mode?.RaiseStatusMessage(en
                        ? "🥤 Drank cold Ayran & packed a Fruit Bag in Zeytinlik Park! (-30 ₺)"
                        : "🥤 Soğuk ayranını içtin & Meyve Çantası çantana eklendi! (-30 ₺)");
                    break;

                case "district_battalgazi_pazar":
                    if (sm != null && !sm.TrySpend(35))
                    {
                        mode?.RaiseStatusMessage(en ? "Fresh Bazaar Fruit Bag costs 35 ₺!" : "Semt Pazarı Meyve Çantası 35 ₺!");
                        return;
                    }
                    PlayerBackpackInventory.EnsureInstance().AddItem(
                        "item_pazar_fruit_bag", "Pazar Meyve Çantası", "Bazaar Fruit Bag", 3,
                        hungerRestore: 42f, energyRestore: 32f, healthRestore: 18f,
                        ConsumeAnimKind.EatFood, ShopPropVisual.FreshFruit);
                    GameFeelAudio.PlayCoinChime();
                    NeighborhoodReputation.AddReputation(8);
                    mode?.RaiseStatusMessage(en
                        ? "🍎 Packed 3 servings of fresh Taşköprü Bazaar Fruit into your Backpack! (-35 ₺)"
                        : "🍎 Taşköprü Semt Pazarı'ndan 3 porsiyon taze meyve çantana eklendi! (-35 ₺)");
                    break;

                case "district_mimarsinan_icecream":
                    if (sm != null && !sm.TrySpend(20))
                    {
                        mode?.RaiseStatusMessage(en ? "Maraş ice cream costs 20 ₺!" : "Maraş dondurması 20 ₺!");
                        return;
                    }
                    needs?.ApplyMealRestore(24f, 30f, 12f);
                    GameFeelAudio.PlayCoinChime();
                    mode?.RaiseStatusMessage(en
                        ? "🍦 Enjoyed authentic Maraş ice cream at Defne Park! (-20 ₺)"
                        : "🍦 Defne Parkı'nda nefis Maraş dondurması yedin! (-20 ₺)");
                    break;

                case "district_turgutreis_tea":
                    if (sm != null && !sm.TrySpend(30))
                    {
                        mode?.RaiseStatusMessage(en ? "Samovar tea & gözleme costs 30 ₺!" : "Semaver çayı & gözleme 30 ₺!");
                        return;
                    }
                    needs?.ApplyMealRestore(48f, 38f, 18f);
                    GameFeelAudio.PlayCoinChime();
                    mode?.RaiseStatusMessage(en
                        ? "🫖 Enjoyed samovar tea & fresh gözleme under Çamtepe pines! (-30 ₺)"
                        : "🫖 Çamtepe çamlarının altında semaver çayı & gözleme keyfi! (-30 ₺)");
                    break;

                case "district_aydos_viewpoint":
                    needs?.RestoreEnergy(25f);
                    NeighborhoodReputation.AddReputation(12);
                    GameFeelAudio.PlayMilestoneFanfare();
                    GameFeelAudio.SpawnBurst(p + Vector3.up * 1.6f, new Color(0.98f, 0.78f, 0.26f), count: 14, spread: 0.7f);
                    mode?.RaiseStatusMessage(en
                        ? "🏰 Breathtaking view from Historic Fener Castle overlooking all 7 Kuzeyyaka districts! (+25 Energy)"
                        : "🏰 Tarihi Fener Kalesi'nden tüm Kuzeyyaka ayaklarının altında! (+25 Enerji · +12 Saygınlık)");
                    break;
            }
        }
    }
}
