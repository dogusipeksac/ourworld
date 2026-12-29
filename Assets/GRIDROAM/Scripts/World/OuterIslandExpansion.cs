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
    ///    checkered start gantry, and live 45s Drift/Speed Challenge timer (+35-95 TL reward!).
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
                bool show = SoftCull.Show(z.Root, z.Center, (p - z.Center).sqrMagnitude, Mathf.Sqrt(z.CullDistSq));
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
            // Keep BoxCollider aligned to visual top (extends downward >= 6 cm so fast cars & feet never sink/tunnel into valley floor).
            BoxCollider bc = go.GetComponent<BoxCollider>();
            if (bc != null && size.y > 0.001f)
            {
                float thickLocalY = Mathf.Max(1f, 0.06f / size.y);
                bc.center = new Vector3(0f, 0.5f - thickLocalY * 0.5f, 0f);
                bc.size = new Vector3(1f, thickLocalY, 1f);
            }
        }

        // =====================================================================
        // 1. SULTANBEYLİ ÇEVRE YOLU (2.8 km Outer Ring Highway + 4 Connectors)
        // =====================================================================
        /// <summary>The ring and its four connectors as (centre x, centre z, size x, size z); the houses of the street map keep off them.</summary>
        internal static readonly Vector4[] RingRoads =
        {
            new Vector4(0f, 340f, 712f, 12f), new Vector4(0f, -340f, 712f, 12f),
            new Vector4(350f, 0f, 12f, 692f), new Vector4(-350f, 0f, 12f, 692f),
            new Vector4(-6f, 312f, 10f, 60f), new Vector4(-69f, -303f, 9f, 80f),
            new Vector4(280f, 0f, 144f, 10f), new Vector4(-286f, 0f, 132f, 10f)
        };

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
            AddRoadStrip(root, "Connector_South", new Vector3(-69f, 0.014f, -303f), new Vector3(9f, 0.03f, 80f)); // between the school and the park, not through its playground
            AddRoadStrip(root, "Connector_East",  new Vector3(280f, 0.014f, 0f),   new Vector3(144f, 0.03f, 10f));
            AddRoadStrip(root, "Connector_West",  new Vector3(-286f, 0.014f, 0f),  new Vector3(132f, 0.03f, 10f));

            AddRoadStrip(root, "Kadife_Udeh_Link", new Vector3(-39.8f, 0.013f, -195.5f), new Vector3(8f, 0.03f, 17f)); // the street map stops short of Kadife here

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
            Transform t = root.transform;

            WorldKit.Place("Plaza_26x22", t, c + new Vector3(0f, 0.04f, 0f));
            AddSolid(t, "LookoutPad", c + new Vector3(0f, 0.14f, 0f), new Vector3(26f, 0.28f, 22f));

            // Walkable stepped timber lookout tower (deck at 4.2 m)
            Vector3 tw = c + new Vector3(4f, 0.28f, 2f);
            WorldKit.Place("Look_Tower", t, tw);
            AddSolid(t, "TowerDeck", tw + new Vector3(0f, 4.15f, 0f), new Vector3(5.6f, 0.35f, 5.6f));
            for (int step = 0; step < 14; step++)
            {
                Vector3 sp = tw + new Vector3(-2.8f - (14 - step) * 0.55f, (step + 1) / 14f * 4.1f - 0.15f, 0f);
                AddSolid(t, $"TowerStep_{step}", sp, new Vector3(0.62f, 0.26f, 2.1f));
            }

            WorldKit.Place("Prop_Campfire", t, c + new Vector3(-6.5f, 0.28f, -4.5f));
            for (int i = 0; i < 3; i++)
            {
                Vector3 tp = c + new Vector3(-7f + i * 5.2f, 0.28f, 6.5f);
                WorldKit.Place("Prop_PicnicTable", t, tp);
                AddSolid(t, $"PicnicTable_{i}", tp + new Vector3(0f, 0.42f, 0f), new Vector3(2.4f, 0.85f, 2.0f));
            }

            for (int i = 0; i < 18; i++)
            {
                float a = i * (Mathf.PI * 2f / 18f) + 0.15f;
                float r = 18f + (i % 3) * 6.5f;
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (p.x < 358f && p.z < 352f) continue; // keep ring road corner clear
                RealisticTreeUpgrader.Plant(i % 5 == 4 ? RealisticTreeUpgrader.Kind.Plane : RealisticTreeUpgrader.Kind.StonePine, t, p, 0.85f + (i % 3) * 0.17f);
            }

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
            detail.Box(c + new Vector3(0f, 0.14f, 0f), new Vector3(26f, 0.28f, 12f), StoneCream);
            for (int i = 0; i < 4; i++) WorldKit.Place("Service_TyreStack", root.transform, c + new Vector3(i % 2 == 0 ? -12.2f : 12.2f, 0.28f, i < 2 ? -5.2f : 5.2f));
            AddSolid(root.transform, "DriftIsland", c + new Vector3(0f, 0.14f, 0f), new Vector3(26f, 0.28f, 12f));

            // Checkered Start/Finish Gantry arch
            Vector3 g = c + new Vector3(18f, 0f, -19f);
            WorldKit.Place("Track_Gantry", root.transform, g);

            // 4 Sanayi Oto Tamir / Modifiye Workshop Hangars along the North side of the circuit
            Color32[] sheds = { new Color32(150, 166, 172, 255), new Color32(190, 182, 160, 255), new Color32(128, 148, 140, 255), new Color32(176, 152, 134, 255) };
            for (int w = 0; w < 4; w++)
            {
                Vector3 wp = c + new Vector3(-28f + w * 18.5f, 0f, 37f);
                WorldKit.Place("Ind_Workshop", root.transform, wp, 180f, WorldKit.Tint(sheds[w], w * 2));
            AddSolid(root.transform, $"SanayiWorkshop_{w}", wp + new Vector3(0f, 3.0f, 0f), new Vector3(15f, 6.0f, 10f));
            }

            CommitMesh(root.transform, "Sanayi_Details", detail, _detailPlainMat);

            // Interactive Drift / Speed Challenge Kiosk (un-culled)
            _driftStartTrigger = CreateKioskTrigger(
                transform, "Sanayi_DriftTimerKiosk",
                c + new Vector3(26.5f, 0.9f, -19f),
                "outer_sanayi_drift",
                "🏁 Sanayi Drift Pisti · 45 sn Mücadelesi (35–95 ₺)",
                "🏁 Industrial Drift Track · 45s Challenge (35–95 ₺)");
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
            const int wCols = 24, wRows = 16;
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
            if (_waterMat != null && _waterMat.HasProperty("_Basin"))
                _waterMat.SetVector("_Basin", new Vector4(wCenter.x, wCenter.z, 36f, 22f));
            GameObject waterGo = CommitMesh(root.transform, "PasakoyCove_Water", waterMesh, _waterMat);
            var wr = waterGo.GetComponent<MeshRenderer>();
            if (wr != null) wr.receiveShadows = false;
            var coveWaterZone = waterGo.AddComponent<WaterZone>();
            coveWaterZone.Configure(wCenter, new Vector3(72f, 3.0f, 44f), surfaceY: 0.07f, floorY: -1.90f);

            var stone = new SceneryMesh();
            stone.Box(c + new Vector3(-8f, 0.10f, 8.2f), new Vector3(75f, 0.28f, 1.4f), StoneCream);
            CommitMesh(root.transform, "Pasakoy_Stone", stone, _detailStoneMat);
            WorldKit.Place("Boardwalk_74x7", root.transform, c + new Vector3(-8f, 0f, 11f));
            WorldKit.Place("Pier_28x5", root.transform, c + new Vector3(4f, 0.02f, -6f), 90f);
            AddSolid(root.transform, "Boardwalk", c + new Vector3(-8f, 0.14f, 11f), new Vector3(74f, 0.28f, 7.5f));
            AddSolid(root.transform, "MarinaPier", c + new Vector3(4f, 0.16f, -6f),  new Vector3(5.2f, 0.28f, 28f));

            // Iconic Red-and-White Weathered-Plaster Lighthouse (Fener Kulesi) at East headland
            Vector3 lh = c + new Vector3(24f, 0f, -6f);
            WorldKit.Place("Land_Lighthouse", root.transform, lh);
            AddSolid(root.transform, "LighthouseBase", lh + new Vector3(0f, 4f, 0f), new Vector3(5.6f, 8f, 5.6f));

            // Rotating beacon bar atop the lighthouse
            GameObject beaconGo = new GameObject("LighthouseBeacon");
            beaconGo.transform.SetParent(root.transform, false);
            beaconGo.transform.position = lh + new Vector3(0f, 13.4f, 0f);
            var bm = new SceneryMesh();
            bm.Box(Vector3.zero, new Vector3(5.2f, 0.14f, 0.14f), GoldGlow);
            CommitMesh(beaconGo.transform, "BeaconBeam", bm, _detailPlainMat);
            _lighthouseBeacon = beaconGo.transform;

            // 3 Realistic Blender 5.3 Moored Sailboats in the cove (boardable & sailable inside Mercan Cove Marina!)
            Vector3[] boats = { c + new Vector3(-22f, 0.08f, -12f), c + new Vector3(-8f, 0.08f, -20f), c + new Vector3(-30f, 0.08f, -22f) };
            Color[] boatColors = { new Color(0.12f, 0.30f, 0.54f), new Color(0.62f, 0.16f, 0.14f), new Color(0.12f, 0.44f, 0.38f) };
            for (int b = 0; b < boats.Length; b++)
            {
                var sbGo = new GameObject($"Pasakoy_Sailboat_{b}");
                sbGo.transform.SetParent(root.transform, false);
                sbGo.transform.SetPositionAndRotation(boats[b], Quaternion.Euler(0f, b * 14f - 10f, 0f));
                OurWorld.Vehicle.VehicleRig.Marine(sbGo.transform, OurWorld.Vehicle.MarineStyle.Sailboat, boatColors[b % boatColors.Length]);
                NavalFleetManager.EnsureInstance()?.RegisterVessel(
                    sbGo.transform,
                    OurWorld.Vehicle.MarineStyle.Sailboat,
                    $"pasakoy_sailboat_{b}",
                    addHullCollider: true,
                    isTrafficShip: false,
                    isMarinaBasin: true,
                    nearestPierLandPos: c + new Vector3(4f, 0.36f, -10f),
                    nearestPierLandYaw: 0f,
                    harborTr: "Mercan Koyu Marinası",
                    harborEn: "Mercan Cove Marina");
            }

            for (int i = 0; i < 4; i++) WorldKit.Place("Prop_Parasol", root.transform, c + new Vector3(-24f + i * 8.5f, 0.30f, 11.2f), i * 50f, WorldKit.Accent(i * 2));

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

            WorldKit.Place("Plaza_54x48", root.transform, c + new Vector3(0f, -0.19f, 0f));

            Vector3 st = c + new Vector3(16f, 0.05f, 0f);
            WorldKit.Place("Fair_Stage", root.transform, st);
            AddSolid(root.transform, "FestivalStage", st + new Vector3(0f, 0.55f, 0f), new Vector3(12f, 1.1f, 18f));

            // 6 Colorful Linen-Canopy Wooden Festival Stalls
            for (int i = 0; i < 6; i++)
            {
                float x = -18f + (i % 3) * 11f;
                float z = (i < 3) ? 16f : -16f;
                Vector3 tp = c + new Vector3(x, 0.05f, z);
                WorldKit.Place("Fair_Stall", root.transform, tp, i < 3 ? 180f : 0f, WorldKit.Accent(i));
                AddSolid(root.transform, $"FairStall_{i}", tp + new Vector3(0f, 0.8f, 0f), new Vector3(4.2f, 1.6f, 2.4f));
            }

            // Iconic Spinning Ferris Wheel (Dönme Dolap) Landmark on the South-West edge!
            Vector3 fw = c + new Vector3(-16f, 0f, -2f);
            WorldKit.Place("Fair_WheelBase", root.transform, fw);

            GameObject wheelGo = new GameObject("FerrisWheel_Spinner");
            wheelGo.transform.SetParent(root.transform, false);
            wheelGo.transform.position = fw + new Vector3(0f, 13.5f, 0f);
            WorldKit.Place("Fair_WheelRing", wheelGo.transform, Vector3.zero);
            _ferrisWheelSpinner = wheelGo.transform;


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
        private InteractableTrigger CreateKioskTrigger(Transform parent, string name, Vector3 pos, string id, string promptTr, string promptEn)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(1.1f, 1.4f, 0.8f);
            string look = id.Contains("lookout") ? "Prop_Binocular" : id.Contains("prize_wheel") ? "Fair_PrizeWheel" : "Prop_Kiosk";
            WorldKit.Dress(go, look, pos.y - (id.Contains("lookout") ? 0.28f : 0.05f), WorldKit.Accent(id.Length));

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
                    ? "🏁 Sanayi Drift Challenge STARTED (45s)! Hop in a car and tear around the track for up to 95 ₺!"
                    : "🏁 Sanayi Drift Mücadelesi BAŞLADI (45 sn)! Arabana binip pistte hız & drift yap, 95 ₺'ye kadar kazan!");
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
            int reward = Mathf.Clamp(Mathf.RoundToInt(35f + _driftScore * 0.10f), 35, 95);
            SaveManager.Instance?.AddMoney(reward);
            NeighborhoodReputation.AddReputation(10, En ? "Sanayi Drift Circuit" : "Sanayi Drift Pisti");
            GameFeelAudio.PlayMilestoneFanfare();
            mode?.RaiseStatusMessage(En
                ? $"🏆 Sanayi Drift Challenge complete! Score {_driftScore:0} · Peak {_driftPeakKmh:0} km/h · +{reward} ₺!"
                : $"🏆 Sanayi Drift Mücadelesi tamamlandı! Puan {_driftScore:0} · Maks {_driftPeakKmh:0} km/s · +{reward} ₺!");
        }
    }
}
