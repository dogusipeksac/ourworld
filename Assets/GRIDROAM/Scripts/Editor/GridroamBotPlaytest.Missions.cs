#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Mission bot: starts every mission in the catalog and plays each step the way a player would (walk/drive into
    /// zones, talk to NPCs, enter/exit the car, tail, fight, evade police, swim, ride, sneak). A step that does not
    /// complete within its budget is reported with full state and force-completed so the rest of the chain is still
    /// tested. Mission failures are reported and retried once.
    /// -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch -botMode missions [-botMissionFilter sb0]
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private const float StepBudgetSeconds = 75f;

        private static string _lastFailReason;
        private static readonly List<string> MissionSummary = new List<string>();
        private static readonly HashSet<string> CompletedThisRun = new HashSet<string>();

        private static MissionManager MM => MissionManager.Instance;

        private static IEnumerator PlayMissions()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            if (Mode == null || Hub == null || MM == null || MM.Catalog == null)
            {
                Note("FATAL: PlayerModeController/InputHub/MissionManager missing");
                yield break;
            }
            yield return CloseEverything();

            Mode.OnStatusMessage += msg =>
            {
                if (msg != null && (msg.Contains("🚨") || msg.IndexOf("polis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    msg.IndexOf("police", StringComparison.OrdinalIgnoreCase) >= 0 || msg.Contains("★")))
                    Note("status: " + msg.Replace('\n', ' '));
            };
            if (PlayerNeedsController.Instance != null)
                PlayerNeedsController.Instance.OnHealthChanged += (hp, delta) => { if (delta < 0f) _hitLog.Add($"{delta:F0}->{hp:F0}"); };
            MM.OnMissionCompleted += m => { if (m != null) CompletedThisRun.Add(m.missionId); };
            MM.OnMissionFailed += r => { _lastFailReason = r; Note("MISSION FAILED: " + r + " | " + FightDiag() + " | " + PlayerDiag(Mode.ActiveWorldPosition)); };
            if (SaveManager.Instance != null) SaveManager.Instance.Data.hasVehicleKeys = true;

            string filter = Arg("-botMissionFilter", "");
            List<MissionData> missions = MM.Catalog.missions.Where(m => m != null &&
                (filter == "" || filter.Split(',').Any(f => f.Length > 0 && m.missionId.Contains(f)))).ToList();
            Note($"missions in catalog={MM.Catalog.missions.Count} playing={missions.Count}: " + string.Join(",", missions.Select(m => m.missionId)));

            foreach (MissionData mission in missions)
            {
                yield return PlayOneMission(mission);
            }

            _context = "summary";
            foreach (string line in MissionSummary) Note(line);
        }

        private static IEnumerator PlayOneMission(MissionData mission)
        {
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                _context = $"{mission.missionId} (try {attempt})";
                yield return CloseEverything();
                if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return 1f; }
                PoliceWantedSystem.Instance?.ClearWantedQuietly();
                _lastFailReason = null;

                if (!MM.JumpToMissionById(mission.missionId))
                {
                    MissionSummary.Add($"{mission.missionId}: BUG could not start (JumpToMissionById=false)");
                    yield break;
                }
                yield return 1.5f;

                int forced = 0;
                double missionStart = EditorApplication.timeSinceStartup;
                while (MM.ActiveMission == mission && !MM.IsFailed)
                {
                    MissionStepData step = MM.CurrentStep;
                    if (step == null) { yield return 0.5f; continue; }
                    int stepNo = MM.CurrentStepNumber;
                    _context = $"{mission.missionId} step {stepNo}/{MM.ActiveMissionStepCount} {step.stepType} '{step.targetAnchorId}'";

                    yield return PlayStep(step);

                    // wait for this step to advance (dialogues are advanced / choices picked meanwhile)
                    double until = EditorApplication.timeSinceStartup + StepBudgetSeconds;
                    while (EditorApplication.timeSinceStartup < until && MM.ActiveMission == mission && !MM.IsFailed &&
                           MM.CurrentStepNumber == stepNo)
                    {
                        yield return DriveDialogue();
                        yield return KeepStepAlive(step);
                        yield return 0.5f;
                    }

                    if (MM.ActiveMission == mission && !MM.IsFailed && MM.CurrentStepNumber == stepNo)
                    {
                        Note($"BUG: step did not complete in {StepBudgetSeconds}s — {DescribeStep(step)} | {PlayerDiag(Mode.ActiveWorldPosition)}");
                        forced++;
                        ForceCompleteStep(step);
                        yield return 1f;
                    }
                }

                // let the completion dialogue / banner run
                for (int i = 0; i < 20 && MM.IsDialoguePlaying; i++) yield return DriveDialogue();

                double took = EditorApplication.timeSinceStartup - missionStart;
                bool completed = CompletedThisRun.Contains(mission.missionId);
                if (MM.IsFailed || _lastFailReason != null)
                {
                    MissionSummary.Add($"{mission.missionId}: FAILED try {attempt} ({_lastFailReason}) after {took:F0}s");
                    MM.CancelActiveMission(notifyToast: false);
                    yield return 1f;
                    continue;
                }
                MissionSummary.Add($"{mission.missionId}: {(completed ? "COMPLETED" : "ENDED-NOT-MARKED-COMPLETE")} in {took:F0}s forcedSteps={forced}");
                if (!completed) Note($"BUG: {mission.missionId} left the mission without being marked completed");
                yield return 1f;
                yield break;
            }
        }

        private static string DescribeStep(MissionStepData s)
        {
            WorldAnchor a = MM.CurrentTargetAnchor;
            string anchor = a != null ? $"anchor@{a.transform.position:F1} r={(s.triggerRadius > 0 ? s.triggerRadius : a.DefaultRadius):F1}" : "anchor=MISSING";
            return $"{s.stepType} target='{s.targetAnchorId}' {anchor} reqVeh={s.requiresVehicle} reqFoot={s.requiresOnFoot} " +
                   $"timer={(MM.HasActiveTimer ? MM.RemainingTime.ToString("F0") : "-")} wanted={PoliceWantedSystem.Instance?.WantedLevel}";
        }

        private static void ForceCompleteStep(MissionStepData step)
        {
            MethodInfo m = typeof(MissionManager).GetMethod("CompleteCurrentStep", BindingFlags.Instance | BindingFlags.NonPublic);
            m?.Invoke(MM, new object[] { step });
        }

        private static IEnumerator DriveDialogue()
        {
            if (!MM.IsDialoguePlaying) yield break;
            foreach (UnityEngine.UI.Button b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (b != null && b.isActiveAndEnabled && b.name == "DialogueChoice_1") { Note("picked dialogue choice 1"); b.onClick.Invoke(); yield return 0.4f; yield break; }
            Hub.TriggerTouchContinueDialogue();
            yield return 0.35f;
        }

        // ------------------------------------------------------------------ per step-type play
        private static IEnumerator PlayStep(MissionStepData step)
        {
            for (int i = 0; i < 30 && MM.IsDialoguePlaying; i++) yield return DriveDialogue();
            WorldAnchor anchor = MM.CurrentTargetAnchor;

            switch (step.stepType)
            {
                case MissionStepType.ReachLocation:
                case MissionStepType.DeliverToZone:
                    if (anchor == null) { Note("BUG: target anchor missing — " + DescribeStep(step)); yield break; }
                    if (step.requiresVehicle) yield return DriveInto(anchor.transform.position);
                    else
                    {
                        if (Mode.IsDriving && step.requiresOnFoot) { Mode.TryExitVehicle(); yield return 1.2f; }
                        if (Mode.IsDriving) yield return DriveInto(anchor.transform.position);
                        else yield return WalkInto(anchor.transform.position);
                    }
                    break;

                case MissionStepType.StealthReach:
                    if (anchor == null) { Note("BUG: target anchor missing — " + DescribeStep(step)); yield break; }
                    yield return EnsureOnFoot();
                    yield return WalkInto(anchor.transform.position);
                    if (!Mode.FootController.IsCrouching) Mode.FootController.ToggleCrouchOrSlide();
                    yield return 1f;
                    break;

                case MissionStepType.TalkToNpc:
                case MissionStepType.InspectTarget:
                    yield return InteractWithStepTarget(step);
                    break;

                case MissionStepType.EnterVehicle:
                    yield return EnterStepVehicle(anchor);
                    break;

                case MissionStepType.ExitVehicle:
                    if (Mode.IsDriving) Hub.TriggerTouchExitVehicle();
                    else Note("info: ExitVehicle step while already on foot — " + DescribeStep(step));
                    yield return 1.5f;
                    break;

                case MissionStepType.TailVehicle:
                    yield return EnsureDriving();
                    break; // KeepStepAlive keeps the car in the tail window

                case MissionStepType.SwimAtPool:
                    if (anchor == null) { Note("BUG: target anchor missing — " + DescribeStep(step)); yield break; }
                    yield return EnsureOnFoot();
                    Mode.FootController.TeleportTo(anchor.transform.position + Vector3.up * 0.4f, Quaternion.identity);
                    yield return 2f;
                    if (!Mode.FootController.IsSwimming) Note($"BUG: not swimming at pool anchor {anchor.transform.position:F1}");
                    break;

                case MissionStepType.RideTwoWheeler:
                    yield return RideNearestTwoWheeler(anchor);
                    break;

                case MissionStepType.DefeatHostiles:
                    // A player stands up and goes straight at the thugs (FightNearestHostile closes the distance).
                    yield return EnsureOnFoot();
                    if (Mode.FootController.IsCrouching) Mode.FootController.ToggleCrouchOrSlide();
                    yield return FightNearestHostile();
                    break; // KeepStepAlive keeps fighting

                case MissionStepType.EvadePolice:
                    break; // KeepStepAlive hides

                case MissionStepType.PlaySportMatch:
                    // The bot cannot play the sport itself: report the win the arena would report.
                    Note($"SIMULATED: sport match '{step.targetAnchorId}' win (bot can't play sports)");
                    SportMatchEvents.NotifyMatchFinished(step.targetAnchorId, true);
                    yield return 1f;
                    break;
            }
        }

        private static IEnumerator KeepStepAlive(MissionStepData step)
        {
            switch (step.stepType)
            {
                case MissionStepType.TailVehicle:
                {
                    WorldAnchor a = MM.CurrentTargetAnchor;
                    if (a == null || Mode.CurrentVehicle == null) yield break;
                    float keep = Mathf.Lerp(step.tailMinDistance, step.tailMaxDistance, 0.4f);
                    Transform t = a.transform;
                    Vector3 behind = t.position - t.forward * keep;
                    behind.y = t.position.y + 0.3f;
                    Mode.CurrentVehicle.TeleportAndReset(behind, Quaternion.LookRotation(t.forward, Vector3.up));
                    break;
                }
                case MissionStepType.DefeatHostiles:
                    yield return FightNearestHostile();
                    break;
                case MissionStepType.EvadePolice:
                    yield return HideFromPolice();
                    break;
                case MissionStepType.ReachLocation:
                case MissionStepType.DeliverToZone:
                case MissionStepType.StealthReach:
                    if (PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted && step.requiresClearWanted)
                        yield return HideFromPolice();
                    else
                        yield return ReapproachZoneIfNeeded(step);
                    break;
            }
        }

        // ------------------------------------------------------------------ movement helpers
        private static Vector3 Ground(Vector3 p)
        {
            Vector3 from = new Vector3(p.x, p.y + 1.6f, p.z);
            return Physics.Raycast(from, Vector3.down, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore) ? h.point + Vector3.up * 0.1f : p + Vector3.up * 0.2f;
        }

        private static IEnumerator EnsureOnFoot()
        {
            if (Mode.CurrentMode == ControlMode.OnFoot) yield break;
            if (Mode.IsDriving) Mode.TryExitVehicle(); else Hub.TriggerTouchInteract();
            yield return 1.2f;
            if (Mode.CurrentMode != ControlMode.OnFoot) { Mode.SetOnFootMode(true); yield return 0.3f; }
        }

        private static IEnumerator EnsureDriving()
        {
            if (Mode.IsDriving) yield break;
            SedanVehicleController car = Mode.PlayerSedan;
            if (car == null) { Note("BUG: no player sedan for a driving step"); yield break; }
            Mode.FootController.TeleportTo(Ground(car.transform.position + car.transform.right * 2.4f), Quaternion.identity);
            yield return 0.6f;
            Mode.TryEnterVehicle(car, true);
            yield return 1.5f;
            if (!Mode.IsDriving) Note($"BUG: could not enter player sedan for driving step (keys={Mode.HasVehicleKeys})");
        }

        /// <summary>Stand a few metres outside the zone and walk in with the joystick (tests that the zone is reachable on foot).</summary>
        private static IEnumerator WalkInto(Vector3 target)
        {
            Vector3 p = Mode.ActiveWorldPosition;
            Vector3 dir = p - target; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
            Vector3 start = Ground(target + dir.normalized * 4f);
            Mode.FootController.TeleportTo(start, Quaternion.LookRotation(-dir.normalized));
            yield return 0.4f;
            double end = EditorApplication.timeSinceStartup + 5.0;
            while (EditorApplication.timeSinceStartup < end)
            {
                Vector3 to = target - Mode.ActiveWorldPosition; to.y = 0f;
                if (to.magnitude < 0.8f) break;
                Camera cam = Camera.main;
                Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 d = to.normalized;
                Hub.SetTouchMove(new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, fwd)));
                yield return 0.1f;
            }
            Hub.SetTouchMove(Vector2.zero);
            Vector3 left = target - Mode.ActiveWorldPosition; left.y = 0f;
            if (left.magnitude > 2.5f)
            {
                Note($"info: could not walk the last 4m into zone at {target:F1} (blocked {left.magnitude:F1}m short) — teleporting in");
                Mode.FootController.TeleportTo(Ground(target), Mode.FootController.transform.rotation);
                yield return 0.5f;
            }
        }

        private static IEnumerator DriveInto(Vector3 target)
        {
            yield return EnsureDriving();
            if (!Mode.IsDriving) yield break;
            Vector3 dir = Mode.ActiveWorldPosition - target; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
            Vector3 start = Ground(target + dir.normalized * 14f);
            SedanVehicleController car = Mode.CurrentVehicle;
            Rigidbody crb = car.GetComponent<Rigidbody>();
            car.TeleportAndReset(start, Quaternion.LookRotation(-dir.normalized));
            var trace = new StringBuilder();
            trace.Append($"car={car.name} isPlayerSedan={car == Mode.PlayerSedan} kinematic={crb?.isKinematic} interp={crb?.interpolation} parent={car.transform.parent?.name} | ");
            for (int f = 0; f < 8; f++)
            {
                trace.Append($"f{Time.frameCount}:{car.transform.position:F0}/rb{crb?.position:F0} ");
                yield return null;
            }
            yield return 0.4f;
            float off = Vector3.Distance(Mode.CurrentVehicle.transform.position, start);
            if (off > 5f) Note("TRACE " + trace);
            if (off > 5f)
                Note($"BUG: SedanVehicleController.TeleportAndReset did not stick — car is {off:F1}m from where it was put " +
                     $"(put {start:F1}, now {Mode.CurrentVehicle.transform.position:F1}, rbPos {Mode.CurrentVehicle.GetComponent<Rigidbody>()?.position:F1})");
            Hub.SetTouchGas(true);
            double end = EditorApplication.timeSinceStartup + 6.0;
            while (EditorApplication.timeSinceStartup < end)
            {
                Vector3 to = target - Mode.ActiveWorldPosition; to.y = 0f;
                if (to.magnitude < 2.5f) break;
                float side = Vector3.SignedAngle(Mode.CurrentVehicle.transform.forward, to, Vector3.up);
                Hub.SetTouchSteerLeft(side < -6f);
                Hub.SetTouchSteerRight(side > 6f);
                yield return 0.1f;
            }
            Hub.ClearDrivingTouchInputs();
            Hub.SetTouchBrake(true);
            yield return 1.2f;
            Hub.ClearDrivingTouchInputs();
            Vector3 left = target - Mode.ActiveWorldPosition; left.y = 0f;
            if (left.magnitude > 4f)
            {
                Note($"info: could not drive the last 14m into zone at {target:F1} ({left.magnitude:F1}m short) — teleporting in");
                Mode.CurrentVehicle.TeleportAndReset(Ground(target), Mode.CurrentVehicle.transform.rotation);
                yield return 0.8f;
            }
        }

        private static InteractableTrigger FindTrigger(string id, Vector3 near)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(t => t != null && string.Equals(t.InteractableId, id, StringComparison.OrdinalIgnoreCase))
                .OrderBy(t => (t.transform.position - near).sqrMagnitude)
                .FirstOrDefault();
        }

        private static IEnumerator InteractWithStepTarget(MissionStepData step)
        {
            yield return EnsureOnFoot();
            WorldAnchor a = MM.CurrentTargetAnchor;
            Vector3 near = a != null ? a.transform.position : Mode.ActiveWorldPosition;
            InteractableTrigger trig = FindTrigger(step.targetAnchorId, near);
            if (trig == null)
            {
                Note($"BUG: no active InteractableTrigger with id '{step.targetAnchorId}' for {step.stepType} — player can never complete it | {DescribeStep(step)}");
                yield break;
            }
            if (!trig.enabled) Note($"BUG: step target trigger '{trig.InteractableId}' is disabled");

            yield return WalkInto(trig.transform.position);
            Mode.RefreshInteractablesCache();
            yield return 0.6f;
            for (int tries = 0; tries < 4; tries++)
            {
                if (Mode.NearestInteractable == trig) break;
                // try another side
                Vector3 off = Quaternion.Euler(0f, 90f * (tries + 1), 0f) * Vector3.forward * Mathf.Min(1.4f, trig.InteractionRadius * 0.6f);
                Vector3 stand = Ground(trig.transform.position + off);
                Mode.FootController.TeleportTo(stand, Quaternion.LookRotation(-off.normalized));
                yield return 0.6f;
            }
            if (Mode.NearestInteractable != trig)
            {
                InteractableTrigger got = Mode.NearestInteractable;
                Vector3 pp = Mode.FootController.transform.position;
                Vector3 probe = trig.transform.position + Vector3.up * (trig.Kind == InteractableKind.ShopItem ? 0.12f : 0.85f);
                string los = Physics.Linecast(pp + Vector3.up * 1.15f, probe, out RaycastHit lh, ~0, QueryTriggerInteraction.Ignore)
                    ? $"LOS blocked by '{lh.collider.name}' (parent '{lh.collider.transform.parent?.name}') at {lh.point:F2}" : "LOS clear";
                string other = got != null ? $"{got.InteractableId}({got.Kind}) d={Vector3.Distance(pp, got.transform.position):F2}" : "none";
                Note($"DIAG target d={Vector3.Distance(pp, trig.transform.position):F2} dy={trig.transform.position.y - pp.y:F2} {los}; winner={other}");
                Note($"BUG: mission target '{trig.InteractableId}' ({trig.Kind}) never becomes the interact prompt from any side " +
                     $"(nearest={(got != null ? got.InteractableId : "none")}) @ {trig.transform.position:F1} r={trig.InteractionRadius:F1}");
                MM.TryTriggerStepInteraction(trig);
                yield return 1f;
                yield break;
            }
            Hub.TriggerTouchInteract();
            yield return 1.2f;
        }

        private static IEnumerator EnterStepVehicle(WorldAnchor anchor)
        {
            yield return EnsureOnFoot();
            Vector3 near = anchor != null ? anchor.transform.position : Mode.ActiveWorldPosition;
            SedanVehicleController car = UnityEngine.Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .OrderBy(c => (c.transform.position - near).sqrMagnitude).FirstOrDefault();
            if (car == null) { Note("BUG: no vehicle for EnterVehicle step"); yield break; }
            if ((car.transform.position - near).sqrMagnitude > 15f * 15f) Note($"info: nearest car to EnterVehicle anchor is {(car.transform.position - near).magnitude:F0}m away");
            Mode.FootController.TeleportTo(Ground(car.transform.position + car.transform.right * 2.2f), Quaternion.LookRotation(-car.transform.right));
            Mode.RefreshInteractablesCache();
            yield return 0.8f;
            if (Mode.NearestInteractable != null && (Mode.NearestInteractable.Kind == InteractableKind.PlayerVehicle || Mode.NearestInteractable.Kind == InteractableKind.TownVehicle))
                Hub.TriggerTouchInteract();
            else
            {
                Note($"info: no vehicle prompt next to car '{car.name}' (nearest={Mode.NearestInteractable?.InteractableId ?? "none"}) — entering directly");
                Mode.TryEnterVehicle(car, true);
            }
            yield return 1.5f;
            if (!Mode.IsDriving) Note($"BUG: could not enter '{car.name}' for EnterVehicle step (keys={Mode.HasVehicleKeys})");
        }

        private static IEnumerator RideNearestTwoWheeler(WorldAnchor anchor)
        {
            yield return EnsureOnFoot();
            Vector3 near = anchor != null ? anchor.transform.position : Mode.ActiveWorldPosition;
            InteractableTrigger bike = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(t => t.enabled && (t.Kind == InteractableKind.Bicycle || t.Kind == InteractableKind.Motorcycle))
                .OrderBy(t => (t.transform.position - near).sqrMagnitude).FirstOrDefault();
            if (bike == null) { Note("BUG: no bicycle/motorcycle in the world for RideTwoWheeler"); yield break; }
            yield return WalkInto(bike.transform.position);
            Mode.RefreshInteractablesCache();
            yield return 0.6f;
            if (Mode.NearestInteractable == bike) Hub.TriggerTouchInteract();
            else { Note($"info: bike '{bike.InteractableId}' not the nearest prompt (nearest={Mode.NearestInteractable?.InteractableId ?? "none"})"); MM.TryTriggerStepInteraction(bike); Hub.TriggerTouchInteract(); }
            yield return 1.5f;
        }

        private static int _fightRounds;
        private static readonly List<string> _hitLog = new List<string>();

        private static string FightDiag()
        {
            var sb = new StringBuilder();
            sb.Append($"hp={PlayerNeedsController.Instance?.Health:F0} wanted={PoliceWantedSystem.Instance?.WantedLevel} crouch={Mode.FootController?.IsCrouching} ");
            FieldInfo f = typeof(ChapterSevenEightStoryExpansion).GetField("_activeHostiles", BindingFlags.Instance | BindingFlags.NonPublic);
            if (ChapterSevenEightStoryExpansion.Instance != null && f?.GetValue(ChapterSevenEightStoryExpansion.Instance) is IList list)
                foreach (object h in list)
                {
                    if (h == null) continue;
                    Type t = h.GetType();
                    GameObject root = t.GetField("Root")?.GetValue(h) as GameObject;
                    sb.Append($"[{t.GetField("DisplayName")?.GetValue(h)} hp={t.GetField("Health")?.GetValue(h)} def={t.GetField("Defeated")?.GetValue(h)} d={(root != null ? Vector3.Distance(root.transform.position, Mode.ActiveWorldPosition).ToString("F1") : "-")}]");
                }
            sb.Append(" hits: " + string.Join(", ", _hitLog.Skip(Math.Max(0, _hitLog.Count - 12))));
            _hitLog.Clear();
            return sb.ToString();
        }

        private static IEnumerator FightNearestHostile()
        {
            ChapterSevenEightStoryExpansion ch = ChapterSevenEightStoryExpansion.Instance;
            if (ch == null) yield break;
            FieldInfo f = typeof(ChapterSevenEightStoryExpansion).GetField("_activeHostiles", BindingFlags.Instance | BindingFlags.NonPublic);
            if (!(f?.GetValue(ch) is IList list) || list.Count == 0) yield break;
            Transform target = null;
            foreach (object h in list)
            {
                if (h == null) continue;
                Type ht = h.GetType();
                bool defeated = (bool)(ht.GetField("Defeated")?.GetValue(h) ?? true);
                GameObject root = ht.GetField("Root")?.GetValue(h) as GameObject;
                if (!defeated && root != null) { target = root.transform; break; }
            }
            if (target == null) yield break;
            if (Mode.CurrentMode != ControlMode.OnFoot) yield return EnsureOnFoot();
            Vector3 toMe = Mode.ActiveWorldPosition - target.position; toMe.y = 0f;
            Vector3 n = toMe.sqrMagnitude > 0.01f ? toMe.normalized : Vector3.forward;
            if (toMe.magnitude > 1.6f)
            {
                Mode.FootController.TeleportTo(Ground(target.position + n * 1.1f), Quaternion.LookRotation(-n));
                yield return 0.2f;
            }
            else Mode.FootController.transform.rotation = Quaternion.LookRotation(-n);
            // Like a player: a 3-hit combo, then a dodge roll out of the counter-punch.
            for (int k = 0; k < 3; k++)
            {
                if (target == null) yield break; // knocked out and cleaned up mid-combo
                Vector3 d = target.position - Mode.FootController.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) Mode.FootController.transform.rotation = Quaternion.LookRotation(d.normalized);
                Hub.TriggerTouchAttack();
                yield return 0.3f;
            }
            if (++_fightRounds % 2 == 0) { Hub.TriggerTouchDodgeRoll(); yield return 0.35f; }
        }

        private static double _hiddenAt = -999;
        private static int _hideTries;

        private static IEnumerator HideFromPolice()
        {
            PoliceWantedSystem pws = PoliceWantedSystem.Instance;
            if (pws == null || !pws.IsWanted) { _hiddenAt = -999; yield break; }
            // Like a player: get out of the car, run off once, then crouch still in cover until the stars fade.
            if (EditorApplication.timeSinceStartup - _hiddenAt > 30.0)
            {
                _hiddenAt = EditorApplication.timeSinceStartup;
                yield return EnsureOnFoot();
                Vector3 p = Mode.ActiveWorldPosition;
                // Another corner after each arrest: some of them lie in plain sight of the street.
                float far = 120f + 35f * (_hideTries % 4), aside = 60f - 45f * (_hideTries++ % 5);
                Vector3 hide = Ground(new Vector3(p.x > 0 ? p.x - far : p.x + far, p.y, p.z + aside));
                Mode.FootController.TeleportTo(hide, Mode.FootController.transform.rotation);
                Note($"hiding from police at {hide:F0} (wanted={pws.WantedLevel})");
                yield return 0.5f;
            }
            Hub.SetTouchMove(Vector2.zero);
            if (Mode.CurrentMode == ControlMode.OnFoot && !Mode.FootController.IsCrouching) Mode.FootController.ToggleCrouchOrSlide();
            yield return 1f;
        }

        private static double _lastReapproach;

        /// <summary>After a detour (police, dialogue...), go back into the zone if we are no longer in it.</summary>
        private static IEnumerator ReapproachZoneIfNeeded(MissionStepData step)
        {
            WorldAnchor a = MM.CurrentTargetAnchor;
            if (a == null || EditorApplication.timeSinceStartup - _lastReapproach < 8.0) yield break;
            if (PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted) yield break;
            float r = step.triggerRadius > 0f ? step.triggerRadius : a.DefaultRadius;
            if (Vector3.Distance(Mode.ActiveWorldPosition, a.transform.position) <= r * 0.8f &&
                (!step.requiresVehicle || Mode.IsDriving)) yield break;
            _lastReapproach = EditorApplication.timeSinceStartup;
            if (Mode.FootController.IsCrouching) Mode.FootController.ToggleCrouchOrSlide();
            yield return PlayStep(step);
        }
    }
}
#endif
