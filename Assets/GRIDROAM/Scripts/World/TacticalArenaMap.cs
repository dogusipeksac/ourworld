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
            BuildEntranceGateAndRoad(_match);

            // Clear any stray overlapping non-arena trees/rocks inside the compound footprint & batch static walls for mobile 60 FPS!
            ClearStrayPropsInsideArena(transform.position);
            Transform arenaGeo = transform.Find("TacticalArena_Compound");
            if (arenaGeo != null) StaticBatchingUtility.Combine(arenaGeo.gameObject);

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

            Material asphalt = TacticalArenaMap.TexMat("MAT_TactRoad", new Color(0.76f, 0.77f, 0.80f), "ph_asphalt", new Vector2(3f, 8f), 0.22f);
            Material darkSteel = TacticalArenaMap.Mat(new Color(0.14f, 0.17f, 0.22f), 0.55f, 0.72f);
            Material accentOrange = TacticalArenaMap.Mat(new Color(0.92f, 0.42f, 0.12f), 0.35f, 0.15f);
            Material accentBlue = TacticalArenaMap.Mat(new Color(0.16f, 0.48f, 0.88f), 0.35f, 0.15f);
            Material accentRed = TacticalArenaMap.Mat(new Color(0.84f, 0.20f, 0.18f), 0.35f, 0.15f);
            Material glowCyan = TacticalArenaMap.EmissiveMat(new Color(0.18f, 0.82f, 0.96f), new Color(0.35f, 1.5f, 2.0f));

            float gz = 26.5f * TacticalArenaMap.MapScale; // 35.51f — sits flush on the expanded 83x70 north wall!
            TacticalArenaMap.Box("AccessRoad", ext, new Vector3(0f, 0.01f, gz + 16.0f), new Vector3(9.5f, 0.04f, 26f), asphalt, collider: false);
            TacticalArenaMap.Box("EntrancePlaza", ext, new Vector3(0f, 0.015f, gz + 5.5f), new Vector3(28f, 0.04f, 12f), asphalt, collider: false);

            // North Gatehouse Archway
            TacticalArenaMap.Box("GatePillarL", ext, new Vector3(-4.0f, 2.5f, gz), new Vector3(0.75f, 5.0f, 0.85f), darkSteel);
            TacticalArenaMap.Box("GatePillarR", ext, new Vector3(4.0f, 2.5f, gz), new Vector3(0.75f, 5.0f, 0.85f), darkSteel);
            TacticalArenaMap.Box("GateHeader", ext, new Vector3(0f, 5.15f, gz), new Vector3(9.8f, 1.45f, 0.95f), darkSteel);
            TacticalArenaMap.Box("GateTrimBlue", ext, new Vector3(-2.45f, 5.92f, gz), new Vector3(4.9f, 0.18f, 1.0f), accentBlue, collider: false);
            TacticalArenaMap.Box("GateTrimRed", ext, new Vector3(2.45f, 5.92f, gz), new Vector3(4.9f, 0.18f, 1.0f), accentRed, collider: false);
            TacticalArenaMap.Box("GateSignFace", ext, new Vector3(0f, 5.15f, gz + 0.52f), new Vector3(8.8f, 1.15f, 0.08f), accentOrange, collider: false);

            TacticalArenaMap.Label(ext, new Vector3(0f, 5.32f, gz + 0.60f), "TAKTİK ARENA  4 vs 4", 0.115f, Color.white, facingNorth: true);
            TacticalArenaMap.Label(ext, new Vector3(0f, 4.86f, gz + 0.60f), "CS:GO REKABETÇİ  ·  83x70 DUST ARENA", 0.064f, new Color(1f, 0.96f, 0.86f), facingNorth: true);

            // Glowing walk-in threshold strip
            TacticalArenaMap.Box("WalkInStrip", ext, new Vector3(0f, 0.03f, gz), new Vector3(7.0f, 0.03f, 2.6f), glowCyan, collider: false);
            TacticalArenaMap.Label(ext, new Vector3(0f, 0.08f, gz + 1.9f), "▶  4v4 MAÇA GİR  ◀", 0.075f, new Color(0.60f, 0.96f, 1f), facingNorth: true);

            // Decorative tactical cover at entrance plaza
            Material crate = TacticalArenaMap.TexMat("MAT_EntryCrate", new Color(0.74f, 0.56f, 0.36f), "ph_woodplanks", new Vector2(1.5f, 1.5f), 0.25f);
            TacticalArenaMap.Box("EntryCrateL1", ext, new Vector3(-7.4f, 0.65f, gz + 1.7f), new Vector3(1.3f, 1.3f, 1.3f), crate);
            TacticalArenaMap.Box("EntryCrateL2", ext, new Vector3(-8.8f, 0.65f, gz + 2.0f), new Vector3(1.3f, 1.3f, 1.3f), crate);
            TacticalArenaMap.Box("EntryCrateR1", ext, new Vector3(7.4f, 0.65f, gz + 1.7f), new Vector3(1.3f, 1.3f, 1.3f), crate);
            TacticalArenaMap.Box("EntryCrateR2", ext, new Vector3(7.8f, 1.85f, gz + 1.7f), new Vector3(1.1f, 1.1f, 1.1f), crate);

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
                    m.SetTexture("_BaseMap", diff);
                    m.SetTextureScale("_BaseMap", tiling);
                }
                if (norm != null && m.HasProperty("_BumpMap"))
                {
                    m.EnableKeyword("_NORMALMAP");
                    m.SetTexture("_BumpMap", norm);
                    m.SetTextureScale("_BumpMap", tiling);
                    if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.85f);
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
            if (mr != null && mat != null) mr.sharedMaterial = mat;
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
            if (mr != null && mat != null) mr.sharedMaterial = mat;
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
            Material midDoorMat = TexMat("MAT_TactDoor", new Color(0.32f, 0.25f, 0.19f), "ph_woodplanks", new Vector2(1f, 2f), 0.28f);
            Material roofMat = TexMat("MAT_TactRoof", new Color(0.30f, 0.34f, 0.40f), "metal_brushed", new Vector2(6f, 3f), 0.38f, 0.55f);
            Material containerRed = TexMat("MAT_ContRed", new Color(0.56f, 0.17f, 0.14f), "metal_brushed", new Vector2(3f, 2f), 0.36f, 0.48f);
            Material containerBlue = TexMat("MAT_ContBlue", new Color(0.14f, 0.30f, 0.50f), "metal_brushed", new Vector2(3f, 2f), 0.36f, 0.48f);
            Material containerOlive = TexMat("MAT_ContOlive", new Color(0.22f, 0.34f, 0.21f), "metal_brushed", new Vector2(3f, 2f), 0.34f, 0.42f);
            Material barrierMat = TexMat("MAT_TactBarrier", new Color(0.70f, 0.69f, 0.66f), "hamidiye_concrete_slab", new Vector2(2f, 1f), 0.16f);
            Material sandbagMat = TexMat("MAT_TactSandbag", new Color(0.62f, 0.56f, 0.43f), "fabric_linen", new Vector2(3f, 2f), 0.10f);
            Material steelMat = TexMat("MAT_TactSteel", new Color(0.18f, 0.21f, 0.25f), "metal_brushed", new Vector2(2f, 2f), 0.52f, 0.78f);
            Material barrelRed = Mat(new Color(0.74f, 0.18f, 0.15f), 0.44f, 0.42f);
            Material barrelBlue = Mat(new Color(0.16f, 0.36f, 0.68f), 0.44f, 0.42f);
            Material blueStripe = Mat(new Color(0.18f, 0.64f, 1.0f), 0.35f);
            Material redStripe = Mat(new Color(0.95f, 0.24f, 0.22f), 0.35f);
            Material siteYellow = Mat(new Color(0.96f, 0.76f, 0.14f), 0.30f);
            Material floodGlow = EmissiveMat(new Color(1f, 0.96f, 0.86f), new Color(2.6f, 2.3f, 1.7f));

            // 1. Base Floor + Perimeter Compound Walls with Sandstone Parapet Trim
            Box("Floor", map, new Vector3(0f, -0.15f, 0f), new Vector3(62.4f, 0.3f, 52.4f), sandFloor);
            Box("WallS", map, new Vector3(0f, 1.7f, -26.3f), new Vector3(62.8f, 7.4f, 0.75f), sandstoneWall);
            Box("WallE", map, new Vector3(31.3f, 1.7f, 0f), new Vector3(0.75f, 7.4f, 52.8f), sandstoneWall);
            Box("WallW", map, new Vector3(-31.3f, 1.7f, 0f), new Vector3(0.75f, 7.4f, 52.8f), sandstoneWall);
            Box("WallN_Left", map, new Vector3(-17.6f, 1.7f, 26.3f), new Vector3(27.6f, 7.4f, 0.75f), sandstoneWall);
            Box("WallN_Right", map, new Vector3(17.6f, 1.7f, 26.3f), new Vector3(27.6f, 7.4f, 0.75f), sandstoneWall);
            // Parapet cap trim along perimeter top
            Box("WallS_Cap", map, new Vector3(0f, 5.5f, -26.3f), new Vector3(63.2f, 0.25f, 1.0f), trimStone, collider: false);
            Box("WallE_Cap", map, new Vector3(31.3f, 5.5f, 0f), new Vector3(1.0f, 0.25f, 53.2f), trimStone, collider: false);
            Box("WallW_Cap", map, new Vector3(-31.3f, 5.5f, 0f), new Vector3(1.0f, 0.25f, 53.2f), trimStone, collider: false);

            // 2. Dividing Lane Walls with Dust2/Mirage Sandstone Connector Archways at Z = 0!
            foreach (float x in new[] { -10.5f, 10.5f })
            {
                Box("LaneWall_S", map, new Vector3(x, 1.95f, -7.8f), new Vector3(0.85f, 3.9f, 8.4f), innerWallMat);
                Box("LaneWall_N", map, new Vector3(x, 1.95f, 7.8f), new Vector3(0.85f, 3.9f, 8.4f), innerWallMat);
                // Archway overhead lintel spanning Z = -3.6..+3.6 at Y = 3.65m (walkable underneath!)
                Box("ArchLintel", map, new Vector3(x, 3.85f, 0f), new Vector3(1.05f, 0.75f, 7.6f), trimStone, collider: false);
                Box("ArchTrimS", map, new Vector3(x, 3.98f, -7.8f), new Vector3(1.0f, 0.22f, 8.6f), trimStone, collider: false);
                Box("ArchTrimN", map, new Vector3(x, 3.98f, 7.8f), new Vector3(1.0f, 0.22f, 8.6f), trimStone, collider: false);
            }

            // 3. Elevated SITE A Platform (+1.25m local -> +1.35m world with HeightScale=1.08) + Walkable Ramps
            const float siteALocalY = SiteAHeight / HeightScale;
            Box("SiteA_Deck", map, new Vector3(-20f, siteALocalY * 0.5f, 9f), new Vector3(14.4f, siteALocalY, 9.0f), concreteDeck);
            Box("SiteA_DeckTrim", map, new Vector3(-20f, siteALocalY - 0.06f, 9f), new Vector3(14.6f, 0.14f, 9.2f), trimStone, collider: false);
            // Smooth visual + collider ramps (Z = -1.5..4.5 and Z = 13.5..19.5)
            float rampLen = Mathf.Sqrt(6.0f * 6.0f + siteALocalY * siteALocalY);
            float rampPitch = Mathf.Atan2(siteALocalY, 6.0f) * Mathf.Rad2Deg;
            Box("SiteA_RampSouth", map, new Vector3(-20f, siteALocalY * 0.5f - 0.12f, 1.5f), new Vector3(6.4f, 0.24f, rampLen), concreteDeck, collider: false, yawDeg: 0f, pitchDeg: -rampPitch);
            Box("SiteA_RampNorth", map, new Vector3(-20f, siteALocalY * 0.5f - 0.12f, 16.5f), new Vector3(6.4f, 0.24f, rampLen), concreteDeck, collider: false, yawDeg: 0f, pitchDeg: rampPitch);
            // Low tactical safety rails flanking A ramps
            Box("SiteA_RailSL", map, new Vector3(-24.8f, siteALocalY + 0.45f, 4.6f), new Vector3(4.2f, 0.9f, 0.24f), steelMat);
            Box("SiteA_RailSR", map, new Vector3(-15.2f, siteALocalY + 0.45f, 4.6f), new Vector3(4.2f, 0.9f, 0.24f), steelMat);

            // Site A triple-box tactical cover sitting right on top of the +1.25m deck!
            Box("SiteA_Crate1", map, new Vector3(-15.8f, siteALocalY + 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Box("SiteA_Crate2", map, new Vector3(-15.8f, siteALocalY + 1.90f, 9.2f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate);
            Box("SiteA_Crate3", map, new Vector3(-14.5f, siteALocalY + 0.65f, 10.3f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Box("SiteA_CrateW", map, new Vector3(-25.0f, siteALocalY + 0.65f, 10.6f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Cyl("SiteA_Barrel1", map, new Vector3(-25.2f, siteALocalY + 0.52f, 6.2f), new Vector3(0.68f, 0.52f, 0.68f), barrelRed);

            // 4. SITE B Industrial Warehouse Shed (Steel Canopy + Trusses + Cargo Containers + Tactical Van!)
            Box("SiteB_Slab", map, new Vector3(20f, 0.01f, 9f), new Vector3(16f, 0.03f, 12f), concreteDeck, collider: false);
            Box("SiteB_Roof", map, new Vector3(21.5f, 4.75f, 10f), new Vector3(15.5f, 0.25f, 12.5f), roofMat, collider: false);
            // 4 Warehouse Steel Support Columns
            Box("SiteB_Col1", map, new Vector3(14.0f, 2.35f, 4.2f), new Vector3(0.36f, 4.7f, 0.36f), steelMat);
            Box("SiteB_Col2", map, new Vector3(28.8f, 2.35f, 4.2f), new Vector3(0.36f, 4.7f, 0.36f), steelMat);
            Box("SiteB_Col3", map, new Vector3(14.0f, 2.35f, 15.8f), new Vector3(0.36f, 4.7f, 0.36f), steelMat);
            Box("SiteB_Col4", map, new Vector3(28.8f, 2.35f, 15.8f), new Vector3(0.36f, 4.7f, 0.36f), steelMat);
            // Overhead warm warehouse strip lights
            Box("SiteB_Lamp1", map, new Vector3(20f, 4.55f, 7.5f), new Vector3(4.2f, 0.14f, 0.32f), floodGlow, collider: false);
            Box("SiteB_Lamp2", map, new Vector3(20f, 4.55f, 12.5f), new Vector3(4.2f, 0.14f, 0.32f), floodGlow, collider: false);

            // Site B Tactical Cover (crates + barrels)
            Box("SiteB_Crate1", map, new Vector3(15.6f, 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Box("SiteB_Crate2", map, new Vector3(15.6f, 1.90f, 9.2f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate);
            Box("SiteB_Crate3", map, new Vector3(14.4f, 0.65f, 10.4f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Box("SiteB_CrateE", map, new Vector3(24.6f, 0.65f, 4.0f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Cyl("SiteB_Barrel1", map, new Vector3(24.8f, 0.52f, 12.4f), new Vector3(0.68f, 0.52f, 0.68f), barrelBlue);
            Cyl("SiteB_Barrel2", map, new Vector3(25.6f, 0.52f, 11.7f), new Vector3(0.68f, 0.52f, 0.68f), barrelRed);

            // 5. Classic CS Mid Double Doors + Mid Crate Stacks + Overhead Sniper Bridge Accent
            Box("MidDoor_L", map, new Vector3(-4.2f, 1.95f, 0.35f), new Vector3(4.6f, 3.9f, 0.45f), midDoorMat, yawDeg: 7f);
            Box("MidDoor_R", map, new Vector3(4.2f, 1.95f, -0.35f), new Vector3(4.6f, 3.9f, 0.45f), midDoorMat, yawDeg: -7f);
            Box("MidDoor_Frame", map, new Vector3(0f, 4.0f, 0f), new Vector3(12.2f, 0.45f, 0.85f), steelMat, collider: false);
            Box("MidCrate_SW1", map, new Vector3(-5.6f, 0.65f, -8.5f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Box("MidCrate_SW2", map, new Vector3(-5.6f, 1.85f, -8.5f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate);
            Box("MidCrate_NE1", map, new Vector3(5.6f, 0.65f, 8.5f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Box("MidCrate_NE2", map, new Vector3(5.6f, 1.85f, 8.5f), new Vector3(1.2f, 1.2f, 1.2f), woodCrate);
            Box("MidCrate_SE", map, new Vector3(5.6f, 0.65f, -9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);
            Box("MidCrate_NW", map, new Vector3(-5.6f, 0.65f, 9.2f), new Vector3(1.3f, 1.3f, 1.3f), woodCrate);

            // 6. Shipping Containers (with realistic side steel ribs!) & Parked Tactical Armored Van in B Long!
            BuildContainer(map, "Container_A_Olive", new Vector3(-26.8f, 1.35f, -8.5f), new Vector3(4.8f, 2.7f, 2.5f), containerOlive, steelMat);
            BuildContainer(map, "Container_B_Blue", new Vector3(26.8f, 1.35f, 9.5f), new Vector3(4.6f, 2.7f, 2.5f), containerBlue, steelMat);
            BuildContainer(map, "Container_BackW", new Vector3(-26.2f, 1.35f, 21.0f), new Vector3(5.2f, 2.7f, 2.5f), containerRed, steelMat);
            BuildContainer(map, "Container_BackE", new Vector3(26.2f, 1.35f, -21.0f), new Vector3(5.2f, 2.7f, 2.5f), containerOlive, steelMat);
            BuildTacticalCoverVan(map, new Vector3(26.2f, 0f, -8.5f), steelMat, containerBlue);

            // 7. Sandbag Fortifications & Spawn Cover Barriers (prevent instant spawn-to-spawn sniping!)
            Box("SpawnCover_BlueL", map, new Vector3(-4.2f, 0.72f, -17.2f), new Vector3(2.8f, 1.44f, 0.55f), barrierMat);
            Box("SpawnCover_BlueR", map, new Vector3(4.2f, 0.72f, -17.2f), new Vector3(2.8f, 1.44f, 0.55f), barrierMat);
            Box("SpawnCover_RedL", map, new Vector3(-4.2f, 0.72f, 17.2f), new Vector3(2.8f, 1.44f, 0.55f), barrierMat);
            Box("SpawnCover_RedR", map, new Vector3(4.2f, 0.72f, 17.2f), new Vector3(2.8f, 1.44f, 0.55f), barrierMat);
            Box("Sandbag_ALong", map, new Vector3(-24.4f, 0.52f, -13.5f), new Vector3(2.6f, 1.04f, 0.7f), sandbagMat);
            Box("Sandbag_ALong2", map, new Vector3(-15.2f, 0.52f, -6.5f), new Vector3(2.2f, 1.04f, 0.7f), sandbagMat);
            Box("Sandbag_BLong", map, new Vector3(15.2f, 0.52f, -6.5f), new Vector3(2.2f, 1.04f, 0.7f), sandbagMat);

            // Team Spawn Stripes & Painted Bombsite A (elevated) & B zones
            Box("BlueSpawnStripe", map, new Vector3(0f, 0.018f, -19.2f), new Vector3(18f, 0.02f, 0.38f), blueStripe, collider: false);
            Box("RedSpawnStripe", map, new Vector3(0f, 0.018f, 19.2f), new Vector3(18f, 0.02f, 0.38f), redStripe, collider: false);
            BuildBombsiteVisual(map, "SiteA", SiteACenterLocal, "A", siteYellow, redStripe);
            BuildBombsiteVisual(map, "SiteB", SiteBCenterLocal, "B", siteYellow, redStripe);

            // 8. 4 Corner Watchtowers & Stadium Floodlights
            Vector3[] towers =
            {
                new Vector3(-29.2f, 0f, -24.2f), new Vector3(-29.2f, 0f, 24.2f),
                new Vector3( 29.2f, 0f, -24.2f), new Vector3( 29.2f, 0f, 24.2f)
            };
            for (int i = 0; i < towers.Length; i++)
            {
                Box($"TowerBase_{i}", map, towers[i] + Vector3.up * 3.8f, new Vector3(2.2f, 7.6f, 2.2f), steelMat, collider: false);
                Box($"TowerRoof_{i}", map, towers[i] + Vector3.up * 8.0f, new Vector3(2.8f, 0.28f, 2.8f), roofMat, collider: false);
                Box($"TowerLamp_{i}", map, towers[i] + Vector3.up * 7.6f, new Vector3(1.6f, 0.34f, 0.65f), floodGlow, collider: false);
            }

            BuildGraph();
        }

        private static void BuildContainer(Transform parent, string name, Vector3 pos, Vector3 size, Material bodyMat, Material ribMat)
        {
            GameObject c = Box(name, parent, pos, size, bodyMat);
            // Subtle roof rim detail
            Box(name + "_Rim", parent, pos + Vector3.up * (size.y * 0.5f + 0.05f), new Vector3(size.x + 0.08f, 0.10f, size.z + 0.08f), ribMat, collider: false);
        }

        private static void BuildTacticalCoverVan(Transform parent, Vector3 pos, Material steelMat, Material bodyMat)
        {
            Transform v = new GameObject("TacticalCoverVan").transform;
            v.SetParent(parent, false);
            v.localPosition = pos;
            v.localRotation = Quaternion.Euler(0f, -14f, 0f);
            Box("VanBody", v, new Vector3(0f, 1.15f, 0f), new Vector3(2.1f, 1.55f, 4.6f), bodyMat);
            Box("VanHood", v, new Vector3(0f, 0.88f, 2.65f), new Vector3(1.95f, 0.92f, 1.15f), bodyMat);
            Box("VanBumper", v, new Vector3(0f, 0.48f, 3.28f), new Vector3(2.05f, 0.28f, 0.24f), steelMat, collider: false);
            Material glass = Mat(new Color(0.08f, 0.12f, 0.18f), 0.78f, 0.35f);
            Box("VanWindshield", v, new Vector3(0f, 1.48f, 2.32f), new Vector3(1.85f, 0.62f, 0.14f), glass, collider: false, pitchDeg: -22f);
            Material tire = Mat(new Color(0.09f, 0.09f, 0.10f), 0.15f);
            foreach (float x in new[] { -1.02f, 1.02f })
            foreach (float z in new[] { -1.45f, 1.85f })
            {
                Box("Wheel", v, new Vector3(x, 0.42f, z), new Vector3(0.32f, 0.84f, 0.84f), tire, collider: false);
            }
        }

        private static void BuildBombsiteVisual(Transform map, string id, Vector3 center, string letter, Material yellow, Material red)
        {
            float r = SiteRadius - 0.35f;
            Box($"{id}_EdgeN", map, center + new Vector3(0f, 0.02f, r), new Vector3(r * 2f, 0.02f, 0.22f), yellow, collider: false);
            Box($"{id}_EdgeS", map, center + new Vector3(0f, 0.02f, -r), new Vector3(r * 2f, 0.02f, 0.22f), yellow, collider: false);
            Box($"{id}_EdgeE", map, center + new Vector3(r, 0.02f, 0f), new Vector3(0.22f, 0.02f, r * 2f), yellow, collider: false);
            Box($"{id}_EdgeW", map, center + new Vector3(-r, 0.02f, 0f), new Vector3(0.22f, 0.02f, r * 2f), yellow, collider: false);
            Box($"{id}_Cross1", map, center + new Vector3(0f, 0.022f, 0f), new Vector3(2.4f, 0.02f, 0.24f), red, collider: false, yawDeg: 45f);
            Box($"{id}_Cross2", map, center + new Vector3(0f, 0.022f, 0f), new Vector3(2.4f, 0.02f, 0.24f), red, collider: false, yawDeg: -45f);

            float wallX = center.x < 0f ? -11.05f : 11.05f;
            float signYaw = center.x < 0f ? 90f : -90f;
            Label(map, new Vector3(wallX, center.y + 2.4f, center.z), $"[ {letter} ]", 0.145f, new Color(1f, 0.84f, 0.18f), facingNorth: false, yawDeg: signYaw);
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
