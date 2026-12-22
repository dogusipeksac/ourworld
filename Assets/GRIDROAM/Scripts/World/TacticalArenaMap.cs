using System.Collections;
using System.Collections.Generic;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Installs the Dust2/Mirage-inspired 4v4 CS-style Tactical Arena compound at the former
    /// Aydos Shooting Range clearing (world center 96, y, -240) with scenic access road,
    /// entrance plaza, illuminated gatehouse archway, walk-in auto-entry, and interact trigger.
    /// </summary>
    public sealed class TacticalArenaInstaller : MonoBehaviour
    {
        public static TacticalArenaInstaller Instance { get; private set; }
        public static TacticalArenaMatch ActiveMatch { get; private set; }

        // Cleared flat zone formerly reserved for the shooting range (X:64..140, Z:-342..-200)
        public static readonly Vector3 ArenaCenter = new Vector3(96.0f, 0.0f, -240.0f);

        /// <summary>Half extents of the walled CS:GO compound (83x70) plus the north gatehouse/crates, 9 m tall.</summary>
        public static readonly Vector3 FootprintHalfExtents = new Vector3(42.5f, 4.5f, 39.5f);

        /// <summary>Outcome of the last placement validation (tests / debug).</summary>
        public static PlacementReport LastPlacement { get; private set; }

        private TacticalArenaMatch _match;
        private Vector3 _walkInGateCenterWorld;
        private float _walkInCooldownUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<TacticalArenaInstaller>() != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            new GameObject("OurWorld_TacticalArena4v4").AddComponent<TacticalArenaInstaller>();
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

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (ActiveMatch == _match) ActiveMatch = null;
        }

        private IEnumerator Start()
        {
            yield return null;
            yield return null;

            // Validate the 62x52 compound + north gatehouse footprint against the player spawn and solid world
            // geometry (an arena once got built inside a sand set and the player could not enter it).
            Vector3 site = WorldPlacementValidator.ResolveSite(
                "TacticalArena4v4", ArenaCenter, FootprintHalfExtents, Quaternion.identity,
                searchRadius: 64f, step: 8f, out PlacementReport placement,
                ignoreRoot: transform, protectedPoint: WorldPlacementValidator.CurrentPlayerPosition(),
                maxGroundDelta: 2.5f, groundSampler: SampleGroundY);
            LastPlacement = placement;
            // Never spawn the 4v4 arena underground beneath the island slab/ocean seabed!
            float safeGroundY = Mathf.Max(0f, site.y);
            transform.position = new Vector3(site.x, safeGroundY + 0.04f, site.z);
            transform.rotation = Quaternion.identity;

            _match = gameObject.AddComponent<TacticalArenaMatch>();
            ActiveMatch = _match;

            TacticalArenaMap.Build(transform);
            TacticalArenaMap.BuildBattlefieldAtmosphere(transform);
            BuildEntranceGateAndRoad(_match);

            // Clear any stray overlapping non-arena trees/rocks inside the compound footprint & batch uniform entrance meshes
            ClearStrayPropsInsideArena(transform.position);
            Transform entryGeo = transform.Find("TacticalArena_EntranceComplex");
            if (entryGeo != null) StaticBatchingUtility.Combine(entryGeo.gameObject);

            PlayerModeController.Instance?.RefreshInteractablesCache();
            Debug.Log($"[TacticalArena4v4] Built multi-level 62x52 CS-style compound at {transform.position}");
        }

        private void ClearStrayPropsInsideArena(Vector3 center)
        {
            Collider[] overlaps = Physics.OverlapBox(
                center + new Vector3(0f, 3.8f, 4f),
                new Vector3(44.5f, 5.5f, 44.5f),
                Quaternion.identity,
                ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider c = overlaps[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                string n = c.gameObject.name;
                if (n.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Pine", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Bush", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Rock", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    c.gameObject.SetActive(false);
                }
            }
        }

        public void NotifyPlayerExitedArena()
        {
            _walkInCooldownUntil = Time.time + 4.2f;
        }

        private void Update()
        {
            if (_match == null || _match.IsPlayerActive || Time.time < _walkInCooldownUntil) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.CurrentMode != ControlMode.OnFoot || mode.IsModalLocked) return;
            if (MainMenuController.IsMenuActive) return;

            Vector3 p = mode.ActiveWorldPosition;
            Vector3 d = p - _walkInGateCenterWorld;
            if (Mathf.Abs(d.y) > 2.2f) return;
            if (Mathf.Abs(d.x) <= 3.1f && Mathf.Abs(d.z) <= 2.1f)
            {
                mode.StartArenaSport(_match);
            }
        }

        private static float SampleGroundY(Vector3 center)
        {
            float best = float.NegativeInfinity;
            for (int ix = -2; ix <= 2; ix++)
            for (int iz = -2; iz <= 2; iz++)
            {
                Vector3 p = new Vector3(center.x + ix * 14f, 220f, center.z + iz * 11f);
                RaycastHit[] hits = Physics.RaycastAll(p, Vector3.down, 440f, ~0, QueryTriggerInteraction.Ignore);
                float groundY = float.NegativeInfinity;
                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null) continue;
                    float y = hits[i].point.y;
                    // Ignore underwater seabed / deep void colliders below the island surface (-0.35m)
                    // and ignore high building roofs / tall props (> 2.5m).
                    if (y < -0.35f || y > 2.5f) continue;
                    string n = col.gameObject.name;
                    if (n.IndexOf("Seabed", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Roof", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    // Prefer flat walkable ground surfaces over low props/vehicles/fences.
                    if (hits[i].normal.y < 0.90f) continue;
                    if (y > groundY) groundY = y;
                }
                if (!float.IsNegativeInfinity(groundY) && groundY > best) best = groundY;
            }
            return float.IsNegativeInfinity(best) ? 0f : Mathf.Max(0f, best);
        }

        private void BuildEntranceGateAndRoad(TacticalArenaMatch match)
        {
            Transform ext = new GameObject("TacticalArena_EntranceComplex").transform;
            ext.SetParent(transform, false);

            Material asphalt = TacticalArenaMap.TexMat("MAT_TactRoad", new Color(0.76f, 0.77f, 0.80f), "hamidiye_asphalt", new Vector2(3f, 8f), 0.22f);


            float gz = 26.5f * TacticalArenaMap.MapScale; // 35.51f — sits flush on the expanded 83x70 north wall!
            TacticalArenaMap.Box("AccessRoad", ext, new Vector3(0f, 0.01f, gz + 16.0f), new Vector3(9.8f, 0.04f, 26f), asphalt, collider: false);
            TacticalArenaMap.Box("EntrancePlaza", ext, new Vector3(0f, 0.015f, gz + 5.5f), new Vector3(28f, 0.04f, 12f), asphalt, collider: false);
            WorldKit.Place("Arena_Gate", ext, new Vector3(0f, 0f, gz));
            // Monumental Sandstone + Stone-Plinth Reinforced Gatehouse Pillars (Left & Right at x = ±4.55m)
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 4.55f;
                string tag = side < 0 ? "L" : "R";
                // Cut-stone heavy plinth base
                TacticalArenaMap.Solid("GatePlinth_" + tag, ext, new Vector3(px, 0.48f, gz), new Vector3(1.55f, 0.96f, 1.55f));
                // Weathered masonry core column
                TacticalArenaMap.Solid("GateTower_" + tag, ext, new Vector3(px, 3.20f, gz), new Vector3(1.28f, 4.70f, 1.28f));
                // Security bollard with subtle amber cap flanking the driveway
                TacticalArenaMap.Solid("BollardBase_" + tag, ext, new Vector3(side * 3.55f, 0.42f, gz + 2.55f), new Vector3(0.32f, 0.84f, 0.32f));
            }

            // Heavy Steel Bridge Lintel & Cantilevered Tactical Canopy (spanned cleanly between the masonry towers)
            TacticalArenaMap.Solid("GateBridgeCore", ext, new Vector3(0f, 5.18f, gz), new Vector3(8.20f, 1.72f, 1.15f));

            // Properly sized, high-contrast typography with generous margins inside the 9.10m slate panel
            TacticalArenaMap.Label(ext, new Vector3(0f, 5.38f, gz + 0.60f), "TAKTİK ARENA  ·  4v4", 0.078f, Color.white, facingNorth: true);
            TacticalArenaMap.Label(ext, new Vector3(0f, 4.86f, gz + 0.60f), "REKABETÇİ  ·  HÜCUM / SAVUNMA  ·  FPS / TPS", 0.042f, new Color(0.98f, 0.78f, 0.24f), facingNorth: true);

            // Clean, subtle threshold guide line + dark readable entry plaque (replaces blinding white floor slab!)
            TacticalArenaMap.Label(ext, new Vector3(0f, 0.075f, gz + 1.85f), "▶  4v4 MAÇA GİR  ◀", 0.056f, new Color(0.98f, 0.80f, 0.28f), facingNorth: true);

            // Authentic Tactical Checkpoint Fortifications flanking the Entrance Plaza
            TacticalArenaMap.BuildJerseyBarrier(ext, "EntryBarrierL", new Vector3(-7.6f, 0.02f, gz + 3.4f));
            TacticalArenaMap.BuildJerseyBarrier(ext, "EntryBarrierR", new Vector3( 7.6f, 0.02f, gz + 3.4f));
            TacticalArenaMap.BuildSandbagWall(ext, "EntrySandbagsL", new Vector3(-7.2f, 0.02f, gz + 1.5f), 2.8f);
            TacticalArenaMap.BuildSandbagWall(ext, "EntrySandbagsR", new Vector3( 7.2f, 0.02f, gz + 1.5f), 2.8f);
            TacticalArenaMap.BuildFramedCrate(ext, "EntryCrateL1", new Vector3(-10.2f, 0.65f, gz + 1.9f), new Vector3(1.3f, 1.3f, 1.3f));
            TacticalArenaMap.BuildFramedCrate(ext, "EntryCrateR1", new Vector3( 10.2f, 0.65f, gz + 1.9f), new Vector3(1.3f, 1.3f, 1.3f));
            TacticalArenaMap.BuildBarrel(ext, "EntryBarrelL", new Vector3(-9.2f, 0.52f, gz + 3.1f), 1);
            TacticalArenaMap.BuildBarrel(ext, "EntryBarrelR", new Vector3( 9.2f, 0.52f, gz + 3.1f), 2);

            GameObject trigGo = new GameObject("TacticalArena_EntryTrigger");
            trigGo.transform.SetParent(match.transform, false);
            trigGo.transform.localPosition = new Vector3(0f, 0.25f, gz + 1.9f);
            InteractableTrigger trig = trigGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.SportsArena, "sport_tactical_arena", "ui.btn.interact", 4.5f);
            trig.SetCustomPrompt(
                "4v4 Taktik Arena'ya Gir (FPS / TPS CS Maçı)",
                "Enter 4v4 Tactical Arena (FPS / TPS CS Match)");

            _walkInGateCenterWorld = transform.TransformPoint(new Vector3(0f, 0.2f, gz - 0.3f));
            Vector3 returnWorld = transform.TransformPoint(new Vector3(0f, 0.14f, gz + 7.5f));
            match.SetReturnPoint(returnWorld, Quaternion.Euler(0f, 0f, 0f), this);
        }
    }

    /// <summary>
    /// 62m × 52m Dust2/Mirage-inspired multi-level CS-style 4v4 tactical compound:
    /// - Elevated Site A platform (+1.25m) with walkable South & North ramps + triple crate stack
    /// - Mid Lane with sandstone connector archways & staggered double steel doors
    /// - Site B Industrial Warehouse canopy with trusses, containers, parked tactical van & oil barrels
    /// - Corner watchtowers, floodlights, callout zones, and an unobstructed 21-node bot graph.
    /// </summary>
    public static class TacticalArenaMap
    {
        public const float MapScale = 1.34f;
        public const float HeightScale = 1.08f;
        public const float HalfWidth = 31.0f * MapScale;
        public const float HalfDepth = 26.0f * MapScale;
        public const float SiteAHeight = 1.25f * HeightScale;

        public static readonly Vector3 SiteACenterLocal = new Vector3(-20f * MapScale, SiteAHeight, 9f * MapScale);
        public static readonly Vector3 SiteBCenterLocal = new Vector3(20f * MapScale, 0f, 9f * MapScale);
        public const float SiteRadius = 4.8f * MapScale;

        public static readonly Vector3[] BlueSpawns =
        {
            new Vector3(-2f * MapScale, 0f, -21f * MapScale),
            new Vector3(-6f * MapScale, 0f, -21f * MapScale),
            new Vector3( 2f * MapScale, 0f, -21f * MapScale),
            new Vector3( 6f * MapScale, 0f, -21f * MapScale)
        };

        public static readonly Vector3[] RedSpawns =
        {
            new Vector3(-6f * MapScale, 0f, 21f * MapScale),
            new Vector3(-2f * MapScale, 0f, 21f * MapScale),
            new Vector3( 2f * MapScale, 0f, 21f * MapScale),
            new Vector3( 6f * MapScale, 0f, 21f * MapScale)
        };

        private static readonly float[] LaneX = { -20f * MapScale, 0f, 20f * MapScale };
        private static readonly float[] LaneZ = { -21f * MapScale, -15f * MapScale, -8f * MapScale, 0f, 8f * MapScale, 15f * MapScale, 21f * MapScale };

        public static Vector3[] Nodes { get; private set; }
        public static List<int>[] Links { get; private set; }

        private static Shader _lit;

        /// <summary>Exact walkable arena floor height at local (x, z), smoothly handling Site A's elevated deck & ramps.</summary>
        public static float SampleFloorLocalY(Vector3 localPos)
        {
            float ux = localPos.x / MapScale;
            float uz = localPos.z / MapScale;
            // Site A elevated deck: unscaled X in [-27.2..-12.8], Z in [4.5..13.5]
            if (ux >= -27.2f && ux <= -12.8f)
            {
                if (uz >= 4.5f && uz <= 13.5f)
                {
                    return SiteAHeight;
                }
                // South A Long ramp: X in [-23.2..-16.8], Z in [-1.5..4.5]
                if (ux >= -23.2f && ux <= -16.8f && uz >= -1.5f && uz < 4.5f)
                {
                    float t = Mathf.InverseLerp(-1.5f, 4.5f, uz);
                    return t * SiteAHeight;
                }
                // North A Back ramp: X in [-23.2..-16.8], Z in [13.5..19.5]
                if (ux >= -23.2f && ux <= -16.8f && uz > 13.5f && uz <= 19.5f)
                {
                    float t = Mathf.InverseLerp(19.5f, 13.5f, uz);
                    return t * SiteAHeight;
                }
            }
            return 0f;
        }

        public static string GetBombsiteAtLocal(Vector3 localPos)
        {
            float dxA = localPos.x - SiteACenterLocal.x;
            float dzA = localPos.z - SiteACenterLocal.z;
            if (dxA * dxA + dzA * dzA <= SiteRadius * SiteRadius) return "A";

            float dxB = localPos.x - SiteBCenterLocal.x;
            float dzB = localPos.z - SiteBCenterLocal.z;
            if (dxB * dxB + dzB * dzB <= SiteRadius * SiteRadius) return "B";

            return null;
        }

        public static string GetZoneCallout(Vector3 localPos, bool english)
        {
            float ux = localPos.x / MapScale;
            float uz = localPos.z / MapScale;
            if (uz <= -16.5f) return english ? "BLUE SPAWN" : "MAVİ ÜS";
            if (uz >= 16.5f) return english ? "RED SPAWN" : "KIRMIZI ÜS";
            if (ux <= -10.5f)
            {
                if (uz >= 3.5f) return english ? "SITE A (PLATFORM)" : "A BÖLGESİ (PLATFORM)";
                return english ? "A LONG" : "A UZUN";
            }
            if (ux >= 10.5f)
            {
                if (uz >= 3.5f) return english ? "SITE B (WAREHOUSE)" : "B DEPOSU";
                return english ? "B TUNNELS" : "B KORİDOR";
            }
            if (Mathf.Abs(uz) <= 5.5f) return english ? "MID DOORS" : "MİD KAPILAR";
            return english ? "MID LANE" : "ORTA KORİDOR";
        }

        public static Material Mat(Color c, float smoothness = 0.22f, float metallic = 0f)
        {
            if (_lit == null) _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            Material m = new Material(_lit) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        public static Material TexMat(string name, Color tint, string texPrefix, Vector2 tiling, float smoothness = 0.24f, float metallic = 0f)
        {
            Material m = Mat(tint, smoothness, metallic);
            m.name = name;
            if (!string.IsNullOrEmpty(texPrefix))
            {
                Texture2D diff = Resources.Load<Texture2D>($"OurWorldTheme/Textures/{texPrefix}_albedo")
                              ?? Resources.Load<Texture2D>($"OurWorldTheme/Textures/{texPrefix}_diff");
                Texture2D norm = Resources.Load<Texture2D>($"OurWorldTheme/Textures/{texPrefix}_normal");
                if (diff != null && m.HasProperty("_BaseMap"))
                {
                    diff.filterMode = FilterMode.Trilinear;
                    if (diff.anisoLevel < 9) diff.anisoLevel = 9;
                    m.SetTexture("_BaseMap", diff);
                    m.SetTextureScale("_BaseMap", tiling);
                }
                if (norm != null && m.HasProperty("_BumpMap"))
                {
                    norm.filterMode = FilterMode.Trilinear;
                    if (norm.anisoLevel < 9) norm.anisoLevel = 9;
                    if (norm.mipMapBias < 0.22f) norm.mipMapBias = 0.25f;
                    m.EnableKeyword("_NORMALMAP");
                    m.SetTexture("_BumpMap", norm);
                    m.SetTextureScale("_BumpMap", tiling);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.40f);
                }
            }
            return m;
        }

        public static Material EmissiveMat(Color baseCol, Color emissiveCol)
        {
            Material m = Mat(baseCol, 0.35f, 0f);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissiveCol);
            }
            return m;
        }

        public static GameObject Box(string name, Transform parent, Vector3 localCenter, Vector3 size, Material mat, bool collider = true, float yawDeg = 0f, float pitchDeg = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = (yawDeg != 0f || pitchDeg != 0f) ? Quaternion.Euler(pitchDeg, yawDeg, 0f) : Quaternion.identity;
            go.transform.localScale = size;
            if (!collider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
            }
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>Collision without a look of its own.</summary>
        internal static void Solid(string name, Transform parent, Vector3 at, Vector3 size, float yawDeg = 0f)
        {
            WorldKit.Solid(name, parent, at, size).transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        }

        public static TextMesh Label(Transform parent, Vector3 localPos, string text, float size, Color col, bool facingNorth = false, float yawDeg = 0f)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            float rotY = facingNorth ? 180f : yawDeg;
            go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            TextMesh tm = go.AddComponent<TextMesh>();
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null)
            {
                tm.font = f;
                go.GetComponent<MeshRenderer>().sharedMaterial = f.material;
            }
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            return tm;
        }

        public static void Build(Transform root)
        {
            Transform map = new GameObject("TacticalArena_Map").transform;
            map.SetParent(root, false);
            // Expand Dust2/Mirage compound to realistic 83m x 70m CS:GO engagement scale!
            map.localScale = new Vector3(MapScale, HeightScale, MapScale);

            // Real weathered CS:GO Dust2/Mirage PBR materials (zero flat plastic toy colors!)
            Material sandFloor = TexMat("MAT_TactFloor", new Color(0.82f, 0.75f, 0.63f), "ph_sand", new Vector2(18f, 15f), 0.14f);
            Material blueStripe = TexMat("MAT_TactBlueStripe", new Color(0.18f, 0.64f, 1.0f), "hamidiye_concrete_slab", new Vector2(4f, 1f), 0.28f);
            Material redStripe = TexMat("MAT_TactRedStripe", new Color(0.95f, 0.24f, 0.22f), "hamidiye_concrete_slab", new Vector2(4f, 1f), 0.28f);

            // Look of the compound: kit models. The Solid calls below are its collision.
            WorldKit.Place("Arena_Walls", map, Vector3.zero);
            WorldKit.Place("Arena_SiteA", map, Vector3.zero);
            WorldKit.Place("Arena_SiteB", map, Vector3.zero);
            WorldKit.Place("Arena_Door", map, new Vector3(-4.2f, 0f, 0.35f), 7f);
            WorldKit.Place("Arena_Door", map, new Vector3(4.2f, 0f, -0.35f), -7f);

            // 1. Base Floor + Perimeter Compound Walls with Cut-Stone Plinths & Parapet Cap Trim
            Box("Floor", map, new Vector3(0f, -0.15f, 0f), new Vector3(62.4f, 0.3f, 52.4f), sandFloor);
            Solid("WallS", map, new Vector3(0f, 1.7f, -26.3f), new Vector3(62.8f, 7.4f, 0.75f));
            Solid("WallE", map, new Vector3(31.3f, 1.7f, 0f), new Vector3(0.75f, 7.4f, 52.8f));
            Solid("WallW", map, new Vector3(-31.3f, 1.7f, 0f), new Vector3(0.75f, 7.4f, 52.8f));
            Solid("WallN_Left", map, new Vector3(-17.6f, 1.7f, 26.3f), new Vector3(27.6f, 7.4f, 0.75f));
            Solid("WallN_Right", map, new Vector3(17.6f, 1.7f, 26.3f), new Vector3(27.6f, 7.4f, 0.75f));
            // Cut-stone ground plinths (taş süpürgelik)
            // Parapet cap trim along perimeter top

            // 2. Dividing Lane Walls with Dust2/Mirage Sandstone Connector Archways & Stone Plinths at Z = 0!
            foreach (float x in new[] { -10.5f, 10.5f })
            {
                Solid("LaneWall_S", map, new Vector3(x, 1.95f, -7.8f), new Vector3(0.85f, 3.9f, 8.4f));
                Solid("LaneWall_N", map, new Vector3(x, 1.95f, 7.8f), new Vector3(0.85f, 3.9f, 8.4f));
                // Archway overhead lintel spanning Z = -3.6..+3.6 at Y = 3.65m (walkable underneath!)
            }

            // 3. Elevated SITE A Platform (+1.25m local -> +1.35m world with HeightScale=1.08) + Walkable Ramps
            const float siteALocalY = SiteAHeight / HeightScale;
            Solid("SiteA_Deck", map, new Vector3(-20f, siteALocalY * 0.5f, 9f), new Vector3(14.4f, siteALocalY, 9.0f));
            // Smooth visual + collider ramps (Z = -1.5..4.5 and Z = 13.5..19.5)
            // Low tactical safety rails flanking A ramps
            Solid("SiteA_RailSL", map, new Vector3(-24.8f, siteALocalY + 0.45f, 4.6f), new Vector3(4.2f, 0.9f, 0.24f));
            Solid("SiteA_RailSR", map, new Vector3(-15.2f, siteALocalY + 0.45f, 4.6f), new Vector3(4.2f, 0.9f, 0.24f));

            // Site A triple-box tactical cover with oak corner battens, olive canvas tarp & pallets
            BuildFramedCrate(map, "SiteA_Crate1", new Vector3(-15.8f, siteALocalY + 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildFramedCrate(map, "SiteA_Crate2", new Vector3(-15.8f, siteALocalY + 1.90f, 9.2f), new Vector3(1.2f, 1.2f, 1.2f));
            BuildFramedCrate(map, "SiteA_Crate3", new Vector3(-14.5f, siteALocalY + 0.65f, 10.3f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildFramedCrate(map, "SiteA_CrateW", new Vector3(-25.0f, siteALocalY + 0.65f, 10.6f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildBarrel(map, "SiteA_Barrel1", new Vector3(-25.2f, siteALocalY + 0.52f, 6.2f), 0);
            BuildPallet(map, "SiteA_Pallet", new Vector3(-25.1f, siteALocalY + 0.07f, 8.2f));
            BuildCableSpool(map, "SiteA_Spool", new Vector3(-14.4f, siteALocalY, 6.2f));

            // 4. SITE B Industrial Warehouse Shed (Steel Canopy + Trusses + Cargo Containers + Tactical Van!)
            // 4 Warehouse Steel Support Columns with Concrete Plinth Bases
            Vector3[] bCols =
            {
                new Vector3(14.0f, 0f, 4.2f), new Vector3(28.8f, 0f, 4.2f),
                new Vector3(14.0f, 0f, 15.8f), new Vector3(28.8f, 0f, 15.8f)
            };
            for (int i = 0; i < bCols.Length; i++)
            {
                Solid($"SiteB_Col_{i}", map, bCols[i] + Vector3.up * 2.35f, new Vector3(0.36f, 4.7f, 0.36f));
            }
            // Overhead warm warehouse strip lights + night illumination
            GameObject bLamp1 = WorldKit.Place("Arena_Lamp", map, new Vector3(20f, 4.32f, 7.5f));
            WorldKit.Place("Arena_Lamp", map, new Vector3(20f, 4.32f, 12.5f));
            AttachFloodNightLight(bLamp1, new Color(1.0f, 0.88f, 0.68f), 2.2f, 16f);

            // Site B Tactical Cover (framed crates + ribbed barrels + pallets + spool)
            BuildFramedCrate(map, "SiteB_Crate1", new Vector3(15.6f, 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildFramedCrate(map, "SiteB_Crate2", new Vector3(15.6f, 1.90f, 9.2f), new Vector3(1.2f, 1.2f, 1.2f));
            BuildFramedCrate(map, "SiteB_Crate3", new Vector3(14.4f, 0.65f, 10.4f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildFramedCrate(map, "SiteB_CrateE", new Vector3(24.6f, 0.65f, 4.0f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildBarrel(map, "SiteB_Barrel1", new Vector3(24.8f, 0.52f, 12.4f), 1);
            BuildBarrel(map, "SiteB_Barrel2", new Vector3(25.6f, 0.52f, 11.7f), 0);
            BuildPallet(map, "SiteB_Pallet", new Vector3(24.4f, 0.07f, 6.2f));
            BuildCableSpool(map, "SiteB_Spool", new Vector3(15.0f, 0f, 13.8f));

            // 5. Classic CS Mid Double Doors + Mid Crate Stacks + Steel Hinge Straps
            Solid("MidDoor_L", map, new Vector3(-4.2f, 1.95f, 0.35f), new Vector3(4.6f, 3.9f, 0.45f), 7f);
            Solid("MidDoor_R", map, new Vector3(4.2f, 1.95f, -0.35f), new Vector3(4.6f, 3.9f, 0.45f), -7f);
            BuildFramedCrate(map, "MidCrate_SW1", new Vector3(-5.6f, 0.65f, -8.5f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildFramedCrate(map, "MidCrate_SW2", new Vector3(-5.6f, 1.85f, -8.5f), new Vector3(1.2f, 1.2f, 1.2f));
            BuildFramedCrate(map, "MidCrate_NE1", new Vector3(5.6f, 0.65f, 8.5f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildFramedCrate(map, "MidCrate_NE2", new Vector3(5.6f, 1.85f, 8.5f), new Vector3(1.2f, 1.2f, 1.2f));
            BuildFramedCrate(map, "MidCrate_SE", new Vector3(5.6f, 0.65f, -9.2f), new Vector3(1.3f, 1.3f, 1.3f));
            BuildFramedCrate(map, "MidCrate_NW", new Vector3(-5.6f, 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f));

            // 6. Shipping Containers (with realistic side steel ribs!) & Parked Tactical Armored Van in B Long!
            BuildContainer(map, "Container_A_Olive", new Vector3(-26.8f, 1.35f, -8.5f), new Vector3(4.8f, 2.7f, 2.5f), new Color32(96, 116, 80, 255));
            BuildContainer(map, "Container_B_Blue", new Vector3(26.8f, 1.35f, 9.5f), new Vector3(4.6f, 2.7f, 2.5f), new Color32(66, 104, 138, 255));
            BuildContainer(map, "Container_BackW", new Vector3(-26.2f, 1.35f, 21.0f), new Vector3(5.2f, 2.7f, 2.5f), new Color32(156, 76, 58, 255));
            BuildContainer(map, "Container_BackE", new Vector3(26.2f, 1.35f, -21.0f), new Vector3(5.2f, 2.7f, 2.5f), new Color32(96, 116, 80, 255));
            BuildTacticalCoverVan(map, new Vector3(26.2f, 0f, -8.5f));

            // 7. Sandbag Fortifications, Battle-Scarred War Debris & Spawn Cover Barriers
            BuildJerseyBarrier(map, "SpawnCover_BlueL", new Vector3(-4.2f, 0f, -17.2f));
            BuildJerseyBarrier(map, "SpawnCover_BlueR", new Vector3(4.2f, 0f, -17.2f));
            BuildJerseyBarrier(map, "SpawnCover_RedL", new Vector3(-4.2f, 0f, 17.2f));
            BuildJerseyBarrier(map, "SpawnCover_RedR", new Vector3(4.2f, 0f, 17.2f));
            BuildSandbagWall(map, "Sandbag_ALong", new Vector3(-24.4f, 0f, -13.5f), 2.6f);
            BuildSandbagWall(map, "Sandbag_ALong2", new Vector3(-15.2f, 0f, -6.5f), 2.2f);
            BuildSandbagWall(map, "Sandbag_BLong", new Vector3(15.2f, 0f, -6.5f), 2.2f);
            BuildBattleScarCluster(map, "WarScar_ALong", new Vector3(-27.8f, 0f, -16.5f));
            BuildBattleScarCluster(map, "WarScar_BTunnel", new Vector3(27.6f, 0f, -15.4f));

            // Directional Tactical Wall Callout Signs ("<- SITE A", "MID", "SITE B ->")
            BuildWallSign(map, new Vector3(-10.5f, 2.75f, -11.4f), 0f, "← SITE A");
            BuildWallSign(map, new Vector3(0f, 4.02f, -0.48f), 0f, "▲ MID ▲");
            BuildWallSign(map, new Vector3(10.5f, 2.75f, -11.4f), 0f, "SITE B →");
            BuildWallSign(map, new Vector3(-10.02f, 2.65f, -7.8f), -90f, "← SITE A");
            BuildWallSign(map, new Vector3(10.02f, 2.65f, -7.8f), 90f, "SITE B →");
            BuildWallSign(map, new Vector3(-10.02f, 2.65f, 7.8f), -90f, "SITE A →");
            BuildWallSign(map, new Vector3(10.02f, 2.65f, 7.8f), 90f, "← SITE B");

            // Team Spawn Stripes & Painted Bombsite A (elevated) & B zones (using unscaled map coordinates!)
            Box("BlueSpawnStripe", map, new Vector3(0f, 0.018f, -19.2f), new Vector3(18f, 0.02f, 0.38f), blueStripe, collider: false);
            Box("RedSpawnStripe", map, new Vector3(0f, 0.018f, 19.2f), new Vector3(18f, 0.02f, 0.38f), redStripe, collider: false);
            BuildBombsiteVisual(map, "SiteA", new Vector3(-20f, siteALocalY, 9f), "A");
            BuildBombsiteVisual(map, "SiteB", new Vector3(20f, 0.02f, 9f), "B");

            // 8. 4 Corner Watchtowers & Night-Reactive Industrial Arena Floodlights
            Vector3[] towers =
            {
                new Vector3(-29.2f, 0f, -24.2f), new Vector3(-29.2f, 0f, 24.2f),
                new Vector3( 29.2f, 0f, -24.2f), new Vector3( 29.2f, 0f, 24.2f)
            };
            for (int i = 0; i < towers.Length; i++)
            {
                GameObject tower = WorldKit.Place("Arena_Tower", map, towers[i]);
                AttachFloodNightLight(tower, new Color(1.0f, 0.90f, 0.72f), 2.8f, 26f, 7.3f);
            }

            // 9. CS2 Source-2 Sunlit Dust2 / Mirage Street Paving, Bazaar Canopies, Arches & Upper-Story Town Skyline
            BuildCs2DustMirageArchitecture(map);

            BuildGraph();
        }

        private static void BuildCs2DustMirageArchitecture(Transform map)
        {
            Transform deco = new GameObject("CS2_DustMirage_SkylineAndStreets").transform;
            deco.SetParent(map, false);

            Material cobbleRoad = TexMat("MAT_CS2Cobble", new Color(0.74f, 0.69f, 0.60f), "ph_cobblestone", new Vector2(5f, 14f), 0.18f);
            Material cobbleWide = TexMat("MAT_CS2CobblePlaza", new Color(0.72f, 0.67f, 0.58f), "ph_cobblestone", new Vector2(10f, 3f), 0.18f);

            // Cobbled lanes
            Box("MidCobbleRoad", deco, new Vector3(0f, 0.020f, 0f), new Vector3(6.6f, 0.040f, 36.8f), cobbleRoad, collider: false);
            Box("ALongCobbleRoad", deco, new Vector3(-20.0f, 0.020f, -10.8f), new Vector3(5.8f, 0.040f, 15.2f), cobbleRoad, collider: false);
            Box("BLongCobbleRoad", deco, new Vector3( 20.0f, 0.020f, -8.8f), new Vector3(5.8f, 0.040f, 19.2f), cobbleRoad, collider: false);
            Box("SouthSpawnPlaza", deco, new Vector3(0f, 0.013f, -21.5f), new Vector3(44.0f, 0.026f, 6.2f), cobbleWide, collider: false);
            Box("NorthSpawnPlaza", deco, new Vector3(0f, 0.013f,  21.5f), new Vector3(44.0f, 0.026f, 6.2f), cobbleWide, collider: false);

            WorldKit.Place("Arena_Pergola", deco, new Vector3(-20f, 4.55f, -14.6f));
            BuildWallAwning(deco, "Awning_ALong1", new Vector3(-29.75f, 3.65f, -11.5f), 90f, 6.4f, 2.2f, 0);
            BuildWallAwning(deco, "Awning_ALong2", new Vector3(-29.75f, 3.65f,  -2.2f), 90f, 5.6f, 2.1f, 3);
            BuildWallAwning(deco, "Awning_BLong1", new Vector3( 29.75f, 3.65f, -12.0f), -90f, 6.4f, 2.2f, 5);
            BuildWallAwning(deco, "Awning_SouthM", new Vector3(-11.5f, 3.70f, -24.75f), 0f, 7.2f, 2.1f, 3);
            BuildWallAwning(deco, "Awning_SouthE", new Vector3( 11.5f, 3.70f, -24.75f), 0f, 7.2f, 2.1f, 0);

            // Upper storeys of the town looking over the wall
            BuildSkylineHouse(deco, "SkyHouse_W1", "Arena_HouseA", new Vector3(-33.4f, 5.4f, -13.5f), new Vector3(4.6f, 4.4f, 11.5f), 90f);
            BuildSkylineHouse(deco, "SkyHouse_W2", "Arena_HouseB", new Vector3(-33.2f, 5.4f,   1.5f), new Vector3(4.4f, 5.2f, 10.2f), 90f);
            BuildSkylineHouse(deco, "SkyHouse_W3", "Arena_HouseC", new Vector3(-33.5f, 5.4f,  15.0f), new Vector3(4.6f, 4.0f, 11.0f), 90f);
            BuildSkylineHouse(deco, "SkyHouse_E1", "Arena_HouseB", new Vector3( 33.4f, 5.4f, -14.0f), new Vector3(4.6f, 4.8f, 11.2f), -90f);
            BuildSkylineHouse(deco, "SkyHouse_E2", "Arena_HouseA", new Vector3( 33.5f, 5.4f,  -1.0f), new Vector3(4.4f, 3.9f,  9.6f), -90f);
            BuildSkylineHouse(deco, "SkyHouse_E3", "Arena_HouseC", new Vector3( 33.4f, 5.4f,  16.5f), new Vector3(4.6f, 4.6f, 10.4f), -90f);
            BuildSkylineHouse(deco, "SkyHouse_S1", "Arena_HouseB", new Vector3(-16.0f, 5.4f, -28.4f), new Vector3(12.4f, 4.6f, 4.4f), 0f);
            BuildSkylineHouse(deco, "SkyHouse_S2", "Arena_HouseA", new Vector3(  0.0f, 5.4f, -28.6f), new Vector3(11.0f, 5.4f, 4.6f), 0f);
            BuildSkylineHouse(deco, "SkyHouse_S3", "Arena_HouseC", new Vector3( 16.0f, 5.4f, -28.4f), new Vector3(12.4f, 4.3f, 4.4f), 0f);

            WorldKit.Place("Arena_Palace", deco, new Vector3(-24.5f, 5.4f, 28.8f), 180f);
            WorldKit.Place("Arena_Comms", deco, new Vector3(-25.0f, SiteAHeight / HeightScale + 1.29f, 10.6f), 140f);
        }

        private static void BuildWallAwning(Transform parent, string name, Vector3 pos, float yawDeg, float width, float depth, int accent)
        {
            WorldKit.Place("Arena_Awning", parent, pos, Quaternion.Euler(0f, yawDeg, 0f), new Vector3(width / 6.4f, 1f, depth / 2.2f), WorldKit.Accent(accent), name: name);
        }

        private static void BuildSkylineHouse(Transform parent, string name, string model, Vector3 baseCenter, Vector3 size, float faceYawDeg)
        {
            bool side = Mathf.Abs(faceYawDeg) > 45f;
            float wide = side ? size.z : size.x, deep = side ? size.x : size.z;
            WorldKit.Place(model, parent, baseCenter, Quaternion.Euler(0f, faceYawDeg, 0f), new Vector3(wide / (model == "Arena_HouseB" ? 11f : 11.5f), size.y / 4.5f, deep / 4.5f), name: name);
        }

        internal static void BuildFramedCrate(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            WorldKit.Place("Arena_Crate", parent, pos - Vector3.up * (size.y * 0.5f), Quaternion.Euler(0f, 90f * (name.Length % 4), 0f), size / 1.3f, name: name + "_Look");
            Solid(name, parent, pos, size);
        }

        internal static void BuildBarrel(Transform parent, string name, Vector3 pos, int accent)
        {
            WorldKit.Place("Service_Drum", parent, pos - Vector3.up * 0.52f, Quaternion.Euler(0f, name.Length * 40f, 0f), new Vector3(1.18f, 1.18f, 1.18f), WorldKit.Accent(accent), name: name + "_Look");
            Solid(name, parent, pos, new Vector3(0.64f, 1.04f, 0.64f));
        }

        private static void BuildPallet(Transform parent, string name, Vector3 pos)
        {
            WorldKit.Place("Arena_Pallet", parent, pos - Vector3.up * 0.06f, 6f);
        }

        private static void BuildCableSpool(Transform parent, string name, Vector3 floorPos)
        {
            WorldKit.Place("Arena_Spool", parent, floorPos, name.Length * 25f);
            Solid(name + "_Core", parent, floorPos + Vector3.up * 0.48f, new Vector3(0.9f, 0.96f, 0.9f));
        }

        internal static void BuildJerseyBarrier(Transform parent, string name, Vector3 floorPos)
        {
            WorldKit.Place("Arena_Jersey", parent, floorPos);
            Solid(name, parent, floorPos + Vector3.up * 0.72f, new Vector3(2.8f, 1.44f, 0.55f));
        }

        internal static void BuildSandbagWall(Transform parent, string name, Vector3 floorPos, float width)
        {
            WorldKit.Place("Arena_Sandbags", parent, floorPos, Quaternion.identity, new Vector3(width / 2.4f, 1f, 1f));
            Solid(name, parent, floorPos + Vector3.up * 0.52f, new Vector3(width, 1.04f, 0.72f));
        }

        private static void BuildBattleScarCluster(Transform parent, string name, Vector3 floorPos)
        {
            WorldKit.Place("Arena_Scar", parent, floorPos, name.Length * 30f);
            Solid(name + "_BurnedBarrel", parent, floorPos + Quaternion.Euler(0f, name.Length * 30f, 0f) * new Vector3(-0.35f, 0.50f, 0.20f), new Vector3(0.62f, 1f, 0.62f));
        }

        private static void BuildWallSign(Transform parent, Vector3 pos, float yawDeg, string text)
        {
            WorldKit.Place("Arena_Sign", parent, pos, yawDeg);
            Label(parent, pos + Quaternion.Euler(0f, yawDeg, 0f) * new Vector3(0f, 0f, -0.02f), text, 0.068f, new Color(1f, 0.88f, 0.30f), facingNorth: false, yawDeg: yawDeg);
        }

        private static void AttachFloodNightLight(GameObject fixture, Color col, float intensity, float range, float up = -0.35f)
        {
            if (fixture == null) return;
            GameObject lGo = new GameObject("FloodPointLight");
            lGo.transform.SetParent(fixture.transform, false);
            lGo.transform.localPosition = new Vector3(0f, up, 0f);
            Light lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = col;
            lt.intensity = intensity;
            lt.range = range;
            lt.shadows = LightShadows.None;
            NightLight nl = lGo.AddComponent<NightLight>();
            nl.Configure(lt, null, col * 2.4f); // the lamp glass glows through the kit shader
        }

        private static void BuildContainer(Transform parent, string name, Vector3 pos, Vector3 size, Color32 paint)
        {
            WorldKit.Place("Arena_Container", parent, pos - Vector3.up * (size.y * 0.5f), Quaternion.Euler(0f, pos.x > 0f ? 180f : 0f, 0f), new Vector3(size.x / 5f, size.y / 2.7f, size.z / 2.5f), WorldKit.Tint(paint), name: name + "_Look");
            Solid(name, parent, pos, size);
        }

        private static void BuildTacticalCoverVan(Transform parent, Vector3 pos)
        {
            Transform v = new GameObject("TacticalCoverVan").transform;
            v.SetParent(parent, false);
            v.localPosition = pos;
            v.localRotation = Quaternion.Euler(0f, -14f, 0f);
            WorldKit.Place("Arena_Van", v, Vector3.zero);
            Solid("VanBody", v, new Vector3(0f, 1.15f, 0f), new Vector3(2.1f, 1.55f, 4.6f));
            Solid("VanHood", v, new Vector3(0f, 0.88f, 2.65f), new Vector3(1.95f, 0.92f, 1.15f));
        }

        private static void BuildBombsiteVisual(Transform map, string id, Vector3 unscaledCenter, string letter)
        {
            float r = (SiteRadius / MapScale) - 0.35f;
            WorldKit.Place("Arena_BombPad", map, unscaledCenter + Vector3.up * 0.012f, Quaternion.identity, new Vector3(r / 4.4f, 1f, r / 4.4f), name: id + "_Paint");

            TextMesh floorStencil = Label(map, unscaledCenter + new Vector3(0f, 0.042f, 0f), letter, 0.34f, new Color(1f, 0.84f, 0.18f));
            floorStencil.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MeshRenderer stencilMr = floorStencil.GetComponent<MeshRenderer>();
            if (stencilMr != null) stencilMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float wallX = unscaledCenter.x < 0f ? -11.02f : 11.02f;
            float signYaw = unscaledCenter.x < 0f ? 90f : -90f;
            Label(map, new Vector3(wallX, unscaledCenter.y + 2.4f, unscaledCenter.z), $"[ SITE {letter} ]", 0.135f, new Color(1f, 0.84f, 0.18f), facingNorth: false, yawDeg: signYaw);
        
        }

        /// <summary>
        /// Lightweight drifting desert dust motes across the compound for CS:GO Dust2 battlefield atmosphere.
        /// </summary>
        public static void BuildBattlefieldAtmosphere(Transform root)
        {
            if (root == null) return;
            GameObject dustGo = new GameObject("TacticalArena_DesertDustFX");
            dustGo.transform.SetParent(root, false);
            dustGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);

            ParticleSystem ps = dustGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 44;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            main.startColor = new Color(0.88f, 0.80f, 0.66f, 0.26f);
            main.gravityModifier = -0.01f;

            var emission = ps.emission;
            emission.rateOverTime = 6.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(HalfWidth * 1.65f, 3.8f, HalfDepth * 1.65f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.14f);
            vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);

            ParticleSystemRenderer psr = dustGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                if (pShader != null)
                {
                    Material dustMat = new Material(pShader);
                    Color dc = new Color(0.88f, 0.80f, 0.66f, 0.24f);
                    dustMat.color = dc;
                    if (dustMat.HasProperty("_BaseColor")) dustMat.SetColor("_BaseColor", dc);
                    psr.sharedMaterial = dustMat;
                }
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void BuildGraph()
        {
            int lanes = LaneX.Length, rows = LaneZ.Length;
            Nodes = new Vector3[lanes * rows];
            Links = new List<int>[Nodes.Length];
            for (int l = 0; l < lanes; l++)
            for (int r = 0; r < rows; r++)
            {
                int i = l * rows + r;
                Vector3 pos = new Vector3(LaneX[l], 0f, LaneZ[r]);
                pos.y = SampleFloorLocalY(pos);
                Nodes[i] = pos;
                Links[i] = new List<int>();
            }

            void Link(int a, int b) { Links[a].Add(b); Links[b].Add(a); }

            for (int l = 0; l < lanes; l++)
                for (int r = 0; r + 1 < rows; r++)
                    Link(l * rows + r, l * rows + r + 1);

            int[] crossRows = { 0, 1, 3, 5, 6 };
            foreach (int r in crossRows)
                for (int l = 0; l + 1 < lanes; l++)
                    Link(l * rows + r, (l + 1) * rows + r);
        }

        public static int NearestNode(Vector3 local)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < Nodes.Length; i++)
            {
                float dx = Nodes[i].x - local.x;
                float dz = Nodes[i].z - local.z;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public static List<int> Path(int a, int b)
        {
            var prev = new int[Nodes.Length];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            var q = new Queue<int>();
            q.Enqueue(a);
            prev[a] = -1;
            while (q.Count > 0)
            {
                int n = q.Dequeue();
                if (n == b) break;
                foreach (int m in Links[n])
                {
                    if (prev[m] != -2) continue;
                    prev[m] = n;
                    q.Enqueue(m);
                }
            }
            var path = new List<int>();
            if (prev[b] == -2) return path;
            for (int n = b; n != a && n >= 0; n = prev[n]) path.Add(n);
            path.Reverse();
            return path;
        }
    }
}
