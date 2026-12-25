#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private const float FillCell = .5f, FillX0 = -480f, FillZ0 = -520f;
        private const int FillW = 2080, FillH = 2080;

        /// <summary>
        /// -botMode fill: finds every plot beside a street east of the strait on which nothing stands, and writes houses for them to Logs/MoreHouses.json
        /// (goes to Resources/Maps). It looks at the finished world, with everything switched on that is only shown nearby.
        /// </summary>
        private static IEnumerator Play_fill()
        {
            yield return FishBoot();
            yield return 6f;
            var solid = new bool[FillW * FillH];
            var why = new Dictionary<string, int>();
            void Mark(Bounds b, float grow, string name)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((b.min.x - grow - FillX0) / FillCell)), x1 = Mathf.Min(FillW - 1, Mathf.FloorToInt((b.max.x + grow - FillX0) / FillCell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((b.min.z - grow - FillZ0) / FillCell)), z1 = Mathf.Min(FillH - 1, Mathf.FloorToInt((b.max.z + grow - FillZ0) / FillCell));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) solid[z * FillW + x] = true;
            }
            Bounds World(Transform t, Bounds l)
            {
                Matrix4x4 m = t.localToWorldMatrix; Vector3 e = l.extents;
                return new Bounds(m.MultiplyPoint3x4(l.center), 2f * new Vector3(Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z, Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z, Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z));
            }
            bool Moves(Transform t) => t.GetComponentInParent<ProceduralHumanoid>() != null || t.GetComponentInParent<OurWorld.Vehicle.SedanVehicleController>() != null || t.GetComponentInParent<ParticleSystem>() != null;

            var flat = new Dictionary<string, float>(); var odd = new HashSet<string>();
            var triangles = new List<int>(); var points = new List<Vector3>();
            foreach (MeshFilter f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (f.sharedMesh == null || Moves(f.transform)) continue;
                Bounds b = World(f.transform, f.sharedMesh.bounds);
                if (b.max.y < -.6f || b.min.y > 9f) continue;
                bool low = b.max.y < .34f;
                if (Mathf.Max(b.size.x, b.size.z) < 16f || (low && Mathf.Max(b.size.x, b.size.z) < 120f)) { if (b.max.y > .02f) Mark(b, .2f, f.name); continue; }
                if (low) { flat[f.name] = Mathf.Max(b.size.x, b.size.z); continue; }
                if (!f.sharedMesh.isReadable) { odd.Add($"{PathOf(f.transform)} {b.size:0}"); if (Mathf.Max(b.size.x, b.size.z) < 90f) Mark(b, .2f, f.name); continue; }
                f.sharedMesh.GetVertices(points);
                for (int i = 0; i < points.Count; i++) points[i] = f.transform.TransformPoint(points[i]);
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++)
                {
                    f.sharedMesh.GetTriangles(triangles, s);
                    for (int i = 0; i + 2 < triangles.Count; i += 3)
                    {
                        var tb = new Bounds(points[triangles[i]], Vector3.zero); tb.Encapsulate(points[triangles[i + 1]]); tb.Encapsulate(points[triangles[i + 2]]);
                        if (tb.max.y < .34f || tb.min.y > 9f) continue;
                        if (Mathf.Max(tb.size.x, tb.size.z) > 40f && tb.size.y < 3f) continue;       // a slope of the ground
                        Mark(tb, .2f, f.name);
                    }
                }
            }
            foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.isTrigger || Moves(c.transform)) continue;
                Bounds l = c is BoxCollider q ? new Bounds(q.center, q.size) : c is SphereCollider sp ? new Bounds(sp.center, Vector3.one * sp.radius * 2f) : c is CapsuleCollider cc ? new Bounds(cc.center, new Vector3(cc.radius * 2f, cc.height, cc.radius * 2f)) : default;
                if (l.size == Vector3.zero) continue;                                                 // mesh colliders lie under their meshes
                Bounds b = World(c.transform, l);
                if (b.max.y < .34f || b.min.y > 9f || Mathf.Max(b.size.x, b.size.z) > 150f) continue;
                Mark(b, .2f, c.name);
            }
            Note("large flat pieces, taken as ground: " + string.Join(", ", flat.OrderByDescending(k => k.Value).Take(60).Select(k => $"{k.Key} {k.Value:0}")));
            Note("large pieces that cannot be read: " + string.Join(", ", odd.Take(40)));

            // Whoever stands, walks or waits somewhere keeps the place
            var keep = new List<Vector3>();
            keep.AddRange(Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(h => h.transform.position));
            keep.AddRange(Object.FindObjectsByType<WorldAnchor>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(h => h.transform.position));
            keep.AddRange(Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(h => h.transform.position));
            keep.AddRange(ActivityDirectory.All.Select(a => a.Position));
            int before = keep.Count;
            void Points(object o, int depth, HashSet<object> seen)
            {
                if (o == null || depth > 4 || o is string || o is Object && depth > 0) return;
                if (o is Vector3 v) { if (v != Vector3.zero) keep.Add(v); return; }
                System.Type t = o.GetType();
                if (t.IsPrimitive || t.IsEnum || (!t.IsValueType && !seen.Add(o))) return;
                if (o is IEnumerable many) { int n = 0; if (o is IDictionary) return; foreach (object x in many) { if (++n > 400) break; Points(x, depth + 1, seen); } return; }
                if (depth > 0 && (t.Namespace == null || !t.Namespace.StartsWith("OurWorld")) && !t.Name.StartsWith("ValueTuple")) return;
                foreach (FieldInfo fi in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) if (!fi.FieldType.IsPointer) Points(fi.GetValue(o), depth + 1, seen);
            }
            var done = new HashSet<object>();
            foreach (MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m != null && m.GetType().Namespace == "OurWorld.World" && !(m is SoftCull) && !(m is KuzeyyakaStreetNetworkBuilder)) try { Points(m, 0, done); } catch { }
            foreach (System.Type t in typeof(IslandRoads).Assembly.GetTypes().Where(t => t.Namespace != null && t.Namespace.StartsWith("OurWorld") && !t.ContainsGenericParameters))
                foreach (FieldInfo fi in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    if (fi.FieldType == typeof(Vector3[]) || fi.FieldType == typeof(Vector3[][])) try { Points(fi.GetValue(null), 1, done); } catch { }
            foreach (Vector3 p in keep) if (p.y > -2f && p.y < 4f) Mark(new Bounds(p, Vector3.zero), 2.2f, "place");
            Note($"{before} people and places, {keep.Count - before} points of routes kept free");

            // Parks, the farm and the lake stay green
            (float x, float z, float r)[] parks = { (-186f, 195f, 58f), (-52f, -281f, 54f), (239f, -138f, 58f), (0f, 268f, 30f) };
            (float x0, float x1, float z0, float z1)[] fields = { (128f, 250f, -60f, 62f), (-262f, -134f, -78f, 78f) };

            var roads = new List<(Vector2 a, Vector2 b, float half, bool major, string name)>();
            foreach (var s in KuzeyyakaStreetNetworkBuilder.Instance.RoadSegments) roads.Add((new Vector2(s.x0, s.z0), new Vector2(s.x1, s.z1), s.width * .5f, s.isMajor, s.name));
            foreach (var list in new[] { IslandRoads.Fixed, IslandRoads.West }) foreach (var r in list) roads.Add((new Vector2(r.Ax, r.Az), new Vector2(r.Bx, r.Bz), r.Width * .5f, r.Tier == 2, r.Name ?? "fixed"));
            float ToRoad(Vector2 p, out float half)
            {
                float best = 999f; half = 0f;
                foreach (var r in roads)
                {
                    Vector2 d = r.b - r.a; float t = Mathf.Clamp01(Vector2.Dot(p - r.a, d) / Mathf.Max(.01f, d.sqrMagnitude));
                    float q = Vector2.Distance(p, r.a + d * t) - r.half;
                    if (q < best) { best = q; half = r.half; }
                }
                return best;
            }
            bool Taken(Vector2 p)
            {
                int x = Mathf.FloorToInt((p.x - FillX0) / FillCell), z = Mathf.FloorToInt((p.y - FillZ0) / FillCell);
                return x < 0 || z < 0 || x >= FillW || z >= FillH || solid[z * FillW + x];
            }
            bool Level(Vector2 p, out string on)
            {
                on = "";
                float y = -99f;
                foreach (RaycastHit h in Physics.RaycastAll(new Vector3(p.x, 5f, p.y), Vector3.down, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) if (h.point.y > y) { y = h.point.y; on = h.collider.name; }
                return y > -.12f && y < .3f && on.IndexOf("Water", System.StringComparison.OrdinalIgnoreCase) < 0 && on.IndexOf("Sea", System.StringComparison.OrdinalIgnoreCase) < 0;
            }
            void No(string reason) { why.TryGetValue(reason, out int n); why[reason] = n + 1; }

            var rng = new System.Random(34); var ground = new Dictionary<string, int>();
            var json = new StringBuilder("{\"buildings\":["); int count = 0; var tiles = new Dictionary<string, int>();
            foreach (var r in roads.OrderByDescending(r => r.major))
            {
                float len = Vector2.Distance(r.a, r.b); if (len < 14f) continue;
                Vector2 u = (r.b - r.a) / len, n = new Vector2(-u.y, u.x);
                for (int side = -1; side <= 1; side += 2)
                    for (float at = 6f; at < len - 6f;)
                    {
                        float w = 9.6f + (float)rng.NextDouble() * 3.6f, d = 8f + (float)rng.NextDouble() * 1.8f, back = 3.9f + (float)rng.NextDouble() * 2.2f;
                        Vector2 c = r.a + u * at + n * (side * (r.half + back + d * .5f)), front = n * -side;
                        string no = null;
                        if (c.x < -455f || !IslandDesertedOceanBuilder.IsInsideBuildArea(c.x, c.y) || MarinaCoveGround.Distance(c.x, c.y) < 14f) no = "coast";
                        foreach (var p in parks) if (Vector2.Distance(c, new Vector2(p.x, p.z)) < p.r) no = "park";
                        foreach (var p in fields) if (c.x > p.x0 && c.x < p.x1 && c.y > p.z0 && c.y < p.z1) no = "park";
                        for (float i = -w * .5f - .8f; no == null && i <= w * .5f + .8f; i += .45f)
                            for (float k = -d * .5f - 1f; no == null && k <= d * .5f + .8f; k += .45f)
                                if (Taken(c + u * i + front * k)) no = "taken";
                        for (float i = -w * .5f; no == null && i <= w * .5f + .01f; i += w * .25f)
                            for (float k = -d * .5f; no == null && k <= d * .5f + .01f; k += d * .25f)
                                if (ToRoad(c + u * i + front * k, out _) < 3.5f) no = "road";
                        for (float k = d * .5f; no == null && k < d * .5f + back - 2.2f; k += .45f)          // the way from the pavement to the door
                            for (float i = -1.6f; no == null && i <= 1.6f; i += .4f) if (Taken(c + u * i + front * k)) no = "door";
                        string on = "";
                        foreach (Vector2 q in new[] { Vector2.zero, new Vector2(1f, 1f), new Vector2(-1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f) }) if (no == null && !Level(c + u * (q.x * w * .5f) + front * (q.y * d * .5f), out on)) no = "ground " + on;
                        if (no != null) { No(no); at += 1.5f; continue; }

                        ground.TryGetValue(on, out int g); ground[on] = g + 1;
                        float far = Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.y));
                        int floors = far < 200f ? rng.Next(3, 6) : r.major ? rng.Next(3, 5) : rng.Next(2, 5);
                        bool shop = rng.NextDouble() < (r.major ? .5 : .16) && floors > 2;
                        float yaw = Mathf.Atan2(front.x, front.y) * Mathf.Rad2Deg;
                        json.Append(count++ > 0 ? ",\n" : "\n").Append(string.Format(CultureInfo.InvariantCulture, "{{\"x\":{0:0.0},\"z\":{1:0.0},\"yaw\":{2:0.0},\"w\":{3:0.0},\"d\":{4:0.0},\"h\":{5:0.00},\"floors\":{6},\"palette\":{7},\"hasShop\":{8},\"pitchedRoof\":{9}}}",
                            c.x, c.y, yaw, w, d, floors * 3.05f + .55f, floors, rng.Next(0, 6), shop ? "true" : "false", rng.NextDouble() < .8 ? "true" : "false"));
                        for (float i = -w * .5f - .6f; i <= w * .5f + .6f; i += .3f) for (float k = -d * .5f - .6f; k <= d * .5f + 1.2f; k += .3f) Mark(new Bounds(new Vector3((c + u * i + front * k).x, 0f, (c + u * i + front * k).y), Vector3.zero), 0f, "");
                        string tile = $"{Mathf.FloorToInt(c.x / 120f) * 120},{Mathf.FloorToInt(c.y / 120f) * 120}"; tiles.TryGetValue(tile, out int m0); tiles[tile] = m0 + 1;
                        at += w * .5f + 3.2f + (float)rng.NextDouble() * (rng.NextDouble() < .2 ? 12f : 3.5f) + 5f;
                    }
            }
            json.Append("\n]}");
            File.WriteAllText("Logs/MoreHouses.json", json.ToString());
            Note($"{count} houses; not possible: {string.Join(", ", why.OrderByDescending(k => k.Value).Take(12).Select(k => k.Key + " " + k.Value))}");
            Note("they stand on: " + string.Join(", ", ground.Select(k => k.Key + " " + k.Value)));
            Note("per 120 m: " + string.Join("  ", tiles.OrderBy(k => k.Key).Select(k => k.Key + ":" + k.Value)));

            // What was free and what was not, for a look at it
            var tex = new Texture2D(FillW, FillH, TextureFormat.RGB24, false); var px = new Color32[FillW * FillH];
            for (int i = 0; i < px.Length; i++) px[i] = solid[i] ? new Color32(60, 60, 60, 255) : new Color32(190, 215, 180, 255);
            tex.SetPixels32(px); File.WriteAllBytes("Logs/fill.png", tex.EncodeToPNG());
            Note("fill complete");
        }
    }
}
#endif
