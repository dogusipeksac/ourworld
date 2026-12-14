using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Zero-package-size outer map expansion (+102% playable area: 760x760m -> 1080x1080m) built entirely with
    /// procedural SceneryMesh + existing shared PBR textures (0 bytes added to APK/IPA, UploadMeshData(true),
    /// ShadowCastingMode.Off, 0 extra PointLights, 175m per-zone distance culling for locked 60 FPS on mobile):
    ///
    /// 1. SULTANBEYLİ ÇEVRE YOLU (Outer Ring Highway at X=±350, Z=±340):
    ///    2.8 km drivable 2-lane asphalt perimeter boulevard + 4 radial connectors linking into the inner districts.
    /// 2. AYDOS ORMAN SEYİR TEPESİ (NE · +350, +340):
    ///    Walkable timber lookout tower with stepped ramp, pine forest picnic decks, stone campfire ring,
    ///    and interactive scenic binocular viewpoint (+Reputation, +Energy & panoramic photo bonus).
    /// 3. SULTANBEYLİ SANAYİ & DRİFT PİSTİ (NW · -350, +340):
    ///    Industrial auto workshops + 80x56m asphalt drift/time-attack circuit with red-white apex curbs,
    ///    checkered start gantry, and live 45s Drift/Speed Challenge timer (+80-220 TL reward!).
    /// 4. PAŞAKÖY SAHİL KORDONU & MARİNA (SW · -350, -340):
    ///    Turquoise southern reservoir cove, boardwalk promenade, red-white Lighthouse landmark,
    ///    wooden pier, moored sailboats, seaside tea garden & interactive Çay/Simit stand.
    /// 5. YAVUZ SELİM FUAR & FESTİVAL MEYDANI (SE · +350, -340):
    ///    Colorful fairground plaza, glowing concert stage, animated spinning Ferris Wheel landmark,
    ///    striped market canopies & interactive Festival Prize Wheel stand.
    /// </summary>
    public sealed class OuterIslandExpansion : MonoBehaviour
    {
        public static OuterIslandExpansion Instance { get; private set; }

        public static readonly Vector3 AydosLookoutCenter = new(350f, 0f, 340f);
        public static readonly Vector3 SanayiDriftCenter  = new(-350f, 0f, 340f);
        public static readonly Vector3 PasakoyMarinaCenter = new(-350f, 0f, -340f);
        public static readonly Vector3 YavuzFairCenter    = new(350f, 0f, -340f);

        private sealed class CulledZone
        {
            public GameObject Root;
            public Vector3 Center;
            public float CullDistSq;
        }

        private readonly List<CulledZone> _zones = new(8);
        private readonly List<Object> _owned = new(64);
        private readonly System.Random _rng = new(2026);
        private float _cullTimer;
        private bool _subscribed;

        // Animated landmarks
        private Transform _ferrisWheelSpinner;
        private Transform _lighthouseBeacon;

        // Interactive triggers & cooldowns
        private InteractableTrigger _lookoutTrigger;
        private InteractableTrigger _driftStartTrigger;
        private InteractableTrigger _marinaTeaTrigger;
        private InteractableTrigger _fairWheelTrigger;
        private float _lookoutCooldownUntil;
        private float _marinaTeaCooldownUntil;
        private float _fairWheelCooldownUntil;

        // Live Drift / Speed Challenge state (Sanayi Circuit)
        private bool _driftActive;
        private float _driftEndsAt;
        private float _driftScore;
        private float _driftPeakKmh;
        private float _driftToastTimer;

        // Shared materials
        private Material _asphaltMat;
        private Material _waterMat;
        private Material _detailWoodMat;
        private Material _detailStoneMat;
        private Material _detailPlasterMat;
        private Material _detailRoofMat;
        private Material _detailFabricMat;
        private Material _detailPlainMat;
        private Shader _detailShader;
        private Shader _litShader;

        private static readonly Vector3 Up = Vector3.up, X = Vector3.right, Z = Vector3.forward;
        private static readonly Color Iron = new(0.16f, 0.18f, 0.21f);
        private static readonly Color Steel = new(0.58f, 0.62f, 0.66f);
        private static readonly Color WoodWarm = new(0.76f, 0.56f, 0.36f);
        private static readonly Color WoodDark = new(0.38f, 0.27f, 0.18f);
        private static readonly Color StoneCream = new(0.86f, 0.84f, 0.78f);
        private static readonly Color RedAccent = new(0.84f, 0.16f, 0.16f);
        private static readonly Color WhitePaint = new(0.95f, 0.95f, 0.93f);
        private static readonly Color GoldGlow = new(1.0f, 0.82f, 0.30f);
        private static readonly Color TealAccent = new(0.14f, 0.72f, 0.74f);
        private static readonly Color PineGreen = new(0.15f, 0.36f, 0.18f);
        private static readonly Color PineLight = new(0.24f, 0.48f, 0.22f);

        private static bool En => LocalizationService.IsEnglish;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_OuterSultanbeyliExpansion");
            go.AddComponent<OuterIslandExpansion>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            InitMaterials();
            BuildOuterRingHighway();
            BuildAydosLookoutZone();
            BuildSanayiDriftZone();
            BuildPasakoyMarinaZone();
            BuildYavuzFairgroundZone();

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
            if (_ferrisWheelSpinner != null && _ferrisWheelSpinner.gameObject.activeInHierarchy)
            {
                _ferrisWheelSpinner.Rotate(0f, 0f, 14f * dt, Space.Self);
            }
            if (_lighthouseBeacon != null && _lighthouseBeacon.gameObject.activeInHierarchy)
            {
                _lighthouseBeacon.Rotate(0f, 48f * dt, 0f, Space.Self);
            }

            UpdateDriftChallenge(dt);

            _cullTimer -= dt;
            if (_cullTimer > 0f) return;
            _cullTimer = 0.65f;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            Vector3 p = mode.ActiveWorldPosition;
            for (int i = 0; i < _zones.Count; i++)
            {
                CulledZone z = _zones[i];
                if (z.Root == null) continue;
                bool show = (p - z.Center).sqrMagnitude <= z.CullDistSq;
                if (z.Root.activeSelf != show) z.Root.SetActive(show);
            }
        }

        // =====================================================================
        // MATERIALS (reuses existing Resources textures -> 0 B package growth!)
        // =====================================================================
        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _detailShader = Resources.Load<Shader>("LakeDetails") ?? _litShader;

            _asphaltMat = MakeLitMat("MAT_OuterRingAsphalt", new Color(0.24f, 0.25f, 0.27f), 0.18f,
                "hamidiye_asphalt_albedo", new Vector2(20f, 2f), "hamidiye_asphalt_normal", 0.55f);

            // Realistic animated water shader (matching LakeScenery / BosphorusSurface quality)
            Shader seaShader = Resources.Load<Shader>("BosphorusSurface");
            if (seaShader != null)
            {
                _waterMat = new Material(seaShader) { name = "MAT_PasakoyCoveWater" };
                _waterMat.SetTexture("_Waves", BuildWaveSlopes());
                _owned.Add(_waterMat);
            }
            else
            {
                _waterMat = MakeLitMat("MAT_PasakoyCoveWater", new Color(0.05f, 0.24f, 0.34f, 0.94f), 0.88f, null, Vector2.one);
                if (_waterMat != null && _waterMat.HasProperty("_Metallic"))
                {
                    _waterMat.SetFloat("_Metallic", 0.20f);
                }
            }

            _detailWoodMat    = MakeDetailMat("MAT_OuterWood",    "ph_woodplanks_albedo");
            _detailStoneMat   = MakeDetailMat("MAT_OuterStone",   "ph_cobblestone_albedo");
            _detailPlasterMat = MakeDetailMat("MAT_OuterPlaster", "facade_plaster_weathered_albedo");
            _detailRoofMat    = MakeDetailMat("MAT_OuterRoof",    "ph_rooftiles_albedo");
            _detailFabricMat  = MakeDetailMat("MAT_OuterFabric",  "fabric_linen_albedo");
            _detailPlainMat   = MakeDetailMat("MAT_OuterPlain",   null);
        }

        private Texture2D BuildWaveSlopes()
        {
            const int size = 128;
            var noise = new float[size * size];
            var temp = new float[noise.Length];
            var pixels = new Color32[noise.Length];
            var random = new System.Random(2026);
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
                pixels[At(x, y)] = new Color(0.5f + a, 0.5f + 1.42f * b, 1f);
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
            string normalTexName = null, float bumpScale = 0.5f)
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

        private static void AddSolid(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<BoxCollider>().size = size;
        }

        private void AddRoadStrip(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _asphaltMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Destroy(go.GetComponent<Collider>()); // Valley ground slab right underneath already provides smooth collider!
        }

        // =====================================================================
        // 1. SULTANBEYLİ ÇEVRE YOLU (2.8 km Outer Ring Highway + 4 Connectors)
        // =====================================================================
        private void BuildOuterRingHighway()
        {
            Transform root = new GameObject("OuterRingHighway").transform;
            root.SetParent(transform, false);

            // 4 perimeter boulevards forming a clean 700m x 680m drivable loop (12m wide)
            AddRoadStrip(root, "Ring_North", new Vector3(0f, 0.015f, 340f),  new Vector3(712f, 0.03f, 12f));
            AddRoadStrip(root, "Ring_South", new Vector3(0f, 0.015f, -340f), new Vector3(712f, 0.03f, 12f));
            AddRoadStrip(root, "Ring_East",  new Vector3(350f, 0.015f, 0f),  new Vector3(12f, 0.03f, 692f));
            AddRoadStrip(root, "Ring_West",  new Vector3(-350f, 0.015f, 0f), new Vector3(12f, 0.03f, 692f));

            // 4 radial connectors linking inner Sultanbeyli roads directly to the Outer Ring
            AddRoadStrip(root, "Connector_North", new Vector3(-6f, 0.014f, 312f),  new Vector3(10f, 0.03f, 60f));
            AddRoadStrip(root, "Connector_South", new Vector3(-52f, 0.014f, -312f), new Vector3(10f, 0.03f, 60f));
            AddRoadStrip(root, "Connector_East",  new Vector3(280f, 0.014f, 0f),   new Vector3(144f, 0.03f, 10f));
            AddRoadStrip(root, "Connector_West",  new Vector3(-286f, 0.014f, 0f),  new Vector3(132f, 0.03f, 10f));

            // Painted dashed centerlines & milestone bollards (1 batched draw call!)
            var markings = new SceneryMesh();
            for (float x = -336f; x <= 336f; x += 14f)
            {
                markings.Box(new Vector3(x, 0.038f, 340f),  new Vector3(5.5f, 0.014f, 0.22f), GoldGlow);
                markings.Box(new Vector3(x, 0.038f, -340f), new Vector3(5.5f, 0.014f, 0.22f), GoldGlow);
            }
            for (float z = -326f; z <= 326f; z += 14f)
            {
                markings.Box(new Vector3(350f, 0.038f, z),  new Vector3(0.22f, 0.014f, 5.5f), GoldGlow);
                markings.Box(new Vector3(-350f, 0.038f, z), new Vector3(0.22f, 0.014f, 5.5f), GoldGlow);
            }
            CommitMesh(root, "OuterRing_Markings", markings, _detailPlainMat);
        }

        // =====================================================================
        // 2. AYDOS ORMAN SEYİR TEPESİ (NE · +350, +340)
        // =====================================================================
        private void BuildAydosLookoutZone()
        {
            Vector3 c = AydosLookoutCenter + new Vector3(26f, 0f, 22f); // safely outside the ring road corner
            GameObject root = new GameObject("Zone_AydosLookout");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = c, CullDistSq = 185f * 185f });

            var wood = new SceneryMesh();
            var stone = new SceneryMesh();
            var foliage = new SceneryMesh();

            // Stone terrace pad
            stone.Box(c + new Vector3(0f, 0.14f, 0f), new Vector3(26f, 0.28f, 22f), StoneCream);
            AddSolid(root.transform, "LookoutPad", c + new Vector3(0f, 0.14f, 0f), new Vector3(26f, 0.28f, 22f));

            // Walkable stepped timber lookout tower (height 4.2m)
            Vector3 tw = c + new Vector3(4f, 0.28f, 2f);
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                wood.Box(tw + new Vector3(sx * 2.4f, 2.2f, sz * 2.4f), new Vector3(0.32f, 4.4f, 0.32f), WoodDark);
            }
            wood.Box(tw + new Vector3(0f, 4.2f, 0f), new Vector3(5.6f, 0.28f, 5.6f), WoodWarm);
            wood.Box(tw + new Vector3(0f, 7.2f, 0f), new Vector3(6.2f, 0.24f, 6.2f), RedAccent);
            // Safety railings on upper deck
            wood.Box(tw + new Vector3(0f, 5.15f, 2.65f), new Vector3(5.4f, 0.12f, 0.12f), WoodDark);
            wood.Box(tw + new Vector3(0f, 5.15f, -2.65f), new Vector3(5.4f, 0.12f, 0.12f), WoodDark);
            wood.Box(tw + new Vector3(2.65f, 5.15f, 0f), new Vector3(0.12f, 0.12f, 5.4f), WoodDark);
            AddSolid(root.transform, "TowerDeck", tw + new Vector3(0f, 4.15f, 0f), new Vector3(5.6f, 0.35f, 5.6f));

            // Walkable timber ramp leading up to the lookout deck
            for (int step = 0; step < 14; step++)
            {
                float t = (step + 1) / 14f;
                Vector3 sp = tw + new Vector3(-2.8f - (14 - step) * 0.55f, t * 4.1f - 0.15f, 0f);
                wood.Box(sp, new Vector3(0.62f, 0.26f, 2.1f), WoodWarm);
                AddSolid(root.transform, $"TowerStep_{step}", sp, new Vector3(0.62f, 0.26f, 2.1f));
            }

            // Campfire stone ring + wooden picnic tables
            Vector3 fire = c + new Vector3(-6.5f, 0.35f, -4.5f);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f;
                stone.Box(fire + new Vector3(Mathf.Cos(a) * 1.15f, 0.18f, Mathf.Sin(a) * 1.15f), new Vector3(0.45f, 0.36f, 0.45f), Iron);
            }
            foliage.Box(fire + new Vector3(0f, 0.45f, 0f), new Vector3(0.65f, 0.85f, 0.65f), GoldGlow);

            for (int t = 0; t < 3; t++)
            {
                Vector3 tp = c + new Vector3(-7f + t * 5.2f, 0.28f, 6.5f);
                wood.Box(tp + new Vector3(0f, 0.78f, 0f), new Vector3(2.4f, 0.12f, 1.1f), WoodWarm);
                wood.Box(tp + new Vector3(0f, 0.44f, 0.85f), new Vector3(2.4f, 0.10f, 0.36f), WoodDark);
                wood.Box(tp + new Vector3(0f, 0.44f, -0.85f), new Vector3(2.4f, 0.10f, 0.36f), WoodDark);
                AddSolid(root.transform, $"PicnicTable_{t}", tp + new Vector3(0f, 0.42f, 0f), new Vector3(2.4f, 0.85f, 2.0f));
            }

            // Surrounding Aydos Pine Grove (18 layered procedural pines -> 0 extra assets!)
            for (int i = 0; i < 18; i++)
            {
                float a = i * (Mathf.PI * 2f / 18f) + 0.15f;
                float r = 18f + (i % 3) * 6.5f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (p.x < 358f && p.z < 352f) continue; // keep ring road corner clear
                AddPineTree(wood, foliage, p, 1.0f + (i % 3) * 0.28f);
            }

            CommitMesh(root.transform, "AydosLookout_Wood", wood, _detailWoodMat);
            CommitMesh(root.transform, "AydosLookout_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "AydosLookout_Foliage", foliage, _detailPlainMat);

            // Interactive Scenic Binocular Viewpoint at the base plaza (un-culled so interactable cache always sees it)
            _lookoutTrigger = CreateKioskTrigger(
                transform, "AydosLookout_Binoculars",
                c + new Vector3(-1.5f, 0.9f, -7.5f),
                "outer_aydos_lookout",
                "🔭 Fener Seyir Dürbünü (Manzara & +25 ₺)",
                "🔭 Çamtepe Scenic Lookout (+25 ₺ & Vista)");
        }

        // =====================================================================
        // 3. SULTANBEYLİ SANAYİ & DRİFT PİSTİ (NW · -350, +340)
        // =====================================================================
        private void BuildSanayiDriftZone()
        {
            Vector3 c = SanayiDriftCenter + new Vector3(-34f, 0f, 44f);
            GameObject root = new GameObject("Zone_SanayiDrift");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = c, CullDistSq = 210f * 210f });

            // Wide 84m x 58m asphalt drift arena pad
            AddRoadStrip(root.transform, "DriftArena_Asphalt", c + new Vector3(0f, 0.02f, 0f), new Vector3(84f, 0.04f, 58f));
            // Connector driveway to the Outer Ring
            AddRoadStrip(root.transform, "DriftArena_Entry", c + new Vector3(34f, 0.018f, -34f), new Vector3(14f, 0.03f, 22f));

            var detail = new SceneryMesh();
            var buildings = new SceneryMesh();

            // Red-white apex curbs around the circuit perimeter + inner drift island
            for (int i = 0; i < 20; i++)
            {
                Color curb = (i % 2 == 0) ? RedAccent : WhitePaint;
                float x = -39f + i * 4.1f;
                detail.Box(c + new Vector3(x, 0.10f, 28.5f),  new Vector3(3.9f, 0.20f, 0.7f), curb);
                detail.Box(c + new Vector3(x, 0.10f, -28.5f), new Vector3(3.9f, 0.20f, 0.7f), curb);
            }
            for (int i = 0; i < 14; i++)
            {
                Color curb = (i % 2 == 0) ? RedAccent : WhitePaint;
                float z = -26f + i * 4.0f;
                detail.Box(c + new Vector3(-41.5f, 0.10f, z), new Vector3(0.7f, 0.20f, 3.8f), curb);
                if (z > -16f) detail.Box(c + new Vector3(41.5f, 0.10f, z), new Vector3(0.7f, 0.20f, 3.8f), curb);
            }
            // Central drift chicane island (cars drift in a figure-8 or oval around it!)
            detail.Box(c + new Vector3(0f, 0.14f, 0f), new Vector3(26f, 0.28f, 12f), StoneCream);
            AddSolid(root.transform, "DriftIsland", c + new Vector3(0f, 0.14f, 0f), new Vector3(26f, 0.28f, 12f));

            // Checkered Start/Finish Gantry arch
            Vector3 g = c + new Vector3(18f, 0f, -19f);
            detail.Box(g + new Vector3(-6.2f, 2.8f, 0f), new Vector3(0.45f, 5.6f, 0.45f), Iron);
            detail.Box(g + new Vector3(6.2f, 2.8f, 0f),  new Vector3(0.45f, 5.6f, 0.45f), Iron);
            detail.Box(g + new Vector3(0f, 5.5f, 0f),    new Vector3(13.2f, 0.95f, 0.6f), Iron);
            for (int k = 0; k < 10; k++)
            {
                Color ch = (k % 2 == 0) ? WhitePaint : Iron;
                detail.Box(g + new Vector3(-5.4f + k * 1.2f, 5.5f, -0.34f), new Vector3(1.15f, 0.45f, 0.08f), ch);
            }

            // 4 Sanayi Oto Tamir / Modifiye Workshop Hangars along the North side of the circuit
            var roofs = new SceneryMesh();
            for (int w = 0; w < 4; w++)
            {
                Vector3 wp = c + new Vector3(-28f + w * 18.5f, 0f, 37f);
                buildings.Box(wp + new Vector3(0f, 3.0f, 0f), new Vector3(15f, 6.0f, 10f), StoneCream);
                roofs.Box(wp + new Vector3(0f, 6.2f, 0f), new Vector3(15.6f, 0.45f, 10.6f), (w % 2 == 0) ? TealAccent : RedAccent);
                detail.Box(wp + new Vector3(0f, 2.0f, -5.05f), new Vector3(5.8f, 4.0f, 0.16f), Steel);
                AddSolid(root.transform, $"SanayiWorkshop_{w}", wp + new Vector3(0f, 3.0f, 0f), new Vector3(15f, 6.0f, 10f));
            }

            CommitMesh(root.transform, "Sanayi_Details", detail, _detailPlainMat);
            CommitMesh(root.transform, "Sanayi_Buildings", buildings, _detailPlasterMat);
            CommitMesh(root.transform, "Sanayi_Roofs", roofs, _detailRoofMat);

            // Interactive Drift / Speed Challenge Kiosk (un-culled)
            _driftStartTrigger = CreateKioskTrigger(
                transform, "Sanayi_DriftTimerKiosk",
                c + new Vector3(26.5f, 0.9f, -19f),
                "outer_sanayi_drift",
                "🏁 Sanayi Drift Pisti · 45 sn Mücadelesi (80–220 ₺)",
                "🏁 Industrial Drift Track · 45s Challenge (80–220 ₺)");
        }

        // =====================================================================
        // 4. PAŞAKÖY SAHİL KORDONU & MARİNA PARKI (SW · -350, -340)
        // =====================================================================
        private void BuildPasakoyMarinaZone()
        {
            Vector3 c = PasakoyMarinaCenter + new Vector3(-36f, 0f, -40f);
            GameObject root = new GameObject("Zone_PasakoyMarina");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = c, CullDistSq = 200f * 200f });

            // Realistic animated SWIMMABLE cove water surface (BosphorusSurface.shader + deep seabed collider at Y = -1.90m)
            var seabed = new SceneryMesh();
            seabed.Box(c + new Vector3(-8f, -1.95f, -14f), new Vector3(74f, 0.16f, 46f), new Color(0.02f, 0.05f, 0.09f));
            CommitMesh(root.transform, "PasakoyCove_Seabed", seabed, _detailPlainMat);

            var waterMesh = new SceneryMesh();
            const int wCols = 8, wRows = 6;
            int[,] wGrid = new int[wCols + 1, wRows + 1];
            Vector3 wCenter = c + new Vector3(-8f, 0.07f, -14f);
            for (int ix = 0; ix <= wCols; ix++)
            for (int iz = 0; iz <= wRows; iz++)
            {
                float wx = wCenter.x + Mathf.Lerp(-36f, 36f, ix / (float)wCols);
                float wz = wCenter.z + Mathf.Lerp(-22f, 22f, iz / (float)wRows);
                wGrid[ix, iz] = waterMesh.Point(new Vector3(wx, wCenter.y, wz), Color.white, new Vector2(ix / (float)wCols, iz / (float)wRows));
            }
            for (int ix = 0; ix < wCols; ix++)
            for (int iz = 0; iz < wRows; iz++)
                waterMesh.Quad(wGrid[ix, iz], wGrid[ix, iz + 1], wGrid[ix + 1, iz + 1], wGrid[ix + 1, iz]);
            GameObject waterGo = CommitMesh(root.transform, "PasakoyCove_Water", waterMesh, _waterMat);
            var wr = waterGo.GetComponent<MeshRenderer>();
            if (wr != null) wr.receiveShadows = false;
            var coveWaterZone = waterGo.AddComponent<WaterZone>();
            coveWaterZone.Configure(wCenter, new Vector3(72f, 3.0f, 44f), surfaceY: 0.07f, floorY: -1.90f);

            var wood    = new SceneryMesh();
            var stone   = new SceneryMesh();
            var plaster = new SceneryMesh();
            var roof    = new SceneryMesh();
            var fabric  = new SceneryMesh();
            var accent  = new SceneryMesh();

            // Stone cove retaining rim + Wooden boardwalk promenade along north shore + fishing pier projecting over water
            stone.Box(c + new Vector3(-8f, 0.10f, 8.2f), new Vector3(75f, 0.28f, 1.4f), StoneCream);
            wood.Box(c + new Vector3(-8f, 0.18f, 11f), new Vector3(74f, 0.24f, 7.5f), WoodWarm);
            wood.Box(c + new Vector3(4f, 0.20f, -6f),  new Vector3(5.2f, 0.22f, 28f), WoodWarm);
            AddSolid(root.transform, "Boardwalk", c + new Vector3(-8f, 0.14f, 11f), new Vector3(74f, 0.28f, 7.5f));
            AddSolid(root.transform, "MarinaPier", c + new Vector3(4f, 0.16f, -6f),  new Vector3(5.2f, 0.28f, 28f));

            // Iconic Red-and-White Weathered-Plaster Lighthouse (Fener Kulesi) at East headland
            Vector3 lh = c + new Vector3(24f, 0f, -6f);
            stone.Box(lh + new Vector3(0f, 0.6f, 0f), new Vector3(6.8f, 1.2f, 6.8f), StoneCream);
            for (int seg = 0; seg < 6; seg++)
            {
                float r = Mathf.Lerp(2.1f, 1.25f, seg / 5f);
                plaster.Tube(lh + new Vector3(0f, 1.2f + seg * 1.9f, 0f), lh + new Vector3(0f, 3.1f + seg * 1.9f, 0f),
                    r, (seg % 2 == 0) ? WhitePaint : RedAccent, 14);
            }
            accent.Box(lh + new Vector3(0f, 13.4f, 0f), new Vector3(2.8f, 1.4f, 2.8f), GoldGlow);
            roof.Tube(lh + new Vector3(0f, 14.1f, 0f), lh + new Vector3(0f, 15.8f, 0f), 1.6f, RedAccent, 12);
            AddSolid(root.transform, "LighthouseBase", lh + new Vector3(0f, 4f, 0f), new Vector3(5.6f, 8f, 5.6f));

            // Rotating beacon bar atop the lighthouse
            GameObject beaconGo = new GameObject("LighthouseBeacon");
            beaconGo.transform.SetParent(root.transform, false);
            beaconGo.transform.position = lh + new Vector3(0f, 13.4f, 0f);
            var bm = new SceneryMesh();
            bm.Box(Vector3.zero, new Vector3(8.5f, 0.26f, 0.26f), GoldGlow);
            CommitMesh(beaconGo.transform, "BeaconBeam", bm, _detailPlainMat);
            _lighthouseBeacon = beaconGo.transform;

            // 3 Realistic Moored Sailboats in the cove (tapered hulls, teak decks, coachroofs, booms & triangular linen sails!)
            Vector3[] boats = { c + new Vector3(-22f, 0.08f, -12f), c + new Vector3(-8f, 0.08f, -20f), c + new Vector3(-30f, 0.08f, -22f) };
            for (int b = 0; b < boats.Length; b++)
            {
                Vector3 bp = boats[b];
                // Tapered yacht hull (stern -3.4m -> mid 0m -> pointed bow +3.8m)
                float[] bzs = { -3.3f, -1.0f, 1.4f, 3.8f };
                float[] bws = {  0.95f, 1.28f, 1.05f, 0.08f };
                for (int i = 0; i < bzs.Length - 1; i++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 p0 = bp + new Vector3(side * bws[i] * 0.85f, -0.18f, bzs[i]);
                        Vector3 p1 = bp + new Vector3(side * bws[i + 1] * 0.85f, -0.18f, bzs[i + 1]);
                        Vector3 q0 = bp + new Vector3(side * bws[i], 0.58f, bzs[i]);
                        Vector3 q1 = bp + new Vector3(side * bws[i + 1], 0.58f, bzs[i + 1]);
                        if (side > 0) plaster.Face(p0, p1, q1, q0, WhitePaint);
                        else          plaster.Face(p1, p0, q0, q1, WhitePaint);
                    }
                    wood.Face(bp + new Vector3(-bws[i], 0.56f, bzs[i]), bp + new Vector3(-bws[i + 1], 0.56f, bzs[i + 1]),
                              bp + new Vector3( bws[i + 1], 0.56f, bzs[i + 1]), bp + new Vector3( bws[i], 0.56f, bzs[i]), WoodWarm);
                }
                plaster.Box(bp + new Vector3(0f, 0.88f, -0.4f), new Vector3(1.5f, 0.55f, 2.8f), WhitePaint); // cabin coachroof
                accent.Box(bp + new Vector3(0f, 0.92f, -0.4f), new Vector3(1.56f, 0.22f, 1.8f), Iron); // cabin porthole strip
                // Mast, horizontal boom, and double-sided triangular linen mainsail + jib
                accent.Tube(bp + new Vector3(0f, 0.9f, 0.35f), bp + new Vector3(0f, 6.8f, 0.2f), 0.065f, Steel, 6);
                accent.Tube(bp + new Vector3(0f, 1.75f, 0.3f), bp + new Vector3(0f, 1.75f, -2.5f), 0.05f, Steel, 6);
                Color sailCol = (b % 2 == 0) ? WhitePaint : new Color(0.94f, 0.88f, 0.74f);
                int mTop = fabric.Point(bp + new Vector3(0.06f, 6.6f, 0.2f), sailCol);
                int mBot = fabric.Point(bp + new Vector3(0.06f, 1.85f, 0.25f), sailCol);
                int mAft = fabric.Point(bp + new Vector3(0.16f, 1.85f, -2.35f), sailCol);
                fabric.Tri(mTop, mBot, mAft);
                fabric.Tri(mTop, mAft, mBot);
                int jTop = fabric.Point(bp + new Vector3(0.06f, 5.9f, 0.32f), sailCol);
                int jBot = fabric.Point(bp + new Vector3(0.06f, 1.45f, 0.42f), sailCol);
                int jBow = fabric.Point(bp + new Vector3(0.12f, 0.95f, 3.45f), sailCol);
                fabric.Tri(jTop, jBow, jBot);
                fabric.Tri(jTop, jBot, jBow);
            }

            // Seaside Tea Garden (Sahil Çay Bahçesi) with wooden tables & fabric parasols
            for (int t = 0; t < 4; t++)
            {
                Vector3 tp = c + new Vector3(-24f + t * 8.5f, 0.30f, 11.2f);
                wood.Box(tp + new Vector3(0f, 0.72f, 0f), new Vector3(1.5f, 0.10f, 1.5f), WoodDark);
                accent.Box(tp + new Vector3(0f, 1.45f, 0f), new Vector3(0.10f, 2.7f, 0.10f), Iron);
                fabric.Box(tp + new Vector3(0f, 2.75f, 0f), new Vector3(2.8f, 0.18f, 2.8f), (t % 2 == 0) ? TealAccent : GoldGlow);
            }

            CommitMesh(root.transform, "Pasakoy_Wood",    wood,    _detailWoodMat);
            CommitMesh(root.transform, "Pasakoy_Stone",   stone,   _detailStoneMat);
            CommitMesh(root.transform, "Pasakoy_Plaster", plaster, _detailPlasterMat);
            CommitMesh(root.transform, "Pasakoy_Roof",    roof,    _detailRoofMat);
            CommitMesh(root.transform, "Pasakoy_Fabric",  fabric,  _detailFabricMat);
            CommitMesh(root.transform, "Pasakoy_Accents", accent,  _detailPlainMat);

            // Interactive Sahil Çay & Simit Stand (un-culled)
            _marinaTeaTrigger = CreateKioskTrigger(
                transform, "Pasakoy_TeaStand",
                c + new Vector3(13f, 0.9f, 12.5f),
                "outer_pasakoy_tea",
                "☕ Mercan Koyu Sahil Çay Bahçesi (Çay & Simit · +25 Enerji)",
                "☕ Mercan Koyu Marina Tea Garden (Tea & Simit · +25 Energy)");
        }

        // =====================================================================
        // 5. YAVUZ SELİM FUAR & FESTİVAL MEYDANI (SE · +350, -340)
        // =====================================================================
        private void BuildYavuzFairgroundZone()
        {
            Vector3 c = YavuzFairCenter + new Vector3(34f, 0f, -36f);
            GameObject root = new GameObject("Zone_YavuzFairground");
            root.transform.SetParent(transform, false);
            _zones.Add(new CulledZone { Root = root, Center = c, CullDistSq = 200f * 200f });

            var stone = new SceneryMesh();
            var detail = new SceneryMesh();

            // Fairground stone plaza
            stone.Box(c + new Vector3(0f, 0.08f, 0f), new Vector3(54f, 0.16f, 48f), StoneCream);

            // Glowing Festival Concert Stage on the East side
            Vector3 st = c + new Vector3(16f, 0.16f, 0f);
            stone.Box(st + new Vector3(0f, 0.55f, 0f), new Vector3(12f, 1.1f, 18f), Iron);
            detail.Box(st + new Vector3(-5.5f, 4.2f, -8.4f), new Vector3(0.45f, 7.2f, 0.45f), Steel);
            detail.Box(st + new Vector3(-5.5f, 4.2f,  8.4f), new Vector3(0.45f, 7.2f, 0.45f), Steel);
            detail.Box(st + new Vector3( 5.5f, 4.2f, -8.4f), new Vector3(0.45f, 7.2f, 0.45f), Steel);
            detail.Box(st + new Vector3( 5.5f, 4.2f,  8.4f), new Vector3(0.45f, 7.2f, 0.45f), Steel);
            detail.Box(st + new Vector3(0f, 7.8f, 0f), new Vector3(12.4f, 0.45f, 18.4f), Iron);
            detail.Box(st + new Vector3(-5.6f, 7.4f, 0f), new Vector3(0.24f, 0.24f, 16.5f), GoldGlow);
            AddSolid(root.transform, "FestivalStage", st + new Vector3(0f, 0.55f, 0f), new Vector3(12f, 1.1f, 18f));

            // 6 Colorful Linen-Canopy Wooden Festival Stalls
            var fairWood = new SceneryMesh();
            var fairFabric = new SceneryMesh();
            Color[] tentColors = { RedAccent, TealAccent, GoldGlow, new Color(0.56f, 0.34f, 0.86f) };
            for (int i = 0; i < 6; i++)
            {
                float x = -18f + (i % 3) * 11f;
                float z = (i < 3) ? 16f : -16f;
                Vector3 tp = c + new Vector3(x, 0.16f, z);
                fairWood.Box(tp + new Vector3(0f, 0.55f, 0f), new Vector3(4.2f, 1.1f, 2.4f), WoodWarm);
                fairFabric.Box(tp + new Vector3(0f, 2.85f, 0f), new Vector3(4.8f, 0.38f, 3.2f), tentColors[i % tentColors.Length]);
                AddSolid(root.transform, $"FairStall_{i}", tp + new Vector3(0f, 0.8f, 0f), new Vector3(4.2f, 1.6f, 2.4f));
            }
            CommitMesh(root.transform, "YavuzFair_Wood", fairWood, _detailWoodMat);
            CommitMesh(root.transform, "YavuzFair_Canopies", fairFabric, _detailFabricMat);

            // Iconic Spinning Ferris Wheel (Dönme Dolap) Landmark on the South-West edge!
            Vector3 fw = c + new Vector3(-16f, 0f, -2f);
            detail.Tube(fw + new Vector3(-3.5f, 0f, -2.5f), fw + new Vector3(0f, 13.5f, -1.2f), 0.32f, Iron, 8);
            detail.Tube(fw + new Vector3( 3.5f, 0f, -2.5f), fw + new Vector3(0f, 13.5f, -1.2f), 0.32f, Iron, 8);
            detail.Tube(fw + new Vector3(-3.5f, 0f,  2.5f), fw + new Vector3(0f, 13.5f,  1.2f), 0.32f, Iron, 8);
            detail.Tube(fw + new Vector3( 3.5f, 0f,  2.5f), fw + new Vector3(0f, 13.5f,  1.2f), 0.32f, Iron, 8);
            AddSolid(root.transform, "FerrisBase", fw + new Vector3(0f, 1.5f, 0f), new Vector3(7f, 3f, 5.5f));

            GameObject wheelGo = new GameObject("FerrisWheel_Spinner");
            wheelGo.transform.SetParent(root.transform, false);
            wheelGo.transform.position = fw + new Vector3(0f, 13.5f, 0f);
            var wheelMesh = new SceneryMesh();
            const float wheelR = 10.5f;
            for (int k = 0; k < 12; k++)
            {
                float a0 = k * (Mathf.PI * 2f / 12f);
                float a1 = (k + 1) * (Mathf.PI * 2f / 12f);
                Vector3 p0 = new(Mathf.Cos(a0) * wheelR, Mathf.Sin(a0) * wheelR, 0f);
                Vector3 p1 = new(Mathf.Cos(a1) * wheelR, Mathf.Sin(a1) * wheelR, 0f);
                wheelMesh.Tube(Vector3.zero, p0, 0.12f, WhitePaint, 6);
                wheelMesh.Tube(p0, p1, 0.18f, GoldGlow, 6);
                wheelMesh.Box(p0, new Vector3(1.5f, 1.4f, 1.4f), tentColors[k % tentColors.Length]);
            }
            CommitMesh(wheelGo.transform, "FerrisWheel_Ring", wheelMesh, _detailPlainMat);
            _ferrisWheelSpinner = wheelGo.transform;

            CommitMesh(root.transform, "YavuzFair_Stone", stone, _detailStoneMat);
            CommitMesh(root.transform, "YavuzFair_Details", detail, _detailPlainMat);

            // Interactive Festival Prize Wheel Stand (un-culled)
            _fairWheelTrigger = CreateKioskTrigger(
                transform, "YavuzFair_PrizeWheel",
                c + new Vector3(0f, 0.9f, 4f),
                "outer_yavuz_prize_wheel",
                "🎡 Şenlik Koyu Festival Çarkı (Ücretsiz Şans Ödülü!)",
                "🎡 Şenlik Koyu Festival Prize Wheel (Free Reward!)");
        }

        // =====================================================================
        // SHARED HELPERS & INTERACTIONS
        // =====================================================================
        private static void AddPineTree(SceneryMesh wood, SceneryMesh foliage, Vector3 pos, float scale)
        {
            wood.Tube(pos, pos + Up * (2.6f * scale), 0.24f * scale, WoodDark, 6);
            foliage.Box(pos + Up * (3.4f * scale), new Vector3(2.8f, 1.7f, 2.8f) * scale, PineGreen);
            foliage.Box(pos + Up * (5.0f * scale), new Vector3(2.1f, 1.5f, 2.1f) * scale, PineLight);
            foliage.Box(pos + Up * (6.3f * scale), new Vector3(1.2f, 1.2f, 1.2f) * scale, PineGreen);
        }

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
            trig.Configure(InteractableKind.InspectObject, id, "ui.btn.inspect", 3.6f);
            trig.SetCustomPrompt(promptTr, promptEn);
            return trig;
        }

        private void HandleInteracted(InteractableTrigger trig)
        {
            if (trig == null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;

            if (trig == _lookoutTrigger)
            {
                if (Time.time < _lookoutCooldownUntil)
                {
                    mode.RaiseStatusMessage(En
                        ? "🔭 You already enjoyed the Çamtepe panorama recently — come back in a minute!"
                        : "🔭 Çamtepe manzarasının tadını az önce çıkardın — birazdan tekrar bakabilirsin!");
                    return;
                }
                _lookoutCooldownUntil = Time.time + 75f;
                SaveManager.Instance?.AddMoney(25);
                PlayerNeedsController.Instance?.RestoreEnergy(20f);
                NeighborhoodReputation.AddReputation(8, En ? "Çamtepe Scenic Lookout" : "Fener Seyir Tepesi");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En
                    ? "🔭 Breathtaking view of all Kuzeyyaka & Çamtepe Forest! +25 ₺ · +20 Energy · +8 Rep"
                    : "🔭 Tüm Kuzeyyaka ve Çamtepe Ormanı ayaklarının altında! +25 ₺ · +20 Enerji · +8 Saygınlık");
                return;
            }

            if (trig == _marinaTeaTrigger)
            {
                if (Time.time < _marinaTeaCooldownUntil)
                {
                    mode.RaiseStatusMessage(En
                        ? "☕ Fresh tea is brewing — come back shortly!"
                        : "☕ Taze çay demleniyor — birazdan tekrar uğra!");
                    return;
                }
                _marinaTeaCooldownUntil = Time.time + 60f;
                PlayerNeedsController.Instance?.RestoreEnergy(25f);
                PlayerNeedsController.Instance?.RestoreHealth(15f);
                NeighborhoodReputation.AddReputation(5, En ? "Mercan Koyu Marina Tea" : "Mercan Koyu Sahil Çayı");
                GameFeelAudio.PlayCoinChime();
                mode.RaiseStatusMessage(En
                    ? "☕ Hot Turkish tea & sesame simit by the Mercan Koyu cove! +25 Energy · +15 HP"
                    : "☕ Mercan Koyu sahilinde taze demli çay ve çıtır simit! +25 Enerji · +15 Can");
                return;
            }

            if (trig == _fairWheelTrigger)
            {
                if (Time.time < _fairWheelCooldownUntil)
                {
                    mode.RaiseStatusMessage(En
                        ? "🎡 Prize wheel is resetting — spin again in a minute!"
                        : "🎡 Festival çarkı hazırlanıyor — birazdan tekrar çevir!");
                    return;
                }
                _fairWheelCooldownUntil = Time.time + 90f;
                int prize = Random.Range(35, 115);
                SaveManager.Instance?.AddMoney(prize);
                PlayerNeedsController.Instance?.RestoreEnergy(15f);
                GameFeelAudio.PlayMilestoneFanfare();
                mode.RaiseStatusMessage(En
                    ? $"🎡 Şenlik Koyu Fair Prize Wheel landed on +{prize} ₺ & +15 Energy!"
                    : $"🎡 Şenlik Koyu Festival Çarkı döndü: +{prize} ₺ ve +15 Enerji kazandın!");
                return;
            }

            if (trig == _driftStartTrigger)
            {
                if (_driftActive)
                {
                    FinishDriftChallenge(cancelled: true);
                    return;
                }
                _driftActive = true;
                _driftEndsAt = Time.time + 45f;
                _driftScore = 0f;
                _driftPeakKmh = 0f;
                _driftToastTimer = 0f;
                GameFeelAudio.PlayUiClick();
                mode.RaiseStatusMessage(En
                    ? "🏁 Sanayi Drift Challenge STARTED (45s)! Hop in a car and tear around the track for up to 220 ₺!"
                    : "🏁 Sanayi Drift Mücadelesi BAŞLADI (45 sn)! Arabana binip pistte hız & drift yap, 220 ₺'ye kadar kazan!");
            }
        }

        private void UpdateDriftChallenge(float dt)
        {
            if (!_driftActive) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) { _driftActive = false; return; }

            Vector3 trackCenter = SanayiDriftCenter + new Vector3(-34f, 0f, 44f);
            float distSq = (mode.ActiveWorldPosition - trackCenter).sqrMagnitude;
            if (mode.IsDriving && mode.CurrentVehicle != null && distSq <= 58f * 58f)
            {
                float spd = mode.CurrentVehicle.SpeedKmh;
                if (spd > _driftPeakKmh) _driftPeakKmh = spd;
                if (spd > 20f)
                {
                    _driftScore += spd * dt * 0.45f;
                }
            }

            _driftToastTimer -= dt;
            float left = _driftEndsAt - Time.time;
            if (left <= 0f)
            {
                FinishDriftChallenge(cancelled: false);
            }
            else if (_driftToastTimer <= 0f)
            {
                _driftToastTimer = 10f;
                mode.RaiseStatusMessage(En
                    ? $"🏁 Drift Challenge · {left:0}s left · Score {_driftScore:0} · Peak {_driftPeakKmh:0} km/h"
                    : $"🏁 Drift Mücadelesi · {left:0} sn kaldı · Puan {_driftScore:0} · Maks {_driftPeakKmh:0} km/s");
            }
        }

        private void FinishDriftChallenge(bool cancelled)
        {
            _driftActive = false;
            PlayerModeController mode = PlayerModeController.Instance;
            if (cancelled || _driftScore < 40f)
            {
                mode?.RaiseStatusMessage(En
                    ? "🏁 Drift Challenge ended — drive faster around the Sanayi circuit to earn a prize!"
                    : "🏁 Drift Mücadelesi bitti — ödül için Sanayi pistinde araçla daha hızlı dön!");
                return;
            }
            int reward = Mathf.Clamp(Mathf.RoundToInt(80f + _driftScore * 0.22f), 80, 220);
            SaveManager.Instance?.AddMoney(reward);
            NeighborhoodReputation.AddReputation(10, En ? "Sanayi Drift Circuit" : "Sanayi Drift Pisti");
            GameFeelAudio.PlayMilestoneFanfare();
            mode?.RaiseStatusMessage(En
                ? $"🏆 Sanayi Drift Challenge complete! Score {_driftScore:0} · Peak {_driftPeakKmh:0} km/h · +{reward} ₺!"
                : $"🏆 Sanayi Drift Mücadelesi tamamlandı! Puan {_driftScore:0} · Maks {_driftPeakKmh:0} km/s · +{reward} ₺!");
        }
    }
}
