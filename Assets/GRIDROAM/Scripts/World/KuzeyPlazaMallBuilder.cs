using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Builds "Hamidiye Atlas AVM" (Atlaspark Sultanbeyli inspired) — a grand, fully enterable 5-level shopping mall
    /// with 18 real walk-in glass-fronted stores, coffee houses, food court, CineAtlas movie theater, JoyPark arcade,
    /// Ennjoy rooftop terrace cafe, 4 walkable escalators, working 5-level panoramic glass elevator, and 28+ living NPCs!
    /// </summary>
    public sealed partial class KuzeyPlazaMallBuilder : MonoBehaviour
    {
        public static KuzeyPlazaMallBuilder Instance { get; private set; }

        public static readonly Vector3 MallCenter = new Vector3(-116f, 0f, -34f);
        public const float HalfW = 17f;     // 34 m wide (X: -133..-99)
        public const float HalfD = 16f;     // 32 m deep (Z: -50..-18)
        public const float AtriumHalf = 6f; // 12m x 12m open central atrium
        public const float FloorH = 4.6f;   // 4.6 m per level (0, 4.6, 9.2, 13.8, 18.4)

        private readonly List<Material> _mats = new List<Material>(48);
        private readonly List<Transform> _escalatorStrips = new List<Transform>(8);

        // Core architectural materials
        private Material _marbleFloor;
        private Material _terraceTile;
        private Material _facadeStone;
        private Material _darkFrame;
        private Material _storeWallLight;
        private Material _cinemaDarkWall;
        private Material _glassCurtain;
        private Material _glassRailing;
        private Material _asphaltMat;
        private Material _whiteLineMat;
        private Material _woodWarm;
        private Material _woodDark;
        private Material _tealAccent;
        private Material _goldAccent;
        private Material _coralRed;
        private Material _cinemaRed;
        private Material _screenGlow;
        private Material _neonTeal;
        private Material _neonAmber;
        private Material _alarmRedLed;
        private Material _ceilingGlow;
        private Material _waterMat;
        private Material _foliageMat;

        // Atlaspark-authentic brand accent materials
        private Material _brandGreen;   // StarBean Coffee / Pizza Lazza
        private Material _brandOrange;  // 5M Atlas Market / Cajun
        private Material _brandBlue;    // Atlas Waikiki / Mavi / D&M
        private Material _brandLilac;   // Gratis Beauty
        private Material _brandBrown;   // Kahve Diyarı
        private Material _brandRose;    // Karaca / English Living
        private Material _brandYellow;  // TeknoCell / Tavuk Diyarı

        private Transform _fountainSpinner;
        private GameObject _exteriorRootGo;
        private float _exteriorCullTimer;
        private MallElevatorController _elevator;
        private HamidiyeMallInteractionHandler _handler;
        private Vector3 _cinemaSeatWorldPos;
        private int _npcSerial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_HamidiyeAtlasAVM");
            go.AddComponent<KuzeyPlazaMallBuilder>();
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
            ClearConflictingLegacyBlocks();
            transform.position = MallCenter;
            BuildMaterials();

            _exteriorRootGo = new GameObject("AVM_ExteriorAndParking");
            Transform exteriorRoot = _exteriorRootGo.transform;
            exteriorRoot.SetParent(transform, false);

            GameObject interiorGo = new GameObject("AVM_InteriorFloorsAndShops");
            interiorGo.transform.SetParent(transform, false);
            Transform interiorRoot = interiorGo.transform;

            _handler = gameObject.AddComponent<HamidiyeMallInteractionHandler>();
            _handler.MallCenter = MallCenter;
            _handler.InteriorRoot = interiorGo;
            _handler.CinemaScreenMaterial = _screenGlow;

            BuildParkingAndEntryPlaza(exteriorRoot);
            BuildExpandedAndUndergroundParking(exteriorRoot, interiorRoot);
            BuildBuildingShellAndFloors(exteriorRoot, interiorRoot);
            BuildEscalatorsAndElevator(interiorRoot);

            BuildFloor0_GroundAtriumAndStores(interiorRoot);
            BuildFloor1_FashionTechAndHome(interiorRoot);
            BuildFloor2_AtlasparkFoodCourt(interiorRoot);
            BuildFloor3_CineAtlasAndJoyPark(interiorRoot);
            BuildFloor4_EnnjoyRooftopTerrace(interiorRoot);
            BuildAtriumArchitecturalDetails(interiorRoot);
            SpawnStrollingMallShoppers(interiorRoot);

            _handler.FountainSpinner = _fountainSpinner;
            _handler.EscalatorStepStrips = _escalatorStrips.ToArray();
            _handler.Elevator = _elevator;
            _handler.CinemaSeatWorldPos = _cinemaSeatWorldPos;

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RefreshInteractablesCache();
            }
            WorldPlacementValidator.AuditBuilt("ÇınarlıMall", transform);
            StartCoroutine(ClearTreesInsideMallParkingRoutine());
        }

        private void Update()
        {
            if (_exteriorRootGo == null) return;
            _exteriorCullTimer -= Time.unscaledDeltaTime;
            if (_exteriorCullTimer > 0f) return;
            _exteriorCullTimer = 0.65f;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            Vector3 p = mode.ActiveWorldPosition;
            float dx = p.x - MallCenter.x;
            float dz = p.z - MallCenter.z;
            bool isAnd = Application.platform == RuntimePlatform.Android;
            bool isLow = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;
            float cullR = isAnd ? (isLow ? 195f : 245f) : 360f;
            bool show = (dx * dx + dz * dz) <= (cullR * cullR);
            if (_exteriorRootGo.activeSelf != show) _exteriorRootGo.SetActive(show);
        }

        private System.Collections.IEnumerator ClearTreesInsideMallParkingRoutine()
        {
            ClearTreesInsideMallParking();
            yield return new WaitForSeconds(0.6f);
            ClearTreesInsideMallParking();
        }

        private void ClearTreesInsideMallParking()
        {
            // Remove any stray street trees, bushes, poles, OR legacy filler apartments/houses sitting inside
            // Atlas AVM's Rear Open Parking, West Perimeter Road, Front Parking, or East B1 Garage Drive Ramp!
            Transform[] all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || !t.gameObject.activeInHierarchy || t.IsChildOf(transform)) continue;
                if (ValetParkingJob.Instance != null && t.IsChildOf(ValetParkingJob.Instance.transform)) continue;

                Vector3 p = t.position;
                bool inRearLot  = p.x >= -141.5f && p.x <= -90.5f && p.z >= -18.5f && p.z <= -4.8f;
                bool inWestLane = p.x >= -145.0f && p.x <= -132.5f && p.z >= -50.5f && p.z <= -17.5f;
                bool inFrontLot = p.x >= -145.0f && p.x <= -87.0f && p.z >= -71.5f && p.z <= -50.5f;
                bool inEastRamp = p.x >= -100.5f && p.x <= -86.5f && p.z >= -58.0f && p.z <= -12.0f;
                if (!inRearLot && !inWestLane && !inFrontLot && !inEastRamp) continue;

                string n = t.name.ToLowerInvariant();
                if (n.Contains("valet")) continue;
                if (n.Contains("tree") || n.Contains("pine") || n.Contains("cypress") || n.Contains("plane") ||
                    n.Contains("blossom") || n.Contains("bush") || n.Contains("shrub") || n.Contains("lamp") || n.Contains("pole") ||
                    n.Contains("apt") || n.Contains("house") || n.Contains("block") || n.Contains("bldg") ||
                    n.Contains("building") || n.Contains("fence") || n.Contains("kiosk") || n.Contains("stall") ||
                    n.Contains("stand") || n.Contains("shelter") || n.Contains("stop") || n.Contains("shelf"))
                {
                    t.gameObject.SetActive(false);
                }
            }
        }

        private static void ClearConflictingLegacyBlocks()
        {
            // Legacy non-enterable street filler blocks that overlapped Atlas AVM's parking plaza, rear lot & B1 east ramp
            string[] overlapping =
            {
                "PetrolYolu_NorthBlock_1",
                "PetrolYolu_NorthBlock_2",
                "Eyyubi_EastApt_2",
                "Eyyubi_EastApt_3",
                "Eyyubi_EastApt_4",
                "SeyyidKutup_WestApt_1",
                "SeyyidKutup_WestApt_2",
                "SeyyidKutup_WestApt_3"
            };
            for (int i = 0; i < overlapping.Length; i++)
            {
                GameObject go = GameObject.Find(overlapping[i]);
                if (go != null) go.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _mats.Count; i++)
            {
                if (_mats[i] != null) Destroy(_mats[i]);
            }
            _mats.Clear();
            if (_atlasMesh != null) Destroy(_atlasMesh);
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // MATERIALS
        // =====================================================================
        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Sprites/Default");

            // Sophisticated Istanbul luxury AVM interior palette (warm travertine, brushed champagne brass,
            // walnut oak, textured velvet & muted architectural brand tones — zero flat Lego plastic!)
            _marbleFloor    = MakeMat(lit, "AVM_Marble",       new Color(0.89f, 0.87f, 0.82f), 0.78f, 0.06f);
            BindMallPbr(_marbleFloor, "hamidiye_concrete_slab_albedo", "hamidiye_concrete_slab_normal", new Vector2(10f, 10f), 0.22f);
            _terraceTile    = MakeMat(lit, "AVM_Terrace",      new Color(0.78f, 0.74f, 0.68f), 0.36f);
            BindMallPbr(_terraceTile, "hamidiye_kilitparke_red_albedo", "hamidiye_kilitparke_red_normal", new Vector2(8f, 8f), 0.55f);
            _facadeStone    = MakeMat(lit, "AVM_Stone",        new Color(0.84f, 0.81f, 0.75f), 0.28f);
            BindMallPbr(_facadeStone, "hamidiye_concrete_slab_albedo", "hamidiye_concrete_slab_normal", new Vector2(6f, 3f), 0.58f);
            _darkFrame      = MakeMat(lit, "AVM_DarkFrame",    new Color(0.13f, 0.14f, 0.16f), 0.62f, 0.58f);
            BindMallPbr(_darkFrame, null, "metal_brushed_normal", new Vector2(3f, 6f), 0.45f);
            _storeWallLight = MakeMat(lit, "AVM_StoreWall",    new Color(0.90f, 0.88f, 0.84f), 0.20f);
            BindMallPbr(_storeWallLight, "facade_plaster_weathered_albedo", "ph_plaster_normal", new Vector2(4f, 2f), 0.32f);
            _cinemaDarkWall = MakeMat(lit, "AVM_CinemaWall",   new Color(0.09f, 0.09f, 0.12f), 0.14f);
            BindMallPbr(_cinemaDarkWall, "fabric_linen_albedo", "fabric_linen_normal", new Vector2(6f, 3f), 0.55f);
            _asphaltMat     = MakeMat(lit, "AVM_Asphalt",      new Color(0.72f, 0.73f, 0.75f), 0.18f);
            BindMallPbr(_asphaltMat, "hamidiye_asphalt_albedo", "hamidiye_asphalt_normal", new Vector2(10f, 6f), 0.65f);
            _whiteLineMat   = MakeMat(lit, "AVM_Line",         new Color(0.92f, 0.92f, 0.90f), 0.25f);
            _woodWarm       = MakeMat(lit, "AVM_Wood",         new Color(0.70f, 0.54f, 0.38f), 0.36f);
            BindMallPbr(_woodWarm, "wood_oak_albedo", "wood_oak_normal", new Vector2(2f, 4f), 0.65f);
            _woodDark       = MakeMat(lit, "AVM_WoodDark",     new Color(0.36f, 0.26f, 0.18f), 0.38f);
            BindMallPbr(_woodDark, "wood_oak_albedo", "wood_oak_normal", new Vector2(2f, 4f), 0.70f);
            _tealAccent     = MakeMat(lit, "AVM_Teal",         new Color(0.14f, 0.44f, 0.46f), 0.52f, 0.28f);
            BindMallPbr(_tealAccent, null, "metal_brushed_normal", new Vector2(3f, 3f), 0.40f);
            _goldAccent     = MakeMat(lit, "AVM_Gold",         new Color(0.80f, 0.66f, 0.36f), 0.76f, 0.72f);
            BindMallPbr(_goldAccent, null, "metal_brushed_normal", new Vector2(4f, 4f), 0.35f);
            _coralRed       = MakeMat(lit, "AVM_Coral",        new Color(0.62f, 0.22f, 0.19f), 0.32f, 0.12f);
            BindMallPbr(_coralRed, "facade_plaster_weathered_albedo", "ph_plaster_normal", new Vector2(3f, 2f), 0.35f);
            _cinemaRed      = MakeMat(lit, "AVM_CinemaRed",    new Color(0.48f, 0.10f, 0.13f), 0.14f);
            BindMallPbr(_cinemaRed, "fabric_linen_albedo", "fabric_linen_normal", new Vector2(4f, 4f), 0.65f);
            _foliageMat     = MakeMat(lit, "AVM_Foliage",      new Color(0.24f, 0.42f, 0.24f), 0.18f);
            BindMallPbr(_foliageMat, "foliage_plane_albedo", "foliage_plane_normal", new Vector2(2f, 2f), 0.65f);
            _waterMat       = MakeMat(lit, "AVM_Water",        new Color(0.12f, 0.40f, 0.48f), 0.94f, 0.16f);

            // Refined muted architectural brand materials with brushed-metal / plaster normals
            _brandGreen  = MakeMat(lit, "AVM_BrandGreen",  new Color(0.10f, 0.32f, 0.22f), 0.40f, 0.16f);
            _brandOrange = MakeMat(lit, "AVM_BrandOrange", new Color(0.72f, 0.36f, 0.16f), 0.38f, 0.14f);
            _brandBlue   = MakeMat(lit, "AVM_BrandBlue",   new Color(0.14f, 0.28f, 0.48f), 0.42f, 0.20f);
            _brandLilac  = MakeMat(lit, "AVM_BrandLilac",  new Color(0.44f, 0.24f, 0.46f), 0.38f, 0.14f);
            _brandBrown  = MakeMat(lit, "AVM_BrandBrown",  new Color(0.32f, 0.20f, 0.14f), 0.36f, 0.10f);
            _brandRose   = MakeMat(lit, "AVM_BrandRose",   new Color(0.68f, 0.48f, 0.46f), 0.34f, 0.12f);
            _brandYellow = MakeMat(lit, "AVM_BrandYellow", new Color(0.76f, 0.60f, 0.20f), 0.44f, 0.24f);
            BindMallPbr(_brandGreen,  null, "metal_brushed_normal", new Vector2(3f, 2f), 0.35f);
            BindMallPbr(_brandOrange, null, "metal_brushed_normal", new Vector2(3f, 2f), 0.35f);
            BindMallPbr(_brandBlue,   null, "metal_brushed_normal", new Vector2(3f, 2f), 0.35f);
            BindMallPbr(_brandLilac,  null, "metal_brushed_normal", new Vector2(3f, 2f), 0.35f);
            BindMallPbr(_brandBrown,  "wood_oak_albedo", "wood_oak_normal", new Vector2(2f, 2f), 0.55f);
            BindMallPbr(_brandRose,   "facade_plaster_weathered_albedo", "ph_plaster_normal", new Vector2(2f, 2f), 0.35f);
            BindMallPbr(_brandYellow, null, "metal_brushed_normal", new Vector2(3f, 2f), 0.35f);

            // Reflective architectural tinted glass so the mall exterior & railings look crisp & modern
            _glassCurtain = MakeTransparentGlass(lit, "AVM_GlassCurtain", new Color(0.14f, 0.26f, 0.34f, 0.58f));
            if (_glassCurtain != null && _glassCurtain.HasProperty("_Metallic")) _glassCurtain.SetFloat("_Metallic", 0.32f);
            _glassRailing = MakeTransparentGlass(lit, "AVM_GlassRail",    new Color(0.46f, 0.68f, 0.76f, 0.30f));

            _neonTeal    = MakeEmissive(lit, "AVM_NeonTeal",    new Color(0.18f, 0.74f, 0.70f), 1.25f);
            _neonAmber   = MakeEmissive(lit, "AVM_NeonAmber",   new Color(0.96f, 0.78f, 0.38f), 1.35f);
            _alarmRedLed = MakeEmissive(lit, "AVM_AlarmRedLed", new Color(0.95f, 0.16f, 0.18f), 2.10f);
            _ceilingGlow = MakeEmissive(lit, "AVM_CeilingGlow", new Color(1.00f, 0.94f, 0.84f), 1.15f);
            _screenGlow  = MakeEmissive(lit, "AVM_CinemaScr",   new Color(0.38f, 0.64f, 0.96f), 1.40f);
        }

        private static void BindMallPbr(Material m, string albedoName, string normalName, Vector2 tiling, float bumpScale = 0.6f)
        {
            if (m == null) return;
            if (!string.IsNullOrEmpty(albedoName))
            {
                Texture2D alb = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + albedoName);
                if (alb != null)
                {
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", alb); m.SetTextureScale("_BaseMap", tiling); }
                    if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", alb); m.SetTextureScale("_MainTex", tiling); }
                }
            }
            if (!string.IsNullOrEmpty(normalName) && m.HasProperty("_BumpMap"))
            {
                Texture2D nrm = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalName);
                if (nrm != null)
                {
                    m.SetTexture("_BumpMap", nrm);
                    m.SetTextureScale("_BumpMap", tiling);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
        }

        // =====================================================================
        // 1. FRONT PARKING PLAZA & ENTRANCE CANOPY (Petrol Yolu Cephesi)
        // =====================================================================
        private void BuildParkingAndEntryPlaza(Transform ext)
        {
            // Expanded Front Parking Asphalt (56m wide so both sides have extra parking bays & west perimeter drive!)
            Box("ParkingAsphalt", ext, new Vector3(0f, 0.025f, -26.5f), new Vector3(56f, 0.05f, 21f), _asphaltMat, col: true, shadows: false);
            Box("DrivewayApron", ext, new Vector3(0f, 0.022f, -38.5f), new Vector3(16f, 0.044f, 5f), _asphaltMat, col: false, shadows: false);
            // South-East bridge deck set back to z = -14.4 (leaves generous 4.5m headroom above the ramp descent!)
            Box("EastWalkwayApron", ext, new Vector3(21.5f, 0.03f, -14.4f), new Vector3(9.6f, 0.14f, 4.4f), _terraceTile, col: true, shadows: false);

            BuildAtlasExterior(ext);

            Box("RoofSignBoard_N", ext, new Vector3(0f, 20.6f, 16.15f), new Vector3(17.5f, 2.6f, 0.4f), _darkFrame, col: false);
            CreateSignText("ATLAS AVM · 5 KAT", ext, new Vector3(0f, 20.6f, 16.42f), Quaternion.Euler(0f, 180f, 0f), 0.175f, new Color(1f, 0.88f, 0.44f));

        }

        // =====================================================================
        // 2. 5-LEVEL ARCHITECTURAL SHELL, GLASS CURTAIN WALLS & FLOOR SLABS
        // =====================================================================
        private void BuildBuildingShellAndFloors(Transform ext, Transform interior)
        {
            Box("Slab_Floor0", ext, new Vector3(0f, 0.02f, 0f), new Vector3(HalfW * 2f, 0.12f, HalfD * 2f), _marbleFloor, col: true, shadows: false);

            for (int f = 1; f <= 4; f++)
            {
                float yTop = f * FloorH;
                float slabY = yTop - 0.14f;
                Material mat = (f == 4) ? _terraceTile : _marbleFloor;

                Box($"Slab_F{f}_S", ext, new Vector3(0f, slabY, -11f), new Vector3(34f, 0.28f, 10f), mat, col: true, shadows: false);
                Box($"Slab_F{f}_N", ext, new Vector3(0f, slabY,  11f), new Vector3(34f, 0.28f, 10f), mat, col: true, shadows: false);
                Box($"Slab_F{f}_W", ext, new Vector3(-11.5f, slabY, 0f), new Vector3(11f, 0.28f, 12f), mat, col: true, shadows: false);
                Box($"Slab_F{f}_E", ext, new Vector3( 11.5f, slabY, 0f), new Vector3(11f, 0.28f, 12f), mat, col: true, shadows: false);

                Box($"Fascia_F{f}_S", ext, new Vector3(0f, yTop - 0.18f, -HalfD - 0.12f), new Vector3(34.5f, 0.58f, 0.26f), _facadeStone, col: false, shadows: false);
                Box($"Fascia_F{f}_N", ext, new Vector3(0f, yTop - 0.18f,  HalfD + 0.12f), new Vector3(34.5f, 0.58f, 0.26f), _facadeStone, col: false, shadows: false);
                Box($"Fascia_F{f}_W", ext, new Vector3(-HalfW - 0.12f, yTop - 0.18f, 0f), new Vector3(0.26f, 0.58f, 32.5f), _facadeStone, col: false, shadows: false);
                Box($"Fascia_F{f}_E", ext, new Vector3( HalfW + 0.12f, yTop - 0.18f, 0f), new Vector3(0.26f, 0.58f, 32.5f), _facadeStone, col: false, shadows: false);

                // Bright mall promenade ceiling strip lights under Floors 1..4
                float ceilLightY = yTop - 0.30f;
                Box($"PromLight_F{f}_W", interior, new Vector3(-8.0f, ceilLightY, 0f), new Vector3(0.45f, 0.06f, 16f), _ceilingGlow, col: false, shadows: false);
                Box($"PromLight_F{f}_E", interior, new Vector3( 8.0f, ceilLightY, 0f), new Vector3(0.45f, 0.06f, 16f), _ceilingGlow, col: false, shadows: false);
                Box($"PromLight_F{f}_N", interior, new Vector3(0f, ceilLightY,  8.0f), new Vector3(16f, 0.06f, 0.45f), _ceilingGlow, col: false, shadows: false);
                Box($"PromLight_F{f}_S", interior, new Vector3(0f, ceilLightY, -8.0f), new Vector3(16f, 0.06f, 0.45f), _ceilingGlow, col: false, shadows: false);

                BuildAtriumRailingsForFloor(interior, f, yTop);
            }

            float enclosedH = 4 * FloorH;
            float wallCenterY = enclosedH * 0.5f;

            foreach (float sx in new[] { -HalfW, HalfW })
            {
                foreach (float sz in new[] { -HalfD, HalfD })
                {
                    Box($"CornerTower_{sx}_{sz}", ext, new Vector3(sx, wallCenterY, sz), new Vector3(2.2f, enclosedH + 1.2f, 2.2f), _facadeStone, col: true);
                }
            }

            Box("Wall_North_Glass", ext, new Vector3(0f, wallCenterY, HalfD), new Vector3(32f, enclosedH, 0.35f), _glassCurtain, col: true, shadows: false);
            Box("Wall_West_Glass",  ext, new Vector3(-HalfW, wallCenterY, 0f), new Vector3(0.35f, enclosedH, 30f), _glassCurtain, col: true, shadows: false);

            Box("Wall_South_Left",        ext, new Vector3(-10.2f, wallCenterY, -HalfD), new Vector3(13.6f, enclosedH, 0.35f), _glassCurtain, col: true, shadows: false);
            Box("Wall_South_Right",       ext, new Vector3( 10.2f, wallCenterY, -HalfD), new Vector3(13.6f, enclosedH, 0.35f), _glassCurtain, col: true, shadows: false);
            Box("Wall_South_UpperCenter", ext, new Vector3(0f, (FloorH + enclosedH) * 0.5f, -HalfD), new Vector3(6.8f, enclosedH - FloorH, 0.35f), _glassCurtain, col: true, shadows: false);

            Box("Wall_East_South",       ext, new Vector3(HalfW, wallCenterY, -9.3f), new Vector3(0.35f, enclosedH, 13.4f), _glassCurtain, col: true, shadows: false);
            Box("Wall_East_North",       ext, new Vector3(HalfW, wallCenterY,  9.3f), new Vector3(0.35f, enclosedH, 13.4f), _glassCurtain, col: true, shadows: false);
            Box("Wall_East_UpperCenter", ext, new Vector3(HalfW, (FloorH + enclosedH) * 0.5f, 0f), new Vector3(0.35f, enclosedH - FloorH, 5.2f), _glassCurtain, col: true, shadows: false);

            // Architectural vertical mullions on ALL 4 facades (North, South, East, West)
            for (float mx = -12f; mx <= 12f; mx += 4f)
            {
                if (Mathf.Abs(mx) < 3.5f) continue;
                Box($"Mullion_N_{mx}", ext, new Vector3(mx, wallCenterY,  HalfD + 0.18f), new Vector3(0.30f, enclosedH, 0.34f), _darkFrame, col: false, shadows: false);
            }
            for (float mz = -12f; mz <= 12f; mz += 4f)
            {
                if (Mathf.Abs(mz) < 3.0f) continue;
                Box($"Mullion_W_{mz}", ext, new Vector3(-HalfW - 0.18f, wallCenterY, mz), new Vector3(0.34f, enclosedH, 0.30f), _darkFrame, col: false, shadows: false);
                Box($"Mullion_E_{mz}", ext, new Vector3( HalfW + 0.18f, wallCenterY, mz), new Vector3(0.34f, enclosedH, 0.30f), _darkFrame, col: false, shadows: false);
            }

            // Modern Turkish AVM architectural stone spandrel bands + warm oak vertical louver fins
            // Eliminates the "hollow concrete box" look from Selman Sokağı & Petrol Yolu even when interior is culled!
            for (int f = 1; f <= 3; f++)
            {
                float spandrelY = f * FloorH - 0.25f;
                Box($"SpandrelBand_N_{f}", ext, new Vector3(0f, spandrelY,  HalfD + 0.14f), new Vector3(34.4f, 0.85f, 0.24f), _darkFrame, col: false, shadows: false);
                Box($"SpandrelBand_W_{f}", ext, new Vector3(-HalfW - 0.14f, spandrelY, 0f), new Vector3(0.24f, 0.85f, 32.4f), _darkFrame, col: false, shadows: false);
                Box($"SpandrelBand_E_{f}", ext, new Vector3( HalfW + 0.14f, spandrelY, 0f), new Vector3(0.24f, 0.85f, 32.4f), _darkFrame, col: false, shadows: false);
            }

            // Warm architectural oak louver panels framing South & East showcase wings
            for (int i = 0; i < 4; i++)
            {
                float lz = -13.6f + i * 0.65f;
                Box($"OakLouver_ES_{i}", ext, new Vector3(HalfW + 0.26f, wallCenterY, lz), new Vector3(0.42f, enclosedH - 0.6f, 0.18f), _woodWarm, col: false, shadows: false);
                Box($"OakLouver_EN_{i}", ext, new Vector3(HalfW + 0.26f, wallCenterY, -lz), new Vector3(0.42f, enclosedH - 0.6f, 0.18f), _woodWarm, col: false, shadows: false);
            }

            // Warm backlit ground-floor exterior storefront showcase vitrines (visible from outside even when interior is culled)
            Box("ExtVitrine_E_S", ext, new Vector3(HalfW - 0.22f, 2.0f, -9.2f), new Vector3(0.12f, 3.3f, 8.2f), _ceilingGlow, col: false, shadows: false);
            Box("ExtVitrine_E_N", ext, new Vector3(HalfW - 0.22f, 2.0f,  9.2f), new Vector3(0.12f, 3.3f, 8.2f), _ceilingGlow, col: false, shadows: false);

            // Real botanical Istanbul Plane & Cypress trees flanking the AVM entrance plaza
            Vector3[] mallTrees =
            {
                new Vector3(-14.5f, 0f, -19.8f),
                new Vector3( 14.5f, 0f, -19.8f),
                new Vector3( 27.5f, 0f, -14.5f),
                new Vector3( 27.5f, 0f,  14.5f)
            };
            for (int t = 0; t < mallTrees.Length; t++)
            {
                string model = (t % 2 == 0) ? "OW_PlaneTree" : "OW_CypressTree";
                GameObject tr = OurWorldModelLibrary.InstantiateModel(model, ext, mallTrees[t], Quaternion.Euler(0f, t * 85f, 0f));
                if (tr != null) tr.transform.localScale = Vector3.one * 0.88f;
            }

            float roofY = 4 * FloorH;
            Box("RoofRail_S", ext, new Vector3(0f, roofY + 0.62f, -HalfD + 0.15f), new Vector3(33.4f, 1.24f, 0.18f), _glassRailing, col: true, shadows: false);
            Box("RoofRail_N", ext, new Vector3(0f, roofY + 0.62f,  HalfD - 0.15f), new Vector3(33.4f, 1.24f, 0.18f), _glassRailing, col: true, shadows: false);
            Box("RoofRail_W", ext, new Vector3(-HalfW + 0.15f, roofY + 0.62f, 0f), new Vector3(0.18f, 1.24f, 31.4f), _glassRailing, col: true, shadows: false);
            Box("RoofRail_E", ext, new Vector3( HalfW - 0.15f, roofY + 0.62f, 0f), new Vector3(0.18f, 1.24f, 31.4f), _glassRailing, col: true, shadows: false);

            float skyY = roofY + 4.4f;
            foreach (float sx in new[] { -6.1f, 6.1f })
            {
                foreach (float sz in new[] { -6.1f, 6.1f })
                {
                    Box($"SkylightPost_{sx}_{sz}", ext, new Vector3(sx, roofY + 2.2f, sz), new Vector3(0.38f, 4.4f, 0.38f), _darkFrame, col: true, shadows: false);
                }
            }
            Box("SkylightGlassTop", ext, new Vector3(0f, skyY, 0f), new Vector3(13.2f, 0.18f, 13.2f), _glassCurtain, col: false, shadows: false);
            Box("SkylightRimS", ext, new Vector3(0f, skyY, -6.5f), new Vector3(13.4f, 0.36f, 0.32f), _darkFrame, col: false, shadows: false);
            Box("SkylightRimN", ext, new Vector3(0f, skyY,  6.5f), new Vector3(13.4f, 0.36f, 0.32f), _darkFrame, col: false, shadows: false);
            Box("SkylightRimW", ext, new Vector3(-6.5f, skyY, 0f), new Vector3(0.32f, 0.36f, 13.4f), _darkFrame, col: false, shadows: false);
            Box("SkylightRimE", ext, new Vector3( 6.5f, skyY, 0f), new Vector3(0.32f, 0.36f, 13.4f), _darkFrame, col: false, shadows: false);
        }

        private void BuildAtriumRailingsForFloor(Transform parent, int floor, float yTop)
        {
            float ry = yTop + 0.58f;
            float rh = 1.16f;

            Box($"Rail_F{floor}_W", parent, new Vector3(-AtriumHalf, ry, 0f), new Vector3(0.14f, rh, 12.1f), _glassRailing, col: true, shadows: false);
            Box($"Rail_F{floor}_E", parent, new Vector3( AtriumHalf, ry, 0f), new Vector3(0.14f, rh, 12.1f), _glassRailing, col: true, shadows: false);

            bool northEscalatorsOpen = (floor == 1 || floor == 3);
            if (northEscalatorsOpen)
            {
                Box($"Rail_F{floor}_NL", parent, new Vector3(-2.4f, ry, AtriumHalf), new Vector3(1.8f, rh, 0.14f), _glassRailing, col: true, shadows: false);
                Box($"Rail_F{floor}_NR", parent, new Vector3( 2.4f, ry, AtriumHalf), new Vector3(1.8f, rh, 0.14f), _glassRailing, col: true, shadows: false);
            }
            else
            {
                Box($"Rail_F{floor}_NL", parent, new Vector3(-3.7f, ry, AtriumHalf), new Vector3(4.6f, rh, 0.14f), _glassRailing, col: true, shadows: false);
                Box($"Rail_F{floor}_NR", parent, new Vector3( 3.7f, ry, AtriumHalf), new Vector3(4.6f, rh, 0.14f), _glassRailing, col: true, shadows: false);
            }

            // Safety glass elevator landing doors on upper floors (1..4) so players can never fall down the 5-story shaft!
            Box($"ElevShaftDoor_F{floor}", parent, new Vector3(0f, yTop + 1.15f, AtriumHalf - 0.04f), new Vector3(2.84f, 2.30f, 0.12f), _glassRailing, col: true, shadows: false);
            Box($"ElevShaftFrameL_F{floor}", parent, new Vector3(-1.40f, yTop + 1.15f, AtriumHalf - 0.04f), new Vector3(0.10f, 2.34f, 0.16f), _darkFrame, col: false, shadows: false);
            Box($"ElevShaftFrameR_F{floor}", parent, new Vector3( 1.40f, yTop + 1.15f, AtriumHalf - 0.04f), new Vector3(0.10f, 2.34f, 0.16f), _darkFrame, col: false, shadows: false);

            if (floor == 2)
            {
                Box($"Rail_F{floor}_SC", parent, new Vector3(0f, ry, -AtriumHalf), new Vector3(6.8f, rh, 0.14f), _glassRailing, col: true, shadows: false);
            }
            else if (floor == 4)
            {
                Box($"Rail_F{floor}_SL", parent, new Vector3(-1.3f, ry, -AtriumHalf), new Vector3(9.4f, rh, 0.14f), _glassRailing, col: true, shadows: false);
            }
            else
            {
                Box($"Rail_F{floor}_S", parent, new Vector3(0f, ry, -AtriumHalf), new Vector3(12.1f, rh, 0.14f), _glassRailing, col: true, shadows: false);
            }
        }

        // =====================================================================
        // 3. ESCALATORS + PANORAMIC GLASS ELEVATOR
        // =====================================================================
        private void BuildEscalatorsAndElevator(Transform interior)
        {
            BuildSingleEscalator(interior, "Escalator_0_to_1", x: -4.6f, yStart: 0f * FloorH, yEnd: 1f * FloorH, zStart: -6.1f, zEnd:  6.1f);
            BuildSingleEscalator(interior, "Escalator_1_to_2", x:  4.6f, yStart: 1f * FloorH, yEnd: 2f * FloorH, zStart:  6.1f, zEnd: -6.1f);
            BuildSingleEscalator(interior, "Escalator_2_to_3", x: -4.6f, yStart: 2f * FloorH, yEnd: 3f * FloorH, zStart: -6.1f, zEnd:  6.1f);
            BuildSingleEscalator(interior, "Escalator_3_to_4", x:  4.6f, yStart: 3f * FloorH, yEnd: 4f * FloorH, zStart:  6.1f, zEnd: -6.1f);

            Transform elevRoot = new GameObject("Panoramic_Elevator").transform;
            elevRoot.SetParent(interior, false);
            elevRoot.localPosition = new Vector3(0f, 0f, 4.65f);

            foreach (float gx in new[] { -1.32f, 1.32f })
            {
                foreach (float gz in new[] { -1.22f, 1.22f })
                {
                    Box($"ShaftRail_{gx}_{gz}", elevRoot, new Vector3(gx, 8.8f, gz), new Vector3(0.14f, 26.8f, 0.14f), _darkFrame, col: false, shadows: false);
                }
            }

            Transform cabin = new GameObject("ElevatorCabin").transform;
            cabin.SetParent(elevRoot, false);
            cabin.localPosition = Vector3.zero;
            Box("CabinFloor",       cabin, new Vector3(0f, 0.08f, 0f), new Vector3(2.48f, 0.16f, 2.30f), _marbleFloor, col: true, shadows: false);
            Box("CabinFloorRim",    cabin, new Vector3(0f, 0.09f, 0f), new Vector3(2.54f, 0.14f, 2.36f), _goldAccent, col: false, shadows: false);
            Box("CabinRoof",        cabin, new Vector3(0f, 2.72f, 0f), new Vector3(2.48f, 0.16f, 2.30f), _darkFrame, col: false, shadows: false);
            Box("CabinGlow",        cabin, new Vector3(0f, 2.60f, 0f), new Vector3(2.0f, 0.06f, 1.8f), _ceilingGlow, col: false, shadows: false);
            Box("CabinGlassS",      cabin, new Vector3(0f, 1.40f, -1.12f), new Vector3(2.42f, 2.48f, 0.08f), _glassRailing, col: false, shadows: false);
            Box("CabinGlassW",      cabin, new Vector3(-1.20f, 1.40f, 0f), new Vector3(0.08f, 2.48f, 2.24f), _glassRailing, col: false, shadows: false);
            Box("CabinGlassE",      cabin, new Vector3( 1.20f, 1.40f, 0f), new Vector3(0.08f, 2.48f, 2.24f), _glassRailing, col: false, shadows: false);
            // Luxury brushed-brass interior handrails & illuminated floor button console inside cabin
            Box("CabinRailS",       cabin, new Vector3(0f, 0.96f, -1.04f), new Vector3(2.24f, 0.06f, 0.06f), _goldAccent, col: false, shadows: false);
            Box("CabinRailW",       cabin, new Vector3(-1.12f, 0.96f, 0f), new Vector3(0.06f, 0.06f, 2.04f), _goldAccent, col: false, shadows: false);
            Box("CabinRailE",       cabin, new Vector3( 1.12f, 0.96f, 0f), new Vector3(0.06f, 0.06f, 2.04f), _goldAccent, col: false, shadows: false);
            Box("CabinConsole",     cabin, new Vector3(1.13f, 1.28f, 0.72f), new Vector3(0.07f, 0.72f, 0.28f), _darkFrame, col: false, shadows: false);
            Box("CabinConsoleLed",  cabin, new Vector3(1.09f, 1.42f, 0.72f), new Vector3(0.03f, 0.16f, 0.20f), _neonTeal, col: false, shadows: false);

            _elevator = elevRoot.gameObject.AddComponent<MallElevatorController>();
            _elevator.CabinTransform = cabin;
            _elevator.FloorHeights = new[] { 0f, FloorH, 2f * FloorH, 3f * FloorH, 4f * FloorH };
            _elevator.LandingOffsetLocal = new Vector3(0f, 0.08f, 2.55f);

            for (int f = -1; f <= 4; f++)
            {
                float fy = f * FloorH;
                string fTag = f < 0 ? "B1" : f.ToString();
                GameObject panel = Box($"ElevCallPanel_F{fTag}", interior, new Vector3(1.85f, fy + 1.25f, 6.25f), new Vector3(0.36f, 0.62f, 0.16f), _darkFrame, col: false, shadows: false);
                Box($"ElevCallBtnGlow_F{fTag}", panel.transform, new Vector3(0f, 0.05f, 0.09f), new Vector3(0.18f, 0.24f, 0.04f), _neonTeal, col: false, shadows: false);

                InteractableTrigger trig = panel.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.InspectObject, $"mall_elevator_{f}", "ui.btn.interact", 3.0f);
                trig.SetCustomPrompt(
                    f < 0 ? "Panoramik Asansör (B1 Otopark — AVM'ye Çık)" : $"Panoramik Asansör (Kat {f} — Kat Seç)",
                    f < 0 ? "Panoramic Elevator (B1 Garage — Go to Mall)" : $"Panoramic Elevator (Floor {f} — Select Level)");
            }
        }

        private void BuildSingleEscalator(Transform parent, string name, float x, float yStart, float yEnd, float zStart, float zEnd)
        {
            Vector3 p0 = new Vector3(x, yStart, zStart);
            Vector3 p1 = new Vector3(x, yEnd, zEnd);
            Vector3 delta = p1 - p0;
            float len = delta.magnitude;
            Vector3 mid = (p0 + p1) * 0.5f;
            Quaternion rot = Quaternion.LookRotation(delta.normalized, Vector3.up);

            Transform esc = new GameObject(name).transform;
            esc.SetParent(parent, false);
            esc.localPosition = mid;
            esc.localRotation = rot;

            Box("RampDeck", esc, new Vector3(0f, -0.14f, 0f), new Vector3(2.15f, 0.28f, len + 0.55f), _darkFrame, col: true, shadows: false);
            GameObject strip = Box("MovingStrip", esc, new Vector3(0f, 0.02f, 0f), new Vector3(1.55f, 0.04f, len - 0.6f), _neonTeal, col: false, shadows: false);
            _escalatorStrips.Add(strip.transform);

            foreach (float side in new[] { -1.04f, 1.04f })
            {
                Box($"GlassSide_{side}", esc, new Vector3(side, 0.54f, 0f), new Vector3(0.08f, 1.05f, len), _glassRailing, col: true, shadows: false);
                Box($"Handrail_{side}",  esc, new Vector3(side, 1.08f, 0f), new Vector3(0.14f, 0.08f, len + 0.25f), _darkFrame, col: false, shadows: false);
            }

            GameObject zoneGo = new GameObject("EscalatorTrigger");
            zoneGo.transform.SetParent(esc, false);
            zoneGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            BoxCollider bc = zoneGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(1.9f, 1.8f, len - 0.3f);
            MallEscalatorZone zone = zoneGo.AddComponent<MallEscalatorZone>();
            zone.UpDirection = delta.normalized;
            zone.AssistSpeed = 1.65f;
        }

        // =====================================================================
        // SHARED WALK-IN GLASS STOREFRONT ARCHITECTURAL BUILDER
        // =====================================================================
        /// <summary>
        /// Builds a real walk-in glass-fronted retail room inside the mall:
        /// - Local +Z faces the mall corridor (wide 3.4m open entrance doorway + flanking glass display windows!)
        /// - Side partition walls, illuminated brand fascia header, warm interior ceiling light,
        ///   interior floor mat, checkout counter with register & monitor, interactive shop trigger, and staff NPC!
        /// </summary>
        private Transform BuildWalkInStore(
            Transform parent,
            string storeObjName,
            Vector3 localPos,
            float facingYaw,
            float width,
            float depth,
            Material brandMat,
            Material interiorFloorMat,
            string signText,
            string interactId,
            string promptTr,
            string promptEn,
            string staffName,
            Color staffUniform,
            string[] staffLines,
            bool darkInterior = false,
            bool counterAtBack = true,
            bool isPhysicalCheckoutStore = false,
            bool disableCounterTrigger = false)
        {
            Transform store = new GameObject(storeObjName).transform;
            store.SetParent(parent, false);
            store.localPosition = localPos;
            store.localRotation = Quaternion.Euler(0f, facingYaw, 0f);

            float hw = width * 0.5f;
            float hd = depth * 0.5f;
            const float h = 4.25f;
            float doorHalf = Mathf.Min(1.75f, hw - 0.85f);
            Material wallMat = darkInterior ? _cinemaDarkWall : _storeWallLight;

            // Interior flooring inlay (slightly raised 0.03m over marble slab)
            Box("FloorInlay", store, new Vector3(0f, 0.03f, 0f), new Vector3(width - 0.12f, 0.04f, depth - 0.12f), interiorFloorMat, col: false, shadows: false);

            // Side partition walls (solid so each shop is its own real room!)
            Box("SideWall_L", store, new Vector3(-hw, h * 0.5f, 0f), new Vector3(0.16f, h, depth), wallMat, col: true, shadows: false);
            Box("SideWall_R", store, new Vector3( hw, h * 0.5f, 0f), new Vector3(0.16f, h, depth), wallMat, col: true, shadows: false);

            // Glass storefront windows on left & right of wide open doorway (local +Z edge)
            float winW = hw - doorHalf;
            if (winW > 0.35f)
            {
                float winCx = doorHalf + winW * 0.5f;
                Box("FrontGlass_L", store, new Vector3(-winCx, 1.55f, hd), new Vector3(winW, 3.1f, 0.10f), _glassRailing, col: true, shadows: false);
                Box("FrontGlass_R", store, new Vector3( winCx, 1.55f, hd), new Vector3(winW, 3.1f, 0.10f), _glassRailing, col: true, shadows: false);
                Box("FrontBase_L",  store, new Vector3(-winCx, 0.14f, hd), new Vector3(winW, 0.28f, 0.16f), _darkFrame, col: false, shadows: false);
                Box("FrontBase_R",  store, new Vector3( winCx, 0.14f, hd), new Vector3(winW, 0.28f, 0.16f), _darkFrame, col: false, shadows: false);
            }

            // Illuminated Brand Fascia Sign above storefront (+Z facing corridor!)
            Box("StoreFascia",   store, new Vector3(0f, 3.68f, hd + 0.08f), new Vector3(width + 0.1f, 1.05f, 0.24f), brandMat, col: false, shadows: false);
            Box("StoreTrimLine", store, new Vector3(0f, 3.14f, hd + 0.14f), new Vector3(width + 0.1f, 0.09f, 0.10f), _neonAmber, col: false, shadows: false);
            CreateSignText(signText, store, new Vector3(0f, 3.68f, hd + 0.24f), Quaternion.Euler(0f, 180f, 0f), width >= 9f ? 0.072f : 0.058f, Color.white);

            // Warm interior ceiling LED panel
            Box("InteriorLight", store, new Vector3(0f, h - 0.12f, 0f), new Vector3(width * 0.62f, 0.06f, 0.55f), darkInterior ? _neonAmber : _ceilingGlow, col: false, shadows: false);

            // Physical EAS Anti-Theft Security Pedestal Gate across retail store doorways!
            if (isPhysicalCheckoutStore)
            {
                StoreSecurityGate.BuildPhysicalGate(
                    store,
                    signText,
                    new Vector3(0f, 0.04f, hd - 0.06f),
                    doorHalf * 2f,
                    new Vector3(0f, 0.08f, hd - 1.75f),
                    _darkFrame,
                    _glassRailing,
                    _neonTeal,
                    _alarmRedLed);
            }

            // Checkout / Service Counter + POS Register Monitor + Interactive Trigger
            if (!string.IsNullOrEmpty(interactId))
            {
                float counterZ = counterAtBack ? (-hd + 1.55f) : (hd - 1.35f);
                float counterW = Mathf.Clamp(width * 0.44f, 2.4f, 4.4f);
                GameObject counter = Box("ServiceCounter", store, new Vector3(0f, 0.54f, counterZ), new Vector3(counterW, 1.08f, 0.92f), brandMat, col: true, shadows: false);
                Box("CounterTop",  counter.transform, new Vector3(0f, 0.57f, 0f), new Vector3(counterW + 0.14f, 0.08f, 1.08f), _marbleFloor, col: false, shadows: false);
                Box("PosMonitor",  counter.transform, new Vector3(counterW * 0.25f, 0.80f, 0.08f), new Vector3(0.42f, 0.34f, 0.08f), _darkFrame, col: false, shadows: false);
                Box("PosScreen",   counter.transform, new Vector3(counterW * 0.25f, 0.80f, 0.13f), new Vector3(0.36f, 0.26f, 0.03f), _neonTeal, col: false, shadows: false);

                if (isPhysicalCheckoutStore)
                {
                    InteractableTrigger trig = counter.AddComponent<InteractableTrigger>();
                    trig.Configure(InteractableKind.ShopCounter, interactId, "ui.btn.shop", 3.3f);
                    trig.SetCustomPrompt(
                        $"{signText} Kasası (Önce stanttan ürün al/dene)",
                        $"{signText} Checkout (Pick or Try On items first)");
                }
                else if (!disableCounterTrigger)
                {
                    InteractableTrigger trig = counter.AddComponent<InteractableTrigger>();
                    trig.Configure(InteractableKind.InspectObject, interactId, "ui.btn.interact", 3.3f);
                    trig.SetCustomPrompt(promptTr, promptEn);
                }

                // Uniformed Store Staff NPC standing behind the counter!
                if (!string.IsNullOrEmpty(staffName))
                {
                    Vector3 staffPos = new Vector3(-counterW * 0.18f, 0.05f, counterZ - 0.88f);
                    SpawnMallNpc(store, staffPos, 0f, staffName, signText, signText, staffUniform, staffLines);
                }
            }

            return store;
        }

        private void SpawnMallPhysicalItem(
            Transform store,
            string nameTr,
            string nameEn,
            int price,
            ShopItemEffect effect,
            float effectParam,
            ConsumeAnimKind consumeKind,
            ShopPropVisual visual,
            Vector3 localPos,
            bool requiresCheckout,
            string storeName,
            int jacketColorIdx = 0,
            int repXp = 0,
            bool isTryOn = false,
            float scale = 1.08f,
            float radius = 2.15f)
        {
            if (store == null) return;
            GameObject go = new GameObject($"MallItem_{nameTr}");
            go.transform.SetParent(store, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;

            PhysicalShopItem item = go.AddComponent<PhysicalShopItem>();
            item.Configure(
                nameTr,
                price,
                effect,
                effectParam,
                consumeKind,
                visual,
                requiresCheckout,
                jacketColorIdx,
                interactionRadius: radius,
                visualScale: scale,
                itemNameEn: nameEn,
                reputationXp: repXp,
                isTryOnWearable: isTryOn,
                storeName: storeName);
        }

        private ProceduralHumanoid SpawnMallNpc(
            Transform parent,
            Vector3 localPos,
            float localYaw,
            string displayName,
            string roleTr,
            string roleEn,
            Color shirtColor,
            string[] lines)
        {
            ProceduralHumanoid tpl = PlayerModeController.Instance?.FootController?.Humanoid;
            if (tpl == null) return null;

            int idNum = _npcSerial++;
            string npcId = $"mall_npc_{idNum:00}";
            ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(tpl, parent);
            hum.name = $"MallNPC_{idNum:00}_{displayName}";
            hum.transform.localPosition = localPos;
            hum.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            hum.SetLocomotion(0f, true, 0f);

            Collider[] cols = hum.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++) Destroy(cols[c]);

            // Give EVERY Mall NPC & Shopper a clean CapsuleCollider + kinematic Rigidbody so players never walk through them!
            WorldPhysicsSolidifier.EnsureKinematicActorPhysics(hum.gameObject, radius: 0.29f, height: 1.76f, centerY: 0.88f);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            if (lit != null)
            {
                Material sm = MakeMat(lit, $"MallNpcShirt_{idNum}", shirtColor, 0.3f);
                Renderer[] rends = hum.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rends.Length; r++)
                {
                    string rn = rends[r].name.ToLowerInvariant();
                    if (rn.Contains("chest") || rn.Contains("torso") || rn.Contains("shirt") || rn.Contains("upperarm"))
                    {
                        rends[r].sharedMaterial = sm;
                    }
                }
            }
            CharacterArchetype mallArch = (idNum % 2 == 0) ? CharacterArchetype.CasualFemale : CharacterArchetype.CasualMale;
            MixamoNpcSkin.TryAttach(hum, mallArch, shirtColor, leatherCoat: false, tintStrength: 0.65f);

            InteractableTrigger trig = hum.gameObject.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.TownCitizen, npcId, "ui.btn.chat", 2.75f);

            // Give stationary store cashiers, baristas & info staff smart eye contact, greeting & alarm reactions!
            if (parent == null || parent.name != "AVM_StrollingShoppers")
            {
                hum.gameObject.AddComponent<SmartStoryNpcPresence>().Initialize(npcId, displayName, displayName);
            }

            if (_handler != null)
            {
                _handler.NpcProfiles[npcId] = new MallNpcProfile
                {
                    DisplayName = displayName,
                    RoleTr = roleTr,
                    RoleEn = roleEn,
                    Lines = lines ?? new[] { "Kuzey Plaza AVM'ye hoş geldin komşu!" }
                };
            }
            return hum;
        }

        // =====================================================================
        // FURNITURE & PRIMITIVE HELPERS
        // =====================================================================
        private void BuildMallBench(Transform parent, string name, Vector3 localPos, float yaw)
        {
            Transform bench = new GameObject(name).transform;
            bench.SetParent(parent, false);
            bench.localPosition = localPos;
            bench.localRotation = Quaternion.Euler(0f, yaw, 0f);

            Box("SeatPlank", bench, new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.12f, 0.65f), _woodWarm, col: true, shadows: false);
            Box("BackRest",  bench, new Vector3(0f, 0.82f, -0.28f), new Vector3(2.2f, 0.56f, 0.10f), _woodWarm, col: true, shadows: false);
            Box("LegL",      bench, new Vector3(-0.92f, 0.22f, 0f), new Vector3(0.12f, 0.44f, 0.56f), _darkFrame, col: false, shadows: false);
            Box("LegR",      bench, new Vector3( 0.92f, 0.22f, 0f), new Vector3(0.12f, 0.44f, 0.56f), _darkFrame, col: false, shadows: false);

            GameObject sp = new GameObject("SitPoint");
            sp.transform.SetParent(bench, false);
            sp.transform.localPosition = new Vector3(0f, 0.51f, 0.05f);
            sp.transform.localRotation = Quaternion.identity;

            InteractableTrigger trig = bench.gameObject.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Seat, $"seat_{name}", "ui.btn.sit", 2.4f);
            bench.gameObject.AddComponent<SeatInteractable>().Configure(sp.transform, trig);
        }

        private void BuildDiningSet(Transform parent, string name, Vector3 localPos, Material chairMat = null)
        {
            Transform set = new GameObject(name).transform;
            set.SetParent(parent, false);
            set.localPosition = localPos;

            GameObject tableTop = Box("TableTop", set, new Vector3(0f, 0.78f, 0f), new Vector3(1.38f, 0.08f, 1.38f), _woodWarm, col: true, shadows: false);
            Box("TableBrassRim", set, new Vector3(0f, 0.78f, 0f), new Vector3(1.42f, 0.04f, 1.42f), _goldAccent, col: false, shadows: false);
            Cylinder("TableLeg", set, new Vector3(0f, 0.39f, 0f), new Vector3(0.16f, 0.39f, 0.16f), _darkFrame, col: true, shadows: false);
            Cylinder("TableBase", set, new Vector3(0f, 0.03f, 0f), new Vector3(0.56f, 0.03f, 0.56f), _darkFrame, col: false, shadows: false);

            Material cm = chairMat ?? _tealAccent;
            // Opposite companion chair (visual balance so tables look like real 2-seat mall dining sets)
            GameObject oppChair = new GameObject("DiningChair_Opp");
            oppChair.transform.SetParent(set, false);
            oppChair.transform.localPosition = new Vector3(0f, 0f, -1.04f);
            Box("OppSeat", oppChair.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.52f, 0.06f, 0.50f), cm, col: false, shadows: false);
            Box("OppBack", oppChair.transform, new Vector3(0f, 0.72f, -0.22f), new Vector3(0.50f, 0.46f, 0.07f), cm, col: false, shadows: false);

            // Unscaled ChairRoot pivot (prevents squashing ChairBack & SitPoint under a flat Cube scale!)
            GameObject chairRoot = new GameObject("DiningChair");
            chairRoot.transform.SetParent(set, false);
            chairRoot.transform.localPosition = new Vector3(0f, 0f, 1.08f);
            chairRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            Box("ChairSeat", chairRoot.transform, new Vector3(0f, 0.45f, 0f), new Vector3(0.54f, 0.06f, 0.52f), cm, col: true, shadows: false);
            Box("ChairBack", chairRoot.transform, new Vector3(0f, 0.72f, -0.23f), new Vector3(0.52f, 0.48f, 0.07f), cm, col: true, shadows: false);
            Box("LegFL", chairRoot.transform, new Vector3(-0.21f, 0.22f,  0.20f), new Vector3(0.05f, 0.44f, 0.05f), _darkFrame, col: false, shadows: false);
            Box("LegFR", chairRoot.transform, new Vector3( 0.21f, 0.22f,  0.20f), new Vector3(0.05f, 0.44f, 0.05f), _darkFrame, col: false, shadows: false);
            Box("LegBL", chairRoot.transform, new Vector3(-0.21f, 0.22f, -0.20f), new Vector3(0.05f, 0.44f, 0.05f), _darkFrame, col: false, shadows: false);
            Box("LegBR", chairRoot.transform, new Vector3( 0.21f, 0.22f, -0.20f), new Vector3(0.05f, 0.44f, 0.05f), _darkFrame, col: false, shadows: false);

            GameObject sp = new GameObject("SitPoint");
            sp.transform.SetParent(chairRoot.transform, false);
            sp.transform.localPosition = new Vector3(0f, 0.48f, 0.04f);
            sp.transform.localRotation = Quaternion.identity;

            InteractableTrigger trig = chairRoot.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Seat, $"seat_{name}", "ui.btn.sit", 2.3f);
            SeatInteractable seatComp = chairRoot.AddComponent<SeatInteractable>();
            seatComp.Configure(sp.transform, trig);

            MallDiningTableAnchor anchor = chairRoot.AddComponent<MallDiningTableAnchor>();
            anchor.TableTopPoint = tableTop.transform;
            anchor.Seat = seatComp;
        }

        private void BuildCinemaSeat(Transform parent, string name, Vector3 localPos)
        {
            Transform seat = new GameObject(name).transform;
            seat.SetParent(parent, false);
            seat.localPosition = localPos;
            seat.localRotation = Quaternion.Euler(0f, 180f, 0f);

            Box("Cushion", seat, new Vector3(0f, 0.42f, 0f), new Vector3(0.90f, 0.22f, 0.74f), _cinemaRed, col: true, shadows: false);
            Box("Back",    seat, new Vector3(0f, 0.88f, -0.32f), new Vector3(0.90f, 0.82f, 0.18f), _cinemaRed, col: true, shadows: false);

            GameObject sp = new GameObject("SitPoint");
            sp.transform.SetParent(seat, false);
            sp.transform.localPosition = new Vector3(0f, 0.54f, 0.04f);
            sp.transform.localRotation = Quaternion.identity;

            InteractableTrigger trig = seat.gameObject.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.Seat, $"seat_{name}", "ui.btn.sit", 2.2f);
            seat.gameObject.AddComponent<SeatInteractable>().Configure(sp.transform, trig);
        }

        private GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool col = true, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!col) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!shadows) mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private GameObject Cylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool col = true, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (!col) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!shadows) mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private GameObject Sphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!shadows) mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private Material _lettering;

        private void CreateSignText(string text, Transform parent, Vector3 localPos, Quaternion localRot, float charSize, Color color)
        {
            GameObject go = new GameObject("Sign_" + text.Substring(0, Mathf.Min(12, text.Length)));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.characterSize = charSize;
            tm.fontSize = 48;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = color;
            // The default TextMesh material draws even behind opaque architecture.
            if (_lettering == null)
            {
                _lettering = new Material(Resources.Load<Shader>("AtlasLettering"));
                _lettering.mainTexture = tm.font.material.mainTexture;
                _mats.Add(_lettering);
            }
            tm.GetComponent<MeshRenderer>().sharedMaterial = _lettering;
        }

        // =====================================================================
        // 1B. EXPANDED FRONT/REAR OPEN PARKING + B1 UNDERGROUND COVERED GARAGE
        // =====================================================================
        private void BuildExpandedAndUndergroundParking(Transform ext, Transform interior)
        {
            Transform parkRoot = new GameObject("AVM_ExpandedAndB1Parking").transform;
            parkRoot.SetParent(ext, false);

            // 1. WEST PERIMETER DRIVEWAY (Connects Front Parking -> Rear Open Parking seamlessly!)
            Box("WestDriveLane", parkRoot, new Vector3(-22.5f, 0.025f, 0f), new Vector3(11.0f, 0.05f, 32.4f), _asphaltMat, col: true, shadows: false);
            Box("WestLaneDivider", parkRoot, new Vector3(-22.5f, 0.060f, 0f), new Vector3(0.14f, 0.02f, 28.0f), _brandYellow, col: false, shadows: false);

            // Extra Front-West & Front-East Parking Bays (8 additional bays on expanded front asphalt)
            for (int side = -1; side <= 1; side += 2)
            {
                for (int b = 0; b < 3; b++)
                {
                    float bx = side * (20.2f + b * 2.9f);
                    Box($"FrontExtLine_{side}_{b}", parkRoot, new Vector3(bx - 1.45f * side, 0.058f, -24.5f), new Vector3(0.11f, 0.02f, 5.4f), _whiteLineMat, col: false, shadows: false);
                    Box($"FrontExtStop_{side}_{b}", parkRoot, new Vector3(bx, 0.11f, -22.2f), new Vector3(1.65f, 0.14f, 0.20f), _darkFrame, col: true, shadows: false);
                }
            }

            // 2. CLEAN REAR OPEN-AIR PARKING LOT (North side of AVM: z = 16..28.5 -> World Z = -18..-5.5,
            //    kept cleanly south of Selman Sokağı & Selman_WestHighVoltagePylon so zero pylons/trees sit in bays!)
            Box("RearParkingAsphalt", parkRoot, new Vector3(0f, 0.025f, 22.25f), new Vector3(48.0f, 0.05f, 12.5f), _asphaltMat, col: true, shadows: false);
            Box("RearBackCurb",       parkRoot, new Vector3(0f, 0.18f, 28.4f),   new Vector3(48.0f, 0.36f, 0.35f), _facadeStone, col: true, shadows: false);
            Box("RearWestCurb",       parkRoot, new Vector3(-23.9f, 0.18f, 22.25f), new Vector3(0.35f, 0.36f, 12.5f), _facadeStone, col: true, shadows: false);
            Box("RearEastCurb",       parkRoot, new Vector3( 23.9f, 0.18f, 22.25f), new Vector3(0.35f, 0.36f, 12.5f), _facadeStone, col: true, shadows: false);

            // 12 Clean North-Row Rear Parking Bays (A1..A12 along z = 25.4, completely clear of pylon & trees!)
            for (int i = 0; i < 12; i++)
            {
                float bx = -16.5f + i * 3.0f;
                Box($"RearBayLineN_{i}", parkRoot, new Vector3(bx - 1.5f, 0.058f, 25.4f), new Vector3(0.11f, 0.02f, 5.2f), _whiteLineMat, col: false, shadows: false);
                Box($"RearBayStopN_{i}", parkRoot, new Vector3(bx, 0.11f, 27.6f), new Vector3(1.70f, 0.14f, 0.22f), _brandYellow, col: true, shadows: false);
                CreateSignText($"A{i + 1}", parkRoot, new Vector3(bx, 0.072f, 23.5f), Quaternion.Euler(90f, 180f, 0f), 0.12f, Color.white);
            }
            Box("RearBayLineN_End", parkRoot, new Vector3(18.0f, 0.058f, 25.4f), new Vector3(0.11f, 0.02f, 5.2f), _whiteLineMat, col: false, shadows: false);

            // Rear Parking Light Poles along the north curb (emissive heads, 0 extra PointLights)
            foreach (float lx in new[] { -20f, -7f, 7f, 20f })
            {
                Cylinder($"RearPole_{lx}", parkRoot, new Vector3(lx, 3.0f, 28.0f), new Vector3(0.14f, 3.0f, 0.14f), _darkFrame, col: true, shadows: false);
                Box($"RearLamp_{lx}", parkRoot, new Vector3(lx, 5.95f, 27.5f), new Vector3(0.75f, 0.14f, 0.95f), _ceilingGlow, col: false, shadows: false);
            }

            // 3. EAST WIDE DRIVE-DOWN RAMP TO B1 UNDERGROUND COVERED GARAGE (y: 0 -> -4.60m, 10° gentle slope!)
            const float b1Y = -4.60f;
            float rampZStart = 16.0f;
            float rampZEnd = -10.0f;
            float rampLen = rampZStart - rampZEnd; // 26.0m
            float rampHyp = Mathf.Sqrt(rampLen * rampLen + b1Y * b1Y);
            float rampPitchDeg = Mathf.Atan2(-b1Y, rampLen) * Mathf.Rad2Deg; // ~10.03 deg

            GameObject rampDeck = Box("B1_DriveRampDeck", parkRoot,
                new Vector3(21.5f, b1Y * 0.5f - 0.12f, (rampZStart + rampZEnd) * 0.5f),
                new Vector3(6.8f, 0.24f, rampHyp + 0.4f), _asphaltMat, col: true, shadows: false);
            rampDeck.transform.localRotation = Quaternion.Euler(-rampPitchDeg, 0f, 0f);

            // Center yellow lane divider painted down the ramp
            GameObject rampStripe = Box("B1_RampCenterLine", parkRoot,
                new Vector3(21.5f, b1Y * 0.5f + 0.02f, (rampZStart + rampZEnd) * 0.5f),
                new Vector3(0.16f, 0.02f, rampHyp - 0.8f), _brandYellow, col: false, shadows: false);
            rampStripe.transform.localRotation = Quaternion.Euler(-rampPitchDeg, 0f, 0f);

            // Concrete ramp side retaining walls & surface safety guardrails
            Box("B1_RampWall_W", parkRoot, new Vector3(17.95f, -1.9f, 3.0f), new Vector3(0.32f, 5.4f, 26.8f), _facadeStone, col: true, shadows: false);
            Box("B1_RampWall_E", parkRoot, new Vector3(25.05f, -1.9f, 3.0f), new Vector3(0.32f, 5.4f, 26.8f), _facadeStone, col: true, shadows: false);
            Box("B1_RampStripe_W", parkRoot, new Vector3(18.14f, 0.65f, 3.0f), new Vector3(0.06f, 0.16f, 26.2f), _brandYellow, col: false, shadows: false);
            Box("B1_RampStripe_E", parkRoot, new Vector3(24.86f, 0.65f, 3.0f), new Vector3(0.06f, 0.16f, 26.2f), _brandYellow, col: false, shadows: false);

            // Illuminated Overhead Entrance Gantry Arch at Top of Ramp (z = 16.0)
            Box("B1_PortalPostL",  parkRoot, new Vector3(17.95f, 1.95f, 16.0f), new Vector3(0.42f, 3.9f, 0.42f), _darkFrame, col: true, shadows: false);
            Box("B1_PortalPostR",  parkRoot, new Vector3(25.05f, 1.95f, 16.0f), new Vector3(0.42f, 3.9f, 0.42f), _darkFrame, col: true, shadows: false);
            Box("B1_PortalBeam",   parkRoot, new Vector3(21.50f, 3.65f, 16.0f), new Vector3(7.60f, 0.82f, 0.48f), _darkFrame, col: false, shadows: false);
            Box("B1_PortalGlow",   parkRoot, new Vector3(21.50f, 3.22f, 16.0f), new Vector3(7.20f, 0.08f, 0.52f), _neonTeal, col: false, shadows: false);
            CreateSignText("KAPALI OTOPARK · B1 (-1)", parkRoot, new Vector3(21.50f, 3.65f, 16.28f), Quaternion.Euler(0f, 180f, 0f), 0.072f, new Color(0.55f, 0.98f, 0.90f));
            CreateSignText("ÇIKIŞ / EXIT",             parkRoot, new Vector3(21.50f, 3.65f, 15.72f), Quaternion.identity, 0.072f, new Color(1f, 0.86f, 0.42f));

            // Bottom Ramp Landing Pad (flush at y = -4.60m so car bumpers glide smoothly with zero sparks!)
            Box("B1_RampLandingFloor", parkRoot, new Vector3(21.5f, b1Y - 0.16f, -13.0f), new Vector3(7.4f, 0.30f, 7.2f), _asphaltMat, col: true, shadows: false);
            Box("B1_RampLandingBackWall", parkRoot, new Vector3(21.5f, b1Y + 2.3f, -16.25f), new Vector3(7.6f, 4.6f, 0.35f), _facadeStone, col: true, shadows: false);
            Box("B1_RampLandingEastWall", parkRoot, new Vector3(25.15f, b1Y + 2.3f, -13.0f), new Vector3(0.35f, 4.6f, 6.8f), _facadeStone, col: true, shadows: false);

            // 4. B1 UNDERGROUND COVERED PARKING HALL (36m x 32m directly beneath Atlas AVM, y = -4.60m!)
            Transform b1Root = new GameObject("B1_UndergroundGarage").transform;
            b1Root.SetParent(parkRoot, false);

            // Epoxy floor & reinforced ceiling slab
            Box("B1_MainFloor",   b1Root, new Vector3(0f, b1Y - 0.15f, 0f), new Vector3(36.4f, 0.30f, 32.4f), _asphaltMat, col: true, shadows: false);
            Box("B1_MainCeiling", b1Root, new Vector3(0f, -0.22f, 0f),      new Vector3(36.0f, 0.24f, 32.0f), _darkFrame, col: true, shadows: false);

            // Perimeter concrete walls (leaving a wide 7.4m open drive-in portal on East Wall at z = -15.8..-8.4!)
            Box("B1_Wall_North", b1Root, new Vector3(0f,     b1Y + 2.25f,  16.1f), new Vector3(36.4f, 4.5f, 0.35f), _facadeStone, col: true, shadows: false);
            Box("B1_Wall_South", b1Root, new Vector3(0f,     b1Y + 2.25f, -16.1f), new Vector3(36.4f, 4.5f, 0.35f), _facadeStone, col: true, shadows: false);
            Box("B1_Wall_West",  b1Root, new Vector3(-18.1f, b1Y + 2.25f,  0f),    new Vector3(0.35f, 4.5f, 32.4f), _facadeStone, col: true, shadows: false);
            Box("B1_Wall_EastN", b1Root, new Vector3( 17.85f, b1Y + 2.25f,  3.8f), new Vector3(0.35f, 4.5f, 24.4f), _facadeStone, col: true, shadows: false);

            // Bright Overhead LED Fluorescent Strip Rows (0 extra lights — pure emissive!)
            for (int r = -1; r <= 1; r++)
            {
                Box($"B1_LedStrip_{r}", b1Root, new Vector3(r * 9.5f, -0.38f, 0f), new Vector3(0.38f, 0.06f, 27.0f), _ceilingGlow, col: false, shadows: false);
            }

            // 4 Reinforced Structural Columns with yellow-black hazard bands (wide driving lanes kept clear!)
            foreach (float cx in new[] { -6.8f, 6.8f })
            {
                foreach (float cz in new[] { -5.2f, 5.2f })
                {
                    Box($"B1_Col_{cx}_{cz}", b1Root, new Vector3(cx, b1Y + 2.2f, cz), new Vector3(0.75f, 4.4f, 0.75f), _facadeStone, col: true, shadows: false);
                    Box($"B1_ColBand_{cx}_{cz}", b1Root, new Vector3(cx, b1Y + 0.95f, cz), new Vector3(0.80f, 0.38f, 0.80f), _brandYellow, col: false, shadows: false);
                }
            }

            // 14 Striped Underground Parking Bays (West Row: 6 bays, North Row: 4 bays, South Row: 4 bays)
            for (int i = 0; i < 6; i++)
            {
                float bz = -11.0f + i * 4.4f;
                Box($"B1_BayW_Line_{i}", b1Root, new Vector3(-14.6f, b1Y + 0.02f, bz - 2.2f), new Vector3(5.6f, 0.02f, 0.12f), _whiteLineMat, col: false, shadows: false);
                Box($"B1_BayW_Stop_{i}", b1Root, new Vector3(-16.9f, b1Y + 0.08f, bz), new Vector3(0.22f, 0.14f, 1.75f), _brandYellow, col: true, shadows: false);
                CreateSignText($"B1-{i + 1:00}", b1Root, new Vector3(-12.6f, b1Y + 0.04f, bz), Quaternion.Euler(90f, 90f, 0f), 0.11f, Color.white);
            }
            for (int i = 0; i < 4; i++)
            {
                float bx = -7.5f + i * 4.6f;
                Box($"B1_BayN_Line_{i}", b1Root, new Vector3(bx - 2.3f, b1Y + 0.02f, 12.6f), new Vector3(0.12f, 0.02f, 5.6f), _whiteLineMat, col: false, shadows: false);
                Box($"B1_BayN_Stop_{i}", b1Root, new Vector3(bx, b1Y + 0.08f, 15.0f), new Vector3(1.75f, 0.14f, 0.22f), _brandYellow, col: true, shadows: false);
                CreateSignText($"B1-{7 + i:00}", b1Root, new Vector3(bx, b1Y + 0.04f, 10.6f), Quaternion.Euler(90f, 180f, 0f), 0.11f, Color.white);
            }
            for (int i = 0; i < 4; i++)
            {
                float bx = -7.5f + i * 4.2f;
                Box($"B1_BayS_Line_{i}", b1Root, new Vector3(bx - 2.1f, b1Y + 0.02f, -12.6f), new Vector3(0.12f, 0.02f, 5.6f), _whiteLineMat, col: false, shadows: false);
                Box($"B1_BayS_Stop_{i}", b1Root, new Vector3(bx, b1Y + 0.08f, -15.0f), new Vector3(1.75f, 0.14f, 0.22f), _brandYellow, col: true, shadows: false);
                CreateSignText($"B1-{11 + i:00}", b1Root, new Vector3(bx, b1Y + 0.04f, -10.6f), Quaternion.Euler(90f, 0f, 0f), 0.11f, Color.white);
            }

            // Modern B1 Elevator Vestibule & Glass-Framed Shaft Enclosure (z = 4.65 shaft, z = 6.25 lobby entrance!)
            Box("B1_ElevLobbyFloor",   b1Root, new Vector3(0f, b1Y + 0.03f, 6.95f), new Vector3(5.6f, 0.06f, 3.8f), _marbleFloor, col: false, shadows: false);
            Box("B1_ElevLobbyTrim",    b1Root, new Vector3(0f, b1Y + 0.04f, 8.85f), new Vector3(5.7f, 0.06f, 0.10f), _goldAccent, col: false, shadows: false);

            // Glass shaft walls around the 4 elevator posts at B1 so it looks like a real architectural shaft
            Box("B1_ShaftGlass_S",     b1Root, new Vector3( 0f,    b1Y + 2.2f, 3.44f), new Vector3(2.62f, 4.35f, 0.08f), _glassRailing, col: true, shadows: false);
            Box("B1_ShaftGlass_W",     b1Root, new Vector3(-1.32f, b1Y + 2.2f, 4.65f), new Vector3(0.08f, 4.35f, 2.44f), _glassRailing, col: true, shadows: false);
            Box("B1_ShaftGlass_E",     b1Root, new Vector3( 1.32f, b1Y + 2.2f, 4.65f), new Vector3(0.08f, 4.35f, 2.44f), _glassRailing, col: true, shadows: false);

            // Brushed-steel & glass double elevator doors + champagne-brass portal surround at z = 5.92
            Box("B1_ElevDoorL",        b1Root, new Vector3(-0.62f, b1Y + 1.18f, 5.90f), new Vector3(1.18f, 2.34f, 0.09f), _glassCurtain, col: true, shadows: false);
            Box("B1_ElevDoorR",        b1Root, new Vector3( 0.62f, b1Y + 1.18f, 5.90f), new Vector3(1.18f, 2.34f, 0.09f), _glassCurtain, col: true, shadows: false);
            Box("B1_ElevDoorSeam",     b1Root, new Vector3( 0.00f, b1Y + 1.18f, 5.92f), new Vector3(0.05f, 2.34f, 0.11f), _darkFrame, col: false, shadows: false);
            Box("B1_ElevFrameL",       b1Root, new Vector3(-1.34f, b1Y + 1.55f, 5.92f), new Vector3(0.24f, 3.10f, 0.22f), _goldAccent, col: true, shadows: false);
            Box("B1_ElevFrameR",       b1Root, new Vector3( 1.34f, b1Y + 1.55f, 5.92f), new Vector3(0.24f, 3.10f, 0.22f), _goldAccent, col: true, shadows: false);
            Box("B1_ElevHeaderWall",   b1Root, new Vector3( 0.00f, b1Y + 3.40f, 5.92f), new Vector3(2.92f, 1.90f, 0.22f), _facadeStone, col: false, shadows: false);
            Box("B1_ElevIndicator",    b1Root, new Vector3( 0.00f, b1Y + 2.52f, 6.06f), new Vector3(0.68f, 0.28f, 0.06f), _darkFrame, col: false, shadows: false);
            CreateSignText("B1",       b1Root, new Vector3( 0.00f, b1Y + 2.52f, 6.11f), Quaternion.Euler(0f, 180f, 0f), 0.048f, new Color(0.45f, 0.96f, 0.86f));

            // Double-sided illuminated AVM Elevator Portal Sign (readable from both North & South parking aisles!)
            Box("B1_ElevLobbyArch",    b1Root, new Vector3(0f, b1Y + 3.18f, 6.14f), new Vector3(4.8f, 0.54f, 0.22f), _tealAccent, col: false, shadows: false);
            Box("B1_ElevLobbyGlow",    b1Root, new Vector3(0f, b1Y + 2.88f, 6.14f), new Vector3(4.6f, 0.06f, 0.24f), _ceilingGlow, col: false, shadows: false);
            CreateSignText("AVM ASANSÖRÜ · KAT 0–4", b1Root, new Vector3(0f, b1Y + 3.18f, 6.28f), Quaternion.Euler(0f, 180f, 0f), 0.056f, Color.white);
            CreateSignText("AVM ASANSÖRÜ · KAT 0–4", b1Root, new Vector3(0f, b1Y + 3.18f, 5.98f), Quaternion.identity, 0.056f, Color.white);

            // Flanking Lobby Planters + Illuminated Mall Floor Directory Kiosk on Left Side
            foreach (float px in new[] { -2.35f, 2.35f })
            {
                Box($"B1_LobbyPlanter_{px}", b1Root, new Vector3(px, b1Y + 0.34f, 6.15f), new Vector3(0.88f, 0.68f, 0.88f), _facadeStone, col: true, shadows: false);
                Box($"B1_LobbyBrass_{px}",   b1Root, new Vector3(px, b1Y + 0.62f, 6.15f), new Vector3(0.92f, 0.06f, 0.92f), _goldAccent, col: false, shadows: false);
                Sphere($"B1_LobbyBush_{px}", b1Root, new Vector3(px, b1Y + 1.04f, 6.15f), new Vector3(0.78f, 0.74f, 0.78f), _foliageMat, shadows: false);
            }
            Box("B1_DirStand",   b1Root, new Vector3(-2.15f, b1Y + 1.15f, 7.65f), new Vector3(0.18f, 2.10f, 0.95f), _darkFrame, col: true, shadows: false);
            Box("B1_DirScreen",  b1Root, new Vector3(-2.04f, b1Y + 1.32f, 7.65f), new Vector3(0.04f, 1.25f, 0.78f), _ceilingGlow, col: false, shadows: false);
        }

        // =====================================================================
        // 8. ARCHITECTURAL ATRIUM DRESSING (BRASS TRIM, CHANDELIER, PLANTERS)
        // =====================================================================
        private void BuildAtriumArchitecturalDetails(Transform interiorRoot)
        {
            Transform archRoot = new GameObject("AVM_AtriumArchitecture").transform;
            archRoot.SetParent(interiorRoot, false);

            // 1. Brushed-brass balcony handrails, dark fascia bands & recessed warm LED cove strips (Floors 1-3)
            for (int f = 1; f <= 3; f++)
            {
                float y = f * FloorH;
                float railTopY = y + 1.19f;
                float fasciaY = y - 0.14f;
                float coveY = y - 0.28f;

                // West & East full-span atrium edges
                foreach (float sx in new[] { -AtriumHalf, AtriumHalf })
                {
                    float inward = sx < 0f ? 0.08f : -0.08f;
                    Box($"BrassHandrail_F{f}_{sx}", archRoot, new Vector3(sx, railTopY, 0f), new Vector3(0.18f, 0.07f, 12.24f), _goldAccent, col: false, shadows: false);
                    Box($"SlabFascia_F{f}_{sx}",    archRoot, new Vector3(sx + inward, fasciaY, 0f), new Vector3(0.16f, 0.28f, 12.28f), _darkFrame, col: false, shadows: false);
                    Box($"WarmCove_F{f}_{sx}",      archRoot, new Vector3(sx + inward * 1.4f, coveY, 0f), new Vector3(0.08f, 0.05f, 11.8f), _ceilingGlow, col: false, shadows: false);
                }

                // South & North slab fascia & warm cove glow (aligned under floor slabs)
                Box($"SlabFascia_F{f}_S", archRoot, new Vector3(0f, fasciaY, -AtriumHalf + 0.08f), new Vector3(12.2f, 0.28f, 0.16f), _darkFrame, col: false, shadows: false);
                Box($"WarmCove_F{f}_S",   archRoot, new Vector3(0f, coveY,   -AtriumHalf + 0.11f), new Vector3(11.6f, 0.05f, 0.08f), _ceilingGlow, col: false, shadows: false);

                Box($"SlabFascia_F{f}_NL", archRoot, new Vector3(-3.8f, fasciaY, AtriumHalf - 0.08f), new Vector3(4.5f, 0.28f, 0.16f), _darkFrame, col: false, shadows: false);
                Box($"SlabFascia_F{f}_NR", archRoot, new Vector3( 3.8f, fasciaY, AtriumHalf - 0.08f), new Vector3(4.5f, 0.28f, 0.16f), _darkFrame, col: false, shadows: false);
                Box($"WarmCove_F{f}_NL",   archRoot, new Vector3(-3.8f, coveY,   AtriumHalf - 0.11f), new Vector3(4.2f, 0.05f, 0.08f), _ceilingGlow, col: false, shadows: false);
                Box($"WarmCove_F{f}_NR",   archRoot, new Vector3( 3.8f, coveY,   AtriumHalf - 0.11f), new Vector3(4.2f, 0.05f, 0.08f), _ceilingGlow, col: false, shadows: false);
            }

            // 2. Four monumental atrium corner columns (travertine plinth + brushed dark steel + champagne brass capitals)
            float totalColH = 4f * FloorH;
            foreach (float cx in new[] { -6.35f, 6.35f })
            {
                foreach (float cz in new[] { -6.35f, 6.35f })
                {
                    Cylinder($"AtriumColShaft_{cx}_{cz}", archRoot, new Vector3(cx, totalColH * 0.5f, cz), new Vector3(0.56f, totalColH * 0.5f, 0.56f), _darkFrame, col: true, shadows: false);
                    for (int f = 0; f < 4; f++)
                    {
                        float fy = f * FloorH;
                        Box($"AtriumColPlinth_F{f}_{cx}_{cz}", archRoot, new Vector3(cx, fy + 0.36f, cz), new Vector3(0.76f, 0.72f, 0.76f), _facadeStone, col: false, shadows: false);
                        Cylinder($"AtriumColBrassRing_F{f}_{cx}_{cz}", archRoot, new Vector3(cx, fy + 0.76f, cz), new Vector3(0.68f, 0.06f, 0.68f), _goldAccent, col: false, shadows: false);
                        Cylinder($"AtriumColCapital_F{f}_{cx}_{cz}", archRoot, new Vector3(cx, fy + FloorH - 0.32f, cz), new Vector3(0.70f, 0.10f, 0.70f), _goldAccent, col: false, shadows: false);
                    }
                }
            }

            // 3. Skylight structural steel trusses & grand suspended 3-tier brass chandelier over central atrium (0 extra lights)
            float roofY = 4f * FloorH;
            float skyY = roofY + 4.2f;
            for (int t = -1; t <= 1; t++)
            {
                float tz = t * 3.8f;
                Box($"SkylightTrussX_{t}", archRoot, new Vector3(0f, skyY - 0.25f, tz), new Vector3(12.6f, 0.18f, 0.18f), _darkFrame, col: false, shadows: false);
                Box($"SkylightTrussZ_{t}", archRoot, new Vector3(tz, skyY - 0.25f, 0f), new Vector3(0.18f, 0.18f, 12.6f), _darkFrame, col: false, shadows: false);
            }

            Vector3 chandCenter = new Vector3(0f, 0f, -1.2f);
            // Central suspension cable from skylight down to lowest chandelier halo
            Cylinder("ChandelierMainCable", archRoot, new Vector3(chandCenter.x, 17.5f, chandCenter.z), new Vector3(0.05f, 4.9f, 0.05f), _darkFrame, col: false, shadows: false);
            Cylinder("ChandelierTopCanopy", archRoot, new Vector3(chandCenter.x, skyY - 0.45f, chandCenter.z), new Vector3(1.1f, 0.12f, 1.1f), _goldAccent, col: false, shadows: false);

            float[] ringHeights = { 16.8f, 14.8f, 12.9f };
            float[] ringRadii   = { 2.45f, 1.75f, 1.10f };
            int[]   ringSegs    = { 12,    10,    8     };
            for (int r = 0; r < ringHeights.Length; r++)
            {
                float ry = ringHeights[r];
                float rad = ringRadii[r];
                int segs = ringSegs[r];
                float segLen = 2f * Mathf.PI * rad / segs + 0.06f;

                for (int s = 0; s < segs; s++)
                {
                    float ang = (s / (float)segs) * Mathf.PI * 2f;
                    float px = chandCenter.x + Mathf.Cos(ang) * rad;
                    float pz = chandCenter.z + Mathf.Sin(ang) * rad;

                    GameObject arc = Box($"ChandRing_{r}_{s}", archRoot, new Vector3(px, ry, pz), new Vector3(0.10f, 0.14f, segLen), _goldAccent, col: false, shadows: false);
                    arc.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);

                    // Alternating warm crystal light drops & slender suspension wires
                    if (s % 2 == 0)
                    {
                        Cylinder($"ChandCrystal_{r}_{s}", archRoot, new Vector3(px, ry - 0.36f, pz), new Vector3(0.09f, 0.30f, 0.09f), _ceilingGlow, col: false, shadows: false);
                    }
                    if (s % (segs / 4 == 0 ? 1 : segs / 4) == 0)
                    {
                        float wireH = (skyY - 0.45f - ry) * 0.5f;
                        Cylinder($"ChandWire_{r}_{s}", archRoot, new Vector3(px, ry + wireH, pz), new Vector3(0.025f, wireH, 0.025f), _darkFrame, col: false, shadows: false);
                    }
                }
            }

            // 4. Concourse ceiling architectural timber baffles & recessed linear LED light troughs (Floors 0-3)
            for (int f = 0; f < 4; f++)
            {
                float ceilY = (f + 1) * FloorH - 0.24f;
                foreach (float sideX in new[] { -10.4f, 10.4f })
                {
                    // Continuous warm linear ceiling light trough
                    Box($"ConcourseLed_F{f}_{sideX}", archRoot, new Vector3(sideX, ceilY + 0.04f, 0f), new Vector3(0.45f, 0.05f, 22.0f), _ceilingGlow, col: false, shadows: false);
                    // Timber acoustic ceiling slats crossing the corridor
                    for (int sl = -3; sl <= 3; sl++)
                    {
                        Box($"TimberBaffle_F{f}_{sideX}_{sl}", archRoot, new Vector3(sideX, ceilY, sl * 3.2f), new Vector3(4.2f, 0.14f, 0.18f), _woodWarm, col: false, shadows: false);
                    }
                }
            }

            // 5. Ground & 1st Floor luxury travertine planter islands + oak & brushed-brass mall benches
            Vector3[] loungeSpots =
            {
                new Vector3(-9.6f, 0f, -8.2f),
                new Vector3( 9.6f, 0f, -8.2f),
                new Vector3(-9.6f, 0f,  8.2f),
                new Vector3( 9.6f, 0f,  8.2f),
                new Vector3(-9.6f, FloorH, -8.2f),
                new Vector3( 9.6f, FloorH,  8.2f)
            };

            for (int i = 0; i < loungeSpots.Length; i++)
            {
                Vector3 p = loungeSpots[i];
                Transform island = new GameObject($"MallLoungeIsland_{i}").transform;
                island.SetParent(archRoot, false);
                island.localPosition = p;

                // Travertine stone planter with brushed-brass inlay band
                Box("PlanterBase",  island, new Vector3(0f, 0.34f, 0f), new Vector3(1.45f, 0.68f, 1.45f), _facadeStone, col: true, shadows: false);
                Box("PlanterBrass", island, new Vector3(0f, 0.62f, 0f), new Vector3(1.50f, 0.07f, 1.50f), _goldAccent, col: false, shadows: false);
                Box("PlanterSoil",  island, new Vector3(0f, 0.67f, 0f), new Vector3(1.22f, 0.06f, 1.22f), _woodDark, col: false, shadows: false);

                // Sculpted indoor ficus / olive tree
                Cylinder("FicusTrunk", island, new Vector3(0f, 1.38f, 0f), new Vector3(0.14f, 0.72f, 0.14f), _woodDark, col: false, shadows: false);
                Sphere("FicusCanopyC", island, new Vector3( 0.00f, 2.28f,  0.00f), new Vector3(1.25f, 1.05f, 1.25f), _foliageMat, shadows: false);
                Sphere("FicusCanopyL", island, new Vector3(-0.36f, 2.02f,  0.24f), new Vector3(0.82f, 0.74f, 0.82f), _foliageMat, shadows: false);
                Sphere("FicusCanopyR", island, new Vector3( 0.34f, 2.08f, -0.22f), new Vector3(0.86f, 0.76f, 0.86f), _foliageMat, shadows: false);

                // Oak-slat & brass lounge bench tucked next to the planter (facing inward toward atrium)
                float benchZ = p.z < 0f ? 1.28f : -1.28f;
                Box("BenchSeat",  island, new Vector3(0f, 0.44f, benchZ), new Vector3(1.75f, 0.10f, 0.56f), _woodWarm, col: true, shadows: false);
                Box("BenchLegL",  island, new Vector3(-0.72f, 0.21f, benchZ), new Vector3(0.10f, 0.42f, 0.48f), _goldAccent, col: false, shadows: false);
                Box("BenchLegR",  island, new Vector3( 0.72f, 0.21f, benchZ), new Vector3(0.10f, 0.42f, 0.48f), _goldAccent, col: false, shadows: false);
            }
        }

        private Material MakeMat(Shader sh, string name, Color col, float smoothness, float metallic = 0f)
        {
            Material m = new Material(sh) { name = name };
            _mats.Add(m);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        private Material MakeEmissive(Shader sh, string name, Color col, float intensity)
        {
            Material m = MakeMat(sh, name, col, 0.6f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * intensity);
            }
            return m;
        }

        private Material MakeTransparentGlass(Shader sh, string name, Color col)
        {
            Material m = MakeMat(sh, name, col, 0.92f, 0.1f);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }
    }
}
