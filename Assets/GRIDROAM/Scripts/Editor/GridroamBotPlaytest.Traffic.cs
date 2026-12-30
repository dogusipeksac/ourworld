#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode traffic: watches every car, taxi and bus of the town from the busy corners. Counts cars inside each other, cars in the
    /// lane of the other direction and cars that stand without a red light, then leaves a car in the lane and looks whether the rest get by.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private sealed class RoadUser { public Transform T; public string Kind; public Vector3 Half; public Vector3 Was; public float Still, Longest, Drove; public bool Told; public LanePassing Pass; }

        private static void CollectRoadUsers(Dictionary<Transform, RoadUser> all)
        {
            void Add(Transform t, string kind, Vector3 half, object pass = null) { if (t != null && t.gameObject.activeInHierarchy && !all.ContainsKey(t)) all[t] = new RoadUser { T = t, Kind = kind, Half = half, Was = t.position, Pass = pass as LanePassing }; }
            if (Priv(AmbientTrafficManager.Instance, "_activeAgents") is IEnumerable agents)
                foreach (object a in agents) Add((a.GetType().GetField("Go").GetValue(a) as GameObject)?.transform, "car", new Vector3(.94f, 0f, 2.15f), a.GetType().GetField("Pass").GetValue(a));
            var town = Object.FindAnyObjectByType<IslandLivingDistrictsPopulator>();
            if (town != null && Priv(town, "_trafficCars") is IEnumerable cars)
                foreach (object a in cars) Add(a.GetType().GetField("Root").GetValue(a) as Transform, "district", new Vector3(.94f, 0f, 2.15f), a.GetType().GetField("Pass").GetValue(a));
            if (CityLifeOrchestrator.Instance != null) Add((Priv(CityLifeOrchestrator.Instance, "_serviceVanRoot") as GameObject)?.transform, "van", new Vector3(1f, 0f, 2.5f), Priv(CityLifeOrchestrator.Instance, "_vanPass"));
            if (IslandBusSystem.Instance != null) Add(Priv(IslandBusSystem.Instance, "_busRoot") as Transform, "bus", new Vector3(1.22f, 0f, 5.1f));
            if (IslandTaxiSystem.Instance != null) Add((Priv(IslandTaxiSystem.Instance, "_liveTaxi") as SedanVehicleController)?.transform, "taxi", new Vector3(.94f, 0f, 2.15f), Priv(IslandTaxiSystem.Instance, "_pass"));
        }

        private static bool FlatBoxesMeet(RoadUser a, RoadUser b)
        {
            Vector3 d = b.T.position - a.T.position; d.y = 0f;
            foreach (Vector3 axis in new[] { a.T.right, a.T.forward, b.T.right, b.T.forward })
            {
                float ra = Mathf.Abs(Vector3.Dot(a.T.right, axis)) * a.Half.x + Mathf.Abs(Vector3.Dot(a.T.forward, axis)) * a.Half.z;
                float rb = Mathf.Abs(Vector3.Dot(b.T.right, axis)) * b.Half.x + Mathf.Abs(Vector3.Dot(b.T.forward, axis)) * b.Half.z;
                if (Mathf.Abs(Vector3.Dot(d, axis)) > ra + rb - .12f) return false;
            }
            return true;
        }

        /// <summary>Metres left of the middle of the road a car drives along; negative in its own lane.</summary>
        private static float WrongSide(Vector3 p, Vector3 f)
        {
            foreach (IslandRoads.Road r in IslandRoads.Fixed)
            {
                Vector3 a = new Vector3(r.Ax, 0f, r.Az), dir = new Vector3(r.Bx, 0f, r.Bz) - a; float len = dir.magnitude; dir /= len;
                Vector3 d = new Vector3(p.x, 0f, p.z) - a; float along = Vector3.Dot(d, dir), side = Vector3.Dot(d, Vector3.Cross(Vector3.up, dir)), head = Vector3.Dot(f, dir);
                if (along < 0f || along > len || Mathf.Abs(side) > r.Width * .5f || Mathf.Abs(head) < .97f || r.Width > 15f) continue;
                return -side * Mathf.Sign(head);
            }
            return -1f;
        }

        private static IEnumerator Play_traffic()
        {
            yield return FishBoot();
            string part = Arg("-botPart", "all");
            RoutesClear();
            Time.timeScale = 2f;
            var all = new Dictionary<Transform, RoadUser>();
            var meets = new Dictionary<string, float>(); var wrong = new Dictionary<string, float>();
            float watched = 0f, driven = 0f, stood = 0f;
            (string name, Vector3 at)[] corners = { ("Selman/Seyyid", new Vector3(-78f, .1f, 9f)), ("Udeh/Mürşit", new Vector3(107f, .1f, 38f)), ("Seyyid/Mürşit", new Vector3(-77f, .1f, 54f)), ("Kadife/Seyyid", new Vector3(-77f, .1f, -178f)), ("Selman", new Vector3(12f, .1f, 6f)) };
            foreach (var c in corners)
            {
                if (part == "pass") break;
                _context = "traffic at " + c.name;
                Mode.FootController.TeleportTo(c.at, Quaternion.identity);
                yield return 4f;
                for (float w = 0f; w < 60f; w += .1f)
                {
                    yield return .1f;
                    CollectRoadUsers(all);
                    foreach (Transform dead in all.Where(q => q.Key == null || !q.Key.gameObject.activeInHierarchy).Select(q => q.Key).ToArray()) all.Remove(dead);
                    RoadUser[] now = all.Values.Where(q => (q.T.position - c.at).sqrMagnitude < 140f * 140f).ToArray();
                    foreach (RoadUser u in now)
                    {
                        float step = Vector3.Distance(u.T.position, u.Was); u.Was = u.T.position; watched += .1f;
                        if (step < .01f)
                        {
                            stood += .1f; u.Still += .1f; u.Longest = Mathf.Max(u.Longest, u.Still);
                            if (u.Still > 24f && !u.Told) { u.Told = true; Note($"{c.name}: {u.Kind} {u.T.name} has stood 24 s at {u.T.position:0.0} heading {u.T.forward:0.0}; {(u.Kind == "car" ? AmbientTrafficManager.Instance.WhyStanding(u.T) : u.Kind == "bus" && Priv(IslandBusSystem.Instance, "_autoBlocker") is Collider bb && bb ? bb.transform.root.name + "/" + bb.transform.parent?.name + "/" + bb.name + " " + bb.bounds : "")}"); }
                        }
                        else { if (step < 5f) driven += step; if (u.Still > 24f) Note($"{u.Kind} {u.T.name} went on after {u.Still:0} s"); u.Still = 0f; u.Told = false; }
                        if (u.Kind != "district" && step > .1f && (u.Pass == null || u.Pass.Side < .05f) && WrongSide(u.T.position, u.T.forward) > .3f)
                        {
                            string k = $"{u.Kind} at {c.name}"; wrong.TryGetValue(k, out float s); wrong[k] = s + .1f;
                        }
                    }
                    for (int i = 0; i < now.Length; i++) for (int k = i + 1; k < now.Length; k++)
                    {
                        if ((now[i].T.position - now[k].T.position).sqrMagnitude > 64f || !FlatBoxesMeet(now[i], now[k])) continue;
                        string key = $"{now[i].Kind}+{now[k].Kind} at {c.name}";
                        if (!meets.ContainsKey(key)) { meets[key] = 0f; Note($"inside each other: {key}: {now[i].T.position:0.0} {now[i].T.forward:0.0} / {now[k].T.position:0.0} {now[k].T.forward:0.0}"); FishShot("Traffic_" + meets.Count, now[i].T.position + new Vector3(9f, 9f, 9f), now[i].T.position); }
                        meets[key] += .1f;
                    }
                }
            }
            if (part != "pass")
            {
                Note($"TRAFFIC watched {watched:0} car-seconds, stood {stood / Mathf.Max(1f, watched) * 100f:0} %, mean speed {driven / Mathf.Max(1f, watched):0.0} m/s");
                foreach (var m in meets) Note($"TRAFFIC inside each other {m.Value:0.0} s: {m.Key}");
                foreach (var m in wrong) Note($"TRAFFIC wrong lane {m.Value:0.0} s: {m.Key}");
                Expect(meets.Values.Sum() < 1f, $"cars inside each other for {meets.Values.Sum():0.0} s");
                Expect(wrong.Values.Sum() < 3f, $"cars in the wrong lane for {wrong.Values.Sum():0.0} s");
            }
            if (part != "watch") { yield return TrafficPassing(); Time.timeScale = 1f; yield return ParkingPanelByTheRoad(); }
            Time.timeScale = 1f;
        }

        /// <summary>Every lane the traffic uses has to be on the right half of its road, with nothing standing in it.</summary>
        private static void RoutesClear()
        {
            _context = "routes";
            var loops = new (string name, Vector3[] pts, float half)[]
            {
                ("cars", ((List<Transform>)Priv(AmbientTrafficManager.Instance, "loopWaypoints")).Select(q => q.position).ToArray(), .98f),
                ("bus", IslandBusSystem.RouteLoop, 1.25f),
                ("taxi", (Vector3[])typeof(IslandTaxiSystem).GetField("CityRoute", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null), .98f)
            };
            foreach (var l in loops)
            {
                var told = new HashSet<string>(); int wrong = 0;
                for (int i = 0; i < l.pts.Length; i++)
                {
                    Vector3 a = l.pts[i], d = l.pts[(i + 1) % l.pts.Length] - a; d.y = 0f; float len = d.magnitude; d /= len;
                    for (float s = 1f; s < len; s += 2f)
                    {
                        Vector3 p = a + d * s;
                        if (WrongSide(p, d) > .2f) { wrong++; if (wrong == 1) Note($"{l.name} on the wrong side at {p:0.0} heading {d:0.0}"); }
                        foreach (Collider c in Physics.OverlapBox(p + Vector3.up * .95f, new Vector3(l.half, .6f, 1f), Quaternion.LookRotation(d), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            AmbientTrafficManager.ColliderMeta m = AmbientTrafficManager.GetColliderMeta(c);
                            if (m.IsGroundOrRoadName || m.IsPedestrian || m.IsAnimalOrPed || m.IsPlayerOrCyclist || c.GetComponentInParent<IslandBusSystem>() || c.GetComponentInParent<IslandTaxiSystem>() || c.GetComponentInParent<AmbientTrafficManager>() || c.GetComponentInParent<CityLifeOrchestrator>() || (m.Sedan != null && m.Sedan == Mode.PlayerSedan)) continue;
                            if (told.Add(c.transform.name + c.bounds.center.ToString("0"))) Bug($"{l.name} lane at {p:0.0} blocked by {c.transform.parent?.name}/{c.name} {c.bounds.center:0.0} size {c.bounds.size:0.0}");
                        }
                    }
                }
                Expect(wrong == 0, $"{l.name}: {wrong} places on the wrong side of the road");
            }
            foreach (var st in IslandBusSystem.Stops) 
            {
                float x = st.ShelterPos.x; Vector3 p = new Vector3(x, 1.3f, st.ShelterPos.z);
                Note($"shelter {st.Id} at x {x:0.0}: " + string.Join(" | ", Physics.OverlapBox(p, new Vector3(2.4f, 1f, .9f), Quaternion.Euler(0f, st.ShelterYaw, 0f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Where(c => !c.GetComponentInParent<IslandBusSystem>()).Select(c => $"{c.transform.root.name}/{c.name} {c.bounds.center:0.0}").Distinct()));
            }
        }

        /// <summary>The parking panel belongs to cars that park, not to those that drive by.</summary>
        private static IEnumerator ParkingPanelByTheRoad()
        {
            _context = "parking panel";
            yield return EnsureDriving();
            SedanVehicleController car = Mode.CurrentVehicle; OurWorld.Parking.ParkingManager park = OurWorld.Parking.ParkingManager.Instance;
            string Lot() => park.Lot != null ? park.Lot.id : "none";
            foreach (float x in new[] { -128f, -116f, -104f })
            {
                car.TeleportAndReset(new Vector3(x, .3f, -1.7f), Quaternion.Euler(0f, 90f, 0f)); yield return 2.5f;
                Expect(park.Lot == null, $"standing on Selman beside the mall at x {x}: lot {Lot()}");
            }
            car.TeleportAndReset(new Vector3(-113f, .3f, -13f), Quaternion.Euler(0f, 0f, 0f)); yield return 1.5f;
            Expect(Lot() == "mall", $"in the mall car park: lot {Lot()}");
            car.TeleportAndReset(new Vector3(20f, .3f, 104f - 4.5f), Quaternion.Euler(0f, 270f, 0f)); yield return 3f;
            Expect(Lot() == "street", $"stopped at the kerbside spaces: lot {Lot()}");
            car.TeleportAndReset(new Vector3(70f, .3f, 99f), Quaternion.Euler(0f, 270f, 0f)); yield return 1f;
            string seen = "none"; Rigidbody rb = car.GetComponent<Rigidbody>();
            for (float w = 0f; w < 4f && car.transform.position.x > -5f; w += .05f) { rb.linearVelocity = car.transform.forward * 13f; if (park.Lot != null) seen = Lot(); yield return .05f; }
            Expect(seen == "none", $"driving by the kerbside spaces, down to x {car.transform.position.x:0}: lot {seen}");
        }

        /// <summary>A car left in the lane: the traffic has to drive round it.</summary>
        private static IEnumerator TrafficPassing()
        {
            (string name, Vector3 car, float yaw, Vector3 me)[] spots =
            {
                ("Seyyid south", new Vector3(-86.5f, .3f, 90f), 180f, new Vector3(-76f, .1f, 84f)),
                ("Udeh north", new Vector3(100.5f, .3f, 92f), 0f, new Vector3(108f, .1f, 86f)),
                ("Selman", new Vector3(30f, .3f, 1.5f), 270f, new Vector3(24f, .1f, 7f))
            };
            foreach (var s in spots)
            {
                _context = "left car " + s.name;
                GameObject left = Object.Instantiate(AmbientTrafficManager.Instance.DrivableCarPrefab, s.car, Quaternion.Euler(0f, s.yaw, 0f));
                left.name = "BotLeftCar"; left.SetActive(true);
                Mode.FootController.TeleportTo(s.me, Quaternion.identity);
                Vector3 f = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward;
                var was = new Dictionary<Transform, float>(); var all = new Dictionary<Transform, RoadUser>(); int passed = 0; float touch = 0f; bool shot = false;
                for (float w = 0f; w < 110f && passed < 3; w += .1f)
                {
                    yield return .1f;
                    CollectRoadUsers(all);
                    var leftBox = new RoadUser { T = left.transform, Half = new Vector3(.94f, 0f, 2.15f) };
                    foreach (Transform dead in all.Where(q => q.Key == null || !q.Key.gameObject.activeInHierarchy).Select(q => q.Key).ToArray()) { all.Remove(dead); was.Remove(dead); }
                    foreach (RoadUser u in all.Values)
                    {
                        Vector3 d = u.T.position - left.transform.position; float along = Vector3.Dot(d, f), side = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, f)));
                        if (Vector3.Dot(u.T.forward, f) < .5f || side > 5f || Mathf.Abs(along) > 40f) { was.Remove(u.T); continue; }
                        if (FlatBoxesMeet(u, leftBox)) touch += .1f;
                        if (was.TryGetValue(u.T, out float before) && before < 0f && along >= 0f) { passed++; Note($"{u.Kind} went by {side:0.0} m beside it after {w:0} s"); }
                        if (!shot && Mathf.Abs(along) < 3f && side > 1.5f) { shot = true; FishShot("Traffic_pass_" + s.name.Replace(' ', '_'), left.transform.position + new Vector3(8f, 8f, 8f), left.transform.position); }
                        was[u.T] = along;
                    }
                }
                foreach (RoadUser u in all.Values) if (u.T != null && Vector3.Dot(u.T.forward, f) > .5f && (u.T.position - left.transform.position).sqrMagnitude < 60f * 60f) Note($"near it at the end: {u.Kind} {u.T.position:0.0} {(u.Kind == "car" ? AmbientTrafficManager.Instance.WhyStanding(u.T) : "")}");
                Expect(passed > 0, $"{passed} cars got by"); Expect(touch < .3f, $"touched the left car for {touch:0.0} s");
                Object.Destroy(left); yield return .5f;
            }
        }
    }
}
#endif
