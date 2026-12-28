#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Finds things of different builders that stand inside each other in the running world. Works on the real triangles:
    /// merged scenery is taken apart into its planks and posts, so a post beside a bench is not mistaken for a post through it.
    /// </summary>
    public static class WorldClashScan
    {
        public struct Hit { public Bounds At; public int Count; public string What; public bool Meant; public override string ToString() => $"{At.center:0.0} size {At.size:0.00} n{Count}: {What}"; }

        /// <summary>Pairs that touch on purpose (a facade and its louvres, a pool and its steps). Both words must appear, one on each side.</summary>
        private static readonly (string, string)[] Together =
        {
            ("OW_TrashBag", "OW_TrashBag"), ("HamChunk_", "HamChunk_"), ("HamChunk_", "City_"), // heaps; street pieces cut at chunk borders
            ("AVM_E", "AVM_E"), ("Mall_BackWall", "AVM_E"), ("Mall_Fountain", "Mall_FountainJet"),
            ("Hamidiye_AcikYuzmeHavuzu", "Hamidiye_AcikYuzmeHavuzu"), ("Volleyball", "Volleyball"), ("Volleyball catch fence", "StadiumFloodlightTower"),
            ("SkyHouse_", "TacticalArena_Map"), ("SkyHouse_", "City_"), ("SkyHouse_", "HamChunk_"), // the skyline leans on the arena wall
            ("TacticalArena_Map", "TacticalArena_"), ("Prison_Tower", "Prison_Walls"), ("Zone_GalataBeyoglu/City_", "Zone_GalataBeyoglu/City_"),
            ("OwnCarBay", "OwnCarBay"), ("Service_LiftCarriage", "Service_LiftFrame"), ("Istanbul_Streetscape_Props", "OW_IstanbulLantern"), // lanterns hang on the posts
            ("SpinPivot", "Fountain"), ("Boardwalk_", "Pier_"), ("Boardwalk_", "Prop_Kiosk"), ("TreasureChest", "LakeShore"),
            ("ParkourPost", "Aydos_Castle_WalkRamp"), ("StuntRamp_13", "GT_AccessBoulevard_Curb"),
        };

        /// <summary>Shown now, or hidden only because it is far away; what a builder switched off for good does not count.</summary>
        private static bool Standing(Transform t)
        {
            if (t.gameObject.activeInHierarchy) return true;
            Transform top = null;
            for (; t != null; t = t.parent) if (!t.gameObject.activeSelf) { if (top != null) return false; top = t; }
            return top != null && top.GetComponent<SoftCull>() != null;
        }

        public static int Pieces { get; private set; }

        private static string PathOf(Transform t) => (t.parent != null ? (t.parent.parent != null ? t.parent.parent.name + "/" : "") + t.parent.name + "/" : "") + t.name;

        private static bool IsMeant(string what)
        {
            int cut = what.IndexOf(" x ", System.StringComparison.Ordinal); if (cut < 0) return false;
            string a = what.Substring(0, cut), b = what.Substring(cut);
            return Together.Any(p => a.Contains(p.Item1) && b.Contains(p.Item2) || a.Contains(p.Item2) && b.Contains(p.Item1));
        }

        private sealed class Piece { public Bounds Local, World; public Vector3[] Tri; }
        private sealed class Body { public MeshRenderer R; public Transform Owner; public Piece P; public Bounds W; }

        /// <summary>Connected shells of a mesh: a merged scenery mesh is taken apart into its planks, posts and boxes.</summary>
        private static List<Piece> Shells(Mesh mesh)
        {
            var outp = new List<Piece>();
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            Mesh.MeshData d = data[0];
            if (d.vertexCount == 0 || d.vertexCount > 400000) return outp;
            using var verts = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
            d.GetVertices(verts);
            int[] root = new int[d.vertexCount]; var weld = new Dictionary<Vector3Int, int>(d.vertexCount);
            int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
            for (int i = 0; i < root.Length; i++)
            {
                Vector3Int k = Vector3Int.RoundToInt(verts[i] * 1000f);
                if (weld.TryGetValue(k, out int o)) root[i] = o; else { weld[k] = i; root[i] = i; }
            }
            var idx = new List<int>();
            for (int s = 0; s < d.subMeshCount; s++)
            {
                UnityEngine.Rendering.SubMeshDescriptor sm = d.GetSubMesh(s);
                if (sm.topology != MeshTopology.Triangles || sm.indexCount == 0) continue;
                using var part = new Unity.Collections.NativeArray<int>(sm.indexCount, Unity.Collections.Allocator.Temp);
                d.GetIndices(part, s); idx.AddRange(part);
            }
            for (int i = 0; i < idx.Count; i += 3) { int a = Find(idx[i]), b = Find(idx[i + 1]), c = Find(idx[i + 2]); root[b] = a; root[Find(c)] = a; }
            var sets = new Dictionary<int, List<Vector3>>();
            for (int i = 0; i < idx.Count; i++) { int r = Find(idx[i]); if (!sets.TryGetValue(r, out var l)) sets[r] = l = new List<Vector3>(); l.Add(verts[idx[i]]); }
            foreach (var l in sets.Values)
            {
                Bounds b = new Bounds(l[0], Vector3.zero); foreach (Vector3 v in l) b.Encapsulate(v);
                outp.Add(new Piece { Local = b, Tri = l.ToArray() });
            }
            return outp;
        }

        private static bool TriInBox(Vector3 a, Vector3 b, Vector3 c, Vector3 h)
        {
            if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > h.x || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < -h.x || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > h.y || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < -h.y || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > h.z || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < -h.z) return false;
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Mathf.Abs(Vector3.Dot(n, a)) > h.x * Mathf.Abs(n.x) + h.y * Mathf.Abs(n.y) + h.z * Mathf.Abs(n.z)) return false;
            foreach (Vector3 e in new[] { b - a, c - b, a - c })
                foreach (Vector3 u in new[] { Vector3.right, Vector3.up, Vector3.forward })
                {
                    Vector3 x = Vector3.Cross(u, e); float p = Vector3.Dot(x, a), q = Vector3.Dot(x, b), r = Vector3.Dot(x, c), s = h.x * Mathf.Abs(x.x) + h.y * Mathf.Abs(x.y) + h.z * Mathf.Abs(x.z);
                    if (Mathf.Min(p, Mathf.Min(q, r)) > s || Mathf.Max(p, Mathf.Max(q, r)) < -s) return false;
                }
            return true;
        }

        private static bool Cuts(Body a, Body b)
        {
            Matrix4x4 m = b.R.transform.worldToLocalMatrix * a.R.transform.localToWorldMatrix; Vector3 s = b.R.transform.lossyScale, h = b.P.Local.extents;
            h = new Vector3(Mathf.Max(h.x - .04f / Mathf.Abs(s.x), h.x * .3f), Mathf.Max(h.y - .04f / Mathf.Abs(s.y), h.y * .3f), Mathf.Max(h.z - .04f / Mathf.Abs(s.z), h.z * .3f));
            for (int i = 0; i < a.P.Tri.Length; i += 3)
                if (TriInBox(m.MultiplyPoint3x4(a.P.Tri[i]) - b.P.Local.center, m.MultiplyPoint3x4(a.P.Tri[i + 1]) - b.P.Local.center, m.MultiplyPoint3x4(a.P.Tri[i + 2]) - b.P.Local.center, h)) return true;
            return false;
        }

        public static IEnumerator Run(List<Hit> found, string dumpTo = null)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var all = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Where(r => r.enabled && Standing(r.transform) && r.GetComponent<TextMesh>() == null).ToList();
            var total = new Dictionary<Transform, Bounds>();
            foreach (MeshRenderer r in all)
                for (Transform t = r.transform; t != null; t = t.parent) { if (total.TryGetValue(t, out Bounds b)) { b.Encapsulate(r.bounds); total[t] = b; } else total[t] = r.bounds; }
            bool Small(Transform t) => total[t].size.x < 15f && total[t].size.z < 15f;
            var shells = new Dictionary<Mesh, List<Piece>>(); var bodies = new List<Body>();
            foreach (MeshRenderer r in all)
            {
                Mesh m = r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                if (m == null || r.bounds.size.y < .1f || !UniversalColliderCoverage.WantsBoxes(r)) continue;
                if (r.name.StartsWith("BlenderTraffic") || r.name.StartsWith("BlenderWheel") || r.name.StartsWith("NightFloodCone") || r.GetComponentInParent<OurWorld.Player.ProceduralHumanoid>(true) != null || r.GetComponentInParent<OurWorld.Vehicle.SedanVehicleController>(true) != null || r.GetComponentInParent<OurWorld.Vehicle.VehicleRig>(true) != null) continue;
                string n = r.name; if (n.Contains("LOD1") || n.Contains("LOD2") || n.Contains("LOD3") || n.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("terrain", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                Transform own = r.transform;
                if (Small(own)) { while (own.parent != null && Small(own.parent)) own = own.parent; } else if (own.parent != null) own = own.parent;
                if (!shells.TryGetValue(m, out var ps)) { ps = Shells(m); shells[m] = ps; if (clock.ElapsedMilliseconds > 300) { yield return null; clock.Restart(); } }
                foreach (Piece p in ps)
                {
                    Matrix4x4 l = r.transform.localToWorldMatrix; Vector3 c = l.MultiplyPoint3x4(p.Local.center), e = p.Local.extents;
                    Vector3 w = new Vector3(Mathf.Abs(l.m00) * e.x + Mathf.Abs(l.m01) * e.y + Mathf.Abs(l.m02) * e.z, Mathf.Abs(l.m10) * e.x + Mathf.Abs(l.m11) * e.y + Mathf.Abs(l.m12) * e.z, Mathf.Abs(l.m20) * e.x + Mathf.Abs(l.m21) * e.y + Mathf.Abs(l.m22) * e.z);
                    Bounds b = new Bounds(c, w * 2f);
                    if (Mathf.Max(b.size.x, b.size.z) < .2f && b.size.y < .3f) continue;               // bolts and handles
                    if (b.size.y < .3f && b.size.x > 2.5f && b.size.z > 2.5f) continue;                 // slabs people walk on
                    if (b.max.y < .3f && b.min.y < .05f || b.min.y > 3f || b.size.x > 60f || b.size.z > 60f) continue; // kerbs; roofs; terrain
                    bodies.Add(new Body { R = r, Owner = own, P = p, W = b });
                }
            }
            Pieces = bodies.Count;
            string Off(MeshRenderer r) => r.gameObject.activeInHierarchy ? "" : "~"; // hidden now: far away, or waiting for its moment
            if (dumpTo != null) System.IO.File.WriteAllLines(dumpTo, bodies.Select(b => System.FormattableString.Invariant($"{Off(b.R)}{PathOf(b.R.transform).Replace(',', ' ')},{b.Owner.GetInstanceID()},{b.W.min.x:0.00},{b.W.min.y:0.00},{b.W.min.z:0.00},{b.W.max.x:0.00},{b.W.max.y:0.00},{b.W.max.z:0.00}")));
            var grid = new Dictionary<(int, int), List<Body>>();
            foreach (Body b in bodies)
                for (int x = Mathf.FloorToInt(b.W.min.x / 5f); x <= Mathf.FloorToInt(b.W.max.x / 5f); x++)
                    for (int z = Mathf.FloorToInt(b.W.min.z / 5f); z <= Mathf.FloorToInt(b.W.max.z / 5f); z++)
                    { if (!grid.TryGetValue((x, z), out var l)) grid[(x, z)] = l = new List<Body>(); l.Add(b); }
            var hits = new Dictionary<(Transform, Transform), (int n, Bounds at, string what)>(); var done = new HashSet<(Transform, Transform, int, int)>();
            foreach (var cell in grid)
            {
                var l = cell.Value;
                for (int i = 0; i < l.Count; i++)
                    for (int j = i + 1; j < l.Count; j++)
                    {
                        Body a = l[i], b = l[j];
                        if (a.Owner == b.Owner || a.Owner.IsChildOf(b.Owner) || b.Owner.IsChildOf(a.Owner)) continue;
                        Vector3 lo = Vector3.Max(a.W.min, b.W.min), hi = Vector3.Min(a.W.max, b.W.max), s = hi - lo;
                        if (Mathf.Min(s.x, Mathf.Min(s.y, s.z)) < .05f || Mathf.FloorToInt(lo.x / 5f) != cell.Key.Item1 || Mathf.FloorToInt(lo.z / 5f) != cell.Key.Item2) continue;
                        var key = a.Owner.GetInstanceID() < b.Owner.GetInstanceID() ? (a.Owner, b.Owner) : (b.Owner, a.Owner);
                        if (hits.TryGetValue(key, out var h) && h.n > 5) continue;
                        if (!Cuts(a, b) || !Cuts(b, a)) continue;
                        Bounds o = new Bounds(); o.SetMinMax(lo, hi);
                        if (h.n > 0) o.Encapsulate(h.at);
                        hits[key] = (h.n + 1, o, h.what ?? $"{Off(a.R)}{PathOf(a.R.transform)} {a.W.size:0.0} x {Off(b.R)}{PathOf(b.R.transform)} {b.W.size:0.0}");
                    }
                if (clock.ElapsedMilliseconds > 300) { yield return null; clock.Restart(); }
            }
            foreach (var h in hits.Values.OrderBy(h => h.what)) found.Add(new Hit { At = h.at, Count = h.n, What = h.what, Meant = IsMeant(h.what) });
        }
    }
}
#endif
