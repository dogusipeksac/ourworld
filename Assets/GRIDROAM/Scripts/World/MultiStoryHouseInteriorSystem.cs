using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// The upper floor of the houses one can walk into. Stairs, well, parquet, walls and windows are part of the house models
    /// (scripts/blender/worldkit/loft.py); this adds what one walks on, the furniture, and the camera and light of the room.
    /// </summary>
    public sealed class MultiStoryHouseInteriorSystem : MonoBehaviour
    {
        public static MultiStoryHouseInteriorSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        /// <summary>One house model. The flight stands where loft.py cut the well: change both.</summary>
        private sealed class Loft
        {
            public float MinX, MaxX, MinZ, MaxZ, Floor;
            /// <summary>Street door in the +Z wall.</summary>
            public float DoorX;
            public RoomPlan.Flight Flight;
            /// <summary>Middle and half width of the windows in the -X/+X walls and in the -Z/+Z walls: nothing tall may stand there.</summary>
            public Vector2[] Side, Back, Front;
        }

        private static readonly Loft Selman = new Loft
        {
            MinX = -3.92f, MaxX = 4.32f, MinZ = -6.12f, MaxZ = 0.52f, Floor = 3.40f, DoorX = -2.65f, Flight = Climb(true, 1f, -0.94f, -0.05f, 4.1f),
            Side = new[] { new Vector2(-4.6f, .9f), new Vector2(-1.2f, .9f), new Vector2(-4.4f, .9f), new Vector2(-1f, .9f) }, Back = new[] { new Vector2(-1.8f, .9f), new Vector2(2.2f, .9f) }, Front = new[] { new Vector2(2.4f, 1.3f), new Vector2(-.5f, .8f), new Vector2(-2.65f, .8f) }
        };
        private static readonly Loft Yellow = new Loft
        {
            MinX = -5f, MaxX = 5f, MinZ = -4.6f, MaxZ = 4.6f, Floor = 3.30f, Flight = Climb(true, 1f, -1.14f, 2.26f, 4.4f),
            Side = new[] { new Vector2(-3.3f, .9f), new Vector2(0f, .6f), new Vector2(3.3f, .9f) }, Back = new[] { new Vector2(-3.4f, .95f), new Vector2(0f, .95f), new Vector2(3.4f, .95f) }, Front = new[] { new Vector2(-3f, 1.05f), new Vector2(0f, 1f), new Vector2(3f, 1.05f) }
        };
        private static readonly Loft Modern = new Loft
        {
            MinX = -5.6f, MaxX = 5.6f, MinZ = -4.8f, MaxZ = 4.8f, Floor = 3.35f, Flight = Climb(true, 1f, -1.27f, 2.46f, 4.4f),
            Side = new[] { new Vector2(-3.3f, .9f), new Vector2(0f, .7f), new Vector2(3.3f, .9f) }, Back = new[] { new Vector2(-3.6f, 1f), new Vector2(0f, 1f), new Vector2(3.6f, 1f) }, Front = new[] { new Vector2(-3.2f, 1.5f), new Vector2(-.15f, .7f), new Vector2(3.2f, 1.4f) }
        };

        private static readonly (string house, Loft loft)[] Houses =
        {
            ("Selman_No48_HeroHouse", Selman), ("Selman_No48_Backdrop_YellowApt", Yellow), ("Selman_GursuCorner_EastApt", Yellow), ("Kadife_No32_YellowApt", Yellow),
            ("Selman_No48_Backdrop_ModernApt", Modern), ("Selman_CicekciCorner_WestApt", Modern)
        };

        private static RoomPlan.Flight Climb(bool alongX, float sign, float start, float across, float run) => new RoomPlan.Flight { Found = true, AlongX = alongX, Sign = sign, Start = start, Across = across, Run = run };

        public static MultiStoryHouseInteriorSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("MultiStoryHouseInteriorSystem");
            Instance = go.AddComponent<MultiStoryHouseInteriorSystem>();
            return Instance;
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
            RaiseLowLintels();
            ClearDoorways();
            foreach ((string name, Loft loft) in Houses)
            {
                GameObject house = GameObject.Find(name);
                if (house != null && house.transform.Find("SecondFloor_Walkable") == null) BuildUpperFloor(house.transform, loft);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Some houses stand in the scene scaled down, which left their inner doorways 1.78 m high: too low for a 1.80 m player.</summary>
        private static void RaiseLowLintels()
        {
            const float clear = 2.15f;
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform t = r.transform;
                if (t.parent == null || !r.name.EndsWith("_Lintel")) continue;
                float unit = t.parent.lossyScale.y, floor = 0.09f, top = t.localPosition.y + t.localScale.y * 0.5f, under = t.localPosition.y - t.localScale.y * 0.5f, want = floor + clear / unit;
                if (under >= want) continue;
                if (top - want < 0.04f) { r.gameObject.SetActive(false); continue; }
                t.localPosition = new Vector3(t.localPosition.x, (top + want) * 0.5f, t.localPosition.z);
                t.localScale = new Vector3(t.localScale.x, top - want, t.localScale.z);
            }
        }

        /// <summary>A bed or table standing before an inner doorway: the opening slides along its wall until one can walk through.</summary>
        private static void ClearDoorways()
        {
            var furniture = new Dictionary<Transform, List<Bounds>>();
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Transform lintel = r.transform, house = lintel.parent;
                if (house == null || !r.name.EndsWith("_Lintel")) continue;
                if (!furniture.TryGetValue(house, out List<Bounds> solid))
                {
                    furniture[house] = solid = new List<Bounds>();
                    foreach (MeshRenderer m in house.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (m.name.StartsWith("Wall_") || m.name == "DoorPanel" || !m.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) continue;
                        Bounds b = RoomPlan.Local(house, m.transform, f.sharedMesh.bounds);
                        if (b.size.x < 5f && b.size.z < 5f && b.size.y > 0.2f && b.min.y < 1.5f) solid.Add(b);
                    }
                }
                string wall = r.name.Substring(0, r.name.Length - "_Lintel".Length);
                Transform a = house.Find(wall + "_A"), c = house.Find(wall + "_B");
                Vector3 size = lintel.localScale; int axis = size.z > size.x ? 2 : 0;
                Vector3 along = axis == 2 ? Vector3.forward : Vector3.right, through = axis == 2 ? Vector3.right : Vector3.forward;
                bool Free(float slide)
                {
                    var walk = new Bounds(new Vector3(lintel.localPosition.x, 1.1f, lintel.localPosition.z) + along * slide, along * Mathf.Min(0.95f, size[axis] - 0.1f) + through * 2.1f + Vector3.up * 1.8f);
                    return !solid.Exists(s => s.Intersects(walk));
                }
                if (Free(0f)) continue;
                bool done = false;
                float down = a != null ? a.localScale[axis] : 0f, up = c != null ? c.localScale[axis] : 0f; // wall left on either side
                for (float by = 0.1f; by <= 1.6f; by += 0.1f)
                {
                    float slide = by <= up && Free(by) ? by : by <= down && Free(-by) ? -by : 0f;
                    if (slide == 0f) continue;
                    lintel.localPosition += along * slide;
                    Stretch(a, axis, slide, 1f);
                    Stretch(c, axis, -slide, -1f);
                    done = true;
                    break;
                }
                if (!done) PushBack(house, lintel, through, along, size[axis]);
            }
        }

        /// <summary>No room to slide the opening: the table before it gives way by up to half a metre.</summary>
        private static void PushBack(Transform house, Transform lintel, Vector3 through, Vector3 along, float width)
        {
            var pieces = new List<(Transform t, Bounds b)>();
            foreach (Transform t in house)
            {
                Bounds b = default; bool any = false;
                foreach (MeshFilter f in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh == null) continue;
                    Bounds p = RoomPlan.Local(house, f.transform, f.sharedMesh.bounds);
                    if (any) b.Encapsulate(p); else { b = p; any = true; }
                }
                if (any && b.size.y > 0.2f && b.size.y < 4f && b.min.y < 1.5f) pieces.Add((t, b));
            }
            var walk = new Bounds(new Vector3(lintel.localPosition.x, 1.1f, lintel.localPosition.z), along * Mathf.Min(0.95f, width - 0.1f) + through * 2.1f + Vector3.up * 1.8f);
            foreach (var p in pieces)
            {
                if (p.t.name.StartsWith("Wall_") || p.b.size.x > 4f || p.b.size.z > 4f || !p.b.Intersects(walk)) continue;
                Vector3 away = through * Mathf.Sign(Vector3.Dot(p.b.center - walk.center, through));
                for (float by = 0.5f; by > 0.05f; by -= 0.1f)
                {
                    var to = new Bounds(p.b.center + away * by, p.b.size - Vector3.one * 0.04f);
                    if (pieces.Exists(o => o.t != p.t && !o.b.Intersects(p.b) && o.b.Intersects(to))) continue;
                    p.t.localPosition += away * by;
                    break;
                }
            }
        }

        /// <summary>Moves the end of a wall that faces the doorway; the other end stays.</summary>
        private static void Stretch(Transform wall, int axis, float by, float towards)
        {
            if (wall == null) return;
            Vector3 s = wall.localScale, p = wall.localPosition;
            s[axis] += by; p[axis] += by * 0.5f * towards;
            if (s[axis] < 0.05f) { wall.gameObject.SetActive(false); return; }
            wall.localScale = s; wall.localPosition = p;
        }

        private const float StairW = 1.1f, GroundY = 0.09f, RoomH = 2.6f;

        private static void BuildUpperFloor(Transform house, Loft o)
        {
            // The old one-piece ceiling collider would close the well.
            foreach (BoxCollider bc in house.GetComponentsInChildren<BoxCollider>(true))
            {
                if (bc.isTrigger) continue;
                string bn = bc.name.ToLowerInvariant();
                if (bn.Contains("roof") || bn.Contains("ceil") || (bc.center.y >= 2.8f && bc.center.y <= 3.9f && bc.size.y <= 0.65f)) bc.enabled = false;
            }

            // The windows of this storey belong to the model now; the ones once stuck on the wall would stand in its openings.
            foreach (Transform t in house)
                if (t.name.Contains("_Win") && t.name.Contains("_F1_")) t.gameObject.SetActive(false);

            Transform root = new GameObject("SecondFloor_Walkable").transform;
            root.SetParent(house, false);
            RoomPlan.Flight f = o.Flight;
            float fy = o.Floor, rise = fy - GroundY, hyp = Mathf.Sqrt(f.Run * f.Run + rise * rise), w = o.MaxX - o.MinX, d = o.MaxZ - o.MinZ, cx = (o.MinX + o.MaxX) * 0.5f, cz = (o.MinZ + o.MaxZ) * 0.5f;

            // Stairs: a smooth ramp to walk on. The steps are drawn by the house; their unseen boxes keep bought furniture off them (RoomPlan).
            Quaternion slope = Quaternion.LookRotation(f.Dir) * Quaternion.Euler(-Mathf.Atan2(rise, f.Run) * Mathf.Rad2Deg, 0f, 0f);
            Transform ramp = Solid(root, "StairWalkRampCollider", f.At(0.5f, GroundY + rise * 0.5f) - slope * Vector3.up * 0.09f, new Vector3(StairW, 0.18f, hyp + 0.1f));
            ramp.localRotation = slope;
            const int steps = 13;
            for (int s = 0; s < steps; s++)
            {
                float t = (s + 0.5f) / steps;
                GameObject step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = $"Step_{s}";
                Destroy(step.GetComponent<Collider>());
                step.GetComponent<MeshRenderer>().enabled = false;
                step.transform.SetParent(root, false);
                step.transform.localPosition = f.At(t, Mathf.Lerp(GroundY, fy, t) - 0.03f);
                step.transform.localScale = f.Size(f.Run / steps + 0.06f, 0.10f, StairW - 0.04f);
            }

            // Floor round the well, which is open only where the climber's head needs it
            float open = Mathf.Clamp01((rise - 2.4f) / rise - 0.45f / f.Run);
            Vector3 h0 = f.At(open, fy), h1 = f.At(1f, fy), half = f.Size(0f, 0f, StairW * 0.5f + 0.04f);
            var hole = new Rect { min = new Vector2(Mathf.Min(h0.x, h1.x) - half.x, Mathf.Min(h0.z, h1.z) - half.z), max = new Vector2(Mathf.Max(h0.x, h1.x) + half.x, Mathf.Max(h0.z, h1.z) + half.z) };
            Slab(root, o.MinX, o.MaxX, o.MinZ, hole.yMin, fy);
            Slab(root, o.MinX, o.MaxX, hole.yMax, o.MaxZ, fy);
            Slab(root, o.MinX, hole.xMin, hole.yMin, hole.yMax, fy);
            Slab(root, hole.xMax, o.MaxX, hole.yMin, hole.yMax, fy);

            Vector3 across = f.AlongX ? Vector3.forward : Vector3.right, mid = f.At((1f + open) * 0.5f, fy + 0.5f);
            for (float side = -1f; side <= 1f; side += 2f)
                Solid(root, "StairwellGuardRail", mid + across * (side * (StairW * 0.5f + 0.08f)), f.Size(f.Run * (1f - open), 1f, 0.06f));
            Solid(root, "StairwellGuardRail", f.At(open, fy + 0.5f) - f.Dir * 0.06f, f.Size(0.06f, 1f, StairW + 0.2f));

            float wy = fy + RoomH * 0.5f;
            Solid(root, "F2_Wall_W", new Vector3(o.MinX - 0.08f, wy, cz), new Vector3(0.16f, RoomH, d));
            Solid(root, "F2_Wall_E", new Vector3(o.MaxX + 0.08f, wy, cz), new Vector3(0.16f, RoomH, d));
            Solid(root, "F2_Wall_N", new Vector3(cx, wy, o.MinZ - 0.08f), new Vector3(w, RoomH, 0.16f));
            Solid(root, "F2_Wall_S", new Vector3(cx, wy, o.MaxZ + 0.08f), new Vector3(w, RoomH, 0.16f));
            Solid(root, "F2_Ceiling", new Vector3(cx, fy + RoomH + 0.08f, cz), new Vector3(w, 0.16f, d));

            Furnish(root, o, hole);
            DressArchitecturalFixtures(root, o, cx, cz, fy);

            Light light = new GameObject("F2_Light").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = new Vector3(cx, fy + RoomH - 0.45f, cz);
            light.type = LightType.Point; light.range = 12f; light.intensity = 2.4f; light.color = new Color(1f, 0.93f, 0.80f); light.shadows = LightShadows.None;
            Transform zone = new GameObject("F2_Zone").transform;
            zone.SetParent(root, false);
            zone.localPosition = new Vector3(cx, wy, cz);
            zone.gameObject.AddComponent<BoxCollider>().size = new Vector3(w - 0.1f, RoomH, d - 0.1f);
            zone.gameObject.AddComponent<InteriorZone>().Configure(new[] { light }, 2.25f);
        }

        private static void DressArchitecturalFixtures(Transform root, Loft o, float cx, float cz, float fy)
        {
            // 1. Flush brass & opal-glass ceiling luminaire right above room center (and ground floor center)
            WorldKit.Place("Interior_CeilingLamp", root, new Vector3(cx, fy + RoomH - 0.01f, cz), Quaternion.identity, shadows: false);
            WorldKit.Place("Interior_CeilingLamp", root, new Vector3(cx, fy - 0.12f, cz), Quaternion.identity, shadows: false);

            // 2. Wall light switches & Schuko electrical outlets on interior perimeter clear of openings
            WorldKit.Place("Interior_WallSwitchSet", root, new Vector3(o.MinX + 0.01f, fy, cz), 90f);
            WorldKit.Place("Interior_WallSwitchSet", root, new Vector3(o.MaxX - 0.01f, fy, cz), -90f);
            WorldKit.Place("Interior_WallSwitchSet", root, new Vector3(o.MinX + 0.01f, GroundY, cz), 90f);

            // 3. Sheer tulle & linen window curtains on upper-floor windows (clear of balcony door)
            uint drapeAccent = WorldKit.Accent(o == Selman ? 4 : o == Yellow ? 3 : 1);
            foreach (Vector2 v in o.Back)
            {
                Vector3 scale = new Vector3(Mathf.Clamp((v.y * 2f) / 1.85f, 0.72f, 1.35f), 1f, 1f);
                WorldKit.Place("Interior_WindowCurtain", root, new Vector3(v.x, fy + 0.02f, o.MinZ + 0.03f), Quaternion.identity, scale, drapeAccent, shadows: false);
            }
            for (int i = 0; i < o.Side.Length && i < 2; i++)
            {
                Vector2 v = o.Side[i];
                Vector3 scale = new Vector3(Mathf.Clamp((v.y * 2f) / 1.85f, 0.72f, 1.25f), 1f, 1f);
                WorldKit.Place("Interior_WindowCurtain", root, new Vector3(o.MinX + 0.03f, fy + 0.02f, v.x), Quaternion.Euler(0f, 90f, 0f), scale, drapeAccent, shadows: false);
                WorldKit.Place("Interior_WindowCurtain", root, new Vector3(o.MaxX - 0.03f, fy + 0.02f, v.x), Quaternion.Euler(0f, -90f, 0f), scale, drapeAccent, shadows: false);
            }
        }

        /// <summary>Bedroom, study corner and sitting corner from the same models as downstairs, along the walls and clear of the stairs and the windows.</summary>
        private static void Furnish(Transform root, Loft o, Rect hole)
        {
            var room = new Bounds();
            room.SetMinMax(new Vector3(o.MinX, o.Floor, o.MinZ), new Vector3(o.MaxX, o.Floor + RoomH, o.MaxZ));
            var plan = new RoomPlan(root, room, 0f);
            plan.Doors.Clear(); plan.Solid.Clear();
            Vector3 arrive = o.Flight.At(1f, 0f) + o.Flight.Dir * 0.7f;
            plan.Solid.Add(new Bounds(new Vector3(hole.center.x, o.Floor + 1f, hole.center.y), new Vector3(hole.width + 0.9f, 2f, hole.height + 0.9f)));
            plan.Solid.Add(new Bounds(new Vector3(arrive.x, o.Floor + 1f, arrive.z), new Vector3(1.4f, 2f, 1.4f)));
            const float sill = 1.3f; // a headboard or a desk may reach a little above the window sill
            void Window(Vector3 at, Vector3 size) => plan.Solid.Add(new Bounds(new Vector3(at.x, o.Floor + sill + 0.8f, at.z), size));
            foreach (Vector2 v in o.Side) { Window(new Vector3(o.MinX, 0f, v.x), new Vector3(0.5f, 1.6f, v.y * 2f)); Window(new Vector3(o.MaxX, 0f, v.x), new Vector3(0.5f, 1.6f, v.y * 2f)); }
            foreach (Vector2 v in o.Back) Window(new Vector3(v.x, 0f, o.MinZ), new Vector3(v.y * 2f, 1.6f, 0.5f));
            foreach (Vector2 v in o.Front) Window(new Vector3(v.x, 0f, o.MaxZ), new Vector3(v.y * 2f, 1.6f, 0.5f));
            if (o != Selman) plan.Solid.Add(new Bounds(new Vector3(o.Front[o == Modern ? 0 : 1].x, o.Floor + 1f, o.MaxZ), new Vector3(1.9f, 2f, 1.6f))); // balcony door

            foreach (string model in new[] { "Interior_BedroomSet", "Interior_Wardrobe", "Interior_TurkishSofaL", "Interior_StudyDesk", "Interior_TvUnitVitrin", "Home_Drawer", "Home_Chest" })
            {
                GameObject go = WorldKit.Place(model, root, Vector3.zero, Quaternion.identity);
                if (go == null) continue;
                Bounds b = Of(root, go.transform);
                Vector3 size = b.size + new Vector3(0.06f, 0f, 0.02f);
                if (!plan.FindWallSpot(size, out Vector3 at, out float yaw)) { Destroy(go); continue; }
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                go.transform.localPosition = at + turn * (go.transform.localPosition - new Vector3(b.center.x, b.min.y, b.center.z));
                go.transform.localRotation = turn * go.transform.localRotation;
                Bounds stands = Of(root, go.transform);
                plan.Solid.Add(new Bounds(stands.center, stands.size + new Vector3(0.5f, 0f, 0.5f))); // room to walk round it
                if (model == "Interior_TurkishSofaL") SittingCorner(root, plan, new Vector3(stands.center.x, o.Floor, stands.center.z) + turn * Vector3.forward * (size.z * 0.5f + 0.75f), turn);
                if (!WorldKit.AddShapeColliders(go, model)) // its own shape first: a box round an L-shaped sofa stops you in the empty corner
                    Solid(root, "F2_" + model, new Vector3(stands.center.x, stands.min.y + Mathf.Min(stands.size.y, 2f) * 0.5f, stands.center.z), new Vector3(stands.size.x - 0.1f, Mathf.Min(stands.size.y, 2f) * (model == "Interior_BedroomSet" || model == "Interior_TurkishSofaL" ? 0.55f : 1f), stands.size.z - 0.1f));
            }
        }

        /// <summary>Rug and tea table before the sofa, if that floor is free.</summary>
        private static void SittingCorner(Transform root, RoomPlan plan, Vector3 at, Quaternion turn)
        {
            GameObject table = WorldKit.Place("Interior_TurkishTeaTable", root, at, turn);
            if (table == null) return;
            Bounds b = Of(root, table.transform);
            Vector3 lo = plan.Room.min, hi = plan.Room.max;
            if (b.min.x < lo.x + 0.4f || b.max.x > hi.x - 0.4f || b.min.z < lo.z + 0.4f || b.max.z > hi.z - 0.4f || plan.Solid[0].Intersects(b) || plan.Solid[1].Intersects(b)) { Destroy(table); return; }
            WorldKit.Place("Interior_TurkishRugKilim", root, at + Vector3.up * 0.005f, turn);
            Solid(root, "F2_TeaTable", b.center, b.size - new Vector3(0.1f, 0f, 0.1f));
            plan.Solid.Add(new Bounds(b.center, b.size + new Vector3(1.1f, 0f, 1.1f)));
        }

        private static Bounds Of(Transform frame, Transform t)
        {
            Bounds b = default; bool any = false;
            foreach (MeshFilter m in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (m.sharedMesh == null) continue;
                Bounds q = RoomPlan.Local(frame, m.transform, m.sharedMesh.bounds);
                if (any) b.Encapsulate(q); else { b = q; any = true; }
            }
            return b;
        }

        private static void Slab(Transform root, float x0, float x1, float z0, float z1, float top)
        {
            if (x1 - x0 < 0.02f || z1 - z0 < 0.02f) return;
            Solid(root, "Floor2_Slab", new Vector3((x0 + x1) * 0.5f, top - 0.08f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, 0.16f, z1 - z0));
        }

        private static Transform Solid(Transform parent, string name, Vector3 at, Vector3 size)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.gameObject.AddComponent<BoxCollider>().size = size;
            return t;
        }
    }
}
