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
                    if (z.Root != null) z.Root.SetActive(SoftCull.Show(z.Root, z.Center, (p0 - z.Center).sqrMagnitude, Mathf.Sqrt(z.CullDistSq)));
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
                    if (p.z > f.zMax) f.dir = -1f;
                    else if (p.z < f.zMin) f.dir = 1f;
                    // Comes about on the spot before it sails back.
                    Quaternion course = Quaternion.Euler(0f, f.dir < 0f ? 180f : 0f, 0f);
                    f.tr.rotation = Quaternion.RotateTowards(f.tr.rotation, course, 16f * dt);
                    if (Quaternion.Angle(f.tr.rotation, course) < 1f) p.z += f.speed * f.dir * dt;
                    p.y = 0.10f + Mathf.Sin(Time.time * 1.8f + i * 2.1f) * 0.06f;
                    f.tr.position = p;
                    _ferries[i] = f;
                }

                // Animate Nostalgic Red İstiklal Tramway
                if (_istiklalTram != null && _istiklalTram.gameObject.activeInHierarchy)
                {
                    _tramPhase += dt * 0.14f;
                    float t = Mathf.PingPong(_tramPhase, 1f);
                    float z = Mathf.Lerp(GalataPlazaCenter.z - 42f, GalataPlazaCenter.z + 42f, t);
                    _istiklalTram.position = new Vector3(GalataPlazaCenter.x - 24f, 0.09f, z);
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
                        NeighborhoodReputation.AddReputation(10, En ? "Göksu Strait Crossing" : "Göksu Geçişi");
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
                        bool show = SoftCull.Show(z.Root, z.Center, (pos - z.Center).sqrMagnitude, Mathf.Sqrt(z.CullDistSq));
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
            return WorldSurface.Adapt(m);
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

        /// <summary>The water between the two shores.</summary>
        public static bool InStrait(float x, float z) => x > -746f && x < -574f && Mathf.Abs(z) < 441f;

        /// <summary>Kit plazas are 0.24 m thick; sunk so that their top meets the walkable ground.</summary>
        private const float PlazaY = -0.19f;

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
            // Interrupted by the bull square and the houses north of it (z 188 to 240)
            AddRoad(root, "Anadolu_SahilYolu", new Vector3(-530f, 0.016f, -25f), new Vector3(12f, 0.03f, 430f));
            AddRoad(root, "Anadolu_SahilYolu_Moda", new Vector3(-530f, 0.016f, 276f), new Vector3(12f, 0.03f, 67f));
            // European Side Coastal Boulevard (Galata <-> Beşiktaş <-> Bridge <-> Sultanahmet, X = -785)
            // and its side streets to the squares: IslandRoads.WestStreets, with pavements and lamps. Here only the trees along the water.
            for (float z = -252f; z <= 246f; z += 24f)
                if (Mathf.Abs(z) > 24f && Mathf.Abs(z - 64f) > 9f && Mathf.Abs(z - 100f) > 14f)
                    RealisticTreeUpgrader.Plant(RealisticTreeUpgrader.Kind.Plane, root, new Vector3(-770f, 0f, z), 0.85f + Mathf.Repeat(z * .37f, 1f) * .25f);
            // Bridge West exit into European Coastal Blvd
            AddRoad(root, "Bridge_WestExit", new Vector3(-775f, 0.018f, 0f), new Vector3(24f, 0.03f, 14f));

            // Lane dashes + overhead Turkish Highway Gantry Sign ("İSTANBUL · BOĞAZ KÖPRÜSÜ →")
            var mark = new SceneryMesh();
            for (float x = -544f; x <= -362f; x += 14f)
                mark.Box(new Vector3(x, 0.04f, 0f), new Vector3(5.5f, 0.014f, 0.24f), GoldGlow);
            for (float z = -210f; z <= 210f; z += 14f)
            {
                mark.Box(new Vector3(-530f, 0.04f, z), new Vector3(0.22f, 0.014f, 5.5f), WhitePaint);
            }
            WorldKit.Place("Street_HighwayGantry", root, new Vector3(-420f, 0f, 0f));
            CommitMesh(root, "Istanbul_RoadMarkings", mark, _detailPlainMat);

            // THE BOSPHORUS STRAIT (170m wide x 880m long realistic animated SWIMMABLE sea using BosphorusSurface.shader!)
            // Dark base under the half transparent surface, seen from the air; the sandy bed a diver sees lies on it (DiveReef.BuildStrait).
            var seabed = new SceneryMesh();
            seabed.Box(new Vector3(-660f, -2.35f, 0f), new Vector3(174f, 0.2f, 884f), new Color(0.02f, 0.05f, 0.09f));
            CommitMesh(root, "Istanbul_BosphorusSeabed", seabed, _detailPlainMat);
            // The quay goes down to the bed: nobody swims in under the town.
            foreach (float x in new[] { -574.2f, -745.8f })
            {
                var foot = new GameObject("QuayFoot");
                foot.transform.SetParent(root, false);
                foot.transform.position = new Vector3(x, -1.32f, 0f);
                foot.AddComponent<BoxCollider>().size = new Vector3(2.6f, 2.6f, 880f);
            }

            var seaMesh = new SceneryMesh();
            const int cols = 40;
            const int rows = 200;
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
            quayStone.Box(new Vector3(-573.8f, 0.34f, 0f), new Vector3(3.6f, 0.72f, 880f), StoneWarm);
            quayStone.Box(new Vector3(-746.2f, 0.34f, 0f), new Vector3(3.6f, 0.72f, 880f), StoneWarm);
            quayCap.Box(new Vector3(-574.9f, 0.74f, 0f), new Vector3(1.1f, 0.14f, 880f), StoneCream);
            quayCap.Box(new Vector3(-745.1f, 0.74f, 0f), new Vector3(1.1f, 0.14f, 880f), StoneCream);
            Transform quayProps = new GameObject("Bosphorus_QuayFurniture").transform;
            quayProps.SetParent(root, false);
            for (float z = -340f; z <= 340f; z += 22f)
            {
                if (Mathf.Abs(z) < 16f) continue; // keep bridge approach clear
                bool lamp = Mathf.RoundToInt(z) % 44 == 0;
                foreach (float side in new[] { 1f, -1f })
                {
                    float x = side > 0f ? -574.9f : -745.1f;
                    WorldKit.Place("Prop_Bollard", quayProps, new Vector3(x, 0.81f, z));
                    if (lamp) WorldKit.Place("Prop_QuayLamp", quayProps, new Vector3(x + side * 2.2f, 0.70f, z), 90f);
                }
            }
            CommitMesh(root, "Bosphorus_Seawalls", quayStone, _detailStoneMat);
            CommitMesh(root, "Bosphorus_SeawallCap", quayCap, _detailPlasterMat);

            // 3 Animated Iconic White-and-Yellow Şehir Hatları Istanbul Ferries!
            // Each keeps to its side of the bridge: they are taller than the deck is high, and hit the cars on it.
            SpawnFerry(root, "SehirHatlari_Vapur_1", -605f, -340f, -45f, 8.5f,  1f, -120f);
            SpawnFerry(root, "SehirHatlari_Vapur_2", -660f,   45f, 340f, 7.2f, -1f, 140f);
            SpawnFerry(root, "SehirHatlari_Vapur_3", -712f, -340f, -45f, 9.0f,  1f, -220f);
        }

        private void SpawnFerry(Transform parent, string name, float x, float zMin, float zMax, float spd, float dir, float startZ)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 0.14f, startZ);
            if (dir < 0f) go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            WorldKit.Place("Vehicle_Ferry", go.transform, Vector3.zero);
            _ferries.Add((go.transform, x, zMin, zMax, spd, dir));
        }

        // =====================================================================
        // 2. 15 TEMMUZ ŞEHİTLER / BOĞAZ KÖPRÜSÜ (REALISTIC SUSPENSION BRIDGE!)
        // =====================================================================
        private const float BridgeX = -660f, BridgeDeckTop = 8.425f, BridgeFoot = -0.044f, BridgeHalfDeck = 55f, BridgeHalfLength = 109f, BridgeBend = 6f;

        /// <summary>Joints of the kerb and the railing: close together where the road bends, far apart where it is straight.</summary>
        private static readonly float[] BridgeJoints =
        {
            BridgeX - 109f, BridgeX - 107f, BridgeX - 105f, BridgeX - 103f, BridgeX - 61f, BridgeX - 59f, BridgeX - 57f, BridgeX - 55f,
            BridgeX + 55f, BridgeX + 57f, BridgeX + 59f, BridgeX + 61f, BridgeX + 103f, BridgeX + 105f, BridgeX + 107f, BridgeX + 109f
        };

        /// <summary>Top of the road over the strait. Level deck, straight ramps and a 6 m bend at each end of a ramp: no step anywhere.
        /// It ends level with the valley floor, which is what carries the wheels under the flat asphalt of the roads ashore.
        /// The only source of this height; road, kerb, railing and the traffic all ask here.</summary>
        public static float BridgeRoadY(float x, out float slopeDyDx)
        {
            float u = Mathf.Abs(x - BridgeX) - BridgeHalfDeck, side = Mathf.Sign(x - BridgeX);
            const float length = BridgeHalfLength - BridgeHalfDeck, slope = (BridgeDeckTop - BridgeFoot) / (length - BridgeBend);
            slopeDyDx = 0f;
            if (u <= 0f) return BridgeDeckTop;
            if (u >= length) return BridgeFoot;
            float left = length - u;
            float steep = slope * Mathf.Min(1f, Mathf.Min(u, left) / BridgeBend);
            slopeDyDx = -side * steep;
            if (u < BridgeBend) return BridgeDeckTop - slope * u * u / (2f * BridgeBend);
            if (left < BridgeBend) return BridgeFoot + slope * left * left / (2f * BridgeBend);
            return BridgeDeckTop - slope * (u - BridgeBend * .5f);
        }

        /// <summary>Middle, length and tilt of the straight piece between two points of the road surface.</summary>
        private static Vector3 BridgeSpan(float x0, float x1, out float length, out float rollDegrees)
        {
            Vector3 a = new Vector3(x0, BridgeRoadY(x0, out _), 0f), b = new Vector3(x1, BridgeRoadY(x1, out _), 0f);
            length = (b - a).magnitude;
            rollDegrees = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            return (a + b) * .5f;
        }

        private void BuildBridgeRoad(Transform parent)
        {
            var road = new SceneryMesh();
            const int steps = (int)(BridgeHalfLength * 2f);
            const float half = 7f, thick = 0.45f;
            // The tiling of the asphalt is made for a 14 m wide box (18 x 2).
            Vector2 Tex(float x, float v) => new Vector2(x / 108f, v / 14f);
            // Top, underside and both edges have their own points, so that their light does not run into each other.
            for (int face = 0; face < 4; face++)
            {
                int first = 0;
                for (int i = 0; i <= steps; i++)
                {
                    float x = BridgeX - BridgeHalfLength + i, y = BridgeRoadY(x, out _);
                    Vector3 a = face == 0 ? new Vector3(x, y, -half) : face == 1 ? new Vector3(x, y - thick, half) : face == 2 ? new Vector3(x, y, half) : new Vector3(x, y - thick, -half);
                    Vector3 b = face == 0 ? new Vector3(x, y, half) : face == 1 ? new Vector3(x, y - thick, -half) : face == 2 ? new Vector3(x, y - thick, half) : new Vector3(x, y, -half);
                    int k = road.Point(a, Color.white, Tex(x, face < 2 ? a.z : a.y));
                    road.Point(b, Color.white, Tex(x, face < 2 ? b.z : b.y));
                    if (i == 0) { first = k; continue; }
                    int p = first + (i - 1) * 2;
                    road.Quad(p, p + 1, p + 3, p + 2);
                }
            }
            Mesh body = road.CopySurface(0, 0);
            _owned.Add(body);
            GameObject go = CommitMesh(parent, "Bridge_Road", road, _asphaltMat);
            go.AddComponent<MeshCollider>().sharedMesh = body;
        }

        private void BuildBosphorusSuspensionBridge()
        {
            GameObject root = new GameObject("Zone_BosphorusBridge");
            root.transform.SetParent(transform, false);
            // Keep bridge ALWAYS active (never culled) so cars can drive across from any distance & see its iconic skyline!

            const float deckY = BridgeDeckTop - 0.225f;                       // middle of the 45 cm slab
            BuildBridgeRoad(root.transform);

            // Side guardrails along the entire bridge so vehicles never fall into the Bosphorus
            for (int i = 0; i + 1 < BridgeJoints.Length; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 mid = BridgeSpan(BridgeJoints[i], BridgeJoints[i + 1], out float length, out float roll);
                    Quaternion tilt = Quaternion.Euler(0f, 0f, roll);
                    AddSolid(root.transform, "BridgeRail", mid + tilt * new Vector3(0f, 0.68f, 0f) + Vector3.forward * (side * 7.1f), new Vector3(length, 1.4f, 0.45f), tilt);
                }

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

                // Concrete jersey barrier + steel railing, in one line from shore to shore
                for (int i = 0; i + 1 < BridgeJoints.Length; i++)
                {
                    Vector3 mid = BridgeSpan(BridgeJoints[i], BridgeJoints[i + 1], out float length, out float roll) + Vector3.forward * z;
                    Vector3 up = Quaternion.Euler(0f, 0f, roll) * Vector3.up;
                    concrete.Box(mid + up * 0.195f, new Vector3(length, 0.58f, 0.38f), StoneCream, 0f, roll);
                    cables.Box(mid + up * 0.825f, new Vector3(length, 0.12f, 0.14f), Steel, 0f, roll);
                    cables.Box(mid + up * 0.555f, new Vector3(length, 0.08f, 0.10f), SteelDark, 0f, roll);
                }
                // Railing posts every 5.4 m, upright on the ramps as well
                for (float x = BridgeX - 108f; x <= BridgeX + 108f; x += 5.4f)
                    cables.Box(new Vector3(x, BridgeRoadY(x, out _) + 0.655f, z), new Vector3(0.10f, 0.60f, 0.12f), SteelDark);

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
                        float rampY = BridgeRoadY(ex0, out _);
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
            for (float d = 66f; d <= 98f; d += 10f)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 mid = BridgeSpan(BridgeX + side * d - 2.25f, BridgeX + side * d + 2.25f, out float length, out float roll);
                    cables.Box(mid + Vector3.up * 0.025f, new Vector3(length, 0.04f, 0.24f), GoldGlow, 0f, roll);
                }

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
            Transform t = root.transform;
            Vector3 c = UskudarShoreCenter;
            WorldKit.Place("Plaza_28x110", t, c + new Vector3(-8f, PlazaY, 0f));
            for (int i = -4; i <= 4; i++)
            {
                Vector3 bp = c + new Vector3(-16f, 0.05f, i * 11f);
                WorldKit.Place("Prop_Bench", t, bp, -90f);
                WorldKit.Place("Prop_QuayLamp", t, bp + new Vector3(-2.5f, 0f, 0f), 90f);
            }

            // Maiden's Tower on its islet in the strait
            Vector3 k = MaidensTowerCenter;
            WorldKit.Place("Land_KizKulesi", t, k);
            AddSolid(t, "KizKulesiIslet", k + new Vector3(0f, -0.55f, 0f), new Vector3(20f, 3.7f, 20f));
            AddSolid(t, "KizKulesiBastion", k + new Vector3(0f, 2.8f, 0f), new Vector3(13f, 4f, 13f));

            var beacon = new GameObject("KizKulesiBeacon");
            beacon.transform.SetParent(t, false);
            beacon.transform.position = k + new Vector3(0f, 17.2f, 0f);
            var bsm = new SceneryMesh();
            bsm.Box(Vector3.zero, new Vector3(5.6f, 0.16f, 0.16f), GoldGlow);
            CommitMesh(beacon.transform, "KizKulesi_Beam", bsm, _detailPlainMat);
            _kizKulesiBeacon = beacon.transform;

            _uskudarTrigger = CreateKioskTrigger(
                transform, "Uskudar_KizKulesiViewpoint",
                c + new Vector3(-11f, 0.9f, 0f),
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
            Transform t = root.transform;
            Vector3 c = KadikoyPlazaCenter;
            WorldKit.Place("Plaza_44x44", t, c + new Vector3(0f, PlazaY, 0f));
            WorldKit.Place("Land_BullStatue", t, c + new Vector3(0f, 0.05f, 0f));
            AddSolid(t, "BogaPedestal", c + new Vector3(0f, 1.4f, 0f), new Vector3(5.2f, 2.8f, 3.6f));

            for (int i = 0; i < 4; i++)
            {
                float bh = (i % 2 == 0) ? 9.6f : 11.4f;
                Vector3 bp = c + new Vector3(-15f + i * 10f, 0f, 24f);
                CityBlocks.Place(t, bp, 180f, 8.6f, 8.2f, bh, i % 2 == 0 ? 3 : 4, i, true, i != 2);
                AddSolid(t, $"KadikoyBuilding_{i}", bp + new Vector3(0f, bh * 0.5f, 0f), new Vector3(8.6f, bh, 8.2f));
            }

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
            Transform t = root.transform;
            Vector3 c = GalataPlazaCenter;
            WorldKit.Place("Plaza_68x96", t, c + new Vector3(0f, PlazaY, 0f));

            Vector3 g = c + new Vector3(8f, 0.05f, 0f);
            WorldKit.Place("Land_GalataTower", t, g, -90f);
            // The round tower blocks with the boxes measured from its own shape (a square one stuck out at the corners).

            // Tramway: track bed and rails along the west side of the plaza
            var track = new SceneryMesh();
            track.Box(c + new Vector3(-24f, 0.055f, 0f), new Vector3(2.0f, 0.03f, 94f), SteelDark);
            foreach (float x in new[] { -24.6f, -23.4f }) track.Box(c + new Vector3(x, 0.075f, 0f), new Vector3(0.12f, 0.03f, 94f), Steel);
            CommitMesh(t, "Galata_TramTrack", track, _detailPlainMat);

            var tram = new GameObject("Istiklal_NostalgicTram");
            tram.transform.SetParent(t, false);
            tram.transform.position = c + new Vector3(-24f, 0.09f, 0f);
            WorldKit.Place("Vehicle_Tram", tram.transform, Vector3.zero);
            _istiklalTram = tram.transform;

            // Beyoğlu row: two narrow houses share each collider
            for (int i = 0; i < 4; i++)
            {
                float bh = (i % 2 == 0) ? 11.8f : 13.4f;
                Vector3 bp = c + new Vector3(-36f, 0f, -30f + i * 20f);
                for (int half = 0; half < 2; half++)
                    CityBlocks.Place(t, bp + new Vector3(0f, 0f, half * 8f - 4f), 90f, 8f, 10f, bh - half * 0.9f, 4, i + half * 3, true, (i + half) % 3 != 0);
                AddSolid(t, $"BeyogluFacade_{i}", bp + new Vector3(0f, bh * 0.5f, 0f), new Vector3(10f, bh, 16f));
            }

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
            Transform t = root.transform;
            Vector3 c = SultanahmetCenter;
            WorldKit.Place("Plaza_82x82", t, c + new Vector3(0f, PlazaY, 0f));

            Vector3 m = c + new Vector3(-16f, 0.05f, 0f);
            WorldKit.Place("Land_BlueMosque", t, m, 90f);
            AddSolid(t, "Eski MeydanMosque", m + new Vector3(0f, 6f, 0f), new Vector3(28f, 12f, 28f));

            Vector3 ob = c + new Vector3(18f, 0.05f, 6f);
            WorldKit.Place("Land_Obelisk", t, ob);
            AddSolid(t, "DikilitasBase", ob + new Vector3(0f, 3f, 0f), new Vector3(3.6f, 6f, 3.6f));

            Vector3 poolC = c + new Vector3(18f, 0.05f, -14f);
            WorldKit.Place("Land_PoolRim", t, poolC);
            var poolWater = new SceneryMesh();
            int p0 = poolWater.Point(poolC + new Vector3(-5.3f, 0.34f, -5.3f), Color.white, new Vector2(0f, 0f));
            int p1 = poolWater.Point(poolC + new Vector3(-5.3f, 0.34f, 5.3f), Color.white, new Vector2(0f, 1f));
            int p2 = poolWater.Point(poolC + new Vector3(5.3f, 0.34f, 5.3f), Color.white, new Vector2(1f, 1f));
            int p3 = poolWater.Point(poolC + new Vector3(5.3f, 0.34f, -5.3f), Color.white, new Vector2(1f, 0f));
            poolWater.Quad(p0, p1, p2, p3);
            Material fountainMat = _bosphorusMat;
            Shader clearShader = Resources.Load<Shader>("ClearPoolSurface");
            if (clearShader != null)
            {
                fountainMat = new Material(clearShader) { name = "MAT_FountainClearWater" };
                fountainMat.SetVector("_Size", new Vector4(10.6f, 10.6f, 0f, 1f));
                fountainMat.SetFloat("_Depth", 0.45f);
                _owned.Add(fountainMat);
            }
            CommitMesh(t, "Sultanahmet_FountainWater", poolWater, fountainMat);

            for (int i = 0; i < 6; i++) RealisticTreeUpgrader.Plant(RealisticTreeUpgrader.Kind.Cypress, t, c + new Vector3(28f, 0.05f, -24f + i * 9.5f));

            _sultanahmetTrigger = CreateKioskTrigger(
                transform, "Sultanahmet_TourHub",
                c + new Vector3(14f, 0.9f, 18f),
                "istanbul_sultanahmet_tour",
                "🕌 Eski Meydan · Kuzeyyaka Adası Turu Ödülü (+60 ₺ · +15 Saygınlık)",
                "🕌 Eski Meydan · Historic Kuzeyyaka Island Tour Bonus (+60 ₺ · +15 Rep)");
        }

        // =====================================================================
        // 7. MODA SAHİLİ & TARİHİ MODA İSKELESİ (ANADOLU YAKASI · -552, +280)
        // =====================================================================
        private void BuildModaShoreAndPier()
        {
            GameObject root = new GameObject("Zone_ModaSahil");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = ModaShoreCenter, CullDistSq = 250f * 250f });
            Transform t = root.transform;
            Vector3 c = ModaShoreCenter;
            WorldKit.Place("Plaza_32x64", t, c + new Vector3(4f, PlazaY, 0f));
            WorldKit.Place("Pier_36x7", t, c + new Vector3(-24f, 0.07f, 0f));
            AddSolid(t, "ModaPierDeck", c + new Vector3(-24f, 0.20f, 0f), new Vector3(36f, 0.34f, 7.5f));

            Vector3 pv = c + new Vector3(-40f, 0.36f, 0f);
            WorldKit.Place("Land_PierPavilion", t, pv, 90f);
            AddSolid(t, "ModaPierPavilion", pv + new Vector3(0f, 2.4f, 0f), new Vector3(10f, 4.8f, 11f));

            for (int i = -2; i <= 2; i++)
            {
                Vector3 bp = c + new Vector3(-4f, 0.05f, i * 11f);
                WorldKit.Place("Prop_Bench", t, bp, -90f);
                WorldKit.Place("Prop_Parasol", t, bp + new Vector3(5.5f, 0f, 0f), i * 40f, WorldKit.Accent(i + 2));
            }
            for (int i = 0; i < 4; i++) RealisticTreeUpgrader.Plant(RealisticTreeUpgrader.Kind.StonePine, t, c + new Vector3(14f, 0.05f, -20f + i * 13f));

            _modaTrigger = CreateKioskTrigger(
                transform, "Moda_IceCreamStand",
                c + new Vector3(-1.5f, 0.9f, -15f),
                "istanbul_moda_sahil",
                "🍦 Kumsal Burnu & İskele · Gün Batımı Dondurması (+25 ₺ · +30 Enerji)",
                "🍦 Kumsal Waterfront & Pier · Sunset Gelato (+25 ₺ · +30 Energy)");
        }

        // =====================================================================
        // 8. BEŞİKTAŞ KARTAL MEYDANI & DOLMABAHÇE SAAT KULESİ (-805, +100)
        // =====================================================================
        private void BuildBesiktasAndDolmabahce()
        {
            GameObject root = new GameObject("Zone_BesiktasDolmabahce");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = BesiktasSquareCenter, CullDistSq = 260f * 260f });
            Transform t = root.transform;
            Vector3 c = BesiktasSquareCenter;
            // Pushed back from the coast road: it covered the lane towards the mosque
            WorldKit.Place("Plaza_38x46", t, c + new Vector3(-3f, PlazaY, 0f), Quaternion.identity, new Vector3(32f / 38f, 1f, 1f));
            WorldKit.Place("Land_EagleMonument", t, c + new Vector3(-2f, 0.05f, 0f));
            AddSolid(t, "KartalMonument", c + new Vector3(-2f, 1.8f, 0f), new Vector3(4.6f, 3.6f, 4.6f));

            WorldKit.Place("Pier_Stone26", t, c + new Vector3(44f, 0f, 0f));
            WorldKit.Place("Land_PierHall", t, c + new Vector3(50f, 0.5f, 0f), -90f);
            AddSolid(t, "Martı HarborPier", c + new Vector3(44f, 0.25f, 0f), new Vector3(26f, 0.5f, 12f));
            AddSolid(t, "Martı HarborHall", c + new Vector3(50f, 2.8f, 0f), new Vector3(9.6f, 4.6f, 10.6f));

            Vector3 ct = new Vector3(-766f, 0f, 64f);
            WorldKit.Place("Land_ClockTowerCoast", t, ct);
            AddSolid(t, "DolmabahceClockTower", ct + new Vector3(0f, 6f, 0f), new Vector3(6.2f, 12f, 6.2f));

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
            Transform t = root.transform;
            Vector3 c = GrandBazaarCenter;
            WorldKit.Place("Plaza_54x44", t, c + new Vector3(0f, PlazaY, 0f));

            Vector3 gate = c + new Vector3(24f, 0.05f, 0f);
            WorldKit.Place("Land_BazaarGate", t, gate);
            AddSolid(t, "BazaarGate_N", gate + new Vector3(0f, 4.5f, 7.2f), new Vector3(3.2f, 9.0f, 5.2f));
            AddSolid(t, "BazaarGate_S", gate + new Vector3(0f, 4.5f, -7.2f), new Vector3(3.2f, 9.0f, 5.2f));

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 wing = c + new Vector3(-2f, 0.05f, side * 14.5f);
                WorldKit.Place("Land_BazaarWing", t, wing, side > 0 ? 180f : 0f);
                AddSolid(t, side > 0 ? "BazaarWing_N" : "BazaarWing_S", wing + new Vector3(0f, 3.6f, 0f), new Vector3(44f, 7.2f, 11f));
            }

            for (int i = 0; i < 8; i++)
            {
                Vector3 sp = c + new Vector3(-15f + (i % 4) * 10f, 0.05f, i < 4 ? 6f : -6f);
                WorldKit.Place("Fair_Stall", t, sp, i < 4 ? 180f : 0f, WorldKit.Accent(i));
                AddSolid(t, $"BazaarStall_{i}", sp + new Vector3(0f, 0.7f, 0f), new Vector3(4.6f, 1.4f, 2.2f));
            }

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
            WorldKit.Dress(go, "Prop_Kiosk", pos.y - 0.05f, WorldKit.Accent(id.Length));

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
                if (Time.time < _uskudarCd) { mode.RaiseStatusMessage(En ? "🗼 Enjoyed the Lantern Islet view recently!" : "🗼 Fener Adacığı manzarasına az önce baktın, birazdan tekrar uğra!"); return; }
                _uskudarCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(30);
                PlayerNeedsController.Instance?.RestoreEnergy(25f);
                NeighborhoodReputation.AddReputation(10, En ? "Lantern Islet" : "Fener Adacığı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🗼 Unforgettable Göksu Strait & Lantern Islet tea break! +30 ₺ · +25 Energy" : "🗼 Sazlık İskelesi sahilinde Fener Adacığı'na karşı çay keyfi! +30 ₺ · +25 Enerji");
            }
            else if (trig == _kadikoyTrigger)
            {
                if (Time.time < _kadikoyCd) { mode.RaiseStatusMessage(En ? "🐂 Coffee is brewing in Yelkenli!" : "🐂 Yelkenli kahvesi taze demleniyor, birazdan tekrar gel!"); return; }
                _kadikoyCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(25);
                PlayerNeedsController.Instance?.RestoreEnergy(25f);
                NeighborhoodReputation.AddReputation(8, En ? "Yelkenli Square" : "Yelkenli Meydanı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🐂 Met friends at Yelkenli Bull Square! +25 ₺ · +25 Energy" : "🐂 Yelkenli Tunç Meydanı'nda sahil kahvesi! +25 ₺ · +25 Enerji");
            }
            else if (trig == _galataTrigger)
            {
                if (Time.time < _galataCd) { mode.RaiseStatusMessage(En ? "🏰 Watchtower deck is resetting!" : "🏰 Gözcü seyir terası kalabalık, birazdan tekrar çıkabilirsin!"); return; }
                _galataCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(45);
                PlayerNeedsController.Instance?.RestoreEnergy(20f);
                NeighborhoodReputation.AddReputation(12, En ? "Watchtower" : "Gözcü Kulesi");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🏰 360° Göksu Cove & Kuzeyyaka Island skyline from Watchtower! +45 ₺ · +12 Rep" : "🏰 Gözcü Kulesi'nden 360° Göksu Koyu ve Kuzeyyaka Adası manzarası! +45 ₺ · +12 Saygınlık");
            }
            else if (trig == _sultanahmetTrigger)
            {
                if (Time.time < _sultanahmetCd) { mode.RaiseStatusMessage(En ? "🕌 Next Historic Square tour starts shortly!" : "🕌 Sıradaki Eski Meydan turu birazdan başlayacak!"); return; }
                _sultanahmetCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(60);
                PlayerNeedsController.Instance?.RestoreHealth(20f);
                NeighborhoodReputation.AddReputation(15, En ? "Eski Meydan Tour" : "Eski Meydan Turu");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🕌 Completed Kuzeyyaka ↔ Eski Meydan Grand Island Tour! +60 ₺ · +15 Rep" : "🕌 Kuzeyyaka ↔ Eski Meydan Büyük Ada Turu tamamlandı! +60 ₺ · +15 Saygınlık");
            }
            else if (trig == _modaTrigger)
            {
                if (Time.time < _modaCd) { mode.RaiseStatusMessage(En ? "🍦 Enjoyed Kumsal Pier gelato recently!" : "🍦 Kumsal sahilinde dondurma keyfini az önce yaptın!"); return; }
                _modaCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(25);
                PlayerNeedsController.Instance?.RestoreEnergy(30f);
                NeighborhoodReputation.AddReputation(8, En ? "Kumsal Waterfront" : "Kumsal Burnu");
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
