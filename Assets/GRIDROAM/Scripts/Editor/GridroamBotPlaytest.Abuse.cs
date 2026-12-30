#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Fishing;
using OurWorld.Jobs;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode abuse: treats every activity the way an impatient player would. Each one is started and backed out of,
    /// started and left by a menu teleport, started twice and started without money. After each step the player must
    /// stand, move, keep the right money and see no left-over interface.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private sealed class AbuseCase
        {
            public string Name;
            public Vector3? At;
            public Action Start;
            public Func<bool> Active;
            public Action Quit;         // null = the Back button must end it
            public int Cost;
            public bool SurvivesTeleport; // a shift that may go on after travelling
        }

        private static Vector3 _abuseHome = new Vector3(4f, .3f, 12f);

        private static IEnumerable<AbuseCase> AbuseCases()
        {
            LakeBoatingManager lake = LakeBoatingManager.Instance;
            yield return new AbuseCase { Name = "lake boat", At = new Vector3(-176f, .6f, -3.4f), Start = () => lake.BoardBoat(true), Active = () => lake.IsBoating, Cost = 30 };
            yield return new AbuseCase { Name = "buoy race", At = new Vector3(-176f, .6f, -3.4f), Start = () => lake.StartBuoySlalomRace(), Active = () => lake.IsBoating, Cost = 30 };
            yield return new AbuseCase { Name = "sea skiff", Start = () => FishingSkiff.Instance.Board(), Active = () => FishingSkiff.Instance.Aboard };
            foreach (string id in new[] { "lake_pier" })
            {
                FishingSpot spot = FishingSpots.Instance.Find(id);
                yield return new AbuseCase { Name = "fishing " + id, At = spot.Stand + Vector3.up * .1f, Start = () => FishingSession.Instance.BeginFishing(Mode, spot), Active = () => FishingSession.Instance.IsFishing };
            }
            yield return new AbuseCase { Name = "table tennis", At = TableTennisMiniGame.TableCenter + new Vector3(-2.4f, .1f, 0f), Start = () => TableTennisMiniGame.Instance.StartMatch(), Active = () => TableTennisMiniGame.Instance.IsPlaying };
            IslandBusSystem bus = IslandBusSystem.Instance;
            yield return new AbuseCase { Name = "bus passenger", Start = () => bus.BoardBus(IslandBusSystem.BusPlayerMode.Passenger), Active = () => bus.IsPlayerOnBus, Cost = 10 };
            yield return new AbuseCase { Name = "bus driver", Start = () => bus.BoardBus(IslandBusSystem.BusPlayerMode.Driver), Active = () => bus.IsPlayerOnBus };
            foreach (StreetGigStation st in UnityEngine.Object.FindObjectsByType<StreetGigStation>(FindObjectsSortMode.None).GroupBy(s => s.Kind).Select(g => g.First()))
            {
                StreetGigStation s = st;
                yield return new AbuseCase { Name = "gig " + s.Kind, At = s.transform.position + s.transform.forward * 3f + Vector3.up * .2f, Start = () => { if (!StreetGigPanel.Instance || !StreetGigPanel.Instance.IsOpen) s.ResetCooldownForTest(); s.Interact(Mode); }, Active = () => StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen };
            }
            ValetParkingJob valet = ValetParkingJob.Instance;
            yield return new AbuseCase { Name = "valet", At = ValetParkingJob.StandPosition + new Vector3(0f, .2f, -1.2f), Start = () => valet.StartShift(), Active = () => valet.IsShiftActive, Quit = () => valet.EndShift(), SurvivesTeleport = true };
            TransitAndDolmusManager dol = TransitAndDolmusManager.Instance;
            yield return new AbuseCase { Name = "dolmus", Start = () => dol.StartDolmusShift(), Active = () => dol.IsDolmusShiftActive, Quit = () => dol.StopDolmusShift(false), SurvivesTeleport = true };
            foreach (JobType t in new[] { JobType.PizzaDelivery, JobType.Taxi, JobType.StreetCleanup, JobType.HousePainting })
            {
                JobType job = t;
                yield return new AbuseCase { Name = "job " + job, At = JobManager.Instance.GetJobBoardPosition(job) + new Vector3(0f, .3f, -1.4f), Start = () => { if (JobManager.Instance.ActiveJob != job) JobManager.Instance.TryStartJob(job); }, Active = () => JobManager.Instance.HasActiveJob, Quit = () => JobManager.Instance.CancelActiveJob(true), SurvivesTeleport = true };
            }
            foreach (OpenWorldDispatchJobs.Kind k in new[] { OpenWorldDispatchJobs.Kind.Courier, OpenWorldDispatchJobs.Kind.Roadside, OpenWorldDispatchJobs.Kind.Moving })
            {
                OpenWorldDispatchJobs.Kind kind = k;
                yield return new AbuseCase { Name = "dispatch " + kind, At = OpenWorldDispatchJobs.DepotPosition(kind) + new Vector3(0f, .3f, 1.6f), Start = () => OpenWorldDispatchJobs.Instance.TryStart(kind), Active = () => OpenWorldDispatchJobs.IsBusy, Quit = () => OpenWorldDispatchJobs.Instance.EndShift(false), SurvivesTeleport = true };
            }
            foreach (MonoBehaviour m in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(x => x is IPlayableSportArena))
            {
                var arena = (IPlayableSportArena)m;
                yield return new AbuseCase { Name = "sport " + m.GetType().Name + " " + m.name, Start = () => { if (Mode.CurrentMode != ControlMode.ArenaSport) Mode.StartArenaSport(arena); }, Active = () => Mode.CurrentMode == ControlMode.ArenaSport, Quit = () => Mode.SetOnFootMode(true) };
            }
            TennisCourt court = UnityEngine.Object.FindAnyObjectByType<TennisCourt>();
            if (court != null) yield return new AbuseCase { Name = "tennis", Start = () => { if (Mode.CurrentMode != ControlMode.Tennis) Mode.StartTennisMatch(court); }, Active = () => Mode.CurrentMode == ControlMode.Tennis, Quit = () => Mode.SetOnFootMode(true) };
        }

        private static void Back() => InvokePrivate(MainMenuController.Instance, "HandleEscapePressed");

        private static HashSet<string> VisibleHud()
        {
            var set = new HashSet<string>();
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || !c.enabled || c.renderMode == RenderMode.WorldSpace) continue;
                foreach (UnityEngine.UI.Graphic g in c.GetComponentsInChildren<UnityEngine.UI.Graphic>(false))
                {
                    if (!g.enabled || g.color.a < .05f || g.canvasRenderer.GetInheritedAlpha() < .05f) continue;
                    Transform t = g.transform; while (t.parent != null && t.parent != c.transform && t.parent.name != "SafeArea") t = t.parent;
                    set.Add(c.name + "/" + t.name);
                }
            }
            return set;
        }

        private static IEnumerator AbuseReset(Vector3 at)
        {
            foreach (AbuseCase c in _abuse) if (c.Active() && c.Quit != null) c.Quit();
            yield return CloseEverything();
            if (Mode.CurrentMode != ControlMode.OnFoot) Mode.SetOnFootMode(true);
            Mode.FootController.TeleportTo(at, Quaternion.identity);
            yield return 1f;
        }

        /// <summary>The player must be standing free: on foot, unlocked, upright, visible and able to walk.</summary>
        private static IEnumerator ExpectFree(string what)
        {
            PlayerFootController foot = Mode.FootController;
            CameraNear(what);
            if (Mode.CurrentMode != ControlMode.OnFoot) Note($"BUG: {what}: mode is {Mode.CurrentMode}");
            if (Mode.IsModalLocked) Note($"BUG: {what}: still locked by {DescribeModal()}");
            if (MainMenuController.IsMenuActive) Note($"BUG: {what}: the pause menu opened too");
            if (!foot.GetComponentsInChildren<Renderer>().Any(r => r.enabled)) Note($"BUG: {what}: the player is invisible");
            if (Vector3.Angle(foot.transform.up, Vector3.up) > 3f) Note($"BUG: {what}: the player is tilted");
            if (Mode.IsModalLocked || MainMenuController.IsMenuActive || Mode.CurrentMode != ControlMode.OnFoot) yield break;
            float best = 0f;
            for (int d = 0; d < 4 && best < 1f; d++)
            {
                Vector3 from = foot.transform.position;
                Hub.SetTouchMove(d == 0 ? Vector2.up : d == 1 ? Vector2.right : d == 2 ? Vector2.down : Vector2.left);
                yield return .9f;
                Hub.SetTouchMove(Vector2.zero);
                Vector3 m = foot.transform.position - from; m.y = 0f; best = Mathf.Max(best, m.magnitude);
            }
            if (best < 1f) Note($"BUG: {what}: the player cannot walk ({best:0.0} m) near " + string.Join(", ", Physics.OverlapSphere(foot.transform.position + Vector3.up, 1.3f, ~0, QueryTriggerInteraction.Ignore).Select(x => x.transform.root.name + "/" + x.name + x.bounds.size)) + PlayerDiag(foot.transform.position));
        }

        private static void CameraNear(string what)
        {
            float cam = Vector3.Distance(Camera.main.transform.position, Mode.FootController.transform.position);
            if (cam < 9f) return;
            var rig = UnityEngine.Object.FindAnyObjectByType<OurWorld.CameraSystem.ThirdPersonCameraRig>();
            Note($"BUG: {what}: the camera is {cam:0} m away from the player, external {rig.ExternalCameraControl}, on bus {IslandBusSystem.Instance.IsPlayerOnBus}, menu {MainMenuController.IsMenuActive}");
        }

        private static List<AbuseCase> _abuse = new List<AbuseCase>();

        /// <summary>Where is the camera after each way of leaving the bus?</summary>
        private static IEnumerator Play_busleave()
        {
            yield return FishBoot();
            IslandBusSystem bus = IslandBusSystem.Instance;
            var rig = UnityEngine.Object.FindAnyObjectByType<OurWorld.CameraSystem.ThirdPersonCameraRig>();
            void Look(string when)
            {
                float d = Vector3.Distance(Camera.main.transform.position, Mode.FootController.transform.position);
                Note($"{when}: camera {d:0.0} m from the player, external {rig.ExternalCameraControl}, rig {rig.isActiveAndEnabled}, on bus {bus.IsPlayerOnBus}, driver {bus.IsPlayerDrivingBus}, bus at {bus.BusWorldPosition}");
                if (!bus.IsPlayerOnBus && d > 8f) Note("BUG: camera left behind, " + when);
            }
            foreach (IslandBusSystem.BusPlayerMode m in new[] { IslandBusSystem.BusPlayerMode.Passenger, IslandBusSystem.BusPlayerMode.Driver })
                foreach (string how in new[] { "back", "teleport", "teleport near" })
                {
                    yield return AbuseReset(_abuseHome);
                    SaveManager.Instance.Data.money = 500;
                    bus.BoardBus(m); yield return 2f; Look(m + " riding");
                    if (how == "back") Back();
                    else Mode.FootController.TeleportTo(how == "teleport" ? new Vector3(-182f, .5f, -2f) : bus.BusWorldPosition + new Vector3(9f, .3f, 0f), Quaternion.identity);
                    yield return .5f; Look($"{m} {how} +0.5 s");
                    yield return 2f; Look($"{m} {how} +2.5 s");
                    if (bus.IsPlayerOnBus) { Back(); yield return 1f; Look($"{m} {how} then back"); }
                }
            yield return AbuseReset(_abuseHome);
            Time.timeScale = 4f;
            float still = 0f; Vector3 last = bus.BusWorldPosition;
            for (int i = 0; i < 30; i++)
            {
                yield return 5f;
                float went = Vector3.Distance(last, bus.BusWorldPosition); last = bus.BusWorldPosition;
                still = went < .5f ? still + 5f : 0f;
                Note($"bus at {last} moved {went:0.0} m {bus.BlockedBy}");
                if (still >= 10f && bus.Blocker != null) Note("  " + UnityEngine.Object.FindAnyObjectByType<AmbientTrafficManager>()?.WhyStanding(bus.Blocker.transform));
                if (still == 40f) Note("BUG: the bus stands still for 40 s");
            }
            Time.timeScale = 1f;
            Note("busleave complete");
        }

        private static IEnumerator Play_abuse()
        {
            yield return FishBoot();
            SaveData d = SaveManager.Instance.Data;
            var districts = (Array)typeof(MainMenuController).GetField("Districts", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            object far = districts.GetValue(1);
            Vector3 dest = (Vector3)far.GetType().GetField("SpawnPos").GetValue(far);
            float destYaw = (float)far.GetType().GetField("SpawnYaw").GetValue(far);
            string only = Environment.GetEnvironmentVariable("ABUSE_ONLY"); // e.g. "bus,gig"
            _abuse = AbuseCases().Where(c => string.IsNullOrEmpty(only) || only.Split(',').Any(o => c.Name.Contains(o))).ToList();
            Note($"{_abuse.Count} activities");
            // Isolate activity start-cost checks from unrelated ambient discovery / net-worth rewards.
            LandmarkDiscoverySystem discovery = UnityEngine.Object.FindAnyObjectByType<LandmarkDiscoverySystem>();
            bool discoveryEnabled = discovery != null && discovery.enabled;
            ProgressionGoalsRunner goals = UnityEngine.Object.FindAnyObjectByType<ProgressionGoalsRunner>();
            bool goalsEnabled = goals != null && goals.enabled;
            if (discovery != null) discovery.enabled = false;
            if (goals != null) goals.enabled = false;
            try
            {
            yield return AbuseReset(_abuseHome);
            d.money = 5000;
            yield return 4f;
            HashSet<string> calm = VisibleHud();
            foreach (AbuseCase c in _abuse)
            {
                _context = c.Name;
                Vector3 at = c.At ?? _abuseHome;
                Vector3 before;

                // 1. start and back out
                yield return AbuseReset(at);
                d.money = 5000;
                before = Mode.FootController.transform.position;
                c.Start(); yield return .3f;
                for (float t = 0f; t < 4f && !c.Active(); t += .3f) yield return .3f;
                if (!c.Active()) { Note("info: did not start: " + PlayerDiag(at)); continue; }
                if (5000 - d.money != c.Cost) Note($"BUG: start cost {5000 - d.money}, expected {c.Cost}");
                yield return 2f;
                FishShot("Abuse_" + string.Concat(c.Name.Where(char.IsLetterOrDigit)));
                int mid = d.money;
                c.Start(); yield return .6f;
                if (d.money < mid) Note($"BUG: starting twice charged {mid - d.money} again");
                if (c.Quit != null) c.Quit(); else for (int i = 0; i < 4 && c.Active(); i++) { Back(); yield return .7f; }
                yield return 1.2f;
                if (c.Active()) Note("BUG: Back / quit did not end it");
                if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return 1.5f; } // quitting a driving job leaves the player at the wheel, as it should
                yield return ExpectFree("after quitting");
                yield return 3.5f;
                foreach (string h in VisibleHud().Except(calm)) Note("left-over UI after quitting: " + h);

                // 2. start and leave by fast travel (phone/map TryValidateFastTravel + ExecuteFastTravelLanding;
                //    if map fast travel intentionally refuses an arena/tennis mode, also exercise menu TeleportFreeFromMenu)
                yield return AbuseReset(at); CameraNear("reset 2");
                d.money = 5000;
                c.Start(); yield return 2.5f;
                if (c.Active())
                {
                    bool travelled = false;
                    if (PhonePanelController.TryValidateFastTravel(dest, out string travelErr, out bool travelDriving, out Vector3 safeDest))
                    {
                        PhonePanelController.ExecuteFastTravelLanding(safeDest, dest, destYaw, travelDriving);
                        travelled = true;
                    }
                    else if (Mode.CurrentMode == ControlMode.ArenaSport || Mode.CurrentMode == ControlMode.Tennis)
                    {
                        // Phone map intentionally requires exiting live sports first; verify Pause Menu fast travel cleans up the match.
                        travelled = PhonePanelController.TeleportFreeFromMenu(dest, destYaw);
                        if (!travelled) Note($"BUG: menu fast travel failed after map refusal ({travelErr})");
                    }
                    else
                    {
                        Note($"BUG: fast travel unexpectedly refused: {travelErr}");
                    }

                    if (travelled)
                    {
                        yield return 2.5f;
                        float off = Vector3.Distance(Mode.ActiveWorldPosition, dest);
                        if (off > 15f) Note($"BUG: pulled back {off:0} m from the travel target");
                        if (c.Active() && !c.SurvivesTeleport) Note("BUG: still active after travelling away");
                        if (Mode.IsModalLocked) { Back(); yield return .7f; }
                        if (c.SurvivesTeleport && Mode.IsDriving) { Mode.TryExitVehicle(); yield return 1.5f; }
                        yield return ExpectFree("after travelling away");
                        foreach (string h in VisibleHud().Except(calm)) if (!c.SurvivesTeleport) Note("left-over UI after travelling: " + h);
                    }
                }
                else Note("info: did not restart: " + PlayerDiag(at));

                // 3. no money
                yield return AbuseReset(at); CameraNear("reset 3");
                d.money = 0;
                c.Start(); yield return 1f;
                if (d.money < 0) Note($"BUG: money went negative {d.money}");
                if (c.Cost > 0 && c.Active()) Note("BUG: started without money");
                yield return AbuseReset(_abuseHome); CameraNear("after no money");
                CheckSanity(); yield return .5f; CameraNear("after the sanity check");
            }

            _context = "two shifts";
            d.money = 5000;
            yield return AbuseReset(ValetParkingJob.StandPosition + new Vector3(0f, .2f, -1.2f));
            ValetParkingJob.Instance.StartShift(); yield return .5f;
            JobManager.Instance.TryStartJob(JobType.Taxi); yield return .5f;
            Expect(ValetParkingJob.Instance.IsShiftActive && !JobManager.Instance.HasActiveJob, "a second shift is refused");
            yield return AbuseReset(_abuseHome);
            Note("abuse complete");
            }
            finally
            {
                if (discovery != null) discovery.enabled = discoveryEnabled;
                if (goals != null) goals.enabled = goalsEnabled;
            }
        }
    }
}
#endif
