#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode floors: every house with stairs inside. Is there really a room at the top, as big as the house, that one can walk about in?</summary>
        private static IEnumerator Play_floors()
        {
            yield return FishBoot();
            yield return 6f;
            _context = "upper floors";
            DayNightCycle.Instance?.SetTimeOfDay(13f);
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            foreach (string n in new[] { "Selman_No48_HeroHouse", "Selman_No48_Backdrop_YellowApt", "Selman_No48_Backdrop_ModernApt", "Selman_No52_House", "Selman_No66_House", "Selman_No81_PowderBlueApt", "Selman_WhiteVilla", "Selman_No46S_House", "Selman_PeachCornerApt", "Selman_EnterableHome_No62", "Zubeyde_SouthHouse_3" })
            {
                GameObject h = GameObject.Find(n);
                if (h == null) { Note(n + ": not in the world"); continue; }
                Bounds b = default; foreach (Renderer r in h.GetComponentsInChildren<Renderer>()) { if (b.size == Vector3.zero) b = r.bounds; else b.Encapsulate(r.bounds); }
                Note($"{n} at {h.transform.position:0.0} scale {h.transform.lossyScale:0.00} bounds {b.min:0.0}..{b.max:0.0} parts: {string.Join(", ", h.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => t.name).Where(x => !x.StartsWith("Wall_")).Take(30))}");
            }
            foreach (Transform f2 in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(t => t.name == "SecondFloor_Walkable" && t.Find("Step_12") != null))
                Note($"flight {f2.parent.name}: {f2.Find("Step_0").localPosition:0.000} -> {f2.Find("Step_12").localPosition:0.000}");
            foreach (string n in new[] { "Selman_No48_HeroHouse", "Selman_No48_Backdrop_YellowApt", "Selman_No48_Backdrop_ModernApt", "Selman_GursuCorner_EastApt", "Selman_CicekciCorner_WestApt", "Kadife_No32_YellowApt" })
            {
                GameObject h = GameObject.Find(n); if (h == null) { Note("no " + n); continue; }
                foreach (Transform t in h.transform)
                {
                    Bounds b = default; bool any = false;
                    foreach (MeshFilter f in t.GetComponentsInChildren<MeshFilter>()) { if (f.sharedMesh == null) continue; Bounds q = RoomPlan.Local(h.transform, f.transform, f.sharedMesh.bounds); if (any) b.Encapsulate(q); else { b = q; any = true; } }
                    if (any) Note($"  {n} / {t.name}: x {b.min.x:0.00}..{b.max.x:0.00} y {b.min.y:0.00}..{b.max.y:0.00} z {b.min.z:0.00}..{b.max.z:0.00}");
                }
            }
            if (System.Environment.GetEnvironmentVariable("FLOORS_LIST") == "1") yield break;
            // bottom step, top step and the root they belong to, whoever built them
            var flights = new List<(Transform house, Vector3 low, Vector3 high)>();
            foreach (Transform f2 in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(t => t.name == "SecondFloor_Walkable"))
                flights.Add((f2.parent, f2.Find("Step_0").position, f2.Find("Step_12").position));
            foreach (var g in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Where(c => c.name == "Stair tread").GroupBy(c => c.transform.parent))
            {
                var by = g.OrderBy(c => c.bounds.max.y).ToList();
                flights.Add((g.Key, by[0].bounds.center + Vector3.up * by[0].bounds.extents.y, by[by.Count - 1].bounds.center + Vector3.up * by[by.Count - 1].bounds.extents.y));
            }
            Note($"{flights.Count} houses with stairs");
            foreach (var f in flights)
            {
                string tag = f.house.name.Replace(' ', '_');
                Vector3 up = f.high - f.low, flat = new Vector3(up.x, 0f, up.z).normalized, side = Vector3.Cross(Vector3.up, flat);
                Vector3 bottom = f.low - flat * .75f;
                Mode.FootController.TeleportTo(bottom, Quaternion.LookRotation(flat));
                yield return 1.5f;
                FishShot($"Floor_{tag}_0game");
                FishShot($"Floor_{tag}_1foot", bottom - flat * .3f + Vector3.up * 1.6f, f.high + Vector3.up * .4f);
                Mode.FootController.enabled = false;
                for (int i = 0; i < 160 && Vector3.Dot(cc.transform.position - f.high, flat) < .7f; i++) cc.Move(flat * .05f + Vector3.down * .05f);
                Vector3 top = cc.transform.position;
                Expect(top.y - bottom.y > 2.4f, $"{f.house.name}: climbed {top.y - bottom.y:0.0} m to {top:0.0}");
                // Floor under foot, room round about, ceiling overhead.
                int floor = 0, all = 0; float reach = 0f; var over = new Dictionary<string, int>();
                for (int a = 0; a < 16; a++)
                {
                    Vector3 d = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
                    float far = Physics.Raycast(top + Vector3.up * 1.5f, d, out RaycastHit w, 15f, ~0, QueryTriggerInteraction.Ignore) ? w.distance : 15f; reach = Mathf.Max(reach, far);
                    for (float s = .4f; s < far; s += .4f) { all++; if (Physics.Raycast(top + d * s + Vector3.up * .5f, Vector3.down, .8f, ~0, QueryTriggerInteraction.Ignore)) floor++; }
                }
                Note($"{f.house.name}: floor under {floor}/{all} points, farthest wall {reach:0.0} m, ceiling {(Physics.Raycast(top + Vector3.up * 1.5f, Vector3.up, out RaycastHit cH, 8f, ~0, QueryTriggerInteraction.Ignore) ? cH.collider.name + " " + (cH.distance + 1.5f).ToString("0.0") : "none")}");
                Mode.FootController.enabled = true;
                yield return 1.2f;
                FishShot($"Floor_{tag}_2top");
                for (int k = 0; k < 4; k++) { Vector3 e = top + Vector3.up * 1.6f; FishShot($"Floor_{tag}_3look{k}", e, e + Quaternion.Euler(12f, k * 90f, 0f) * (k == 0 ? flat : flat)); }
                // what else of the house is drawn in that storey
                foreach (MeshRenderer r in f.house.root.GetComponentsInChildren<MeshRenderer>())
                    if (r.enabled && r.bounds.SqrDistance(top + Vector3.up * 1.2f) < 9f && r.bounds.max.y > top.y + .3f && !r.name.StartsWith("F2_") && !r.name.StartsWith("Stair")) { string k = PathOf(r.transform); over.TryGetValue(k, out int c); over[k] = c + 1; }
                Note("  drawn up there: " + string.Join(", ", over.Keys.Take(25)));
                Vector3 door = f.house.position + f.house.forward * 14f + Vector3.up * 4.5f; FishShot($"Floor_{tag}_4out", door, f.house.position + Vector3.up * 3f);
            }
            Note("floors complete");
        }
    }
}
#endif
