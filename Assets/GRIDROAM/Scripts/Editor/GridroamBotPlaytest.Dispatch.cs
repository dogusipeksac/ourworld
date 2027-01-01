#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode dispatch: plays the open-world careers update — courier route, roadside calls, moving job, career
    /// levels, the phone list and the daily living costs (rent + debt).
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator PlayDispatch()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            SaveData d = SaveManager.Instance.Data;
            d.hasVehicleKeys = true;
            Mode.OnStatusMessage += m => { if (m != null && (m.Contains("📦") || m.Contains("🔧") || m.Contains("🚚") || m.Contains("📞") || m.Contains("💸") || m.Contains("🏁") || m.Contains("✅") || m.Contains("⭐") || m.Contains("🏠"))) Note("status: " + m.Replace('\n', ' ')); };

            OpenWorldDispatchJobs jobs = OpenWorldDispatchJobs.Instance;
            if (jobs == null) { Note("BUG: OpenWorldDispatchJobs missing"); yield break; }
            if (LivingCostSystem.Instance == null) Note("BUG: LivingCostSystem missing");

            // ---- kiosks placement
            _context = "kiosks";
            foreach (string id in new[] { "dispatch_courier", "dispatch_roadside", "dispatch_moving" })
            {
                InteractableTrigger k = FindTrigger(id);
                if (k == null) { Note($"BUG: kiosk {id} missing"); continue; }
                Vector3 p = k.transform.position;
                var blockers = Physics.OverlapBox(p + Vector3.up * 0.6f, new Vector3(0.5f, 0.5f, 0.4f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => c != null && !c.transform.IsChildOf(k.transform) && c.bounds.size.x < 60f && c.bounds.size.z < 60f).Select(c => c.name).ToArray();
                Note($"kiosk {id} @ {p:F1}" + (blockers.Length > 0 ? $" — overlaps: {string.Join(", ", blockers)}" : ""));
                if (blockers.Length > 0) Note($"BUG: kiosk {id} overlaps geometry");
            }

            // ---- phone list
            _context = "phone list";
            var spots = ActivityDirectory.All;
            foreach (string id in new[] { "job_courier", "job_roadside", "job_moving", "job_valet", "job_pizza" })
            {
                ActivitySpot s = spots.FirstOrDefault(x => x.Id == id);
                if (string.IsNullOrEmpty(s.Id)) Note($"BUG: '{id}' missing from Para Kazan list");
                else Note($"list {id}: {s.NameTr} — {s.PayTr} @ {s.Position:F0}");
            }

            // ---- courier
            _context = "courier";
            yield return UseKiosk("dispatch_courier");
            if (jobs.Active != OpenWorldDispatchJobs.Kind.Courier) Note("BUG: courier shift did not start");
            else
            {
                int parcels0 = d.courierParcelsDelivered, money0 = d.money;
                for (int i = 0; i < 3 && jobs.Active == OpenWorldDispatchJobs.Kind.Courier; i++)
                {
                    _context = $"courier parcel {i + 1}";
                    Vector3 target = TargetPos(jobs);
                    yield return WalkInto(target);
                    yield return InteractWithStop($"parcel {i + 1}");
                }
                Note($"courier: parcels +{d.courierParcelsDelivered - parcels0}, money {money0}→{d.money}, active={jobs.Active}, {CareerSystem.Badge(CareerSystem.Courier)}");
                if (d.courierParcelsDelivered - parcels0 != 3) Note("BUG: courier did not deliver 3 parcels");
                if (jobs.Active != OpenWorldDispatchJobs.Kind.None) { Note("BUG: courier route did not end"); jobs.EndShift(false); }
            }

            // ---- roadside spots sanity (all of them)
            _context = "roadside spots";
            FieldInfo spotsField = typeof(OpenWorldDispatchJobs).GetField("RoadsideSpots", BindingFlags.Static | BindingFlags.NonPublic);
            var spotArr = spotsField?.GetValue(null) as System.Array;
            if (spotArr != null)
            {
                foreach (object o in spotArr)
                {
                    var t = ((Vector3 pos, float yaw))o;
                    bool ground = Physics.Raycast(t.pos + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 9f, ~0, QueryTriggerInteraction.Ignore);
                    Vector3 clear = SedanVehicleController.FindClearSpot(null, t.pos, Quaternion.Euler(0f, t.yaw, 0f));
                    float moved = Vector3.Distance(Flat(clear), Flat(t.pos));
                    string line = $"spot {t.pos:F0}: ground={(ground ? hit.collider.name : "none")} y={(ground ? hit.point.y : 0f):F2} normalY={(ground ? hit.normal.y : 0f):F2} clearShift={moved:F1}m";
                    Note(line);
                    if (!ground || hit.normal.y < 0.95f || Mathf.Abs(hit.point.y) > 0.6f) Note($"BUG: roadside spot {t.pos:F0} is not flat road ({line})");
                    if (moved < 0.01f && Physics.OverlapBox(t.pos + Vector3.up * 0.85f, new Vector3(1.15f, 0.65f, 2.5f), Quaternion.Euler(0f, t.yaw, 0f), ~0, QueryTriggerInteraction.Ignore)
                            .Any(c => c.bounds.size.x < 60f && c.bounds.size.z < 60f))
                        Note($"BUG: roadside spot {t.pos:F0} is blocked and no clear spot nearby");
                }
            }

            // ---- roadside: two calls
            _context = "roadside";
            yield return UseKiosk("dispatch_roadside");
            if (jobs.Active != OpenWorldDispatchJobs.Kind.Roadside) Note("BUG: roadside shift did not start");
            else
            {
                int fixed0 = d.roadsideCarsFixed;
                SedanVehicleController prevBroken = null;
                for (int call = 1; call <= 2; call++)
                {
                    _context = $"roadside call {call}";
                    SedanVehicleController broken = null;
                    for (int i = 0; i < 20 && broken == null; i++)
                    {
                        broken = Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude)
                            .FirstOrDefault(c => c.name == "RoadsideBrokenCar" && c != prevBroken);
                        if (broken == null) yield return 1f;
                    }
                    if (broken == null) { Note($"BUG: no broken car for call {call}"); break; }
                    prevBroken = broken;
                    yield return 2f;
                    if (broken == null) { Note($"BUG: broken car for call {call} disappeared before inspection"); break; }
                    Note($"call {call}: car @ {broken.transform.position:F1} tilt={Vector3.Angle(broken.transform.up, Vector3.up):F0}°");
                    if (Vector3.Angle(broken.transform.up, Vector3.up) > 20f) Note("BUG: broken car spawned tilted/flipped");
                    yield return WalkInto(TargetPos(jobs));
                    int before = d.money;
                    yield return InteractWithStop($"fix {call}");
                    for (int w = 0; w < 24 && d.money == before; w++) yield return 1f; // the owner pays when the repair is done
                    Note($"call {call}: money +{d.money - before}, fixed total {d.roadsideCarsFixed - fixed0}");
                    if (d.money - before < 100) Note($"BUG: roadside fix {call} paid {d.money - before} ₺");
                }
                yield return UseKiosk("dispatch_roadside");
                if (jobs.Active != OpenWorldDispatchJobs.Kind.None) { Note("BUG: roadside shift did not end at kiosk"); jobs.EndShift(false); }
                if (Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude).Any(c => c.name == "RoadsideBrokenCar"))
                    Note("BUG: broken car left behind after shift end");
            }

            // ---- moving
            _context = "moving";
            yield return UseKiosk("dispatch_moving");
            if (jobs.Active != OpenWorldDispatchJobs.Kind.Moving) Note("BUG: moving job did not start");
            else
            {
                int moves0 = d.movingJobsDone, money0 = d.money;
                yield return WalkInto(TargetPos(jobs));
                for (int i = 0; i < 3; i++) yield return InteractWithStop($"load {i + 1}");
                Vector3 dest = TargetPos(jobs);
                // on foot first: must be refused
                yield return WalkInto(dest);
                yield return InteractWithStop("unload on foot (should refuse)");
                if (d.movingJobsDone != moves0) Note("BUG: moving job accepted boxes carried on foot");
                // now by car
                yield return EnsureDriving();
                if (Mode.CurrentVehicle != null)
                {
                    Vector3 near = SedanVehicleController.FindClearSpot(Mode.CurrentVehicle, dest + (Mode.ActiveWorldPosition - dest).normalized * 9f, Mode.CurrentVehicle.transform.rotation);
                    Mode.CurrentVehicle.TeleportAndReset(near + Vector3.up * 0.3f, Mode.CurrentVehicle.transform.rotation);
                    yield return 2f;
                    Mode.TryExitVehicle();
                    yield return 1.5f;
                }
                yield return WalkInto(dest);
                for (int i = 0; i < 3 && jobs.Active == OpenWorldDispatchJobs.Kind.Moving; i++) yield return InteractWithStop($"unload {i + 1}");
                Note($"moving: done +{d.movingJobsDone - moves0}, money {money0}→{d.money}, active={jobs.Active}, {CareerSystem.Badge(CareerSystem.Moving)}");
                if (d.movingJobsDone - moves0 != 1) Note("BUG: moving job did not complete");
                if (jobs.Active != OpenWorldDispatchJobs.Kind.None) jobs.EndShift(false);
            }

            // ---- career math
            _context = "career";
            foreach (string id in CareerSystem.AllIds)
                if (CareerSystem.Xp(id) > 0) Note($"career {id}: xp={CareerSystem.Xp(id)} jobs={CareerSystem.JobsDone(id)} {CareerSystem.Badge(id)}");
            int lvBefore = CareerSystem.Level(CareerSystem.Taxi);
            CareerSystem.AddXp(CareerSystem.Taxi, 3000, countsAsJob: false);
            yield return 1f;
            Note($"taxi level {lvBefore}→{CareerSystem.Level(CareerSystem.Taxi)} mult={CareerSystem.PayMult(CareerSystem.Taxi):F2}");
            if (CareerSystem.Level(CareerSystem.Taxi) <= lvBefore) Note("BUG: career XP did not raise the level");

            // ---- living costs
            _context = "living costs";
            DayNightCycle clock = DayNightCycle.Instance;
            if (clock == null) Note("BUG: no DayNightCycle");
            else
            {
                d.totalPlayTimeSeconds = Mathf.Max(d.totalPlayTimeSeconds, 3600f);
                d.lastLivingCostDay = -1;
                d.livingCostDebt = 0;
                d.money = 2000;
                int cost = LivingCostSystem.DailyCost();
                clock.SetTimeOfDay(7.97f);
                yield return 4f;
                Note($"rent day: money 2000→{d.money} (cost {cost}), debt {d.livingCostDebt}, hour {clock.CurrentHour:F2}");
                if (d.money != 2000 - cost) Note($"BUG: rent charge wrong (expected {2000 - cost})");

                // broke player → debt, then auto-pay
                d.gameDayCount++;
                d.money = 50;
                clock.SetTimeOfDay(7.97f);
                yield return 4f;
                Note($"broke day: money {d.money}, debt {d.livingCostDebt} (expected {cost - 50})");
                if (d.livingCostDebt != cost - 50 || d.money != 0) Note("BUG: debt not recorded correctly");
                SaveManager.Instance.AddMoney(500);
                yield return 12f;
                Note($"after +500: money {d.money}, debt {d.livingCostDebt}");
                if (d.livingCostDebt != 0) Note("BUG: rent debt was not auto-paid");

                // same day must not charge twice
                int m2 = d.money;
                clock.SetTimeOfDay(7.97f);
                yield return 4f;
                if (d.money != m2) Note("BUG: rent charged twice on the same day");
            }
            Note("dispatch bot done");
        }

        private static InteractableTrigger FindTrigger(string id) =>
            Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude).FirstOrDefault(t => t.InteractableId == id && t.enabled);

        private static Vector3 TargetPos(OpenWorldDispatchJobs jobs)
        {
            FieldInfo f = typeof(OpenWorldDispatchJobs).GetField("_targetPos", BindingFlags.Instance | BindingFlags.NonPublic);
            return f != null ? (Vector3)f.GetValue(jobs) : Vector3.zero;
        }

        private static IEnumerator UseKiosk(string id)
        {
            if (Mode.CurrentMode != ControlMode.OnFoot) { Mode.TryExitVehicle(); yield return 1.5f; }
            InteractableTrigger k = FindTrigger(id);
            if (k == null) { Note($"BUG: kiosk {id} missing"); yield break; }
            if (!OpenWorldDispatchJobs.IsBusy)
            {
                yield return CloseEverything(); // a neighbour's chat from the kiosk before may still be open
            }
            else if (Mode.IsModalLocked && MainMenuController.Instance != null)
            {
                InvokePrivate(MainMenuController.Instance, "HandleEscapePressed");
                yield return 0.3f;
            }
            yield return WalkInto(k.transform.position + (Mode.ActiveWorldPosition - k.transform.position).normalized * 1.4f);
            Vector3 face = k.transform.position - Mode.ActiveWorldPosition; face.y = 0f;
            if (Mode.CurrentMode == ControlMode.OnFoot && face.sqrMagnitude > 0.01f) Mode.FootController.transform.rotation = Quaternion.LookRotation(face);
            Mode.RefreshInteractablesCache();
            yield return 0.8f;
            if (Mode.NearestInteractable != k)
            {
                Vector3 pp = Mode.ActiveWorldPosition, kp = k.transform.position;
                string los = Physics.Linecast(pp + Vector3.up * 1.15f, kp + Vector3.up * 0.85f, out RaycastHit h, ~0, QueryTriggerInteraction.Ignore) ? $"{h.collider.name}@{h.point:F1}" : "clear";
                Note($"BUG: kiosk {id} is not the interact prompt (nearest={Mode.NearestInteractable?.InteractableId ?? "none"}) player={pp:F2} kiosk={kp:F2} dist={Vector3.Distance(pp, kp):F2} los={los} mode={Mode.CurrentMode} modal={Mode.IsModalLocked} on={k.isActiveAndEnabled} r={k.InteractionRadius}");
                Vector3 a = pp + Vector3.up * 1.15f, b = kp + Vector3.up * 0.85f;
                foreach (RaycastHit x in Physics.RaycastAll(a, b - a, Vector3.Distance(a, b), ~0, QueryTriggerInteraction.Ignore))
                    Note($"  between: {x.collider.name} under {x.transform.parent?.name} own={x.transform.IsChildOf(k.transform)} {x.collider.bounds}");
            }
            var mm = OurWorld.Missions.MissionManager.Instance;
            string last = null;
            System.Action<string> grab = m => last = m;
            Mode.OnStatusMessage += grab;
            Hub.TriggerTouchInteract();
            yield return 0.5f;
            if (SimulationHostDialoguePanel.IsDialogueOpen)
            {
                SimulationHostDialoguePanel.Instance.SelectChoice(0);
                yield return 0.4f;
                if (SimulationHostDialoguePanel.IsDialogueOpen)
                {
                    SimulationHostDialoguePanel.Instance.SelectChoice(0);
                }
            }
            yield return 1.5f;
            if (last != null && last.Contains("tekrar bas") && OpenWorldDispatchJobs.Instance?.Active == OpenWorldDispatchJobs.Kind.None)
            {
                Note($"kiosk {id}: confirm prompt → '{last}'");
                Hub.TriggerTouchInteract();
                yield return 2f;
            }
            Mode.OnStatusMessage -= grab;
            Note($"kiosk {id}: active={OpenWorldDispatchJobs.Instance?.Active} freeRoam={mm?.IsInFreeRoam} failed={mm?.IsFailed} dlg={mm?.IsDialoguePlaying} job={OurWorld.Jobs.JobManager.Instance?.HasActiveJob} last='{last}'");
        }

        private static IEnumerator InteractWithStop(string what)
        {
            if (Mode.CurrentMode != ControlMode.OnFoot) { Mode.TryExitVehicle(); yield return 1.5f; }
            Mode.RefreshInteractablesCache();
            yield return 0.6f;
            InteractableTrigger stop = FindTrigger("dispatch_stop");
            if (stop == null) { Note($"BUG: no stop trigger for {what}"); yield break; }
            if (Mode.NearestInteractable != stop)
                Note($"BUG: {what}: stop is not the interact prompt (nearest={Mode.NearestInteractable?.InteractableId ?? "none"}, dist={Vector3.Distance(Mode.ActiveWorldPosition, stop.transform.position):F1})");
            Hub.TriggerTouchInteract();
            yield return 1.2f;
        }
    }
}
#endif
