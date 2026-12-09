#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode colliders: after the runtime world is built, lists solid colliders that no visible renderer covers
    /// ("invisible walls"), focusing on ones that stand on drivable ground (roads / asphalt / plazas).
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator ScanInvisibleColliders()
        {
            _context = "boot";
            yield return 14f;
            if (OurWorld.UI.MainMenuController.IsMenuActive) OurWorld.UI.MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 8f;
            _context = "collider-scan";

            Renderer[] renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer))
                .ToArray();
            // coarse 8 m spatial hash of renderer bounds
            var grid = new Dictionary<long, List<Renderer>>();
            long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            foreach (Renderer r in renderers)
            {
                Bounds b = r.bounds;
                if (b.size.x > 400f || b.size.z > 400f) continue; // terrain/huge ground handled separately
                for (int x = Mathf.FloorToInt(b.min.x / 8f); x <= Mathf.FloorToInt(b.max.x / 8f); x++)
                for (int z = Mathf.FloorToInt(b.min.z / 8f); z <= Mathf.FloorToInt(b.max.z / 8f); z++)
                {
                    long k = Key(x, z);
                    if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<Renderer>();
                    l.Add(r);
                }
            }

            Collider[] cols = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var found = new List<(Collider c, string ground)>();
            foreach (Collider c in cols)
            {
                if (c == null || !c.enabled || c.isTrigger || c is TerrainCollider || c is WheelCollider) continue;
                if (c.GetComponentInParent<SedanVehicleController>() != null || c.GetComponentInParent<PlayerFootController>() != null) continue;
                if (c.GetComponentInParent<CharacterController>() != null || c.GetComponentInParent<ProceduralHumanoid>() != null) continue;
                Bounds cb = c.bounds;
                if (cb.size.y < 0.25f) continue;                       // flat ground pieces
                if (cb.min.y > 2.5f) continue;                          // overhead, can't hit a car
                if (cb.size.x > 60f || cb.size.z > 60f) continue;       // big boundary walls / ground slabs

                bool covered = false;
                Bounds probe = cb; probe.Expand(0.15f);
                for (int x = Mathf.FloorToInt(cb.min.x / 8f); x <= Mathf.FloorToInt(cb.max.x / 8f) && !covered; x++)
                for (int z = Mathf.FloorToInt(cb.min.z / 8f); z <= Mathf.FloorToInt(cb.max.z / 8f) && !covered; z++)
                {
                    if (!grid.TryGetValue(Key(x, z), out var l)) continue;
                    foreach (Renderer r in l)
                    {
                        if (!r.bounds.Intersects(probe)) continue;
                        // a renderer that only covers a sliver of a big collider doesn't count
                        Bounds inter = Intersection(r.bounds, cb);
                        float cover = (inter.size.x * inter.size.z) / Mathf.Max(0.01f, cb.size.x * cb.size.z);
                        if (cover > 0.35f || r.transform.IsChildOf(c.transform) || c.transform.IsChildOf(r.transform)) { covered = true; break; }
                    }
                }
                if (covered) continue;

                // what is it standing on?
                string ground = "none";
                Vector3 from = new Vector3(cb.center.x, cb.max.y + 0.5f, cb.center.z);
                RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, cb.size.y + 3f, ~0, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit h in hits.OrderBy(h => h.distance))
                    if (h.collider != c) { ground = h.collider.name; break; }
                found.Add((c, ground));
            }

            bool IsDrivable(string g)
            {
                string n = g.ToLowerInvariant();
                return n.Contains("road") || n.Contains("asphalt") || n.Contains("street") || n.Contains("avenue") || n.Contains("lane") ||
                       n.Contains("yol") || n.Contains("cadde") || n.Contains("plaza") || n.Contains("parking") || n.Contains("ground") ||
                       n.Contains("intersection") || n.Contains("apron") || n == "none";
            }

            Note($"scanned colliders={cols.Length} renderers={renderers.Length} uncovered={found.Count}");
            foreach (var grp in found.Where(f => IsDrivable(f.ground)).GroupBy(f => HierPath(f.c.transform, 3)).OrderByDescending(g => g.Count()))
            {
                var f = grp.First();
                {
                    Renderer[] rs = f.c.GetComponentsInChildren<Renderer>(true);
                    LODGroup lod = f.c.GetComponentInParent<LODGroup>();
                    Note($"  detail '{f.c.name}' active={f.c.gameObject.activeInHierarchy} renderers={rs.Length} lod={(lod != null)} scale={f.c.transform.lossyScale:F2} :: " +
                         string.Join(" | ", rs.Take(4).Select(r => $"{r.name} en={r.enabled} vis={r.gameObject.activeInHierarchy} forceOff={r.forceRenderingOff} mesh={(r.GetComponent<MeshFilter>()?.sharedMesh != null ? r.GetComponent<MeshFilter>().sharedMesh.name : "NULL")} b={r.bounds.center:F1}/{r.bounds.size:F2}")));
                }
                Note($"INVISIBLE-ON-ROAD x{grp.Count()} '{grp.Key}' type={f.c.GetType().Name} size={f.c.bounds.size:F1} at {f.c.bounds.center:F1} ground='{f.ground}'" +
                     (grp.Count() > 1 ? " also: " + string.Join(" ", grp.Skip(1).Take(4).Select(g => g.c.bounds.center.ToString("F0"))) : ""));
            }
            foreach (var grp in found.Where(f => !IsDrivable(f.ground)).GroupBy(f => HierPath(f.c.transform, 3)).OrderByDescending(g => g.Count()).Take(40))
            {
                var f = grp.First();
                Note($"invisible-elsewhere x{grp.Count()} '{grp.Key}' size={f.c.bounds.size:F1} at {f.c.bounds.center:F1} ground='{f.ground}'");
            }
        }

        private static Bounds Intersection(Bounds a, Bounds b)
        {
            Vector3 min = Vector3.Max(a.min, b.min), max = Vector3.Min(a.max, b.max);
            Bounds r = new Bounds(); r.SetMinMax(min, Vector3.Max(min, max)); return r;
        }

        private static string HierPath(Transform t, int depth)
        {
            var parts = new List<string>();
            for (int i = 0; i < depth && t != null; i++, t = t.parent) parts.Insert(0, System.Text.RegularExpressions.Regex.Replace(t.name, @"[_ ]?\d+$", "#"));
            return string.Join("/", parts);
        }
    }
}
#endif
