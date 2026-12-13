using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Handcrafted, zero-low-poly Anatolian farmstead scenery for Aydos Yeşil Vadi Farm.
    /// Uses the exact same batched SceneryMesh + GRIDROAM/LakeDetails vertex-AO & texture pipeline
    /// as LakeScenery: per-plank wood variation, iron nails, dry-stone walls, cylindrical hay bales
    /// with twine bands, galvanized steel grain silo, irrigation pipes, wooden hay wagon, and
    /// organic wildflower/meadow-grass tufts — all in just 5 draw calls and 0 bytes of extra assets.
    /// </summary>
    public sealed class FarmScenery : MonoBehaviour
    {
        private readonly List<Object> _owned = new();
        private readonly System.Random _rng = new(4821);
        private readonly SceneryMesh _timber = new();
        private readonly SceneryMesh _stone = new();
        private readonly SceneryMesh _straw = new();
        private readonly SceneryMesh _fittings = new();
        private readonly SceneryMesh _terracotta = new();

        private static readonly Vector3 Up = Vector3.up;
        private static readonly Vector3 X = Vector3.right;
        private static readonly Vector3 Z = Vector3.forward;

        private static readonly Color Iron = new(0.20f, 0.22f, 0.24f);
        private static readonly Color Galvanized = new(0.68f, 0.72f, 0.75f);
        private static readonly Color Copper = new(0.76f, 0.44f, 0.24f);
        private static readonly Color Hemp = new(0.72f, 0.60f, 0.40f);
        private static readonly Color WoodWarm = new(0.86f, 0.74f, 0.58f);
        private static readonly Color WoodDark = new(0.46f, 0.37f, 0.28f);
        private static readonly Color StrawGold = new(0.94f, 0.80f, 0.42f);
        private static readonly Color StrawShade = new(0.66f, 0.54f, 0.28f);
        private static readonly Color StoneLight = new(0.78f, 0.76f, 0.72f);
        private static readonly Color StoneMoss = new(0.56f, 0.62f, 0.48f);

        private float Range(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());
        private static Vector3 Radial(float a) => X * Mathf.Cos(a) + Z * Mathf.Sin(a);

        public void Build()
        {
            BuildEntranceStoneWalls();
            BuildPlotTimberFramesAndIrrigation();
            BuildPostAndRailFences();
            BuildGrainSilo(new Vector3(186.5f, 0f, 22.0f));
            BuildHayWagon(new Vector3(182.5f, 0f, -2.5f));
            BuildHayBalesAndTroughs();
            BuildCourtyardSteppingStones();
            BuildOrganicMeadowAndWildflowers();

            Publish(_timber, "FarmTimber", Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_woodplanks_albedo"));
            Publish(_stone, "FarmStoneAndSoil", Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_cobblestone_albedo"));
            Publish(_straw, "FarmStrawAndCrops", Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_sand_albedo"));
            Publish(_fittings, "FarmIronAndFittings");
            Publish(_terracotta, "FarmTerracotta", Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_rooftiles_albedo"));
        }

        private void Publish(SceneryMesh batch, string label, Texture texture = null)
        {
            if (batch.IndexCount == 0) return;
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var mesh = batch.Finish(label);
            Shader sh = Resources.Load<Shader>("LakeDetails") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(sh) { name = label };
            if (texture != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
            _owned.Add(mesh);
            _owned.Add(mat);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
        }

        // =====================================================================
        // 1. DRY-STONE ANATOLIAN ENTRANCE WALLS (along x = 132..142)
        // =====================================================================
        private void BuildEntranceStoneWalls()
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float zBase = side * 5.35f;
                for (int i = 0; i < 16; i++)
                {
                    float wx = 132.5f + i * 0.62f;
                    // Stacked 3-course organic stone boulders with mossy lower contact
                    for (int tier = 0; tier < 3; tier++)
                    {
                        float r = Range(0.24f, 0.36f) * (1f - tier * 0.12f);
                        Vector3 sp = new Vector3(wx + Range(-0.08f, 0.08f), tier * 0.28f + 0.04f, zBase + Range(-0.10f, 0.10f));
                        Color c = tier == 0 ? Color.Lerp(StoneMoss, StoneLight, Range(0.2f, 0.6f)) : StoneLight * Range(0.84f, 1.06f);
                        StoneMound(sp, r * 1.15f, r * 0.85f, r * 0.92f, 6, c);
                    }
                }
                // Wooden rail sitting along top of stone wall
                _timber.Tube(new Vector3(132.4f, 0.96f, zBase), new Vector3(142.2f, 0.96f, zBase), 0.048f, WoodWarm * 0.92f, 6);
            }
        }

        // =====================================================================
        // 2. HANDCRAFTED TIMBER BORDERS FOR ALL 12 CROP PLOTS + WATER PIPES
        // =====================================================================
        private void BuildPlotTimberFramesAndIrrigation()
        {
            for (int row = 0; row < 2; row++)
            {
                float pz = row == 0 ? 11.5f : 17.5f;
                for (int col = 0; col < 6; col++)
                {
                    float px = 152f + col * 4.6f;
                    // 4 weathered corner stakes + rustic side timber planks around each raised bed
                    float hx = 1.72f, hz = 1.72f;
                    Vector3[] corners =
                    {
                        new(px - hx, 0f, pz - hz), new(px + hx, 0f, pz - hz),
                        new(px + hx, 0f, pz + hz), new(px - hx, 0f, pz + hz)
                    };
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 cp = corners[c];
                        _timber.Tube(cp - Up * 0.04f, cp + Up * 0.34f, 0.068f, WoodDark * Range(0.88f, 1.08f), 6);
                        _fittings.Tube(cp + Up * 0.33f, cp + Up * 0.355f, 0.072f, Iron, 6);
                    }
                    // Timber side boards with per-board variation
                    _timber.Box(new Vector3(px, 0.16f, pz - hz), new Vector3(hx * 2f, 0.24f, 0.09f), WoodWarm * Range(0.86f, 1.10f), Range(0f, 1f));
                    _timber.Box(new Vector3(px, 0.16f, pz + hz), new Vector3(hx * 2f, 0.24f, 0.09f), WoodWarm * Range(0.86f, 1.10f), Range(0f, 1f));
                    _timber.Box(new Vector3(px - hx, 0.16f, pz), new Vector3(0.09f, 0.24f, hz * 2f), WoodWarm * Range(0.86f, 1.10f), Range(0f, 1f));
                    _timber.Box(new Vector3(px + hx, 0.16f, pz), new Vector3(0.09f, 0.24f, hz * 2f), WoodWarm * Range(0.86f, 1.10f), Range(0f, 1f));
                }
            }

            // Galvanized irrigation water pipes linking Stone Well (163.5, 5.8) to the two Sprinkler Poles (156.6, 14.5) & (170.4, 14.5)
            Vector3 wellTap = new Vector3(163.5f, 0.10f, 7.2f);
            Vector3 tee = new Vector3(163.5f, 0.10f, 14.5f);
            _fittings.Tube(wellTap, tee, 0.042f, Galvanized, 6);
            _fittings.Tube(tee, new Vector3(156.6f, 0.10f, 14.5f), 0.038f, Galvanized, 6);
            _fittings.Tube(tee, new Vector3(170.4f, 0.10f, 14.5f), 0.038f, Galvanized, 6);
            // Copper valve wheel at the tee junction
            _fittings.Tube(tee, tee + Up * 0.28f, 0.025f, Copper, 6);
            _fittings.Tube(tee + Up * 0.28f, tee + Up * 0.31f, 0.11f, Copper, 8);
        }

        // =====================================================================
        // 3. RUSTIC POST-AND-RAIL TIMBER FENCES WITH NAILS & WEATHERED BASES
        // =====================================================================
        private void BuildPostAndRailFences()
        {
            // North border of crop garden
            FenceRun(new Vector3(148.5f, 0f, 21.2f), new Vector3(179.5f, 0f, 21.2f), 11);
            // West border of crop garden
            FenceRun(new Vector3(148.5f, 0f, 8.2f), new Vector3(148.5f, 0f, 21.2f), 5);
            // East decorative fence framing pasture walkway
            FenceRun(new Vector3(182.0f, 0f, 8.8f), new Vector3(182.0f, 0f, 18.5f), 4);
        }

        private void FenceRun(Vector3 a, Vector3 b, int spans)
        {
            Vector3 prev = a;
            for (int i = 0; i <= spans; i++)
            {
                float t = i / (float)spans;
                Vector3 p = Vector3.Lerp(a, b, t);
                // Tapered post with dark wet bottom + warm weathered upper timber + iron cap
                _timber.Tube(p - Up * 0.05f, p + Up * 0.32f, 0.074f, WoodDark * Range(0.85f, 1.05f), 7);
                _timber.Tube(p + Up * 0.30f, p + Up * (1.16f + Range(-0.04f, 0.04f)), 0.066f, WoodWarm * Range(0.85f, 1.08f), 7);
                _fittings.Tube(p + Up * 1.13f, p + Up * 1.18f, 0.070f, Iron, 7);

                if (i > 0)
                {
                    _timber.Tube(prev + Up * 0.94f, p + Up * 0.94f, 0.040f, WoodWarm * Range(0.86f, 1.12f), 6, false);
                    _timber.Tube(prev + Up * 0.48f, p + Up * 0.48f, 0.040f, WoodWarm * Range(0.86f, 1.12f), 6, false);
                }
                prev = p;
            }
        }

        // =====================================================================
        // 4. GALVANIZED STEEL GRAIN SILO (next to Red Barn)
        // =====================================================================
        private void BuildGrainSilo(Vector3 pos)
        {
            const float radius = 2.35f;
            const float height = 7.4f;
            // Concrete plinth base
            _stone.Tube(pos - Up * 0.05f, pos + Up * 0.45f, radius + 0.18f, StoneLight * 0.92f, 14);
            // Main ribbed galvanized cylinder
            _fittings.Tube(pos + Up * 0.45f, pos + Up * height, radius, Galvanized * 0.95f, 16);
            // Horizontal steel reinforcement bands every 1.1m
            for (float y = 1.2f; y < height; y += 1.15f)
            {
                _fittings.Tube(pos + Up * y, pos + Up * (y + 0.09f), radius + 0.055f, Iron * 1.35f, 16, false);
            }
            // Conical roof dome built from tapered stacked rings
            for (int r = 0; r < 6; r++)
            {
                float t0 = r / 6f;
                float t1 = (r + 1) / 6f;
                float rad = Mathf.Lerp(radius + 0.12f, 0.18f, t0);
                _fittings.Tube(pos + Up * (height + t0 * 1.85f), pos + Up * (height + t1 * 1.85f), rad, Galvanized * Mathf.Lerp(0.88f, 1.08f, t0), 14);
            }
            // Side steel ladder
            Vector3 lBase = pos + new Vector3(-radius - 0.12f, 0.45f, 0f);
            _fittings.Tube(lBase + Z * 0.22f, lBase + Z * 0.22f + Up * (height - 0.3f), 0.028f, Iron, 5);
            _fittings.Tube(lBase - Z * 0.22f, lBase - Z * 0.22f + Up * (height - 0.3f), 0.028f, Iron, 5);
            for (float ry = 0.85f; ry < height; ry += 0.42f)
            {
                _fittings.Tube(lBase - Z * 0.22f + Up * ry, lBase + Z * 0.22f + Up * ry, 0.020f, Iron, 5, false);
            }
            // Solid cylinder collider for the silo
            var colGo = new GameObject("FarmGrainSilo_Collider");
            colGo.transform.SetParent(transform, false);
            colGo.transform.position = pos + Up * (height * 0.5f);
            var cap = colGo.AddComponent<CapsuleCollider>();
            cap.radius = radius + 0.12f;
            cap.height = height + 1.5f;
        }

        // =====================================================================
        // 5. HANDCRAFTED WOODEN HAY WAGON WITH SPOKED WHEELS & STRAW LOAD
        // =====================================================================
        private void BuildHayWagon(Vector3 pos)
        {
            // Plank bed (11 individual boards with subtle variation!)
            for (int i = 0; i < 11; i++)
            {
                float lx = -1.45f + i * 0.29f;
                _timber.Box(pos + new Vector3(lx, 0.72f, 0f), new Vector3(0.26f, 0.08f, 1.65f), WoodWarm * Range(0.84f, 1.12f), Range(0f, 1f));
            }
            // Slatted wooden side rails
            for (int side = -1; side <= 1; side += 2)
            {
                float sz = side * 0.82f;
                for (int p = -2; p <= 2; p++)
                {
                    _timber.Tube(pos + new Vector3(p * 0.72f, 0.72f, sz), pos + new Vector3(p * 0.72f, 1.38f, sz), 0.036f, WoodDark, 5);
                }
                _timber.Box(pos + new Vector3(0f, 1.05f, sz), new Vector3(3.1f, 0.09f, 0.05f), WoodWarm * 0.92f);
                _timber.Box(pos + new Vector3(0f, 1.32f, sz), new Vector3(3.1f, 0.09f, 0.05f), WoodWarm * 0.96f);
            }
            // 4 spoked wooden wagon wheels with iron tire rims
            Vector3[] wOff = { new(-1.05f, 0.44f, 0.92f), new(1.05f, 0.44f, 0.92f), new(-1.05f, 0.44f, -0.92f), new(1.05f, 0.44f, -0.92f) };
            for (int w = 0; w < wOff.Length; w++)
            {
                Vector3 wc = pos + wOff[w];
                _fittings.Tube(wc - Z * 0.07f, wc + Z * 0.07f, 0.09f, Iron, 8);
                for (int s = 0; s < 12; s++)
                {
                    float a0 = s * (Mathf.PI * 2f / 12f);
                    float a1 = (s + 1) * (Mathf.PI * 2f / 12f);
                    Vector3 r0 = wc + (X * Mathf.Cos(a0) + Up * Mathf.Sin(a0)) * 0.42f;
                    Vector3 r1 = wc + (X * Mathf.Cos(a1) + Up * Mathf.Sin(a1)) * 0.42f;
                    _fittings.Tube(r0, r1, 0.042f, Iron, 6, false);
                    if (s % 2 == 0) _timber.Tube(wc, r0, 0.024f, WoodDark, 5, false);
                }
            }
            // Golden straw bales stacked inside the wagon
            HayBale(pos + new Vector3(-0.62f, 0.78f, 0.05f), 0.56f, 1.25f, roll: false);
            HayBale(pos + new Vector3( 0.58f, 0.78f, -0.05f), 0.54f, 1.25f, roll: false);
            HayBale(pos + new Vector3( 0.0f, 1.36f, 0.0f), 0.52f, 1.15f, roll: false);

            var colGo = new GameObject("FarmHayWagon_Collider");
            colGo.transform.SetParent(transform, false);
            colGo.transform.position = pos + Up * 0.85f;
            colGo.AddComponent<BoxCollider>().size = new Vector3(3.3f, 1.55f, 1.95f);
        }

        // =====================================================================
        // 6. ROLLED HAY BALES, FEEDING TROUGHS & MILK CHURN CANS
        // =====================================================================
        private void BuildHayBalesAndTroughs()
        {
            Vector3[] rollPositions =
            {
                new(186.5f, 0f, 12.2f), new(188.4f, 0f, 12.6f), new(187.4f, 1.18f, 12.4f),
                new(192.0f, 0f, -11.5f), new(193.8f, 0f, -11.0f),
                new(208.5f, 0f, 6.2f), new(210.2f, 0f, 6.8f)
            };
            for (int i = 0; i < rollPositions.Length; i++)
            {
                HayBale(rollPositions[i], 0.64f, 1.32f, roll: true);
            }

            // Wooden water & hay troughs in Cow Pasture and Sheep Pen
            BuildTrough(new Vector3(196.0f, 0f, 14.2f));
            BuildTrough(new Vector3(195.5f, 0f, -14.2f));

            // Stainless steel milk churn cans beside the Dairy Station (164, 0, -5.5)
            Vector3[] cans = { new(162.3f, 0f, -4.6f), new(162.75f, 0f, -4.4f), new(165.6f, 0f, -4.6f) };
            for (int i = 0; i < cans.Length; i++)
            {
                Vector3 c = cans[i];
                _fittings.Tube(c, c + Up * 0.52f, 0.16f, Galvanized * Range(0.92f, 1.05f), 10);
                _fittings.Tube(c + Up * 0.52f, c + Up * 0.66f, 0.11f, Galvanized, 10);
                _fittings.Tube(c + Up * 0.66f, c + Up * 0.71f, 0.13f, Iron * 1.4f, 10);
            }
        }

        private void HayBale(Vector3 basePos, float radius, float length, bool roll)
        {
            if (roll)
            {
                Vector3 center = basePos + Up * radius;
                Vector3 a = center - Z * (length * 0.5f);
                Vector3 b = center + Z * (length * 0.5f);
                _straw.Tube(a, b, radius, Color.Lerp(StrawShade, StrawGold, Range(0.45f, 0.95f)), 12);
                // Twin hemp twine binding rings
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 ring = center + Z * (s * length * 0.28f);
                    _fittings.Tube(ring - Z * 0.025f, ring + Z * 0.025f, radius + 0.015f, Hemp * 0.75f, 12, false);
                }
            }
            else
            {
                _straw.Box(basePos + Up * (radius * 0.5f), new Vector3(radius * 1.85f, radius, length), Color.Lerp(StrawShade, StrawGold, Range(0.5f, 0.95f)), Range(0f, 1f));
                _fittings.Box(basePos + Up * (radius * 0.5f) + Z * (length * 0.25f), new Vector3(radius * 1.88f, radius + 0.02f, 0.03f), Hemp * 0.72f);
                _fittings.Box(basePos + Up * (radius * 0.5f) - Z * (length * 0.25f), new Vector3(radius * 1.88f, radius + 0.02f, 0.03f), Hemp * 0.72f);
            }
        }

        private void BuildTrough(Vector3 pos)
        {
            _timber.Box(pos + Up * 0.34f, new Vector3(2.2f, 0.44f, 0.78f), WoodDark * 1.15f);
            _timber.Box(pos + Up * 0.52f + Z * 0.35f, new Vector3(2.24f, 0.10f, 0.09f), WoodWarm);
            _timber.Box(pos + Up * 0.52f - Z * 0.35f, new Vector3(2.24f, 0.10f, 0.09f), WoodWarm);
            _straw.Box(pos + Up * 0.53f, new Vector3(1.98f, 0.12f, 0.58f), StrawGold);
            _timber.Tube(pos + new Vector3(-0.92f, 0f, 0.30f), pos + new Vector3(-0.92f, 0.34f, 0.30f), 0.055f, WoodDark, 6);
            _timber.Tube(pos + new Vector3( 0.92f, 0f, 0.30f), pos + new Vector3( 0.92f, 0.34f, 0.30f), 0.055f, WoodDark, 6);
            _timber.Tube(pos + new Vector3(-0.92f, 0f, -0.30f), pos + new Vector3(-0.92f, 0.34f, -0.30f), 0.055f, WoodDark, 6);
            _timber.Tube(pos + new Vector3( 0.92f, 0f, -0.30f), pos + new Vector3( 0.92f, 0.34f, -0.30f), 0.055f, WoodDark, 6);
        }

        // =====================================================================
        // 7. ORGANIC COBBLESTONE STEPPING PATHS (breaks up flat planes!)
        // =====================================================================
        private void BuildCourtyardSteppingStones()
        {
            // Stepping stones from Courtyard to Stone Water Well & Crop Garden
            for (int i = 0; i < 24; i++)
            {
                float sx = 148f + i * 1.35f + Range(-0.18f, 0.18f);
                float sz = 7.8f + Range(-0.22f, 0.22f);
                StoneMound(new Vector3(sx, 0.0f, sz), Range(0.32f, 0.52f), Range(0.28f, 0.44f), 0.055f, 7, StoneLight * Range(0.82f, 1.06f));
            }
            // Stepping stones from Courtyard East to Windmill (186 -> 210)
            for (int i = 0; i < 18; i++)
            {
                float sx = 186f + i * 1.32f + Range(-0.15f, 0.15f);
                float sz = Mathf.Sin(i * 0.45f) * 0.85f;
                StoneMound(new Vector3(sx, 0.0f, sz), Range(0.38f, 0.58f), Range(0.30f, 0.48f), 0.055f, 7, StoneLight * Range(0.84f, 1.05f));
            }
        }

        // =====================================================================
        // 8. ORGANIC MEADOW GRASS TUFTS & ANATOLIAN WILDFLOWERS (same technique as LakeScenery!)
        // =====================================================================
        private void BuildOrganicMeadowAndWildflowers()
        {
            // Scatter 46 lush grass/wildflower clusters around fence bases, barn edges, well, and windmill!
            for (int i = 0; i < 46; i++)
            {
                float gx, gz;
                if (i < 16)
                {
                    gx = 148f + Range(0f, 34f);
                    gz = i % 2 == 0 ? Range(21.4f, 24.5f) : Range(-9.5f, -7.2f);
                }
                else if (i < 32)
                {
                    gx = 184f + Range(0f, 32f);
                    gz = Range(-16f, 22f);
                }
                else
                {
                    gx = 132f + Range(0f, 14f);
                    gz = (i % 2 == 0 ? 1f : -1f) * Range(5.8f, 9.5f);
                }
                GrassAndFlowerCluster(new Vector3(gx, 0.01f, gz), withFlowers: i % 3 != 0);
            }
        }

        private void GrassAndFlowerCluster(Vector3 p, bool withFlowers)
        {
            float h = Range(0.26f, 0.62f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 d = Radial(i * 2.4f + Range(0f, 0.5f));
                Vector3 root = p + d * Range(0.03f, 0.34f);
                Vector3 side = Vector3.Cross(d, Up) * Range(0.022f, 0.044f);
                Vector3 tip = root + Up * h * Range(0.55f, 1.10f) + d * Range(0.08f, 0.28f);
                Color c = Color.Lerp(new Color(0.24f, 0.44f, 0.16f), new Color(0.56f, 0.68f, 0.26f), Range(0f, 1f));
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    _straw.Tri(_straw.Point(root + side * sign, c * 0.45f), _straw.Point(root - side * sign, c * 0.45f), _straw.Point(tip, c));
                }
            }
            if (!withFlowers) return;
            // Small Anatolian poppies (crimson) & chamomile daisies (white/gold)
            Color petal = _rng.NextDouble() < 0.45 ? new Color(0.95f, 0.22f, 0.18f) : new Color(0.98f, 0.94f, 0.72f);
            for (int f = 0; f < 3; f++)
            {
                Vector3 fp = p + Radial(f * 2.1f) * Range(0.10f, 0.30f) + Up * Range(0.28f, 0.48f);
                _straw.Tube(fp - Up * 0.32f, fp, 0.011f, new Color(0.26f, 0.46f, 0.18f), 4, false);
                _straw.Tube(fp, fp + Up * 0.055f, 0.048f, petal, 5);
            }
        }

        private void StoneMound(Vector3 p, float rx, float rz, float h, int sides, Color tint)
        {
            int top = _stone.Point(p + Up * h, tint);
            for (int j = 0; j < sides; j++)
            {
                Vector3 d = Vector3.Scale(Radial(2f * Mathf.PI * j / sides), new Vector3(rx, 0f, rz));
                int k = _stone.Point(p + d * Range(0.45f, 0.72f) + Up * h * Range(0.65f, 0.95f), tint);
                _stone.Point(p + d * Range(0.90f, 1.08f) - Up * 0.04f, tint * 0.56f);
                int n = top + 1 + 2 * ((j + 1) % sides);
                _stone.Tri(top, n, k);
                _stone.Quad(k, n, n + 1, k + 1);
            }
        }
    }
}
