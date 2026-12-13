using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Spreads LakeScenery / Atlaspark-grade handcrafted Istanbul architecture & street dressing
    /// across ALL 6 major districts of Sultanbeyli using batched SceneryMesh + GRIDROAM/LakeDetails:
    ///   1. Saat Kulesi Meydanı (0, 136)       — Cobblestone ring, timber pergolas, wrought-iron benches, flowerbeds
    ///   2. Hamidiye Parkı (-18, 68)           — Octagonal stone fountain, festoon pergola, wrought-iron railings, flowers
    ///   3. Selman Sokağı (-46..+42, ±5.2)     — Cast-iron bollards, shopfront awnings, timber planters with wildflowers
    ///   4. Battalgazi Semt Pazarı (-176,-174) — 8 authentic striped Turkish bazaar stalls with wooden produce crates
    ///   5. Kent Meydanı (172, 184)            — Travertine planters, shade arbors, promenade benches & boulevard lamps
    ///   6. Hasanpaşa & M5 Metro (-168,188 / -6,266) — Steel-timber metro pergolas, planter beds & bollard lights
    ///
    /// Mobile 60 FPS design: each district is batched into 4 draw calls with UploadMeshData(true),
    /// ShadowCastingMode.Off, 0 extra PointLights, 0 B extra asset size, and per-district 115m distance culling!
    /// </summary>
    public sealed class CityDistrictScenery : MonoBehaviour
    {
        public static CityDistrictScenery Instance { get; private set; }

        private sealed class DistrictZone
        {
            public string Name;
            public Vector3 Center;
            public float CullDistSq;
            public GameObject Root;
        }

        private readonly List<DistrictZone> _zones = new(6);
        private readonly List<Object> _owned = new(48);
        private readonly System.Random _rng = new(3453);
        private float _cullTimer;

        private static readonly Vector3 Up = Vector3.up, X = Vector3.right, Z = Vector3.forward;
        private static readonly Color Iron = new(0.15f, 0.17f, 0.20f);
        private static readonly Color GoldBand = new(0.96f, 0.78f, 0.18f);
        private static readonly Color WarmGlow = new(1.0f, 0.90f, 0.64f);
        private static readonly Color WoodWarm = new(0.82f, 0.62f, 0.42f);
        private static readonly Color WoodDark = new(0.42f, 0.31f, 0.22f);
        private static readonly Color StoneCream = new(0.86f, 0.84f, 0.78f);
        private static readonly Color StoneDark = new(0.56f, 0.57f, 0.58f);
        private static readonly Color WaterBlue = new(0.22f, 0.68f, 0.78f);

        private Texture2D _woodTex;
        private Texture2D _stoneTex;
        private Texture2D _fabricTex;
        private Shader _detailShader;

        private float Range(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());
        private static Vector3 Radial(float a) => X * Mathf.Cos(a) + Z * Mathf.Sin(a);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_CityDistrictScenery");
            go.AddComponent<CityDistrictScenery>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _woodTex = Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_woodplanks_albedo");
            _stoneTex = Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_cobblestone_albedo");
            _fabricTex = Resources.Load<Texture2D>("OurWorldTheme/Textures/fabric_linen_albedo");
            _detailShader = Resources.Load<Shader>("LakeDetails") ?? Shader.Find("Universal Render Pipeline/Lit");

            BuildSaatKulesiSquare();
            BuildHamidiyePark();
            BuildSelmanStreetCraft();
            BuildBattalgaziBazaar();
            BuildKentMeydani();
            BuildHasanpasaAndMetro();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            _cullTimer -= Time.deltaTime;
            if (_cullTimer > 0f) return;
            _cullTimer = 0.6f;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            Vector3 p = mode.ActiveWorldPosition;

            for (int i = 0; i < _zones.Count; i++)
            {
                DistrictZone z = _zones[i];
                if (z.Root == null) continue;
                bool show = (p - z.Center).sqrMagnitude <= z.CullDistSq;
                if (z.Root.activeSelf != show) z.Root.SetActive(show);
            }
        }

        // =====================================================================
        // 1. SAAT KULESİ MEYDANI (0, 0, 136)
        // =====================================================================
        private void BuildSaatKulesiSquare()
        {
            var (root, timber, stone, iron, foliage) = BeginZone("SaatKulesiMeydani", new Vector3(0f, 0f, 136f), 115f);
            Vector3 c = new(0f, 0.04f, 136f);

            // Ornamental cobblestone ring + 4 corner timber shade pergolas + benches + classical iron lamps
            for (int i = 0; i < 32; i++)
            {
                float a = i * (Mathf.PI * 2f / 32f);
                Vector3 sp = c + Radial(a) * 10.5f;
                StoneBlock(stone, sp, 0.62f, 0.42f, 0.07f, StoneCream * Range(0.86f, 1.05f));
            }

            Vector3[] corners =
            {
                c + new Vector3(-13.5f, 0f, -11.5f),
                c + new Vector3( 13.5f, 0f, -11.5f),
                c + new Vector3(-13.5f, 0f,  11.5f),
                c + new Vector3( 13.5f, 0f,  11.5f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                AddPergola(timber, stone, iron, corners[i], 4.2f, 3.0f, 2.85f);
                AddBench(timber, iron, corners[i] + new Vector3(0f, 0f, i < 2 ? 0.5f : -0.5f), i < 2 ? 0f : 180f);
                AddPlanterWithFlowers(stone, foliage, corners[i] + new Vector3(i % 2 == 0 ? 2.8f : -2.8f, 0f, 0f), 1.5f, 0.9f);
                AddClassicLamp(iron, corners[i] + new Vector3(i % 2 == 0 ? 3.6f : -3.6f, 0f, i < 2 ? 2.4f : -2.4f));
            }
            FinishZone(root, timber, stone, iron, foliage);
        }

        // =====================================================================
        // 2. HAMİDİYE PARKI & ÇAY BAHÇESİ (-18, 0, 68)
        // =====================================================================
        private void BuildHamidiyePark()
        {
            var (root, timber, stone, iron, foliage) = BeginZone("HamidiyeParki", new Vector3(-18f, 0f, 68f), 115f);
            Vector3 c = new(-18f, 0.04f, 68f);

            // Tiered Octagonal Anatolian Stone Fountain at park centerpiece
            AddStoneFountain(stone, iron, foliage, c + new Vector3(0f, 0f, 4.5f));

            // Cozy Tea Garden Pergola with warm hanging festoon bulbs
            Vector3 teaCenter = c + new Vector3(-7.5f, 0f, -4.5f);
            AddPergola(timber, stone, iron, teaCenter, 5.6f, 4.0f, 2.9f);
            AddFestoonString(iron, teaCenter + new Vector3(-2.6f, 2.68f, -1.8f), teaCenter + new Vector3(2.6f, 2.68f, 1.8f), 7);
            AddFestoonString(iron, teaCenter + new Vector3(-2.6f, 2.68f,  1.8f), teaCenter + new Vector3(2.6f, 2.68f, -1.8f), 7);

            // Park benches, classical lamps & blooming meadow borders
            for (int i = 0; i < 4; i++)
            {
                float a = i * (Mathf.PI * 0.5f) + 0.4f;
                Vector3 bp = c + new Vector3(0f, 0f, 4.5f) + Radial(a) * 6.2f;
                AddBench(timber, iron, bp, Mathf.Rad2Deg * (-a) - 90f);
                AddClassicLamp(iron, bp + Radial(a + 0.35f) * 2.2f);
            }
            for (int f = 0; f < 14; f++)
            {
                float a = f * (Mathf.PI * 2f / 14f);
                AddFlowerTuft(foliage, c + new Vector3(0f, 0f, 4.5f) + Radial(a) * Range(7.8f, 11.2f), crimson: f % 2 == 0);
            }
            FinishZone(root, timber, stone, iron, foliage);
        }

        // =====================================================================
        // 3. SELMAN SOKAĞI & MAHALLE ÇARŞISI (-46..+42, 0, ±5.2)
        // =====================================================================
        private void BuildSelmanStreetCraft()
        {
            var (root, timber, stone, iron, foliage) = BeginZone("SelmanSokagi", new Vector3(-4f, 0f, 0f), 115f);

            // Cast-iron Istanbul sidewalk bollards with reflective yellow bands (keep crosswalk x=36..41 clear!)
            for (float x = -46f; x <= 32f; x += 6.5f)
            {
                if (Mathf.Abs(x - 10.8f) < 3.5f || Mathf.Abs(x + 6.0f) < 3.5f) continue; // keep ATM & driveway entries clear
                AddIstanbulBollard(iron, new Vector3(x, 0.04f,  3.95f));
                AddIstanbulBollard(iron, new Vector3(x, 0.04f, -3.95f));
            }

            // Wooden street flower planters outside home street & neighborhood shops
            Vector3[] planters =
            {
                new(-44f, 0.04f,  5.6f), new(-28f, 0.04f,  5.6f), new(-12f, 0.04f,  5.6f),
                new(  4f, 0.04f,  5.6f), new( 22f, 0.04f,  5.6f), new( 32f, 0.04f,  5.6f),
                new(-36f, 0.04f, -5.6f), new(-18f, 0.04f, -5.6f), new( 18f, 0.04f, -5.6f)
            };
            for (int i = 0; i < planters.Length; i++)
            {
                AddPlanterWithFlowers(stone, foliage, planters[i], 1.45f, 0.68f);
            }

            // Traditional Turkish striped shopfront awnings along south & north shopfronts
            AddShopAwning(iron, foliage, new Vector3( 24.5f, 2.95f, -6.2f), 5.2f, 1.45f, facingNorth: true,  new Color(0.84f, 0.18f, 0.16f));
            AddShopAwning(iron, foliage, new Vector3( -8.5f, 2.95f, -6.2f), 4.8f, 1.45f, facingNorth: true,  new Color(0.12f, 0.56f, 0.62f));
            AddShopAwning(iron, foliage, new Vector3( 16.0f, 2.95f,  6.2f), 4.8f, 1.45f, facingNorth: false, new Color(0.18f, 0.48f, 0.28f));

            FinishZone(root, timber, stone, iron, foliage);
        }

        // =====================================================================
        // 4. BATTALGAZİ SEMT PAZARI (-176, 0, -174)
        // =====================================================================
        private void BuildBattalgaziBazaar()
        {
            var (root, timber, stone, iron, foliage) = BeginZone("BattalgaziSemtPazari", new Vector3(-176f, 0f, -174f), 120f);
            Color[] canopyPalette =
            {
                new(0.88f, 0.22f, 0.18f),
                new(0.14f, 0.62f, 0.68f),
                new(0.94f, 0.68f, 0.14f),
                new(0.20f, 0.58f, 0.30f)
            };

            // 8 handcrafted Turkish open-air street bazaar stalls in 2 parallel rows!
            for (int row = 0; row < 2; row++)
            {
                float rz = -174f + (row == 0 ? -5.8f : 5.8f);
                for (int col = 0; col < 4; col++)
                {
                    float rx = -190f + col * 8.6f;
                    AddBazaarStall(timber, iron, foliage, new Vector3(rx, 0.06f, rz), canopyPalette[(row * 4 + col) % canopyPalette.Length]);
                }
            }
            // Overhead festoon lights spanning the bazaar aisle
            for (int f = 0; f < 4; f++)
            {
                float fx = -190f + f * 8.6f;
                AddFestoonString(iron, new Vector3(fx, 2.75f, -178.2f), new Vector3(fx, 2.75f, -169.8f), 6);
            }
            FinishZone(root, timber, stone, iron, foliage);
        }

        // =====================================================================
        // 5. ABDURRAHMANGAZİ KENT MEYDANI (172, 0, 184)
        // =====================================================================
        private void BuildKentMeydani()
        {
            var (root, timber, stone, iron, foliage) = BeginZone("KentMeydani", new Vector3(172f, 0f, 184f), 120f);
            Vector3 c = new(172f, 0.08f, 184f);

            AddStoneFountain(stone, iron, foliage, c + new Vector3(4f, 0f, 6f));
            for (int i = 0; i < 4; i++)
            {
                float ox = (i % 2 == 0 ? -12f : 12f);
                float oz = (i < 2 ? -9f : 14f);
                Vector3 p = c + new Vector3(ox, 0f, oz);
                AddPergola(timber, stone, iron, p, 4.6f, 3.2f, 2.95f);
                AddBench(timber, iron, p, i < 2 ? 0f : 180f);
                AddPlanterWithFlowers(stone, foliage, p + new Vector3(i % 2 == 0 ? 3.2f : -3.2f, 0f, 0f), 1.6f, 0.9f);
                AddClassicLamp(iron, p + new Vector3(0f, 0f, i < 2 ? 2.8f : -2.8f));
            }
            FinishZone(root, timber, stone, iron, foliage);
        }

        // =====================================================================
        // 6. HASANPAŞA MİLLET PARKI & M5 METRO (-168, 188 & -6, 266)
        // =====================================================================
        private void BuildHasanpasaAndMetro()
        {
            var (rootA, tA, sA, iA, fA) = BeginZone("HasanpasaMilletParki", new Vector3(-168f, 0f, 188f), 120f);
            Vector3 hp = new(-168f, 0.08f, 188f);
            AddPergola(tA, sA, iA, hp + new Vector3(-8f, 0f, 8f), 5.2f, 3.4f, 2.9f);
            AddPergola(tA, sA, iA, hp + new Vector3( 8f, 0f, 8f), 5.2f, 3.4f, 2.9f);
            AddBench(tA, iA, hp + new Vector3(-8f, 0f, 8f), 180f);
            AddBench(tA, iA, hp + new Vector3( 8f, 0f, 8f), 180f);
            for (int k = 0; k < 10; k++)
            {
                float a = k * (Mathf.PI * 2f / 10f);
                AddFlowerTuft(fA, hp + Radial(a) * Range(10f, 15f), crimson: k % 2 == 0);
                if (k % 2 == 0) AddClassicLamp(iA, hp + Radial(a) * 12.5f);
            }
            FinishZone(rootA, tA, sA, iA, fA);

            var (rootB, tB, sB, iB, fB) = BeginZone("M5MetroMeydani", new Vector3(-6f, 0f, 266f), 115f);
            Vector3 mp = new(-6f, 0.08f, 266f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = mp + new Vector3(side * 9.5f, 0f, -4.5f);
                AddPergola(tB, sB, iB, p, 4.4f, 2.8f, 2.85f);
                AddBench(tB, iB, p, 0f);
                AddPlanterWithFlowers(sB, fB, p + new Vector3(-side * 3.1f, 0f, 0f), 1.5f, 0.85f);
                AddClassicLamp(iB, p + new Vector3(0f, 0f, 2.6f));
            }
            FinishZone(rootB, tB, sB, iB, fB);
        }

        // =====================================================================
        // HANDCRAFTED ARCHITECTURAL PRIMITIVES (SceneryMesh + Vertex AO!)
        // =====================================================================

        private void AddPergola(SceneryMesh timber, SceneryMesh stone, SceneryMesh iron, Vector3 center, float w, float d, float h)
        {
            float hx = w * 0.5f, hz = d * 0.5f;
            Vector3[] posts =
            {
                center + new Vector3(-hx, 0f, -hz), center + new Vector3(hx, 0f, -hz),
                center + new Vector3( hx, 0f,  hz), center + new Vector3(-hx, 0f, hz)
            };
            for (int i = 0; i < 4; i++)
            {
                // Stone plinth base + weathered timber post + iron cap
                stone.Box(posts[i] + Up * 0.20f, new Vector3(0.32f, 0.40f, 0.32f), StoneCream * 0.90f);
                timber.Box(posts[i] + Up * (h * 0.5f + 0.15f), new Vector3(0.15f, h - 0.30f, 0.15f), WoodDark * Range(0.92f, 1.08f));
                iron.Box(posts[i] + Up * (h + 0.02f), new Vector3(0.19f, 0.06f, 0.19f), Iron);
            }
            // Twin longitudinal perimeter beams
            timber.Box(center + new Vector3(0f, h, -hz), new Vector3(w + 0.45f, 0.16f, 0.14f), WoodWarm);
            timber.Box(center + new Vector3(0f, h,  hz), new Vector3(w + 0.45f, 0.16f, 0.14f), WoodWarm);
            // Individual slatted shade rafters across top (authentic pergola look!)
            int slats = Mathf.Clamp(Mathf.RoundToInt(w * 2.2f), 6, 12);
            for (int s = 0; s < slats; s++)
            {
                float sx = Mathf.Lerp(-hx - 0.1f, hx + 0.1f, s / (float)(slats - 1));
                timber.Box(center + new Vector3(sx, h + 0.13f, 0f), new Vector3(0.08f, 0.10f, d + 0.55f), WoodWarm * Range(0.86f, 1.10f), Range(0f, 1f));
            }
        }

        private void AddBench(SceneryMesh timber, SceneryMesh iron, Vector3 pos, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 right = rot * X;
            Vector3 fwd = rot * Z;
            // Wrought-iron end legs
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 lp = pos + right * (s * 0.72f);
                iron.Tube(lp - fwd * 0.20f, lp - fwd * 0.20f + Up * 0.46f, 0.032f, Iron, 6);
                iron.Tube(lp + fwd * 0.20f, lp + fwd * 0.20f + Up * 0.46f, 0.032f, Iron, 6);
                iron.Tube(lp - fwd * 0.22f + Up * 0.44f, lp - fwd * 0.28f + Up * 0.90f, 0.030f, Iron, 6);
            }
            // Warm wooden seat & backrest planks
            for (int p = 0; p < 3; p++)
            {
                Vector3 sp = pos + fwd * (-0.16f + p * 0.16f) + Up * 0.47f;
                timber.Tube(sp - right * 0.85f, sp + right * 0.85f, 0.038f, WoodWarm * Range(0.88f, 1.08f), 6);
            }
            for (int b = 0; b < 2; b++)
            {
                Vector3 bp = pos - fwd * (0.24f + b * 0.03f) + Up * (0.68f + b * 0.16f);
                timber.Tube(bp - right * 0.85f, bp + right * 0.85f, 0.034f, WoodWarm * Range(0.88f, 1.08f), 6);
            }
        }

        private void AddClassicLamp(SceneryMesh iron, Vector3 pos)
        {
            iron.Tube(pos, pos + Up * 0.55f, 0.105f, Iron, 8);
            iron.Tube(pos + Up * 0.55f, pos + Up * 3.85f, 0.055f, Iron, 7);
            // Ornate lantern head + warm glowing bulb core (0 PointLights!)
            iron.Tube(pos + Up * 3.85f, pos + Up * 3.96f, 0.16f, Iron, 8);
            iron.Tube(pos + Up * 3.96f, pos + Up * 4.26f, 0.13f, WarmGlow, 8);
            iron.Tube(pos + Up * 4.26f, pos + Up * 4.38f, 0.19f, Iron, 8);
        }

        private void AddIstanbulBollard(SceneryMesh iron, Vector3 pos)
        {
            iron.Tube(pos, pos + Up * 0.72f, 0.075f, Iron, 8);
            iron.Tube(pos + Up * 0.54f, pos + Up * 0.62f, 0.079f, GoldBand, 8, false);
            iron.Tube(pos + Up * 0.72f, pos + Up * 0.78f, 0.085f, Iron, 8);
        }

        private void AddPlanterWithFlowers(SceneryMesh stone, SceneryMesh foliage, Vector3 pos, float w, float d)
        {
            stone.Box(pos + Up * 0.24f, new Vector3(w, 0.48f, d), StoneCream * Range(0.88f, 1.04f));
            stone.Box(pos + Up * 0.50f, new Vector3(w + 0.08f, 0.06f, d + 0.08f), StoneDark);
            int tufts = Mathf.Clamp(Mathf.RoundToInt(w * 2.2f), 2, 4);
            for (int i = 0; i < tufts; i++)
            {
                float ox = Mathf.Lerp(-w * 0.34f, w * 0.34f, tufts == 1 ? 0.5f : i / (float)(tufts - 1));
                AddFlowerTuft(foliage, pos + new Vector3(ox, 0.48f, Range(-d * 0.18f, d * 0.18f)), crimson: i % 2 == 0);
            }
        }

        private void AddStoneFountain(SceneryMesh stone, SceneryMesh iron, SceneryMesh foliage, Vector3 pos)
        {
            // Outer octagonal stone basin rim + glistening turquoise water surface + tiered center spire
            stone.Tube(pos, pos + Up * 0.58f, 2.25f, StoneCream, 8);
            foliage.Tube(pos + Up * 0.50f, pos + Up * 0.56f, 2.02f, WaterBlue, 8);
            stone.Tube(pos + Up * 0.50f, pos + Up * 1.65f, 0.44f, StoneCream * 0.94f, 8);
            stone.Tube(pos + Up * 1.48f, pos + Up * 1.66f, 1.05f, StoneCream, 8);
            foliage.Tube(pos + Up * 1.62f, pos + Up * 1.67f, 0.88f, WaterBlue, 8);
            iron.Tube(pos + Up * 1.65f, pos + Up * 2.15f, 0.12f, Iron, 8);
        }

        private void AddShopAwning(SceneryMesh iron, SceneryMesh foliage, Vector3 pos, float w, float d, bool facingNorth, Color stripeCol)
        {
            float dirZ = facingNorth ? 1f : -1f;
            // Twin iron wall brackets
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 bp = pos + new Vector3(s * (w * 0.45f), 0f, 0f);
                iron.Tube(bp - Up * 0.42f, bp + new Vector3(0f, -0.22f, dirZ * d), 0.032f, Iron, 5);
            }
            // Alternating striped awning panels
            int stripes = 7;
            float sw = w / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float sx = -w * 0.5f + (i + 0.5f) * sw;
                Color col = (i % 2 == 0) ? stripeCol : new Color(0.96f, 0.93f, 0.86f);
                foliage.Box(pos + new Vector3(sx, -0.10f, dirZ * (d * 0.5f)), new Vector3(sw - 0.01f, 0.06f, d), col);
                foliage.Box(pos + new Vector3(sx, -0.26f, dirZ * d), new Vector3(sw - 0.01f, 0.24f, 0.04f), col * 0.90f);
            }
        }

        private void AddBazaarStall(SceneryMesh timber, SceneryMesh iron, SceneryMesh foliage, Vector3 pos, Color canopyCol)
        {
            // Galvanized tubular frame + sloped striped tent roof + wooden produce display table + crates!
            float hx = 2.6f, hz = 1.4f;
            Vector3[] posts =
            {
                pos + new Vector3(-hx, 0f, -hz), pos + new Vector3(hx, 0f, -hz),
                pos + new Vector3( hx, 0f,  hz), pos + new Vector3(-hx, 0f, hz)
            };
            for (int i = 0; i < 4; i++) iron.Tube(posts[i], posts[i] + Up * 2.55f, 0.038f, Iron, 6);
            // Striped fabric tent canopy
            for (int s = 0; s < 5; s++)
            {
                float sx = Mathf.Lerp(-hx + 0.5f, hx - 0.5f, s / 4f);
                Color c = (s % 2 == 0) ? canopyCol : new Color(0.96f, 0.94f, 0.88f);
                foliage.Box(pos + new Vector3(sx, 2.62f, 0f), new Vector3(1.06f, 0.07f, hz * 2.18f), c);
            }
            // Wooden produce counter & colorful fruit/veggie crates
            timber.Box(pos + Up * 0.82f, new Vector3(hx * 1.85f, 0.10f, 1.15f), WoodWarm);
            timber.Box(pos + new Vector3(-hx * 0.78f, 0.40f, 0f), new Vector3(0.10f, 0.80f, 1.05f), WoodDark);
            timber.Box(pos + new Vector3( hx * 0.78f, 0.40f, 0f), new Vector3(0.10f, 0.80f, 1.05f), WoodDark);
            Color[] produce = { new(0.92f, 0.22f, 0.16f), new(0.98f, 0.78f, 0.12f), new(0.28f, 0.70f, 0.24f), new(0.96f, 0.48f, 0.12f) };
            for (int cr = 0; cr < 4; cr++)
            {
                float cx = -1.65f + cr * 1.10f;
                timber.Box(pos + new Vector3(cx, 0.98f, 0f), new Vector3(0.86f, 0.22f, 0.78f), WoodDark * 1.2f);
                foliage.Box(pos + new Vector3(cx, 1.10f, 0f), new Vector3(0.74f, 0.12f, 0.66f), produce[cr]);
            }
        }

        private void AddFestoonString(SceneryMesh iron, Vector3 a, Vector3 b, int bulbs)
        {
            Vector3 prev = a;
            for (int i = 1; i <= bulbs; i++)
            {
                float t = i / (float)bulbs;
                Vector3 next = Vector3.Lerp(a, b, t) - Up * (4f * t * (1f - t) * 0.36f);
                iron.Tube(prev, next, 0.012f, Iron, 4, false);
                if (i < bulbs) iron.Tube(next, next - Up * 0.11f, 0.048f, WarmGlow, 5);
                prev = next;
            }
        }

        private void AddFlowerTuft(SceneryMesh foliage, Vector3 p, bool crimson)
        {
            float h = Range(0.24f, 0.48f);
            for (int i = 0; i < 8; i++)
            {
                Vector3 d = Radial(i * 2.4f + Range(0f, 0.4f));
                Vector3 root = p + d * Range(0.02f, 0.22f);
                Vector3 side = Vector3.Cross(d, Up) * 0.032f;
                Vector3 tip = root + Up * h * Range(0.6f, 1.08f) + d * Range(0.06f, 0.22f);
                Color c = Color.Lerp(new Color(0.20f, 0.44f, 0.16f), new Color(0.46f, 0.64f, 0.24f), Range(0f, 1f));
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    foliage.Tri(foliage.Point(root + side * sign, c * 0.48f), foliage.Point(root - side * sign, c * 0.48f), foliage.Point(tip, c));
                }
            }
            Color petal = crimson ? new Color(0.94f, 0.20f, 0.20f) : new Color(0.98f, 0.88f, 0.34f);
            for (int b = 0; b < 3; b++)
            {
                Vector3 bp = p + Radial(b * 2.1f) * Range(0.08f, 0.22f) + Up * Range(0.26f, 0.42f);
                foliage.Tube(bp, bp + Up * 0.055f, 0.046f, petal, 5);
            }
        }

        private void StoneBlock(SceneryMesh stone, Vector3 p, float rx, float rz, float h, Color tint)
        {
            int top = stone.Point(p + Up * h, tint);
            for (int j = 0; j < 6; j++)
            {
                Vector3 d = Vector3.Scale(Radial(2f * Mathf.PI * j / 6f), new Vector3(rx, 0f, rz));
                int k = stone.Point(p + d * 0.72f + Up * (h * 0.85f), tint);
                stone.Point(p + d - Up * 0.02f, tint * 0.62f);
                int n = top + 1 + 2 * ((j + 1) % 6);
                stone.Tri(top, n, k);
                stone.Quad(k, n, n + 1, k + 1);
            }
        }

        private (GameObject root, SceneryMesh timber, SceneryMesh stone, SceneryMesh iron, SceneryMesh foliage) BeginZone(string name, Vector3 center, float cullDist)
        {
            GameObject root = new GameObject($"CityScenery_{name}");
            root.transform.SetParent(transform, false);
            _zones.Add(new DistrictZone { Name = name, Center = center, CullDistSq = cullDist * cullDist, Root = root });
            return (root, new SceneryMesh(), new SceneryMesh(), new SceneryMesh(), new SceneryMesh());
        }

        private void FinishZone(GameObject root, SceneryMesh timber, SceneryMesh stone, SceneryMesh iron, SceneryMesh foliage)
        {
            Publish(root.transform, timber,  "Timber",  _woodTex);
            Publish(root.transform, stone,   "Stone",   _stoneTex);
            Publish(root.transform, iron,    "Iron",    null);
            Publish(root.transform, foliage, "Details", _fabricTex);
        }

        private void Publish(Transform parent, SceneryMesh batch, string label, Texture tex)
        {
            if (batch.IndexCount == 0) return;
            GameObject go = new GameObject(label);
            go.transform.SetParent(parent, false);
            Mesh mesh = batch.Finish(label);
            Material mat = new Material(_detailShader) { name = $"MAT_City_{label}" };
            if (tex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            _owned.Add(mesh);
            _owned.Add(mat);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
