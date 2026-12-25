#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// "rooms": pushes the player's capsule through every inner doorway and up every house stair, lists what stands in the steps.
    /// "clash": compares the real surfaces of all props in the world and lists the ones standing in each other.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static string PathOf(Transform t) => (t.parent != null ? (t.parent.parent != null ? t.parent.parent.name + "/" : "") + t.parent.name + "/" : "") + t.name;

        private static IEnumerator Play_rooms()
        {
            yield return FishBoot();
            yield return 8f;
            Object.FindAnyObjectByType<DayNightCycle>().SetTimeOfDay(13f);
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            var lintels = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.EndsWith("_Lintel")).ToList();
            Note($"{lintels.Count} inner doorways"); int bad = 0;
            if (System.Environment.GetEnvironmentVariable("ROOMS_STAIRS") == "1") lintels.Clear();
            foreach (Transform l in lintels)
            {
                Vector3 size = l.lossyScale; bool alongZ = size.z > size.x;
                Vector3 through = l.parent.TransformDirection(alongZ ? Vector3.right : Vector3.forward);
                Vector3 floor = l.position; floor.y -= size.y * .5f + 2.1f;
                Mode.FootController.TeleportTo(floor - through * 1.1f, Quaternion.LookRotation(through));
                yield return 1.2f;
                if (Physics.Raycast(l.position + Vector3.down * (size.y * .5f + .3f), Vector3.down, out RaycastHit g, 4f, ~0, QueryTriggerInteraction.Ignore)) floor.y = g.point.y;
                foreach (float way in new[] { 1f, -1f })
                {
                    Vector3 d = through * way;
                    Mode.FootController.enabled = false; cc.enabled = false; cc.transform.position = floor - d * .55f + Vector3.up * .05f; cc.enabled = true;
                    Vector3 a = cc.transform.position;
                    for (int i = 0; i < 26; i++) cc.Move(d * .05f + Vector3.down * .02f);
                    float went = Vector3.Dot(cc.transform.position - a, d);
                    Mode.FootController.enabled = true;
                    if (went > .9f) continue;
                    Vector3 p = cc.transform.position + d * .25f;
                    string by = string.Join(", ", Physics.OverlapCapsule(p + Vector3.up * .5f, p + Vector3.up * 1.4f, cc.radius + .08f, ~0, QueryTriggerInteraction.Ignore).Where(c => c != cc).Select(c => PathOf(c.transform) + c.bounds.size.ToString("0.0")));
                    Note($"BUG: {PathOf(l)} at {floor:0.0} way {d:0}: only {went:0.00} m, by {by}");
                    if (bad++ < 12) FishShot($"Room_door{bad}", floor - d * 1.8f + Vector3.up * 1.9f, floor + Vector3.up * .8f);
                }
            }
            _context = "stairs";
            if (System.Environment.GetEnvironmentVariable("ABUSE_ONLY") == "decor")
                foreach (HomeDecorUpgradeId id in System.Enum.GetValues(typeof(HomeDecorUpgradeId))) { SaveManager.Instance.AddMoney(20000); Note($"decor {id}: {HomeDecorManager.Instance.TryBuyUpgrade(id, out string said)} {said}"); }
            yield return 1f;
            Transform home = GameObject.Find("Selman_No48_HeroHouse").transform;
            foreach (Transform t in home.Cast<Transform>().Concat(HomeDecorManager.Instance.transform.Cast<Transform>())) if (t.GetComponentInChildren<MeshFilter>() is MeshFilter mf && mf.sharedMesh != null) { Bounds b = RoomPlan.Local(home, mf.transform, mf.sharedMesh.bounds); if (b.size.x < 6f && b.min.y < 2f) Note($"home piece {t.name} {b.min:0.0} .. {b.max:0.0}"); }
            for (int k = 0; k < 4; k++) { Vector3 eye = home.TransformPoint(new Vector3(k % 2 == 0 ? -3.6f : 4f, 2.4f, k < 2 ? .2f : -5.8f)); FishShot("Room_home" + k, eye, home.TransformPoint(new Vector3(.2f, .8f, -2.8f))); }
            foreach (Transform f2 in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name == "SecondFloor_Walkable"))
            {
                Transform house = f2.parent, ramp = f2.Find("StairWalkRampCollider");
                Vector3 up = f2.Find("Step_12").position - f2.Find("Step_0").position, flat = new Vector3(up.x, 0f, up.z).normalized;
                Vector3 bottom = f2.Find("Step_0").position - flat * .55f; bottom.y = f2.Find("Step_0").position.y;
                Mode.FootController.TeleportTo(bottom, Quaternion.LookRotation(flat));
                yield return 1.5f;
                var steps = f2.Cast<Transform>().Where(t => t.name.StartsWith("Step_")).Select(t => t.GetComponent<MeshRenderer>().bounds).ToList();
                var inside = house.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.transform.IsChildOf(f2) && r.bounds.size.x < 5f && r.bounds.size.z < 5f && r.bounds.size.y > .1f && steps.Any(s => { Bounds b = r.bounds; b.Expand(-.08f); return b.Intersects(s); })).Select(r => PathOf(r.transform)).Distinct().Take(12).ToList();
                Note($"{(inside.Count > 0 ? "BUG" : "ok")}: stairs of {house.name} at {bottom:0.0} pass through: {string.Join(", ", inside)}");
                Mode.FootController.enabled = false;
                for (int i = 0; i < 150; i++) cc.Move(flat * .05f + Vector3.down * .05f);
                Note($"{(cc.transform.position.y - bottom.y > 2.6f ? "ok" : "BUG")}: climbed {cc.transform.position.y - bottom.y:0.0} m in {house.name}, at {cc.transform.position:0.0} near {string.Join(", ", Physics.OverlapCapsule(cc.transform.position + Vector3.up * .5f + flat * .2f, cc.transform.position + Vector3.up * 1.5f + flat * .2f, cc.radius + .08f, ~0, QueryTriggerInteraction.Ignore).Where(c => c != cc).Select(c => PathOf(c.transform) + c.bounds.size.ToString("0.0")))}");
                Mode.FootController.enabled = true;
                Vector3 side = Vector3.Cross(Vector3.up, flat); Vector3 mid = ramp.position; Vector3 look = side * (Physics.Raycast(mid, side, 2.5f, ~0, QueryTriggerInteraction.Ignore) ? -1f : 1f);
                FishShot("Room_stairs_" + house.name, mid + look.normalized * 3.2f + Vector3.up * .3f - flat * 1.2f, mid - Vector3.up * .3f);
            }
            Note("rooms complete");
        }

        /// <summary>Every prompt in the world must be reachable: somewhere around it one can stand without a wall in between.</summary>
        private static IEnumerator Play_prompts()
        {
            yield return FishBoot();
            yield return 12f;
            var wall = typeof(PlayerModeController).GetMethod("IsBehindWall", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var free = new HashSet<string> { "Door", "PlayerVehicle", "TownVehicle", "PaintableHouse", "Tennis", "SportsArena", "FarmPlot", "FarmAnimal", "FarmMarket", "FarmBoard", "FarmMachine", "FarmOrderBoard", "HouseLoot", "StreetGig", "FishingPier", "CarWashStation", "HomeDecorBoard", "HomeMangal" };
            int n = 0, bad = 0;
            foreach (InteractableTrigger t in Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).OrderBy(t => t.InteractableId))
            {
                if (!t.isActiveAndEnabled || t.GetComponentInParent<ProceduralHumanoid>() != null) continue;
                n++;
                Vector3 p = t.transform.position; bool seen = false, stood = false; string by = "";
                for (int k = 0; k < 80 && !seen; k++)
                {
                    float a = k * Mathf.PI / 8f, r = new[] { .9f, 1.5f, 2.2f, 3.2f, 4.6f }[k / 16];
                    if (r > t.InteractionRadius) break;
                    Vector3 at = p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    if (!Physics.Raycast(at + Vector3.up * .9f, Vector3.down, out RaycastHit g, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    at = g.point;
                    if ((at - p).sqrMagnitude > t.InteractionRadius * t.InteractionRadius || Physics.CheckCapsule(at + Vector3.up * .45f, at + Vector3.up * 1.45f, .32f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    stood = true;
                    Vector3 from = at + Vector3.up * 1.15f, to = p + Vector3.up * (t.Kind == InteractableKind.ShopItem ? .12f : .85f);
                    seen = free.Contains(t.Kind.ToString()) || !(bool)wall.Invoke(Mode, new object[] { from, to, at.y, t.transform });
                    if (!seen && by == "" && Physics.Linecast(from, to, out RaycastHit h, ~0, QueryTriggerInteraction.Ignore)) by = PathOf(h.transform);
                }
                if (seen) continue;
                bad++;
                Note($"BUG: prompt {t.InteractableId} ({t.Kind}, {PathOf(t.transform)}) at {p:0.0} r {t.InteractionRadius:0.0}: {(stood ? "behind " + by : "nowhere to stand")}");
                if (n % 40 == 0) yield return 0f;
            }
            Note($"prompts complete, {n} checked, {bad} out of reach");
        }

        /// <summary>"onroad": street furniture that stands on the asphalt cars drive on.</summary>
        private static IEnumerator Play_onroad()
        {
            yield return FishBoot();
            yield return 20f;
            var found = new List<WorldClashScan.Hit>();
            IEnumerator scan = WorldClashScan.Run(found, "Logs/ClashPieces.csv");
            while (scan.MoveNext()) yield return 0f;
            // Only asphalt that is really drawn counts: half-metre squares under every road triangle.
            var asphalt = new HashSet<long>(); var mats = new HashSet<string>();
            long Cell(float x, float z) => ((long)Mathf.FloorToInt(x * 2f) << 32) ^ (uint)Mathf.FloorToInt(z * 2f);
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Mesh m = r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                if (m == null || !r.enabled || r.GetComponentInParent<OurWorld.Vehicle.SedanVehicleController>() != null) continue;
                Material[] ms = r.sharedMaterials;
                for (int sub = 0; sub < Mathf.Min(m.subMeshCount, ms.Length); sub++)
                {
                    string mn = ms[sub] != null ? ms[sub].name + "|" + r.name : "";
                    if (mn.IndexOf("asphalt", System.StringComparison.OrdinalIgnoreCase) < 0 && mn.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (mats.Count < 80) mats.Add(mn);
                    using var data = MeshUtility.AcquireReadOnlyMeshData(m);
                    var v = new Unity.Collections.NativeArray<Vector3>(m.vertexCount, Unity.Collections.Allocator.Temp); data[0].GetVertices(v);
                    var ix = new Unity.Collections.NativeArray<int>((int)m.GetIndexCount(sub), Unity.Collections.Allocator.Temp); data[0].GetIndices(ix, sub);
                    for (int i = 0; i + 2 < ix.Length; i += 3)
                    {
                        Vector3 a = r.transform.TransformPoint(v[ix[i]]), b = r.transform.TransformPoint(v[ix[i + 1]]), c = r.transform.TransformPoint(v[ix[i + 2]]);
                        float area = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                        if (Mathf.Abs(area) < .02f || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > 1f) continue;
                        for (float x = Mathf.Floor(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) * 2f) * .5f + .25f; x < Mathf.Max(a.x, Mathf.Max(b.x, c.x)); x += .5f)
                            for (float z = Mathf.Floor(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) * 2f) * .5f + .25f; z < Mathf.Max(a.z, Mathf.Max(b.z, c.z)); z += .5f)
                            {
                                float w0 = ((b.x - x) * (c.z - z) - (b.z - z) * (c.x - x)) / area, w1 = ((c.x - x) * (a.z - z) - (c.z - z) * (a.x - x)) / area;
                                if (w0 >= 0f && w1 >= 0f && w0 + w1 <= 1f) asphalt.Add(Cell(x, z));
                            }
                    }
                    v.Dispose(); ix.Dispose();
                }
            }
            Note($"asphalt {asphalt.Count / 4} m2 from {string.Join(", ", mats)}");
            WriteTopGround("Logs/Ground.bin");
            var groups = new Dictionary<string, (Bounds b, string name, int n, float deep)>();
            foreach (string line in System.IO.File.ReadLines("Logs/ClashPieces.csv"))
            {
                string[] c = line.Split(',');
                float F(int i) => float.Parse(c[i], System.Globalization.CultureInfo.InvariantCulture);
                Vector3 lo = new Vector3(F(2), F(3), F(4)), hi = new Vector3(F(5), F(6), F(7)), mid = (lo + hi) * .5f;
                if (lo.y > .6f || hi.y < .4f || hi.x - lo.x > 14f || hi.z - lo.z > 14f) continue;
                mid.y = 0f;
                if (!NpcSmartNavigation.IsOnVehicleRoadway(mid, out _, out float push, -.7f) || !asphalt.Contains(Cell(mid.x, mid.z))) continue;
                Bounds b = new Bounds(); b.SetMinMax(lo, hi);
                if (groups.TryGetValue(c[1], out var g)) { g.b.Encapsulate(b); groups[c[1]] = (g.b, g.name, g.n + 1, Mathf.Max(g.deep, push)); }
                else groups[c[1]] = (b, c[0], 1, push);
            }
            foreach (var g in groups.Values.OrderBy(g => g.name)) Note($"onroad {g.b.center:0.0} size {g.b.size:0.0} n{g.n} in {g.deep - 1.55f:0.0}: {g.name}");
            Note($"onroad complete, {groups.Count} things");
        }

        private const int GroundW = 3200, GroundH = 2400;

        /// <summary>One byte per half metre from (-1000, -600): what one sees on the ground from above, 1 = asphalt, 2 = anything else.</summary>
        private static void WriteTopGround(string path)
        {
            var top = new float[GroundW * GroundH]; var kind = new byte[GroundW * GroundH];
            for (int i = 0; i < top.Length; i++) top[i] = -9f;
            var v = new List<Vector3>(); var ix = new List<int>();
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                Mesh m = r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                if (m == null || !r.enabled || r.bounds.min.y > .6f || r.bounds.size.x * r.bounds.size.z < 3f) continue;
                Material[] ms = r.sharedMaterials;
                using var data = MeshUtility.AcquireReadOnlyMeshData(m);
                var va = new Unity.Collections.NativeArray<Vector3>(m.vertexCount, Unity.Collections.Allocator.Temp); data[0].GetVertices(va);
                Matrix4x4 w = r.localToWorldMatrix;
                for (int sub = 0; sub < Mathf.Min(m.subMeshCount, ms.Length); sub++)
                {
                    if (m.GetTopology(sub) != MeshTopology.Triangles || ms[sub] == null || ms[sub].renderQueue > 2600) continue;
                    byte k = (byte)(ms[sub].name.IndexOf("Asphalt", System.StringComparison.Ordinal) >= 0 && !ms[sub].name.EndsWith("_Theme_Asphalt") ? 1 : 2);
                    var ia = new Unity.Collections.NativeArray<int>((int)m.GetIndexCount(sub), Unity.Collections.Allocator.Temp); data[0].GetIndices(ia, sub);
                    for (int i = 0; i + 2 < ia.Length; i += 3)
                    {
                        Vector3 a = w.MultiplyPoint3x4(va[ia[i]]), b = w.MultiplyPoint3x4(va[ia[i + 1]]), c = w.MultiplyPoint3x4(va[ia[i + 2]]);
                        if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > .6f || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) < -.6f) continue;
                        float area = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
                        if (area > -.05f) continue; // facing down or upright
                        int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, Mathf.Min(b.x, c.x)) + 1000f) * 2f)), x1 = Mathf.Min(GroundW - 1, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + 1000f) * 2f));
                        int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.z, Mathf.Min(b.z, c.z)) + 600f) * 2f)), z1 = Mathf.Min(GroundH - 1, Mathf.FloorToInt((Mathf.Max(a.z, Mathf.Max(b.z, c.z)) + 600f) * 2f));
                        for (int gx = x0; gx <= x1; gx++)
                            for (int gz = z0; gz <= z1; gz++)
                            {
                                float x = gx * .5f - 999.75f, z = gz * .5f - 599.75f;
                                float w0 = ((b.x - x) * (c.z - z) - (b.z - z) * (c.x - x)) / area, w1 = ((c.x - x) * (a.z - z) - (c.z - z) * (a.x - x)) / area, w2 = 1f - w0 - w1;
                                if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                                float y = w0 * a.y + w1 * b.y + w2 * c.y; int at = gz * GroundW + gx;
                                if (y > top[at]) { top[at] = y; kind[at] = k; }
                            }
                    }
                    ia.Dispose();
                }
                va.Dispose();
            }
            System.IO.File.WriteAllBytes(path, kind);
        }

        /// <summary>Pictures of the spots where things used to stand in each other.</summary>
        private static IEnumerator Play_spots()
        {
            yield return FishBoot();
            yield return 8f;
            Object.FindAnyObjectByType<DayNightCycle>().SetTimeOfDay(11f);
            (string n, Vector3 look, Vector3 eye)[] views =
            {
                ("b_havadis3", new Vector3(8f, 3f, 199.7f), new Vector3(22f, 24f, 214f)),
                ("b_havadis3s", new Vector3(-12f, 2f, 199.7f), new Vector3(-2f, 14f, 182f)),
                ("b_villa", new Vector3(204f, 2f, -80f), new Vector3(192f, 14f, -68f)),
                ("b_borek", new Vector3(-821f, 2f, 86f), new Vector3(-803f, 16f, 72f)),
                ("b_firin", new Vector3(-543f, 2f, 266f), new Vector3(-526f, 18f, 250f)),
                ("b_uskudar", new Vector3(-543f, 2f, -154f), new Vector3(-526f, 18f, -168f)),
                ("b_boga", new Vector3(-530f, 2f, 236f), new Vector3(-512f, 20f, 254f)),
                ("b_bufe", new Vector3(-131f, 2f, 70f), new Vector3(-148f, 14f, 58f)),
                ("b_cicek", new Vector3(164f, 2f, 160f), new Vector3(150f, 14f, 146f)),
                ("b_eyyubi", new Vector3(-163f, 2f, -152f), new Vector3(-146f, 16f, -164f)),
                ("b_tabela", new Vector3(-118f, 2f, -199f), new Vector3(-106f, 12f, -186f)),
                ("t_tribun_tenis", new Vector3(-31.7f, .8f, -42.2f), new Vector3(-36.5f, 3.4f, -37.6f)),
                ("t_tribun_basket", new Vector3(32.6f, .8f, -45f), new Vector3(37.5f, 3.4f, -40.2f)),
                ("t_tribun_futbol", new Vector3(-3f, .8f, -46.5f), new Vector3(-9f, 3.6f, -40.5f)),
                ("t_tribun_futbol_arka", new Vector3(-3f, .8f, -46.5f), new Vector3(3f, 4f, -52f)),
                ("t_tribun_voleybol", new Vector3(52.5f, .8f, -39.6f), new Vector3(57f, 3.4f, -35f)),
                ("t_tribun", new Vector3(-24.5f, .6f, -22.4f), new Vector3(-29.5f, 3.2f, -24.8f)),
            };
            foreach (var v in views)
            {
                Mode.FootController.TeleportTo(Ground(v.eye), Quaternion.LookRotation(Vector3.ProjectOnPlane(v.look - v.eye, Vector3.up)));
                yield return 3.5f;
                FishShot("Spot_" + v.n + ".png", v.eye, v.look);
                yield return 0.3f;
            }
            foreach (var g in Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(t => t.transform.parent != null && t.transform.parent.name.StartsWith("SignText_")).GroupBy(t => t.text))
                Note($"sign '{g.Key}' x{g.Count()} at {g.First().transform.position:0}");
            foreach (var g in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).GroupBy(t => t.text))
                Note($"mesh sign '{g.Key.Replace("\n", "/")}' x{g.Count()} at {g.First().transform.position:0}");
            Note("spots complete");
        }

        private static IEnumerator Play_clash()
        {
            yield return FishBoot();
            yield return 12f;
            var found = new List<WorldClashScan.Hit>();
            IEnumerator scan = WorldClashScan.Run(found, "Logs/ClashPieces.csv");
            while (scan.MoveNext()) yield return 0f;
            foreach (var h in found.Where(h => !h.Meant)) Note("clash " + h);
            Note($"clash complete, {WorldClashScan.Pieces} pieces, {found.Count(h => h.Meant)} meant, {found.Count(h => !h.Meant)} to look at");
        }
    }
}
#endif
