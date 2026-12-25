#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>-botMode strait, -botPart climb|walk|float|travel: out of the water at the quays, the bed under the bridge, nobody walking on the sea,
        /// the taxi, the valet and the test teleport all over the map.</summary>
        private static IEnumerator Play_strait()
        {
            yield return FishBoot();
            yield return EnsureOnFoot();
            Mode.OnStatusMessage += m => { if (!string.IsNullOrEmpty(m)) _statusLog.Add(m.Replace('\n', ' ')); };
            string part = Arg("-botPart", "all");
            if (part == "all" || part == "climb") System.IO.File.WriteAllBytes("Logs/map.png", OurWorldCartographicMap.BuildSmoothTexture().EncodeToPNG());
            if (part == "all" || part == "climb") yield return StraitClimb();
            if (part == "all" || part == "walk") yield return StraitWalkers();
            if (part == "all" || part == "float") yield return StraitFloaters();
            if (part == "all" || part == "travel") yield return StraitTravel();
            Note("strait complete");
        }

        private static IEnumerator StraitClimb()
        {
            var rig = Object.FindAnyObjectByType<ThirdPersonCameraRig>();
            var dive = OurWorld.Diving.DiveSystem.Instance;
            foreach (bool tank in (Arg("-botTank", "both") == "yes" ? new[] { true } : new[] { false, true }))
                foreach ((Vector3 at, float yaw, string name) in new[] {
                    (new Vector3(-580f, -.9f, 60f), 90f, "Asian quay"), (new Vector3(-740f, -.9f, -73f), 270f, "European quay"),
                    (new Vector3(-580f, -.9f, 3f), 90f, "Asian quay under the bridge"), (new Vector3(-740f, -.9f, 0f), 270f, "European quay under the bridge"),
                    (new Vector3(-580f, -.9f, -200f), 60f, "Asian quay, askew") })
                {
                    _context = $"climb {name} tank {tank}";
                    Tank(tank ? 3 : 0); PlacePlayer(new Vector3(-550f, .5f, 30f)); yield return 3f;
                    Mode.FootController.TeleportTo(at, Quaternion.Euler(0f, yaw, 0f));
                    for (int i = 0; i < 6; i++) { rig?.SnapBehindTargetImmediate(); yield return .1f; }
                    if (tank) { dive.RequestDive(); yield return 2.5f; Note($"diving {dive.IsDiving} at {dive.Depth:0.0} m, air {dive.Air:0}"); }
                    // Up by the jump button and forward by the stick, as a player does it.
                    float t = 0f;
                    Hub.SetTouchMove(Vector2.up);
                    for (; t < 14f && Mode.FootController.transform.position.y < .5f; t += .1f)
                    {
                        if (tank && t > 3f) Hub.SetTouchJumpHeld(true);
                        if (tank && Mathf.Repeat(t, 1f) < .1f && t < 7f) Note($"  t {t:0.0} at {Mode.FootController.transform.position:0.00} diving {dive.IsDiving} v {dive.Velocity:0.0} jump {Hub.JumpHeld} modal {Mode.IsModalLocked}");
                        yield return .1f;
                    }
                    Hub.SetTouchMove(Vector2.zero); Hub.SetTouchJumpHeld(false);
                    yield return .8f;
                    Vector3 p = Mode.FootController.transform.position;
                    Expect(p.y > .5f && !Mode.FootController.IsSwimming, $"{name}, tank {tank}: out after {t:0.0} s, stands at {p:0.0}");
                    if (name == "Asian quay") FishShot($"Strait_out_{tank}");
                }
            _context = "bed";
            Tank(3);
            foreach ((Vector3 at, string name) in new[] { (new Vector3(-660f, -.9f, 0f), "middle"), (new Vector3(-620f, -.9f, 40f), "side"), (new Vector3(-579f, -.9f, 90f), "wall") })
            {
                Mode.FootController.TeleportTo(at, Quaternion.Euler(0f, 90f, 0f));
                yield return .5f;
                dive.RequestDive();
                yield return 4f;
                rig?.SnapBehindTargetImmediate();
                yield return .2f;
                FishShot("Strait_bed_" + name);
                FishShot("Strait_down_" + name, Mode.FootController.transform.position + new Vector3(-3f, 1.1f, -2f), Mode.FootController.transform.position + new Vector3(4f, -.8f, 2f));
                Note($"bed {name}: diving {dive.IsDiving}, depth {dive.Depth:0.0}, beds drawn {Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Count(r => r.enabled && r.name == "StraitBed")}");
            }
            PlacePlayer(new Vector3(-560f, .6f, 60f));
            yield return 1f;
            FishShot("Strait_from_quay", new Vector3(-572f, 5f, 30f), new Vector3(-620f, 0f, 70f));
        }

        private static void Tank(int level) => OurWorld.Core.SaveManager.Instance.Data.scubaTankLevel = Mathf.Max(1, level);

        private static IEnumerator StraitWalkers()
        {
            var city = Object.FindAnyObjectByType<CityLifeOrchestrator>();
            var crowd = (IList)Priv(city, "_crowd");
            FieldInfo root = crowd[0].GetType().GetField("Root");
            int looks = 0, seen = 0;
            foreach (Vector3 at in new[] { new Vector3(-571f, 1f, 14f), new Vector3(-571f, 1f, -12f), new Vector3(-749f, 1f, 12f), new Vector3(-600f, 5.5f, 5.6f), new Vector3(-660f, 9f, 5.6f), new Vector3(-394f, .6f, -364f), new Vector3(-164f, .5f, 3f) })
            {
                _context = "walkers at " + at;
                PlacePlayer(at);
                Time.timeScale = 3f;
                int bad = 0; string who = "";
                for (int i = 0; i < 45; i++)
                {
                    yield return 1f;
                    foreach (object c in crowd)
                    {
                        var go = (GameObject)root.GetValue(c);
                        if (go == null || !go.activeInHierarchy) continue;
                        looks++; seen++;
                        if (NpcPathPlanner.OverWater(go.transform.position)) { bad++; who = $"{go.name} {go.transform.position:0.0}"; }
                    }
                }
                Time.timeScale = 1f;
                Expect(bad == 0, $"at {at:0}: {seen} looks at people, {bad} over the water {who}"); seen = 0;
            }
            Expect(looks > 100, $"{looks} looks in all");
        }

        /// <summary>How far the feet are above whatever is under them; 0 when nothing is found.</summary>
        private static float FeetGap(Vector3 feet)
        {
            float best = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(feet + Vector3.up * .6f, Vector3.down, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (h.normal.y > .6f && h.distance < best && h.collider is not CharacterController && h.collider.GetComponentInParent<ProceduralHumanoid>() == null) best = h.distance;
            return best == float.MaxValue ? 0f : best - .6f;
        }

        /// <summary>People who step off the quay come down on the grass, and nobody else walks in the air.</summary>
        private static IEnumerator StraitFloaters()
        {
            var city = Object.FindAnyObjectByType<CityLifeOrchestrator>();
            var crowd = (IList)Priv(city, "_crowd");
            System.Type type = crowd[0].GetType();
            FieldInfo root = type.GetField("Root"), goal = type.GetField("Goal");
            foreach ((float x, float z, float side) in new[] { (-573f, 60f, 1f), (-573f, -120f, 1f), (-747f, 90f, -1f), (-747f, -73f, -1f) })
            {
                _context = $"step off the quay {x} {z}";
                PlacePlayer(new Vector3(x + side * 9f, 1f, z - 6f));
                yield return 5f;
                float top = Ground(new Vector3(x, 3f, z)).y, edge = 0f;
                for (float d = .25f; d < 30f && edge == 0f; d += .25f) if (Ground(new Vector3(x + side * d, 3f, z)).y < top - .35f) edge = d;
                if (edge == 0f) { Note($"no edge from ({x}, {top:0.00}, {z})"); continue; }
                object one = crowd.Cast<object>().FirstOrDefault(c => ((GameObject)root.GetValue(c)).activeInHierarchy);
                if (one == null) { Expect(false, "nobody of the crowd is here"); continue; }
                Transform tr = ((GameObject)root.GetValue(one)).transform;
                tr.position = new Vector3(x + side * (edge - 1.2f), top + .02f, z);
                float worst = 0f, air = 0f, past = 0f;
                for (float t = 0f; t < 9f; t += .1f)
                {
                    goal.SetValue(one, new Vector3(x + side * (edge + 12f), 0f, z));
                    yield return .1f;
                    float gap = FeetGap(tr.position);
                    worst = Mathf.Max(worst, gap); past = Mathf.Max(past, (tr.position.x - x) * side - edge);
                    if (gap > .2f) air += .1f;
                    if (t > 3.95f && t < 4.05f) FishShot($"Float_{x}_{z}", tr.position + new Vector3(3f, 1.6f, -4f), tr.position + Vector3.up * .5f);
                }
                Expect(past > 1f && air < 1f && FeetGap(tr.position) < .1f, $"edge {edge:0.0} m on, {top:0.00} m high: went {past:0.0} m past it, {air:0.0} s in the air, ends {FeetGap(tr.position):0.00} m above the ground");
            }
            foreach (Vector3 at in new[] { new Vector3(-560f, .5f, 60f), new Vector3(-762f, .5f, 60f), new Vector3(-20f, .4f, 2f), new Vector3(172f, .5f, 186f), new Vector3(-394f, .6f, -364f), new Vector3(-164f, .5f, 3f), new Vector3(-835f, .5f, 100f), new Vector3(350f, .5f, 120f) })
            {
                _context = "floaters at " + at;
                PlacePlayer(at);
                yield return 4f;
                Time.timeScale = 3f;
                var last = new Dictionary<Transform, Vector3>(); var time = new Dictionary<Transform, int>();
                int looks = 0;
                for (int i = 0; i < 25; i++)
                {
                    yield return 1f;
                    foreach (ProceduralHumanoid h in Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude))
                    {
                        Transform t = h.transform;
                        if (t.IsChildOf(Mode.FootController.transform) || (t.position - at).sqrMagnitude > 90f * 90f) continue;
                        bool walks = last.TryGetValue(t, out Vector3 was) && (t.position - was).magnitude > .5f && (t.position - was).magnitude < 6f;
                        last[t] = t.position;
                        if (!walks) continue;
                        looks++;
                        if (FeetGap(t.position) > .2f) { time.TryGetValue(t, out int k); time[t] = k + 1; }
                    }
                }
                Time.timeScale = 1f;
                var bad = time.Where(k => k.Value > 1 && k.Key != null).ToList();
                Expect(bad.Count == 0, $"{looks} looks at walking people, {bad.Count} in the air " + string.Join("; ", bad.Take(6).Select(k => $"{k.Key.root.name}/{k.Key.name} x{k.Value} {k.Key.position:0.0} gap {FeetGap(k.Key.position):0.00}")));
            }
        }

        private static IEnumerator StraitTravel()
        {
            PhonePanelController phone = PhonePanelController.Instance;
            MethodInfo taxi = typeof(PhonePanelController).GetMethod("HandleFastTravelToWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo valet = typeof(PhonePanelController).GetMethod("HandleCallPersonalCar", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo jump = typeof(PhonePanelController).GetMethod("HandleDebugTeleport", BindingFlags.Instance | BindingFlags.NonPublic);
            SaveManager.Instance.Data.discoveredLandmarkIds?.Clear();
            phone.ClearCustomWaypoint(); phone.Open();
            yield return 1f;
            FishShot("Travel_map");
            taxi.Invoke(phone, null);
            yield return .5f;
            Note("without a pin: " + _statusLog.LastOrDefault());
            var places = new List<(string, Vector3)>
            {
                ("a street in the west", new Vector3(-835f, 0f, 100f)), ("Galata", new Vector3(-847f, 0f, 195f)), ("bazaar", new Vector3(-940f, 0f, -195f)), ("Kadıköy", new Vector3(-508f, 0f, 100f)),
                ("on the bridge", new Vector3(-640f, 0f, 0f)), ("in the strait", new Vector3(-650f, 0f, 150f)), ("lake", new Vector3(-196f, 0f, 0f)), ("ring road", new Vector3(350f, 0f, 120f)),
                ("mall", new Vector3(-116f, 0f, -40f)), ("market square", new Vector3(180f, 0f, 195f)), ("far east", new Vector3(420f, 0f, 80f)), ("south", new Vector3(-60f, 0f, -400f)), ("open sea", new Vector3(520f, 0f, 330f)), ("home", new Vector3(-62f, 0f, 4f))
            };
            foreach ((string name, Vector3 pos) in places)
            {
                foreach (bool free in new[] { false, true })
                {
                    _context = (free ? "teleport " : "taxi ") + name;
                    yield return CloseEverything();
                    PlacePlayer(new Vector3(-20f, .4f, -20f));
                    SetMoney(500);
                    phone.SetCustomWaypoint(pos, name); phone.Open();
                    yield return .4f;
                    (free ? jump : taxi).Invoke(phone, null);
                    yield return 1.6f;
                    Vector3 p = Mode.ActiveWorldPosition;
                    float off = Vector3.Distance(Flat(p), Flat(pos)); int paid = 500 - SaveManager.Instance.Data.money;
                    Expect((off < 62f || name == "in the strait" && off < 120f || name == "open sea") && (free ? paid <= 0 : paid <= 25 && paid != 0) && !NpcPathPlanner.OverWater(p + Vector3.up * .05f), $"{off:0} m from the pin at {p:0.0}, paid {paid}");
                }
                _context = "valet " + name;
                yield return CloseEverything();
                Vector3 me = Mode.ActiveWorldPosition;
                valet.Invoke(phone, null);
                yield return 1.5f;
                var cars = Object.FindObjectsByType<OurWorld.Vehicle.SedanVehicleController>(FindObjectsInactive.Exclude).OrderBy(c => Vector3.Distance(c.transform.position, me)).ToArray();
                float near = cars.Length > 0 ? Vector3.Distance(cars[0].transform.position, me) : 999f;
                Expect(near < 28f && !WaterZone.TrySampleWater(cars[0].transform.position, out _, out _), $"car {near:0.0} m away at {cars[0].transform.position:0.0}: {_statusLog.LastOrDefault()}");
            }
            _context = "menu teleport";
            var menu = MainMenuController.Instance;
            menu.OpenMenu(asPauseMenu: true);
            yield return 1.5f;
            menu.EnterWorldAtDistrict(3);
            for (float t = 0f; MainMenuController.IsMenuActive && t < 15f; t += .5f) yield return .5f;
            yield return 1f;
            Vector3 spawn = (Vector3)((System.Array)typeof(MainMenuController).GetField("Districts", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null)).GetValue(3).GetType().GetField("SpawnPos").GetValue(((System.Array)typeof(MainMenuController).GetField("Districts", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null)).GetValue(3));
            Expect(Vector3.Distance(Flat(spawn), Flat(Mode.ActiveWorldPosition)) < 20f, $"menu choice took the player to {Mode.ActiveWorldPosition:0}, wanted {spawn:0}");
        }
    }
}
#endif
