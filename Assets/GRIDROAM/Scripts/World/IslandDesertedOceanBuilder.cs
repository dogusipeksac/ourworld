using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Shapes Kuzeyyaka Island as a smooth, natural rounded island (superellipse + organic coastal coves)
    /// surrounded 360° by an endless, animated &amp; swimmable deserted ocean extending 2,400m to the horizon.
    /// Single source of truth for coastline geometry shared by 3D world, shader, WaterZone &amp; 2D Map.
    /// </summary>
    public sealed class IslandDesertedOceanBuilder : MonoBehaviour
    {
        public static IslandDesertedOceanBuilder Instance { get; private set; }

        public const float CenterX       = -275f;
        public const float CenterZ       =    0f;
        public const float RadiusX       =  845f;
        public const float RadiusZ       =  540f;
        public const float StraitMinX    = -745f;
        public const float StraitMaxX    = -575f;
        public const float OceanExtent   = 4200f;
        public const float OceanSurfaceY =  0.08f;
        public const float OceanFloorY   = -5.60f;
        private const float MaxSwimOffshore = 290f;

        private readonly List<Object> _owned = new(48);
        private readonly List<(Transform tr, float baseY, float phase)> _buoys = new(8);
        private Transform _lighthouseBeacon;
        private float _guardTimer;
        private float _toastCooldownUntil;

        private Shader _litShader;
        private Shader _detailShader;
        private Material _oceanMat;
        private Material _seabedMat;
        private Material _grassCoastMat;
        private Material _sandBeachMat;
        private Material _stoneCurbMat;
        private Material _woodPierMat;
        private Material _rockMat;
        private Material _plasterMat;
        private Material _roofMat;
        private Material _plainMat;

        private static bool En => LocalizationService.IsEnglish;
        /// <summary>The sand of the coast, for the beaches.</summary>
        public Material Sand => _sandBeachMat;
        public Material PierWood => _woodPierMat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            var go = new GameObject("OurWorld_IslandDesertedOcean");
            go.AddComponent<IslandDesertedOceanBuilder>();
        }

        // =====================================================================
        // SHARED ROUNDED ISLAND COASTLINE MATH (matches IslandOceanSurface.shader)
        // =====================================================================
        /// <summary>
        /// Approximate signed distance in meters to the rounded island coastline.
        /// Negative = dry land inside island; Positive = open deserted ocean outside.
        /// </summary>
        public static float SignedDistanceToCoast(float x, float z)
        {
            float dx = x - CenterX;
            float dz = z - CenterZ;
            float ang = Mathf.Atan2(dz, dx);
            float organic = Mathf.Sin(ang * 3f + 0.4f) * 9f + Mathf.Cos(ang * 5f - 0.7f) * 5f;
            float rx = RadiusX + organic;
            float rz = RadiusZ + organic * 0.65f;
            float nx = Mathf.Abs(dx) / rx;
            float nz = Mathf.Abs(dz) / rz;
            float norm = Mathf.Pow(Mathf.Pow(nx, 2.5f) + Mathf.Pow(nz, 2.5f), 0.4f);
            float avgR = Mathf.Lerp(rz, rx, nx / (nx + nz + 0.0001f));
            return (norm - 1f) * avgR;
        }

        public static bool IsInsideIsland(float x, float z, float margin = 0f)
        {
            return SignedDistanceToCoast(x, z) <= -margin;
        }

        /// <summary>
        /// True when a road/building/sign point sits strictly on dry buildable island land
        /// (safely inside the rounded coastline and outside the Göksu Strait).
        /// </summary>
        public static bool IsInsideBuildArea(float x, float z)
        {
            return SignedDistanceToCoast(x, z) <= -30f;
        }

        /// <summary>
        /// Returns a world-space point on the rounded organic island coastline at polar angle <paramref name="ang"/>,
        /// shifted outward (+) or inward (-) by <paramref name="offsetMeters"/>.
        /// </summary>
        public static Vector2 CoastPointAtAngle(float ang, float offsetMeters = 0f)
        {
            float organic = Mathf.Sin(ang * 3f + 0.4f) * 9f + Mathf.Cos(ang * 5f - 0.7f) * 5f;
            float rx = RadiusX + organic;
            float rz = RadiusZ + organic * 0.65f;
            float ca = Mathf.Cos(ang);
            float sa = Mathf.Sin(ang);
            // Exact point on superellipse |x/rx|^2.5 + |z/rz|^2.5 = 1 along ray (ca, sa)
            float denom = Mathf.Pow(Mathf.Pow(Mathf.Abs(ca) / rx, 2.5f) + Mathf.Pow(Mathf.Abs(sa) / rz, 2.5f), 0.4f);
            float dist = denom > 1e-6f ? (1f / denom) : rz;
            float r = Mathf.Max(20f, dist + offsetMeters);
            return new Vector2(CenterX + ca * r, CenterZ + sa * r);
        }

        /// <summary>
        /// Called by WaterZone.TrySampleWater so swimming works seamlessly along every curve of the rounded ocean.
        /// </summary>
        public static bool TrySampleOceanWater(Vector3 worldPos, out float surfaceY, out float floorY)
        {
            if (Instance != null &&
                SignedDistanceToCoast(worldPos.x, worldPos.z) > -2f &&
                worldPos.y <= OceanSurfaceY + 0.12f &&
                worldPos.y >= (OurWorld.Diving.DiveReef.Contains(worldPos.x, worldPos.z) ? OurWorld.Diving.DiveReef.FloorAt(worldPos.x, worldPos.z) - 3f : OceanFloorY - 0.6f))
            {
                surfaceY = OceanSurfaceY;
                floorY = OurWorld.Diving.DiveReef.FloorAt(worldPos.x, worldPos.z);
                return true;
            }
            surfaceY = 0f;
            floorY = 0f;
            return false;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            InitMaterials();
            BuildRoundedIslandCoastAndBeaches();
            BuildEndlessRadialOcean();
            BuildNortheastCapeLighthouse();
            BuildDesertedOceanRocksAndBuoys();

            Camera cam = Camera.main;
            if (cam != null && cam.farClipPlane < 1850f)
            {
                cam.farClipPlane = 1850f;
            }
        }

        private void OnDestroy()
        {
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

            if (_lighthouseBeacon != null)
            {
                _lighthouseBeacon.Rotate(0f, 38f * dt, 0f, Space.Self);
            }

            float now = Time.time;
            for (int i = 0; i < _buoys.Count; i++)
            {
                var b = _buoys[i];
                if (b.tr == null) continue;
                Vector3 p = b.tr.position;
                p.y = b.baseY + Mathf.Sin(now * 1.65f + b.phase) * 0.14f;
                b.tr.position = p;
                b.tr.rotation = Quaternion.Euler(
                    Mathf.Sin(now * 1.2f + b.phase) * 6f,
                    b.phase * 40f,
                    Mathf.Cos(now * 1.1f + b.phase) * 5f);
            }

            // Gentle open-ocean current guard so players never swim endlessly past the horizon
            _guardTimer -= dt;
            if (_guardTimer <= 0f)
            {
                _guardTimer = 0.45f;
                PlayerModeController mode = PlayerModeController.Instance;
                if (mode == null) return;

                Vector3 pos = mode.ActiveWorldPosition;
                float sd = SignedDistanceToCoast(pos.x, pos.z);
                if (sd > MaxSwimOffshore && !OurWorld.Diving.DiveReef.Contains(pos.x, pos.z))
                {
                    Transform activeRoot = mode.IsDriving && mode.CurrentVehicle != null
                        ? mode.CurrentVehicle.transform
                        : (mode.CurrentBicycle != null ? mode.CurrentBicycle.transform
                        : (mode.FootController != null ? mode.FootController.transform : mode.transform));
                    if (activeRoot != null)
                    {
                        float ang = Mathf.Atan2(pos.z - CenterZ, pos.x - CenterX);
                        Vector2 safe2D = CoastPointAtAngle(ang, MaxSwimOffshore - 10f);
                        Vector3 safePos = new Vector3(safe2D.x, pos.y, safe2D.y);

                        CharacterController cc = activeRoot.GetComponent<CharacterController>();
                        if (cc != null)
                        {
                            cc.enabled = false;
                            activeRoot.position = safePos;
                            cc.enabled = true;
                        }
                        else
                        {
                            activeRoot.position = safePos;
                        }
                    }

                    if (now >= _toastCooldownUntil)
                    {
                        _toastCooldownUntil = now + 5f;
                        mode.RaiseStatusMessage(En
                            ? "🌊 Strong open-ocean currents push you back toward the island!"
                            : "🌊 Açık okyanus akıntısı çok güçlü — adaya geri sürükleniyorsun!");
                    }
                }
            }
        }

        // =====================================================================
        // MATERIALS (100% shared existing PBR textures -> 0 extra MB!)
        // =====================================================================
        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _detailShader = Resources.Load<Shader>("LakeDetails") ?? _litShader;

            Shader oceanShader = Resources.Load<Shader>("IslandOceanSurface") ?? Resources.Load<Shader>("BosphorusSurface");
            if (oceanShader != null)
            {
                _oceanMat = new Material(oceanShader) { name = "MAT_DesertedIslandOcean" };
                _oceanMat.SetTexture("_Waves", BuildOceanSlopes());
                _owned.Add(_oceanMat);
            }
            else
            {
                _oceanMat = MakeLitMat("MAT_DesertedIslandOcean", new Color(0.015f, 0.075f, 0.145f, 0.96f), 0.92f, null, Vector2.one);
            }

            _seabedMat     = MakeLitMat("MAT_OceanSeabed",   new Color(0.014f, 0.035f, 0.064f), 0.08f, null, Vector2.one);
            _grassCoastMat = MakeLitMat("MAT_IslandCoastGrass", new Color(0.56f, 0.66f, 0.44f), 0.12f,
                "ph_grass_albedo", Vector2.one, "ph_grass_normal", 0.45f);
            _sandBeachMat  = MakeLitMat("MAT_IslandBeach",   new Color(0.84f, 0.77f, 0.61f), 0.14f,
                "ph_sand_albedo", Vector2.one, "ph_sand_normal", 0.55f);
            // The scanned sand is wet soil brown; a beach is pale.
            Texture2D pale = BuildPaleSand();
            _owned.Add(pale);
            if (_sandBeachMat.HasProperty("_BaseMap")) _sandBeachMat.SetTexture("_BaseMap", pale); else _sandBeachMat.mainTexture = pale;
            Color sand = new Color(.93f, .87f, .74f);
            if (_sandBeachMat.HasProperty("_BaseColor")) _sandBeachMat.SetColor("_BaseColor", sand); else _sandBeachMat.color = sand;
            _stoneCurbMat  = MakeLitMat("MAT_IslandSeawall", new Color(0.76f, 0.73f, 0.67f), 0.20f,
                "ph_cobblestone_albedo", Vector2.one, "ph_cobblestone_normal", 0.65f);
            _woodPierMat   = MakeLitMat("MAT_IslandPierWood", new Color(0.68f, 0.52f, 0.36f), 0.18f,
                "ph_woodplanks_albedo", new Vector2(4f, 12f), "ph_woodplanks_normal", 0.55f);
            _rockMat       = MakeDetailMat("MAT_OceanBasalt", "ph_cobblestone_albedo");
            _plasterMat    = MakeDetailMat("MAT_LighthousePlaster", "facade_plaster_weathered_albedo");
            _roofMat       = MakeDetailMat("MAT_LighthouseRoof", "ph_rooftiles_albedo");
            _plainMat      = MakeDetailMat("MAT_OceanDetailPlain", null);
        }

        private Texture2D BuildOceanSlopes()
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

        // =====================================================================
        // 1. SMOOTH ROUNDED ISLAND GRASS RING + WALKABLE SLOPING SANDY BEACHES
        // =====================================================================
        private void BuildRoundedIslandCoastAndBeaches()
        {
            Transform coastRoot = new GameObject("IslandCoastline_Rounded").transform;
            coastRoot.SetParent(transform, false);

            const int segs = 128;
            var grassMesh = new SceneryMesh();
            var beachMesh = new SceneryMesh();

            for (int i = 0; i < segs; i++)
            {
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float aMid = (a0 + a1) * 0.5f;

                Vector2 midCoast = CoastPointAtAngle(aMid, 0f);
                // Keep the Göksu Strait north & south openings (X in [-745, -575]) completely open to the ocean!
                if (midCoast.x > StraitMinX - 4f && midCoast.x < StraitMaxX + 4f)
                    continue;

                // Keep Mercan Cove (X:-430..-358, Z:-416..-372) completely open to swimming!
                bool nearMercanCove = midCoast.y < 0f && midCoast.x > -445f && midCoast.x < -345f;
                float inwardDist = nearMercanCove ? 112f : 240f;

                // Outer grassy shelf bridges seamlessly from inner valley slabs to the curved coastline.
                // NOTE: Unity left-handed upward (+Y) winding for CCW angle a0 -> a1 is (in0, in1, out1, out0)!
                Vector2 gIn0  = CoastPointAtAngle(a0, -inwardDist);
                Vector2 gIn1  = CoastPointAtAngle(a1, -inwardDist);
                Vector2 gOut0 = CoastPointAtAngle(a0, -6.6f);
                Vector2 gOut1 = CoastPointAtAngle(a1, -6.6f);

                // Sit cleanly below ExpandedValleyFloor_* (top Y = -0.045m) so the 240m inland overlap ring
                // never z-fights with the island meadow slabs while still meeting the sandy beach smoothly.
                int gi0 = grassMesh.Point(new Vector3(gIn0.x,  -0.088f, gIn0.y),  Color.white, gIn0  * 0.08f);
                int gi1 = grassMesh.Point(new Vector3(gIn1.x,  -0.088f, gIn1.y),  Color.white, gIn1  * 0.08f);
                int go1 = grassMesh.Point(new Vector3(gOut1.x, -0.072f, gOut1.y), Color.white, gOut1 * 0.08f);
                int go0 = grassMesh.Point(new Vector3(gOut0.x, -0.072f, gOut0.y), Color.white, gOut0 * 0.08f);
                grassMesh.Quad(gi0, gi1, go1, go0);

                // Walkable sloping golden sandy beach from dry rim (-7m, Y=-0.02m) -> shallow surf (+18m, Y=-2.15m) -> deeper seabed shelf (+28m, Y=-5.70m)
                Vector2 bIn0   = CoastPointAtAngle(a0,  -7f);
                Vector2 bIn1   = CoastPointAtAngle(a1,  -7f);
                Vector2 bMid0  = CoastPointAtAngle(a0,   4f);
                Vector2 bMid1  = CoastPointAtAngle(a1,   4f);
                Vector2 bOut0  = CoastPointAtAngle(a0,  18f);
                Vector2 bOut1  = CoastPointAtAngle(a1,  18f);
                Vector2 bDeep0 = CoastPointAtAngle(a0,  28f);
                Vector2 bDeep1 = CoastPointAtAngle(a1,  28f);

                int bi0 = beachMesh.Point(new Vector3(bIn0.x,   -0.02f, bIn0.y),   Color.white, bIn0   * 0.14f);
                int bi1 = beachMesh.Point(new Vector3(bIn1.x,   -0.02f, bIn1.y),   Color.white, bIn1   * 0.14f);
                int bm1 = beachMesh.Point(new Vector3(bMid1.x,  -0.35f, bMid1.y),  Color.white, bMid1  * 0.14f);
                int bm0 = beachMesh.Point(new Vector3(bMid0.x,  -0.35f, bMid0.y),  Color.white, bMid0  * 0.14f);
                int bo1 = beachMesh.Point(new Vector3(bOut1.x,  -2.15f, bOut1.y),  Color.white, bOut1  * 0.14f);
                int bo0 = beachMesh.Point(new Vector3(bOut0.x,  -2.15f, bOut0.y),  Color.white, bOut0  * 0.14f);
                int bd1 = beachMesh.Point(new Vector3(bDeep1.x, -5.70f, bDeep1.y), Color.white, bDeep1 * 0.14f);
                int bd0 = beachMesh.Point(new Vector3(bDeep0.x, -5.70f, bDeep0.y), Color.white, bDeep0 * 0.14f);

                beachMesh.Quad(bi0, bi1, bm1, bm0);
                beachMesh.Quad(bm0, bm1, bo1, bo0);
                beachMesh.Quad(bo0, bo1, bd1, bd0);
            }

            // The drawn meshes are not readable on a phone, so the ground needs its own collision copy.
            Mesh grassGround = grassMesh.CopySurface(0, 0), beachGround = beachMesh.CopySurface(0, 0);
            _owned.Add(grassGround); _owned.Add(beachGround);
            CommitGround(coastRoot, "Island_RoundedCoastGrass", grassMesh, _grassCoastMat, grassGround);

            CommitGround(coastRoot, "Island_RoundedSandyBeach", beachMesh, _sandBeachMat, beachGround);

            // Two scenic wooden coastal jetties jutting straight out into the deserted ocean (East & North)
            Vector2 eastCoast = CoastPointAtAngle(0.0f, 10f);
            BuildWoodenOceanPier(coastRoot, "EastOceanPier", new Vector3(eastCoast.x, 0.42f, eastCoast.y), new Vector3(28f, 0.28f, 4.4f), alongX: true);
            Vector2 northCoast = CoastPointAtAngle(Mathf.PI * 0.5f, 10f);
            BuildWoodenOceanPier(coastRoot, "NorthOceanPier", new Vector3(northCoast.x, 0.42f, northCoast.y), new Vector3(4.4f, 0.28f, 28f), alongX: false);
        }

        // =====================================================================
        // 2. SEAMLESS 360-DEGREE RADIAL ENDLESS OCEAN + DEEP SEABED
        // =====================================================================
        private void BuildEndlessRadialOcean()
        {
            Transform oceanRoot = new GameObject("DesertedOcean_360").transform;
            oceanRoot.SetParent(transform, false);

            // Radial ocean sheet hugging the exact rounded island coastline (-4m inside surf) out to +4,200m
            // Concentrate vertices in the moving surf. The distant sheet stays flat.
            const int segs = 768;
            float[] ringOffsets = { -4f, 0f, 3f, 6f, 9f, 12f, 16f, 20f, 24f, 28f, 32f, 36f,
                41f, 46f, 51f, 56f, 61f, 66f, 72f, 78f, 84f, 90f, 96f, 102f, 110f, 118f,
                126f, 134f, 142f, 152f, 164f, 178f, 194f, 216f, 250f, 600f, 1200f, 2300f, OceanExtent };

            var oceanMesh = new SceneryMesh();
            int[,] grid = new int[segs + 1, ringOffsets.Length];
            for (int r = 0; r < ringOffsets.Length; r++)
            {
                float off = ringOffsets[r];
                for (int i = 0; i <= segs; i++)
                {
                    float a = ((i % segs) / (float)segs) * Mathf.PI * 2f;
                    Vector2 p = CoastPointAtAngle(a, off);
                    grid[i, r] = oceanMesh.Point(new Vector3(p.x, OceanSurfaceY, p.y), Color.white, new Vector2(i / (float)segs, r / (float)(ringOffsets.Length - 1)));
                }
            }
            for (int r = 0; r < ringOffsets.Length - 1; r++)
            for (int i = 0; i < segs; i++)
            {
                // Upward (+Y) winding for CCW angle i -> i+1
                oceanMesh.Quad(grid[i, r], grid[i + 1, r], grid[i + 1, r + 1], grid[i, r + 1]);
            }

            // Connect Göksu Strait north & south mouths (Z: +435..+565 and -565..-435) seamlessly to the outer ocean
            AddOceanPatch(oceanMesh, StraitMinX - 4f, StraitMaxX + 4f,  435f,  565f);
            AddOceanPatch(oceanMesh, StraitMinX - 4f, StraitMaxX + 4f, -565f, -435f);

            GameObject waterGo = CommitMesh(oceanRoot, "Ocean_Endless360", oceanMesh, _oceanMat);
            var mr = waterGo.GetComponent<MeshRenderer>();
            if (mr != null) mr.receiveShadows = false;

            // Deep dark seabed + BoxCollider covering the entire ocean basin (top at Y = -3.15m)
            // Four slabs around Atlas AVM's B1 garage (floor -4.6 m): one slab ran through the garage 1.4 m above its floor.
            float bedX0 = CenterX - (RadiusX + OceanExtent) * 1.05f, bedX1 = CenterX + (RadiusX + OceanExtent) * 1.05f;
            float bedZ0 = CenterZ - (RadiusZ + OceanExtent) * 1.05f, bedZ1 = CenterZ + (RadiusZ + OceanExtent) * 1.05f;
            const float holeX0 = -135f, holeX1 = -90f, holeZ0 = -51.5f, holeZ1 = -16.5f;
            AddSeabed(oceanRoot, bedX0, bedX1, bedZ0, holeZ0);
            AddSeabed(oceanRoot, bedX0, bedX1, holeZ1, bedZ1);
            AddSeabed(oceanRoot, bedX0, holeX0, holeZ0, holeZ1);
            AddSeabed(oceanRoot, holeX1, bedX1, holeZ0, holeZ1);
        }

        private static Texture2D BuildPaleSand()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, true) { name = "BeachSandPale", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color32[n * n];
            var rng = new System.Random(5);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // Whole waves only, so that the tile repeats without a seam.
                    float u = x * Mathf.PI * 2f / n, v = y * Mathf.PI * 2f / n;
                    float soft = Mathf.Sin(u * 2f + Mathf.Sin(v * 3f)) * Mathf.Sin(v * 2f + Mathf.Sin(u) * 1.4f) * .035f + Mathf.Sin(u * 5f + v * 4f + Mathf.Sin(v * 2f) * 2f) * .018f;
                    float l = .90f + soft + ((float)rng.NextDouble() - .5f) * .13f;
                    if (rng.Next(170) == 0) l -= .22f;
                    px[y * n + x] = new Color(l, l * .915f, l * .745f);
                }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private readonly System.Collections.Generic.List<MeshRenderer> _beds = new System.Collections.Generic.List<MeshRenderer>();

        /// <summary>From above the bed only darkens the water; a diver sees it as sand (null puts the dark one back).</summary>
        public void ShowBed(Material sand)
        {
            foreach (MeshRenderer r in _beds) if (r != null) r.sharedMaterial = sand != null ? sand : _seabedMat;
        }

        private void AddSeabed(Transform oceanRoot, float x0, float x1, float z0, float z1)
        {
            // Carve out the Bosphorus Strait (-745..-575, -440..+440) so DiveReef's sculpted bathymetry (-1.85..-14.2m) has no flat -3.15m ceiling/floor cutting across it.
            {
                const float bx0 = StraitMinX, bx1 = StraitMaxX, bz0 = -440f, bz1 = 440f;
                if (x1 > bx0 && x0 < bx1 && z1 > bz0 && z0 < bz1)
                {
                    if (x0 < bx0) AddSeabed(oceanRoot, x0, bx0, z0, z1);
                    if (x1 > bx1) AddSeabed(oceanRoot, bx1, x1, z0, z1);
                    float mx0 = Mathf.Max(x0, bx0), mx1 = Mathf.Min(x1, bx1);
                    if (z0 < bz0) AddSeabed(oceanRoot, mx0, mx1, z0, bz0);
                    if (z1 > bz1) AddSeabed(oceanRoot, mx0, mx1, bz1, z1);
                    return;
                }
            }
            // The dive sites have their own deep floor: lay the flat bed around them.
            foreach (Rect hole in OurWorld.Diving.SeaWrecks.Holes)
            {
                float rx0 = hole.xMin, rx1 = hole.xMax, rz0 = hole.yMin, rz1 = hole.yMax;
                if (x1 <= rx0 || x0 >= rx1 || z1 <= rz0 || z0 >= rz1) continue;
                if (x0 < rx0) AddSeabed(oceanRoot, x0, rx0, z0, z1);
                if (x1 > rx1) AddSeabed(oceanRoot, rx1, x1, z0, z1);
                float mx0 = Mathf.Max(x0, rx0), mx1 = Mathf.Min(x1, rx1);
                if (z0 < rz0) AddSeabed(oceanRoot, mx0, mx1, z0, rz0);
                if (z1 > rz1) AddSeabed(oceanRoot, mx0, mx1, rz1, z1);
                return;
            }
            GameObject bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "Ocean_EndlessSeabed";
            bed.transform.SetParent(oceanRoot, false);
            bed.transform.position = new Vector3((x0 + x1) * 0.5f, OceanFloorY - 0.25f, (z0 + z1) * 0.5f);
            bed.transform.localScale = new Vector3(x1 - x0, 0.5f, z1 - z0);
            var bedR = bed.GetComponent<MeshRenderer>();
            // Only its top is ever seen; the colour is for the divers' material.
            var top = new Mesh { name = "SeabedTop" };
            top.vertices = new[] { new Vector3(-.5f, .5f, -.5f), new Vector3(-.5f, .5f, .5f), new Vector3(.5f, .5f, .5f), new Vector3(.5f, .5f, -.5f) };
            top.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            top.uv = new Vector2[4];
            Color bedSand = new Color(.30f, .27f, .20f);
            top.colors = new[] { bedSand, bedSand, bedSand, bedSand };
            top.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            top.UploadMeshData(true);
            _owned.Add(top);
            bed.GetComponent<MeshFilter>().sharedMesh = top;
            _beds.Add(bedR);
            bedR.sharedMaterial = _seabedMat;
            bedR.shadowCastingMode = ShadowCastingMode.Off;
            bedR.receiveShadows = false;
        }

        private static void AddOceanPatch(SceneryMesh sm, float x0, float x1, float z0, float z1)
        {
            int p0 = sm.Point(new Vector3(x0, OceanSurfaceY, z0), Color.white, new Vector2(0, 0));
            int p1 = sm.Point(new Vector3(x0, OceanSurfaceY, z1), Color.white, new Vector2(0, 1));
            int p2 = sm.Point(new Vector3(x1, OceanSurfaceY, z1), Color.white, new Vector2(1, 1));
            int p3 = sm.Point(new Vector3(x1, OceanSurfaceY, z0), Color.white, new Vector2(1, 0));
            sm.Quad(p0, p1, p2, p3);
        }

        private void BuildWoodenOceanPier(Transform parent, string name, Vector3 deckCenter, Vector3 deckSize, bool alongX)
        {
            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = name + "_Deck";
            deck.transform.SetParent(parent, false);
            deck.transform.position = deckCenter;
            deck.transform.localScale = deckSize;
            var r = deck.GetComponent<MeshRenderer>();
            r.sharedMaterial = _woodPierMat;
            r.shadowCastingMode = ShadowCastingMode.Off;

            var pilings = new SceneryMesh();
            Color darkTimber = new Color(0.32f, 0.22f, 0.14f);
            float span = alongX ? deckSize.x : deckSize.z;
            const int pairs = 6;
            for (int i = 0; i <= pairs; i++)
            {
                float t = (i / (float)pairs) - 0.5f;
                float offset = t * (span - 1.4f);
                Vector3 sideA = alongX
                    ? deckCenter + new Vector3(offset, 0f, -deckSize.z * 0.44f)
                    : deckCenter + new Vector3(-deckSize.x * 0.44f, 0f, offset);
                Vector3 sideB = alongX
                    ? deckCenter + new Vector3(offset, 0f,  deckSize.z * 0.44f)
                    : deckCenter + new Vector3( deckSize.x * 0.44f, 0f, offset);
                pilings.Tube(new Vector3(sideA.x, OceanFloorY, sideA.z), new Vector3(sideA.x, deckCenter.y + 0.72f, sideA.z), 0.16f, darkTimber, 6);
                pilings.Tube(new Vector3(sideB.x, OceanFloorY, sideB.z), new Vector3(sideB.x, deckCenter.y + 0.72f, sideB.z), 0.16f, darkTimber, 6);
            }
            CommitMesh(parent, name + "_Pilings", pilings, _woodPierMat);
        }

        // =====================================================================
        // 3. NORTHEAST CAPE COASTAL LIGHTHOUSE (placed on curved NE headland)
        // =====================================================================
        private void BuildNortheastCapeLighthouse()
        {
            Transform lhRoot = new GameObject("Island_NECapeLighthouse").transform;
            lhRoot.SetParent(transform, false);
            Vector2 cape = CoastPointAtAngle(0.56f, -24f);
            Vector3 c = new Vector3(cape.x, 0f, cape.y);

            const float grow = 1.72f; // the kit lighthouse is 16.1 m tall, this cape needs a tall one
            WorldKit.Place("Land_Lighthouse", lhRoot, c, Quaternion.identity, Vector3.one * grow);
            WorldKit.Place("Sea_Keeper", lhRoot, c + new Vector3(-9.6f, 0f, -1f));

            GameObject colGo = new GameObject("Lighthouse_Collider");
            colGo.transform.SetParent(lhRoot, false);
            colGo.transform.position = c + new Vector3(0f, 12f, 0f);
            var bc = colGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(6.8f, 24f, 6.8f);

            var beaconGo = new GameObject("Lighthouse_BeaconPivot");
            beaconGo.transform.SetParent(lhRoot, false);
            beaconGo.transform.position = c + new Vector3(0f, 23.5f, 0f);
            var bMesh = new SceneryMesh();
            bMesh.Box(Vector3.zero, new Vector3(0.7f, 0.7f, 1.4f), new Color(1.0f, 0.88f, 0.42f));
            CommitMesh(beaconGo.transform, "BeaconGlow", bMesh, _plainMat);
            _lighthouseBeacon = beaconGo.transform;
        }

        // =====================================================================
        // 4. DESERTED OCEAN BASALT SEA ROCKS & BOBBING NAVIGATION BUOYS
        // =====================================================================
        private void BuildDesertedOceanRocksAndBuoys()
        {
            Transform atmRoot = new GameObject("DesertedOcean_SeaRocksAndBuoys").transform;
            atmRoot.SetParent(transform, false);

            var rocks = new SceneryMesh();
            Color basaltDark  = new Color(0.56f, 0.53f, 0.49f);

            var rng = new System.Random(1453);
            for (int i = 0; i < 16; i++)
            {
                float ang = (i / 16f) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.2 - 0.1);
                float off = 75f + (float)rng.NextDouble() * 220f;
                Vector2 rp = CoastPointAtAngle(ang, off);
                float r = 11f + (float)rng.NextDouble() * 13f;
                float h = 9f + (float)rng.NextDouble() * 12f;
                if (OurWorld.Diving.SeaWrecks.NearYard(rp.x, rp.y, r + 12f)) continue;      // a rock would stand on the wreck

                float foot = OurWorld.Diving.DiveReef.Contains(rp.x, rp.y) ? -42f : OceanFloorY;
                if (foot < OceanFloorY) OurWorld.Diving.DiveReef.SeaStacks.Add(new Vector4(rp.x, foot, rp.y, r));
                if (foot < OceanFloorY) AddTaperedCylinder(rocks, new Vector3(rp.x, foot, rp.y), r * 1.12f, r, OceanFloorY - foot, basaltDark, 18);
                Vector3 basePos = new Vector3(rp.x, OceanFloorY, rp.y);
                // Under water a plain cone is enough; what shows above the surface is a modelled islet.
                AddTaperedCylinder(rocks, basePos, r, r * 0.8f, OceanSurfaceY - OceanFloorY - 0.3f, basaltDark, 18);
                WorldKit.Place("Nat_Islet", atmRoot, new Vector3(rp.x, OceanSurfaceY - 0.4f, rp.y), Quaternion.Euler(0f, i * 67f, 0f), new Vector3(r / 14f, h / 10f, r / 14f), shadows: false);
            }
            CommitMesh(atmRoot, "Ocean_BasaltSeaRocks", rocks, _rockMat);

            // Six round the island, then one over every wreck so it can be found from the air side.
            for (int i = 0; i < 6 + OurWorld.Diving.SeaWrecks.Yards.Length; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f + 0.3f;
                Vector2 bp = i < 6 ? CoastPointAtAngle(ang, 62f) : OurWorld.Diving.SeaWrecks.Yards[i - 6].Buoy;
                var bRoot = new GameObject($"OceanBuoy_{i:00}");
                bRoot.transform.SetParent(atmRoot, false);
                bRoot.transform.position = new Vector3(bp.x, OceanSurfaceY, bp.y);

                WorldKit.Place("Sea_Buoy", bRoot.transform, Vector3.zero, 0f, WorldKit.Accent(i % 2 == 0 ? 0 : 2));

                _buoys.Add((bRoot.transform, OceanSurfaceY, i * 1.17f));
            }
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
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
                    t.filterMode = FilterMode.Trilinear;
                    if (t.anisoLevel < 9) t.anisoLevel = 9;
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", tiling); }
                    if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", tiling); }
                }
            }
            if (!string.IsNullOrEmpty(normalTexName))
            {
                Texture2D n = Resources.Load<Texture2D>("OurWorldTheme/Textures/" + normalTexName);
                if (n != null && m.HasProperty("_BumpMap"))
                {
                    n.filterMode = FilterMode.Trilinear;
                    if (n.anisoLevel < 9) n.anisoLevel = 9;
                    if (n.mipMapBias < 0.22f) n.mipMapBias = 0.25f;
                    m.SetTexture("_BumpMap", n);
                    m.SetTextureScale("_BumpMap", tiling);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", Mathf.Min(bumpScale, 0.38f));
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

        private void CommitGround(Transform parent, string name, SceneryMesh sm, Material mat, Mesh ground)
        {
            var filter = CommitMesh(parent, name, sm, mat).GetComponent<MeshFilter>();
            Mesh drawn = filter.sharedMesh;
            filter.sharedMesh = ground; // a new MeshCollider takes the mesh of the filter
            filter.gameObject.AddComponent<MeshCollider>().sharedMesh = ground;
            filter.sharedMesh = drawn;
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

        private static void AddTaperedCylinder(SceneryMesh sm, Vector3 baseCenter, float bottomR, float topR, float height, Color col, int sides)
        {
            Vector3 topCenter = baseCenter + Vector3.up * height;
            float step = (Mathf.PI * 2f) / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0);
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);

                Vector3 b0 = baseCenter + new Vector3(c0 * bottomR, 0f, s0 * bottomR);
                Vector3 b1 = baseCenter + new Vector3(c1 * bottomR, 0f, s1 * bottomR);
                Vector3 t0 = topCenter  + new Vector3(c0 * topR,    0f, s0 * topR);
                Vector3 t1 = topCenter  + new Vector3(c1 * topR,    0f, s1 * topR);

                sm.Face(b1, b0, t0, t1, col);
                if (topR > 0.05f)
                {
                    sm.Face(topCenter, t1, t0, topCenter, col);
                }
            }
        }

        private static void AddHipRoof(SceneryMesh roof, Vector3 baseCenter, float w, float d, float h, Color col)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            float rw = Mathf.Max(0.3f, hw - h * 0.72f);
            float rd = Mathf.Max(0.3f, hd - h * 0.72f);
            Vector3 b0 = baseCenter + new Vector3(-hw, 0f, -hd);
            Vector3 b1 = baseCenter + new Vector3( hw, 0f, -hd);
            Vector3 b2 = baseCenter + new Vector3( hw, 0f,  hd);
            Vector3 b3 = baseCenter + new Vector3(-hw, 0f,  hd);
            Vector3 t0 = baseCenter + new Vector3(-rw, h, -rd);
            Vector3 t1 = baseCenter + new Vector3( rw, h, -rd);
            Vector3 t2 = baseCenter + new Vector3( rw, h,  rd);
            Vector3 t3 = baseCenter + new Vector3(-rw, h,  rd);
            roof.Face(b0, b1, t1, t0, col);
            roof.Face(b1, b2, t2, t1, col);
            roof.Face(b2, b3, t3, t2, col);
            roof.Face(b3, b0, t0, t3, col);
            roof.Face(t0, t1, t2, t3, col);
        }
    }
}
