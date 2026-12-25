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
        /// <summary>-botMode strait, -botPart climb|walk|travel: out of the water at the quays, the bed under the bridge, nobody walking on the sea,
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
