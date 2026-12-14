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
    public sealed class IstanbulSideExpansion : MonoBehaviour
    {
        public static IstanbulSideExpansion Instance { get; private set; }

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
        private Material _detailWoodMat;
        private Material _detailStoneMat;
        private Material _detailPlainMat;
        private Shader _litShader;
        private Shader _detailShader;

        private static readonly Color Iron       = new(0.16f, 0.18f, 0.21f);
        private static readonly Color Steel      = new(0.68f, 0.72f, 0.76f);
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
            GameObject go = new GameObject("OurWorld_IstanbulSideExpansion");
            go.AddComponent<IstanbulSideExpansion>();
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

            // Animate Bosphorus Ferries (Şehir Hatları Vapurları)
            for (int i = 0; i < _ferries.Count; i++)
            {
                var f = _ferries[i];
                if (f.tr == null) continue;
                Vector3 p = f.tr.position;
                p.z += f.speed * f.dir * dt;
                if (p.z > f.zMax) { p.z = f.zMax; f.dir = -1f; f.tr.rotation = Quaternion.Euler(0f, 180f, 0f); }
                else if (p.z < f.zMin) { p.z = f.zMin; f.dir = 1f; f.tr.rotation = Quaternion.identity; }
                p.y = 0.25f + Mathf.Sin(Time.time * 1.8f + i * 2.1f) * 0.06f;
                f.tr.position = p;
                _ferries[i] = f;
            }

            // Animate Nostalgic Red İstiklal Tramway
            if (_istiklalTram != null)
            {
                _tramPhase += dt * 0.14f;
                float t = Mathf.PingPong(_tramPhase, 1f);
                float z = Mathf.Lerp(GalataPlazaCenter.z - 42f, GalataPlazaCenter.z + 42f, t);
                _istiklalTram.position = new Vector3(GalataPlazaCenter.x - 24f, 0.22f, z);
            }

            if (_kizKulesiBeacon != null)
            {
                _kizKulesiBeacon.Rotate(0f, 42f * dt, 0f, Space.Self);
            }

            // Check Bosphorus Bridge intercontinental crossing bonus
            PlayerModeController mode = PlayerModeController.Instance;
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
                            ? "🌉 Crossed Bosphorus Bridge to the Asian Side! +40 ₺"
                            : "🌉 Boğaz Köprüsü'nden Anadolu Yakası'na geçtin! +40 ₺");
                    }
                    _lastContinentSide = 1;
                }
                else if (pos.x < -730f)
                {
                    if (_lastContinentSide == 1 && Time.time >= _bridgeBonusCooldownUntil)
                    {
                        _bridgeBonusCooldownUntil = Time.time + 90f;
                        SaveManager.Instance?.AddMoney(40);
                        NeighborhoodReputation.AddReputation(10, En ? "Bosphorus Crossing" : "Boğaz Geçişi");
                        GameFeelAudio.PlayMilestoneFanfare();
                        mode.RaiseStatusMessage(En
                            ? "🌉 Welcome to the European Side of Istanbul! +40 ₺ · +10 Rep"
                            : "🌉 Boğaz Köprüsü'nden İstanbul Avrupa Yakası'na hoş geldin! +40 ₺ · +10 Saygınlık");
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

            _asphaltMat = MakeLitMat("MAT_IstanbulAsphalt", new Color(0.22f, 0.23f, 0.25f), 0.18f, "hamidiye_asphalt_albedo", new Vector2(18f, 2f));
            _bosphorusMat = MakeLitMat("MAT_BosphorusWater", new Color(0.05f, 0.30f, 0.48f, 0.92f), 0.90f, null, Vector2.one);
            if (_bosphorusMat != null && _bosphorusMat.HasProperty("_Metallic"))
            {
                _bosphorusMat.SetFloat("_Metallic", 0.22f);
            }

            _detailWoodMat  = MakeDetailMat("MAT_IstWood",  "ph_woodplanks_albedo");
            _detailStoneMat = MakeDetailMat("MAT_IstStone", "ph_cobblestone_albedo");
            _detailPlainMat = MakeDetailMat("MAT_IstPlain", null);
        }

        private Material MakeLitMat(string name, Color col, float smooth, string texName, Vector2 tiling)
        {
            var m = new Material(_litShader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (!string.IsNullOrEmpty(texName))
            {
                Texture2D t = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + texName);
                if (t != null)
                {
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", tiling); }
                    if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", tiling); }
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

            // THE BOSPHORUS STRAIT (170m wide x 880m long deep blue waterway!)
            var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.name = "Istanbul_BosphorusStrait";
            water.transform.SetParent(root, false);
            water.transform.position = new Vector3(-660f, 0.06f, 0f);
            water.transform.localScale = new Vector3(170f, 0.12f, 880f);
            var wr = water.GetComponent<MeshRenderer>();
            wr.sharedMaterial = _bosphorusMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(water.GetComponent<Collider>());

            // Quay seawalls lining both sides of the Bosphorus
            var quay = new SceneryMesh();
            quay.Box(new Vector3(-574f, 0.35f, 0f), new Vector3(3.2f, 0.7f, 880f), StoneCream);
            quay.Box(new Vector3(-746f, 0.35f, 0f), new Vector3(3.2f, 0.7f, 880f), StoneCream);
            CommitMesh(root, "Bosphorus_Seawalls", quay, _detailStoneMat);

            // 3 Animated Iconic White-and-Yellow Şehir Hatları Istanbul Ferries!
            SpawnFerry(root, "SehirHatlari_Vapur_1", -605f, -340f, 340f, 8.5f,  1f, -80f);
            SpawnFerry(root, "SehirHatlari_Vapur_2", -660f, -340f, 340f, 7.2f, -1f, 140f);
            SpawnFerry(root, "SehirHatlari_Vapur_3", -712f, -340f, 340f, 9.0f,  1f, -220f);
        }

        private void SpawnFerry(Transform parent, string name, float x, float zMin, float zMax, float spd, float dir, float startZ)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, 0.25f, startZ);
            if (dir < 0f) go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var sm = new SceneryMesh();
            sm.Box(new Vector3(0f, 0.7f, 0f), new Vector3(5.2f, 1.4f, 19.5f), WhitePaint);
            sm.Box(new Vector3(0f, 2.0f, -0.5f), new Vector3(4.6f, 1.4f, 14.5f), WhitePaint);
            sm.Box(new Vector3(0f, 2.0f, -0.5f), new Vector3(4.7f, 0.45f, 12.5f), Iron); // salon windows
            sm.Box(new Vector3(0f, 3.6f, -1.5f), new Vector3(1.1f, 2.2f, 1.3f), GoldGlow); // classic yellow funnel
            sm.Box(new Vector3(0f, 4.7f, -1.5f), new Vector3(1.15f, 0.45f, 1.35f), Iron);
            CommitMesh(go.transform, name + "_Mesh", sm, _detailPlainMat);

            _ferries.Add((go.transform, x, zMin, zMax, spd, dir));
        }

        // =====================================================================
        // 2. 15 TEMMUZ ŞEHİTLER / BOĞAZ KÖPRÜSÜ (DRIVABLE SUSPENSION BRIDGE!)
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
            // Center elevated suspension deck: X = -605 -> -715 (112m flat span at y=8.2m)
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

            // Visual suspension architecture: Twin 38m steel pylons, crossbars, catenary cables & glowing LED strips!
            var bm = new SceneryMesh();
            float[] pylonX = { -610f, -710f };
            for (int p = 0; p < pylonX.Length; p++)
            {
                float px = pylonX[p];
                bm.Box(new Vector3(px, 19f,  7.6f), new Vector3(2.4f, 38f, 1.8f), Steel);
                bm.Box(new Vector3(px, 19f, -7.6f), new Vector3(2.4f, 38f, 1.8f), Steel);
                bm.Box(new Vector3(px, 24f,  0f),   new Vector3(1.8f, 1.8f, 15.2f), BridgeBlue);
                bm.Box(new Vector3(px, 36.5f, 0f),  new Vector3(2.0f, 2.2f, 16.0f), BridgeBlue);
                bm.Box(new Vector3(px, 37.9f, 0f),  new Vector3(0.5f, 0.5f, 15.6f), GoldGlow);
            }

            // Guardrail visuals + glowing bridge deck LED edge lines
            for (int side = -1; side <= 1; side += 2)
            {
                float z = side * 7.1f;
                bm.Box(new Vector3(-660f, deckY + 0.7f, z), new Vector3(114f, 0.85f, 0.25f), Steel);
                bm.Box(new Vector3(-660f, deckY + 1.18f, z), new Vector3(114f, 0.14f, 0.14f), GoldGlow);

                // Main parabolic suspension cable between the two pylons (-610 -> -710) + vertical hangers
                const int segs = 16;
                for (int s = 0; s < segs; s++)
                {
                    float t0 = s / (float)segs;
                    float t1 = (s + 1) / (float)segs;
                    float x0 = Mathf.Lerp(-610f, -710f, t0);
                    float x1 = Mathf.Lerp(-610f, -710f, t1);
                    float y0 = deckY + 3.2f + 26.8f * Mathf.Pow(2f * t0 - 1f, 2f);
                    float y1 = deckY + 3.2f + 26.8f * Mathf.Pow(2f * t1 - 1f, 2f);
                    bm.Tube(new Vector3(x0, y0, z), new Vector3(x1, y1, z), 0.28f, BridgeBlue, 6);
                    if (s > 0 && s < segs)
                    {
                        bm.Tube(new Vector3(x0, deckY + 0.5f, z), new Vector3(x0, y0, z), 0.09f, WhitePaint, 5);
                    }
                }
                // Backstay cables down to anchor blocks
                bm.Tube(new Vector3(-610f, 38f, z), new Vector3(-556f, 2.5f, z), 0.26f, BridgeBlue, 6);
                bm.Tube(new Vector3(-710f, 38f, z), new Vector3(-764f, 2.5f, z), 0.26f, BridgeBlue, 6);
            }
            // Center lane dashes on elevated deck
            for (float x = -708f; x <= -612f; x += 10f)
                bm.Box(new Vector3(x, deckY + 0.25f, 0f), new Vector3(4.5f, 0.04f, 0.24f), GoldGlow);

            CommitMesh(root.transform, "BosphorusBridge_Structure", bm, _detailPlainMat);
        }

        // =====================================================================
        // 3. ÜSKÜDAR SAHİLİ & KIZ KULESİ (MAIDEN'S TOWER)
        // =====================================================================
        private void BuildUskudarAndMaidensTower()
        {
            GameObject root = new GameObject("Zone_UskudarMaidensTower");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = UskudarShoreCenter, CullDistSq = 280f * 280f });

            var stone = new SceneryMesh();
            var detail = new SceneryMesh();

            // Üsküdar waterfront cobblestone promenade
            Vector3 u = UskudarShoreCenter;
            stone.Box(u + new Vector3(-8f, 0.14f, 0f), new Vector3(28f, 0.28f, 110f), StoneCream);
            for (int i = -4; i <= 4; i++)
            {
                Vector3 bp = u + new Vector3(-16f, 0.3f, i * 11f);
                detail.Box(bp + new Vector3(0f, 0.35f, 0f), new Vector3(0.75f, 0.5f, 2.4f), WoodWarm);
                detail.Box(bp + new Vector3(-2.5f, 2.2f, 0f), new Vector3(0.14f, 4.4f, 0.14f), Iron);
                detail.Box(bp + new Vector3(-2.5f, 4.5f, 0f), new Vector3(0.45f, 0.45f, 0.45f), GoldGlow);
            }

            // Iconic KIZ KULESİ (Maiden's Tower) on stone islet in the Bosphorus @ (-625, 0, -170)
            Vector3 k = MaidensTowerCenter;
            stone.Box(k + new Vector3(0f, 0.65f, 0f), new Vector3(20f, 1.3f, 20f), StoneWarm);
            stone.Box(k + new Vector3(0f, 2.2f, 0f), new Vector3(13f, 2.8f, 13f), WhitePaint);
            detail.Box(k + new Vector3(0f, 4.0f, 0f), new Vector3(13.6f, 0.8f, 13.6f), TramRed); // terracotta bastion roof
            // Central cylindrical tower + balcony + conical spire + golden finial
            detail.Tube(k + new Vector3(0f, 3.8f, 0f), k + new Vector3(0f, 14.5f, 0f), 2.8f, WhitePaint, 12);
            detail.Tube(k + new Vector3(0f, 14.5f, 0f), k + new Vector3(0f, 15.6f, 0f), 3.3f, StoneCream, 12);
            detail.Tube(k + new Vector3(0f, 15.6f, 0f), k + new Vector3(0f, 18.2f, 0f), 2.1f, WhitePaint, 12);
            detail.Tube(k + new Vector3(0f, 18.2f, 0f), k + new Vector3(0f, 22.8f, 0f), 1.6f, DomeLead, 10);
            detail.Tube(k + new Vector3(0f, 22.8f, 0f), k + new Vector3(0f, 24.8f, 0f), 0.18f, GoldGlow, 6);

            // Rotating beacon on Kız Kulesi
            var beacon = new GameObject("KizKulesiBeacon");
            beacon.transform.SetParent(root.transform, false);
            beacon.transform.position = k + new Vector3(0f, 17.2f, 0f);
            var bsm = new SceneryMesh();
            bsm.Box(Vector3.zero, new Vector3(7.5f, 0.28f, 0.28f), GoldGlow);
            CommitMesh(beacon.transform, "KizKulesi_Beam", bsm, _detailPlainMat);
            _kizKulesiBeacon = beacon.transform;

            CommitMesh(root.transform, "Uskudar_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "Uskudar_Details", detail, _detailPlainMat);

            _uskudarTrigger = CreateKioskTrigger(
                transform, "Uskudar_KizKulesiViewpoint",
                u + new Vector3(-11f, 0.9f, 0f),
                "istanbul_uskudar_kizkulesi",
                "🗼 Üsküdar Sahili · Kız Kulesi Manzarası & Çay (+30 ₺)",
                "🗼 Üsküdar Shore · Maiden's Tower Vista & Tea (+30 ₺)");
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
            var stone = new SceneryMesh();
            var detail = new SceneryMesh();

            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(44f, 0.24f, 44f), StoneCream);

            // Iconic Bronze Kadıköy Bull Statue (Altıyol Boğa Heykeli) on stepped stone plinth
            stone.Box(c + new Vector3(0f, 0.65f, 0f), new Vector3(5.2f, 1.3f, 3.6f), StoneWarm);
            detail.Box(c + new Vector3(0f, 2.0f, 0f), new Vector3(3.0f, 1.4f, 1.4f), Bronze); // muscular torso
            detail.Box(c + new Vector3(1.5f, 2.25f, 0f), new Vector3(1.1f, 1.0f, 1.0f), Bronze); // lowered charging head
            detail.Box(c + new Vector3(2.1f, 2.75f,  0.55f), new Vector3(0.55f, 0.18f, 0.18f), GoldGlow); // horns
            detail.Box(c + new Vector3(2.1f, 2.75f, -0.55f), new Vector3(0.55f, 0.18f, 0.18f), GoldGlow);
            AddSolid(root.transform, "BogaPedestal", c + new Vector3(0f, 1.4f, 0f), new Vector3(5.2f, 2.8f, 3.6f));

            // Detailed Kadıköy multi-story apartment & cafe facades (lit windows, balconies, awnings & roof cornices!)
            Color[] awnings = { TealAccent, TramRed, GoldGlow, BridgeBlue };
            for (int i = 0; i < 4; i++)
            {
                float x = -15f + i * 10f;
                Vector3 bp = c + new Vector3(x, 0f, 24f);
                stone.Box(bp + new Vector3(0f, 4.6f, 0f), new Vector3(8.6f, 9.2f, 8.2f), (i % 2 == 0) ? StoneCream : StoneWarm);
                detail.Box(bp + new Vector3(0f, 9.35f, 0f), new Vector3(9.0f, 0.35f, 8.6f), Iron); // roof cornice
                detail.Box(bp + new Vector3(0f, 2.85f, -4.55f), new Vector3(7.8f, 0.32f, 2.0f), awnings[i]); // shop awning
                detail.Box(bp + new Vector3(0f, 1.55f, -4.16f), new Vector3(6.4f, 2.4f, 0.14f), Iron); // glass storefront
                for (int fl = 0; fl < 2; fl++)
                {
                    float wy = 4.9f + fl * 2.6f;
                    for (int wx = -1; wx <= 1; wx++)
                    {
                        detail.Box(bp + new Vector3(wx * 2.4f, wy, -4.16f), new Vector3(1.35f, 1.45f, 0.10f), Iron);
                        detail.Box(bp + new Vector3(wx * 2.4f, wy, -4.22f), new Vector3(1.10f, 1.20f, 0.06f), GoldGlow);
                    }
                    stone.Box(bp + new Vector3(0f, wy - 0.8f, -4.65f), new Vector3(2.8f, 0.16f, 0.9f), StoneCream); // balcony
                    detail.Box(bp + new Vector3(0f, wy - 0.35f, -5.06f), new Vector3(2.8f, 0.75f, 0.08f), Iron);
                }
                AddSolid(root.transform, $"KadikoyBuilding_{i}", bp + new Vector3(0f, 4.6f, 0f), new Vector3(8.6f, 9.2f, 8.2f));
            }

            CommitMesh(root.transform, "Kadikoy_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "Kadikoy_Details", detail, _detailPlainMat);

            _kadikoyTrigger = CreateKioskTrigger(
                transform, "Kadikoy_BogaStand",
                c + new Vector3(5f, 0.9f, -7f),
                "istanbul_kadikoy_boga",
                "🐂 Kadıköy Boğa Meydanı · Moda Kahvesi (+25 ₺ · +25 Enerji)",
                "🐂 Kadıköy Bull Square · Moda Coffee (+25 ₺ · +25 Energy)");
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
            var stone = new SceneryMesh();
            var detail = new SceneryMesh();

            // Cobblestone Galata Plaza & İstiklal Pedestrian Avenue
            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(68f, 0.24f, 96f), StoneCream);

            // ICONIC GALATA TOWER (34m tall medieval Genoese cylindrical stone tower!)
            Vector3 g = c + new Vector3(8f, 0.24f, 0f);
            stone.Tube(g, g + Vector3.up * 22.5f, 5.2f, StoneWarm, 16);
            stone.Tube(g + Vector3.up * 22.5f, g + Vector3.up * 24.0f, 5.9f, StoneCream, 16); // observation balcony
            detail.Tube(g + Vector3.up * 23.6f, g + Vector3.up * 24.6f, 6.0f, Iron, 16); // iron railing
            detail.Tube(g + Vector3.up * 24.0f, g + Vector3.up * 32.5f, 4.6f, DomeLead, 14); // conical slate spire
            detail.Tube(g + Vector3.up * 32.5f, g + Vector3.up * 35.2f, 0.25f, GoldGlow, 6); // golden alem finial
            AddSolid(root.transform, "GalataTowerBase", g + Vector3.up * 10f, new Vector3(10.2f, 20f, 10.2f));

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

            // Historic Beyoğlu Neo-Classical apartment facades framing İstiklal (with lit windows, balconies & shopfronts!)
            for (int i = 0; i < 4; i++)
            {
                Vector3 bp = c + new Vector3(-36f, 0f, -30f + i * 20f);
                stone.Box(bp + new Vector3(0f, 5.8f, 0f), new Vector3(10f, 11.6f, 16f), (i % 2 == 0) ? StoneCream : StoneWarm);
                detail.Box(bp + new Vector3(0f, 11.75f, 0f), new Vector3(10.5f, 0.4f, 16.5f), Iron);
                detail.Box(bp + new Vector3(5.3f, 3.1f, 0f), new Vector3(1.8f, 0.32f, 13f), (i % 2 == 0) ? TramRed : TealAccent);
                detail.Box(bp + new Vector3(5.06f, 1.6f, 0f), new Vector3(0.14f, 2.6f, 11.5f), Iron);
                for (int fl = 0; fl < 3; fl++)
                {
                    float wy = 4.9f + fl * 2.5f;
                    for (int wz = -2; wz <= 2; wz++)
                    {
                        detail.Box(bp + new Vector3(5.06f, wy, wz * 2.8f), new Vector3(0.10f, 1.45f, 1.35f), Iron);
                        detail.Box(bp + new Vector3(5.12f, wy, wz * 2.8f), new Vector3(0.06f, 1.20f, 1.10f), GoldGlow);
                    }
                }
                AddSolid(root.transform, $"BeyogluFacade_{i}", bp + new Vector3(0f, 5.8f, 0f), new Vector3(10f, 11.6f, 16f));
            }

            CommitMesh(root.transform, "Galata_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "Galata_Details", detail, _detailPlainMat);

            _galataTrigger = CreateKioskTrigger(
                transform, "Galata_TowerEntry",
                g + new Vector3(-7.5f, 0.9f, -5.5f),
                "istanbul_galata_tower",
                "🏰 Galata Kulesi Seyir Terası (İstanbul Panoraması · +45 ₺)",
                "🏰 Galata Tower Observation Deck (Istanbul Panorama · +45 ₺)");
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
            var stone = new SceneryMesh();
            var detail = new SceneryMesh();

            // Grand Sultanahmet Travertine Plaza
            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(82f, 0.24f, 82f), StoneCream);

            // ICONIC SULTANAHMET MOSQUE (Blue Mosque Silhouette with Central Dome + 6 Minarets!)
            Vector3 m = c + new Vector3(-16f, 0.24f, 0f);
            stone.Box(m + new Vector3(0f, 6.0f, 0f), new Vector3(28f, 12f, 28f), StoneCream);
            detail.Tube(m + new Vector3(0f, 12.0f, 0f), m + new Vector3(0f, 18.5f, 0f), 9.5f, DomeLead, 16); // main dome
            detail.Tube(m + new Vector3(0f, 18.5f, 0f), m + new Vector3(0f, 21.8f, 0f), 4.2f, DomeLead, 14);
            detail.Tube(m + new Vector3(0f, 21.8f, 0f), m + new Vector3(0f, 24.0f, 0f), 0.22f, GoldGlow, 6);
            // 4 semi-domes
            Vector3[] semis = { new(9.5f, 11.5f, 0f), new(-9.5f, 11.5f, 0f), new(0f, 11.5f, 9.5f), new(0f, 11.5f, -9.5f) };
            for (int s = 0; s < semis.Length; s++)
                detail.Tube(m + semis[s], m + semis[s] + Vector3.up * 4.5f, 4.8f, DomeLead, 12);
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
                stone.Tube(mp, mp + Vector3.up * 26f, 0.95f, StoneCream, 10);
                detail.Tube(mp + Vector3.up * 16f, mp + Vector3.up * 16.9f, 1.35f, GoldGlow, 10); // şerefe 1
                detail.Tube(mp + Vector3.up * 21f, mp + Vector3.up * 21.9f, 1.30f, GoldGlow, 10); // şerefe 2
                detail.Tube(mp + Vector3.up * 26f, mp + Vector3.up * 30.5f, 0.85f, DomeLead, 8);  // külah spire
            }
            AddSolid(root.transform, "SultanahmetMosque", m + new Vector3(0f, 6f, 0f), new Vector3(28f, 12f, 28f));

            // Dikilitaş (Egyptian Obelisk) & Cypress Trees in the square
            Vector3 ob = c + new Vector3(18f, 0.24f, 6f);
            stone.Box(ob + new Vector3(0f, 1.2f, 0f), new Vector3(3.6f, 2.4f, 3.6f), StoneWarm);
            detail.Box(ob + new Vector3(0f, 8.8f, 0f), new Vector3(1.5f, 13.2f, 1.5f), new Color(0.74f, 0.56f, 0.44f));
            AddSolid(root.transform, "DikilitasBase", ob + new Vector3(0f, 3f, 0f), new Vector3(3.6f, 6f, 3.6f));

            // Ornamental Pool + Cypress Garden
            detail.Box(c + new Vector3(18f, 0.34f, -14f), new Vector3(11f, 0.28f, 11f), TealAccent);
            for (int t = 0; t < 6; t++)
            {
                Vector3 tp = c + new Vector3(28f, 0.24f, -24f + t * 9.5f);
                detail.Tube(tp, tp + Vector3.up * 7.5f, 0.95f, PineGreen, 7);
            }

            CommitMesh(root.transform, "Sultanahmet_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "Sultanahmet_Details", detail, _detailPlainMat);

            _sultanahmetTrigger = CreateKioskTrigger(
                transform, "Sultanahmet_TourHub",
                c + new Vector3(14f, 0.9f, 18f),
                "istanbul_sultanahmet_tour",
                "🕌 Sultanahmet Meydanı · İstanbul Turu Ödülü (+60 ₺ · +15 Saygınlık)",
                "🕌 Sultanahmet Square · Historic Istanbul Tour Bonus (+60 ₺ · +15 Rep)");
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
            var stone = new SceneryMesh();
            var wood = new SceneryMesh();
            var detail = new SceneryMesh();

            // Moda coastal park promenade + timber viewing pier projecting over Bosphorus
            stone.Box(c + new Vector3(4f, 0.14f, 0f), new Vector3(32f, 0.28f, 64f), StoneCream);
            wood.Box(c + new Vector3(-24f, 0.22f, 0f), new Vector3(36f, 0.28f, 7.5f), WoodWarm);
            AddSolid(root.transform, "ModaPierDeck", c + new Vector3(-24f, 0.20f, 0f), new Vector3(36f, 0.34f, 7.5f));

            // Historic Neo-Classical Moda Pier Pavilion at the end of the pier
            Vector3 pv = c + new Vector3(-40f, 0.36f, 0f);
            stone.Box(pv + new Vector3(0f, 2.4f, 0f), new Vector3(10f, 4.8f, 11f), WhitePaint);
            detail.Box(pv + new Vector3(0f, 5.1f, 0f), new Vector3(10.8f, 0.7f, 11.8f), TealAccent);
            detail.Tube(pv + new Vector3(0f, 5.5f, 0f), pv + new Vector3(0f, 7.6f, 0f), 2.6f, DomeLead, 10);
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

            CommitMesh(root.transform, "Moda_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "Moda_Wood", wood, _detailWoodMat);
            CommitMesh(root.transform, "Moda_Details", detail, _detailPlainMat);

            _modaTrigger = CreateKioskTrigger(
                transform, "Moda_IceCreamStand",
                c + new Vector3(0f, 0.9f, -12f),
                "istanbul_moda_sahil",
                "🍦 Moda Sahili & İskele · Gün Batımı Dondurması (+25 ₺ · +30 Enerji)",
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
            var stone = new SceneryMesh();
            var detail = new SceneryMesh();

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
            stone.Box(c + new Vector3(50f, 2.6f, 0f),  new Vector3(11f, 4.6f, 10f), WhitePaint);
            detail.Box(c + new Vector3(50f, 5.1f, 0f), new Vector3(11.6f, 0.6f, 10.6f), DomeLead);
            AddSolid(root.transform, "BesiktasPier", c + new Vector3(44f, 0.25f, 0f), new Vector3(26f, 0.5f, 12f));

            // Iconic 24m Dolmabahçe Clock Tower (Dolmabahçe Saat Kulesi) on the coastal promenade!
            Vector3 ct = new Vector3(-766f, 0f, 64f);
            stone.Box(ct + new Vector3(0f, 3.0f, 0f),  new Vector3(6.2f, 6.0f, 6.2f), StoneCream);
            stone.Box(ct + new Vector3(0f, 8.5f, 0f),  new Vector3(4.8f, 5.2f, 4.8f), StoneWarm);
            stone.Box(ct + new Vector3(0f, 14.0f, 0f), new Vector3(3.8f, 5.8f, 3.8f), StoneCream);
            stone.Box(ct + new Vector3(0f, 19.0f, 0f), new Vector3(3.2f, 4.4f, 3.2f), WhitePaint);
            // 4 glowing golden clock faces
            detail.Box(ct + new Vector3( 1.68f, 19.0f, 0f), new Vector3(0.12f, 1.5f, 1.5f), GoldGlow);
            detail.Box(ct + new Vector3(-1.68f, 19.0f, 0f), new Vector3(0.12f, 1.5f, 1.5f), GoldGlow);
            detail.Box(ct + new Vector3(0f, 19.0f,  1.68f), new Vector3(1.5f, 1.5f, 0.12f), GoldGlow);
            detail.Box(ct + new Vector3(0f, 19.0f, -1.68f), new Vector3(1.5f, 1.5f, 0.12f), GoldGlow);
            detail.Tube(ct + new Vector3(0f, 21.2f, 0f), ct + new Vector3(0f, 24.4f, 0f), 1.6f, DomeLead, 10);
            AddSolid(root.transform, "DolmabahceClockTower", ct + new Vector3(0f, 6f, 0f), new Vector3(6.2f, 12f, 6.2f));

            CommitMesh(root.transform, "Besiktas_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "Besiktas_Details", detail, _detailPlainMat);

            _besiktasTrigger = CreateKioskTrigger(
                transform, "Besiktas_CarsiBreakfast",
                c + new Vector3(6f, 0.9f, -10f),
                "istanbul_besiktas_carsi",
                "🦅 Beşiktaş Çarşı & Kahvaltıcılar (+35 ₺ · +30 Enerji)",
                "🦅 Beşiktaş Bazaar & Breakfast Street (+35 ₺ · +30 Energy)");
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
            var stone = new SceneryMesh();
            var detail = new SceneryMesh();

            // Grand Bazaar cobblestone courtyard & arcade floor
            stone.Box(c + new Vector3(0f, 0.12f, 0f), new Vector3(54f, 0.24f, 44f), StoneCream);

            // Iconic Nuruosmaniye Grand Portal Arch on the East entrance facing Sultanahmet
            Vector3 gate = c + new Vector3(24f, 0.24f, 0f);
            stone.Box(gate + new Vector3(0f, 4.5f,  7.2f), new Vector3(3.2f, 9.0f, 5.2f), StoneWarm);
            stone.Box(gate + new Vector3(0f, 4.5f, -7.2f), new Vector3(3.2f, 9.0f, 5.2f), StoneWarm);
            stone.Box(gate + new Vector3(0f, 7.8f,  0f),   new Vector3(3.4f, 2.8f, 19.8f), StoneCream);
            detail.Box(gate + new Vector3(1.75f, 7.8f, 0f), new Vector3(0.18f, 1.4f, 11.5f), TramRed); // Kapalıçarşı signboard
            detail.Box(gate + new Vector3(1.85f, 7.8f, 0f), new Vector3(0.10f, 0.45f, 9.5f), GoldGlow);
            AddSolid(root.transform, "BazaarGate_N", gate + new Vector3(0f, 4.5f,  7.2f), new Vector3(3.2f, 9.0f, 5.2f));
            AddSolid(root.transform, "BazaarGate_S", gate + new Vector3(0f, 4.5f, -7.2f), new Vector3(3.2f, 9.0f, 5.2f));

            // North & South Bazaar Halls with 9 Iconic Vaulted Lead Domes!
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 wing = c + new Vector3(-2f, 0.24f, side * 14.5f);
                stone.Box(wing + new Vector3(0f, 3.6f, 0f), new Vector3(44f, 7.2f, 11f), StoneCream);
                AddSolid(root.transform, side > 0 ? "BazaarWing_N" : "BazaarWing_S", wing + new Vector3(0f, 3.6f, 0f), new Vector3(44f, 7.2f, 11f));
                for (int d = -2; d <= 2; d++)
                {
                    detail.Tube(wing + new Vector3(d * 8.5f, 7.2f, 0f), wing + new Vector3(d * 8.5f, 9.4f, 0f), 3.4f, DomeLead, 10);
                }
            }

            // 8 Colorful Turkish Carpet, Mosaic Lantern & Spice Market Stalls lining the walkable central arcade!
            Color[] stallColors = { TramRed, GoldGlow, TealAccent, BridgeBlue };
            for (int i = 0; i < 8; i++)
            {
                float x = -15f + (i % 4) * 10f;
                float z = (i < 4) ? 7.2f : -7.2f;
                Vector3 sp = c + new Vector3(x, 0.24f, z);
                detail.Box(sp + new Vector3(0f, 0.65f, 0f), new Vector3(4.6f, 1.3f, 2.2f), WoodWarm);
                detail.Box(sp + new Vector3(0f, 2.7f, 0f),  new Vector3(5.0f, 0.35f, 2.8f), stallColors[i % stallColors.Length]);
                detail.Box(sp + new Vector3(0f, 2.2f, 0f),  new Vector3(0.55f, 0.55f, 0.55f), GoldGlow); // hanging mosaic lantern
                AddSolid(root.transform, $"BazaarStall_{i}", sp + new Vector3(0f, 0.7f, 0f), new Vector3(4.6f, 1.4f, 2.2f));
            }

            CommitMesh(root.transform, "Kapalicarsi_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "Kapalicarsi_Details", detail, _detailPlainMat);

            _grandBazaarTrigger = CreateKioskTrigger(
                transform, "Kapalicarsi_MerchantStand",
                c + new Vector3(6f, 0.9f, 0f),
                "istanbul_kapalicarsi",
                "🏮 Kapalıçarşı · Halı & Baharat Ticareti (+55 ₺ · +12 Saygınlık)",
                "🏮 Grand Bazaar · Carpet & Spice Trade (+55 ₺ · +12 Rep)");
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
            r.sharedMaterial = _detailPlainMat;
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
                NeighborhoodReputation.AddReputation(10, En ? "Maiden's Tower" : "Kız Kulesi");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🗼 Unforgettable Bosphorus & Maiden's Tower tea break! +30 ₺ · +25 Energy" : "🗼 Üsküdar sahilinde Kız Kulesi'ne karşı çay keyfi! +30 ₺ · +25 Enerji");
            }
            else if (trig == _kadikoyTrigger)
            {
                if (Time.time < _kadikoyCd) { mode.RaiseStatusMessage(En ? "🐂 Coffee is brewing in Kadıköy!" : "🐂 Kadıköy kahvesi taze demleniyor, birazdan tekrar gel!"); return; }
                _kadikoyCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(25);
                PlayerNeedsController.Instance?.RestoreEnergy(25f);
                NeighborhoodReputation.AddReputation(8, En ? "Kadıköy Square" : "Kadıköy Meydanı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🐂 Met friends at Kadıköy Bull Square! +25 ₺ · +25 Energy" : "🐂 Kadıköy Boğa Meydanı'nda Moda kahvesi! +25 ₺ · +25 Enerji");
            }
            else if (trig == _galataTrigger)
            {
                if (Time.time < _galataCd) { mode.RaiseStatusMessage(En ? "🏰 Galata Tower deck is resetting!" : "🏰 Galata seyir terası kalabalık, birazdan tekrar çıkabilirsin!"); return; }
                _galataCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(45);
                PlayerNeedsController.Instance?.RestoreEnergy(20f);
                NeighborhoodReputation.AddReputation(12, En ? "Galata Tower" : "Galata Kulesi");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🏰 360° Golden Horn & Istanbul skyline from Galata Tower! +45 ₺ · +12 Rep" : "🏰 Galata Kulesi'nden 360° Haliç ve İstanbul manzarası! +45 ₺ · +12 Saygınlık");
            }
            else if (trig == _sultanahmetTrigger)
            {
                if (Time.time < _sultanahmetCd) { mode.RaiseStatusMessage(En ? "🕌 Next Historic Istanbul tour starts shortly!" : "🕌 Sıradaki Tarihi Yarımada turu birazdan başlayacak!"); return; }
                _sultanahmetCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(60);
                PlayerNeedsController.Instance?.RestoreHealth(20f);
                NeighborhoodReputation.AddReputation(15, En ? "Sultanahmet Tour" : "Sultanahmet Turu");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🕌 Completed Sultanbeyli ↔ Sultanahmet Istanbul Grand Tour! +60 ₺ · +15 Rep" : "🕌 Sultanbeyli ↔ Sultanahmet Büyük İstanbul Turu tamamlandı! +60 ₺ · +15 Saygınlık");
            }
            else if (trig == _modaTrigger)
            {
                if (Time.time < _modaCd) { mode.RaiseStatusMessage(En ? "🍦 Enjoyed Moda gelato recently!" : "🍦 Moda sahilinde dondurma keyfini az önce yaptın!"); return; }
                _modaCd = Time.time + 75f;
                SaveManager.Instance?.AddMoney(25);
                PlayerNeedsController.Instance?.RestoreEnergy(30f);
                NeighborhoodReputation.AddReputation(8, En ? "Moda Waterfront" : "Moda Sahili");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🍦 Sunset walk & gelato at historic Moda Pier! +25 ₺ · +30 Energy" : "🍦 Tarihi Moda İskelesi'nde gün batımı ve dondurma keyfi! +25 ₺ · +30 Enerji");
            }
            else if (trig == _besiktasTrigger)
            {
                if (Time.time < _besiktasCd) { mode.RaiseStatusMessage(En ? "🦅 Beşiktaş breakfast tables are being set!" : "🦅 Beşiktaş kahvaltı masaları tazeleniyor, birazdan tekrar uğra!"); return; }
                _besiktasCd = Time.time + 80f;
                SaveManager.Instance?.AddMoney(35);
                PlayerNeedsController.Instance?.RestoreEnergy(30f);
                PlayerNeedsController.Instance?.RestoreHealth(15f);
                NeighborhoodReputation.AddReputation(10, En ? "Beşiktaş Square" : "Beşiktaş Çarşı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En ? "🦅 Legendary Beşiktaş Breakfast Street & Dolmabahçe view! +35 ₺ · +30 Energy" : "🦅 Beşiktaş Kahvaltıcılar Sokağı ve Dolmabahçe manzarası! +35 ₺ · +30 Enerji");
            }
            else if (trig == _grandBazaarTrigger)
            {
                if (Time.time < _grandBazaarCd) { mode.RaiseStatusMessage(En ? "🏮 Grand Bazaar merchants are restocking!" : "🏮 Kapalıçarşı esnafı yeni malları diziyor, birazdan tekrar gel!"); return; }
                _grandBazaarCd = Time.time + 90f;
                SaveManager.Instance?.AddMoney(55);
                NeighborhoodReputation.AddReputation(12, En ? "Grand Bazaar" : "Kapalıçarşı");
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En ? "🏮 Great bargain at the historic Grand Bazaar! +55 ₺ · +12 Rep" : "🏮 Tarihi Kapalıçarşı'da kârlı halı & baharat alışverişi! +55 ₺ · +12 Saygınlık");
            }
        }
    }
}
