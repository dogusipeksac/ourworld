#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OurWorld.World;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// "solid" mode: walks the whole island and measures every visible model against the colliders around it.
    /// A sample on the model surface below head height counts as open when nothing solid is near it (you walk through)
    /// and a floor sample as sinking when the collider lies more than 4 cm under it. Result: Logs/Solid_&lt;part&gt;.tsv, worst first.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private sealed class SolidRow { public int Count, Bad; public float Open, Sink; public Vector3 At, Size; public string Info; }
        private static readonly Dictionary<Mesh, (Vector3[] v, int[][] t)> SolidMeshes = new Dictionary<Mesh, (Vector3[], int[][])>();

        private static IEnumerator Play_solid()
        {
            yield return FishBoot();
            yield return 6f; // builders and the road sanitizer are done
            string[] args = System.Environment.GetCommandLineArgs();
            int part = System.Array.IndexOf(args, "-part") is int k && k >= 0 ? int.Parse(args[k + 1]) : -1;
            var stops = new List<Vector3>();
            for (int x = -960; x <= 560; x += 190)
                for (int z = -480; z <= 480; z += 190)
                    stops.Add(new Vector3(x, 1.5f, z));
            var rows = new Dictionary<string, SolidRow>();
            bool dump = System.Array.IndexOf(args, "-dump") >= 0;
            var ways = new List<string>(); var waysSeen = new HashSet<Object>();
            var dumped = new HashSet<string>();
            using var file = dump ? new BinaryWriter(File.Create("Logs/SolidDump_" + part + ".bin")) : null;
            var seen = new HashSet<EntityId>();
            int half = stops.Count / 2, from = part == 1 ? half : 0, to = part == 0 ? half : stops.Count;
            for (int i = from; i < to; i++)
            {
                Mode.FootController.TeleportTo(stops[i], Quaternion.identity);
                yield return .9f; // culled districts wake up
                UniversalColliderCoverage.Instance.SweepNow();
                yield return .05f;
                Physics.SyncTransforms();
                SolidWays(stops[i], waysSeen, ways);
                foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                    if (r.enabled && (r.bounds.ClosestPoint(stops[i]) - stops[i]).sqrMagnitude < 150f * 150f && seen.Add(r.GetEntityId())) { SolidMeasure(r, rows); if (dump) SolidDump(r, file, dumped); }
            }
            var list = rows.Where(p => p.Value.Bad > 0).OrderByDescending(p => p.Value.Bad * (p.Value.Open + p.Value.Sink)).ToList();
            File.WriteAllLines("Logs/Solid_" + part + ".tsv", list.Select(p => $"{p.Value.Bad}/{p.Value.Count}\topen={p.Value.Open:0.00}\tsink={p.Value.Sink:0.00}\t{p.Key}\t{p.Value.At:0.0}\t{p.Value.Size:0.0}\t{p.Value.Info}"));
            File.WriteAllLines("Logs/Ways_" + part + ".tsv", ways);
            Note($"ways: {waysSeen.Count(o => o is DoorInteractable)} doors, {ways.Count} doors, people or cars inside the added collision");
            Note($"solid: {seen.Count} models, {list.Count} kinds and {list.Sum(p => p.Value.Bad)} models open");
        }

        /// <summary>The other way round: did the added collision close a door, or does somebody or some car stand inside it?</summary>
        private static void SolidWays(Vector3 at, HashSet<Object> seen, List<string> bad)
        {
            var hits = new Collider[48];
            string Who(Collider c) => $"{c.name}<{c.transform.parent?.name} {c.bounds.center:0.0}{c.bounds.size:0.0}";
            foreach (DoorInteractable d in Object.FindObjectsByType<DoorInteractable>(FindObjectsInactive.Exclude))
            {
                if ((d.transform.position - at).sqrMagnitude > 150f * 150f || !seen.Add(d)) continue;
                Bounds b = new Bounds(d.transform.position, Vector3.zero); bool any = false;
                foreach (Renderer r in d.GetComponentsInChildren<Renderer>()) if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                Vector3 dir = b.size.x < b.size.z ? Vector3.right : Vector3.forward, foot = new Vector3(b.center.x, b.min.y, b.center.z);
                for (int i = -6; i <= 6; i++)
                {
                    Vector3 p = foot + dir * (i * .2f);
                    int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * .75f, p + Vector3.up * 1.5f, .22f, hits, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++) if (UniversalColliderCoverage.Added.Contains(hits[k])) { bad.Add($"DOOR\t{d.name}<{d.transform.parent?.name} {foot:0.0}\t{i * .2f:0.0}\t{Who(hits[k])}"); i = 99; break; }
                }
            }
            foreach (CharacterController c in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Exclude))
                if (c.enabled && (c.transform.position - at).sqrMagnitude < 150f * 150f && seen.Add(c)) Inside("BODY", c, c.bounds.center, new Vector3(.12f, c.bounds.extents.y * .5f, .12f));
            foreach (Player.ProceduralHumanoid h in Object.FindObjectsByType<Player.ProceduralHumanoid>(FindObjectsInactive.Exclude))
                if ((h.transform.position - at).sqrMagnitude < 150f * 150f && seen.Add(h)) Inside("NPC", h, h.transform.position + Vector3.up * 1.1f, new Vector3(.1f, .3f, .1f));
            foreach (Vehicle.SedanVehicleController v in Object.FindObjectsByType<Vehicle.SedanVehicleController>(FindObjectsInactive.Exclude))
                if ((v.transform.position - at).sqrMagnitude < 150f * 150f && seen.Add(v)) Inside("CAR", v, v.transform.position + v.transform.up * .9f, new Vector3(.75f, .25f, 1.8f));
            void Inside(string kind, Component who, Vector3 c, Vector3 half)
            {
                int n = Physics.OverlapBoxNonAlloc(c, half, hits, who.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++) if (UniversalColliderCoverage.Added.Contains(hits[k]) && !hits[k].transform.IsChildOf(who.transform)) { bad.Add($"{kind}\t{who.name}<{who.transform.parent?.name} {who.transform.position:0.0}\t\t{Who(hits[k])}"); break; }
            }
        }

        /// <summary>Writes imported meshes that cannot be read in the game, for scripts/blender/worldkit/mesh_boxes.py.</summary>
        private static void SolidDump(MeshRenderer r, BinaryWriter w, HashSet<string> done)
        {
            if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null || f.sharedMesh.isReadable || WorldKit.IsKit(r)) return;
            if (SceneryMesh.CollisionOf(f.sharedMesh) != null || !SolidMeshes.TryGetValue(f.sharedMesh, out var data) || !UniversalColliderCoverage.WantsBoxes(r)) return;
            if (!done.Add(WorldKit.MeshKey(f.sharedMesh))) return;
            Vector3 up = r.transform.InverseTransformDirection(Vector3.up), s = r.transform.lossyScale;
            int axis = Mathf.Abs(up.x) > .8f ? 0 : Mathf.Abs(up.z) > .8f ? 2 : 1;
            w.Write(WorldKit.MeshKey(f.sharedMesh)); w.Write(axis); w.Write(up[axis] < 0 ? -1 : 1);
            w.Write(Mathf.Abs(s.x)); w.Write(Mathf.Abs(s.y)); w.Write(Mathf.Abs(s.z));
            w.Write(data.v.Length); foreach (Vector3 v in data.v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
            w.Write(data.t.Sum(t => t.Length)); foreach (int[] t in data.t) foreach (int i in t) w.Write(i);
        }

        private static void SolidMeasure(MeshRenderer r, Dictionary<string, SolidRow> rows)
        {
            Bounds b = r.bounds;
            if (b.min.y > 2.2f || b.size.y < .05f || Mathf.Max(b.size.x, b.size.z, b.size.y) < .3f || r.gameObject.layer == 5) return;
            if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly || r.sharedMaterial == null) return;
            if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) return;
            if (r.GetComponentInParent<Animator>() || r.GetComponentInParent<CharacterController>() || r.GetComponentInParent<Player.ProceduralHumanoid>()) return;
            LODGroup lod = r.GetComponentInParent<LODGroup>();
            if (lod != null) { LOD[] l = lod.GetLODs(); for (int i = 1; i < l.Length; i++) if (System.Array.IndexOf(l[i].renderers, r) >= 0 && System.Array.IndexOf(l[0].renderers, r) < 0) return; }
            Mesh mesh = f.sharedMesh;
            if (!SolidMeshes.TryGetValue(mesh, out var data))
            {
                using (Mesh.MeshDataArray arr = MeshUtility.AcquireReadOnlyMeshData(mesh))
                {
                    var v = new NativeArray<Vector3>(arr[0].vertexCount, Allocator.Temp); arr[0].GetVertices(v);
                    var t = new int[arr[0].subMeshCount][];
                    for (int s = 0; s < t.Length; s++)
                    {
                        if (arr[0].GetSubMesh(s).topology != MeshTopology.Triangles) { t[s] = new int[0]; continue; }
                        var idx = new NativeArray<int>(arr[0].GetSubMesh(s).indexCount, Allocator.Temp); arr[0].GetIndices(idx, s); t[s] = idx.ToArray();
                    }
                    data = (v.ToArray(), t);
                }
                SolidMeshes[mesh] = data;
            }
            bool batch = r.isPartOfStaticBatch;
            Matrix4x4 m = r.localToWorldMatrix;
            int s0 = batch ? r.subMeshStartIndex : 0, s1 = batch ? Mathf.Min(s0 + r.sharedMaterials.Length, data.t.Length) : data.t.Length;
            int tris = 0; for (int s = s0; s < s1; s++) tris += data.t[s].Length / 3;
            if (tris == 0) return;
            string where = "";
            int wall = 0, open = 0, floor = 0, sink = 0, step = Mathf.Max(1, tris / 400); var rnd = new System.Random(7);
            for (int s = s0; s < s1; s++)
                for (int i = 0; i + 2 < data.t[s].Length; i += 3 * step)
                {
                    int[] t = data.t[s];
                    Vector3 p0 = m.MultiplyPoint3x4(data.v[t[i]]), p1 = m.MultiplyPoint3x4(data.v[t[i + 1]]), p2 = m.MultiplyPoint3x4(data.v[t[i + 2]]);
                    Vector3 n = Vector3.Cross(p1 - p0, p2 - p0); float area = n.magnitude * .5f; if (area < .0004f) continue; n.Normalize();
                    int pts = Mathf.Clamp((int)(area * 4f), 1, 12);
                    for (int q = 0; q < pts; q++)
                    {
                        float a = (float)rnd.NextDouble(), c = (float)rnd.NextDouble(); if (a + c > 1) { a = 1 - a; c = 1 - c; }
                        Vector3 p = p0 + (p1 - p0) * a + (p2 - p0) * c;
                        if (p.y < .05f || p.y > 1.9f) continue;
                        if (n.y > .8f && p.y < 1.3f)
                        {
                            // Window sills and plinth edges: no room for a body there.
                            if (Physics.CheckCapsule(p + Vector3.up * .6f, p + Vector3.up * 1.5f, .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                            floor++;
                            if (!Physics.Raycast(p + Vector3.up * .35f, Vector3.down, .39f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                                !Physics.CheckSphere(p + Vector3.up * .3f, .05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { sink++; if (where.Length < 160) where += $" S{p.x:0.0}/{p.y:0.00}/{p.z:0.0}"; }
                        }
                        else if (p.y > .3f)
                        {
                            wall++;
                            if (!Physics.CheckSphere(p, .17f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { open++; if (where.Length < 160) where += $" O{p.x:0.0}/{p.y:0.00}/{p.z:0.0}"; }
                        }
                    }
                }
            float fo = wall > 3 ? open / (float)wall : 0, fs = floor > 1 ? sink / (float)floor : 0;
            string key = Regex.Replace(r.name, "[0-9]+", "#") + " < " + Regex.Replace(r.transform.parent ? r.transform.parent.name : "-", "[0-9]+", "#") + " < " + r.transform.root.name;
            if (!rows.TryGetValue(key, out SolidRow row)) rows[key] = row = new SolidRow();
            row.Count++;
            if (fo < .25f && fs < .25f) return;
            row.Bad++;
            if (fo + fs < row.Open + row.Sink) return;
            row.Open = fo; row.Sink = fs; row.At = b.center; row.Size = b.size;
            row.Info = $"at{where} layer {r.gameObject.layer} last {(r.GetComponents<BoxCollider>().LastOrDefault() is BoxCollider lb ? lb.enabled + " " + lb.isTrigger + " " + lb.bounds.center.ToString("0.00") + lb.bounds.size.ToString("0.00") : "-")}|{mesh.name}|{r.sharedMaterial.name}|{r.sharedMaterial.shader.name}|read={mesh.isReadable}|batch={batch}|col={(r.GetComponent<Collider>() ? 1 : 0)}|tri={tris}|boxes={r.GetComponents<BoxCollider>().Length} mb={mesh.bounds.center:0.00}{mesh.bounds.size:0.00} b0={(r.TryGetComponent(out BoxCollider bc0) ? $"{bc0.center:0.00}{bc0.size:0.00} {bc0.enabled}" : "")}|near=" +
                string.Join(",", Physics.OverlapBox(b.center, b.extents * .8f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Where(c => c.transform != r.transform).Take(7).Select(c => $"{c.name}<{c.transform.parent?.name} {c.bounds.size:0.0}"));
        }
    }
}
#endif
