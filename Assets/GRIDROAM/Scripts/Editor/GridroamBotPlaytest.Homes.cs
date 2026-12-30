#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode homes, -botPart doors|cars|reach, -botHalf 0|1: city doors opened as a player does it, rooms walked through, goods bought; traffic of the outer roads.</summary>
        private static IEnumerator Play_homes()
        {
            yield return FishBoot();
            yield return EnsureOnFoot();
            Mode.OnStatusMessage += m => { if (!string.IsNullOrEmpty(m)) _statusLog.Add(m.Replace('\n', ' ')); };
            DayNightCycle.Instance?.SetTimeOfDay(13f);
            string part = Arg("-botPart", "doors"); int half = int.Parse(Arg("-botHalf", "0"));
            if (part == "doors") yield return HomeDoors(half);
            if (part == "cars") yield return OuterCars(half);
            if (part == "reach") yield return DoorsReach(half);
            if (part == "load") yield return HomesLoad();
            Note("homes complete");
        }

        private static bool StandAt(int door, out Vector3 feet, out Quaternion face)
        {
            var d = CityHomes.DoorAt(door);
            face = Quaternion.Euler(0f, d.yaw + 180f, 0f);
            feet = d.at;
            foreach (float r in new[] { .9f, 1.3f, .6f })
            {
                Vector3 p = d.at + Quaternion.Euler(0f, d.yaw, 0f) * Vector3.forward * r;
                if (Physics.Raycast(p + Vector3.up * .9f, Vector3.down, out RaycastHit ground, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) p.y = ground.point.y + .02f;
                if (Physics.CheckCapsule(p + Vector3.up * .45f, p + Vector3.up * 1.5f, .28f, Physics.DefaultRaycastLayers & ~(1 << Mode.FootController.gameObject.layer), QueryTriggerInteraction.Ignore)) continue;
                feet = p; return true;
            }
            return false;
        }

        private static IEnumerator HomeDoors(int half)
        {
            Note($"{CityHomes.DoorCount} doors: " + string.Join(", ", Enumerable.Range(0, CityHomes.DoorCount).GroupBy(i => CityHomes.DoorAt(i).trade ?? "HOME").Select(g => $"{g.Key} {g.Count()}")));
            string only = Arg("-botTrades", "");
            var pick = new List<int>(); var kinds = new HashSet<string>(); var tiles = new HashSet<string>();
            for (int k = 0; k < CityHomes.DoorCount; k++)
            {
                int i = (int)(((long)k * 7919 + half * 131) % CityHomes.DoorCount);
                var d = CityHomes.DoorAt(i);
                string tile = $"{Mathf.FloorToInt(d.at.x / 260f)},{Mathf.FloorToInt(d.at.z / 260f)}";
                bool newKind = kinds.Add(d.trade ?? "HOME"), newTile = tiles.Add(tile);
                if ((only != "" ? newKind && only.Split(',').Contains(d.trade ?? "HOME") : half == 0 ? newTile : newKind) && pick.Count < 9) pick.Add(i);
            }
            // -botDoors 1054,20: these doors; -botDoors every:15: one in fifteen
            string doors = Arg("-botDoors", "");
            if (doors.StartsWith("every:")) { int step = int.Parse(doors.Substring(6)); pick.Clear(); for (int i = half; i < CityHomes.DoorCount; i += step) pick.Add(i); }
            else if (doors != "") pick = doors.Split(',').Select(int.Parse).ToList();
            int shot = 0;
            foreach (int i in pick)
            {
                var d = CityHomes.DoorAt(i);
                _context = $"door {i} {d.trade ?? "HOME"} at {d.at:0}";
                PlacePlayer(d.at + Quaternion.Euler(0f, d.yaw, 0f) * Vector3.forward * 1.2f);
                yield return 1.2f;
                if (!StandAt(i, out Vector3 feet, out Quaternion face)) { Note($"BUG: {_context}: no room to stand before it"); continue; }
                Mode.FootController.TeleportTo(feet, face);
                yield return .6f;
                InteractableTrigger t = Mode.NearestInteractable;
                if (t == null || t.InteractableId != "city_door") { Note($"BUG: {_context}: prompt is {(t != null ? t.InteractableId : "none")}"); continue; }
                string prompt = t.GetLocalizedPrompt();
                if (shot < 8) FishShot($"Home{half}_{i}_out", feet + Quaternion.Euler(0f, d.yaw, 0f) * new Vector3(1.5f, 2f, 6f), d.at + Vector3.up * 1.6f, 960, 540);
                Hub.TriggerTouchInteract();
                yield return 1.1f;
                if (!CityHomes.Instance.IsInside) { Note($"BUG: {_context}: door does not open"); continue; }
                Transform foot = Mode.FootController.transform;
                Vector3 at = foot.position;
                Transform rooms = GameObject.Find("CityHome_Rooms").transform;
                if (shot++ < 14)
                {
                    FishShot($"Home{half}_{i}_{d.trade ?? "HOME"}_play", null, null, 960, 540);
                    FishShot($"Home{half}_{i}_{d.trade ?? "HOME"}_in", rooms.TransformPoint(rooms.InverseTransformPoint(at) + new Vector3(.2f, 1.75f, .55f)), rooms.TransformPoint(rooms.InverseTransformPoint(at) + new Vector3(0f, .8f, -4f)), 960, 540);
                    Vector3 back = rooms.InverseTransformPoint(at) + new Vector3(0f, 1.75f, -2.4f);
                    FishShot($"Home{half}_{i}_{d.trade ?? "HOME"}_back", rooms.TransformPoint(back), rooms.TransformPoint(back + new Vector3(0f, -.3f, 3f)), 960, 540);
                }
                // Walks about: in which directions is there room?
                float most = 0f;
                for (int k = 0; k < 4; k++)
                {
                    Vector3 from = foot.position; _ = from;
                    Camera cam = Camera.main;
                    Hub.SetTouchMove(WorldDirToMoveInput(Quaternion.Euler(0f, d.yaw + 180f + k * 90f, 0f) * Vector3.forward, cam));
                    yield return .8f;
                    Hub.SetTouchMove(Vector2.zero);
                    most = Mathf.Max(most, (foot.position - from).magnitude);
                    yield return .1f;
                }
                Vector3 local = rooms.InverseTransformPoint(foot.position);
                string under = "";
                if (Mathf.Abs(local.y - .16f) >= .15f)
                {
                    // The player is on the same layer as the furniture: leave out the player's own colliders, not the layer
                    under = " [touching: " + string.Join(", ", Physics.OverlapCapsule(foot.position + Vector3.up * .25f, foot.position + Vector3.up * 1.4f, .42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        .Where(c => !c.transform.IsChildOf(foot)).Select(c => { Bounds q = c.bounds; Vector3 m = rooms.InverseTransformPoint(q.center); return $"{PathOf(c.transform)} at {m:0.00} size {q.size:0.00}"; })) + $"] seated={Mode.IsSeated}";
                }
                Expect(most > .7f && Mathf.Abs(local.y - .16f) < .15f && CityHomes.Instance.IsInside, $"\"{prompt}\" opens, {rooms.GetComponentsInChildren<ProceduralHumanoid>().Length} people, {rooms.GetComponentsInChildren<SeatInteractable>().Length} seats, walked {most:0.0} m, stands at {local:0.0}{under}");
                foreach (ProceduralHumanoid h in rooms.GetComponentsInChildren<ProceduralHumanoid>())
                    foreach (Collider c in Physics.OverlapSphere(h.transform.position + Vector3.up * .8f, .15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        if (!c.transform.IsChildOf(h.transform) && !(c is CharacterController)) Note($"BUG: {h.name} stands in {PathOf(c.transform)}");

                // Every chair: sit down, get up, and stand on the floor with room to walk
                foreach (SeatInteractable chair in rooms.GetComponentsInChildren<SeatInteractable>())
                {
                    if (doors == "" || chair == null) break;
                    Vector3 stand0 = Vector3.zero;
                    foreach (float turn0 in new[] { 180f, 90f, -90f, 0f })
                    {
                        Vector3 spot0 = chair.SitPoint.position + Quaternion.Euler(0f, turn0, 0f) * chair.SitPoint.forward * .85f; spot0.y = rooms.position.y + .19f;
                        if (!Physics.CheckCapsule(spot0 + Vector3.up * .45f, spot0 + Vector3.up * 1.5f, .4f, Physics.DefaultRaycastLayers & ~(1 << 2), QueryTriggerInteraction.Ignore) || turn0 == 0f) { stand0 = spot0; break; }
                    }
                    Mode.FootController.TeleportTo(stand0, Quaternion.LookRotation(Vector3.ProjectOnPlane(chair.SitPoint.position - stand0, Vector3.up)));
                    yield return .5f;
                    InteractableTrigger near0 = Mode.NearestInteractable;
                    if (near0 == null || near0.Kind != InteractableKind.Seat) { Note($"no seat prompt at {rooms.InverseTransformPoint(chair.SitPoint.position):0.0}: {(near0 != null ? near0.InteractableId : "none")}"); continue; }
                    Hub.TriggerTouchInteract();
                    yield return 1.2f;
                    bool sat = Mode.IsSeated;
                    if (sat) Mode.TryStandUp();
                    yield return 1.4f;
                    Vector3 feet0 = rooms.InverseTransformPoint(foot.position);
                    Expect(sat && !Mode.IsSeated && Mathf.Abs(feet0.y - .16f) < .15f, $"seat {near0.InteractableId}: sat {sat}, got up {!Mode.IsSeated}, stands at {feet0:0.0}");
                }

                PhysicalShopItem item = rooms.GetComponentInChildren<PhysicalShopItem>();
                if (item != null)
                {
                    SetMoney(900);
                    Mode.FootController.TeleportTo(item.transform.position + rooms.forward * .95f + Vector3.down * (item.transform.position.y - rooms.position.y - .2f), Quaternion.LookRotation(-rooms.forward));
                    yield return .5f;
                    string near = Mode.NearestInteractable != null ? Mode.NearestInteractable.name : "none";
                    int said = _statusLog.Count; Snap before = TakeSnap();
                    Hub.TriggerTouchInteract();
                    yield return 1.5f;
                    Expect(near.StartsWith("CityShopItem") && !string.IsNullOrEmpty(before.Diff(TakeSnap())), $"buys: {near}: {before.Diff(TakeSnap())} {(_statusLog.Count > said ? _statusLog.Last() : "")}");
                    yield return 2.5f;
                }
                SeatInteractable seat = rooms.GetComponentInChildren<SeatInteractable>();
                if (seat != null && shot % 3 == 1)
                {
                    Mode.TrySitOnSeat(seat);
                    yield return 1.6f;
                    FishShot($"Home{half}_{i}_{d.trade ?? "HOME"}_seat", seat.transform.position + rooms.TransformDirection(new Vector3(1.4f, .9f, .9f)), seat.transform.position + Vector3.up * .3f, 960, 540);
                    Expect(Mode.IsSeated, "sits down");
                    Mode.SetOnFootMode(true); yield return 1f;
                }
                bool saved = CityHomes.Instance.TryGetStreet(out Vector3 street, out _) && (street - feet).magnitude < 1.5f;
                InteractableTrigger exit = rooms.GetComponentsInChildren<InteractableTrigger>().First(x => x.InteractableId == "city_exit");
                Mode.FootController.TeleportTo(exit.transform.position - rooms.forward * .8f + Vector3.up * .02f, rooms.rotation);
                yield return .5f;
                bool shown = Mode.NearestInteractable == exit;
                Hub.TriggerTouchInteract();
                yield return 1.1f;
                Expect(saved && shown && !CityHomes.Instance.IsInside && (foot.position - feet).magnitude < 1.6f && GameObject.Find("CityHome_Rooms") == null, $"out again: save place {saved} {street - feet:0.0}, prompt {shown}, {(foot.position - feet).magnitude:0.0} m from where one went in");
            }
            // Taken away by a taxi while indoors
            int last = pick.Last();
            PlacePlayer(CityHomes.DoorAt(last).at); yield return 1f;
            if (StandAt(last, out Vector3 f2, out Quaternion q2))
            {
                Mode.FootController.TeleportTo(f2, q2); yield return .6f; Hub.TriggerTouchInteract(); yield return 1.1f;
                bool was = CityHomes.Instance.IsInside;
                PlacePlayer(new Vector3(0f, .3f, 40f)); yield return 1f;
                Expect(was && !CityHomes.Instance.IsInside && GameObject.Find("CityHome_Rooms") == null, "taken elsewhere: the rooms are gone");
            }
        }

        /// <summary>What the outer streets cost and how they look; run it with and without MoreHouses.json.</summary>
        private static IEnumerator HomesLoad()
        {
            (Vector3 at, float yaw)[] places = { (new Vector3(120f, .3f, 333f), 90f), (new Vector3(343f, .3f, 150f), 0f), (new Vector3(300f, .3f, 66f), 80f), (new Vector3(-240f, .3f, -343f), 110f), (new Vector3(200f, .3f, -290f), 200f), (new Vector3(-343f, .3f, 200f), 180f) };
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            for (int i = 0; i < places.Length; i++)
            {
                var (at, yaw) = places[i];
                PlacePlayer(at);
                Mode.FootController.TeleportTo(Ground(at), Quaternion.Euler(0f, yaw, 0f));
                yield return 5f;
                float ms = 0f; int n = 0;
                for (int k = 0; k < 120; k++) { yield return 0f; ms += Time.unscaledDeltaTime * 1000f; n++; }
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Camera cam = Camera.main;
                Behaviour[] follow = cam.GetComponents<MonoBehaviour>().Where(m => m.enabled && !m.GetType().Name.Contains("AdditionalCameraData")).ToArray<Behaviour>();
                foreach (Behaviour b in follow) b.enabled = false;
                var rt = new RenderTexture(1600, 900, 24); RenderTexture was = cam.targetTexture; cam.targetTexture = rt;
                var rec = ArtCounters.Select(c => Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, c, 32)).ToArray();
                double best = double.MaxValue; var watch = new System.Diagnostics.Stopwatch();
                for (int k = 0; k < 40 && (k < 12 || ArtMax(rec[2]) == 0); k++)
                {
                    cam.transform.position = at + Vector3.up * 3.2f - dir * 4f; cam.transform.LookAt(at + Vector3.up * 2f + dir * 12f);
                    watch.Restart(); cam.Render(); watch.Stop(); best = System.Math.Min(best, watch.Elapsed.TotalMilliseconds);
                    yield return 0f;
                }
                long[] c6 = rec.Select(ArtMax).ToArray();
                foreach (var r in rec) r.Dispose();
                cam.targetTexture = was; Object.Destroy(rt);
                foreach (Behaviour b in follow) b.enabled = true;
                Note($"load at {at:0}: game {ms / n:0.0} ms, drawing {best:0.0} ms on the CPU, {c6[1]} draw calls, {c6[2]} set passes, {c6[3] / 1000}k triangles, {c6[5]} shadow casters, tier {GraphicsProfileManager.Instance?.CurrentTier}");
                FishShot($"Load_{i}", at + Vector3.up * 3.2f - dir * 4f, at + Vector3.up * 2f + dir * 12f, 1100, 620);
            }
        }

        /// <summary>Every door of the city: can one stand before it?</summary>
        private static IEnumerator DoorsReach(int half)
        {
            int ok = 0, no = 0; var where = new List<string>();
            foreach (var g in Enumerable.Range(0, CityHomes.DoorCount).Where(i => i % 2 == half).GroupBy(i => { Vector3 p = CityHomes.DoorAt(i).at; return (Mathf.FloorToInt(p.x / 150f), Mathf.FloorToInt(p.z / 150f)); }).OrderBy(g => g.Key))
            {
                PlacePlayer(new Vector3(g.Key.Item1 * 150f + 75f, .5f, g.Key.Item2 * 150f + 75f));
                yield return .5f;
                foreach (int i in g) if (StandAt(i, out _, out _)) ok++; else { no++; where.Add($"{CityHomes.DoorAt(i).trade ?? "HOME"} {CityHomes.DoorAt(i).at:0}"); }
            }
            Note($"{ok} doors can be reached, {no} not: " + string.Join("; ", where.Take(60)));
        }

        /// <summary>Stands beside the outer roads and watches the cars there.</summary>
        private static IEnumerator OuterCars(int half)
        {
            var places = new[]
            {
                new Vector3(20f, .3f, 351f), new Vector3(-200f, .3f, 351f), new Vector3(361f, .3f, 60f), new Vector3(361f, .3f, -200f), new Vector3(-361f, .3f, 100f), new Vector3(-361f, .3f, -200f), new Vector3(100f, .3f, -351f), new Vector3(-200f, .3f, -351f),
                new Vector3(280f, .3f, 10f), new Vector3(-280f, .3f, 10f), new Vector3(300f, .3f, 152f), new Vector3(-210f, .3f, -66f), new Vector3(-215f, .3f, 80f), new Vector3(200f, .3f, 82f), new Vector3(-50f, .3f, -252f), new Vector3(220f, .3f, -158f),
                new Vector3(204f, .3f, -300f), new Vector3(-60f, .3f, -300f), new Vector3(-474f, .3f, -120f), new Vector3(-905f, .3f, 200f), new Vector3(-968f, .3f, -150f), new Vector3(-806f, .3f, -82f)
            };
            foreach (Vector3 place in places.Where((_, i) => i % 2 == half))
            {
                _context = $"cars at {place:0}";
                PlacePlayer(place);
                yield return 3f;
                var last = new Dictionary<Transform, Vector3>(); var way = new Dictionary<Transform, float>(); var bad = new Dictionary<string, int>();
                for (int i = 0; i < 80; i++)
                {
                    yield return .2f;
                    foreach (Rigidbody r in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.name.StartsWith("DistrictTrafficCar")))
                    {
                        Transform t = r.transform;
                        if (last.TryGetValue(t, out Vector3 was)) { way.TryGetValue(t, out float w); way[t] = w + (t.position - was).magnitude; }
                        last[t] = t.position;
                        foreach (Collider c in Physics.OverlapBox(t.position + Vector3.up * .9f, new Vector3(.8f, .35f, 2f), t.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            if (!c.transform.IsChildOf(t)) { string k = $"{t.name} in {PathOf(c.transform)}"; bad.TryGetValue(k, out int n); bad[k] = n + 1; }
                    }
                }
                int people = Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(h => (h.transform.position - place).sqrMagnitude < 2500f) - 1;
                Note($"{people} people within 50 m, cars: " + string.Join(", ", way.Select(k => $"{k.Key.name.Substring(19)} {k.Value:0} m")));
                foreach (var k in way.Where(k => k.Value < 5f))
                {
                    Vector3 p = k.Key.position, f = k.Key.forward;
                    var hits = Physics.BoxCastAll(p + f * 2.35f + Vector3.up * .85f, new Vector3(.95f, .55f, .3f), f, k.Key.rotation, 8.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(h => !h.transform.IsChildOf(k.Key) && h.normal.y <= .76f).Select(h => $"{PathOf(h.collider.transform)} {h.distance:0.0} m").Concat(Physics.OverlapBox(p + f * 2.65f + Vector3.up * .85f, new Vector3(.95f, .58f, .65f), k.Key.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(k.Key)).Select(c => "at the bumper " + PathOf(c.transform))).Take(6);
                    Note($"BUG: {k.Key.name} stands at {p:0.0} facing {f:0.0} behind {string.Join(", ", hits)}");
                }
                foreach (var b in bad.Where(b => b.Value > 1)) Note($"BUG: x{b.Value} {b.Key}");
            }
        }
    }
}
#endif
