using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// Handcrafted, LakeScenery-grade architectural dressing for the Hamidiye Sports Complex
    /// (Halı Saha Football, Streetball Basketball Court, and Hamidiye Olympic Swimming Pool).
    /// Batched into just 4 draw calls via SceneryMesh + GRIDROAM/LakeDetails, UploadMeshData(true),
    /// ShadowCastingMode.Off, 0 extra PointLights, 0 B extra assets, and 115m distance culling.
    /// </summary>
    public sealed class SportsComplexScenery : MonoBehaviour
    {
        public static SportsComplexScenery Instance { get; private set; }

        private static readonly Vector3 ComplexCenter = new(14f, 0f, -35f);
        private static readonly Vector3 Up = Vector3.up, X = Vector3.right, Z = Vector3.forward;

        private static readonly Color Iron = new(0.16f, 0.19f, 0.22f);
        private static readonly Color Galvanized = new(0.70f, 0.74f, 0.78f);
        private static readonly Color WoodWarm = new(0.84f, 0.66f, 0.44f);
        private static readonly Color WoodDark = new(0.42f, 0.32f, 0.22f);
        private static readonly Color StoneCream = new(0.86f, 0.85f, 0.80f);
        private static readonly Color WarmLed = new(1.0f, 0.94f, 0.76f);
        private static readonly Color PoolTeal = new(0.14f, 0.72f, 0.78f);
        private static readonly Color LinenWhite = new(0.96f, 0.95f, 0.91f);
        private static readonly Color OrangeSafety = new(0.98f, 0.34f, 0.10f);

        private readonly List<Object> _owned = new(12);
        private readonly System.Random _rng = new(7104);
        private GameObject _root;
        private float _cullTimer;

        private float Range(float a, float b) => Mathf.Lerp(a, b, (float)_rng.NextDouble());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_SportsComplexScenery");
            go.AddComponent<SportsComplexScenery>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildAll();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i] != null) Destroy(_owned[i]);
            _owned.Clear();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            _cullTimer -= Time.unscaledDeltaTime;
            if (_cullTimer > 0f) return;
            _cullTimer = 0.6f;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || _root == null) return;
            bool show = SoftCull.Show(_root, ComplexCenter, mode.ViewDistanceSq(ComplexCenter), 115f);
            if (_root.activeSelf != show) _root.SetActive(show);
        }

        private void BuildAll()
        {
            _root = new GameObject("SportsComplex_BatchedScenery");
            _root.transform.SetParent(transform, false);

            var timber = new SceneryMesh();
            var stone = new SceneryMesh();
            var iron = new SceneryMesh();
            var fabric = new SceneryMesh();

            // 1. HALI SAHA FOOTBALL STADIUM (-14, 0, -29)
            // 4 Floodlight Mast Towers outside the 4 corners of the pitch
            Vector3[] fbMasts =
            {
                new(-26.5f, 0f, -43.5f), new(-1.5f, 0f, -43.5f),
                new(-26.5f, 0f, -17.05f), new(-1.5f, 0f, -17.3f) // south of the houses, which reach to z = -16.7
            };
            for (int i = 0; i < fbMasts.Length; i++) AddFloodlightTower(iron, stone, fbMasts[i], 7.4f);

            // 3-Tier Timber Spectator Bleachers along West sideline of Football Pitch
            AddBleacher(timber, iron, new Vector3(-28.4f, 0.04f, -29.0f), 11.0f, facingEast: true);
            // Covered Team Dugout Benches on West flank
            AddTeamDugout(timber, iron, fabric, new Vector3(-27.2f, 0.04f, -38.5f), new Color(0.84f, 0.18f, 0.16f));
            AddTeamDugout(timber, iron, fabric, new Vector3(-27.2f, 0.04f, -19.5f), new Color(0.14f, 0.44f, 0.84f));

            // 2. STREETBALL BASKETBALL COURT (41, 0, -33.2)
            AddFloodlightTower(iron, stone, new Vector3(31.0f, 0f, -42.2f), 6.6f); // the scene's own mast lights the south-east corner
            AddFloodlightTower(iron, stone, new Vector3(50.5f, 0f, -23.0f), 6.6f);
            // Courtside timber spectator bleachers on East edge of Streetball Court
            AddBleacher(timber, iron, new Vector3(51.4f, 0.04f, -33.2f), 8.2f, facingEast: false);
            // Steel basketball rack with 3 spare orange basketballs
            AddBasketballRack(iron, fabric, new Vector3(49.2f, 0.04f, -26.5f));

            // 3. HAMİDİYE AÇIK YÜZME HAVUZU (16, 0, -40)
            // Elevated white timber Lifeguard Chair + lifebuoy ring on the South-East pool deck
            AddLifeguardChair(timber, iron, fabric, new Vector3(25.3f, 0.06f, -48.6f));
            // 6 handcrafted poolside timber loungers + 3 striped turquoise/white parasols along the deck
            for (int i = 0; i < 6; i++)
            {
                float lx = 7.5f + i * 3.1f;
                AddPoolLounger(timber, fabric, new Vector3(lx, 0.06f, -49.2f));
                if (i % 2 == 0)
                {
                    AddPoolParasol(timber, fabric, new Vector3(lx + 1.55f, 0.06f, -49.6f));
                }
            }
            // Poolside stone planters framing the Olympic pool deck
            AddStonePlanter(stone, fabric, new Vector3( 5.0f, 0.04f, -49.5f));
            AddStonePlanter(stone, fabric, new Vector3(27.0f, 0.04f, -49.5f));

            Shader sh = Resources.Load<Shader>("LakeDetails") ?? Shader.Find("Universal Render Pipeline/Lit");
            Publish(timber, "SportsTimber", sh, Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_woodplanks_albedo"));
            Publish(stone,  "SportsStone",  sh, Resources.Load<Texture2D>("OurWorldTheme/Textures/ph_cobblestone_albedo"));
            Publish(iron,   "SportsIron",   sh, null);
            Publish(fabric, "SportsFabric", sh, Resources.Load<Texture2D>("OurWorldTheme/Textures/fabric_linen_albedo"));
        }

        private void AddFloodlightTower(SceneryMesh iron, SceneryMesh stone, Vector3 pos, float h)
        {
            stone.Box(pos + Up * 0.25f, new Vector3(0.65f, 0.50f, 0.65f), StoneCream * 0.88f);
            iron.Tube(pos + Up * 0.45f, pos + Up * h, 0.11f, Galvanized * 0.90f, 8);
            iron.Box(pos + Up * (h + 0.12f), new Vector3(1.55f, 0.14f, 0.16f), Iron);
            for (int l = -1; l <= 1; l++)
            {
                iron.Box(pos + new Vector3(l * 0.52f, h + 0.34f, 0f), new Vector3(0.38f, 0.28f, 0.20f), Iron);
                iron.Box(pos + new Vector3(l * 0.52f, h + 0.34f, 0.11f), new Vector3(0.32f, 0.20f, 0.03f), WarmLed);
            }
        }

        private void AddBleacher(SceneryMesh timber, SceneryMesh iron, Vector3 center, float length, bool facingEast)
        {
            float dirX = facingEast ? 1f : -1f;
            for (int tier = 0; tier < 3; tier++)
            {
                float ox = -dirX * (tier * 0.72f);
                float oy = 0.44f + tier * 0.42f;
                timber.Box(center + new Vector3(ox, oy, 0f), new Vector3(0.56f, 0.09f, length), WoodWarm * Range(0.88f, 1.08f), Range(0f, 1f));
                for (int s = -2; s <= 2; s++)
                {
                    float sz = s * (length * 0.22f);
                    iron.Tube(center + new Vector3(ox, 0f, sz), center + new Vector3(ox, oy, sz), 0.036f, Iron, 6);
                }
            }
            // Rear safety rail
            float backX = -dirX * 1.85f;
            iron.Tube(center + new Vector3(backX, 2.05f, -length * 0.5f), center + new Vector3(backX, 2.05f, length * 0.5f), 0.032f, Iron, 6, false);
        }

        private void AddTeamDugout(SceneryMesh timber, SceneryMesh iron, SceneryMesh fabric, Vector3 pos, Color teamColor)
        {
            timber.Box(pos + Up * 0.46f, new Vector3(0.55f, 0.09f, 3.6f), WoodWarm);
            iron.Tube(pos + new Vector3(-0.35f, 0f, -1.75f), pos + new Vector3(-0.35f, 2.15f, -1.75f), 0.04f, Iron, 6);
            iron.Tube(pos + new Vector3(-0.35f, 0f,  1.75f), pos + new Vector3(-0.35f, 2.15f,  1.75f), 0.04f, Iron, 6);
            fabric.Box(pos + new Vector3(0.15f, 2.18f, 0f), new Vector3(1.35f, 0.08f, 3.85f), teamColor);
            fabric.Box(pos + new Vector3(-0.38f, 1.10f, 0f), new Vector3(0.06f, 2.05f, 3.65f), teamColor * 0.72f);
        }

        private void AddBasketballRack(SceneryMesh iron, SceneryMesh fabric, Vector3 pos)
        {
            iron.Tube(pos + new Vector3(0f, 0f, -0.75f), pos + new Vector3(0f, 1.05f, -0.75f), 0.028f, Iron, 6);
            iron.Tube(pos + new Vector3(0f, 0f,  0.75f), pos + new Vector3(0f, 1.05f,  0.75f), 0.028f, Iron, 6);
            iron.Tube(pos + new Vector3(0f, 0.92f, -0.75f), pos + new Vector3(0f, 0.92f, 0.75f), 0.024f, Iron, 6, false);
            for (int b = -1; b <= 1; b++)
            {
                fabric.Ball(pos + new Vector3(0f, 1.06f, b * 0.44f), Vector3.one * 0.13f, OrangeSafety);
            }
        }

        private void AddLifeguardChair(SceneryMesh timber, SceneryMesh iron, SceneryMesh fabric, Vector3 pos)
        {
            // 4 tall splayed white timber legs + elevated seat + footrest + orange lifebuoy on side
            Vector3[] legs = { new(-0.42f, 0f, -0.42f), new(0.42f, 0f, -0.42f), new(0.42f, 0f, 0.42f), new(-0.42f, 0f, 0.42f) };
            for (int i = 0; i < 4; i++)
            {
                timber.Tube(pos + legs[i], pos + legs[i] * 0.75f + Up * 1.95f, 0.045f, LinenWhite, 6);
            }
            timber.Box(pos + Up * 1.95f, new Vector3(0.78f, 0.09f, 0.74f), LinenWhite);
            timber.Box(pos + new Vector3(0f, 2.38f, -0.34f), new Vector3(0.76f, 0.65f, 0.07f), LinenWhite);
            // Ladder rungs
            for (int r = 1; r <= 4; r++)
            {
                timber.Tube(pos + new Vector3(-0.34f, r * 0.38f, 0.36f), pos + new Vector3(0.34f, r * 0.38f, 0.36f), 0.024f, LinenWhite, 5, false);
            }
            // Orange rescue ring hanging on side
            fabric.Tube(pos + new Vector3(-0.46f, 1.35f, 0f), pos + new Vector3(-0.54f, 1.35f, 0f), 0.28f, OrangeSafety, 10);
        }

        private void AddPoolLounger(SceneryMesh timber, SceneryMesh fabric, Vector3 pos)
        {
            timber.Box(pos + Up * 0.28f, new Vector3(0.76f, 0.08f, 1.92f), WoodWarm * Range(0.90f, 1.08f));
            fabric.Box(pos + new Vector3(0f, 0.36f, 0.12f), new Vector3(0.68f, 0.09f, 1.32f), LinenWhite);
            fabric.Box(pos + new Vector3(0f, 0.56f, -0.68f), new Vector3(0.68f, 0.09f, 0.58f), PoolTeal, 0f, 0f);
            timber.Tube(pos + new Vector3(-0.32f, 0f, -0.82f), pos + new Vector3(-0.32f, 0.28f, -0.82f), 0.032f, WoodDark, 5);
            timber.Tube(pos + new Vector3( 0.32f, 0f, -0.82f), pos + new Vector3( 0.32f, 0.28f, -0.82f), 0.032f, WoodDark, 5);
            timber.Tube(pos + new Vector3(-0.32f, 0f,  0.82f), pos + new Vector3(-0.32f, 0.28f,  0.82f), 0.032f, WoodDark, 5);
            timber.Tube(pos + new Vector3( 0.32f, 0f,  0.82f), pos + new Vector3( 0.32f, 0.28f,  0.82f), 0.032f, WoodDark, 5);
        }

        private void AddPoolParasol(SceneryMesh timber, SceneryMesh fabric, Vector3 pos)
        {
            timber.Tube(pos, pos + Up * 2.45f, 0.036f, WoodWarm, 6);
            Vector3 apex = pos + Up * 2.52f;
            for (int i = 0; i < 8; i++)
            {
                float a0 = i * (Mathf.PI * 2f / 8f);
                float a1 = (i + 1) * (Mathf.PI * 2f / 8f);
                Vector3 p0 = pos + Up * 2.15f + (X * Mathf.Cos(a0) + Z * Mathf.Sin(a0)) * 1.35f;
                Vector3 p1 = pos + Up * 2.15f + (X * Mathf.Cos(a1) + Z * Mathf.Sin(a1)) * 1.35f;
                Color col = (i % 2 == 0) ? PoolTeal : LinenWhite;
                fabric.Tri(fabric.Point(apex, col), fabric.Point(p1, col * 0.92f), fabric.Point(p0, col * 0.92f));
            }
        }

        private void AddStonePlanter(SceneryMesh stone, SceneryMesh fabric, Vector3 pos)
        {
            stone.Box(pos + Up * 0.28f, new Vector3(1.5f, 0.56f, 1.5f), StoneCream);
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.257f, r = i == 4 ? 0f : 0.36f;
                fabric.Ball(pos + new Vector3(Mathf.Cos(a) * r, i == 4 ? 0.92f : 0.72f, Mathf.Sin(a) * r), new Vector3(0.36f, 0.32f, 0.36f), new Color(0.22f, 0.48f, 0.20f) * Range(0.85f, 1.15f), 0.22f, pos.x + i * 3.1f);
            }
        }

        private void Publish(SceneryMesh batch, string label, Shader sh, Texture tex)
        {
            if (batch.IndexCount == 0) return;
            GameObject go = new GameObject(label);
            go.transform.SetParent(_root.transform, false);
            Mesh mesh = batch.Finish(label);
            Material mat = new Material(sh) { name = $"MAT_{label}" };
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
