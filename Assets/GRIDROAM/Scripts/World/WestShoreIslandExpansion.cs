using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Zero-package-size ISTANBUL SIDE EXPANSION (West of Sultanbeyli, X: -500 .. -960, Z: -380 .. +380):
    /// Built 100% with batched SceneryMesh + existing shared PBR textures (0 extra MB in APK/IPA, UploadMeshData(true),
    /// ShadowCastingMode.Off, 0 extra PointLights, per-district distance culling for locked 60 FPS on mobile):
    ///
    /// 1. TEM / Boğaz Bağlantı Otoyolu (X: -350 -> -555, Z: 0): Connects Sultanbeyli West Ring straight to the Bosphorus.
    /// 2. 15 Temmuz Şehitler / Boğaz Köprüsü (X: -555 -> -765, Z: 0): Fully drivable suspension bridge with twin 38m pylons,
    ///    catenary cables, guardrails & intercontinental crossing bonus (+40 TL).
    /// 3. İstanbul Boğazı & 3 Animated Şehir Hatları Ferries (X: -575 .. -745, Z: -440 .. +440).
    /// 4. Üsküdar Sahili & Kız Kulesi (Maiden's Tower on islet @ -625, -170 + waterfront promenade @ -550, -170).
    /// 5. Kadıköy Sahil & Boğa Meydanı (-530, +210): Bronze Bull statue plaza, Moda cafes & coastal avenue.
    /// 6. Galata Kulesi & İstiklal Caddesi (-855, +195): 34m Galata Tower, animated red nostalgic tramway & Beyoğlu plaza.
    /// 7. Sultanahmet Meydanı & Tarihi Yarımada (-855, -195): 6-minaret Blue Mosque silhouette, Obelisk, German Fountain & Tour Hub.
    /// </summary>
    public sealed class WestShoreIslandExpansion : MonoBehaviour
    {
        public static WestShoreIslandExpansion Instance { get; private set; }

        public static readonly Vector3 BosphorusBridgeCenter = new(-660f, 8.6f, 0f);
        public static readonly Vector3 UskudarShoreCenter    = new(-548f, 0f, -170f);
        public static readonly Vector3 MaidensTowerCenter    = new(-625f, 0f, -170f);
        public static readonly Vector3 KadikoyPlazaCenter    = new(-530f, 0f,  210f);
        public static readonly Vector3 ModaShoreCenter       = new(-552f, 0f,  280f);
        public static readonly Vector3 BesiktasSquareCenter  = new(-805f, 0f,  100f);
        public static readonly Vector3 GalataPlazaCenter     = new(-855f, 0f,  195f);
        public static readonly Vector3 SultanahmetCenter     = new(-855f, 0f, -195f);
        public static readonly Vector3 GrandBazaarCenter     = new(-938f, 0f, -195f);

        private sealed class CulledZone
        {
            public GameObject Root;
            public Vector3 Center;
            public float CullDistSq;
        }

        private readonly List<CulledZone> _zones = new(8);
        private readonly List<Object> _owned = new(96);
        private readonly List<(Transform tr, float x, float zMin, float zMax, float speed, float dir)> _ferries = new(4);
        private Transform _istiklalTram;
        private Transform _kizKulesiBeacon;
        private float _tramPhase;
        private float _cullTimer;
        private bool _subscribed;

        // Bridge crossing tracker (awards intercontinental bonus once per 90s)
        private int _lastContinentSide; // +1 = Asia (X > -610), -1 = Europe (X < -710)
        private float _bridgeBonusCooldownUntil;

        // Interactive triggers & cooldowns
        private InteractableTrigger _uskudarTrigger;
        private InteractableTrigger _kadikoyTrigger;
        private InteractableTrigger _modaTrigger;
        private InteractableTrigger _besiktasTrigger;
        private InteractableTrigger _galataTrigger;
        private InteractableTrigger _sultanahmetTrigger;
        private InteractableTrigger _grandBazaarTrigger;
        private float _uskudarCd, _kadikoyCd, _modaCd, _besiktasCd, _galataCd, _sultanahmetCd, _grandBazaarCd;

        // Shared materials
        private Material _asphaltMat;
        private Material _bosphorusMat;
        private Material _bridgeSteelMat;
        private Material _concreteMat;
        private Material _detailWoodMat;
        private Material _detailStoneMat;
        private Material _detailPlasterMat;
        private Material _detailRoofMat;
        private Material _detailPlainMat;
        private Shader _litShader;
        private Shader _detailShader;

        private static readonly Color Iron       = new(0.16f, 0.18f, 0.21f);
        private static readonly Color Steel      = new(0.76f, 0.79f, 0.83f);
        private static readonly Color SteelDark  = new(0.28f, 0.31f, 0.36f);
        private static readonly Color BridgeBlue = new(0.20f, 0.42f, 0.72f);
        private static readonly Color StoneCream = new(0.88f, 0.85f, 0.78f);
        private static readonly Color StoneWarm  = new(0.76f, 0.70f, 0.60f);
        private static readonly Color DomeLead   = new(0.42f, 0.46f, 0.50f);
        private static readonly Color Bronze     = new(0.36f, 0.26f, 0.16f);
        private static readonly Color WoodWarm   = new(0.74f, 0.54f, 0.34f);
        private static readonly Color TramRed    = new(0.84f, 0.12f, 0.14f);
        private static readonly Color WhitePaint = new(0.95f, 0.95f, 0.93f);
        private static readonly Color GoldGlow   = new(1.0f, 0.82f, 0.30f);
        private static readonly Color TealAccent = new(0.14f, 0.72f, 0.74f);
        private static readonly Color PineGreen  = new(0.16f, 0.38f, 0.19f);

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_WestShoreIsland");
            go.AddComponent<WestShoreIslandExpansion>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            InitMaterials();
            BuildIstanbulHighwaysAndBosphorus();
            BuildBosphorusSuspensionBridge();
            BuildUskudarAndMaidensTower();
            BuildKadikoyBogaSquare();
            BuildModaShoreAndPier();
            BuildBesiktasAndDolmabahce();
            BuildGalataAndIstiklal();
            BuildSultanahmetSquare();
            BuildKapalicarsiGrandBazaar();

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                Vector3 p0 = mode.ActiveWorldPosition;
                for (int i = 0; i < _zones.Count; i++)
                {
                    CulledZone z = _zones[i];
                    if (z.Root != null) z.Root.SetActive((p0 - z.Center).sqrMagnitude <= z.CullDistSq);
                }
                mode.OnInteracted += HandleInteracted;
                mode.RefreshInteractablesCache();
                _subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribed && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            }
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            PlayerModeController mode = PlayerModeController.Instance;
            Vector3 playerPos = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
            bool inIstanbulSide = playerPos.x < -310f;

            // Animate Bosphorus Ferries (Şehir Hatları Vapurları — only when near Bosphorus/Istanbul!)
            if (inIstanbulSide)
            {
                for (int i = 0; i < _ferries.Count; i++)
                {
                    var f = _ferries[i];
                    if (f.tr == null || !f.tr.gameObject.activeInHierarchy) continue;
                    Vector3 p = f.tr.position;
                    p.z += f.speed * f.dir * dt;
                    if (p.z > f.zMax) { p.z = f.zMax; f.dir = -1f; f.tr.rotation = Quaternion.Euler(0f, 180f, 0f); }
                    else if (p.z < f.zMin) { p.z = f.zMin; f.dir = 1f; f.tr.rotation = Quaternion.identity; }
                    p.y = 0.25f + Mathf.Sin(Time.time * 1.8f + i * 2.1f) * 0.06f;
                    f.tr.position = p;
                    _ferries[i] = f;
                }

                // Animate Nostalgic Red İstiklal Tramway
                if (_istiklalTram != null && _istiklalTram.gameObject.activeInHierarchy)
                {
                    _tramPhase += dt * 0.14f;
                    float t = Mathf.PingPong(_tramPhase, 1f);
                    float z = Mathf.Lerp(GalataPlazaCenter.z - 42f, GalataPlazaCenter.z + 42f, t);
                    _istiklalTram.position = new Vector3(GalataPlazaCenter.x - 24f, 0.22f, z);
                }

                if (_kizKulesiBeacon != null && _kizKulesiBeacon.gameObject.activeInHierarchy)
                {
                    _kizKulesiBeacon.Rotate(0f, 42f * dt, 0f, Space.Self);
                }
            }

            // Check Bosphorus Bridge intercontinental crossing bonus
            if (mode != null)
            {
                Vector3 pos = mode.ActiveWorldPosition;
                if (pos.x > -590f && pos.x < -420f)
                {
                    if (_lastContinentSide == -1 && Time.time >= _bridgeBonusCooldownUntil)
                    {
                        _bridgeBonusCooldownUntil = Time.time + 90f;
                        SaveManager.Instance?.AddMoney(40);
                        GameFeelAudio.PlayCoinChime();
                        mode.RaiseStatusMessage(En
                            ? "🌉 Crossed Göksu Bridge to the East Shore! +40 ₺"
                            : "🌉 Göksu Köprüsü'nden Doğu Yakası'na geçtin! +40 ₺");
                    }
                    _lastContinentSide = 1;
                }
                else if (pos.x < -730f)
                {
                    if (_lastContinentSide == 1 && Time.time >= _bridgeBonusCooldownUntil)
                    {
                        _bridgeBonusCooldownUntil = Time.time + 90f;
                        SaveManager.Instance?.AddMoney(40);
                        NeighborhoodReputation.AddReputation(10, En ? "Göksu Strait Crossing" : "Boğaz Geçişi");
                        GameFeelAudio.PlayMilestoneFanfare();
                        mode.RaiseStatusMessage(En
                            ? "🌉 Welcome to the West Shore of Kuzeyyaka Island! +40 ₺ · +10 Rep"
                            : "🌉 Göksu Köprüsü'nden Kuzeyyaka Adası Batı Yakası'na hoş geldin! +40 ₺ · +10 Saygınlık");
                    }
                    _lastContinentSide = -1;
                }

                // Distance culling for 60 FPS mobile performance
                _cullTimer -= dt;
                if (_cullTimer <= 0f)
                {
                    _cullTimer = 0.65f;
                    for (int i = 0; i < _zones.Count; i++)
                    {
                        CulledZone z = _zones[i];
                        if (z.Root == null) continue;
                        bool show = (pos - z.Center).sqrMagnitude <= z.CullDistSq;
                        if (z.Root.activeSelf != show) z.Root.SetActive(show);
                    }
                }
            }
        }

        // =====================================================================
        // MATERIALS (reuses existing Resources textures -> 0 B package growth!)
        // =====================================================================
        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _detailShader = Resources.Load<Shader>("LakeDetails") ?? _litShader;

            _asphaltMat = MakeLitMat("MAT_IstanbulAsphalt", new Color(0.24f, 0.25f, 0.27f), 0.20f,
                "hamidiye_asphalt_albedo", new Vector2(18f, 2f), "hamidiye_asphalt_normal", 0.55f);

            _bridgeSteelMat = MakeLitMat("MAT_BosphorusBridgeSteel", new Color(0.88f, 0.89f, 0.91f), 0.48f,
                "hamidiye_concrete_slab_albedo", Vector2.one, "ph_plaster_normal", 0.28f, metallic: 0.36f);

            _concreteMat = MakeLitMat("MAT_BosphorusConcrete", new Color(0.74f, 0.73f, 0.70f), 0.24f,
                "hamidiye_concrete_slab_albedo", Vector2.one, "ph_plaster_normal", 0.50f, metallic: 0.04f);

            // Realistic animated Bosphorus Strait water shader (same periodic wave-slope technique as LakeScenery)
            Shader seaShader = Resources.Load<Shader>("BosphorusSurface");
            if (seaShader != null)
            {
                _bosphorusMat = new Material(seaShader) { name = "MAT_BosphorusWater" };
                _bosphorusMat.SetTexture("_Waves", BuildBosphorusSlopes());
                _owned.Add(_bosphorusMat);
            }
            else
            {
                _bosphorusMat = MakeLitMat("MAT_BosphorusWater", new Color(0.03f, 0.16f, 0.26f, 0.96f), 0.90f, null, Vector2.one);
                if (_bosphorusMat != null && _bosphorusMat.HasProperty("_Metallic"))
                {
                    _bosphorusMat.SetFloat("_Metallic", 0.25f);
                }
            }

            _detailWoodMat    = MakeDetailMat("MAT_IstWood",    "ph_woodplanks_albedo");
            _detailStoneMat   = MakeDetailMat("MAT_IstStone",   "ph_cobblestone_albedo");
            _detailPlasterMat = MakeDetailMat("MAT_IstPlaster", "facade_plaster_weathered_albedo");
            _detailRoofMat    = MakeDetailMat("MAT_IstRoof",    "ph_rooftiles_albedo");
            _detailPlainMat   = MakeDetailMat("MAT_IstPlain",   null);
        }

        // Periodic filtered noise wave-slope texture (adapted from LakeScenery.BuildSlopes, 0 extra package bytes!)
        private Texture2D BuildBosphorusSlopes()
        {
            const int size = 128;
            var noise = new float[size * size];
            var temp = new float[noise.Length];
            var pixels = new Color32[noise.Length];
            var random = new System.Random(1453);
            for (int i = 0; i < noise.Length; i++) noise[i] = (float)random.NextDouble();
            int At(int x, int y) => (y & (size - 1)) * size + (x & (size - 1));
            for (int pass = 0; pass < 3; pass++)
            {
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    temp[At(x, y)] = (noise[At(x - 1, y)] + 2f * noise[At(x, y)] + noise[At(x + 1, y)]) * 0.25f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    noise[At(x, y)] = (temp[At(x, y - 1)] + 2f * temp[At(x, y)] + temp[At(x, y + 1)]) * 0.25f;
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = noise[At(x + 1, y)] - noise[At(x - 1, y)];
                float b = noise[At(x, y + 1)] - noise[At(x, y - 1)];
                pixels[At(x, y)] = new Color(0.5f + a, 0.5f + 1.45f * b, 1f);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            _owned.Add(tex);
            return tex;
        }

        private Material MakeLitMat(string name, Color col, float smooth, string texName, Vector2 tiling,
            string normalTexName = null, float bumpScale = 0.5f, float metallic = 0f)
        {
            var m = new Material(_litShader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (!string.IsNullOrEmpty(texName))
            {
                Texture2D t = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + texName);
                if (t != null)
                {
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", tiling); }
                    if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", tiling); }
                }
            }
            if (!string.IsNullOrEmpty(normalTexName))
            {
                Texture2D n = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalTexName);
                if (n != null && m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", n);
                    m.SetTextureScale("_BumpMap", tiling);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            _owned.Add(m);
            return m;
        }

        private Material MakeDetailMat(string name, string texName)
        {
            var m = new Material(_detailShader) { name = name };
            if (!string.IsNullOrEmpty(texName))
            {
                Texture2D t = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + texName);
                if (t != null)
                {
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
                    if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
                }
            }
            _owned.Add(m);
            return m;
        }

        private GameObject CommitMesh(Transform parent, string name, SceneryMesh sm, Material mat)
        {
            Mesh mesh = sm.Finish(name);
            _owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static void AddPitchedHipRoof(SceneryMesh roof, SceneryMesh chimneyMesh, Vector3 baseCenter, float w, float d, float h, Color roofCol)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            float rw = Mathf.Max(0.35f, hw - h * 0.72f);
            float rd = Mathf.Max(0.35f, hd - h * 0.72f);
            Vector3 b0 = baseCenter + new Vector3(-hw, 0f, -hd);
            Vector3 b1 = baseCenter + new Vector3( hw, 0f, -hd);
            Vector3 b2 = baseCenter + new Vector3( hw, 0f,  hd);
            Vector3 b3 = baseCenter + new Vector3(-hw, 0f,  hd);
            Vector3 t0 = baseCenter + new Vector3(-rw, h, -rd);
            Vector3 t1 = baseCenter + new Vector3( rw, h, -rd);
            Vector3 t2 = baseCenter + new Vector3( rw, h,  rd);
            Vector3 t3 = baseCenter + new Vector3(-rw, h,  rd);
            roof.Face(b0, b1, t1, t0, roofCol); // south slope
            roof.Face(b1, b2, t2, t1, roofCol); // east slope
            roof.Face(b2, b3, t3, t2, roofCol); // north slope
            roof.Face(b3, b0, t0, t3, roofCol); // west slope
            roof.Face(t0, t1, t2, t3, roofCol); // ridge flat cap
            // Brick chimney rising cleanly through the pitched roof
            chimneyMesh.Box(baseCenter + new Vector3(hw * 0.35f, h * 0.72f, -hd * 0.25f), new Vector3(0.75f, h * 0.95f, 0.75f), StoneWarm);
        }

        private static void AddSolid(Transform parent, string name, Vector3 pos, Vector3 size, Quaternion rot = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            if (rot != default) go.transform.localRotation = rot;
            go.AddComponent<BoxCollider>().size = size;
        }

        private void AddRoad(Transform parent, string name, Vector3 pos, Vector3 size, bool withCollider = false, Quaternion rot = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            if (rot != default) go.transform.rotation = rot;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _asphaltMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            if (!withCollider) Destroy(go.GetComponent<Collider>());
        }

        // =====================================================================
        // 1. TEM CONNECTION HIGHWAY, EUROPEAN/ASIAN COASTAL BOULEVARDS & BOSPHORUS
        // =====================================================================
        private void BuildIstanbulHighwaysAndBosphorus()
        {
            Transform root = new GameObject("Istanbul_RoadsAndBosphorus").transform;
            root.SetParent(transform, false);

            // TEM / Boğaz Bağlantı Otoyolu: Sultanbeyli West Ring (-350, 0) -> Bridge East Approach (-555, 0)
            AddRoad(root, "TEM_BosphorusHighway", new Vector3(-452.5f, 0.018f, 0f), new Vector3(208f, 0.03f, 14f));
            // Asian Side Coastal Boulevard (Üsküdar <-> Kadıköy <-> Moda, X = -530)
            AddRoad(root, "Anadolu_SahilYolu", new Vector3(-530f, 0.016f, 40f), new Vector3(12f, 0.03f, 520f));
            // European Side Coastal Boulevard (Galata <-> Beşiktaş <-> Bridge <-> Sultanahmet, X = -785)
            AddRoad(root, "Avrupa_SahilYolu", new Vector3(-785f, 0.016f, 0f), new Vector3(14f, 0.03f, 460f));
            // European Branch Avenues into Galata (+195), Sultanahmet & Kapalıçarşı (-195)
            AddRoad(root, "Galata_Connector",      new Vector3(-820f, 0.016f,  195f), new Vector3(84f, 0.03f, 12f));
            AddRoad(root, "Sultanahmet_Connector", new Vector3(-862f, 0.016f, -195f), new Vector3(168f, 0.03f, 12f));
            // Bridge West exit into European Coastal Blvd
            AddRoad(root, "Bridge_WestExit", new Vector3(-775f, 0.018f, 0f), new Vector3(24f, 0.03f, 14f));

            // Lane dashes + overhead Turkish Highway Gantry Sign ("İSTANBUL · BOĞAZ KÖPRÜSÜ →")
            var mark = new SceneryMesh();
            for (float x = -544f; x <= -362f; x += 14f)
                mark.Box(new Vector3(x, 0.04f, 0f), new Vector3(5.5f, 0.014f, 0.24f), GoldGlow);
            for (float z = -210f; z <= 210f; z += 14f)
            {
                mark.Box(new Vector3(-530f, 0.04f, z), new Vector3(0.22f, 0.014f, 5.5f), WhitePaint);
                mark.Box(new Vector3(-785f, 0.04f, z), new Vector3(0.24f, 0.014f, 5.5f), GoldGlow);
            }
            // Highway Gantry Arch at X = -420
            mark.Box(new Vector3(-420f, 3.4f, -8.2f), new Vector3(0.45f, 6.8f, 0.45f), Steel);
            mark.Box(new Vector3(-420f, 3.4f,  8.2f), new Vector3(0.45f, 6.8f, 0.45f), Steel);
            mark.Box(new Vector3(-420f, 6.6f,  0f),   new Vector3(0.45f, 1.5f, 17.2f), new Color(0.06f, 0.44f, 0.24f));
            CommitMesh(root, "Istanbul_RoadMarkings", mark, _detailPlainMat);

            // THE BOSPHORUS STRAIT (170m wide x 880m long realistic animated SWIMMABLE sea using BosphorusSurface.shader!)
            // Visual dark seabed sits just above the deep seabed collider (Y = -2.30m) so players can swim & dive!
            var seabed = new SceneryMesh();
            seabed.Box(new Vector3(-660f, -2.35f, 0f), new Vector3(174f, 0.2f, 884f), new Color(0.02f, 0.05f, 0.09f));
            CommitMesh(root, "Istanbul_BosphorusSeabed", seabed, _detailPlainMat);

            var seaMesh = new SceneryMesh();
            const int cols = 12;
            const int rows = 44;
            float xMin = -745f, xMax = -575f;
            float zMin = -440f, zMax =  440f;
            int[,] grid = new int[cols + 1, rows + 1];
            for (int ix = 0; ix <= cols; ix++)
            {
                float tx = ix / (float)cols;
                float wx = Mathf.Lerp(xMin, xMax, tx);
                for (int iz = 0; iz <= rows; iz++)
                {
                    float tz = iz / (float)rows;
                    float wz = Mathf.Lerp(zMin, zMax, tz);
                    grid[ix, iz] = seaMesh.Point(new Vector3(wx, 0.08f, wz), Color.white, new Vector2(tx, tz));
                }
            }
            for (int ix = 0; ix < cols; ix++)
            for (int iz = 0; iz < rows; iz++)
            {
                seaMesh.Quad(grid[ix, iz], grid[ix, iz + 1], grid[ix + 1, iz + 1], grid[ix + 1, iz]);
            }
            GameObject seaGo = CommitMesh(root, "Istanbul_BosphorusStrait", seaMesh, _bosphorusMat);
            var seaRenderer = seaGo.GetComponent<MeshRenderer>();
            if (seaRenderer != null) seaRenderer.receiveShadows = false;
            // Real swimmable WaterZone (surface Y = 0.08m, seabed Y = -2.30m; bridge deck at Y = 8.2m stays above water!)
            var bosphorusWaterZone = seaGo.AddComponent<WaterZone>();
            bosphorusWaterZone.Configure(new Vector3(-660f, 0f, 0f), new Vector3(170f, 3.2f, 880f), surfaceY: 0.08f, floorY: -2.30f);

            // Layered Cobblestone Quay Seawalls (Rıhtım) with stone coping, iron bollards & waterfront lamps
            var quayStone = new SceneryMesh();
            var quayCap   = new SceneryMesh();
            var quayTrim  = new SceneryMesh();
            quayStone.Box(new Vector3(-573.8f, 0.34f, 0f), new Vector3(3.6f, 0.72f, 880f), StoneWarm);
            quayStone.Box(new Vector3(-746.2f, 0.34f, 0f), new Vector3(3.6f, 0.72f, 880f), StoneWarm);
            quayCap.Box(new Vector3(-574.9f, 0.74f, 0f), new Vector3(1.1f, 0.14f, 880f), StoneCream);
            quayCap.Box(new Vector3(-745.1f, 0.74f, 0f), new Vector3(1.1f, 0.14f, 880f), StoneCream);
            for (float z = -340f; z <= 340f; z += 22f)
            {
                if (Mathf.Abs(z) < 16f) continue; // keep bridge approach clear
                // Iron mooring bollards (baba) along both shores
                quayTrim.Tube(new Vector3(-574.9f, 0.78f, z), new Vector3(-574.9f, 1.18f, z), 0.18f, Iron, 8);
                quayTrim.Tube(new Vector3(-745.1f, 0.78f, z), new Vector3(-745.1f, 1.18f, z), 0.18f, Iron, 8);
                // Classic Bosphorus waterfront streetlamps every 44m
                if (((int)Mathf.Round(z)) % 44 == 0)
                {
                    quayTrim.Tube(new Vector3(-572.6f, 0.72f, z), new Vector3(-572.6f, 5.2f, z), 0.09f, Iron, 6);
                    quayTrim.Box(new Vector3(-572.6f, 5.35f, z), new Vector3(0.42f, 0.42f, 0.42f), GoldGlow);
                    quayTrim.Tube(new Vector3(-747.4f, 0.72f, z), new Vector3(-747.4f, 5.2f, z), 0.09f, Iron, 6);
                    quayTrim.Box(new Vector3(-747.4f, 5.35f, z), new Vector3(0.42f, 0.42f, 0.42f), GoldGlow);
                }
            }
            CommitMesh(root, "Bosphorus_Seawalls", quayStone, _detailStoneMat);
            CommitMesh(root, "Bosphorus_SeawallCap", quayCap, _detailPlasterMat);
            CommitMesh(root, "Bosphorus_SeawallTrim", quayTrim, _detailPlainMat);

            // 3 Animated Iconic White-and-Yellow Şehir Hatları Istanbul Ferries!
            SpawnFerry(root, "SehirHatlari_Vapur_1", -605f, -340f, 340f, 8.5f,  1f, -80f);
            SpawnFerry(root, "SehirHatlari_Vapur_2", -660f, -340f, 340f, 7.2f, -1f, 140f);
            SpawnFerry(root, "SehirHatlari_Vapur_3", -712f, -340f, 340f, 9.0f,  1f, -220f);
        }

        private void SpawnFerry(Transform parent, string name, float x, float zMin, float zMax, float spd, float dir, float startZ)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 0.14f, startZ);
            if (dir < 0f) go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // Authentic multi-deck Istanbul Şehir Hatları Vapuru (tapered bow/stern hull, framed salon windows,
            // teak promenade decks, lifeboats, lifebuoys, captain's bridge, radar mast & classic yellow funnel!)
            var hull = new SceneryMesh();
            var deck = new SceneryMesh();
            var trim = new SceneryMesh();

            Color hullRed  = new(0.56f, 0.14f, 0.12f);
            Color hullNavy = new(0.11f, 0.15f, 0.22f);
            Color buoyOrg  = new(0.96f, 0.34f, 0.08f);

            // 1. Tapered Ship Hull built from 5 longitudinal cross-sections (pointed bow +13.5m -> curved stern -12.5m)
            float[] zs = { -12.4f, -8.5f, 0f, 8.2f, 13.6f };
            float[] hw = {   1.8f,  3.1f, 3.25f, 2.7f, 0.18f };
            for (int i = 0; i < zs.Length - 1; i++)
            {
                float z0 = zs[i], z1 = zs[i + 1];
                float w0 = hw[i], w1 = hw[i + 1];
                // Red anti-fouling lower band (-0.30 -> +0.25), navy steel hull (+0.25 -> +1.15), white bulwark (+1.15 -> +1.78)
                for (int side = -1; side <= 1; side += 2)
                {
                    float s = side;
                    Vector3 a0 = new(s * w0 * 0.88f, -0.30f, z0), a1 = new(s * w1 * 0.88f, -0.30f, z1);
                    Vector3 b0 = new(s * w0 * 0.96f,  0.25f, z0), b1 = new(s * w1 * 0.96f,  0.25f, z1);
                    Vector3 c0 = new(s * w0,          1.15f, z0), c1 = new(s * w1,          1.15f, z1);
                    Vector3 d0 = new(s * w0,          1.78f, z0), d1 = new(s * w1,          1.78f, z1);
                    if (side > 0)
                    {
                        trim.Face(a0, a1, b1, b0, hullRed);
                        trim.Face(b0, b1, c1, c0, hullNavy);
                        hull.Face(c0, c1, d1, d0, WhitePaint);
                    }
                    else
                    {
                        trim.Face(a1, a0, b0, b1, hullRed);
                        trim.Face(b1, b0, c0, c1, hullNavy);
                        hull.Face(c1, c0, d0, d1, WhitePaint);
                    }
                }
                // Teak main deck surface between sections
                deck.Face(new(-w0, 1.35f, z0), new(-w1, 1.35f, z1), new(w1, 1.35f, z1), new(w0, 1.35f, z0), WoodWarm);
            }
            // Transom stern wall
            trim.Face(new(-1.8f, -0.30f, -12.4f), new(1.8f, -0.30f, -12.4f), new(1.8f, 1.15f, -12.4f), new(-1.8f, 1.15f, -12.4f), hullNavy);
            hull.Face(new(-1.8f,  1.15f, -12.4f), new(1.8f,  1.15f, -12.4f), new(1.8f, 1.78f, -12.4f), new(-1.8f, 1.78f, -12.4f), WhitePaint);

            // 2. Lower Enclosed Passenger Salon (15.5m long) with 7 individual framed glowing windows per side!
            hull.Box(new Vector3(0f, 2.55f, -0.6f), new Vector3(5.0f, 1.65f, 15.6f), WhitePaint);
            deck.Box(new Vector3(0f, 3.42f, -0.6f), new Vector3(5.8f, 0.14f, 17.2f), WoodWarm); // upper promenade deck
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 2.52f;
                for (int w = -3; w <= 3; w++)
                {
                    float wz = -0.6f + w * 2.0f;
                    trim.Box(new Vector3(sx, 2.62f, wz), new Vector3(0.08f, 0.78f, 1.25f), Iron);
                    trim.Box(new Vector3(sx + side * 0.03f, 2.62f, wz), new Vector3(0.04f, 0.62f, 1.05f), GoldGlow);
                }
                // Upper deck railing + stanchions + orange lifebuoys
                float rx = side * 2.84f;
                trim.Tube(new Vector3(rx, 4.22f, -8.8f), new Vector3(rx, 4.22f, 7.6f), 0.045f, WhitePaint, 6);
                for (float pz = -8.6f; pz <= 7.6f; pz += 2.7f)
                    trim.Tube(new Vector3(rx, 3.45f, pz), new Vector3(rx, 4.22f, pz), 0.035f, WhitePaint, 5);
                trim.Box(new Vector3(rx + side * 0.06f, 3.88f, -3.5f), new Vector3(0.10f, 0.45f, 0.45f), buoyOrg);
                trim.Box(new Vector3(rx + side * 0.06f, 3.88f,  3.5f), new Vector3(0.10f, 0.45f, 0.45f), buoyOrg);
            }

            // 3. Upper Salon Cabin + Covered Canopy Roof + 2 Hanging White Lifeboats!
            hull.Box(new Vector3(0f, 4.28f, -0.8f), new Vector3(4.3f, 1.52f, 11.4f), WhitePaint);
            hull.Box(new Vector3(0f, 5.10f, -0.8f), new Vector3(5.4f, 0.18f, 13.8f), WhitePaint); // sun-deck awning roof
            for (int side = -1; side <= 1; side += 2)
            {
                float ux = side * 2.18f;
                for (int w = -2; w <= 2; w++)
                {
                    float wz = -0.8f + w * 2.0f;
                    trim.Box(new Vector3(ux, 4.35f, wz), new Vector3(0.08f, 0.70f, 1.18f), Iron);
                    trim.Box(new Vector3(ux + side * 0.03f, 4.35f, wz), new Vector3(0.04f, 0.54f, 0.98f), GoldGlow);
                }
                // Hanging lifeboat on davits
                hull.Box(new Vector3(side * 2.48f, 5.38f, -3.2f), new Vector3(0.85f, 0.55f, 2.8f), WhitePaint);
                trim.Box(new Vector3(side * 2.48f, 5.66f, -3.2f), new Vector3(0.88f, 0.10f, 2.84f), buoyOrg);
            }

            // 4. Captain's Bridge Wheelhouse + Mast & Navigation Lights (Red Port, Green Starboard, White Masthead)
            hull.Box(new Vector3(0f, 5.82f, 4.6f), new Vector3(3.6f, 1.28f, 3.0f), WhitePaint);
            trim.Box(new Vector3(0f, 5.95f, 6.12f), new Vector3(3.1f, 0.62f, 0.08f), Iron); // panoramic front bridge glass
            trim.Box(new Vector3(0f, 5.95f, 4.6f),  new Vector3(3.66f, 0.62f, 2.1f), Iron); // side bridge glass
            trim.Tube(new Vector3(0f, 6.45f, 4.8f), new Vector3(0f, 9.4f, 4.4f), 0.07f, WhitePaint, 6); // mast
            trim.Box(new Vector3(0f, 8.2f, 4.55f),  new Vector3(2.2f, 0.08f, 0.08f), WhitePaint); // yardarm
            trim.Box(new Vector3(0f, 9.48f, 4.4f),  new Vector3(0.24f, 0.24f, 0.24f), GoldGlow); // masthead light
            trim.Box(new Vector3( 1.92f, 6.18f, 5.2f), new Vector3(0.20f, 0.20f, 0.20f), new Color(0.15f, 0.95f, 0.35f)); // starboard green
            trim.Box(new Vector3(-1.92f, 6.18f, 5.2f), new Vector3(0.20f, 0.20f, 0.20f), TramRed); // port red

            // 5. Iconic Raked Yellow Şehir Hatları Steam Funnel with Black Top Collar & Red Band!
            trim.Tube(new Vector3(0f, 5.10f, -0.6f), new Vector3(0f, 7.35f, -1.15f), 0.82f, GoldGlow, 12);
            trim.Tube(new Vector3(0f, 6.75f, -1.00f), new Vector3(0f, 7.05f, -1.08f), 0.85f, TramRed, 12);
            trim.Tube(new Vector3(0f, 7.35f, -1.15f), new Vector3(0f, 8.05f, -1.32f), 0.84f, Iron, 12);

            CommitMesh(go.transform, name + "_Hull", hull, _detailPlasterMat);
            CommitMesh(go.transform, name + "_Deck", deck, _detailWoodMat);
            CommitMesh(go.transform, name + "_Trim", trim, _detailPlainMat);

            _ferries.Add((go.transform, x, zMin, zMax, spd, dir));
        }

        // =====================================================================
        // 2. 15 TEMMUZ ŞEHİTLER / BOĞAZ KÖPRÜSÜ (REALISTIC SUSPENSION BRIDGE!)
        // =====================================================================
        private void BuildBosphorusSuspensionBridge()
        {
            GameObject root = new GameObject("Zone_BosphorusBridge");
            root.transform.SetParent(transform, false);
            // Keep bridge ALWAYS active (never culled) so cars can drive across from any distance & see its iconic skyline!

            // East ramp: X = -555 (y=0) -> X = -605 (y=8.2) | slope angle ~9.3°
            float deckY = 8.2f;
            float rampLen = 52f;
            float slopeDeg = Mathf.Atan2(deckY, 50f) * Mathf.Rad2Deg;
            AddRoad(root.transform, "Bridge_EastRamp", new Vector3(-580f, deckY * 0.5f, 0f), new Vector3(rampLen, 0.45f, 14f),
                withCollider: true, rot: Quaternion.Euler(0f, 0f, -slopeDeg));
            // Center elevated suspension deck: X = -605 -> -715 (114m flat span at y=8.2m)
            AddRoad(root.transform, "Bridge_CenterDeck", new Vector3(-660f, deckY, 0f), new Vector3(114f, 0.45f, 14f),
                withCollider: true);
            // West ramp: X = -715 (y=8.2) -> X = -765 (y=0) | slope angle ~+9.3°
            AddRoad(root.transform, "Bridge_WestRamp", new Vector3(-740f, deckY * 0.5f, 0f), new Vector3(rampLen, 0.45f, 14f),
                withCollider: true, rot: Quaternion.Euler(0f, 0f, slopeDeg));

            // Side guardrails along the entire bridge so vehicles never fall into the Bosphorus
            AddSolid(root.transform, "BridgeRail_N", new Vector3(-660f, deckY + 0.9f,  7.1f), new Vector3(114f, 1.4f, 0.45f));
            AddSolid(root.transform, "BridgeRail_S", new Vector3(-660f, deckY + 0.9f, -7.1f), new Vector3(114f, 1.4f, 0.45f));
            AddSolid(root.transform, "RampRail_EN", new Vector3(-580f, deckY * 0.5f + 0.9f,  7.1f), new Vector3(rampLen, 1.4f, 0.45f), Quaternion.Euler(0f, 0f, -slopeDeg));
            AddSolid(root.transform, "RampRail_ES", new Vector3(-580f, deckY * 0.5f + 0.9f, -7.1f), new Vector3(rampLen, 1.4f, 0.45f), Quaternion.Euler(0f, 0f, -slopeDeg));
            AddSolid(root.transform, "RampRail_WN", new Vector3(-740f, deckY * 0.5f + 0.9f,  7.1f), new Vector3(rampLen, 1.4f, 0.45f), Quaternion.Euler(0f, 0f,  slopeDeg));
            AddSolid(root.transform, "RampRail_WS", new Vector3(-740f, deckY * 0.5f + 0.9f, -7.1f), new Vector3(rampLen, 1.4f, 0.45f), Quaternion.Euler(0f, 0f,  slopeDeg));

            var concrete = new SceneryMesh();
            var towers   = new SceneryMesh();
            var cables   = new SceneryMesh();

            // 1. Massive Concrete Sea Piers (under towers), Viaduct Support Columns (under ramps), and Cable Anchorages!
            float[] pylonX = { -610f, -710f };
            for (int p = 0; p < pylonX.Length; p++)
            {
                float px = pylonX[p];
                // Concrete sea pier foundation rising cleanly out of the Bosphorus
                concrete.Box(new Vector3(px, 1.7f,  8.2f), new Vector3(6.2f, 4.4f, 4.4f), StoneWarm);
                concrete.Box(new Vector3(px, 1.7f, -8.2f), new Vector3(6.2f, 4.4f, 4.4f), StoneWarm);
                concrete.Box(new Vector3(px, 0.9f,  0f),   new Vector3(5.0f, 2.8f, 15.0f), StoneWarm); // tie beam in water

                // Tapered Twin 42m Steel Suspension Tower Legs (classic 15 Temmuz Şehitler Köprüsü proportions!)
                for (int side = -1; side <= 1; side += 2)
                {
                    float lz = side * 8.2f;
                    towers.Box(new Vector3(px, 11.0f, lz), new Vector3(3.1f, 14.0f, 2.3f), WhitePaint); // lower leg
                    towers.Box(new Vector3(px, 24.5f, lz), new Vector3(2.6f, 13.0f, 1.95f), WhitePaint); // mid leg
                    towers.Box(new Vector3(px, 36.5f, lz), new Vector3(2.15f, 11.0f, 1.65f), WhitePaint); // upper leg
                    towers.Box(new Vector3(px, 42.3f, lz), new Vector3(2.45f, 0.75f, 2.0f), SteelDark); // cable saddle cap
                }
                // 4 Architectural Portal Cross-Beams connecting twin legs
                towers.Box(new Vector3(px,  6.2f, 0f), new Vector3(2.2f, 1.9f, 16.0f), WhitePaint); // under-deck portal
                towers.Box(new Vector3(px, 21.5f, 0f), new Vector3(1.9f, 2.1f, 15.6f), WhitePaint); // mid portal
                towers.Box(new Vector3(px, 32.5f, 0f), new Vector3(1.7f, 1.9f, 15.2f), WhitePaint); // upper portal
                towers.Box(new Vector3(px, 40.4f, 0f), new Vector3(1.8f, 2.2f, 15.6f), WhitePaint); // crown portal

                // Subtle architectural warm-gold uplight trim on portal beams
                cables.Box(new Vector3(px, 22.65f, 0f), new Vector3(2.05f, 0.16f, 14.8f), GoldGlow);
                cables.Box(new Vector3(px, 33.55f, 0f), new Vector3(1.85f, 0.16f, 14.4f), GoldGlow);
                cables.Box(new Vector3(px, 41.65f, 0f), new Vector3(1.95f, 0.18f, 14.8f), GoldGlow);
            }

            // Viaduct support piers beneath East & West approach ramps so the ramps are solidly grounded
            float[] rampPierX = { -570f, -590f, -730f, -750f };
            for (int i = 0; i < rampPierX.Length; i++)
            {
                float rx = rampPierX[i];
                float t = rx > -660f ? Mathf.Clamp01((-555f - rx) / 50f) : Mathf.Clamp01((rx - (-765f)) / 50f);
                float h = Mathf.Max(1.6f, t * deckY - 0.3f);
                concrete.Box(new Vector3(rx, h * 0.5f,  5.6f), new Vector3(1.8f, h, 1.8f), StoneWarm);
                concrete.Box(new Vector3(rx, h * 0.5f, -5.6f), new Vector3(1.8f, h, 1.8f), StoneWarm);
                concrete.Box(new Vector3(rx, h - 0.45f, 0f),   new Vector3(2.2f, 0.9f, 13.6f), StoneCream);
            }

            // Massive Concrete Cable Anchorage Blocks at East (-554) and West (-766) ends
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 8.2f;
                concrete.Box(new Vector3(-554f, 2.1f, z), new Vector3(7.0f, 4.2f, 3.8f), StoneWarm);
                concrete.Box(new Vector3(-766f, 2.1f, z), new Vector3(7.0f, 4.2f, 3.8f), StoneWarm);
            }

            // 2. Aerodynamic Steel Box-Girder Deck Underside + Concrete Curbs + Iron Railing Posts
            cables.Box(new Vector3(-660f, deckY - 0.65f, 0f), new Vector3(114f, 0.95f, 13.6f), SteelDark);
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 7.2f;
                float cableZ = side * 8.1f;

                // Concrete jersey barrier + top steel railing bar along center span
                concrete.Box(new Vector3(-660f, deckY + 0.42f, z), new Vector3(114f, 0.58f, 0.38f), StoneCream);
                cables.Box(new Vector3(-660f, deckY + 1.05f, z), new Vector3(114f, 0.12f, 0.14f), Steel);
                cables.Box(new Vector3(-660f, deckY + 0.78f, z), new Vector3(114f, 0.08f, 0.10f), SteelDark);
                // Vertical railing posts every 5m
                for (float x = -714f; x <= -606f; x += 5.4f)
                {
                    cables.Box(new Vector3(x, deckY + 0.88f, z), new Vector3(0.10f, 0.60f, 0.12f), SteelDark);
                }

                // Smooth 28-segment parabolic main suspension steel cable (-610 -> -710) + crisp vertical suspenders!
                const int segs = 28;
                for (int s = 0; s < segs; s++)
                {
                    float t0 = s / (float)segs;
                    float t1 = (s + 1) / (float)segs;
                    float x0 = Mathf.Lerp(-610f, -710f, t0);
                    float x1 = Mathf.Lerp(-610f, -710f, t1);
                    float y0 = deckY + 3.4f + 30.2f * Mathf.Pow(2f * t0 - 1f, 2f);
                    float y1 = deckY + 3.4f + 30.2f * Mathf.Pow(2f * t1 - 1f, 2f);
                    cables.Tube(new Vector3(x0, y0, cableZ), new Vector3(x1, y1, cableZ), 0.29f, Steel, 8);
                    // Slender steel suspender rope connecting cable to deck edge
                    if (s > 0 && s < segs)
                    {
                        cables.Tube(new Vector3(x0, deckY + 0.35f, z), new Vector3(x0, y0, cableZ), 0.065f, Steel, 5);
                        if (s % 2 == 0)
                            cables.Box(new Vector3(x0, y0 - 0.15f, cableZ), new Vector3(0.24f, 0.24f, 0.24f), GoldGlow);
                    }
                }

                // Smooth curved backstay cables descending from tower crowns (41.8m) to concrete anchor blocks (3.5m)
                const int backSegs = 10;
                for (int s = 0; s < backSegs; s++)
                {
                    float t0 = s / (float)backSegs;
                    float t1 = (s + 1) / (float)backSegs;
                    // East backstay (-610 -> -555)
                    float ex0 = Mathf.Lerp(-610f, -555f, t0);
                    float ex1 = Mathf.Lerp(-610f, -555f, t1);
                    float ey0 = Mathf.Lerp(41.8f, 3.6f, t0) - 2.6f * t0 * (1f - t0);
                    float ey1 = Mathf.Lerp(41.8f, 3.6f, t1) - 2.6f * t1 * (1f - t1);
                    cables.Tube(new Vector3(ex0, ey0, cableZ), new Vector3(ex1, ey1, cableZ), 0.27f, Steel, 8);

                    // West backstay (-710 -> -765)
                    float wx0 = Mathf.Lerp(-710f, -765f, t0);
                    float wx1 = Mathf.Lerp(-710f, -765f, t1);
                    cables.Tube(new Vector3(wx0, ey0, cableZ), new Vector3(wx1, ey1, cableZ), 0.27f, Steel, 8);

                    // Vertical backstay hangers down to approach ramps
                    if (s >= 2 && s <= 8 && s % 2 == 0)
                    {
                        float rampY = Mathf.Lerp(deckY, 0.6f, t0);
                        cables.Tube(new Vector3(ex0, rampY + 0.2f, z), new Vector3(ex0, ey0, cableZ), 0.06f, Steel, 5);
                        cables.Tube(new Vector3(wx0, rampY + 0.2f, z), new Vector3(wx0, ey0, cableZ), 0.06f, Steel, 5);
                    }
                }
            }

            // 3. Bridge Highway Streetlamps + Center Lane Dashes
            for (float x = -704f; x <= -616f; x += 22f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * 7.15f;
                    cables.Tube(new Vector3(x, deckY + 0.5f, z), new Vector3(x, deckY + 6.4f, z), 0.09f, SteelDark, 6);
                    cables.Box(new Vector3(x, deckY + 6.4f, z - side * 1.1f), new Vector3(0.14f, 0.14f, 2.2f), SteelDark);
                    cables.Box(new Vector3(x, deckY + 6.28f, z - side * 2.0f), new Vector3(0.55f, 0.16f, 0.35f), GoldGlow);
                }
            }
            for (float x = -708f; x <= -612f; x += 10f)
                cables.Box(new Vector3(x, deckY + 0.25f, 0f), new Vector3(4.5f, 0.04f, 0.24f), GoldGlow);

            CommitMesh(root.transform, "BosphorusBridge_Concrete", concrete, _concreteMat);
            CommitMesh(root.transform, "BosphorusBridge_Towers",   towers,   _bridgeSteelMat);
            CommitMesh(root.transform, "BosphorusBridge_Cables",   cables,   _detailPlainMat);
        }

        // =====================================================================
        // 3. ÜSKÜDAR SAHİLİ & KIZ KULESİ (MAIDEN'S TOWER)
        // =====================================================================
        private void BuildUskudarAndMaidensTower()
        {
            GameObject root = new GameObject("Zone_UskudarMaidensTower");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = UskudarShoreCenter, CullDistSq = 280f * 280f });

            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var wood    = new SceneryMesh();
            var detail  = new SceneryMesh();

            // Üsküdar waterfront cobblestone promenade
            Vector3 u = UskudarShoreCenter;
            stone.Box(u + new Vector3(-8f, 0.14f, 0f), new Vector3(28f, 0.28f, 110f), StoneCream);
            for (int i = -4; i <= 4; i++)
            {
                Vector3 bp = u + new Vector3(-16f, 0.3f, i * 11f);
                wood.Box(bp + new Vector3(0f, 0.35f, 0f), new Vector3(0.75f, 0.5f, 2.4f), WoodWarm);
                detail.Box(bp + new Vector3(-2.5f, 2.2f, 0f), new Vector3(0.14f, 4.4f, 0.14f), Iron);
                detail.Box(bp + new Vector3(-2.5f, 4.5f, 0f), new Vector3(0.45f, 0.45f, 0.45f), GoldGlow);
            }

            // Iconic KIZ KULESİ (Maiden's Tower) on stone islet in the Bosphorus @ (-625, 0, -170)
            Vector3 k = MaidensTowerCenter;
            stone.Box(k + new Vector3(0f, -0.55f, 0f), new Vector3(20f, 3.7f, 20f), StoneWarm); // grounded down to seabed
            AddSolid(root.transform, "KizKulesiIslet", k + new Vector3(0f, -0.55f, 0f), new Vector3(20f, 3.7f, 20f));
            plaster.Box(k + new Vector3(0f, 2.2f, 0f), new Vector3(13f, 2.8f, 13f), WhitePaint);
            AddSolid(root.transform, "KizKulesiBastion", k + new Vector3(0f, 2.2f, 0f), new Vector3(13f, 2.8f, 13f));
            roof.Box(k + new Vector3(0f, 4.0f, 0f), new Vector3(13.6f, 0.8f, 13.6f), TramRed); // terracotta bastion roof
            // Central cylindrical weathered-plaster tower + stone gallery + slate spire + golden finial
            plaster.Tube(k + new Vector3(0f, 3.8f, 0f), k + new Vector3(0f, 14.5f, 0f), 2.8f, WhitePaint, 14);
            stone.Tube(k + new Vector3(0f, 14.5f, 0f), k + new Vector3(0f, 15.6f, 0f), 3.3f, StoneCream, 14);
            plaster.Tube(k + new Vector3(0f, 15.6f, 0f), k + new Vector3(0f, 18.2f, 0f), 2.1f, WhitePaint, 14);
            roof.Tube(k + new Vector3(0f, 18.2f, 0f), k + new Vector3(0f, 22.8f, 0f), 1.6f, DomeLead, 12);
            detail.Tube(k + new Vector3(0f, 22.8f, 0f), k + new Vector3(0f, 24.8f, 0f), 0.18f, GoldGlow, 6);

            // Rotating beacon on Kız Kulesi
            var beacon = new GameObject("KizKulesiBeacon");
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.position = k + new Vector3(0f, 17.2f, 0f);
            var bsm = new SceneryMesh();
            bsm.Box(Vector3.zero, new Vector3(7.5f, 0.28f, 0.28f), GoldGlow);
            CommitMesh(beacon.transform, "KizKulesi_Beam", bsm, _detailPlainMat);
            _kizKulesiBeacon = beacon.transform;

            CommitMesh(root.transform, "Uskudar_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Uskudar_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Uskudar_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Uskudar_Wood",    wood,    _detailWoodMat);
            CommitMesh(root.transform, "Uskudar_Details", detail,  _detailPlainMat);

            _uskudarTrigger = CreateKioskTrigger(
                transform, "Uskudar_KizKulesiViewpoint",
                u + new Vector3(-11f, 0.9f, 0f),
                "istanbul_uskudar_kizkulesi",
                "🗼 Sazlık İskelesi Sahili · Fener Adacığı Manzarası & Çay (+30 ₺)",
                "🗼 Sazlık İskelesi Shore · Lantern Islet Vista & Tea (+30 ₺)");
        }

        // =====================================================================
        // 4. KADIKÖY SAHİL & BOĞA MEYDANI (ANADOLU YAKASI KUZEY)
        // =====================================================================
        private void BuildKadikoyBogaSquare()
        {
            GameObject root = new GameObject("Zone_KadikoyBoga");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = KadikoyPlazaCenter, CullDistSq = 240f * 240f });

            Vector3 c = KadikoyPlazaCenter;
            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var detail  = new SceneryMesh();

            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(44f, 0.24f, 44f), StoneCream);

            // Iconic Bronze Kadıköy Bull Statue (Altıyol Boğa Heykeli) on stepped stone plinth
            stone.Box(c + new Vector3(0f, 0.65f, 0f), new Vector3(5.2f, 1.3f, 3.6f), StoneWarm);
            detail.Box(c + new Vector3(0f, 2.0f, 0f), new Vector3(3.0f, 1.4f, 1.4f), Bronze); // muscular torso
            detail.Box(c + new Vector3(1.5f, 2.25f, 0f), new Vector3(1.1f, 1.0f, 1.0f), Bronze); // lowered charging head
            detail.Box(c + new Vector3(2.1f, 2.75f,  0.55f), new Vector3(0.55f, 0.18f, 0.18f), GoldGlow); // horns
            detail.Box(c + new Vector3(2.1f, 2.75f, -0.55f), new Vector3(0.55f, 0.18f, 0.18f), GoldGlow);
            AddSolid(root.transform, "BogaPedestal", c + new Vector3(0f, 1.4f, 0f), new Vector3(5.2f, 2.8f, 3.6f));

            // Detailed Kadıköy multi-story Istanbul apartments (cut-stone plinths, floor stringcourses, pitched terracotta hipped roofs,
            // brick chimneys, window sills, mullions, wrought-iron balcony balustrades & shopfronts!)
            Color[] awnings = { TealAccent, TramRed, GoldGlow, BridgeBlue };
            Color[] facades = { new(0.92f, 0.87f, 0.78f), new(0.86f, 0.78f, 0.68f), new(0.90f, 0.84f, 0.76f), new(0.84f, 0.82f, 0.78f) };
            for (int i = 0; i < 4; i++)
            {
                float x = -15f + i * 10f;
                float bh = (i % 2 == 0) ? 9.6f : 11.4f;
                int upperFloors = (i % 2 == 0) ? 2 : 3;
                Vector3 bp = c + new Vector3(x, 0f, 24f);
                // Cut-stone ground plinth + weathered plastered upper facade + horizontal floor ledges (kat silmesi)
                stone.Box(bp + new Vector3(0f, 0.55f, 0f), new Vector3(8.85f, 1.1f, 8.45f), StoneWarm);
                plaster.Box(bp + new Vector3(0f, bh * 0.5f, 0f), new Vector3(8.6f, bh, 8.2f), facades[i]);
                for (int fl = 0; fl <= upperFloors; fl++)
                {
                    float ly = 3.4f + fl * 2.55f;
                    if (ly < bh + 0.1f)
                        stone.Box(bp + new Vector3(0f, ly, 0f), new Vector3(8.92f, 0.22f, 8.52f), StoneCream);
                }
                // Pitched terracotta hipped roof with overhanging eaves + brick chimney
                AddPitchedHipRoof(roof, plaster, bp + new Vector3(0f, bh, 0f), 9.4f, 9.0f, 2.15f, new Color(0.68f, 0.32f, 0.22f));

                // Ground-floor shopfront: framed vitrine, wooden door, sloped awning & support bars
                detail.Box(bp + new Vector3(0f, 2.88f, -4.55f), new Vector3(7.9f, 0.22f, 1.85f), awnings[i]);
                detail.Box(bp + new Vector3(0f, 1.62f, -4.16f), new Vector3(6.6f, 2.45f, 0.16f), Iron);
                detail.Box(bp + new Vector3(0f, 1.62f, -4.22f), new Vector3(6.2f, 2.15f, 0.06f), new Color(0.95f, 0.84f, 0.58f));
                for (int fl = 0; fl < upperFloors; fl++)
                {
                    float wy = 4.75f + fl * 2.55f;
                    for (int wx = -1; wx <= 1; wx++)
                    {
                        float xx = wx * 2.5f;
                        stone.Box(bp + new Vector3(xx, wy - 0.82f, -4.24f), new Vector3(1.58f, 0.14f, 0.26f), StoneCream); // stone sill
                        detail.Box(bp + new Vector3(xx, wy, -4.16f), new Vector3(1.38f, 1.52f, 0.12f), Iron);
                        detail.Box(bp + new Vector3(xx, wy, -4.22f), new Vector3(1.14f, 1.28f, 0.06f), GoldGlow);
                        detail.Box(bp + new Vector3(xx, wy, -4.26f), new Vector3(0.08f, 1.32f, 0.06f), Iron); // center mullion
                    }
                    // Center balcony with stone slab + wrought-iron balusters
                    stone.Box(bp + new Vector3(0f, wy - 0.84f, -4.72f), new Vector3(2.9f, 0.18f, 1.05f), StoneCream);
                    detail.Box(bp + new Vector3(0f, wy - 0.02f, -5.18f), new Vector3(2.9f, 0.08f, 0.08f), Iron);
                    for (int b = -3; b <= 3; b++)
                        detail.Box(bp + new Vector3(b * 0.42f, wy - 0.42f, -5.18f), new Vector3(0.06f, 0.78f, 0.06f), Iron);
                }
                AddSolid(root.transform, $"KadikoyBuilding_{i}", bp + new Vector3(0f, bh * 0.5f, 0f), new Vector3(8.6f, bh, 8.2f));
            }

            CommitMesh(root.transform, "Kadikoy_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Kadikoy_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Kadikoy_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Kadikoy_Details", detail,  _detailPlainMat);

            _kadikoyTrigger = CreateKioskTrigger(
                transform, "Kadikoy_BogaStand",
                c + new Vector3(5f, 0.9f, -7f),
                "istanbul_kadikoy_boga",
                "🐂 Yelkenli Tunç Meydanı · Moda Kahvesi (+25 ₺ · +25 Enerji)",
                "🐂 Yelkenli Bull Square · Moda Coffee (+25 ₺ · +25 Energy)");
        }

        // =====================================================================
        // 5. GALATA KULESİ & İSTİKLAL CADDESİ (AVRUPA YAKASI KUZEY)
        // =====================================================================
        private void BuildGalataAndIstiklal()
        {
            GameObject root = new GameObject("Zone_GalataBeyoglu");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = GalataPlazaCenter, CullDistSq = 280f * 280f });

            Vector3 c = GalataPlazaCenter;
            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var detail  = new SceneryMesh();

            // Cobblestone Galata Plaza & İstiklal Pedestrian Avenue
            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(68f, 0.24f, 96f), StoneCream);

            // ICONIC GALATA TOWER (34m tall medieval Genoese cylindrical stone tower!)
            Vector3 g = c + new Vector3(8f, 0.24f, 0f);
            stone.Tube(g, g + Vector3.up * 22.5f, 5.2f, StoneWarm, 16);
            stone.Tube(g + Vector3.up * 22.5f, g + Vector3.up * 24.0f, 5.9f, StoneCream, 16); // observation balcony
            detail.Tube(g + Vector3.up * 23.6f, g + Vector3.up * 24.6f, 6.0f, Iron, 16); // iron railing
            roof.Tube(g + Vector3.up * 24.0f, g + Vector3.up * 32.5f, 4.6f, DomeLead, 14); // conical slate spire
            detail.Tube(g + Vector3.up * 32.5f, g + Vector3.up * 35.2f, 0.25f, GoldGlow, 6); // golden alem finial
            AddSolid(root.transform, "GözcüTowerBase", g + Vector3.up * 10f, new Vector3(10.2f, 20f, 10.2f));

            // Tramway rails along İstiklal Caddesi (west side of plaza)
            detail.Box(c + new Vector3(-24.6f, 0.26f, 0f), new Vector3(0.14f, 0.06f, 88f), Steel);
            detail.Box(c + new Vector3(-23.4f, 0.26f, 0f), new Vector3(0.14f, 0.06f, 88f), Steel);

            // Animated Red Nostalgic Taksim-İstiklal Tramway!
            var tram = new GameObject("Istiklal_NostalgicTram");
            tram.transform.SetParent(root.transform, false);
            tram.transform.position = c + new Vector3(-24f, 0.22f, 0f);
            var tm = new SceneryMesh();
            tm.Box(new Vector3(0f, 1.35f, 0f), new Vector3(2.3f, 2.3f, 8.6f), TramRed);
            tm.Box(new Vector3(0f, 1.85f, 0f), new Vector3(2.36f, 0.85f, 7.6f), WhitePaint);
            tm.Box(new Vector3(0f, 2.65f, 0f), new Vector3(2.1f, 0.24f, 8.2f), StoneCream);
            tm.Box(new Vector3(0f, 3.1f, 0f),  new Vector3(0.14f, 0.85f, 1.4f), Iron);
            CommitMesh(tram.transform, "Tram_Mesh", tm, _detailPlainMat);
            _istiklalTram = tram.transform;

            // Historic Beyoğlu Neo-Classical plastered apartment facades framing İstiklal (pitched mansard/slate roofs,
            // cut-stone bases, floor ledges, stone window sills, mullions, wrought-iron balconies & warm shop vitrines!)
            for (int i = 0; i < 4; i++)
            {
                float bh = (i % 2 == 0) ? 11.8f : 13.4f;
                Vector3 bp = c + new Vector3(-36f, 0f, -30f + i * 20f);
                stone.Box(bp + new Vector3(0f, 0.65f, 0f), new Vector3(10.3f, 1.3f, 16.3f), StoneWarm);
                plaster.Box(bp + new Vector3(0f, bh * 0.5f, 0f), new Vector3(10f, bh, 16f), (i % 2 == 0) ? StoneCream : new Color(0.84f, 0.78f, 0.70f));
                for (int fl = 0; fl < 4; fl++)
                {
                    float ly = 3.6f + fl * 2.6f;
                    if (ly < bh + 0.1f)
                        stone.Box(bp + new Vector3(0f, ly, 0f), new Vector3(10.35f, 0.24f, 16.35f), StoneCream);
                }
                AddPitchedHipRoof(roof, plaster, bp + new Vector3(0f, bh, 0f), 10.8f, 16.8f, 2.35f, DomeLead);

                detail.Box(bp + new Vector3(5.35f, 3.15f, 0f), new Vector3(1.85f, 0.22f, 13.2f), (i % 2 == 0) ? TramRed : TealAccent);
                detail.Box(bp + new Vector3(5.06f, 1.65f, 0f), new Vector3(0.16f, 2.65f, 11.8f), Iron);
                detail.Box(bp + new Vector3(5.12f, 1.65f, 0f), new Vector3(0.06f, 2.30f, 11.2f), new Color(0.96f, 0.85f, 0.60f));
                for (int fl = 0; fl < 3; fl++)
                {
                    float wy = 5.0f + fl * 2.6f;
                    for (int wz = -2; wz <= 2; wz++)
                    {
                        float zz = wz * 2.85f;
                        stone.Box(bp + new Vector3(5.16f, wy - 0.82f, zz), new Vector3(0.26f, 0.14f, 1.56f), StoneCream);
                        detail.Box(bp + new Vector3(5.06f, wy, zz), new Vector3(0.12f, 1.50f, 1.38f), Iron);
                        detail.Box(bp + new Vector3(5.12f, wy, zz), new Vector3(0.06f, 1.24f, 1.12f), GoldGlow);
                        detail.Box(bp + new Vector3(5.16f, wy, zz), new Vector3(0.06f, 1.28f, 0.08f), Iron);
                    }
                    // Center iron Juliet balcony
                    stone.Box(bp + new Vector3(5.48f, wy - 0.84f, 0f), new Vector3(0.95f, 0.18f, 3.8f), StoneCream);
                    detail.Box(bp + new Vector3(5.90f, wy - 0.02f, 0f), new Vector3(0.08f, 0.08f, 3.8f), Iron);
                    for (int b = -4; b <= 4; b++)
                        detail.Box(bp + new Vector3(5.90f, wy - 0.42f, b * 0.44f), new Vector3(0.06f, 0.78f, 0.06f), Iron);
                }
                AddSolid(root.transform, $"BeyogluFacade_{i}", bp + new Vector3(0f, bh * 0.5f, 0f), new Vector3(10f, bh, 16f));
            }

            CommitMesh(root.transform, "Galata_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Galata_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Galata_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Galata_Details", detail,  _detailPlainMat);

            _galataTrigger = CreateKioskTrigger(
                transform, "Galata_TowerEntry",
                g + new Vector3(-7.5f, 0.9f, -5.5f),
                "istanbul_galata_tower",
                "🏰 Gözcü Kulesi Seyir Terası (Kuzeyyaka Adası Panoraması · +45 ₺)",
                "🏰 Watchtower Observation Deck (Kuzeyyaka Island Panorama · +45 ₺)");
        }

        // =====================================================================
        // 6. SULTANAHMET MEYDANI & TARİHİ YARIMADA (AVRUPA YAKASI GÜNEY)
        // =====================================================================
        private void BuildSultanahmetSquare()
        {
            GameObject root = new GameObject("Zone_Sultanahmet");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = SultanahmetCenter, CullDistSq = 280f * 280f });

            Vector3 c = SultanahmetCenter;
            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var detail  = new SceneryMesh();

            // Grand Sultanahmet Travertine Plaza
            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(82f, 0.24f, 82f), StoneCream);

            // ICONIC SULTANAHMET MOSQUE (Blue Mosque Silhouette with Central Lead Dome + 6 Minarets!)
            Vector3 m = c + new Vector3(-16f, 0.24f, 0f);
            plaster.Box(m + new Vector3(0f, 6.0f, 0f), new Vector3(28f, 12f, 28f), StoneCream);
            roof.Tube(m + new Vector3(0f, 12.0f, 0f), m + new Vector3(0f, 18.5f, 0f), 9.5f, DomeLead, 16); // main dome
            roof.Tube(m + new Vector3(0f, 18.5f, 0f), m + new Vector3(0f, 21.8f, 0f), 4.2f, DomeLead, 14);
            detail.Tube(m + new Vector3(0f, 21.8f, 0f), m + new Vector3(0f, 24.0f, 0f), 0.22f, GoldGlow, 6);
            // 4 semi-domes
            Vector3[] semis = { new(9.5f, 11.5f, 0f), new(-9.5f, 11.5f, 0f), new(0f, 11.5f, 9.5f), new(0f, 11.5f, -9.5f) };
            for (int s = 0; s < semis.Length; s++)
                roof.Tube(m + semis[s], m + semis[s] + Vector3.up * 4.5f, 4.8f, DomeLead, 12);
            // 6 slender Ottoman minarets!
            Vector3[] mins =
            {
                new(-15f, 0f, -15f), new(-15f, 0f, 15f),
                new(  0f, 0f, -16f), new(  0f, 0f, 16f),
                new( 15f, 0f, -15f), new( 15f, 0f, 15f)
            };
            for (int i = 0; i < mins.Length; i++)
            {
                Vector3 mp = m + mins[i];
                plaster.Tube(mp, mp + Vector3.up * 26f, 0.95f, StoneCream, 10);
                detail.Tube(mp + Vector3.up * 16f, mp + Vector3.up * 16.9f, 1.35f, GoldGlow, 10); // şerefe 1
                detail.Tube(mp + Vector3.up * 21f, mp + Vector3.up * 21.9f, 1.30f, GoldGlow, 10); // şerefe 2
                roof.Tube(mp + Vector3.up * 26f, mp + Vector3.up * 30.5f, 0.85f, DomeLead, 8);  // külah spire
            }
            AddSolid(root.transform, "Eski MeydanMosque", m + new Vector3(0f, 6f, 0f), new Vector3(28f, 12f, 28f));

            // Dikilitaş (Egyptian Obelisk) & Cypress Trees in the square
            Vector3 ob = c + new Vector3(18f, 0.24f, 6f);
            stone.Box(ob + new Vector3(0f, 1.2f, 0f), new Vector3(3.6f, 2.4f, 3.6f), StoneWarm);
            plaster.Box(ob + new Vector3(0f, 8.8f, 0f), new Vector3(1.5f, 13.2f, 1.5f), new Color(0.74f, 0.56f, 0.44f));
            AddSolid(root.transform, "DikilitasBase", ob + new Vector3(0f, 3f, 0f), new Vector3(3.6f, 6f, 3.6f));

            // Ornamental Animated Fountain Pool + Stone Rim + Cypress Garden
            Vector3 poolC = c + new Vector3(18f, 0.24f, -14f);
            stone.Box(poolC + new Vector3(0f, 0.22f,  5.6f), new Vector3(11.8f, 0.44f, 0.7f), StoneCream);
            stone.Box(poolC + new Vector3(0f, 0.22f, -5.6f), new Vector3(11.8f, 0.44f, 0.7f), StoneCream);
            stone.Box(poolC + new Vector3( 5.6f, 0.22f, 0f), new Vector3(0.7f, 0.44f, 10.6f), StoneCream);
            stone.Box(poolC + new Vector3(-5.6f, 0.22f, 0f), new Vector3(0.7f, 0.44f, 10.6f), StoneCream);
            var poolWater = new SceneryMesh();
            int p0 = poolWater.Point(poolC + new Vector3(-5.3f, 0.34f, -5.3f), Color.white, new Vector2(0f, 0f));
            int p1 = poolWater.Point(poolC + new Vector3(-5.3f, 0.34f,  5.3f), Color.white, new Vector2(0f, 1f));
            int p2 = poolWater.Point(poolC + new Vector3( 5.3f, 0.34f,  5.3f), Color.white, new Vector2(1f, 1f));
            int p3 = poolWater.Point(poolC + new Vector3( 5.3f, 0.34f, -5.3f), Color.white, new Vector2(1f, 0f));
            poolWater.Quad(p0, p1, p2, p3);
            GameObject poolGo = CommitMesh(root.transform, "Sultanahmet_FountainWater", poolWater, _bosphorusMat);
            var pwr = poolGo.GetComponent<MeshRenderer>();
            if (pwr != null) pwr.receiveShadows = false;

            for (int t = 0; t < 6; t++)
            {
                Vector3 tp = c + new Vector3(28f, 0.24f, -24f + t * 9.5f);
                detail.Tube(tp, tp + Vector3.up * 7.5f, 0.95f, PineGreen, 7);
            }

            CommitMesh(root.transform, "Sultanahmet_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Sultanahmet_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Sultanahmet_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Sultanahmet_Details", detail,  _detailPlainMat);

            _sultanahmetTrigger = CreateKioskTrigger(
                transform, "Sultanahmet_TourHub",
                c + new Vector3(14f, 0.9f, 18f),
                "istanbul_sultanahmet_tour",
                "🕌 Eski Meydan Meydanı · Kuzeyyaka Adası Turu Ödülü (+60 ₺ · +15 Saygınlık)",
                "🕌 Eski Meydan Square · Historic Kuzeyyaka Island Tour Bonus (+60 ₺ · +15 Rep)");
        }

        // =====================================================================
        // 7. MODA SAHİLİ & TARİHİ MODA İSKELESİ (ANADOLU YAKASI · -552, +280)
        // =====================================================================
        private void BuildModaShoreAndPier()
        {
            GameObject root = new GameObject("Zone_ModaSahil");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = ModaShoreCenter, CullDistSq = 250f * 250f });

            Vector3 c = ModaShoreCenter;
            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var wood    = new SceneryMesh();
            var detail  = new SceneryMesh();

            // Moda coastal park promenade + timber viewing pier projecting over Bosphorus
            stone.Box(c + new Vector3(4f, 0.14f, 0f), new Vector3(32f, 0.28f, 64f), StoneCream);
            wood.Box(c + new Vector3(-24f, 0.22f, 0f), new Vector3(36f, 0.28f, 7.5f), WoodWarm);
            AddSolid(root.transform, "ModaPierDeck", c + new Vector3(-24f, 0.20f, 0f), new Vector3(36f, 0.34f, 7.5f));

            // Historic Neo-Classical Moda Pier Pavilion at the end of the pier
            Vector3 pv = c + new Vector3(-40f, 0.36f, 0f);
            plaster.Box(pv + new Vector3(0f, 2.4f, 0f), new Vector3(10f, 4.8f, 11f), WhitePaint);
            roof.Box(pv + new Vector3(0f, 5.1f, 0f), new Vector3(10.8f, 0.7f, 11.8f), TealAccent);
            roof.Tube(pv + new Vector3(0f, 5.5f, 0f), pv + new Vector3(0f, 7.6f, 0f), 2.6f, DomeLead, 10);
            AddSolid(root.transform, "ModaPierPavilion", pv + new Vector3(0f, 2.4f, 0f), new Vector3(10f, 4.8f, 11f));

            // Seaside park benches, parasols & pine trees
            for (int i = -2; i <= 2; i++)
            {
                Vector3 bp = c + new Vector3(-4f, 0.28f, i * 11f);
                wood.Box(bp + new Vector3(0f, 0.38f, 0f), new Vector3(0.8f, 0.55f, 2.5f), WoodWarm);
                detail.Box(bp + new Vector3(5.5f, 2.5f, 0f), new Vector3(3.2f, 0.22f, 3.2f), (i % 2 == 0) ? GoldGlow : TealAccent);
                detail.Box(bp + new Vector3(5.5f, 1.25f, 0f), new Vector3(0.12f, 2.5f, 0.12f), Iron);
            }
            for (int t = 0; t < 4; t++)
            {
                Vector3 tp = c + new Vector3(14f, 0.28f, -20f + t * 13f);
                detail.Tube(tp, tp + Vector3.up * 6.5f, 1.15f, PineGreen, 7);
            }

            CommitMesh(root.transform, "Moda_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Moda_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Moda_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Moda_Wood",    wood,    _detailWoodMat);
            CommitMesh(root.transform, "Moda_Details", detail,  _detailPlainMat);

            _modaTrigger = CreateKioskTrigger(
                transform, "Moda_IceCreamStand",
                c + new Vector3(0f, 0.9f, -12f),
                "istanbul_moda_sahil",
                "🍦 Kumsal Burnui & İskele · Gün Batımı Dondurması (+25 ₺ · +30 Enerji)",
                "🍦 Moda Waterfront & Pier · Sunset Gelato (+25 ₺ · +30 Energy)");
        }

        // =====================================================================
        // 8. BEŞİKTAŞ KARTAL MEYDANI & DOLMABAHÇE SAAT KULESİ (-805, +100)
        // =====================================================================
        private void BuildBesiktasAndDolmabahce()
        {
            GameObject root = new GameObject("Zone_BesiktasDolmabahce");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = BesiktasSquareCenter, CullDistSq = 260f * 260f });

            Vector3 c = BesiktasSquareCenter;
            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var detail  = new SceneryMesh();

            // Beşiktaş Square & Çarşı Plaza
            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(38f, 0.24f, 46f), StoneCream);

            // Iconic Black & White Beşiktaş Eagle Monument (Kartal Heykeli)
            stone.Box(c + new Vector3(-2f, 0.9f, 0f), new Vector3(4.6f, 1.8f, 4.6f), WhitePaint);
            detail.Box(c + new Vector3(-2f, 2.8f, 0f), new Vector3(1.5f, 2.2f, 1.8f), Iron); // eagle body
            detail.Box(c + new Vector3(-2f, 3.6f,  2.4f), new Vector3(0.45f, 1.4f, 3.6f), Iron); // spread wing L
            detail.Box(c + new Vector3(-2f, 3.6f, -2.4f), new Vector3(0.45f, 1.4f, 3.6f), Iron); // spread wing R
            detail.Box(c + new Vector3(-1.2f, 4.1f, 0f),  new Vector3(0.9f, 0.7f, 0.7f), WhitePaint); // crest
            AddSolid(root.transform, "KartalMonument", c + new Vector3(-2f, 1.8f, 0f), new Vector3(4.6f, 3.6f, 4.6f));

            // Beşiktaş Ferry Pier (İskele) projecting into the Bosphorus
            stone.Box(c + new Vector3(44f, 0.25f, 0f), new Vector3(26f, 0.5f, 12f), StoneCream);
            plaster.Box(c + new Vector3(50f, 2.6f, 0f),  new Vector3(11f, 4.6f, 10f), WhitePaint);
            roof.Box(c + new Vector3(50f, 5.1f, 0f), new Vector3(11.6f, 0.6f, 10.6f), DomeLead);
            AddSolid(root.transform, "Martı HarborPier", c + new Vector3(44f, 0.25f, 0f), new Vector3(26f, 0.5f, 12f));

            // Iconic 24m Dolmabahçe Clock Tower (Dolmabahçe Saat Kulesi) on the coastal promenade!
            Vector3 ct = new Vector3(-766f, 0f, 64f);
            plaster.Box(ct + new Vector3(0f, 3.0f, 0f),  new Vector3(6.2f, 6.0f, 6.2f), StoneCream);
            plaster.Box(ct + new Vector3(0f, 8.5f, 0f),  new Vector3(4.8f, 5.2f, 4.8f), StoneWarm);
            plaster.Box(ct + new Vector3(0f, 14.0f, 0f), new Vector3(3.8f, 5.8f, 3.8f), StoneCream);
            plaster.Box(ct + new Vector3(0f, 19.0f, 0f), new Vector3(3.2f, 4.4f, 3.2f), WhitePaint);
            // 4 glowing golden clock faces
            detail.Box(ct + new Vector3( 1.68f, 19.0f, 0f), new Vector3(0.12f, 1.5f, 1.5f), GoldGlow);
            detail.Box(ct + new Vector3(-1.68f, 19.0f, 0f), new Vector3(0.12f, 1.5f, 1.5f), GoldGlow);
            detail.Box(ct + new Vector3(0f, 19.0f,  1.68f), new Vector3(1.5f, 1.5f, 0.12f), GoldGlow);
            detail.Box(ct + new Vector3(0f, 19.0f, -1.68f), new Vector3(1.5f, 1.5f, 0.12f), GoldGlow);
            roof.Tube(ct + new Vector3(0f, 21.2f, 0f), ct + new Vector3(0f, 24.4f, 0f), 1.6f, DomeLead, 10);
            AddSolid(root.transform, "DolmabahceClockTower", ct + new Vector3(0f, 6f, 0f), new Vector3(6.2f, 12f, 6.2f));

            CommitMesh(root.transform, "Besiktas_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Besiktas_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Besiktas_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Besiktas_Details", detail,  _detailPlainMat);

            _besiktasTrigger = CreateKioskTrigger(
                transform, "Besiktas_CarsiBreakfast",
                c + new Vector3(6f, 0.9f, -10f),
                "istanbul_besiktas_carsi",
                "🦅 Martı Limanı Çarşı & Kahvaltıcılar (+35 ₺ · +30 Enerji)",
                "🦅 Martı Limanı Bazaar & Breakfast Street (+35 ₺ · +30 Energy)");
        }

        // =====================================================================
        // 9. KAPALIÇARŞI (GRAND BAZAAR · TARİHİ YARIMADA · -938, -195)
        // =====================================================================
        private void BuildKapalicarsiGrandBazaar()
        {
            GameObject root = new GameObject("Zone_Kapalicarsi");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = GrandBazaarCenter, CullDistSq = 260f * 260f });

            Vector3 c = GrandBazaarCenter;
            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var wood    = new SceneryMesh();
            var detail  = new SceneryMesh();

            // Grand Bazaar cobblestone courtyard & arcade floor
            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(54f, 0.24f, 44f), StoneCream);

            // Iconic Nuruosmaniye Grand Portal Arch on the East entrance facing Sultanahmet
            Vector3 gate = c + new Vector3(24f, 0.24f, 0f);
            plaster.Box(gate + new Vector3(0f, 4.5f,  7.2f), new Vector3(3.2f, 9.0f, 5.2f), StoneWarm);
            plaster.Box(gate + new Vector3(0f, 4.5f, -7.2f), new Vector3(3.2f, 9.0f, 5.2f), StoneWarm);
            plaster.Box(gate + new Vector3(0f, 7.8f,  0f),   new Vector3(3.4f, 2.8f, 19.8f), StoneCream);
            detail.Box(gate + new Vector3(1.75f, 7.8f, 0f), new Vector3(0.18f, 1.4f, 11.5f), TramRed); // Kapalıçarşı signboard
            detail.Box(gate + new Vector3(1.85f, 7.8f, 0f), new Vector3(0.10f, 0.45f, 9.5f), GoldGlow);
            AddSolid(root.transform, "BazaarGate_N", gate + new Vector3(0f, 4.5f,  7.2f), new Vector3(3.2f, 9.0f, 5.2f));
            AddSolid(root.transform, "BazaarGate_S", gate + new Vector3(0f, 4.5f, -7.2f), new Vector3(3.2f, 9.0f, 5.2f));

            // North & South Bazaar Halls with 10 Iconic Vaulted Lead Domes!
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 wing = c + new Vector3(-2f, 0.24f, side * 14.5f);
                plaster.Box(wing + new Vector3(0f, 3.6f, 0f), new Vector3(44f, 7.2f, 11f), StoneCream);
                AddSolid(root.transform, side > 0 ? "BazaarWing_N" : "BazaarWing_S", wing + new Vector3(0f, 3.6f, 0f), new Vector3(44f, 7.2f, 11f));
                for (int d = -2; d <= 2; d++)
                {
                    roof.Tube(wing + new Vector3(d * 8.5f, 7.2f, 0f), wing + new Vector3(d * 8.5f, 9.4f, 0f), 3.4f, DomeLead, 10);
                }
            }

            // 8 Colorful Turkish Carpet, Mosaic Lantern & Spice Market Stalls lining the walkable central arcade!
            Color[] stallColors = { TramRed, GoldGlow, TealAccent, BridgeBlue };
            for (int i = 0; i < 8; i++)
            {
                float x = -15f + (i % 4) * 10f;
                float z = (i < 4) ? 7.2f : -7.2f;
                Vector3 sp = c + new Vector3(x, 0.24f, z);
                wood.Box(sp + new Vector3(0f, 0.65f, 0f), new Vector3(4.6f, 1.3f, 2.2f), WoodWarm);
                detail.Box(sp + new Vector3(0f, 2.7f, 0f),  new Vector3(5.0f, 0.35f, 2.8f), stallColors[i % stallColors.Length]);
                detail.Box(sp + new Vector3(0f, 2.2f, 0f),  new Vector3(0.55f, 0.55f, 0.55f), GoldGlow); // hanging mosaic lantern
                AddSolid(root.transform, $"BazaarStall_{i}", sp + new Vector3(0f, 0.7f, 0f), new Vector3(4.6f, 1.4f, 2.2f));
            }

            CommitMesh(root.transform, "Kapalicarsi_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Kapalicarsi_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Kapalicarsi_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Kapalicarsi_Wood",    wood,    _detailWoodMat);
            CommitMesh(root.transform, "Kapalicarsi_Details", detail,  _detailPlainMat);

            _grandBazaarTrigger = CreateKioskTrigger(
                transform, "Kapalicarsi_MerchantStand",
                c + new Vector3(6f, 0.9f, 0f),
                "istanbul_kapalicarsi",
                "🏮 Kemerli Çarşı · Halı & Baharat Ticareti (+55 ₺ · +12 Saygınlık)",
                "🏮 Arched Bazaar · Carpet & Spice Trade (+55 ₺ · +12 Rep)");
        }

        // =====================================================================
        // INTERACTION HELPERS
        // =====================================================================
        private InteractableTrigger CreateKioskTrigger(Transform parent, string name, Vector3 pos, string id, string promptTr, string promptEn)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1.1f, 1.4f, 0.8f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _detailWoodMat;
            r.shadowCastingMode = ShadowCastingMode.Off;

            var trig = go.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, id, "ui.btn.inspect", 3.8f);
            trig.SetCustomPrompt(promptTr, promptEn);
            return trig;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (trig == _uskudarTrigger)
            {
                if (Time.time < _uskudarCd) { mode.RaiseStatusMessage(En ? "🗼 Enjoyed the Maiden's Tower view recently!" : "🗼 Kız Kulesi manzarasına az önce baktın, birazdan tekrar uğra!"); return; }
                _uskudarCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(30);
                PlayerNeedsController.Instance?.RestoreEnergy(25f);
                NeighborhoodReputation.AddReputation(10, En ? "Lantern Islet" : "Fener Adacığı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🗼 Unforgettable Göksu Strait & Lantern Islet tea break! +30 ₺ · +25 Energy" : "🗼 Sazlık İskelesi sahilinde Fener Adacığı'ne karşı çay keyfi! +30 ₺ · +25 Enerji");
            }
            else if (trig == _kadikoyTrigger)
            {
                if (Time.time < _kadikoyCd) { mode.RaiseStatusMessage(En ? "🐂 Coffee is brewing in Yelkenli!" : "🐂 Yelkenli kahvesi taze demleniyor, birazdan tekrar gel!"); return; }
                _kadikoyCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(25);
                PlayerNeedsController.Instance?.RestoreEnergy(25f);
                NeighborhoodReputation.AddReputation(8, En ? "Yelkenli Square" : "Yelkenli Meydanı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🐂 Met friends at Yelkenli Bull Square! +25 ₺ · +25 Energy" : "🐂 Yelkenli Tunç Meydanı'nda Moda kahvesi! +25 ₺ · +25 Enerji");
            }
            else if (trig == _galataTrigger)
            {
                if (Time.time < _galataCd) { mode.RaiseStatusMessage(En ? "🏰 Watchtower deck is resetting!" : "🏰 Gözcü seyir terası kalabalık, birazdan tekrar çıkabilirsin!"); return; }
                _galataCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(45);
                PlayerNeedsController.Instance?.RestoreEnergy(20f);
                NeighborhoodReputation.AddReputation(12, En ? "Watchtower" : "Gözcü Kulesi");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🏰 360° Golden Horn & Kuzeyyaka Island skyline from Watchtower! +45 ₺ · +12 Rep" : "🏰 Gözcü Kulesi'nden 360° Haliç ve Kuzeyyaka Adası manzarası! +45 ₺ · +12 Saygınlık");
            }
            else if (trig == _sultanahmetTrigger)
            {
                if (Time.time < _sultanahmetCd) { mode.RaiseStatusMessage(En ? "🕌 Next Historic Kuzeyyaka Island tour starts shortly!" : "🕌 Sıradaki Tarihi Yarımada turu birazdan başlayacak!"); return; }
                _sultanahmetCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(60);
                PlayerNeedsController.Instance?.RestoreHealth(20f);
                NeighborhoodReputation.AddReputation(15, En ? "Eski Meydan Tour" : "Eski Meydan Turu");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🕌 Completed Kuzeyyaka ↔ Eski Meydan Kuzeyyaka Island Grand Tour! +60 ₺ · +15 Rep" : "🕌 Kuzeyyaka ↔ Eski Meydan Büyük Kuzeyyaka Adası Turu tamamlandı! +60 ₺ · +15 Saygınlık");
            }
            else if (trig == _modaTrigger)
            {
                if (Time.time < _modaCd) { mode.RaiseStatusMessage(En ? "🍦 Enjoyed Moda gelato recently!" : "🍦 Moda sahilinde dondurma keyfini az önce yaptın!"); return; }
                _modaCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(25);
                PlayerNeedsController.Instance?.RestoreEnergy(30f);
                NeighborhoodReputation.AddReputation(8, En ? "Moda Waterfront" : "Kumsal Burnui");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🍦 Sunset walk & gelato at historic Kumsal Pier! +25 ₺ · +30 Energy" : "🍦 Tarihi Kumsal İskelesi'nde gün batımı ve dondurma keyfi! +25 ₺ · +30 Enerji");
            }
            else if (trig == _besiktasTrigger)
            {
                if (Time.time < _besiktasCd) { mode.RaiseStatusMessage(En ? "🦅 Martı Limanı breakfast tables are being set!" : "🦅 Martı Limanı kahvaltı masaları tazeleniyor, birazdan tekrar uğra!"); return; }
                _besiktasCd = Time.time + 80f;
                SaveManager.Instance?.AddMoney(35);
                PlayerNeedsController.Instance?.RestoreEnergy(30f);
                PlayerNeedsController.Instance?.RestoreHealth(15f);
                NeighborhoodReputation.AddReputation(10, En ? "Martı Limanı Square" : "Martı Limanı Çarşı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🦅 Legendary Martı Limanı Breakfast Street & Sahil Sarayı view! +35 ₺ · +30 Energy" : "🦅 Martı Limanı Kahvaltıcılar Sokağı ve Sahil Sarayı manzarası! +35 ₺ · +30 Enerji");
            }
            else if (trig == _grandBazaarTrigger)
            {
                if (Time.time < _grandBazaarCd) { mode.RaiseStatusMessage(En ? "🏮 Arched Bazaar merchants are restocking!" : "🏮 Kemerli Çarşı esnafı yeni malları diziyor, birazdan tekrar gel!"); return; }
                _grandBazaarCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(55);
                NeighborhoodReputation.AddReputation(12, En ? "Arched Bazaar" : "Kemerli Çarşı");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🏮 Great bargain at the historic Arched Bazaar! +55 ₺ · +12 Rep" : "🏮 Tarihi Kemerli Çarşı'da kârlı halı & baharat alışverişi! +55 ₺ · +12 Saygınlık");
            }
        }
    }
}
