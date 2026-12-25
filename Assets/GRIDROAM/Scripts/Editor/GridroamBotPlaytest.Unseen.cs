#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// "unseen" mode: floods the whole map with the player's capsule, half a metre at a time, and wherever something solid stops it
    /// looks for a visible triangle at that very spot. What stops you without being seen goes to Logs/Unseen_&lt;part&gt;.tsv, worst first.
    /// LOW rows are obstacles a walker steps over but a car hits. -part 0/1 takes half of the map, -at "x,z;x,z" only these places.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private const float UCell = .5f, UVox = .25f, UFloor = -6f;
        private static float UHalf = 52f;
        private sealed class Unseen { public int Hits, Blind; public Collider C; public List<Vector3> At = new List<Vector3>(); public string Info; }

        private static IEnumerator Play_unseen()
        {
            yield return FishBoot();
            yield return 6f;
            int part = int.Parse(Arg("-part", "-1"));
            var stops = new List<Vector3>();
            string at = Arg("-at", "");
            if (at.Length > 0) foreach (string p in at.Split(';')) { string[] q = p.Split(','); stops.Add(new Vector3(float.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture), 1.5f, float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture))); }
            else
            {
                // only where something stands: boxes of 100 m that hold solid colliders
                var used = new Dictionary<Vector2Int, int>();
                foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (!c.isTrigger) { Vector3 p = c is BoxCollider b ? c.transform.TransformPoint(b.center) : c.transform.position; if (Mathf.Abs(p.x) > 1600 || Mathf.Abs(p.z) > 1600) continue; var k = new Vector2Int(Mathf.RoundToInt(p.x / 100f), Mathf.RoundToInt(p.z / 100f)); used.TryGetValue(k, out int n); used[k] = n + 1; }
                stops = used.Where(p => p.Value > 6).OrderBy(p => p.Key.x).ThenBy(p => p.Key.y).Select(p => new Vector3(p.Key.x * 100f, 1.5f, p.Key.y * 100f)).ToList();
                if (part >= 0) stops = stops.Where((_, i) => i % 2 == part).ToList();
            }
            var rows = new Dictionary<Collider, Unseen>(); var low = new Dictionary<Collider, Unseen>();
            int walked = 0;
            foreach (Vector3 s in stops)
            {
                Mode.FootController.TeleportTo(s, Quaternion.identity);
                yield return .8f; // culled districts wake up
                UniversalColliderCoverage.Instance.SweepNow();
                yield return .05f;
                Physics.SyncTransforms();
                walked += UnseenFlood(s, rows, low);
                if (at.Length > 0) UnseenPicture(s, rows, low);
            }
            if (at.Length == 0)
            {
                // Small things are only drawn near the player: go to every suspicious place and look again.
                var spots = new List<Vector3>();
                foreach (Unseen u in rows.Values.Concat(low.Values).Where(v => v != null && v.C != null && v.Blind >= 2))
                    foreach (Vector3 p in u.At) if (!spots.Any(q => (q - p).sqrMagnitude < 100f)) spots.Add(p);
                rows.Clear(); low.Clear(); UHalf = 14f;
                foreach (Vector3 p in spots)
                {
                    Mode.FootController.TeleportTo(p + Vector3.up * .3f, Quaternion.identity);
                    yield return .7f;
                    UniversalColliderCoverage.Instance.SweepNow();
                    yield return .05f;
                    Physics.SyncTransforms();
                    UnseenFlood(p, rows, low);
                }
                Note($"unseen: looked again at {spots.Count} places");
                UHalf = 52f;
            }
            string Row(string kind, Unseen u) => $"{kind}\t{u.Blind}/{u.Hits}\t{u.Info}\t{string.Join(" ", u.At.Where((_, i) => i % Mathf.Max(1, u.At.Count / 5) == 0).Take(6).Select(p => p.ToString("0.0")))}";
            var bad = rows.Values.Where(u => u != null && u.Blind >= 2).OrderByDescending(u => u.Blind).Select(u => Row("WALK", u))
                .Concat(low.Values.Where(u => u != null && u.Blind >= 2 && !(rows.TryGetValue(u.C, out Unseen r) && r != null && r.Blind >= 2)).OrderByDescending(u => u.Blind).Select(u => Row("LOW", u))).ToList();
            File.WriteAllLines("Logs/Unseen_" + part + ".tsv", bad);
            Note($"unseen: {stops.Count} places, {walked} spots walked, {rows.Count} things touched, {bad.Count(b => b.StartsWith("WALK"))} stop you unseen, {bad.Count(b => b.StartsWith("LOW"))} low ones");
        }

        /// <summary>One picture of each asked place, red balls where something stopped the walker without being seen.</summary>
        private static void UnseenPicture(Vector3 s, Dictionary<Collider, Unseen> rows, Dictionary<Collider, Unseen> low)
        {
            Unseen u = rows.Values.Concat(low.Values).Where(v => v != null && v.C != null && v.Blind >= 2 && v.C.bounds.SqrDistance(s) < 9f).OrderBy(v => (v.C.bounds.center - s).sqrMagnitude).FirstOrDefault();
            if (u == null) 
            {
                Note($"look {s:0}: nothing unseen here any more");
                Vector3 spot = s; if (Physics.Raycast(s + Vector3.up * 3.2f, Vector3.down, out RaycastHit floor, 12f, ~0, QueryTriggerInteraction.Ignore)) spot = floor.point;
                Vector3 from = spot + new Vector3(4.6f, 3f, 5.4f);
                for (int i = 0; i < 8; i++) { Vector3 e = spot + Quaternion.Euler(0, i * 45, 0) * new Vector3(4.6f, 3f, 5.4f); if (!Physics.Linecast(e, spot + Vector3.up * 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { from = e; break; } }
                FishShot($"Unseen_{s.x:0}_{s.z:0}", from, spot + Vector3.up);
                Note($"near {spot:0.0} from {from:0.0}: " + string.Join(" | ", Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r => r.bounds.SqrDistance(spot + Vector3.up) < 9f && r.bounds.size.magnitude < 60f).Take(14).Select(r => $"{r.name} {(r.enabled ? "on" : "off")}{(r.forceRenderingOff ? " forced off" : "")}{(r.gameObject.activeInHierarchy ? "" : " inactive")} {r.bounds.center:0.0}{r.bounds.size:0.0}")));
                return;
            }
            var balls = new List<GameObject>();
            foreach (Vector3 p in u.At.Take(150)) { GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.position = p; g.transform.localScale = Vector3.one * .14f; g.GetComponent<Renderer>().material.color = Color.red; balls.Add(g); }
            Vector3 mid = u.At.Aggregate(Vector3.zero, (x, y) => x + y) / u.At.Count, c = u.C.bounds.center; Vector3 near = u.At.OrderBy(p => (p - mid).sqrMagnitude).First();
            float far = Mathf.Clamp(u.C.bounds.extents.magnitude * 1.5f, 3f, 14f); Vector3 dir = near - c; dir.y = 0; dir = dir.sqrMagnitude < .01f ? Vector3.forward : dir.normalized; dir = Quaternion.Euler(0, 35, 0) * dir;
            Vector3 eye = near + dir * far + Vector3.up * far * .45f;
            for (int i = 0; i < 8; i++) { Vector3 e = near + Quaternion.Euler(0, i * 45, 0) * dir * far + Vector3.up * far * .45f; if (!Physics.Linecast(e, near + Vector3.up * .3f + (e - near).normalized * .4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { eye = e; break; } }
            FishShot($"Unseen_{s.x:0}_{s.z:0}", eye, near);
            foreach (GameObject g in balls) Object.DestroyImmediate(g);
            Note($"look {s:0}: {u.Blind}/{u.Hits} {u.Info.Replace('\t', ' ')} parts " + string.Join(" , ", u.C.GetComponentsInChildren<Renderer>(true).Take(5).Select(r => $"{r.name} {r.GetType().Name} {(r.enabled ? "on" : "off")}{(r.forceRenderingOff ? " forced off" : "")} {r.bounds.center:0.0}{r.bounds.size:0.0} {r.GetComponent<MeshFilter>()?.sharedMesh?.name} {r.sharedMaterial?.name}")) + " drawn near: " + string.Join(" | ", Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.enabled && r.bounds.SqrDistance(near) < .6f && r.bounds.size.magnitude < 60f).Take(9).Select(r => $"{r.name}<{r.transform.parent?.name} {r.bounds.center:0.0}{r.bounds.size:0.0} {r.sharedMaterial?.name}/{r.sharedMaterial?.renderQueue}")));
        }

        private static string UnseenPath(Transform t) { string s = t.name; for (int i = 0; i < 4 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; } return s; }

        private static int UnseenFlood(Vector3 stop, Dictionary<Collider, Unseen> rows, Dictionary<Collider, Unseen> low)
        {
            // 1. columns of everything that can be seen: one bit for each 25 cm of height
            int vn = Mathf.CeilToInt((UHalf + 2f) * 2f / UVox); float vx = stop.x - UHalf - 2f, vz = stop.z - UHalf - 2f;
            var seen = new ulong[vn * vn * 2]; // 32 m of height
            void Mark(Vector3 p)
            {
                int x = (int)((p.x - vx) / UVox), z = (int)((p.z - vz) / UVox), y = (int)((p.y - UFloor) / UVox);
                if (p.x < vx || p.z < vz || p.y < UFloor || x >= vn || z >= vn || y > 127) return;
                seen[(z * vn + x) * 2 + (y >> 6)] |= 1ul << (y & 63);
            }
            var area = new Bounds(new Vector3(stop.x, 10f, stop.z), new Vector3(UHalf * 2 + 4, 32f, UHalf * 2 + 4));
            var farLevels = new HashSet<Renderer>(); // pictures of the same thing for a viewer further away
            foreach (LODGroup g in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude))
            {
                LOD[] l = g.GetLODs();
                for (int i = 1; i < l.Length; i++) foreach (Renderer r in l[i].renderers) if (r != null && System.Array.IndexOf(l[0].renderers, r) < 0) farLevels.Add(r);
            }
            var rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Renderer r in rends)
            {
                if (!r.enabled || r.forceRenderingOff || farLevels.Contains(r) || !r.bounds.Intersects(area) || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly || r.gameObject.layer == 5) continue;
                Material mat = r.sharedMaterial;
                if (mat == null || mat.renderQueue >= 3000 && mat.HasProperty("_BaseColor") && mat.GetColor("_BaseColor").a < .06f) continue;
                if (r is SkinnedMeshRenderer) { Bounds b = r.bounds; for (float x = b.min.x; x <= b.max.x; x += .2f) for (float z = b.min.z; z <= b.max.z; z += .2f) for (float y = b.min.y; y <= b.max.y; y += .2f) Mark(new Vector3(x, y, z)); continue; }
                if (!(r is MeshRenderer mr) || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) continue;
                var data = UnseenMesh(f.sharedMesh);
                bool batch = r.isPartOfStaticBatch; Matrix4x4 m = batch ? Matrix4x4.identity : r.localToWorldMatrix;
                int s0 = batch ? mr.subMeshStartIndex : 0, s1 = batch ? Mathf.Min(s0 + r.sharedMaterials.Length, data.t.Length) : data.t.Length;
                for (int s = s0; s < s1; s++)
                {
                    int[] t = data.t[s];
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(data.v[t[i]]), b = m.MultiplyPoint3x4(data.v[t[i + 1]]), c = m.MultiplyPoint3x4(data.v[t[i + 2]]);
                        if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > vx + vn * UVox || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < vx || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > vz + vn * UVox || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < vz || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 26f) continue;
                        Vector3 u = b - a, w = c - a, n = Vector3.Cross(u, w); float mag = n.magnitude;
                        if (mag > 8f && Mathf.Abs(n.y) > mag * .97f) continue; // floors
                        int nu = Mathf.Clamp(Mathf.CeilToInt(u.magnitude / .2f), 1, 900), nw = Mathf.Clamp(Mathf.CeilToInt(w.magnitude / .2f), 1, 900);
                        for (int j = 0; j <= nu; j++) for (int k = 0; k <= nw; k++) { float p = j / (float)nu, q = k / (float)nw; if (p + q > 1.0001f) break; Mark(a + u * p + w * q); }
                    }
                }
            }
            bool Visible(Vector3 p, float from, float to, float reach)
            {
                int lo = Mathf.Clamp((int)((from - UFloor) / UVox), 0, 127), hi = Mathf.Clamp((int)((to - UFloor) / UVox), 0, 127); ulong m0 = 0, m1 = 0; for (int y = lo; y <= hi; y++) if (y < 64) m0 |= 1ul << y; else m1 |= 1ul << (y - 64);
                int cx = (int)((p.x - vx) / UVox), cz = (int)((p.z - vz) / UVox), k = Mathf.CeilToInt(reach / UVox);
                for (int z = cz - k; z <= cz + k; z++) for (int x = cx - k; x <= cx + k; x++) if (x >= 0 && z >= 0 && x < vn && z < vn && ((seen[(z * vn + x) * 2] & m0) | (seen[(z * vn + x) * 2 + 1] & m1)) != 0) return true;
                return false;
            }

            // 2. flood the ground with the player's capsule
            int gn = Mathf.CeilToInt(UHalf * 2 / UCell); float gx = stop.x - UHalf, gz = stop.z - UHalf;
            const int Mask = Physics.DefaultRaycastLayers;
            var done = new HashSet<(int, int, int)>(); var queue = new Queue<(int x, int z, float y)>();
            Vector3 World(int x, int z, float y) => new Vector3(gx + (x + .5f) * UCell, y, gz + (z + .5f) * UCell);
            bool Free(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * .75f, p + Vector3.up * 1.42f, .28f, Mask, QueryTriggerInteraction.Ignore);
            for (int x = 0; x < gn; x += 4) for (int z = 0; z < gn; z += 4)
            {
                if (!Physics.Raycast(World(x, z, 60f), Vector3.down, out RaycastHit g, 62f, Mask, QueryTriggerInteraction.Ignore) || g.point.y > 1.3f || g.point.y < -.6f || !Free(g.point)) continue;
                if (done.Add((x, z, Mathf.RoundToInt(g.point.y / 1.5f)))) queue.Enqueue((x, z, g.point.y));
            }
            foreach (InteriorZone zone in Object.FindObjectsByType<InteriorZone>(FindObjectsInactive.Exclude))
            {
                Vector3 p = zone.transform.position; int x = (int)((p.x - gx) / UCell), z = (int)((p.z - gz) / UCell); if (p.x < gx || p.z < gz || x >= gn || z >= gn) continue;
                if (Physics.Raycast(World(x, z, p.y), Vector3.down, out RaycastHit g, 4f, Mask, QueryTriggerInteraction.Ignore) && Free(g.point) && done.Add((x, z, Mathf.RoundToInt(g.point.y / 1.5f)))) queue.Enqueue((x, z, g.point.y));
            }
            var hits = new RaycastHit[24]; int count = 0;
            var dirs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
            while (queue.Count > 0 && count < 400000)
            {
                var (x, z, y) = queue.Dequeue(); count++;
                Vector3 p = World(x, z, y);
                foreach (var (dx, dz) in dirs)
                {
                    int X = x + dx, Z = z + dz; if (X < 0 || Z < 0 || X >= gn || Z >= gn) continue;
                    Vector3 d = new Vector3(dx, 0, dz);
                    int n = Physics.CapsuleCastNonAlloc(p + Vector3.up * .75f, p + Vector3.up * 1.42f, .28f, d, hits, UCell, Mask, QueryTriggerInteraction.Ignore);
                    Record(rows, n, d, p, .35f, 1.95f, .3f);
                    n = Physics.SphereCastNonAlloc(p + Vector3.up * .34f, .14f, d, hits, UCell, Mask, QueryTriggerInteraction.Ignore);
                    Record(low, n, d, p, .02f, .6f, .3f);
                    if (!Physics.Raycast(World(X, Z, y + .75f), Vector3.down, out RaycastHit g, 2.2f, Mask, QueryTriggerInteraction.Ignore)) continue;
                    if (!Free(g.point)) continue;
                    if (done.Add((X, Z, Mathf.RoundToInt(g.point.y / 1.5f)))) queue.Enqueue((X, Z, g.point.y));
                }
            }
            return count;

            void Record(Dictionary<Collider, Unseen> into, int n, Vector3 d, Vector3 feet, float from, float to, float reach)
            {
                for (int i = 0; i < n; i++)
                {
                    RaycastHit h = hits[i]; Collider c = h.collider;
                    if (h.distance <= 0f || Mathf.Abs(h.normal.y) > .6f) continue; // started inside, or a slope
                    if (!into.TryGetValue(c, out Unseen u))
                    {
                        if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic || c is CharacterController || c.GetComponentInParent<CharacterController>() || c.GetComponentInParent<ProceduralHumanoid>() || c.GetComponentInParent<SedanVehicleController>()) u = null;
                        else u = new Unseen { C = c, Info = $"{UnseenPath(c.transform)}\t{c.GetType().Name}\tcentre {c.bounds.center:0.0}\tsize {c.bounds.size:0.0}\t" + (UniversalColliderCoverage.Added.Contains(c) ? "added" : "own") + (c.TryGetComponent(out Renderer r) ? $" renderer {(r.enabled ? "on" : "off")}" : "") };
                        into[c] = u;
                    }
                    if (u == null) continue;
                    u.Hits++;
                    if (Visible(h.point, feet.y + from, feet.y + to, reach)) continue;
                    u.Blind++; u.At.Add(h.point);
                }
            }
        }

        private static readonly Dictionary<Mesh, (Vector3[] v, int[][] t)> UnseenMeshes = new Dictionary<Mesh, (Vector3[], int[][])>();
        private static (Vector3[] v, int[][] t) UnseenMesh(Mesh mesh)
        {
            if (UnseenMeshes.TryGetValue(mesh, out var data)) return data;
            using (Mesh.MeshDataArray arr = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                using var v = new NativeArray<Vector3>(arr[0].vertexCount, Allocator.Temp); arr[0].GetVertices(v);
                var t = new int[arr[0].subMeshCount][];
                for (int s = 0; s < t.Length; s++)
                {
                    if (arr[0].GetSubMesh(s).topology != MeshTopology.Triangles) { t[s] = new int[0]; continue; }
                    using var idx = new NativeArray<int>(arr[0].GetSubMesh(s).indexCount, Allocator.Temp); arr[0].GetIndices(idx, s); t[s] = idx.ToArray();
                }
                data = (v.ToArray(), t);
            }
            return UnseenMeshes[mesh] = data;
        }
    }
}
#endif
