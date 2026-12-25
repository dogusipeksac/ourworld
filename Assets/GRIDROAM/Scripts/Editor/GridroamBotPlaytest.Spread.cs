#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        /// <summary>Places all over the map, grouped by region, to see whether life is spread out.</summary>
        private static readonly (string region, float x, float z)[] SpreadSites =
        {
            ("centre", 0f, 4.5f), ("centre", -60f, 4.5f), ("centre", 60f, -4.5f), ("centre", -20f, 68f), ("centre", 0f, 132f), ("centre", -8f, -72f),
            ("ring", -100f, 132f), ("ring", 110f, 95f), ("ring", -100f, -84f), ("ring", -16f, -112f), ("ring", 90f, -148f), ("ring", -153f, 90f), ("ring", -164f, 5f), ("ring", 164f, 4f), ("ring", -60f, 183f), ("ring", 80f, 188f), ("ring", -60f, -183f),
            ("outer", 180f, 196f), ("outer", -6f, 268f), ("outer", -185f, 208f), ("outer", -176f, -176f), ("outer", -50f, -270f), ("outer", 232f, -142f),
            ("edge", 366f, 352f), ("edge", -356f, 354f), ("edge", -368f, -358f), ("edge", 374f, -364f),
            ("west", -524f, 206f), ("west", -546f, 272f), ("west", -536f, -164f), ("west", -504f, -120f), ("west", -502f, 140f), ("west", -798f, 96f), ("west", -828f, 64f), ("west", -844f, 188f), ("west", -842f, -184f), ("west", -868f, -238f), ("west", -928f, -195f), ("west", -912f, -110f)
        };

        /// <summary>-botMode spread [-part 0|1]: how many people, jobs and mission targets are around the player in every part of the map.</summary>
        private static IEnumerator Play_spread()
        {
            yield return FishBoot();
            Random.InitState(11);
            DayNightCycle.Instance?.SetTimeOfDay(float.Parse(Arg("-hour", "15"), System.Globalization.CultureInfo.InvariantCulture));
            int part = int.Parse(Arg("-part", "-1"));
            var people = new Dictionary<string, List<int>>();
            for (int i = 0; i < SpreadSites.Length; i++)
            {
                if (part >= 0 && i % 2 != part) continue;
                (string region, float x, float z) = SpreadSites[i];
                _context = $"spread {region} {x:0},{z:0}";
                float ground = Physics.Raycast(new Vector3(x, 6f, z), Vector3.down, out RaycastHit g, 12f, ~0, QueryTriggerInteraction.Ignore) ? g.point.y : .06f;
                Mode.FootController.TeleportTo(new Vector3(x, ground + .1f, z), Quaternion.identity);
                yield return 5f;
                float sum = 0f, ms = 0f; int n = 0, frames = 0, low = 999; var kinds = new Dictionary<string, int>();
                for (float t = 0f; t < 6f; t += Time.deltaTime)
                {
                    ms += Time.unscaledDeltaTime; frames++;
                    if (frames % 40 == 1)
                    {
                        Vector3 me = Mode.ActiveWorldPosition;
                        var near = Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(h => h != Mode.FootController.Humanoid && (h.transform.position - me).sqrMagnitude < 50f * 50f).ToList();
                        sum += near.Count; n++; low = Mathf.Min(low, near.Count);
                        kinds = near.GroupBy(h => h.GetComponentInParent<TownPedestrian>() != null ? "Town" : h.name.Split('_')[0]).ToDictionary(k => k.Key, k => k.Count());
                    }
                    yield return null;
                }
                int avg = Mathf.RoundToInt(sum / Mathf.Max(1, n));
                if (!people.TryGetValue(region, out List<int> l)) people[region] = l = new List<int>();
                l.Add(avg);
                Vector3 at = Mode.ActiveWorldPosition;
                int jobs = ActivityDirectory.All.Count(a => (a.Position - at).sqrMagnitude < 90f * 90f);
                Note($"{avg} people within 50 m (least {low}), {jobs} things to do within 90 m, {1000f * ms / Mathf.Max(1, frames):0.0} ms per frame; {string.Join(" ", kinds.Select(k => k.Key + "×" + k.Value))}");
            }
            _context = "spread total";
            foreach (var r in people) Note($"{r.Key}: {r.Value.Average():0.0} people on average, {r.Value.Min()} at the emptiest place, over {r.Value.Count} places");
            string Where(Vector3 p) => p.x < -430f ? "west" : Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 285f ? "edge" : Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 165f ? "outer" : Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 85f ? "ring" : "centre";
            Note("things to do: " + string.Join(", ", ActivityDirectory.All.GroupBy(a => Where(a.Position)).Select(k => $"{k.Key} {k.Count()}")));
            WorldAnchor[] anchors = Object.FindObjectsByType<WorldAnchor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Note("mission places: " + string.Join(", ", anchors.GroupBy(a => Where(a.transform.position)).Select(k => $"{k.Key} {k.Count()}")));
            if (part != 1) foreach (ActivitySpot a in ActivityDirectory.All) Debug.Log($"[SpreadSpot] {Where(a.Position)} {a.Id} {a.Position:0}");
        }

        /// <summary>-botMode errands [-part 0|1]: does every district request from start to finish, by the button a player presses.</summary>
        private static IEnumerator Play_errands()
        {
            yield return FishBoot();
            Random.InitState(7);
            DayNightCycle.Instance?.SetTimeOfDay(13f);
            SaveManager.Instance.Data.helpedDistrictIds.Clear();
            DistrictErrands sys = DistrictErrands.Instance;
            int part = int.Parse(Arg("-part", "-1")), done = 0, asked = 0;
            for (int i = 0; i < DistrictErrands.All.Length; i++)
            {
                if (part >= 0 && i % 2 != part) continue;
                DistrictErrands.Errand e = DistrictErrands.All[i];
                _context = "errand " + e.Id;
                asked++;
                Vector3 planned = e.Place;
                Mode.FootController.TeleportTo(planned + Vector3.up * .3f, Quaternion.identity);
                yield return 2.5f;
                InteractableTrigger who = Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(t => t.InteractableId == "errand_" + e.Id);
                if (!Sure(who != null, $"{e.Name} stands in {e.AreaTr}")) continue;
                Vector3 feet = who.transform.position;
                bool roof = Physics.Raycast(feet + Vector3.up * 2f, Vector3.up, out RaycastHit above, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !(above.collider is CharacterController);
                Expect(!roof && !NpcSmartNavigation.IsOnVehicleRoadway(feet, out _, out _, 0f), $"{e.Name} stands outdoors, off the road, at {feet:0.0} ({(feet - planned).magnitude:0} m from the plan)");
                bool Free(Vector3 q) => !NpcSmartNavigation.IsOnVehicleRoadway(q, out _, out _, 1f) && !Physics.CheckCapsule(q + Vector3.up * .9f, q + Vector3.up * 9f, .8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (roof || !Free(feet)) Note("free places near: " + string.Join(" ", Enumerable.Range(0, 96).Select(k => feet + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * (3f + k / 12 * 3f)).Where(Free).Take(6).Select(q => q.ToString("0"))) + $" roof {(roof ? above.collider.name : "no")}");
                if (NpcPathPlanner.OpenSpot(who.transform, feet, 1.2f, 2.2f, out Vector3 beside, 40)) Mode.FootController.TeleportTo(beside + Vector3.up * .1f, Quaternion.LookRotation(feet - beside));
                else Mode.FootController.TeleportTo(feet + Vector3.right * 1.4f + Vector3.up * .1f, Quaternion.identity);
                yield return 1f;
                bool near = Mode.NearestInteractable == who;
                if (near) Hub.TriggerTouchInteract(); else { Note($"{e.Name}: the button shows {(Mode.NearestInteractable != null ? Mode.NearestInteractable.InteractableId : "nothing")}"); sys.Begin(e); }
                yield return 1.8f;
                if (sys.Active != e) Note($"active {sys.Active?.Id ?? "none"}, near {near}, dialogue {MissionManager.Instance != null && MissionManager.Instance.IsDialoguePlaying}, other shift {OpenWorldMissionGate.OtherShiftActive(OpenWorldMissionGate.Shift.Errand)}, modal {Mode.IsModalLocked}, mode {Mode.CurrentMode}");
                if (!Sure(sys.Active == e, $"{e.Name} gives the job")) continue;
                if (i < 6 || i > 16) FishShot($"Errand_{e.Id}");
                int things = sys.Left;
                if (e.Count > 0) Expect(things == e.Count, $"{things} of {e.Count} things lie around");
                int before = SaveManager.Instance.Data.money, guard = 0;
                float longest = 0f;
                while (sys.Active != null && guard++ < 8)
                {
                    Vector3 to = sys.Target;
                    longest = Mathf.Max(longest, (to - feet).magnitude);
                    if (guard == 1 && e.Count > 0 && i < 12) FishShot($"Errand_{e.Id}_thing", to + new Vector3(2.4f, 1.9f, 2.4f), to + Vector3.up * .3f, 1000, 700);
                    Mode.FootController.TeleportTo(to + Vector3.up * .3f, Quaternion.identity);
                    yield return 1.6f;
                }
                if (Sure(sys.Active == null, $"{e.Name}'s job can be finished")) done++;
                Note($"{e.AreaTr}: +{SaveManager.Instance.Data.money - before} TL, farthest {longest:0} m");
            }
            _context = "errands total";
            Note($"TOTAL {done}/{asked} done, {SaveManager.Instance.Data.helpedDistrictIds.Count} remembered");

            foreach ((float x, float z) in new[] { (-844f, 188f), (366f, 352f), (0f, 100f), (-600f, 0f) })
            {
                _context = $"street event {x:0},{z:0}";
                Mode.FootController.TeleportTo(new Vector3(x, .4f, z), Quaternion.identity);
                yield return 2f;
                DynamicStreetEventManager ev = DynamicStreetEventManager.Instance;
                bool ok = ev.ForceSpawnEventNearPlayer(StreetEventKind.LostCatRescue);
                if (!ok) { Note("no event here"); continue; }
                Vector3 first = ev.ActiveEventTargetPos;
                Mode.FootController.TeleportTo(first + Vector3.up * .3f, Quaternion.identity);
                yield return 1.5f;
                Expect((ev.ActiveEventTargetPos - first).magnitude < 110f, $"the owner lives {(ev.ActiveEventTargetPos - first).magnitude:0} m away");
                Mode.FootController.TeleportTo(ev.ActiveEventTargetPos + Vector3.up * .3f, Quaternion.identity);
                yield return 1.5f;
                Expect(!ev.HasActiveEvent, "the cat gets home");
            }
        }

        /// <summary>-botMode crowdwhy: why the street crowd is as large as it is, at five quiet places.</summary>
        private static IEnumerator Play_crowdwhy()
        {
            yield return FishBoot();
            DayNightCycle.Instance?.SetTimeOfDay(15f);
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            System.Type t = typeof(CityLifeOrchestrator);
            foreach ((float x, float z) in new[] { (-100f, 132f), (110f, 95f), (-524f, 206f), (-842f, -184f), (366f, 352f) })
            {
                _context = $"crowd {x:0},{z:0}";
                Mode.FootController.TeleportTo(new Vector3(x, .3f, z), Quaternion.identity);
                for (int s = 0; s < 3; s++)
                {
                    yield return 3f;
                    Vector3 me = Mode.ActiveWorldPosition;
                    var list = (IList)t.GetField("_crowd", any).GetValue(CityLifeOrchestrator.Instance);
                    int on = 0, near = 0;
                    foreach (object c in list) { GameObject g = (GameObject)c.GetType().GetField("Root").GetValue(c); if (g.activeSelf) { on++; if ((g.transform.position - me).magnitude < 50f) near++; } }
                    int street = 0, open = 0, far = 0;
                    for (int k = 0; k < 40; k++)
                    {
                        if (NpcPathPlanner.OpenSpot(Mode.FootController.transform, me, 18f, 46f, out Vector3 at, 4)) { street++; if ((at - me).magnitude >= 34f || !(bool)t.GetMethod("InView", any).Invoke(null, new object[] { at })) far++; }
                        if (NpcPathPlanner.OpenSpot(Mode.FootController.transform, me, 18f, 46f, out _, 4, street: false)) open++;
                    }
                    Note($"tier {GraphicsProfileManager.Instance?.CurrentTier} pool {list.Count} wanted {t.GetField("_crowdWanted", any).GetValue(CityLifeOrchestrator.Instance)} out {on} near {near}; town {TownPedestrian.ActiveCitizens.Count(p => p != null && p.isActiveAndEnabled && (p.transform.position - me).magnitude < 52f)}; places of 40: street {street} (unseen {far}) open {open}; player y {me.y:0.00} menu {MainMenuController.IsMenuActive} prison {PrisonSystem.IsPlayerInPrison}");
                }
            }
        }

        private static bool Sure(bool ok, string what) { Expect(ok, what); return ok; }
    }
}
#endif
