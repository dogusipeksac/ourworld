#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// "carscan": every drawn car in the world has a body that blocks and a nose that points along +Z.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static readonly string[] CarAssets = { "/Car_", "OW_CustomerCar", "OW_PoliceCruiser", "OW_Motorcycle" };

        private static string PathOf(Transform t, int depth = 5)
        {
            string s = t.name;
            for (int i = 0; i < depth && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        private static bool BoxHolds(Collider c, Vector3 p)
        {
            if (c is BoxCollider b)
            {
                Vector3 l = b.transform.InverseTransformPoint(p) - b.center;
                return Mathf.Abs(l.x) <= b.size.x * .5f && Mathf.Abs(l.y) <= b.size.y * .5f && Mathf.Abs(l.z) <= b.size.z * .5f;
            }
            return c.gameObject.activeInHierarchy && c.bounds.Contains(p);
        }

        /// <summary>One entry per drawn car: the model instance and its parts.</summary>
        private static List<(Transform root, string asset, List<MeshRenderer> parts)> DrawnCars()
        {
            var groups = new Dictionary<Transform, (string, List<MeshRenderer>)>();
            foreach (MeshFilter mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mf.sharedMesh == null) continue;
                MeshRenderer r = mf.GetComponent<MeshRenderer>();
                if (r == null) continue;
                string asset = AssetDatabase.GetAssetPath(mf.sharedMesh);
                if (!CarAssets.Any(asset.Contains)) continue;
                // the model instance: the highest ancestor that still holds only this model
                Transform t = mf.transform;
                while (t.parent != null && t.parent.childCount < 60 && !t.name.StartsWith("Car_") && !t.name.StartsWith("OW_") && t.GetComponent<Rigidbody>() == null) t = t.parent;
                if (!groups.TryGetValue(t, out var g)) groups[t] = g = (System.IO.Path.GetFileNameWithoutExtension(asset), new List<MeshRenderer>());
                g.Item2.Add(r);
            }
            return groups.Select(g => (g.Key, g.Value.Item1, g.Value.Item2)).ToList();
        }

        private static IEnumerator Play_carscan()
        {
            yield return FishBoot();
            yield return 14f;

            _context = "models";
            foreach (string m in new[] { "OW_CustomerCar", "OW_PoliceCruiser", "OW_Motorcycle" })
            {
                GameObject g = OurWorldModelLibrary.InstantiateModel(m, null, new Vector3(0, 500, 0), Quaternion.identity);
                Note(m + ": " + string.Join(" ", g.GetComponentsInChildren<Transform>().Select(t => $"{t.name}@{(t.position - g.transform.position).ToString("0.00")}r{t.localEulerAngles.y:0}")));
                foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>())
                    Note($"   {r.name} bounds c{(r.bounds.center - g.transform.position).ToString("0.00")} s{r.bounds.size.ToString("0.00")} mats {string.Join(",", r.sharedMaterials.Select(x => x ? x.name : "null"))}");
                Object.Destroy(g);
            }
            _context = "cars";
            Collider[] solids = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => !c.isTrigger && c.enabled && !(c is TerrainCollider) && !(c is WheelCollider)).ToArray();
            int open = 0, all = 0;
            foreach (var car in DrawnCars())
            {
                all++;
                Bounds b = car.parts[0].bounds;
                foreach (MeshRenderer r in car.parts) b.Encapsulate(r.bounds);
                Vector3 mid = b.center; mid.y = b.min.y + .75f;
                bool solid = solids.Any(c => (c.transform.position - mid).sqrMagnitude < 2500f && BoxHolds(c, mid));
                if (!solid) open++;
                Note($"{(solid ? "solid" : "BUG open")} {car.asset} at {mid.ToString("0.0")} active={car.root.gameObject.activeInHierarchy} {PathOf(car.root)}");
            }
            Note($"cars {all}, without a body {open}");
        }

        /// <summary>How deep the player's capsule sits in a car body (0 = outside).</summary>
        private static float InsideCar(CharacterController cc, Transform car)
        {
            float worst = 0f;
            var probe = cc.GetComponent<CapsuleCollider>();
            GameObject tmp = null;
            if (probe == null)
            {
                tmp = new GameObject("probe"); probe = tmp.AddComponent<CapsuleCollider>(); probe.isTrigger = true;
                probe.radius = cc.radius; probe.height = cc.height;
            }
            Vector3 at = cc.transform.TransformPoint(cc.center);
            foreach (Collider c in car.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || !c.enabled || c is WheelCollider) continue;
                if (Physics.ComputePenetration(probe, at, Quaternion.identity, c, c.transform.position, c.transform.rotation, out Vector3 dir, out float d) && dir.y < .8f) worst = Mathf.Max(worst, d);
            }
            if (tmp != null) Object.DestroyImmediate(tmp);
            // without any body the drawn shape decides
            if (car.GetComponentsInChildren<Collider>().All(c => c.isTrigger || c is WheelCollider))
            {
                Vector3 l = car.InverseTransformPoint(cc.transform.position);
                if (Mathf.Abs(l.x) < .9f && Mathf.Abs(l.z) < 2.1f) worst = 1f;
            }
            return worst;
        }

        private static IEnumerator WalkInto(string name, Transform car)
        {
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            foreach (Vector3 side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                Vector3 dir = -(car.rotation * side); dir.y = 0; dir.Normalize();
                Vector3 from = car.position - dir * (side.x != 0 ? 2.6f : 3.9f) + Vector3.up * .4f;
                if (Physics.CheckCapsule(from + Vector3.up * .5f, from + Vector3.up * 1.4f, .3f, ~0, QueryTriggerInteraction.Ignore)) { Note($"skip {name} {side}: no room"); continue; }
                Mode.FootController.TeleportTo(from, Quaternion.LookRotation(dir));
                yield return .4f;
                float deepest = 0f;
                Vector3 begin = cc.transform.position;
                for (int i = 0; i < 70; i++)
                {
                    if (!cc.enabled) { Note("BUG: controller off"); break; }
                    cc.Move(dir * .06f + Vector3.down * .03f);
                    deepest = Mathf.Max(deepest, InsideCar(cc, car));
                    if (i % 6 == 0) yield return 0f;
                }
                Expect(deepest < .12f, $"walk into {name} from {side}: {deepest:0.00} m inside, went {Vector3.Dot(cc.transform.position - begin, dir):0.00} m, begins {Vector3.Distance(begin, from):0.0} off, bodies [{string.Join(",", car.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).Select(c => c.GetType().Name + ":" + c.name).Take(5))}]");
            }
        }

        private static bool RaceShort => System.Environment.GetEnvironmentVariable("RACE_SHORT") == "1";

        private static IEnumerator Play_carwalk()
        {
            yield return RaceBoot();
            yield return 6f;
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();

            _context = "parked";
            Mode.FootController.TeleportTo(new Vector3(72f, .4f, 135f), Quaternion.identity);
            yield return 5f;
            FishShot("Car_meet", new Vector3(66f, 2.4f, 133f), new Vector3(73f, .8f, 141f));
            foreach (string n in new[] { "MeetCar_0", "MeetCar_1", "MeetCar_2" })
            {
                GameObject g = GameObject.Find(n);
                if (g == null) Note("BUG: no " + n); else yield return WalkInto(n, g.transform);
            }
            Mode.FootController.TeleportTo(new Vector3(-206f, .4f, 368f), Quaternion.identity);
            yield return 5f;
            foreach (string n in new[] { "GT_PitShowCar_0", "GT_PitShowCar_1" }) yield return WalkInto(n, GameObject.Find(n).transform);

            if (OurWorld.EditorTools.GridroamBotPlaytest.RaceShort) yield break;
            _context = "own car";
            SedanVehicleController own = Mode.PlayerSedan;
            own.TeleportAndReset(SedanVehicleController.FindClearSpot(own, new Vector3(-60f, .3f, 135f), Quaternion.Euler(0, 90, 0)), Quaternion.Euler(0, 90, 0));
            Mode.FootController.TeleportTo(own.transform.position + Vector3.back * 4f, Quaternion.identity);
            yield return 2.5f;
            yield return WalkInto("own sedan", own.transform);

            _context = "own car rolls into player";
            Rigidbody rb = own.GetComponent<Rigidbody>();
            for (int run = 0; run < 2; run++)
            {
                own.TeleportAndReset(new Vector3(-60f, .3f, 135f), Quaternion.Euler(0, 90, 0));
                Vector3 stand = own.transform.position + own.transform.forward * 7f + own.transform.right * (run * .7f);
                Mode.FootController.TeleportTo(stand, Quaternion.identity);
                yield return .5f;
                float deep = 0f, stuck = 0f;
                for (float t = Time.time; Time.time < t + 2.5f;)
                {
                    if (Time.time < t + 1f) rb.linearVelocity = own.transform.forward * 7f;
                    float d = InsideCar(cc, own.transform); deep = Mathf.Max(deep, d); if (d > .15f) stuck += Time.deltaTime;
                    yield return null;
                }
                Expect(stuck < .25f && InsideCar(cc, own.transform) < .1f, $"rolling own car: deepest {deep:0.00} m, {stuck:0.00} s inside, now {InsideCar(cc, own.transform):0.00}");
            }

            _context = "traffic";
            Mode.FootController.TeleportTo(new Vector3(-80f, .4f, 20f), Quaternion.identity);
            yield return 12f;
            var agents = (System.Collections.IList)Priv(AmbientTrafficManager.Instance, "_activeAgents");
            for (int k = 0; k < Mathf.Min(3, agents.Count); k++)
            {
                Transform car = ((GameObject)Priv(agents[k], "Go")).transform;
                Mode.FootController.TeleportTo(car.position + car.forward * 13f + Vector3.up * .3f, Quaternion.LookRotation(-car.forward));
                float deep = 0f, stuck = 0f, speed = 0f;
                for (float t = Time.time; Time.time < t + 4f && car != null && car.gameObject.activeInHierarchy;)
                {
                    float d = InsideCar(cc, car); deep = Mathf.Max(deep, d); if (d > .15f) stuck += Time.deltaTime; speed = (float)Priv(agents[Mathf.Min(k, agents.Count - 1)], "CurrentSpeed");
                    yield return null;
                }
                Expect(stuck < .25f, $"stand in front of traffic car {k}: deepest {deep:0.00}, {stuck:0.00} s inside, car now {speed:0.0} m/s");
            }

            _context = "car driven over the player";
            if (agents.Count > 0)
            {
                Transform car = ((GameObject)Priv(agents[0], "Go")).transform;
                AmbientTrafficManager.Instance.enabled = false;
                foreach (float off in new[] { 0f, .5f, -.8f })
                    foreach (float v in new[] { 3f, 10f })
                    {
                        car.SetPositionAndRotation(new Vector3(-60f, car.position.y, 135f), Quaternion.Euler(0, 90, 0));
                        Mode.FootController.TeleportTo(car.position + new Vector3(6f, .3f, off), Quaternion.identity);
                        yield return .3f;
                        float stuck = 0f, deep = 0f;
                        for (float t = Time.time; Time.time < t + 12f / v;)
                        {
                            car.position += car.forward * v * Time.deltaTime;
                            yield return null;
                            float d = InsideCar(cc, car); deep = Mathf.Max(deep, d); if (d > .15f) stuck += Time.deltaTime;
                        }
                        car.position = new Vector3(cc.transform.position.x + .4f, car.position.y, cc.transform.position.z); // and stops right on top of them
                        yield return .6f;
                        Expect(stuck < .25f && InsideCar(cc, car) < .1f, $"car over player {v} m/s offset {off}: deepest {deep:0.00}, {stuck:0.00} s inside, parked on player leaves {InsideCar(cc, car):0.00}");
                    }
                AmbientTrafficManager.Instance.enabled = true;
            }

            _context = "people";
            foreach (Vector3 place in new[] { new Vector3(-20f, .4f, 2f), new Vector3(60f, .4f, 131f), new Vector3(-110f, .4f, 62f) })
            {
                Mode.FootController.TeleportTo(place, Quaternion.identity);
                yield return 5f;
                var boxes = Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(b => !b.isTrigger && (b.transform.position - place).sqrMagnitude < 6400f && b.size.z * b.transform.lossyScale.z > 3.4f && b.size.z * b.transform.lossyScale.z < 5f && b.size.x * b.transform.lossyScale.x > 1.5f && b.size.x * b.transform.lossyScale.x < 2.2f).ToList();
                var seen = new Dictionary<string, int>();
                int people = 0;
                for (int i = 0; i < 40; i++)
                {
                    var hums = Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(h => (h.transform.position - place).sqrMagnitude < 6400f && !h.IsSitting && h != Mode.FootController.Humanoid).ToList();
                    people = Mathf.Max(people, hums.Count);
                    foreach (var h in hums)
                        foreach (BoxCollider b in boxes)
                            if (b != null && !h.transform.IsChildOf(b.transform) && BoxHolds(b, h.transform.position + Vector3.up * .8f)) { string key = PathOf(h.transform, 2) + " in " + PathOf(b.transform, 2); seen[key] = seen.TryGetValue(key, out int c) ? c + 1 : 1; }
                    yield return .5f;
                }
                Note($"{place}: {people} people, {boxes.Count} car bodies");
                foreach (var s in seen) Expect(s.Value < 3, $"{s.Key} for {s.Value * .5f:0.0} s");
            }
        }

        /// <summary>Drives like a player with the touch buttons: aims at a point ahead on the track and brakes for bends.</summary>
        private static void RaceSteer(MotorsportTrackSpline track, Transform car, float speed, float side, float[] profile)
        {
            float d = track.ProjectClosestDistance(car.position, out _, out _);
            track.EvaluateAtDistance(d + Mathf.Clamp(speed * .62f, 6f, 20f), out Vector3 aim, out _, out Vector3 right, out _);
            aim += right * side;
            float angle = Vector3.SignedAngle(car.forward, Vector3.ProjectOnPlane(aim - car.position, Vector3.up), Vector3.up);
            float limit = CircuitRaceMath.Sample(profile, track.TotalLength, d + speed * .35f);
            bool pulse = Time.frameCount % 4 < Mathf.Clamp(Mathf.Abs(angle) * .5f, 0f, 4f);
            Hub.SetTouchSteerRight(angle > 1.5f && pulse);
            Hub.SetTouchSteerLeft(angle < -1.5f && pulse);
            Hub.SetTouchMove(new Vector2(Mathf.Clamp(angle / 18f, -1f, 1f), speed < limit ? 1f : speed > limit + 2f ? -1f : 0f));
            Hub.SetTouchGas(speed < limit);
            Hub.SetTouchBrake(speed > limit + 2f);
        }

        private static void RaceHandsOff()
        {
            Hub.SetTouchSteerLeft(false); Hub.SetTouchSteerRight(false); Hub.SetTouchGas(false); Hub.SetTouchBrake(false); Hub.SetTouchMove(Vector2.zero);
        }

        private static IEnumerator RaceBoot()
        {
            yield return FishBoot();
            foreach (OurWorld.UI.StoryIntroOverlay intro in Object.FindObjectsByType<OurWorld.UI.StoryIntroOverlay>(FindObjectsInactive.Include, FindObjectsSortMode.None)) // of a new game
                typeof(OurWorld.UI.StoryIntroOverlay).GetMethod("Dismiss", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(intro, null);
            yield return 1.5f;
            Expect(!Mode.IsModalLocked, "free to play");
        }

        private static IEnumerator RaceOnce(MotorsportDiscipline kind, float grip, string tag)
        {
            _context = "race " + tag;
            bool cars = kind == MotorsportDiscipline.CarGtCircuit;
            var race = MotorsportCircuitRaceManager.EnsureInstance();
            var b = KuzeyyakaMotorsportCircuitsBuilder.Instance;
            MotorsportTrackSpline track = cars ? b.CarSpline : b.MotoSpline;
            Mode.FootController.TeleportTo(cars ? KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn : KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn, Quaternion.identity);
            yield return 3f;
            race.OpenTrackMenu(kind);
            yield return .6f;
            FishShot("Race_" + tag + "_menu");
            race.CloseTrackMenu();
            int money = SaveManager.Instance.Data.money;
            Expect(race.StartRace(kind, 0), "race starts");
            Expect(race.CurrentPlayerRank == 4, $"last on the grid at the start (rank {race.CurrentPlayerRank})");
            yield return 1.6f;
            FishShot("Race_" + tag + "_count");
            yield return FishUntil(() => Priv(race, "_phase").ToString() == "Racing", 5f);
            float[] profile = CircuitRaceMath.SpeedProfile(track.Curvature, track.TotalLength, 40f, grip, 7f);
            var bots = (System.Collections.IList)Priv(race, "_bots");
            var last = new Vector3[3]; var seen = new HashSet<int>(); var lead = new Dictionary<string, int>();
            for (int i = 0; i < 3; i++)
            {
                var rootTr = ((GameObject)Priv(bots[i], "Root")).transform;
                float low = ((List<Transform>)Priv(bots[i], "Wheels")).SelectMany(w => w.GetComponentsInChildren<Renderer>()).Min(x => x.bounds.min.y);
                float road = Physics.RaycastAll(rootTr.position + Vector3.up * 5f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.transform.IsChildOf(rootTr)).Max(h => h.point.y);
                Expect(Mathf.Abs(low - road) < .05f, $"rival {i} stands on the road ({low - road:0.00} m)");
            }
            for (int i = 0; i < 3; i++) last[i] = ((GameObject)Priv(bots[i], "Root")).transform.position;
            int backwards = 0, sideways = 0, overlap = 0, frames = 0, slides = 0, cuts = 0, lapSeen = 0, resets = 0; float slowFor = 0f, top = 0f, lastAt = Time.time, lapAt = Time.time;
            float t0 = Time.time;
            string laps = "";
            while (race.IsRaceActive && Time.time - t0 < 300f)
            {
                if (Time.time <= lastAt) { yield return null; continue; }
                Transform me = cars ? Mode.CurrentVehicle.transform : Mode.CurrentBicycle.transform;
                float speed = (cars ? Mode.CurrentVehicle.SpeedKmh : Mode.CurrentBicycle.SpeedKmh) / 3.6f;
                top = Mathf.Max(top, speed);
                // passes whoever is right in front
                float side = 0f;
                for (int i = 0; i < bots.Count; i++)
                {
                    Vector3 rel = me.InverseTransformPoint(((GameObject)Priv(bots[i], "Root")).transform.position);
                    if (rel.z > 0f && rel.z < 14f && Mathf.Abs(rel.x) < 2.6f) side = rel.x > 0f ? -3f : 3f;
                }
                RaceSteer(track, me, speed, side, profile);
                float dt = Time.time - lastAt; lastAt = Time.time; frames++;
                slowFor = speed < 1.5f ? slowFor + dt : 0f;
                if (slowFor > 3f) { FishPress("BtnTrackReset"); resets++; slowFor = 0f; Note($"stuck at {me.position:0.0}"); }
                for (int i = 0; i < bots.Count; i++)
                {
                    Transform r = ((GameObject)Priv(bots[i], "Root")).transform;
                    Vector3 step = r.position - last[i]; last[i] = r.position; step.y = 0f;
                    if (step.magnitude > .04f)
                    {
                        if (Vector3.Dot(step.normalized, r.forward) < .5f) backwards++;
                        track.ProjectClosestDistance(r.position, out _, out Vector3 way);
                        if (Vector3.Dot(way, step.normalized) < .3f) sideways++;
                        if (step.magnitude / dt > 60f) slides++;
                    }
                    for (int k = i + 1; k < bots.Count; k++)
                    {
                        Vector3 rel = r.InverseTransformPoint(((GameObject)Priv(bots[k], "Root")).transform.position);
                        if (Mathf.Abs(rel.x) < (cars ? 1.7f : .55f) && Mathf.Abs(rel.z) < (cars ? 4f : 1.9f)) overlap++;
                    }
                }
                string rank = race.CurrentPlayerRank.ToString(); lead[rank] = lead.TryGetValue(rank, out int c) ? c + 1 : 1;
                int sec = Mathf.FloorToInt(Time.time - t0);
                if (race.CompletedPlayerLaps > lapSeen) { lapSeen = race.CompletedPlayerLaps; laps += $" {Time.time - lapAt:0.0}"; lapAt = Time.time; yield return .2f; FishShot($"Race_{tag}_lap{lapSeen}"); }
                if ((sec == 2 || sec == 7 || sec == 16 || sec == 30) && seen.Add(sec))
                {
                    FishShot($"Race_{tag}_{sec}s");
                    Transform r = ((GameObject)Priv(bots[1], "Root")).transform;
                    FishShot($"Race_{tag}_{sec}s_rival", r.position + r.forward * 6f + r.right * 3.5f + Vector3.up * 1.9f, r.position + Vector3.up * .6f);
                }
                yield return null;
            }
            RaceHandsOff();
            Note($"{Time.time - t0:0.0} s, laps{laps}, top {top * 3.6f:0} km/h, resets {resets}, rank share {string.Join(" ", lead.Select(k => k.Key + ":" + k.Value * 100 / Mathf.Max(1, frames) + "%"))}");
            Expect(!race.IsRaceActive, "race comes to an end");
            Expect(backwards == 0 && sideways == 0, $"rivals drive nose first the right way round ({backwards} backwards, {sideways} wrong way of {frames} frames)");
            Expect(overlap < frames / 100, $"rivals do not drive through each other ({overlap} of {frames})");
            Expect(slides == 0, $"no jumps ({slides})");
            yield return .6f;
            FishShot("Race_" + tag + "_result");
            Note("result: " + ((UnityEngine.UI.Text)Priv(race, "_podiumRowsText")).text.Replace("\n", " | ") + " / " + ((UnityEngine.UI.Text)Priv(race, "_podiumRewardText")).text + $" / money {money} -> {SaveManager.Instance.Data.money}");
            Expect(Mode.IsModalLocked, "result window holds the controls");

            // a rematch that cannot be paid must not lock the player up
            int had = SaveManager.Instance.Data.money, tier = (int)Priv(race, "_leagueTier");
            SaveManager.Instance.Data.money = 0;
            typeof(MotorsportCircuitRaceManager).GetField("_leagueTier", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(race, 1);
            FishPress("BtnRematch");
            yield return .3f;
            Expect(FishButton("BtnPaddockExit") != null && !race.IsRaceActive, "unpaid rematch leaves the result open");
            SaveManager.Instance.Data.money = had;
            FishPress("BtnPaddockExit");
            yield return .5f;
            Expect(!Mode.IsModalLocked, "controls are back after the result");
            Vector3 home = cars ? KuzeyyakaMotorsportCircuitsBuilder.CarPaddockSpawn : KuzeyyakaMotorsportCircuitsBuilder.MotoPaddockSpawn;
            Expect(Vector3.Distance(Mode.ActiveWorldPosition, home) < 25f, $"back in the paddock ({Vector3.Distance(Mode.ActiveWorldPosition, home):0} m)");

            _context = "race rules " + tag;
            race.StartRace(kind, 0);
            yield return FishUntil(() => Priv(race, "_phase").ToString() == "Racing", 6f);
            // standing still: everyone gets by, nobody shoves
            Transform mine = cars ? Mode.CurrentVehicle.transform : Mode.CurrentBicycle.transform;
            Vector3 stand = mine.position;
            yield return 22f;
            Expect(race.CompletedPlayerLaps == 0 && race.CurrentPlayerRank == 4, $"standing still: rank {race.CurrentPlayerRank}, laps {race.CompletedPlayerLaps}");
            // sent once across the infield
            track.EvaluateAtDistance(track.TotalLength * .6f, out Vector3 far, out Vector3 fwd, out _, out _);
            if (cars) Mode.CurrentVehicle.TeleportAndReset(far + Vector3.up * .2f, Quaternion.LookRotation(fwd)); else Mode.CurrentBicycle.TeleportBike(far + Vector3.up * .1f, Quaternion.LookRotation(fwd));
            yield return 1f;
            Expect(((CircuitProgress)Priv(race, "_progress")).Cut, "a shortcut is noticed");
            FishPress("BtnTrackReset");
            yield return .6f;
            Expect(!((CircuitProgress)Priv(race, "_progress")).Cut && Vector3.Distance(mine.position, stand) < 25f, $"back to track returns to where it was left ({Vector3.Distance(mine.position, stand):0} m)");
            FishPress("BtnQuitRace");
            yield return .8f;
            Expect(!race.IsRaceActive && !Mode.IsModalLocked && Vector3.Distance(Mode.ActiveWorldPosition, home) < 25f, $"quitting leads back to the paddock ({Vector3.Distance(Mode.ActiveWorldPosition, home):0} m)");
            if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return 3f; }
        }

        /// <summary>Nothing but the track itself may lie on the asphalt of either circuit.</summary>
        private static void RaceLitter()
        {
            var found = new Dictionary<string, Vector3>();
            MeshRenderer[] small = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(x => x.bounds.size.x < 14f && x.bounds.size.z < 14f && x.bounds.size.y < 3f && x.bounds.min.y < 1.2f && x.bounds.max.y > .3f && x.bounds.center.z > 300f).ToArray();
            foreach (MotorsportTrackSpline line in new[] { KuzeyyakaMotorsportCircuitsBuilder.Instance.CarSpline, KuzeyyakaMotorsportCircuitsBuilder.Instance.MotoSpline })
                for (float d = 0f; d < line.TotalLength; d += 1.5f)
                {
                    line.EvaluateAtDistance(d, out Vector3 at, out _, out Vector3 right, out _);
                    for (float side = -line.HalfWidth + .3f; side <= line.HalfWidth - .3f; side += .7f)
                        foreach (Renderer r in small)
                        {
                            Vector3 p = at + right * side + Vector3.up * .6f;
                            if (r.bounds.Contains(new Vector3(p.x, r.bounds.center.y, p.z))) found[r.transform.parent?.name + "/" + r.name] = r.bounds.center;
                        }
                }
            foreach (var f in found.Take(25)) Note("on the track: " + f.Key + " " + f.Value);
        }

        private static IEnumerator Play_racecar() { yield return RaceBoot(); RaceLitter(); yield return RaceOnce(MotorsportDiscipline.CarGtCircuit, 6.5f, "car"); }
        private static IEnumerator Play_racemoto() { yield return RaceBoot(); yield return RaceOnce(MotorsportDiscipline.MotoGpCircuit, 7.5f, "moto"); }

        /// <summary>The night race arch leaves the avenue free: the city bus passes under it without stopping for it.</summary>
        private static IEnumerator Play_meetarch()
        {
            yield return RaceBoot();
            _context = "meet";
            Transform hub = GameObject.Find("Aydos_NightAutoMeet_Plaza").transform;
            Physics.SyncTransforms();
            foreach (Transform t in hub)
                if (t.name.StartsWith("MeetCar_"))
                    Expect(OurWorld.Parking.ParkingCatalog.Config.lots.SelectMany(l => l.rows.SelectMany(r => Enumerable.Range(0, r.count).Select(i => l.World(r.x + r.dx * i, r.z + r.dz * i))))
                        .All(b => Vector2.Distance(new Vector2(b.x, b.z), new Vector2(t.position.x, t.position.z)) > 4f), t.name + " leaves the parking bays free");
            foreach (BoxCollider box in hub.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger) continue;
                Bounds b = box.bounds;
                Expect(b.max.z < 128.75f || b.min.z > 143.25f || b.min.y > 4f, $"{box.name} beside the road ({b.min} .. {b.max})");
                var other = Physics.OverlapBox(b.center + Vector3.up * .25f, b.extents - new Vector3(0f, .2f, 0f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(hub)).Select(c => c.transform.parent?.name + "/" + c.name).Distinct().ToArray();
                Expect(other.Length == 0, $"{box.name} stands free [{string.Join(", ", other)}]");
            }
            for (float z = 157f; z >= 125f; z -= 1.5f) // what is there: . nothing, # something, o the hub itself
                Note($"z {z:000.0} x 52..92 " + string.Concat(Enumerable.Range(0, 28).Select(i =>
                {
                    var c = Physics.OverlapBox(new Vector3(52f + i * 1.5f, 1.4f, z), new Vector3(.7f, .9f, .7f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    return c.Any(x => !x.transform.IsChildOf(hub)) ? "#" : c.Length > 0 ? "o" : ".";
                })));
            DayNightCycle.Instance.SetTimeOfDay(21f);
            Mode.FootController.TeleportTo(new Vector3(60f, .4f, 129.5f), Quaternion.Euler(0f, 60f, 0f));
            yield return 3f;
            FishShot("Meet_street", new Vector3(50f, 2.2f, 133f), new Vector3(73f, 2.5f, 138f));
            FishShot("Meet_cars", new Vector3(76f, 4f, 136f), new Vector3(85f, .6f, 148f));

            var bus = IslandBusSystem.Instance;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            System.Reflection.FieldInfo F(string n) => typeof(IslandBusSystem).GetField(n, flags);
            for (int round = 0; round < 4; round++)
            {
                var root = (Transform)F("_busRoot").GetValue(bus);
                root.SetPositionAndRotation(new Vector3(20f, .1f, 136f), Quaternion.Euler(0f, 90f, 0f));
                F("_busYaw").SetValue(bus, 90f); F("_routeIdx").SetValue(bus, 1); F("_dwellTimer").SetValue(bus, 0f);
                F("_legStart").SetValue(bus, new Vector3(12f, .1f, 136f)); F("_legDir").SetValue(bus, Vector3.right);
                float began = Time.time, still = 0f, longest = 0f, lastX = 20f; string by = "";
                bool shot = false;
                while (Time.time - began < 40f && root.position.x < 95f)
                {
                    float t = Time.time;
                    yield return .1f;
                    if (Mathf.Abs(root.position.x - lastX) < .05f) { still += Time.time - t; } else still = 0f;
                    lastX = root.position.x;
                    if (still > longest) { longest = still; var c = F("_autoBlocker").GetValue(bus) as Collider; by = c != null ? $"{c.transform.root.name}/{c.name} at {c.bounds.center} (bus {root.position.x:0.0}), before it: " + string.Join(", ", Physics.OverlapBox(c.bounds.center + c.transform.forward * 5f, new Vector3(3f, 1f, 1.5f), c.transform.rotation, ~0, QueryTriggerInteraction.Ignore).Select(q => q.name).Distinct()) : "-"; }
                    if (!shot && root.position.x > 66f) { shot = true; FishShot("Meet_bus", new Vector3(86f, 2.4f, 131f), new Vector3(69f, 2.6f, 137f)); }
                }
                Expect(root.position.x >= 95f && !by.Contains("Aydos_NightAutoMeet") && (longest < 6f || by.Contains("Traffic")), $"bus passes in {Time.time - began:0.0} s, longest halt {longest:0.0} s for {by}, x {root.position.x:0.0}");
            }

            SaveManager.Instance.AddMoney(1000);
            SaveManager.Instance.Data.hasVehicleKeys = true;
            foreach (NightRaceMode kind in new[] { NightRaceMode.AydosRival1v1, NightRaceMode.FatihNightSprint })
            {
                var racing = NightRacingAndDriftManager.Instance;
                racing.StartNightEvent(kind);
                var car = Mode.CurrentVehicle;
                Expect(racing.IsRaceActive && car != null, kind + " starts");
                if (car == null) yield break;
                Vector3 from = car.transform.position;
                yield return .3f;
                FishShot("Meet_start_" + kind);
                bool inHub = Physics.OverlapBox(car.transform.position + Vector3.up * .9f, new Vector3(2.3f, .5f, 1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Any(c => c.transform.IsChildOf(hub));
                Expect(!inHub && Vector3.Distance(from, new Vector3(72f, from.y, 134.5f)) < 4f, $"{kind}: free start at {from}");
                racing.CancelActiveEvent();
                yield return 1f;
            }
        }

        private static IEnumerator Play_rain()
        {
            yield return RaceBoot();
            _context = "rain";
            var w = NeighborhoodWeatherSystem.Instance;
            var field = Object.FindAnyObjectByType<RainField>();
            var spots = new (string name, float hour, Vector3 at, float yaw)[]
            {
                ("day_street", 13f, new Vector3(-60f, .4f, 132f), 90f),
                ("night_street", 22f, new Vector3(-60f, .4f, 132f), 90f),
                ("night_meet", 22f, new Vector3(72f, .4f, 133f), 10f),
                ("day_track", 14f, new Vector3(-206f, .4f, 372f), 60f),
            };
            w.SetWeather(NeighborhoodWeatherState.SummerShower);
            foreach (var s in spots)
            {
                DayNightCycle.Instance.SetTimeOfDay(s.hour);
                Mode.FootController.TeleportTo(s.at, Quaternion.Euler(0f, s.yaw, 0f));
                typeof(NeighborhoodWeatherSystem).GetField("_stateTimer", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(w, 500f);
                yield return s.name == "day_street" ? 16f : 5f;
                int drops = field.DropCount;
                FishShot("Rain_" + s.name);
                Vector3 p = Mode.FootController.transform.position, f = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward;
                FishShot("Rain_" + s.name + "_low", p - f * 3f + Vector3.up * .9f, p + f * 3f);
                Expect(drops > 150 && drops <= 760, $"{s.name}: {drops} drops, wetness {w.Wetness01:0.00}");
            }

            // no drop below a roof, wherever there is one nearby
            _context = "roofs";
            int inside = 0, total = 0, roofed = 0;
            foreach (Vector3 place in new[] { new Vector3(-210f, .4f, 366f), new Vector3(-10f, .4f, 366f), new Vector3(-60f, .4f, 118f) })
            {
                Mode.FootController.TeleportTo(place, Quaternion.identity);
                yield return 4f;
                FishShot("Rain_roof_" + Mathf.RoundToInt(place.x));
                var ps = field.transform.Find("RainDrops").GetComponent<ParticleSystem>();
                var buffer = new ParticleSystem.Particle[760];
                for (int k = 0; k < 6; k++)
                {
                    int n = ps.GetParticles(buffer);
                    for (int i = 0; i < n; i++)
                    {
                        total++;
                        if (!Physics.Raycast(buffer[i].position + Vector3.up * 40f, Vector3.down, out RaycastHit hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        if (hit.point.y > 2f) roofed++;
                        // a real roof, not a lamp or a wire: something above on all sides as well
                        bool covered = hit.point.y > buffer[i].position.y + .6f;
                        foreach (Vector3 o in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                            covered = covered && Physics.Raycast(buffer[i].position + o * .7f + Vector3.up * .6f, Vector3.up, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        if (covered) inside++;
                    }
                    yield return .3f;
                }
            }
            Expect(total > 500 && inside < total * .005f, $"{inside} of {total} drops under a roof ({roofed} above or over one)");

            // cost of one rain frame
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 200; i++) field.Tick(Camera.main, false, .0166f);
            Note($"rain costs {watch.Elapsed.TotalMilliseconds / 200f:0.000} ms per frame here");
            w.SetWeather(NeighborhoodWeatherState.Clear);
            yield return 6f;
            Expect(field.DropCount == 0, "rain ends");
        }
    }
}
#endif
