#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Autoplay bot: boots the main scene, enters the world and plays it like a (clumsy) human — walks, sprints,
    /// jumps, attacks, visits every interactable, presses interact, advances dialogue, closes panels, drives the
    /// sedan, opens the phone and pause menu. Every exception / error log and every "stuck" state is recorded
    /// to Logs/BotPlaytestReport.txt.
    /// Unity -batchmode -projectPath . -executeMethod OurWorld.EditorTools.GridroamBotPlaytest.RunBatch   (no -quit)
    /// Optional: -botSeconds 600  -botMaxInteractables 400
    /// </summary>
    [InitializeOnLoad]
    public static partial class GridroamBotPlaytest
    {
        private const string FlagKey = "GridroamBotPlaytest.Run";
        private const string ModeKey = "GridroamBotPlaytest.Mode";
        private const string ScenePath = "Assets/GRIDROAM/Scenes/GRIDROAM_GarageHarbor_Test.unity";

        private sealed class Issue
        {
            public string Kind, Message, Stack, Context;
            public int Count;
        }

        private static readonly Dictionary<string, Issue> Issues = new Dictionary<string, Issue>();
        private static readonly List<string> Notes = new List<string>();
        private static readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        private static double _waitUntil;
        private static double _deadline;
        private static string _context = "boot";
        private static int _warnings;

        static GridroamBotPlaytest()
        {
            if (SessionState.GetBool(FlagKey, false))
            {
                // Bot runs never write the developer's save file or upload to the cloud.
                OurWorld.Core.SaveManager.SuppressPersistence = true;
                EditorApplication.playModeStateChanged += OnPlay;
                Application.logMessageReceived += OnLog;
            }
        }

        [MenuItem("GRIDROAM/Debug/Run Bot Playtest")]
        public static void RunBatch() => Launch(Arg("-botMode", "explore"));

        [MenuItem("GRIDROAM/Debug/Run Mission Bot")]
        public static void RunMissionsBatch() => Launch("missions");

        private static void Launch(string mode)
        {
            SessionState.SetString(ModeKey, mode);
            SessionState.SetBool(FlagKey, true);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            EditorApplication.EnterPlaymode();
        }

        private static string Arg(string name, string def)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        private static void OnPlay(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            _deadline = EditorApplication.timeSinceStartup + double.Parse(Arg("-botSeconds", "900"));
            OurWorld.Core.SaveManager.SuppressPersistence = true;
            _stack.Clear();
            string botMode = SessionState.GetString(ModeKey, "explore");
            _stack.Push(botMode == "police" ? PlayPoliceTest() : botMode == "fullsweep" ? PlayFullSweep() : botMode == "lake" ? RunLakeAudit() : botMode == "istanbul" ? RunIstanbulAudit() : botMode == "screenshots" ? CaptureStoreScreenshots() : botMode == "audit" ? RunUserAudit() : botMode == "missions" ? PlayMissions() : botMode == "colliders" ? ScanInvisibleColliders() : botMode == "valet" ? PlayValet() : botMode == "city" ? PlayCity() : botMode == "probe" ? ProbePoints() : botMode == "dispatch" ? PlayDispatch() : botMode == "autoservice" ? PlayAutoService() : (FindPluggedMode(botMode) ?? Play()));
            EditorApplication.update += Step;
        }

        private static void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Warning) { _warnings++; return; }
            if (type == LogType.Log) return;
            if (msg.StartsWith("[Bot]", StringComparison.Ordinal)) return;
            string firstFrame = (stack ?? "").Split('\n').FirstOrDefault(l => l.Contains("OurWorld") || l.Contains("Assets/")) ?? "";
            string key = type + "|" + msg.Split('\n')[0] + "|" + firstFrame;
            if (!Issues.TryGetValue(key, out Issue it))
            {
                it = new Issue { Kind = type.ToString(), Message = msg, Stack = stack, Context = _context };
                Issues[key] = it;
            }
            it.Count++;
        }

        /// <summary>Pluggable bot modes: any `private static IEnumerator Play_<mode>()` in a partial file runs with -botMode <mode>.</summary>
        private static IEnumerator FindPluggedMode(string mode)
        {
            MethodInfo m = typeof(GridroamBotPlaytest).GetMethod("Play_" + mode, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            return m != null && typeof(IEnumerator).IsAssignableFrom(m.ReturnType) && m.GetParameters().Length == 0 ? (IEnumerator)m.Invoke(null, null) : null;
        }

        private static void Note(string s)
        {
            Notes.Add($"[{_context}] {s}");
            Debug.Log("[Bot] " + s);
        }

        private static void Step()
        {
            if (EditorApplication.timeSinceStartup < _waitUntil) return;
            bool more = false;
            try
            {
                if (EditorApplication.timeSinceStartup < _deadline)
                {
                    while (_stack.Count > 0)
                    {
                        IEnumerator top = _stack.Peek();
                        if (!top.MoveNext()) { _stack.Pop(); continue; }
                        if (top.Current is IEnumerator nested) { _stack.Push(nested); continue; }
                        if (top.Current is float f) _waitUntil = EditorApplication.timeSinceStartup + f;
                        break;
                    }
                    more = _stack.Count > 0;
                }
            }
            catch (Exception e)
            {
                OnLog("BOT SCRIPT CRASH: " + e.Message, e.ToString(), LogType.Exception);
                more = false;
            }
            if (!more)
            {
                EditorApplication.update -= Step;
                Finish();
            }
        }

        // ------------------------------------------------------------------ helpers
        private static PlayerModeController Mode => PlayerModeController.Instance;
        private static InputHub Hub => InputHub.Instance;

        private static void InvokePrivate(object target, string method)
        {
            if (target == null) return;
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m?.Invoke(target, null);
        }

        private static IEnumerator CloseEverything()
        {
            if (WhatsNewOverlay.IsShowing) { WhatsNewOverlay.Hide(); yield return 0.3f; }
            OurWorld.World.CarryableProp.DropHeldPropIfAny();
            if (StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen) { StreetGigPanel.Instance.QuitIfOpen(); yield return 0.3f; }
            if (OurWorld.World.OpenWorldDispatchJobs.IsBusy) { OurWorld.World.OpenWorldDispatchJobs.Instance.EndShift(summary: false); yield return 0.2f; }
            if (OurWorld.World.MosquePrayerInteractable.IsPlayerPraying) { InvokePrivate(MainMenuController.Instance, "HandleEscapePressed"); yield return 0.5f; }
            if (AppUpdateOverlay.IsShowing) { Note("AppUpdateOverlay was showing (hidden by bot)"); AppUpdateOverlay.Hide(); yield return 0.3f; }
            for (int i = 0; i < 8; i++)
            {
                Hub?.TriggerTouchContinueDialogue();
                foreach (UnityEngine.UI.Button b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (b != null && b.isActiveAndEnabled && b.name == "DialogueChoice_1") { Note("picked dialogue choice 1"); b.onClick.Invoke(); break; }
                yield return 0.15f;
            }
            for (int i = 0; i < 10; i++)
            {
                bool anyOpen = MainMenuController.IsMenuActive || (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen)
                               || (Mode != null && Mode.IsModalLocked);
                if (!anyOpen) break;
                if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
                else InvokePrivate(MainMenuController.Instance, "HandleEscapePressed");
                Hub?.TriggerTouchContinueDialogue();
                yield return 0.3f;
            }
            if (OurWorld.World.LakeBoatingManager.Instance != null && OurWorld.World.LakeBoatingManager.Instance.IsBoating)
            {
                InvokePrivate(MainMenuController.Instance, "HandleEscapePressed");
                yield return 0.8f;
                if (OurWorld.World.LakeBoatingManager.Instance.IsBoating) Note("BUG: back button did not dock the boat");
            }
            if (Mode != null && Mode.CurrentMode != ControlMode.OnFoot)
            {
                if (Mode.IsDriving) Mode.TryExitVehicle();
                else Hub?.TriggerTouchInteract();
                yield return 0.8f;
                if (Mode.CurrentMode != ControlMode.OnFoot) { Mode.SetOnFootMode(true); yield return 0.3f; }
            }
            if (Mode != null && Mode.IsModalLocked)
            {
                string who = DescribeModal() + " | " + PlayerDiag(Mode.ActiveWorldPosition);
                bool clicked = ClickVisibleExitButton();
                yield return 0.6f;
                if (Mode.IsModalLocked)
                {
                    Note("STUCK: modal lock still active, no working exit/close button (" + who + ")");
                    // hard reset so the run can continue
                    foreach (object owner in Mode.ActiveModalLocks.ToList()) Mode.SetModalLock(owner, false);
                    Mode.SetDialogueActive(false);
                }
                else if (!clicked) Note("info: modal closed on its own (" + who + ")");
            }
        }

        private static string DescribeModal()
        {
            FieldInfo f = typeof(PlayerModeController).GetField("_modalLocks", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo d = typeof(PlayerModeController).GetField("_dialogueActive", BindingFlags.Instance | BindingFlags.NonPublic);
            var sb = new StringBuilder();
            if (d != null) sb.Append("dialogue=" + d.GetValue(Mode) + " ");
            if (f?.GetValue(Mode) is IEnumerable locks)
                foreach (object o in locks) sb.Append(TokenName(o)).Append(' ');
            return sb.ToString();
        }

        private static readonly string[] ExitWords = { "exit", "close", "kapat", "leave", "back", "cancel", "quit", "çık", "done", "tamam" };

        private static bool ClickVisibleExitButton()
        {
            foreach (UnityEngine.UI.Button b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (b == null || !b.isActiveAndEnabled || !b.interactable) continue;
                string n = b.name.ToLowerInvariant();
                if (!ExitWords.Any(w => n.Contains(w))) continue;
                if (n.Contains("mainmenu") || n.Contains("btn_menu")) continue;
                b.onClick.Invoke();
                return true;
            }
            return false;
        }

        private static string TokenName(object o)
        {
            if (o is UnityEngine.Object uo) return uo != null ? uo.GetType().Name + ":" + uo.name : "DESTROYED-object";
            foreach (Type t in new[] { typeof(WhatsNewOverlay), typeof(AppUpdateOverlay) })
            {
                FieldInfo f = t.GetField("ModalLockToken", BindingFlags.Static | BindingFlags.NonPublic);
                if (f != null && ReferenceEquals(f.GetValue(null), o)) return t.Name;
            }
            FieldInfo mm = typeof(MainMenuController).GetField("_modalLockToken", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mm != null && MainMenuController.Instance != null && ReferenceEquals(mm.GetValue(MainMenuController.Instance), o)) return "MainMenuController";
            return o?.GetType().FullName ?? "null";
        }

        private static object Priv(object o, string n)
        {
            if (o == null) return "null";
            Type t = o.GetType();
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            return t.GetField(n, F)?.GetValue(o) ?? t.GetProperty(n, F)?.GetValue(o) ?? "?";
        }

        private static string PlayerDiag(Vector3 target)
        {
            var foot = Mode.FootController;
            var cc = foot != null ? foot.GetComponent<CharacterController>() : null;
            var mm = OurWorld.Missions.MissionManager.Instance;
            string mission = mm == null ? "none" : $"mission={mm.ActiveMission?.name} failed={mm.IsFailed} dlg={mm.IsDialoguePlaying} waitChoice={Priv(mm, "_dialogueWaitingForChoice")} ";
            string buttons = string.Join(",", UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(b => b.isActiveAndEnabled).Select(b => b.name).Take(40));
            return mission + $"praying={OurWorld.World.MosquePrayerInteractable.IsPlayerPraying} buttons=[{buttons}] " + $"mode={Mode.CurrentMode} modal={Mode.IsModalLocked}[{DescribeModal()}] seatTrans={Priv(Mode, "_isSeatTransitioning")} " +
                   $"footEnabled={(foot != null && foot.enabled)} moveEnabled={Priv(foot, "_movementEnabled")} ccEnabled={(cc != null && cc.enabled)} " +
                   $"pos={Mode.ActiveWorldPosition:F1} target={target:F1} dist={Vector3.Distance(Mode.ActiveWorldPosition, target):F1} " +
                   $"menu={MainMenuController.IsMenuActive} timeScale={Time.timeScale} cached={((Array)Priv(Mode, "_cachedInteractables"))?.Length} " +
                   $"vehicle={Mode.CurrentVehicle?.name} bike={Mode.CurrentBicycle?.name} carried={OurWorld.World.CarryableProp.CurrentlyHeld?.name}";
        }

        private static string VehicleState(object v)
        {
            var sb = new StringBuilder();
            foreach (string n in new[] { "CurrentGear", "EngineRpm", "CurrentThrottle", "IsBraking", "fuel", "_inputLocked", "_isPlayerDriving" })
            {
                Type t = v.GetType();
                object val = t.GetProperty(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(v)
                             ?? t.GetField(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(v);
                sb.Append(n).Append('=').Append(val).Append(' ');
            }
            return sb.ToString();
        }

        private static void CheckSanity()
        {
            if (Mode == null) return;
            Vector3 p = Mode.ActiveWorldPosition;
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)) Note("BUG: player position NaN");
            else if (p.y < -15f) Note($"BUG: player fell through world at {p:F1}");
            if (Camera.main == null) Note("BUG: no main camera");
        }

        private static IEnumerator WalkRandom(float seconds, System.Random rng)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            Vector3 start = Mode.ActiveWorldPosition;
            while (EditorApplication.timeSinceStartup < end)
            {
                Hub.SetTouchMove(new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1).normalized);
                Hub.SetTouchSprint(rng.Next(2) == 0);
                int r = rng.Next(10);
                if (r == 0) Hub.TriggerTouchJump();
                else if (r == 1) Hub.TriggerTouchAttack();
                else if (r == 2) Hub.TriggerTouchDodgeRoll();
                else if (r == 3) Hub.TriggerTouchCrouchSlide();
                else if (r == 4) Hub.AddTouchLookDelta(new Vector2(rng.Next(-200, 200), rng.Next(-60, 60)));
                yield return 0.5f;
                CheckSanity();
            }
            Hub.SetTouchMove(Vector2.zero);
            Hub.SetTouchSprint(false);
            float moved = Vector3.Distance(start, Mode.ActiveWorldPosition);
            Note($"random walk {seconds:F0}s moved {moved:F1}m");
            if (moved < 1f) Note("DIAG frozen player: " + PlayerDiag(start));
        }

        // ------------------------------------------------------------------ the bot
        private static IEnumerator Play()
        {
            var rng = new System.Random(1234);
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            if (Mode == null || Hub == null) { Note("FATAL: PlayerModeController/InputHub missing"); yield break; }
            Note($"entered world at {Mode.ActiveWorldPosition:F1} mode={Mode.CurrentMode}");
            yield return CloseEverything();

            _context = "walk";
            yield return WalkRandom(20f, rng);
            yield return CloseEverything();

            _context = "phone";
            Hub.TriggerTouchPhone();
            yield return 1.5f;
            if (PhonePanelController.Instance == null || !PhonePanelController.Instance.IsOpen) Note("BUG: phone did not open on phone button");
            Hub.TriggerTouchPhone();
            yield return 1f;
            if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen) { Note("BUG: phone did not close on second press"); PhonePanelController.Instance.Close(); }

            _context = "pause";
            InvokePrivate(MainMenuController.Instance, "HandleEscapePressed");
            yield return 1.5f;
            if (!MainMenuController.IsMenuActive) Note("BUG: pause menu did not open on escape");
            yield return CloseEverything();
            yield return 1f;

            _context = "drive";
            if (Mode.PlayerSedan != null)
            {
                Mode.FootController.TeleportTo(Mode.PlayerSedan.transform.position + Mode.PlayerSedan.transform.right * 2.5f + Vector3.up * 0.5f, Quaternion.identity);
                yield return 0.5f;
                Mode.TryEnterVehicle(Mode.PlayerSedan, true);
                yield return 2f;
                if (!Mode.IsDriving) Note("BUG: could not enter player sedan (keys=" + Mode.HasVehicleKeys + ")");
                else
                {
                    Vector3 s0 = Mode.ActiveWorldPosition;
                    Transform car = Mode.PlayerSedan.transform;
                    string ahead = Physics.Raycast(car.position + Vector3.up * 0.8f, car.forward, out RaycastHit fh, 15f, ~0, QueryTriggerInteraction.Ignore) ? $"{fh.collider.name}@{fh.distance:F1}m" : "clear";
                    Note($"sedan at {car.position:F1} fwd={car.forward:F2} ahead={ahead} throttle-before={Hub.DriveThrottle}");
                    Hub.SetTouchGas(true);
                    for (int i = 0; i < 16; i++)
                    {
                        Hub.SetTouchSteerLeft(i >= 8 && i % 8 < 3);
                        Hub.SetTouchSteerRight(i >= 8 && i % 8 >= 5);
                        yield return 0.5f;
                        if (i % 2 == 0) Note($"driving t={(i + 1) * 0.5f:F1}s pos={car.position:F1} throttle={Hub.DriveThrottle} vel={(Mode.PlayerSedan.GetComponent<Rigidbody>()?.linearVelocity.magnitude ?? -1):F1}m/s fps={1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):F0} {VehicleState(Mode.PlayerSedan)}");
                        CheckSanity();
                    }
                    Hub.SetTouchGas(false);
                    Hub.SetTouchBrake(true);
                    yield return 2f;
                    Hub.ClearDrivingTouchInputs();
                    Note($"drove {Vector3.Distance(s0, Mode.ActiveWorldPosition):F1}m");
                    Mode.TryExitVehicle();
                    yield return 1.5f;
                    if (Mode.IsDriving) Note("BUG: could not exit vehicle");
                }
                yield return CloseEverything();
            }
            else Note("no PlayerSedan");

            // ---- visit every interactable
            Mode.RefreshInteractablesCache();
            InteractableTrigger[] all = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int max = int.Parse(Arg("-botMaxInteractables", "400"));
            // round-robin by kind so every kind gets covered
            var byKind = all.Where(t => t != null && t.enabled).GroupBy(t => t.Kind).ToDictionary(g => g.Key, g => new Queue<InteractableTrigger>(g.OrderBy(_ => rng.Next())));
            var order = new List<InteractableTrigger>();
            while (order.Count < max && byKind.Values.Any(q => q.Count > 0))
                foreach (var q in byKind.Values) if (q.Count > 0) order.Add(q.Dequeue());
            Note($"interactables total={all.Length} kinds={byKind.Count} visiting={order.Count}");

            int visited = 0, prompted = 0, noPromptStreak = 0;
            var noPrompt = new Dictionary<InteractableKind, int>();
            foreach (InteractableTrigger t in order)
            {
                if (t == null || !t.isActiveAndEnabled) continue;
                _context = $"interact {t.Kind} '{t.InteractableId}' ({t.name}) @ {t.transform.position:F0}";
                if (Mode.CurrentMode != ControlMode.OnFoot || Mode.IsModalLocked ||
                    (OurWorld.World.LakeBoatingManager.Instance != null && OurWorld.World.LakeBoatingManager.Instance.IsBoating))
                    yield return CloseEverything();
                if (Equals(Priv(Mode.FootController, "_movementEnabled"), false))
                {
                    for (int k = 0; k < 90 && Equals(Priv(Mode.FootController, "_movementEnabled"), false); k++) yield return 0.5f;
                    if (Equals(Priv(Mode.FootController, "_movementEnabled"), false))
                    {
                        Note("BUG: player movement stuck disabled after this interaction (45s+): " + PlayerDiag(Mode.ActiveWorldPosition));
                        Mode.FootController.SetMovementEnabled(true);
                    }
                }
                Vector3 tp = t.transform.position;
                Vector3 dir = Mode.ActiveWorldPosition - tp; dir.y = 0;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                Vector3 stand = tp + dir.normalized * Mathf.Min(1.2f, t.InteractionRadius * 0.5f);
                stand.y = tp.y + 0.3f;
                if (Physics.Raycast(stand + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore)) stand.y = hit.point.y + 0.1f;
                Mode.FootController.TeleportTo(stand, Quaternion.LookRotation(-dir.normalized));
                yield return 0.6f;
                visited++;
                if (Mode.NearestInteractable == null)
                {
                    noPrompt[t.Kind] = noPrompt.TryGetValue(t.Kind, out int c) ? c + 1 : 1;
                    noPromptStreak++;
                    if (noPromptStreak == 4 || noPromptStreak == 40) Note("DIAG no-prompt streak: " + PlayerDiag(stand));
                    continue;
                }
                noPromptStreak = 0;
                prompted++;
                Hub.TriggerTouchInteract();
                yield return 1.2f;
                // sometimes play a bit inside whatever mode we got
                if (rng.Next(3) == 0)
                {
                    Hub.SetTouchMove(new Vector2(0.3f, 1f));
                    Hub.TriggerTouchAttack();
                    yield return 1f;
                    Hub.SetTouchMove(Vector2.zero);
                }
                CheckSanity();
                yield return CloseEverything();
                if (visited % 25 == 0) Note($"progress {visited}/{order.Count} errors={Issues.Count}");
            }
            _context = "summary";
            Note($"visited={visited} gotPrompt={prompted} noPromptByKind=" + string.Join(",", noPrompt.Select(kv => kv.Key + ":" + kv.Value)));

            _context = "choice-dialogue";
            var mm = OurWorld.Missions.MissionManager.Instance;
            if (mm != null && !mm.IsDialoguePlaying)
            {
                var dlg = ScriptableObject.CreateInstance<OurWorld.Missions.DialogueData>();
                dlg.lines = new List<OurWorld.Missions.DialogueLine> { new OurWorld.Missions.DialogueLine { speakerKey = "Bot", textKey = "Seçim testi" } };
                var follow = ScriptableObject.CreateInstance<OurWorld.Missions.DialogueData>();
                follow.lines = new List<OurWorld.Missions.DialogueLine> { new OurWorld.Missions.DialogueLine { speakerKey = "Bot", textKey = "Seçim alındı" } };
                follow.choices = new List<OurWorld.Missions.DialogueChoice>();
                dlg.choices = new List<OurWorld.Missions.DialogueChoice>
                {
                    new OurWorld.Missions.DialogueChoice { choiceId = "bot_a", labelKey = "A", followUpDialogue = follow },
                    new OurWorld.Missions.DialogueChoice { choiceId = "bot_b", labelKey = "B" },
                };
                bool completed = false;
                mm.StartDialogue(dlg, () => completed = true);
                yield return 0.5f;
                Hub.TriggerTouchContinueDialogue();
                yield return 0.8f;
                UnityEngine.UI.Button c1 = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).FirstOrDefault(b => b.name == "DialogueChoice_1" && b.isActiveAndEnabled);
                if (c1 == null) Note("BUG: choice buttons not shown");
                else
                {
                    c1.onClick.Invoke();
                    yield return 0.5f;
                    Hub.TriggerTouchContinueDialogue();
                    yield return 0.8f;
                    Note($"choice dialogue: completed={completed} stillPlaying={mm.IsDialoguePlaying} locked={Mode.IsModalLocked}");
                    if (!completed || mm.IsDialoguePlaying || Mode.IsModalLocked) Note("BUG: choice dialogue did not finish cleanly");
                }
                yield return CloseEverything();
            }

            _context = "final-walk";
            yield return WalkRandom(15f, rng);
        }

        private static void Finish()
        {
            Application.logMessageReceived -= OnLog;
            var sb = new StringBuilder();
            sb.AppendLine("==== GRIDROAM BOT PLAYTEST REPORT ====");
            sb.AppendLine($"unique issues={Issues.Count} warnings={_warnings}");
            if (_statusLog.Count > 0) { sb.AppendLine("---- status messages (last 80) ----"); foreach (string m in _statusLog.Skip(Math.Max(0, _statusLog.Count - 80))) sb.AppendLine(m); }
            sb.AppendLine("---- notes ----");
            foreach (string n in Notes) sb.AppendLine(n);
            sb.AppendLine("---- issues ----");
            foreach (Issue i in Issues.Values.OrderByDescending(i => i.Kind == "Exception").ThenByDescending(i => i.Count))
            {
                sb.AppendLine($"### {i.Kind} x{i.Count}  (first in: {i.Context})");
                sb.AppendLine(i.Message.Length > 600 ? i.Message.Substring(0, 600) : i.Message);
                sb.AppendLine(string.Join("\n", (i.Stack ?? "").Split('\n').Take(10)));
            }
            string modeName = SessionState.GetString(ModeKey, "explore");
            string path = Path.Combine(Directory.GetCurrentDirectory(), "Logs",
                modeName == "lake" ? "BotLakeReport.txt" :
                modeName == "audit" ? "BotAuditReport.txt" :
                modeName == "missions" ? "BotMissionReport.txt" :
                modeName == "city" ? "BotCityReport.txt" : "BotPlaytestReport.txt");
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[Bot] report written: " + path);
            if (Application.isBatchMode) EditorApplication.Exit(Issues.Count == 0 ? 0 : 3);
            else EditorApplication.ExitPlaymode();
        }
    }
}
#endif
