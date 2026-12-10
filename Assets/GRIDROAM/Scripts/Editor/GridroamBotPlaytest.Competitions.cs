#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// City bot, part 2:
    ///   menus        — clicks EVERY button reachable from the pause menu, the phone and the sandbox hub panel
    ///                  (replaying the click path to reach nested drawers), reporting dead buttons, buttons that log
    ///                  errors, and buttons that launch an activity which then cannot be left.
    ///   competitions — actually plays: night 1v1 race, Fatih sprint, drift challenge, lake buoy boat race, every
    ///                  parkour course, and every IPlayableSportArena (football, basketball, volleyball, swim, diving,
    ///                  shooting range, 4v4 tactical arena), checking that each one progresses, ends and pays.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        // ================================================================== MENUS
        private static readonly string[] MenuBlacklist =
        {
            "reset", "sıfırla", "delete", "sil", "quit", "logout", "signout", "restore", "purchase", "iap", "rate",
            "privacy", "feedback", "mail", "update", "url", "link", "store_buy", "buyiap", "language", "dil"
        };

        private static string ButtonKey(Transform t)
        {
            var parts = new List<string>();
            for (Transform c = t; c != null && parts.Count < 7; c = c.parent)
                parts.Add(c.name + "#" + c.GetSiblingIndex());
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static List<Button> VisibleButtons() =>
            UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(b => b != null && b.isActiveAndEnabled && b.interactable && b.onClick != null).ToList();

        private static string TextHash()
        {
            var sb = new StringBuilder();
            foreach (Text t in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.isActiveAndEnabled && t.text != null && t.text.Length < 60 && t.text.IndexOf(':') < 0) sb.Append(t.text).Append('|').Append(ColorUtility.ToHtmlStringRGB(t.color));
            // selected-state highlights (segment buttons, toggles) only change colours
            foreach (Image im in UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (im.isActiveAndEnabled && im.GetComponentInParent<Button>() != null) sb.Append(ColorUtility.ToHtmlStringRGBA(im.color));
            return sb.Length + ":" + sb.ToString().GetHashCode();
        }

        private static IEnumerator CityMenus()
        {
            yield return CrawlMenu("pause menu", () => { InvokePrivate(MainMenuController.Instance, "HandleEscapePressed"); },
                () => MainMenuController.IsMenuActive);
            yield return CrawlMenu("phone", () => PhonePanelController.Instance?.Open(),
                () => PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen);
            yield return CrawlMenu("sandbox hub", () => OpenWorldSandboxHubPanel.OpenToTab(0),
                () => OpenWorldSandboxHubPanel.Instance != null && OpenWorldSandboxHubPanel.Instance.IsOpen);
        }

        private static IEnumerator CrawlMenu(string rootName, Action open, Func<bool> isOpen)
        {
            _context = $"menu {rootName}";
            yield return CloseEverything();
            yield return 0.5f;
            var baseline = new HashSet<string>(VisibleButtons().Select(b => ButtonKey(b.transform)));
            open();
            yield return 1.2f;
            if (!isOpen()) { Bug($"{rootName}: could not open it"); yield break; }

            var pathTo = new Dictionary<string, List<string>>();
            var order = new List<string>();
            var clicked = new HashSet<string>();
            var dead = new List<string>();
            int launched = 0, maxClicks = int.Parse(Arg("-botMenuClicks", "160"));

            void Discover(List<string> path)
            {
                foreach (Button b in VisibleButtons())
                {
                    string k = ButtonKey(b.transform);
                    if (baseline.Contains(k) || pathTo.ContainsKey(k)) continue;
                    pathTo[k] = new List<string>(path);
                    order.Add(k);
                }
            }
            Discover(new List<string>());
            Note($"[{rootName}] {order.Count} buttons on the first screen");

            int clicks = 0;
            while (clicks < maxClicks)
            {
                string target = order.FirstOrDefault(k => !clicked.Contains(k));
                if (target == null) break;
                clicked.Add(target);
                string lower = target.ToLowerInvariant();
                if (MenuBlacklist.Any(w => lower.Contains(w))) continue;

                Button btn = VisibleButtons().FirstOrDefault(b => ButtonKey(b.transform) == target);
                if (btn == null)
                {
                    // restore: reopen the root and replay the clicks that revealed it
                    yield return CloseEverything();
                    open();
                    yield return 1f;
                    bool replayOk = true;
                    foreach (string step in pathTo[target])
                    {
                        Button sb = VisibleButtons().FirstOrDefault(b => ButtonKey(b.transform) == step);
                        if (sb == null) { replayOk = false; break; }
                        sb.onClick.Invoke();
                        yield return 0.7f;
                    }
                    btn = replayOk ? VisibleButtons().FirstOrDefault(b => ButtonKey(b.transform) == target) : null;
                    if (btn == null) continue; // path changed (dynamic list) — skip quietly
                }

                string label = btn.GetComponentInChildren<Text>()?.text?.Replace('\n', ' ') ?? "";
                if (label.Length > 40) label = label.Substring(0, 40);
                string shortName = $"{btn.name} \"{label}\"";
                _context = $"menu {rootName} › {shortName}";
                if (MenuBlacklist.Any(w => label.ToLowerInvariant().Contains(w))) continue;

                Snap before = TakeSnap();
                bool openBefore = isOpen();
                string textBefore = TextHash();
                var buttonsBefore = new HashSet<string>(VisibleButtons().Select(b => ButtonKey(b.transform)));
                int errs = Issues.Count;
                clicks++;
                try { btn.onClick.Invoke(); }
                catch (Exception e) { Bug($"{rootName} › {shortName} threw {e.GetType().Name}: {e.Message}"); }
                yield return 1.3f;

                if (Issues.Count > errs) Bug($"{rootName} › {shortName} logged {Issues.Count - errs} new error(s)");
                Snap after = TakeSnap();
                bool openAfter = isOpen();
                var buttonsAfter = new HashSet<string>(VisibleButtons().Select(b => ButtonKey(b.transform)));
                bool uiChanged = !buttonsBefore.SetEquals(buttonsAfter) || TextHash() != textBefore;
                string diff = before.Diff(after);

                if (openBefore && !openAfter && (after.Mode != before.Mode || Vector3.Distance(before.Pos, after.Pos) > 3f || after.Modal))
                {
                    launched++;
                    Note($"[{rootName}] {shortName} launched: {diff}");
                    // play a few seconds of whatever started, then make sure we can get out
                    if (Mode.IsDriving) { Hub.SetTouchGas(true); yield return 4f; Hub.ClearDrivingTouchInputs(); }
                    else { Hub.SetTouchMove(new Vector2(0.3f, 1f)); Hub.TriggerTouchAttack(); yield return 3f; Hub.SetTouchMove(Vector2.zero); }
                    NightRacingAndDriftManager.Instance?.CancelActiveEvent();
                    ParkourAndPhotoQuestManager.Instance?.CancelParkour();
                    yield return CheckControlBack($"{rootName} › {shortName}");
                    open();
                    yield return 1f;
                    continue;
                }
                if (!uiChanged && string.IsNullOrEmpty(diff) && openAfter == openBefore) dead.Add(shortName);
                if (openAfter) Discover(pathTo[target].Concat(new[] { target }).ToList());
                else { open(); yield return 1f; }
            }
            Note($"[{rootName}] clicked {clicks} buttons, {launched} launched an activity, discovered {order.Count}");
            if (dead.Count > 0) Bug($"{rootName}: {dead.Count} button(s) do nothing visible: {string.Join(" · ", dead.Take(15))}");
            yield return CloseEverything();
            yield return 1f;
            if (Mode.IsModalLocked)
                Bug($"{rootName}: input still locked after closing every menu — holders: {string.Join(", ", Mode.ActiveModalLocks.Select(o => o?.GetType().Name ?? "null"))}");
        }

        // ================================================================== COMPETITIONS
        private static bool _driveArrived;

        /// <summary>Pure-pursuit drive to a point. Sets _driveArrived.</summary>
        private static IEnumerator DriveTo(Vector3 target, float timeout, float radius, float maxKmh = 70f)
        {
            _driveArrived = false;
            SedanVehicleController car = Mode.CurrentVehicle;
            if (car == null) yield break;
            double until = EditorApplication.timeSinceStartup + timeout;
            double slowSince = -1;
            bool reversing = false;
            double reverseUntil = 0;
            while (EditorApplication.timeSinceStartup < until && car != null)
            {
                Vector3 to = Flat(target - car.transform.position);
                if (to.magnitude < radius) { _driveArrived = true; break; }
                float ang = Vector3.SignedAngle(Flat(car.transform.forward), to, Vector3.up);
                if (reversing)
                {
                    Hub.SetTouchGas(false);
                    Hub.SetTouchBrake(true); // brake held = reverse when stopped
                    Hub.SetTouchSteerLeft(ang > 0); Hub.SetTouchSteerRight(ang < 0);
                    if (EditorApplication.timeSinceStartup > reverseUntil) { reversing = false; Hub.ClearDrivingTouchInputs(); }
                    yield return 0.1f;
                    continue;
                }
                Hub.SetTouchSteerLeft(ang < -5f);
                Hub.SetTouchSteerRight(ang > 5f);
                bool sharp = Mathf.Abs(ang) > 45f;
                Hub.SetTouchGas((!sharp || car.SpeedKmh < 15f) && car.SpeedKmh < maxKmh);
                Hub.SetTouchBrake(sharp && car.SpeedKmh > 30f);
                yield return 0.1f;
                if (car.SpeedKmh < 2f)
                {
                    if (slowSince < 0) slowSince = EditorApplication.timeSinceStartup;
                    else if (EditorApplication.timeSinceStartup - slowSince > 2.5)
                    {
                        reversing = true;
                        reverseUntil = EditorApplication.timeSinceStartup + 1.6;
                        slowSince = -1;
                    }
                }
                else slowSince = -1;
            }
            Hub.ClearDrivingTouchInputs();
        }

        private static IEnumerator CityCompetitions()
        {
            yield return NightRaces();
            yield return BoatRace();
            yield return ParkourCourses();
            yield return SportArenas();
        }

        private static IEnumerator NightRaces()
        {
            NightRacingAndDriftManager nr = NightRacingAndDriftManager.Instance;
            if (nr == null) { Note("no NightRacingAndDriftManager"); yield break; }
            FieldInfo courseF = typeof(NightRacingAndDriftManager).GetField("_activeCourse", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo cpF = typeof(NightRacingAndDriftManager).GetField("_cpIndex", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (NightRaceMode m in Enum.GetValues(typeof(NightRaceMode)))
            {
                if (m == NightRaceMode.None) continue;
                _context = "race " + m;
                yield return CloseEverything();
                SetMoney(500);
                int st0 = _statusLog.Count;
                if (Mode.PlayerSedan != null) Mode.PlayerSedan.GetComponent<VehicleDamageSystem>()?.RepairFull();
                nr.StartNightEvent(m);
                yield return 2f;
                if (!nr.IsRaceActive) { Bug($"race {m}: StartNightEvent did not start it ({_statusLog.Skip(st0).LastOrDefault()})"); continue; }
                if (!Mode.IsDriving) { Bug($"race {m}: player not put in a car at the start"); nr.CancelActiveEvent(); continue; }
                SedanVehicleController car = Mode.CurrentVehicle;
                car.SetFuel(1f);
                if (Mode.IsModalLocked)
                    Bug($"race {m}: player is modal-locked right after the start, the race cannot progress — holders: {string.Join(", ", Mode.ActiveModalLocks.Select(o => o?.GetType().Name ?? "null"))} dialogue={Priv(Mode, "_dialogueActive")}");
                double t0 = EditorApplication.timeSinceStartup;
                {
                    Vector3 startPos = car.transform.position;
                    Hub.SetTouchGas(true);
                    yield return 3f;
                    Hub.SetTouchGas(false);
                    Rigidbody rb = car.GetComponent<Rigidbody>();
                    var touching = Physics.OverlapBox(car.transform.position + Vector3.up * 0.85f, new Vector3(1.3f, 0.7f, 2.7f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                        .Where(c => !c.transform.IsChildOf(car.transform) && c.bounds.size.x < 60f && c.bounds.size.z < 60f).Select(c => HierPath(c.transform, 3));
                    Note($"race {m} start: {startPos:F1} → {car.transform.position:F1} after 3 s gas, speed={(rb != null ? rb.linearVelocity.magnitude : -1):F1} kin={(rb != null && rb.isKinematic)} fuel={car.Fuel:F2} inputLocked={Priv(car, "_inputLocked")} driving={Mode.IsDriving} touching: {string.Join(" | ", touching)}");
                }

                if (m == NightRaceMode.DriftChallenge)
                {
                    // donuts with handbrake until the timer ends
                    double until = EditorApplication.timeSinceStartup + 90;
                    int i = 0;
                    float maxSlip = 0f, maxSpd = 0f, slipAtSpeed = 0f;
                    Rigidbody crb = car.GetComponent<Rigidbody>();
                    while (nr.IsRaceActive && EditorApplication.timeSinceStartup < until)
                    {
                        // build speed, then flick into a handbrake slide
                        // ~6 s straight to build speed, then a handbrake flick into a held slide with throttle
                        int ph = i % 100;
                        Hub.SetTouchGas(ph < 60 || ph >= 68);
                        Hub.SetTouchSteerLeft(ph >= 58);
                        Hub.SetTouchHandbrake(ph >= 58 && ph < 68);
                        i++;
                        yield return 0.1f;
                        if (crb != null)
                        {
                            Vector3 v = Flat(crb.linearVelocity);
                            float spd = v.magnitude;
                            maxSpd = Mathf.Max(maxSpd, spd);
                            if (spd > 1f)
                            {
                                float slip = Vector3.Angle(Flat(car.transform.forward), v.normalized);
                                if (slip < 90f) maxSlip = Mathf.Max(maxSlip, slip);
                                if (spd > 6.5f && slip < 82f) slipAtSpeed = Mathf.Max(slipAtSpeed, slip);
                            }
                            if (i % 10 == 0 && i <= 200)
                                Note($"drift t={i / 10}s pos={car.transform.position:F0} kmh={car.SpeedKmh:F0} gear={car.CurrentGear} rbSpd={spd:F1} slip={(spd > 1f ? Vector3.Angle(Flat(car.transform.forward), v.normalized) : 0f):F0} hb={Hub.HandbrakeHeld} thr={Hub.DriveThrottle:F1} steer={Hub.DriveSteer:F1} touching={string.Join("|", Physics.OverlapBox(car.transform.position + Vector3.up * 0.8f, new Vector3(1.3f, 0.6f, 2.7f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.transform.IsChildOf(car.transform) && c.bounds.size.x < 60f).Select(c => c.name).Take(3))}");
                        }
                    }
                    Note($"drift telemetry: max speed {maxSpd:F1} m/s, max slip {maxSlip:F0}°, max slip above 6.5 m/s {slipAtSpeed:F0}° (scores when >14°), drift score {Priv(nr, "_driftScore")}");
                    Hub.ClearDrivingTouchInputs();
                    Hub.SetTouchHandbrake(false);
                    if (nr.IsRaceActive) { Bug("drift challenge still running after 90 s (75 s timer)"); nr.CancelActiveEvent(); }
                }
                else
                {
                    var course = courseF?.GetValue(nr) as Vector3[];
                    if (course == null) { Bug($"race {m}: no course"); nr.CancelActiveEvent(); continue; }
                    int stuckCps = 0;
                    while (nr.IsRaceActive && EditorApplication.timeSinceStartup - t0 < 240)
                    {
                        int cp = (int)cpF.GetValue(nr);
                        if (cp >= course.Length) break;
                        _context = $"race {m} cp {cp}/{course.Length - 1}";
                        yield return DriveTo(course[cp], 30f, 4f, 85f);
                        yield return 0.3f;
                        int cpNow = nr.IsRaceActive ? (int)cpF.GetValue(nr) : cp + 1;
                        if (cpNow == cp)
                        {
                            stuckCps++;
                            Vector3 cpPos = course[cp];
                            string where = _driveArrived ? "drove through the gate but it did not count" : $"could not reach it by road (car at {car.transform.position:F0}, {Vector3.Distance(Flat(car.transform.position), Flat(cpPos)):F0} m away)";
                            Bug($"race {m}: checkpoint {cp} @ {cpPos:F0} — {where}");
                            Vector3 prev = course[Mathf.Max(0, cp - 1)];
                            Vector3 dir = Flat(cpPos - prev).normalized;
                            bool stalled = car.GetComponent<VehicleDamageSystem>()?.IsStalled ?? false;
                            if (stalled) Note($"info: race {m}: bot wrecked the car before checkpoint {cp} — repairing to keep testing");
                            car.GetComponent<VehicleDamageSystem>()?.RepairFull();
                            Quaternion fr = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir : Vector3.forward);
                            car.TeleportAndReset(SedanVehicleController.FindClearSpot(car, Ground(cpPos - dir * 7f) + Vector3.up * 0.3f, fr), fr);
                            yield return 0.8f;
                            yield return DriveTo(cpPos, 3f, 2f, 40f);
                            yield return 0.3f;
                            if (nr.IsRaceActive && (int)cpF.GetValue(nr) == cp) { Bug($"race {m}: checkpoint {cp} cannot be triggered at all — aborting race"); nr.CancelActiveEvent(); break; }
                        }
                        if (stuckCps > 4) { nr.CancelActiveEvent(); break; }
                    }
                    for (int w = 0; w < 30 && nr.IsRaceActive; w++) yield return 0.5f;
                    if (nr.IsRaceActive) { Bug($"race {m}: all checkpoints done but the race never ended"); nr.CancelActiveEvent(); }
                }
                int won = SaveManager.Instance.Data.money - 500;
                string result = _statusLog.Skip(st0).LastOrDefault() ?? "(no message)";
                Note($"race {m}: {EditorApplication.timeSinceStartup - t0:F0} s, money {won:+#;-#;0} ₺, result: {result}");
                yield return CheckControlBack("race " + m);
            }
        }

        private static IEnumerator BoatRace()
        {
            _context = "boat race";
            LakeBoatingManager lb = LakeBoatingManager.Instance;
            if (lb == null) { Note("no LakeBoatingManager"); yield break; }
            yield return CloseEverything();
            SetMoney(500);
            int st0 = _statusLog.Count;
            lb.BoardBoat(true);
            yield return 2f;
            if (!lb.IsBoating) { Bug("BoardBoat(true) did not put the player in a boat: " + _statusLog.Skip(st0).LastOrDefault()); yield break; }
            lb.StartBuoySlalomRace();
            yield return 1f;
            var buoys = typeof(LakeBoatingManager).GetField("SlalomBuoys", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as Vector3[];
            FieldInfo idxF = typeof(LakeBoatingManager).GetField("_buoyIdx", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo rootF = typeof(LakeBoatingManager).GetField("_boatRoot", BindingFlags.Instance | BindingFlags.NonPublic);
            if (buoys == null || idxF == null || rootF == null) { Note("boat race: internals not found"); lb.ExitBoatToPier(); yield break; }
            double t0 = EditorApplication.timeSinceStartup;
            int lastIdx = -1;
            double idxSince = t0;
            while (EditorApplication.timeSinceStartup - t0 < 180 && lb.IsBoating)
            {
                int idx = (int)idxF.GetValue(lb);
                if (idx >= buoys.Length || idx == 0 && lastIdx > 0) break;
                if (idx != lastIdx) { lastIdx = idx; idxSince = EditorApplication.timeSinceStartup; }
                if (EditorApplication.timeSinceStartup - idxSince > 25) { Bug($"boat race: stuck before buoy {idx} @ {buoys[idx]:F0}"); break; }
                Transform boat = rootF.GetValue(lb) as Transform;
                if (boat == null) break;
                Vector3 to = Flat(buoys[idx] - boat.position);
                float ang = Vector3.SignedAngle(Flat(boat.forward), to, Vector3.up);
                Hub.SetTouchMove(new Vector2(Mathf.Clamp(ang / 40f, -1f, 1f), Mathf.Abs(ang) > 70f ? 0.35f : 1f));
                yield return 0.1f;
            }
            Hub.SetTouchMove(Vector2.zero);
            Note($"boat race: reached buoy {(int)idxF.GetValue(lb)}/{buoys.Length} in {EditorApplication.timeSinceStartup - t0:F0} s, money {SaveManager.Instance.Data.money - 500:+#;-#;0}, last: {_statusLog.Skip(st0).LastOrDefault()}");
            lb.ExitBoatToPier();
            yield return 1.5f;
            if (lb.IsBoating) Bug("ExitBoatToPier did not leave the boat");
            yield return CheckControlBack("boat race");
        }

        private static IEnumerator ParkourCourses()
        {
            ParkourAndPhotoQuestManager pk = ParkourAndPhotoQuestManager.Instance;
            if (pk == null) { Note("no ParkourAndPhotoQuestManager"); yield break; }
            FieldInfo cpF = typeof(ParkourAndPhotoQuestManager).GetField("_cpIdx", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int c = 0; c < ParkourAndPhotoQuestManager.ParkourCourses.Length; c++)
            {
                var def = ParkourAndPhotoQuestManager.ParkourCourses[c];
                _context = $"parkour {c} {def.NameTr}";
                yield return CloseEverything();
                SetMoney(500);
                int st0 = _statusLog.Count;
                pk.StartParkourCourse(c);
                yield return 1.5f;
                if (!pk.IsParkourActive) { Bug($"parkour {def.NameTr}: did not start"); continue; }
                // try the first jump for real, then hop pad to pad (logic test)
                Hub.SetTouchMove(Vector2.up); Hub.SetTouchSprint(true); Hub.TriggerTouchJump();
                yield return 1.5f;
                Hub.SetTouchMove(Vector2.zero); Hub.SetTouchSprint(false);
                for (int p = 0; p < def.Platforms.Length && pk.IsParkourActive; p++)
                {
                    int before = (int)cpF.GetValue(pk);
                    if (before > p) continue;
                    Mode.FootController.TeleportTo(def.Platforms[p] + Vector3.up * 1.0f, Mode.FootController.transform.rotation);
                    yield return 1.0f;
                    if (pk.IsParkourActive && (int)cpF.GetValue(pk) == before)
                    {
                        bool solid = Physics.Raycast(def.Platforms[p] + Vector3.up * 1.2f, Vector3.down, out RaycastHit h, 3f, ~0, QueryTriggerInteraction.Ignore);
                        Bug($"parkour {def.NameTr}: standing on platform {p} @ {def.Platforms[p]:F1} did not advance the checkpoint (ground under it: {(solid ? h.collider.name : "NONE")}, player at {Mode.ActiveWorldPosition:F1})");
                        break;
                    }
                }
                yield return 1.5f;
                Note($"parkour {def.NameTr}: active={pk.IsParkourActive} money {SaveManager.Instance.Data.money - 500:+#;-#;0} last: {_statusLog.Skip(st0).LastOrDefault()}");
                if (pk.IsParkourActive) { Bug($"parkour {def.NameTr}: still active after the last platform"); pk.CancelParkour(); }
                yield return CheckControlBack("parkour " + def.NameTr);
            }
        }

        private static IEnumerator SportArenas()
        {
            var arenas = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .OfType<IPlayableSportArena>().ToList();
            Note($"sports: {arenas.Count} playable arenas: {string.Join(", ", arenas.Select(a => ((MonoBehaviour)a).GetType().Name))}");
            float seconds = float.Parse(Arg("-botSportSeconds", "75"));
            var rng = new System.Random(9);
            foreach (IPlayableSportArena arena in arenas)
            {
                var mb = (MonoBehaviour)arena;
                string name = $"{mb.GetType().Name} '{mb.name}'";
                _context = "sport " + name;
                yield return CloseEverything();
                SetMoney(500);
                int st0 = _statusLog.Count, errs = Issues.Count;
                Mode.StartArenaSport(arena);
                yield return 2.5f;
                if (!arena.IsPlayerActive) { Bug($"{name}: StartArenaSport did not start the match ({_statusLog.Skip(st0).LastOrDefault()})"); continue; }
                string hud0 = arena.HudText();
                int rev0 = arena.HudRevision;
                double t0 = EditorApplication.timeSinceStartup;
                int presses = 0;
                while (arena.IsPlayerActive && EditorApplication.timeSinceStartup - t0 < seconds)
                {
                    Hub.SetTouchMove(new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 1.4f - 0.4f).normalized);
                    if (arena.AcceptsPrimaryAction && rng.Next(3) == 0)
                    {
                        arena.TriggerPrimaryAction();
                        presses++;
                        if (rng.Next(2) == 0) { yield return 0.25f; arena.TriggerPrimaryRelease(0.25f); }
                    }
                    if (arena.HasSecondaryAction && rng.Next(8) == 0) { arena.TriggerSecondaryAction(); yield return 0.2f; arena.TriggerSecondaryRelease(0.2f); }
                    yield return 0.3f;
                }
                Hub.SetTouchMove(Vector2.zero);
                string hud1 = arena.IsPlayerActive ? arena.HudText() : "(ended)";
                int rev1 = arena.HudRevision;
                Note($"{name}: {EditorApplication.timeSinceStartup - t0:F0} s, {presses} primary presses, hud rev {rev0}→{rev1}, ended={!arena.IsPlayerActive}, money {SaveManager.Instance.Data.money - 500:+#;-#;0}\n   start: {Short(hud0)}\n   end:   {Short(hud1)}");
                if (arena.IsPlayerActive && rev1 == rev0 && hud1 == hud0) Bug($"{name}: nothing changed in {seconds:F0} s of play (HUD frozen)");
                if (Issues.Count > errs) Bug($"{name}: {Issues.Count - errs} new error(s) while playing");
                if (arena.IsPlayerActive) arena.EndPlayerMatch();
                yield return 1.5f;
                yield return CheckControlBack(name);
                if (arena.IsPlayerActive) Bug($"{name}: match still active after EndPlayerMatch + close");
            }
        }

        private static string Short(string s) => s == null ? "null" : (s.Replace('\n', ' ').Length > 140 ? s.Replace('\n', ' ').Substring(0, 140) : s.Replace('\n', ' '));
    }
}
#endif
