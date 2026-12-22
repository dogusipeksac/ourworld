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
            Material cobble = TacticalArenaMap.TexMat("MAT_TactEntryCobble", new Color(0.68f, 0.66f, 0.63f), "ph_cobblestone", new Vector2(4f, 2f), 0.20f);
            Material plaster = TacticalArenaMap.TexMat("MAT_TactEntryPlaster", new Color(0.86f, 0.82f, 0.74f), "facade_plaster_weathered", new Vector2(2f, 2f), 0.18f);
            Material concrete = TacticalArenaMap.TexMat("MAT_TactEntryConc", new Color(0.66f, 0.67f, 0.69f), "hamidiye_concrete_slab", new Vector2(2f, 2f), 0.22f);
            Material sandbagMat = TacticalArenaMap.TexMat("MAT_TactEntrySandbag", new Color(0.76f, 0.70f, 0.56f), "fabric_linen", new Vector2(2f, 2f), 0.12f);
            Material cratePlank = TacticalArenaMap.TexMat("MAT_EntryCrate", new Color(0.74f, 0.56f, 0.36f), "ph_woodplanks", new Vector2(1.5f, 1.5f), 0.24f);
            Material crateTrim = TacticalArenaMap.Mat(new Color(0.28f, 0.20f, 0.13f), 0.25f, 0.08f);

            Material darkSteel = TacticalArenaMap.Mat(new Color(0.11f, 0.14f, 0.19f), 0.52f, 0.68f);
            Material brushedSteel = TacticalArenaMap.Mat(new Color(0.46f, 0.50f, 0.55f), 0.65f, 0.78f);
            Material signBoardBg = TacticalArenaMap.Mat(new Color(0.06f, 0.09f, 0.14f), 0.32f, 0.22f);
            Material hazardAmber = TacticalArenaMap.Mat(new Color(0.95f, 0.72f, 0.16f), 0.42f, 0.18f);
            Material barrelBlue = TacticalArenaMap.Mat(new Color(0.16f, 0.34f, 0.50f), 0.42f, 0.48f);
            Material barrelOlive = TacticalArenaMap.Mat(new Color(0.26f, 0.34f, 0.22f), 0.38f, 0.40f);
            Material subtleTealLed = TacticalArenaMap.EmissiveMat(new Color(0.12f, 0.68f, 0.64f), new Color(0.12f, 0.62f, 0.58f));
            Material warmLampGlow = TacticalArenaMap.EmissiveMat(new Color(1.0f, 0.94f, 0.80f), new Color(1.25f, 1.12f, 0.88f));

            float gz = 26.5f * TacticalArenaMap.MapScale; // 35.51f — sits flush on the expanded 83x70 north wall!
            TacticalArenaMap.Box("AccessRoad", ext, new Vector3(0f, 0.01f, gz + 16.0f), new Vector3(9.8f, 0.04f, 26f), asphalt, collider: false);
            TacticalArenaMap.Box("EntrancePlaza", ext, new Vector3(0f, 0.015f, gz + 5.5f), new Vector3(28f, 0.04f, 12f), asphalt, collider: false);
            // Cobblestone threshold apron between gate towers
            TacticalArenaMap.Box("ThresholdApron", ext, new Vector3(0f, 0.025f, gz + 0.6f), new Vector3(8.2f, 0.04f, 4.2f), cobble, collider: false);

            // Monumental Sandstone + Stone-Plinth Reinforced Gatehouse Pillars (Left & Right at x = ±4.55m)
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 4.55f;
                string tag = side < 0 ? "L" : "R";
                // Cut-stone heavy plinth base
                TacticalArenaMap.Box("GatePlinth_" + tag, ext, new Vector3(px, 0.48f, gz), new Vector3(1.55f, 0.96f, 1.55f), cobble);
                // Weathered masonry core column
                TacticalArenaMap.Box("GateTower_" + tag, ext, new Vector3(px, 3.20f, gz), new Vector3(1.28f, 4.70f, 1.28f), plaster);
                // Horizontal concrete stringcourse & capstone
                TacticalArenaMap.Box("GateBand_" + tag, ext, new Vector3(px, 3.45f, gz), new Vector3(1.42f, 0.20f, 1.42f), concrete, collider: false);
                TacticalArenaMap.Box("GateCap_" + tag, ext, new Vector3(px, 5.72f, gz), new Vector3(1.56f, 0.34f, 1.56f), concrete, collider: false);
                // Inner structural dark-steel H-beam lining the opening
                TacticalArenaMap.Box("GateSteelPost_" + tag, ext, new Vector3(side * 3.84f, 2.75f, gz), new Vector3(0.24f, 5.50f, 0.62f), darkSteel, collider: false);
                // Security bollard with subtle amber cap flanking the driveway
                TacticalArenaMap.Box("BollardBase_" + tag, ext, new Vector3(side * 3.55f, 0.42f, gz + 2.55f), new Vector3(0.32f, 0.84f, 0.32f), darkSteel);
                TacticalArenaMap.Box("BollardTop_" + tag, ext, new Vector3(side * 3.55f, 0.88f, gz + 2.55f), new Vector3(0.34f, 0.10f, 0.34f), hazardAmber, collider: false);
            }

            // Heavy Steel Bridge Lintel & Cantilevered Tactical Canopy (spanned cleanly between the masonry towers)
            TacticalArenaMap.Box("GateBridgeCore", ext, new Vector3(0f, 5.18f, gz), new Vector3(8.20f, 1.72f, 1.15f), darkSteel);
            TacticalArenaMap.Box("GateTopCoping", ext, new Vector3(0f, 6.12f, gz), new Vector3(10.65f, 0.24f, 1.50f), concrete, collider: false);
            TacticalArenaMap.Box("GateCanopyAwning", ext, new Vector3(0f, 4.28f, gz + 0.85f), new Vector3(8.10f, 0.14f, 1.35f), darkSteel, collider: false);
            TacticalArenaMap.Box("GateCanopyTrim", ext, new Vector3(0f, 4.28f, gz + 1.54f), new Vector3(8.14f, 0.10f, 0.08f), hazardAmber, collider: false);

            // Overhead Downward Security Lamps under the canopy
            for (int side = -1; side <= 1; side += 2)
            {
                TacticalArenaMap.Box(side < 0 ? "CanopyLampL" : "CanopyLampR", ext,
                    new Vector3(side * 2.4f, 4.18f, gz + 0.92f), new Vector3(0.95f, 0.08f, 0.28f), warmLampGlow, collider: false);
            }

            // Crisp Dark-Slate Recessed Signboard framed by Brushed Steel & Tactical Gold Accent Bar (ZERO text overflow!)
            TacticalArenaMap.Box("SignOuterFrame", ext, new Vector3(0f, 5.20f, gz + 0.60f), new Vector3(9.40f, 1.62f, 0.14f), brushedSteel, collider: false);
            TacticalArenaMap.Box("SignInnerSlate", ext, new Vector3(0f, 5.20f, gz + 0.66f), new Vector3(9.10f, 1.38f, 0.08f), signBoardBg, collider: false);
            TacticalArenaMap.Box("SignGoldBarTop", ext, new Vector3(0f, 5.85f, gz + 0.71f), new Vector3(8.90f, 0.09f, 0.04f), hazardAmber, collider: false);
            TacticalArenaMap.Box("SignTealBarBot", ext, new Vector3(0f, 4.55f, gz + 0.71f), new Vector3(8.90f, 0.07f, 0.04f), subtleTealLed, collider: false);

            // Properly sized, high-contrast typography with generous margins inside the 9.10m slate panel
            TacticalArenaMap.Label(ext, new Vector3(0f, 5.38f, gz + 0.73f), "TAKTİK ARENA  ·  4v4", 0.088f, Color.white, facingNorth: true);
            TacticalArenaMap.Label(ext, new Vector3(0f, 4.86f, gz + 0.73f), "REKABETÇİ  ·  HÜCUM / SAVUNMA  ·  FPS / TPS", 0.042f, new Color(0.98f, 0.78f, 0.24f), facingNorth: true);

            // Clean, subtle threshold guide line + dark readable entry plaque (replaces blinding white floor slab!)
            TacticalArenaMap.Box("ThresholdGuideBar", ext, new Vector3(0f, 0.048f, gz + 0.25f), new Vector3(7.10f, 0.025f, 0.16f), subtleTealLed, collider: false);
            TacticalArenaMap.Box("EntryPromptPlate", ext, new Vector3(0f, 0.052f, gz + 1.85f), new Vector3(4.30f, 0.025f, 0.72f), signBoardBg, collider: false);
            TacticalArenaMap.Label(ext, new Vector3(0f, 0.075f, gz + 1.85f), "▶  4v4 MAÇA GİR  ◀", 0.056f, new Color(0.98f, 0.80f, 0.28f), facingNorth: true);

            // Authentic Tactical Checkpoint Fortifications flanking the Entrance Plaza
            TacticalArenaMap.BuildJerseyBarrier(ext, "EntryBarrierL", new Vector3(-7.6f, 0.02f, gz + 3.4f), concrete, hazardAmber);
            TacticalArenaMap.BuildJerseyBarrier(ext, "EntryBarrierR", new Vector3( 7.6f, 0.02f, gz + 3.4f), concrete, hazardAmber);
            TacticalArenaMap.BuildSandbagWall(ext, "EntrySandbagsL", new Vector3(-7.2f, 0.02f, gz + 1.5f), 2.8f, sandbagMat);
            TacticalArenaMap.BuildSandbagWall(ext, "EntrySandbagsR", new Vector3( 7.2f, 0.02f, gz + 1.5f), 2.8f, sandbagMat);
            TacticalArenaMap.BuildFramedCrate(ext, "EntryCrateL1", new Vector3(-10.2f, 0.65f, gz + 1.9f), new Vector3(1.3f, 1.3f, 1.3f), cratePlank, crateTrim);
            TacticalArenaMap.BuildFramedCrate(ext, "EntryCrateR1", new Vector3( 10.2f, 0.65f, gz + 1.9f), new Vector3(1.3f, 1.3f, 1.3f), cratePlank, crateTrim);
            TacticalArenaMap.BuildBarrel(ext, "EntryBarrelL", new Vector3(-9.2f, 0.52f, gz + 3.1f), barrelBlue, darkSteel);
            TacticalArenaMap.BuildBarrel(ext, "EntryBarrelR", new Vector3( 9.2f, 0.52f, gz + 3.1f), barrelOlive, darkSteel);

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

        private static GameObject Cyl(string name, Transform parent, Vector3 localCenter, Vector3 scale, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = scale;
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
            Material concreteDeck = TexMat("MAT_TactDeck", new Color(0.74f, 0.73f, 0.70f), "hamidiye_concrete_slab", new Vector2(5f, 5f), 0.22f);
            Material sandstoneWall = TexMat("MAT_TactWall", new Color(0.84f, 0.76f, 0.64f), "facade_plaster_weathered", new Vector2(10f, 2f), 0.16f);
            Material innerWallMat = TexMat("MAT_TactInner", new Color(0.76f, 0.68f, 0.56f), "facade_plaster_weathered", new Vector2(5f, 2f), 0.18f);
            Material trimStone = TexMat("MAT_TactTrim", new Color(0.62f, 0.57f, 0.50f), "ph_cobblestone", new Vector2(6f, 1f), 0.18f);
            Material woodCrate = TexMat("MAT_TactCrate", new Color(0.78f, 0.60f, 0.38f), "ph_woodplanks", new Vector2(1.4f, 1.4f), 0.22f);
            Material woodTrim = TexMat("MAT_TactCrateTrim", new Color(0.50f, 0.36f, 0.22f), "wood_oak", new Vector2(2f, 1f), 0.20f);
            Material midDoorMat = TexMat("MAT_TactDoor", new Color(0.32f, 0.25f, 0.19f), "ph_woodplanks", new Vector2(1f, 2f), 0.28f);
            Material roofMat = TexMat("MAT_TactRoof", new Color(0.30f, 0.34f, 0.40f), "metal_brushed", new Vector2(6f, 3f), 0.38f, 0.55f);
            Material containerRed = TexMat("MAT_ContRed", new Color(0.56f, 0.17f, 0.14f), "metal_brushed", new Vector2(3f, 2f), 0.36f, 0.48f);
            Material containerBlue = TexMat("MAT_ContBlue", new Color(0.14f, 0.30f, 0.50f), "metal_brushed", new Vector2(3f, 2f), 0.36f, 0.48f);
            Material containerOlive = TexMat("MAT_ContOlive", new Color(0.22f, 0.34f, 0.21f), "metal_brushed", new Vector2(3f, 2f), 0.34f, 0.42f);
            Material barrierMat = TexMat("MAT_TactBarrier", new Color(0.70f, 0.69f, 0.66f), "hamidiye_concrete_slab", new Vector2(2f, 1f), 0.16f);
            Material sandbagMat = TexMat("MAT_TactSandbag", new Color(0.62f, 0.56f, 0.43f), "fabric_linen", new Vector2(3f, 2f), 0.10f);
            Material tarpMat = TexMat("MAT_TactTarp", new Color(0.34f, 0.39f, 0.28f), "fabric_linen", new Vector2(2.5f, 2.5f), 0.12f);
            Material steelMat = TexMat("MAT_TactSteel", new Color(0.18f, 0.21f, 0.25f), "metal_brushed", new Vector2(2f, 2f), 0.52f, 0.78f);
            Material barrelRed = TexMat("MAT_TactBarrelRed", new Color(0.74f, 0.18f, 0.15f), "metal_brushed", new Vector2(2f, 1.5f), 0.42f, 0.46f);
            Material barrelBlue = TexMat("MAT_TactBarrelBlue", new Color(0.16f, 0.36f, 0.68f), "metal_brushed", new Vector2(2f, 1.5f), 0.42f, 0.46f);
            Material barrelCharred = TexMat("MAT_TactBarrelChar", new Color(0.17f, 0.16f, 0.15f), "metal_brushed", new Vector2(2f, 1.5f), 0.16f, 0.28f);
            Material scorchMat = TexMat("MAT_TactScorch", new Color(0.15f, 0.14f, 0.13f), "hamidiye_concrete_slab", new Vector2(2f, 2f), 0.08f);
            Material blueStripe = TexMat("MAT_TactBlueStripe", new Color(0.18f, 0.64f, 1.0f), "hamidiye_concrete_slab", new Vector2(4f, 1f), 0.28f);
            Material redStripe = TexMat("MAT_TactRedStripe", new Color(0.95f, 0.24f, 0.22f), "hamidiye_concrete_slab", new Vector2(4f, 1f), 0.28f);
            Material siteYellow = TexMat("MAT_TactSiteYellow", new Color(0.96f, 0.76f, 0.14f), "hamidiye_concrete_slab", new Vector2(3f, 1f), 0.26f);
            Material hazardBlack = TexMat("MAT_TactHazardBlack", new Color(0.13f, 0.14f, 0.16f), "hamidiye_concrete_slab", new Vector2(3f, 1f), 0.20f);
            Material floodGlow = EmissiveMat(new Color(1f, 0.96f, 0.86f), new Color(2.6f, 2.3f, 1.7f));

            // 1. Base Floor + Perimeter Compound Walls with Cut-Stone Plinths & Parapet Cap Trim
            Box("Floor", map, new Vector3(0f, -0.15f, 0f), new Vector3(62.4f, 0.3f, 52.4f), sandFloor);
            Box("WallS", map, new Vector3(0f, 1.7f, -26.3f), new Vector3(62.8f, 7.4f, 0.75f), sandstoneWall);
            Box("WallE", map, new Vector3(31.3f, 1.7f, 0f), new Vector3(0.75f, 7.4f, 52.8f), sandstoneWall);
            Box("WallW", map, new Vector3(-31.3f, 1.7f, 0f), new Vector3(0.75f, 7.4f, 52.8f), sandstoneWall);
            Box("WallN_Left", map, new Vector3(-17.6f, 1.7f, 26.3f), new Vector3(27.6f, 7.4f, 0.75f), sandstoneWall);
            Box("WallN_Right", map, new Vector3(17.6f, 1.7f, 26.3f), new Vector3(27.6f, 7.4f, 0.75f), sandstoneWall);
            // Cut-stone ground plinths (taş süpürgelik)
            Box("WallS_Plinth", map, new Vector3(0f, 0.28f, -26.05f), new Vector3(62.6f, 0.56f, 0.42f), trimStone, collider: false);
            Box("WallE_Plinth", map, new Vector3(31.05f, 0.28f, 0f), new Vector3(0.42f, 0.56f, 52.6f), trimStone, collider: false);
            Box("WallW_Plinth", map, new Vector3(-31.05f, 0.28f, 0f), new Vector3(0.42f, 0.56f, 52.6f), trimStone, collider: false);
            Box("WallNL_Plinth", map, new Vector3(-17.6f, 0.28f, 26.05f), new Vector3(27.5f, 0.56f, 0.42f), trimStone, collider: false);
            Box("WallNR_Plinth", map, new Vector3(17.6f, 0.28f, 26.05f), new Vector3(27.5f, 0.56f, 0.42f), trimStone, collider: false);
            // Parapet cap trim along perimeter top
            Box("WallS_Cap", map, new Vector3(0f, 5.5f, -26.3f), new Vector3(63.2f, 0.25f, 1.0f), trimStone, collider: false);
            Box("WallE_Cap", map, new Vector3(31.3f, 5.5f, 0f), new Vector3(1.0f, 0.25f, 53.2f), trimStone, collider: false);
            Box("WallW_Cap", map, new Vector3(-31.3f, 5.5f, 0f), new Vector3(1.0f, 0.25f, 53.2f), trimStone, collider: false);
            Box("WallNL_Cap", map, new Vector3(-17.6f, 5.5f, 26.3f), new Vector3(27.8f, 0.25f, 1.0f), trimStone, collider: false);
            Box("WallNR_Cap", map, new Vector3(17.6f, 5.5f, 26.3f), new Vector3(27.8f, 0.25f, 1.0f), trimStone, collider: false);

            // 2. Dividing Lane Walls with Dust2/Mirage Sandstone Connector Archways & Stone Plinths at Z = 0!
            foreach (float x in new[] { -10.5f, 10.5f })
            {
                Box("LaneWall_S", map, new Vector3(x, 1.95f, -7.8f), new Vector3(0.85f, 3.9f, 8.4f), innerWallMat);
                Box("LaneWall_N", map, new Vector3(x, 1.95f, 7.8f), new Vector3(0.85f, 3.9f, 8.4f), innerWallMat);
                Box("LanePlinth_S", map, new Vector3(x, 0.24f, -7.8f), new Vector3(1.02f, 0.48f, 8.55f), trimStone, collider: false);
                Box("LanePlinth_N", map, new Vector3(x, 0.24f, 7.8f), new Vector3(1.02f, 0.48f, 8.55f), trimStone, collider: false);
                // Archway overhead lintel spanning Z = -3.6..+3.6 at Y = 3.65m (walkable underneath!)
                Box("ArchLintel", map, new Vector3(x, 3.85f, 0f), new Vector3(1.05f, 0.75f, 7.6f), trimStone, collider: false);
                Box("ArchPillarS", map, new Vector3(x, 1.95f, -3.65f), new Vector3(1.04f, 3.9f, 0.36f), trimStone, collider: false);
                Box("ArchPillarN", map, new Vector3(x, 1.95f, 3.65f), new Vector3(1.04f, 3.9f, 0.36f), trimStone, collider: false);
                Box("ArchTrimS", map, new Vector3(x, 3.98f, -7.8f), new Vector3(1.06f, 0.24f, 8.6f), trimStone, collider: false);
                Box("ArchTrimN", map, new Vector3(x, 3.98f, 7.8f), new Vector3(1.06f, 0.24f, 8.6f), trimStone, collider: false);
            }

            // 3. Elevated SITE A Platform (+1.25m local -> +1.35m world with HeightScale=1.08) + Walkable Ramps
            const float siteALocalY = SiteAHeight / HeightScale;
            Box("SiteA_Deck", map, new Vector3(-20f, siteALocalY * 0.5f, 9f), new Vector3(14.4f, siteALocalY, 9.0f), concreteDeck);
            Box("SiteA_DeckTrim", map, new Vector3(-20f, siteALocalY - 0.06f, 9f), new Vector3(14.6f, 0.14f, 9.2f), trimStone, collider: false);
            Box("SiteA_DeckPlinth", map, new Vector3(-20f, 0.14f, 9f), new Vector3(14.56f, 0.28f, 9.16f), trimStone, collider: false);
            // Smooth visual + collider ramps (Z = -1.5..4.5 and Z = 13.5..19.5)
            float rampLen = Mathf.Sqrt(6.0f * 6.0f + siteALocalY * siteALocalY);
            float rampPitch = Mathf.Atan2(siteALocalY, 6.0f) * Mathf.Rad2Deg;
            Box("SiteA_RampSouth", map, new Vector3(-20f, siteALocalY * 0.5f - 0.12f, 1.5f), new Vector3(6.4f, 0.24f, rampLen), concreteDeck, collider: false, yawDeg: 0f, pitchDeg: -rampPitch);
            Box("SiteA_RampNorth", map, new Vector3(-20f, siteALocalY * 0.5f - 0.12f, 16.5f), new Vector3(6.4f, 0.24f, rampLen), concreteDeck, collider: false, yawDeg: 0f, pitchDeg: rampPitch);
            Box("SiteA_RampCurbSL", map, new Vector3(-23.25f, siteALocalY * 0.5f + 0.02f, 1.5f), new Vector3(0.22f, 0.30f, rampLen), trimStone, collider: false, yawDeg: 0f, pitchDeg: -rampPitch);
            Box("SiteA_RampCurbSR", map, new Vector3(-16.75f, siteALocalY * 0.5f + 0.02f, 1.5f), new Vector3(0.22f, 0.30f, rampLen), trimStone, collider: false, yawDeg: 0f, pitchDeg: -rampPitch);
            // Low tactical safety rails flanking A ramps
            Box("SiteA_RailSL", map, new Vector3(-24.8f, siteALocalY + 0.45f, 4.6f), new Vector3(4.2f, 0.9f, 0.24f), steelMat);
            Box("SiteA_RailSR", map, new Vector3(-15.2f, siteALocalY + 0.45f, 4.6f), new Vector3(4.2f, 0.9f, 0.24f), steelMat);

            // Site A triple-box tactical cover with oak corner battens, olive canvas tarp & pallets
            BuildFramedCrate(map, "SiteA_Crate1", new Vector3(-15.8f, siteALocalY + 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildFramedCrate(map, "SiteA_Crate2", new Vector3(-15.8f, siteALocalY + 1.90f, 9.2f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate, woodTrim);
            BuildFramedCrate(map, "SiteA_Crate3", new Vector3(-14.5f, siteALocalY + 0.65f, 10.3f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildFramedCrate(map, "SiteA_CrateW", new Vector3(-25.0f, siteALocalY + 0.65f, 10.6f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            Box("SiteA_CrateTarp", map, new Vector3(-15.2f, siteALocalY + 2.53f, 9.6f), new Vector3(2.3f, 0.06f, 1.9f), tarpMat, collider: false, yawDeg: 8f);
            BuildBarrel(map, "SiteA_Barrel1", new Vector3(-25.2f, siteALocalY + 0.52f, 6.2f), barrelRed, steelMat);
            BuildPallet(map, "SiteA_Pallet", new Vector3(-25.1f, siteALocalY + 0.07f, 8.2f), woodTrim);
            BuildCableSpool(map, "SiteA_Spool", new Vector3(-14.4f, siteALocalY, 6.2f), woodTrim, steelMat);

            // 4. SITE B Industrial Warehouse Shed (Steel Canopy + Trusses + Cargo Containers + Tactical Van!)
            Box("SiteB_Slab", map, new Vector3(20f, 0.01f, 9f), new Vector3(16f, 0.03f, 12f), concreteDeck, collider: false);
            Box("SiteB_Roof", map, new Vector3(21.5f, 4.75f, 10f), new Vector3(15.5f, 0.25f, 12.5f), roofMat, collider: false);
            Box("SiteB_Truss1", map, new Vector3(21.4f, 4.52f, 4.2f), new Vector3(15.2f, 0.22f, 0.24f), steelMat, collider: false);
            Box("SiteB_Truss2", map, new Vector3(21.4f, 4.52f, 10.0f), new Vector3(15.2f, 0.22f, 0.24f), steelMat, collider: false);
            Box("SiteB_Truss3", map, new Vector3(21.4f, 4.52f, 15.8f), new Vector3(15.2f, 0.22f, 0.24f), steelMat, collider: false);
            // 4 Warehouse Steel Support Columns with Concrete Plinth Bases
            Vector3[] bCols =
            {
                new Vector3(14.0f, 0f, 4.2f), new Vector3(28.8f, 0f, 4.2f),
                new Vector3(14.0f, 0f, 15.8f), new Vector3(28.8f, 0f, 15.8f)
            };
            for (int i = 0; i < bCols.Length; i++)
            {
                Box($"SiteB_Col_{i}", map, bCols[i] + Vector3.up * 2.35f, new Vector3(0.36f, 4.7f, 0.36f), steelMat);
                Box($"SiteB_ColBase_{i}", map, bCols[i] + Vector3.up * 0.22f, new Vector3(0.64f, 0.44f, 0.64f), trimStone, collider: false);
            }
            // Overhead warm warehouse strip lights + night illumination
            GameObject bLamp1 = Box("SiteB_Lamp1", map, new Vector3(20f, 4.55f, 7.5f), new Vector3(4.2f, 0.14f, 0.32f), floodGlow, collider: false);
            GameObject bLamp2 = Box("SiteB_Lamp2", map, new Vector3(20f, 4.55f, 12.5f), new Vector3(4.2f, 0.14f, 0.32f), floodGlow, collider: false);
            AttachFloodNightLight(bLamp1, new Color(1.0f, 0.88f, 0.68f), 2.2f, 16f);

            // Site B Tactical Cover (framed crates + ribbed barrels + pallets + spool)
            BuildFramedCrate(map, "SiteB_Crate1", new Vector3(15.6f, 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildFramedCrate(map, "SiteB_Crate2", new Vector3(15.6f, 1.90f, 9.2f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate, woodTrim);
            BuildFramedCrate(map, "SiteB_Crate3", new Vector3(14.4f, 0.65f, 10.4f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildFramedCrate(map, "SiteB_CrateE", new Vector3(24.6f, 0.65f, 4.0f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildBarrel(map, "SiteB_Barrel1", new Vector3(24.8f, 0.52f, 12.4f), barrelBlue, steelMat);
            BuildBarrel(map, "SiteB_Barrel2", new Vector3(25.6f, 0.52f, 11.7f), barrelRed, steelMat);
            BuildPallet(map, "SiteB_Pallet", new Vector3(24.4f, 0.07f, 6.2f), woodTrim);
            BuildCableSpool(map, "SiteB_Spool", new Vector3(15.0f, 0f, 13.8f), woodTrim, steelMat);

            // 5. Classic CS Mid Double Doors + Mid Crate Stacks + Steel Hinge Straps
            Box("MidDoor_L", map, new Vector3(-4.2f, 1.95f, 0.35f), new Vector3(4.6f, 3.9f, 0.45f), midDoorMat, yawDeg: 7f);
            Box("MidDoor_R", map, new Vector3(4.2f, 1.95f, -0.35f), new Vector3(4.6f, 3.9f, 0.45f), midDoorMat, yawDeg: -7f);
            Box("MidDoor_StrapL1", map, new Vector3(-4.2f, 1.05f, 0.35f), new Vector3(4.64f, 0.16f, 0.50f), steelMat, collider: false, yawDeg: 7f);
            Box("MidDoor_StrapL2", map, new Vector3(-4.2f, 2.85f, 0.35f), new Vector3(4.64f, 0.16f, 0.50f), steelMat, collider: false, yawDeg: 7f);
            Box("MidDoor_StrapR1", map, new Vector3(4.2f, 1.05f, -0.35f), new Vector3(4.64f, 0.16f, 0.50f), steelMat, collider: false, yawDeg: -7f);
            Box("MidDoor_StrapR2", map, new Vector3(4.2f, 2.85f, -0.35f), new Vector3(4.64f, 0.16f, 0.50f), steelMat, collider: false, yawDeg: -7f);
            Box("MidDoor_Frame", map, new Vector3(0f, 4.0f, 0f), new Vector3(12.2f, 0.45f, 0.85f), steelMat, collider: false);
            BuildFramedCrate(map, "MidCrate_SW1", new Vector3(-5.6f, 0.65f, -8.5f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildFramedCrate(map, "MidCrate_SW2", new Vector3(-5.6f, 1.85f, -8.5f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate, woodTrim);
            BuildFramedCrate(map, "MidCrate_NE1", new Vector3(5.6f, 0.65f, 8.5f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildFramedCrate(map, "MidCrate_NE2", new Vector3(5.6f, 1.85f, 8.5f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate, woodTrim);
            BuildFramedCrate(map, "MidCrate_SE", new Vector3(5.6f, 0.65f, -9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);
            BuildFramedCrate(map, "MidCrate_NW", new Vector3(-5.6f, 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate, woodTrim);

            // 6. Shipping Containers (with realistic side steel ribs!) & Parked Tactical Armored Van in B Long!
            BuildContainer(map, "Container_A_Olive", new Vector3(-26.8f, 1.35f, -8.5f), new Vector3(4.8f, 2.7f, 2.5f), containerOlive, steelMat);
            BuildContainer(map, "Container_B_Blue", new Vector3(26.8f, 1.35f, 9.5f), new Vector3(4.6f, 2.7f, 2.5f), containerBlue, steelMat);
            BuildContainer(map, "Container_BackW", new Vector3(-26.2f, 1.35f, 21.0f), new Vector3(5.2f, 2.7f, 2.5f), containerRed, steelMat);
            BuildContainer(map, "Container_BackE", new Vector3(26.2f, 1.35f, -21.0f), new Vector3(5.2f, 2.7f, 2.5f), containerOlive, steelMat);
            BuildTacticalCoverVan(map, new Vector3(26.2f, 0f, -8.5f), steelMat, containerBlue);

            // 7. Sandbag Fortifications, Battle-Scarred War Debris & Spawn Cover Barriers
            BuildJerseyBarrier(map, "SpawnCover_BlueL", new Vector3(-4.2f, 0f, -17.2f), barrierMat, siteYellow);
            BuildJerseyBarrier(map, "SpawnCover_BlueR", new Vector3(4.2f, 0f, -17.2f), barrierMat, siteYellow);
            BuildJerseyBarrier(map, "SpawnCover_RedL", new Vector3(-4.2f, 0f, 17.2f), barrierMat, siteYellow);
            BuildJerseyBarrier(map, "SpawnCover_RedR", new Vector3(4.2f, 0f, 17.2f), barrierMat, siteYellow);
            BuildSandbagWall(map, "Sandbag_ALong", new Vector3(-24.4f, 0f, -13.5f), 2.6f, sandbagMat);
            BuildSandbagWall(map, "Sandbag_ALong2", new Vector3(-15.2f, 0f, -6.5f), 2.2f, sandbagMat);
            BuildSandbagWall(map, "Sandbag_BLong", new Vector3(15.2f, 0f, -6.5f), 2.2f, sandbagMat);
            BuildBattleScarCluster(map, "WarScar_ALong", new Vector3(-27.8f, 0f, -16.5f), barrelCharred, scorchMat, woodTrim);
            BuildBattleScarCluster(map, "WarScar_BTunnel", new Vector3(27.6f, 0f, -15.4f), barrelCharred, scorchMat, woodTrim);

            // Directional Tactical Wall Callout Signs ("<- SITE A", "MID", "SITE B ->")
            BuildWallSign(map, new Vector3(-10.5f, 2.75f, -11.4f), 0f, "← SITE A", steelMat, siteYellow);
            BuildWallSign(map, new Vector3(0f, 4.02f, -0.48f), 0f, "▲ MID ▲", steelMat, new Color(0.92f, 0.96f, 1f));
            BuildWallSign(map, new Vector3(10.5f, 2.75f, -11.4f), 0f, "SITE B →", steelMat, siteYellow);
            BuildWallSign(map, new Vector3(-10.02f, 2.65f, -7.8f), -90f, "← SITE A", steelMat, siteYellow);
            BuildWallSign(map, new Vector3(10.02f, 2.65f, -7.8f), 90f, "SITE B →", steelMat, siteYellow);
            BuildWallSign(map, new Vector3(-10.02f, 2.65f, 7.8f), -90f, "SITE A →", steelMat, siteYellow);
            BuildWallSign(map, new Vector3(10.02f, 2.65f, 7.8f), 90f, "← SITE B", steelMat, siteYellow);

            // Team Spawn Stripes & Painted Bombsite A (elevated) & B zones (using unscaled map coordinates!)
            Box("BlueSpawnStripe", map, new Vector3(0f, 0.018f, -19.2f), new Vector3(18f, 0.02f, 0.38f), blueStripe, collider: false);
            Box("RedSpawnStripe", map, new Vector3(0f, 0.018f, 19.2f), new Vector3(18f, 0.02f, 0.38f), redStripe, collider: false);
            BuildBombsiteVisual(map, "SiteA", new Vector3(-20f, siteALocalY, 9f), "A", siteYellow, hazardBlack, redStripe);
            BuildBombsiteVisual(map, "SiteB", new Vector3(20f, 0.02f, 9f), "B", siteYellow, hazardBlack, redStripe);

            // 8. 4 Corner Watchtowers & Night-Reactive Industrial Arena Floodlights
            Vector3[] towers =
            {
                new Vector3(-29.2f, 0f, -24.2f), new Vector3(-29.2f, 0f, 24.2f),
                new Vector3( 29.2f, 0f, -24.2f), new Vector3( 29.2f, 0f, 24.2f)
            };
            for (int i = 0; i < towers.Length; i++)
            {
                Box($"TowerPlinth_{i}", map, towers[i] + Vector3.up * 0.35f, new Vector3(2.5f, 0.7f, 2.5f), trimStone, collider: false);
                Box($"TowerBase_{i}", map, towers[i] + Vector3.up * 3.8f, new Vector3(2.0f, 7.0f, 2.0f), steelMat, collider: false);
                Box($"TowerDeck_{i}", map, towers[i] + Vector3.up * 6.2f, new Vector3(2.7f, 0.20f, 2.7f), concreteDeck, collider: false);
                Box($"TowerRailN_{i}", map, towers[i] + new Vector3(0f, 6.7f, 1.28f), new Vector3(2.7f, 0.85f, 0.10f), steelMat, collider: false);
                Box($"TowerRailS_{i}", map, towers[i] + new Vector3(0f, 6.7f, -1.28f), new Vector3(2.7f, 0.85f, 0.10f), steelMat, collider: false);
                Box($"TowerRoof_{i}", map, towers[i] + Vector3.up * 8.1f, new Vector3(2.9f, 0.26f, 2.9f), roofMat, collider: false);
                GameObject lamp = Box($"TowerLamp_{i}", map, towers[i] + Vector3.up * 7.65f, new Vector3(1.65f, 0.36f, 0.65f), floodGlow, collider: false);
                AttachFloodNightLight(lamp, new Color(1.0f, 0.90f, 0.72f), 2.8f, 26f);
            }

            // 9. CS2 Source-2 Sunlit Dust2 / Mirage Street Paving, Bazaar Canopies, Arches & Upper-Story Town Skyline
            BuildCs2DustMirageArchitecture(map, trimStone, sandstoneWall, innerWallMat, woodTrim, steelMat, concreteDeck);

            BuildGraph();
        }

        private static void BuildCs2DustMirageArchitecture(
            Transform map,
            Material trimStone,
            Material sandstoneWall,
            Material innerWallMat,
            Material woodTrim,
            Material steelMat,
            Material concreteDeck)
        {
            Transform deco = new GameObject("CS2_DustMirage_SkylineAndStreets").transform;
            deco.SetParent(map, false);

            Material cobbleRoad = TexMat("MAT_CS2Cobble", new Color(0.74f, 0.69f, 0.60f), "ph_cobblestone", new Vector2(5f, 14f), 0.18f);
            Material cobbleWide = TexMat("MAT_CS2CobblePlaza", new Color(0.72f, 0.67f, 0.58f), "ph_cobblestone", new Vector2(10f, 3f), 0.18f);
            Material terracottaRoof = TexMat("MAT_CS2RoofTiles", new Color(0.74f, 0.36f, 0.24f), "ph_rooftiles", new Vector2(5f, 2f), 0.20f);
            Material facadeOchre = TexMat("MAT_CS2FacadeOchre", new Color(0.88f, 0.74f, 0.54f), "facade_plaster_weathered", new Vector2(4f, 2f), 0.16f);
            Material facadeRose = TexMat("MAT_CS2FacadeRose", new Color(0.82f, 0.64f, 0.54f), "facade_plaster_weathered", new Vector2(4f, 2f), 0.16f);
            Material facadeCream = TexMat("MAT_CS2FacadeCream", new Color(0.90f, 0.85f, 0.75f), "facade_plaster_weathered", new Vector2(4f, 2f), 0.16f);
            Material awningBurgundy = TexMat("MAT_CS2AwningRed", new Color(0.66f, 0.18f, 0.18f), "fabric_linen", new Vector2(3f, 2f), 0.12f);
            Material awningSaffron = TexMat("MAT_CS2AwningGold", new Color(0.84f, 0.58f, 0.20f), "fabric_linen", new Vector2(3f, 2f), 0.12f);
            Material awningTeal = TexMat("MAT_CS2AwningTeal", new Color(0.16f, 0.44f, 0.48f), "fabric_linen", new Vector2(3f, 2f), 0.12f);
            Material shutterDark = TexMat("MAT_CS2Shutter", new Color(0.16f, 0.19f, 0.22f), "wood_oak", new Vector2(1f, 2f), 0.24f);
            Material domeGold = Mat(new Color(0.82f, 0.68f, 0.36f), 0.52f, 0.45f);

            // A) Cobblestone Paved Lanes & Stone Curbs (clean vertical step separation: Floor=0.000, Plazas=0.026, Roads=0.040, Curbs=0.056)
            Box("MidCobbleRoad", deco, new Vector3(0f, 0.020f, 0f), new Vector3(6.6f, 0.040f, 36.8f), cobbleRoad, collider: false);
            Box("MidCurbL", deco, new Vector3(-3.42f, 0.028f, 0f), new Vector3(0.24f, 0.056f, 36.8f), trimStone, collider: false);
            Box("MidCurbR", deco, new Vector3( 3.42f, 0.028f, 0f), new Vector3(0.24f, 0.056f, 36.8f), trimStone, collider: false);

            Box("ALongCobbleRoad", deco, new Vector3(-20.0f, 0.020f, -10.8f), new Vector3(5.8f, 0.040f, 15.2f), cobbleRoad, collider: false);
            Box("BLongCobbleRoad", deco, new Vector3( 20.0f, 0.020f, -8.8f), new Vector3(5.8f, 0.040f, 19.2f), cobbleRoad, collider: false);
            Box("SouthSpawnPlaza", deco, new Vector3(0f, 0.013f, -21.5f), new Vector3(44.0f, 0.026f, 6.2f), cobbleWide, collider: false);
            Box("NorthSpawnPlaza", deco, new Vector3(0f, 0.013f,  21.5f), new Vector3(44.0f, 0.026f, 6.2f), cobbleWide, collider: false);

            // B) Stepped Mediterranean Arch Stones & Timber Pergolas at Mid Connectors (X = ±10.5, Z = 0)
            foreach (float x in new[] { -10.5f, 10.5f })
            {
                Box("ConnectorArchStepL", deco, new Vector3(x, 3.35f, -3.10f), new Vector3(1.08f, 0.42f, 0.85f), trimStone, collider: false);
                Box("ConnectorArchStepR", deco, new Vector3(x, 3.35f,  3.10f), new Vector3(1.08f, 0.42f, 0.85f), trimStone, collider: false);
                Box("ConnectorKeystone", deco, new Vector3(x, 3.92f, 0f), new Vector3(1.14f, 0.46f, 0.68f), trimStone, collider: false);
                Box("ConnectorEaveRoof", deco, new Vector3(x, 4.28f, 0f), new Vector3(1.65f, 0.16f, 8.2f), terracottaRoof, collider: false);
            }

            // Overhead wooden sun-pergola slats across A-Long entry & Mid South alley (Y = 4.65m, zero collision!)
            for (int s = 0; s < 6; s++)
            {
                Box($"ALongPergola_{s}", deco, new Vector3(-20.0f, 4.75f, -18.0f + s * 1.35f), new Vector3(9.6f, 0.12f, 0.22f), woodTrim, collider: false);
            }
            Box("ALongPergolaBeamL", deco, new Vector3(-24.6f, 4.62f, -14.6f), new Vector3(0.24f, 0.18f, 8.2f), woodTrim, collider: false);
            Box("ALongPergolaBeamR", deco, new Vector3(-15.4f, 4.62f, -14.6f), new Vector3(0.24f, 0.18f, 8.2f), woodTrim, collider: false);

            // C) Draped Bazaar Cloth Awnings along Perimeter Walls (Mirage / Dust2 Market Vibe!)
            BuildWallAwning(deco, "Awning_ALong1", new Vector3(-29.75f, 3.65f, -11.5f), 90f, 6.4f, 2.2f, awningBurgundy, woodTrim);
            BuildWallAwning(deco, "Awning_ALong2", new Vector3(-29.75f, 3.65f,  -2.2f), 90f, 5.6f, 2.1f, awningSaffron, woodTrim);
            BuildWallAwning(deco, "Awning_BLong1", new Vector3( 29.75f, 3.65f, -12.0f), -90f, 6.4f, 2.2f, awningTeal, woodTrim);
            BuildWallAwning(deco, "Awning_SouthM", new Vector3(-11.5f, 3.70f, -24.75f), 0f, 7.2f, 2.1f, awningSaffron, woodTrim);
            BuildWallAwning(deco, "Awning_SouthE", new Vector3( 11.5f, 3.70f, -24.75f), 0f, 7.2f, 2.1f, awningBurgundy, woodTrim);

            // D) Upper-Story CS2 Mirage / Dust2 Townhouses Rising Above Compound Perimeter (eliminates "roofless box" feel!)
            BuildSkylineHouse(deco, "SkyHouse_W1", new Vector3(-33.4f, 5.4f, -13.5f), new Vector3(4.6f, 4.4f, 11.5f), 90f, facadeOchre, trimStone, terracottaRoof, shutterDark, steelMat);
            BuildSkylineHouse(deco, "SkyHouse_W2", new Vector3(-33.2f, 5.4f,   1.5f), new Vector3(4.4f, 5.2f, 10.2f), 90f, facadeCream, trimStone, terracottaRoof, shutterDark, steelMat);
            BuildSkylineHouse(deco, "SkyHouse_W3", new Vector3(-33.5f, 5.4f,  15.0f), new Vector3(4.6f, 4.0f, 11.0f), 90f, facadeRose, trimStone, terracottaRoof, shutterDark, steelMat);

            BuildSkylineHouse(deco, "SkyHouse_E1", new Vector3( 33.4f, 5.4f, -14.0f), new Vector3(4.6f, 4.8f, 11.2f), -90f, facadeCream, trimStone, terracottaRoof, shutterDark, steelMat);
            BuildSkylineHouse(deco, "SkyHouse_E2", new Vector3( 33.5f, 5.4f,  -1.0f), new Vector3(4.4f, 3.9f,  9.6f), -90f, facadeOchre, trimStone, terracottaRoof, shutterDark, steelMat);
            BuildSkylineHouse(deco, "SkyHouse_E3", new Vector3( 33.4f, 5.4f,  16.5f), new Vector3(4.6f, 4.6f, 10.4f), -90f, facadeRose, trimStone, terracottaRoof, shutterDark, steelMat);

            BuildSkylineHouse(deco, "SkyHouse_S1", new Vector3(-16.0f, 5.4f, -28.4f), new Vector3(12.4f, 4.6f, 4.4f), 0f, facadeCream, trimStone, terracottaRoof, shutterDark, steelMat);
            BuildSkylineHouse(deco, "SkyHouse_S2", new Vector3(  0.0f, 5.4f, -28.6f), new Vector3(11.0f, 5.4f, 4.6f), 0f, facadeOchre, trimStone, terracottaRoof, shutterDark, steelMat);
            BuildSkylineHouse(deco, "SkyHouse_S3", new Vector3( 16.0f, 5.4f, -28.4f), new Vector3(12.4f, 4.3f, 4.4f), 0f, facadeRose, trimStone, terracottaRoof, shutterDark, steelMat);

            // Iconic Mirage Domed Palace Tower rising behind South-West A-Site skyline for instant CS2 landmark orientation!
            Vector3 towerPos = new Vector3(-24.5f, 5.4f, 28.8f);
            Box("MirageTowerShaft", deco, towerPos + Vector3.up * 3.6f, new Vector3(4.4f, 7.2f, 4.4f), sandstoneWall, collider: false);
            Box("MirageTowerCornice", deco, towerPos + Vector3.up * 7.3f, new Vector3(4.9f, 0.36f, 4.9f), trimStone, collider: false);
            Cyl("MirageTowerDrum", deco, towerPos + Vector3.up * 8.1f, new Vector3(3.6f, 0.65f, 3.6f), innerWallMat, collider: false);
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "MirageTowerDome";
            Collider domeCol = dome.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(domeCol); else Object.DestroyImmediate(domeCol);
            dome.transform.SetParent(deco, false);
            dome.transform.localPosition = towerPos + Vector3.up * 8.85f;
            dome.transform.localScale = new Vector3(3.55f, 2.65f, 3.55f);
            MeshRenderer dmr = dome.GetComponent<MeshRenderer>();
            if (dmr != null) { dmr.sharedMaterial = domeGold; dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            Cyl("MirageTowerFinial", deco, towerPos + Vector3.up * 10.55f, new Vector3(0.12f, 0.65f, 0.12f), domeGold, collider: false);

            // Site A Tactical Comms Dish on concrete plinth (visual landmark on elevated platform)
            const float siteALocalY = SiteAHeight / HeightScale;
            Box("SiteA_CommsCase", deco, new Vector3(-25.0f, siteALocalY + 1.48f, 10.6f), new Vector3(0.68f, 0.38f, 0.54f), steelMat, collider: false);
            Cyl("SiteA_RadarDish", deco, new Vector3(-25.0f, siteALocalY + 1.92f, 10.6f), new Vector3(0.62f, 0.05f, 0.62f), concreteDeck, collider: false);
        }

        private static void BuildWallAwning(Transform parent, string name, Vector3 pos, float yawDeg, float width, float depth, Material clothMat, Material poleMat)
        {
            Transform root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            Box("CanopySlope", root, new Vector3(0f, 0f, 0f), new Vector3(width, 0.07f, depth), clothMat, collider: false, pitchDeg: 16f);
            Box("ValanceLip", root, new Vector3(0f, -0.34f, depth * 0.46f), new Vector3(width, 0.22f, 0.06f), clothMat, collider: false);
            Box("StrutL", root, new Vector3(-width * 0.44f, -0.38f, 0f), new Vector3(0.08f, 0.08f, depth * 0.95f), poleMat, collider: false, pitchDeg: -14f);
            Box("StrutR", root, new Vector3( width * 0.44f, -0.38f, 0f), new Vector3(0.08f, 0.08f, depth * 0.95f), poleMat, collider: false, pitchDeg: -14f);
        }

        private static void BuildSkylineHouse(
            Transform parent,
            string name,
            Vector3 baseCenter,
            Vector3 size,
            float faceYawDeg,
            Material wallMat,
            Material stoneMat,
            Material roofMat,
            Material shutterMat,
            Material ironMat)
        {
            Box(name + "_Body", parent, baseCenter + Vector3.up * (size.y * 0.5f), size, wallMat, collider: false);
            // Mid-story stone stringcourse (kat silmesi) & overhanging pitched-look terracotta roof cornice
            Box(name + "_Belt", parent, baseCenter + Vector3.up * (size.y * 0.52f), new Vector3(size.x + 0.18f, 0.18f, size.z + 0.18f), stoneMat, collider: false);
            Box(name + "_RoofEave", parent, baseCenter + Vector3.up * (size.y + 0.14f), new Vector3(size.x + 0.56f, 0.28f, size.z + 0.56f), roofMat, collider: false);
            Box(name + "_RoofCrown", parent, baseCenter + Vector3.up * (size.y + 0.42f), new Vector3(size.x * 0.72f, 0.32f, size.z * 0.72f), roofMat, collider: false);

            // 3 Shuttered Mediterranean Windows + Stone Sills & Wrought-Iron Balcony facing inward toward the arena
            Quaternion rot = Quaternion.Euler(0f, faceYawDeg, 0f);
            float span = (Mathf.Abs(Mathf.Sin(faceYawDeg * Mathf.Deg2Rad)) > 0.5f ? size.z : size.x);
            float depthHalf = (Mathf.Abs(Mathf.Sin(faceYawDeg * Mathf.Deg2Rad)) > 0.5f ? size.x : size.z) * 0.5f;
            for (int w = -1; w <= 1; w++)
            {
                Vector3 localWin = new Vector3(w * (span * 0.28f), size.y * 0.62f, depthHalf + 0.04f);
                Box($"{name}_Win{w}", parent, baseCenter + rot * localWin, new Vector3(1.15f, 1.45f, 0.08f), shutterMat, collider: false, yawDeg: faceYawDeg);
                Vector3 localSill = new Vector3(w * (span * 0.28f), size.y * 0.62f - 0.78f, depthHalf + 0.10f);
                Box($"{name}_Sill{w}", parent, baseCenter + rot * localSill, new Vector3(1.36f, 0.14f, 0.22f), stoneMat, collider: false, yawDeg: faceYawDeg);
                Vector3 localHead = new Vector3(w * (span * 0.28f), size.y * 0.62f + 0.80f, depthHalf + 0.08f);
                Box($"{name}_Lintel{w}", parent, baseCenter + rot * localHead, new Vector3(1.34f, 0.18f, 0.18f), stoneMat, collider: false, yawDeg: faceYawDeg);
            }
            Vector3 balcOffset = new Vector3(0f, size.y * 0.42f, depthHalf + 0.36f);
            Box(name + "_BalcSlab", parent, baseCenter + rot * balcOffset, new Vector3(2.4f, 0.14f, 0.72f), stoneMat, collider: false, yawDeg: faceYawDeg);
            Vector3 railOffset = new Vector3(0f, size.y * 0.42f + 0.42f, depthHalf + 0.68f);
            Box(name + "_BalcRail", parent, baseCenter + rot * railOffset, new Vector3(2.4f, 0.72f, 0.06f), ironMat, collider: false, yawDeg: faceYawDeg);
        }

        internal static void BuildFramedCrate(Transform parent, string name, Vector3 pos, Vector3 size, Material plankMat, Material trimMat)
        {
            Box(name, parent, pos, size, plankMat);
            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;
            const float b = 0.08f;
            // Top & bottom oak frame bands + 4 vertical corner battens
            Box(name + "_BandT", parent, pos + new Vector3(0f, hy - b * 0.5f, 0f), new Vector3(size.x + 0.04f, b, size.z + 0.04f), trimMat, collider: false);
            Box(name + "_BandB", parent, pos + new Vector3(0f, -hy + b * 0.5f, 0f), new Vector3(size.x + 0.04f, b, size.z + 0.04f), trimMat, collider: false);
            Box(name + "_C1", parent, pos + new Vector3(-hx, 0f, -hz), new Vector3(b, size.y, b), trimMat, collider: false);
            Box(name + "_C2", parent, pos + new Vector3(hx, 0f, -hz), new Vector3(b, size.y, b), trimMat, collider: false);
            Box(name + "_C3", parent, pos + new Vector3(-hx, 0f, hz), new Vector3(b, size.y, b), trimMat, collider: false);
            Box(name + "_C4", parent, pos + new Vector3(hx, 0f, hz), new Vector3(b, size.y, b), trimMat, collider: false);
        }

        internal static void BuildBarrel(Transform parent, string name, Vector3 pos, Material bodyMat, Material rimMat)
        {
            Cyl(name, parent, pos, new Vector3(0.68f, 0.52f, 0.68f), bodyMat);
            Cyl(name + "_RimT", parent, pos + Vector3.up * 0.49f, new Vector3(0.71f, 0.025f, 0.71f), rimMat, collider: false);
            Cyl(name + "_RimM", parent, pos, new Vector3(0.705f, 0.022f, 0.705f), rimMat, collider: false);
            Cyl(name + "_RimB", parent, pos - Vector3.up * 0.49f, new Vector3(0.71f, 0.025f, 0.71f), rimMat, collider: false);
        }

        private static void BuildPallet(Transform parent, string name, Vector3 pos, Material woodMat)
        {
            Box(name + "_RunnerL", parent, pos + new Vector3(-0.48f, -0.02f, 0f), new Vector3(0.12f, 0.08f, 1.15f), woodMat, collider: false);
            Box(name + "_RunnerC", parent, pos + new Vector3(0f, -0.02f, 0f), new Vector3(0.12f, 0.08f, 1.15f), woodMat, collider: false);
            Box(name + "_RunnerR", parent, pos + new Vector3(0.48f, -0.02f, 0f), new Vector3(0.12f, 0.08f, 1.15f), woodMat, collider: false);
            for (int i = -2; i <= 2; i++)
            {
                Box($"{name}_Slat{i}", parent, pos + new Vector3(0f, 0.04f, i * 0.23f), new Vector3(1.15f, 0.04f, 0.16f), woodMat, collider: false);
            }
        }

        private static void BuildCableSpool(Transform parent, string name, Vector3 floorPos, Material woodMat, Material cableMat)
        {
            Cyl(name + "_Core", parent, floorPos + Vector3.up * 0.48f, new Vector3(0.56f, 0.42f, 0.56f), cableMat);
            Cyl(name + "_FlangeB", parent, floorPos + Vector3.up * 0.05f, new Vector3(1.05f, 0.045f, 1.05f), woodMat, collider: false);
            Cyl(name + "_FlangeT", parent, floorPos + Vector3.up * 0.92f, new Vector3(1.05f, 0.045f, 1.05f), woodMat, collider: false);
        }

        internal static void BuildJerseyBarrier(Transform parent, string name, Vector3 floorPos, Material concMat, Material stripeMat)
        {
            Box(name, parent, floorPos + Vector3.up * 0.72f, new Vector3(2.8f, 1.44f, 0.55f), concMat);
            Box(name + "_Foot", parent, floorPos + Vector3.up * 0.16f, new Vector3(2.86f, 0.32f, 0.78f), concMat, collider: false);
            Box(name + "_Stripe", parent, floorPos + Vector3.up * 1.18f, new Vector3(2.84f, 0.12f, 0.58f), stripeMat, collider: false);
        }

        internal static void BuildSandbagWall(Transform parent, string name, Vector3 floorPos, float width, Material bagMat)
        {
            Box(name, parent, floorPos + Vector3.up * 0.52f, new Vector3(width, 1.04f, 0.72f), bagMat);
            int cols = Mathf.Max(2, Mathf.RoundToInt(width / 0.65f));
            float step = width / cols;
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < cols; c++)
            {
                float xOff = -width * 0.5f + step * (c + 0.5f) + ((r % 2 == 1) ? 0.08f : -0.04f);
                Box($"{name}_Bag_{r}_{c}", parent, floorPos + new Vector3(xOff, 0.20f + r * 0.33f, 0f), new Vector3(step * 0.90f, 0.28f, 0.76f), bagMat, collider: false);
            }
        }

        private static void BuildBattleScarCluster(Transform parent, string name, Vector3 floorPos, Material charredMat, Material scorchMat, Material debrisMat)
        {
            Cyl(name + "_ScorchMark", parent, floorPos + Vector3.up * 0.012f, new Vector3(2.3f, 0.01f, 2.3f), scorchMat, collider: false);
            Cyl(name + "_BurnedBarrel", parent, floorPos + new Vector3(-0.35f, 0.50f, 0.20f), new Vector3(0.66f, 0.50f, 0.66f), charredMat);
            Box(name + "_BrokenPlank1", parent, floorPos + new Vector3(0.55f, 0.08f, -0.25f), new Vector3(0.95f, 0.08f, 0.24f), debrisMat, collider: false, yawDeg: 28f);
            Box(name + "_BrokenPlank2", parent, floorPos + new Vector3(0.32f, 0.14f, 0.42f), new Vector3(0.78f, 0.08f, 0.22f), debrisMat, collider: false, yawDeg: -42f);
        }

        private static void BuildWallSign(Transform parent, Vector3 pos, float yawDeg, string text, Material boardMat, Material borderMat)
        {
            GameObject plate = Box("CalloutSignPlate", parent, pos, new Vector3(2.65f, 0.66f, 0.08f), boardMat, collider: false, yawDeg: yawDeg);
            Box("CalloutSignTrim", plate.transform, new Vector3(0f, -0.27f, 0.02f), new Vector3(0.96f, 0.10f, 1.05f), borderMat, collider: false);
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 labelOffset = rot * new Vector3(0f, 0.02f, -0.06f);
            Label(parent, pos + labelOffset, text, 0.068f, new Color(1f, 0.88f, 0.30f), facingNorth: false, yawDeg: yawDeg);
        }

        private static void BuildWallSign(Transform parent, Vector3 pos, float yawDeg, string text, Material boardMat, Color labelCol)
        {
            Box("CalloutSignPlate", parent, pos, new Vector3(2.75f, 0.66f, 0.08f), boardMat, collider: false, yawDeg: yawDeg);
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 labelOffset = rot * new Vector3(0f, 0f, -0.06f);
            Label(parent, pos + labelOffset, text, 0.072f, labelCol, facingNorth: false, yawDeg: yawDeg);
        }

        private static void AttachFloodNightLight(GameObject fixture, Color col, float intensity, float range)
        {
            if (fixture == null) return;
            GameObject lGo = new GameObject("FloodPointLight");
            lGo.transform.SetParent(fixture.transform, false);
            lGo.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            Light lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = col;
            lt.intensity = intensity;
            lt.range = range;
            lt.shadows = LightShadows.None;
            Renderer r = fixture.GetComponent<Renderer>();
            NightLight nl = lGo.AddComponent<NightLight>();
            nl.Configure(lt, r != null ? new[] { r } : null, col * 2.4f);
        }

        private static void BuildContainer(Transform parent, string name, Vector3 pos, Vector3 size, Material bodyMat, Material ribMat)
        {
            Box(name, parent, pos, size, bodyMat);
            Box(name + "_Rim", parent, pos + Vector3.up * (size.y * 0.5f + 0.05f), new Vector3(size.x + 0.08f, 0.10f, size.z + 0.08f), ribMat, collider: false);
            Box(name + "_BaseRim", parent, pos - Vector3.up * (size.y * 0.5f - 0.05f), new Vector3(size.x + 0.06f, 0.10f, size.z + 0.06f), ribMat, collider: false);
            // Corrugated vertical steel side ribs + corner posts
            int ribs = 5;
            for (int i = 0; i < ribs; i++)
            {
                float t = Mathf.Lerp(-size.x * 0.40f, size.x * 0.40f, i / (float)(ribs - 1));
                Box($"{name}_Rib{i}", parent, pos + new Vector3(t, 0f, 0f), new Vector3(0.14f, size.y * 0.92f, size.z + 0.06f), ribMat, collider: false);
            }
        }

        private static void BuildTacticalCoverVan(Transform parent, Vector3 pos, Material steelMat, Material bodyMat)
        {
            Transform v = new GameObject("TacticalCoverVan").transform;
            v.SetParent(parent, false);
            v.localPosition = pos;
            v.localRotation = Quaternion.Euler(0f, -14f, 0f);
            Box("VanBody", v, new Vector3(0f, 1.15f, 0f), new Vector3(2.1f, 1.55f, 4.6f), bodyMat);
            Box("VanRoofRack", v, new Vector3(0f, 1.96f, -0.2f), new Vector3(1.85f, 0.08f, 3.6f), steelMat, collider: false);
            Box("VanHood", v, new Vector3(0f, 0.88f, 2.65f), new Vector3(1.95f, 0.92f, 1.15f), bodyMat);
            Box("VanBumper", v, new Vector3(0f, 0.48f, 3.28f), new Vector3(2.05f, 0.28f, 0.24f), steelMat, collider: false);
            Box("VanRearBumper", v, new Vector3(0f, 0.48f, -2.36f), new Vector3(2.05f, 0.26f, 0.22f), steelMat, collider: false);
            Material glass = Mat(new Color(0.08f, 0.12f, 0.18f), 0.78f, 0.35f);
            Box("VanWindshield", v, new Vector3(0f, 1.48f, 2.32f), new Vector3(1.85f, 0.62f, 0.14f), glass, collider: false, pitchDeg: -22f);
            Box("VanSideWinL", v, new Vector3(-1.06f, 1.42f, 0.85f), new Vector3(0.04f, 0.50f, 1.45f), glass, collider: false);
            Box("VanSideWinR", v, new Vector3(1.06f, 1.42f, 0.85f), new Vector3(0.04f, 0.50f, 1.45f), glass, collider: false);
            Material tire = Mat(new Color(0.09f, 0.09f, 0.10f), 0.15f);
            foreach (float x in new[] { -1.02f, 1.02f })
            foreach (float z in new[] { -1.45f, 1.85f })
            {
                Box("Wheel", v, new Vector3(x, 0.42f, z), new Vector3(0.32f, 0.84f, 0.84f), tire, collider: false);
            }
        }

        private static void BuildBombsiteVisual(Transform map, string id, Vector3 unscaledCenter, string letter, Material yellow, Material black, Material red)
        {
            float r = (SiteRadius / MapScale) - 0.35f; // 4.45m unscaled -> fits flush on 14.4x9.0 Site A deck & Site B slab!
            Box($"{id}_EdgeN", map, unscaledCenter + new Vector3(0f, 0.02f, r), new Vector3(r * 2f, 0.02f, 0.24f), yellow, collider: false);
            Box($"{id}_EdgeS", map, unscaledCenter + new Vector3(0f, 0.02f, -r), new Vector3(r * 2f, 0.02f, 0.24f), yellow, collider: false);
            Box($"{id}_EdgeE", map, unscaledCenter + new Vector3(r, 0.02f, 0f), new Vector3(0.24f, 0.02f, r * 2f), yellow, collider: false);
            Box($"{id}_EdgeW", map, unscaledCenter + new Vector3(-r, 0.02f, 0f), new Vector3(0.24f, 0.02f, r * 2f), yellow, collider: false);

            // Alternating yellow-black hazard chevrons along north & south borders
            for (int i = -3; i <= 3; i++)
            {
                Box($"{id}_HazN_{i}", map, unscaledCenter + new Vector3(i * 1.15f, 0.025f, r), new Vector3(0.48f, 0.022f, 0.25f), black, collider: false);
                Box($"{id}_HazS_{i}", map, unscaledCenter + new Vector3(i * 1.15f, 0.025f, -r), new Vector3(0.48f, 0.022f, 0.25f), black, collider: false);
            }

            // Spray-painted tactical plant target circle/cross + bold floor stencil "A" / "B"
            Box($"{id}_PlantPad", map, unscaledCenter + new Vector3(0f, 0.016f, 0f), new Vector3(3.1f, 0.018f, 3.1f), black, collider: false);
            Box($"{id}_PlantRingN", map, unscaledCenter + new Vector3(0f, 0.022f, 1.52f), new Vector3(3.15f, 0.02f, 0.14f), yellow, collider: false);
            Box($"{id}_PlantRingS", map, unscaledCenter + new Vector3(0f, 0.022f, -1.52f), new Vector3(3.15f, 0.02f, 0.14f), yellow, collider: false);
            Box($"{id}_Cross1", map, unscaledCenter + new Vector3(0f, 0.020f, 0f), new Vector3(2.4f, 0.018f, 0.18f), red, collider: false, yawDeg: 45f);
            Box($"{id}_Cross2", map, unscaledCenter + new Vector3(0f, 0.020f, 0f), new Vector3(2.4f, 0.018f, 0.18f), red, collider: false, yawDeg: -45f);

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
