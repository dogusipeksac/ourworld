#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// End-to-end Play Mode check of the Kuzeyyaka auto service in the real GRIDROAM_GarageHarbor_Test scene:
    /// enters through the main menu simulation entry, then plays like a player — walks Deniz to the work
    /// points, presses the world buttons through the EventSystem (real raycast, so blocked buttons fail),
    /// and checks customer flow, hood diagnosis, repairs, torque, wash panels, delivery, payment,
    /// interrupted / unreachable actions, camera clipping and tool contact.
    /// Batch: Unity -batchmode -projectPath . -executeMethod OurWorld.EditorTools.AutoServicePlayVerifier.Run
    /// Report: Logs/AutoServicePlayVerify.txt (+ screenshots in Logs/AutoServiceShots).
    /// </summary>
    [InitializeOnLoad]
    public static class AutoServicePlayVerifier
    {
        private const string FlagKey = "AutoServicePlayVerifier.Run";
        private const string ScenePath = "Assets/GRIDROAM/Scenes/GRIDROAM_GarageHarbor_Test.unity";
        private static readonly List<string> Notes = new();
        private static readonly List<string> Failures = new();
        private static readonly List<string> Errors = new();
        private static readonly Stack<IEnumerator> Stack = new();
        private static double _wait, _deadline;
        private static string _ctx = "boot";
        private static int _actions, _cameraClips;
        private static float _worstTip, _worstGrip;
        private static string _worstTipAt = "", _worstGripAt = "";

        static AutoServicePlayVerifier()
        {
            if (!SessionState.GetBool(FlagKey, false)) return;
            SaveManager.SuppressPersistence = true;
            EditorApplication.playModeStateChanged += OnPlay;
            Application.logMessageReceived += OnLog;
        }

        private const string MenuOnlyKey = "AutoServicePlayVerifier.MenuOnly";

        /// <summary>Only opens the Simulations drawer, checks the update tags and saves a screenshot of the menu.</summary>
        public static void RunMenuOnly()
        {
            SessionState.SetBool(MenuOnlyKey, true);
            Run();
        }

        private const string ShotsKey = "AutoServicePlayVerifier.Shots";

        /// <summary>Renders candidate key-art frames of the real island (for the app icon / logo) into Logs/KeyArt.</summary>
        public static void RunKeyArtShots()
        {
            SessionState.SetBool(ShotsKey, true);
            Run();
        }

        [MenuItem("GRIDROAM/Debug/Verify Auto Service (Play Mode)")]
        public static void Run()
        {
            SessionState.SetBool(FlagKey, true);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.playModeStateChanged -= OnPlay;
            EditorApplication.playModeStateChanged += OnPlay;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlay(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(FlagKey, false)) return;
            SessionState.SetBool(FlagKey, false);
            SaveManager.SuppressPersistence = true;
            _deadline = EditorApplication.timeSinceStartup + 1100;
            Stack.Clear();
            bool menuOnly = SessionState.GetBool(MenuOnlyKey, false);
            bool shots = SessionState.GetBool(ShotsKey, false);
            SessionState.SetBool(MenuOnlyKey, false);
            SessionState.SetBool(ShotsKey, false);
            Stack.Push(shots ? KeyArt() : menuOnly ? MenuTags() : Play());
            EditorApplication.update += Step;
        }

        private static void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (Errors.Count < 40) Errors.Add($"[{_ctx}] {type}: {msg.Split('\n')[0]}  {(stack ?? "").Split('\n')[0]}");
        }

        private static void Note(string s) { Notes.Add($"[{_ctx}] {s}"); Debug.Log("[Verify] " + s); }
        private static void Fail(string s) { Failures.Add($"[{_ctx}] {s}"); Debug.Log("[Verify] FAIL " + s); }
        private static void Check(bool ok, string what) { if (ok) Note("✓ " + what); else Fail(what); }

        private static void Step()
        {
            if (EditorApplication.timeSinceStartup < _wait) return;
            bool more = false;
            try
            {
                if (EditorApplication.timeSinceStartup < _deadline)
                {
                    while (Stack.Count > 0)
                    {
                        var top = Stack.Peek();
                        if (!top.MoveNext()) { Stack.Pop(); continue; }
                        if (top.Current is IEnumerator nested) { Stack.Push(nested); continue; }
                        if (top.Current is float f) _wait = EditorApplication.timeSinceStartup + f;
                        break;
                    }
                    more = Stack.Count > 0;
                }
                else Fail("timed out");
            }
            catch (Exception e)
            {
                Fail("VERIFIER CRASH: " + e);
            }
            if (more) return;
            EditorApplication.update -= Step;
            Finish();
        }

        private static void Finish()
        {
            var lines = new List<string>
            {
                "==== AUTO SERVICE PLAY MODE VERIFY ====",
                $"scene={SceneManager.GetActiveScene().name} failures={Failures.Count} errors={Errors.Count} actions={_actions} cameraClips={_cameraClips}",
                $"worst tool-tip gap={_worstTip:0.000} m ({_worstTipAt})  worst hand-grip gap={_worstGrip:0.000} m ({_worstGripAt})",
                "---- failures ----"
            };
            lines.AddRange(Failures);
            lines.Add("---- errors / exceptions ----");
            lines.AddRange(Errors);
            lines.Add("---- notes ----");
            lines.AddRange(Notes);
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/AutoServicePlayVerify.txt", lines);
            Debug.Log("[Verify] done, failures=" + Failures.Count);
            if (Application.isBatchMode) EditorApplication.Exit(Failures.Count == 0 && Errors.Count == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ helpers
        private static PlayerModeController Mode => PlayerModeController.Instance;
        private static KuzeyyakaAutoServiceComplex Svc => KuzeyyakaAutoServiceComplex.Instance;
        private static AutoServiceLiveActionRunner Runner => AutoServiceLiveActionRunner.Instance;
        private static int Money => SaveManager.Instance.Data.money;
        private static int Xp => SaveManager.Instance.Data.mechanicXp;

        private static Transform WorkPoint(string name)
        {
            var go = GameObject.Find("Work_" + name);
            return go ? go.transform : null;
        }

        /// <summary>Put Deniz just outside a work point (away from the car) and let the interact scan pick it.</summary>
        private static IEnumerator StandAt(string name, int bay, float outward = .5f)
        {
            Transform p = WorkPoint(name);
            if (!p) { Fail("missing work point " + name); yield break; }
            Vector3 center = bay == 0 ? KuzeyyakaAutoServiceComplex.Bay1Pos : KuzeyyakaAutoServiceComplex.Bay2Pos;
            Vector3 away = Vector3.ProjectOnPlane(p.position - center, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            // First free standing spot around the point (outside the car, posts, benches and walls).
            Vector3 pos = p.position;
            bool free = false;
            foreach (var dir in new[] { away, -away, side, -side, (away + side).normalized, (away - side).normalized })
            {
                if (free) break;
                foreach (float r in new[] { outward, outward + .35f, outward + .7f })
                {
                    Vector3 c = p.position + dir * r;
                    c.y = .12f;
                    if (Physics.CheckCapsule(c + Vector3.up * .45f, c + Vector3.up * 1.5f, .32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    pos = c; free = true; break;
                }
            }
            if (!free) Note($"no free spot around {name}, standing on the point");
            pos.y = .12f;
            Vector3 look = Vector3.ProjectOnPlane(p.position - pos, Vector3.up);
            Mode.FootController.TeleportTo(pos, look.sqrMagnitude > .01f ? Quaternion.LookRotation(look) : Quaternion.identity);
            yield return .7f;
        }

        private static Button[] CardButtons()
        {
            var card = GameObject.Find("Workshop interaction");
            return card && card.activeInHierarchy ? card.GetComponentsInChildren<Button>(false) : Array.Empty<Button>();
        }

        private static string Caption(Button b) => b ? b.GetComponentInChildren<Text>().text : "";

        private static string Captions()
        {
            var parts = new List<string>();
            foreach (var b in CardButtons()) parts.Add(Caption(b));
            return parts.Count == 0 ? "<no card>" : string.Join(" | ", parts);
        }

        private static string CardDetail()
        {
            var t = GameObject.Find("Request");
            return t ? t.GetComponent<Text>().text.Replace("\n", " / ") : "";
        }

        /// <summary>Tap a UI element at its screen centre through the EventSystem: fails if something else is on top.</summary>
        private static bool Tap(Graphic target)
        {
            if (!target || EventSystem.current == null) { Fail("no EventSystem / target for tap"); return false; }
            Canvas canvas = target.canvas;
            Camera cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, target.rectTransform.TransformPoint(target.rectTransform.rect.center));
            var ped = new PointerEventData(EventSystem.current) { position = screen, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, hits);
            if (hits.Count == 0) { Fail($"tap at {screen} hit nothing (wanted {target.name})"); return false; }
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            if (handler != target.gameObject && !target.transform.IsChildOf(handler ? handler.transform : null) &&
                !(handler && handler.transform.IsChildOf(target.transform)))
            {
                Fail($"tap on '{target.name}' blocked by '{(handler ? handler.name : hits[0].gameObject.name)}'");
                return false;
            }
            ped.pointerCurrentRaycast = ped.pointerPressRaycast = hits[0];
            ExecuteEvents.Execute(handler, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(handler, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(handler, ped, ExecuteEvents.pointerClickHandler);
            return true;
        }

        /// <summary>Press the card button whose caption contains one of the words (or slot 0), then play the action out.</summary>
        private static IEnumerator Press(string what, params string[] words)
        {
            var buttons = CardButtons();
            Button pick = null;
            foreach (var b in buttons)
            {
                string c = Caption(b);
                foreach (var w in words) if (c.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) { pick = b; break; }
                if (pick) break;
            }
            if (!pick && words.Length == 0 && buttons.Length > 0) pick = buttons[0];
            if (!pick) { Fail($"{what}: no button [{string.Join("/", words)}] in card: {Captions()}"); yield break; }
            Note($"{what}: tap '{Caption(pick)}'  (card: {Captions()})");
            if (!Tap(pick.targetGraphic)) yield break;
            yield return WatchAction(what);
        }

        private static IEnumerator WatchAction(string what)
        {
            yield return .15f;
            if (!Runner || !Runner.IsRunning) yield break;
            _actions++;
            var lockField = typeof(AutoServiceLiveActionRunner).GetField("_lockButton", BindingFlags.Instance | BindingFlags.NonPublic);
            var toolField = typeof(AutoServiceLiveActionRunner).GetField("_tool", BindingFlags.Instance | BindingFlags.NonPublic);
            var kindField = typeof(AutoServiceLiveActionRunner).GetField("_kind", BindingFlags.Instance | BindingFlags.NonPublic);
            float t = 0;
            bool shot = false;
            float gripMax = 0, meshMax = 0, held = 0;
            Animator anim = null;
            foreach (var a in Mode.FootController.GetComponentsInChildren<Animator>()) if (a.isHuman && a.avatar) { anim = a; break; }
            Transform meshHand = anim ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            while (Runner.IsRunning && t < 25f)
            {
                Camera cam = Camera.main;
                if (cam && Physics.CheckSphere(cam.transform.position, .08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    _cameraClips++;
                    if (_cameraClips < 6)
                    {
                        var hits = Physics.OverlapSphere(cam.transform.position, .08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        string names = string.Join(",", Array.ConvertAll(hits, h => h.name + "/" + (h.transform.parent ? h.transform.parent.name : "")));
                        Fail($"{what}: camera inside geometry at {cam.transform.position} [{names}] eye={Runner.LastCameraEye}");
                    }
                }
                var tool = toolField.GetValue(Runner) as Transform;
                var kind = (ServiceTool)kindField.GetValue(Runner);
                bool contact = kind is ServiceTool.Ratchet or ServiceTool.Pad or ServiceTool.Scanner or ServiceTool.Inspection;
                held = tool && tool.gameObject.activeSelf ? held + .05f : 0;
                if (tool && tool.gameObject.activeSelf && contact && held > .6f) // arm blend has settled
                {
                    if (Runner.LastTipGap > _worstTip) { _worstTip = Runner.LastTipGap; _worstTipAt = what; }
                    if (Runner.LastGripGap > _worstGrip) { _worstGrip = Runner.LastGripGap; _worstGripAt = what; }
                    gripMax = Mathf.Max(gripMax, Runner.LastGripGap);
                    if (meshHand) meshMax = Mathf.Max(meshMax, Vector3.Distance(meshHand.position, tool.position));
                    if (!shot && held > .9f && (_actions < 12 || _actions % 4 == 1)) { shot = true; Shot(what); }
                }
                var lockBtn = lockField.GetValue(Runner) as Button;
                if (lockBtn && lockBtn.enabled && Runner.Torque > .44f && Runner.Torque < .56f)
                {
                    Note($"{what}: torque locked at {Runner.Torque:0.00}");
                    Tap(lockBtn.targetGraphic);
                }
                t += .05f;
                yield return .05f;
            }
            if (Runner.IsRunning) Fail(what + ": action never finished");
            if (meshMax > 0) { Note($"{what}: visible hand-to-tool {meshMax:0.00} m"); if (meshMax > .25f) Fail($"{what}: visible hand not on the tool ({meshMax:0.00} m)"); }
            if (gripMax > 0) { Note($"{what}: hand-to-grip {gripMax:0.00} m"); if (gripMax > .2f) Fail($"{what}: tool not in the hand ({gripMax:0.00} m)"); }
            yield return .35f;
        }

        private static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (f != null) return f.GetValue(o);
            }
            return "?";
        }

        private static void Probe(string what)
        {
            var hum = Mode.FootController.GetComponentInChildren<ProceduralHumanoid>();
            var rt = Mode.FootController.GetComponentInChildren<MixamoPoseRetargeter>();
            var target = (Vector3)F(hum, "_dualRightTarget");
            Vector3 palm = hum.RightForearm ? hum.RightForearm.TransformPoint(Vector3.down * .305f) : Vector3.zero;
            Note($"PROBE {what}: dual={F(hum, "_hasDualAction")} rW={F(hum, "_dualRightWeight")} lean={F(hum, "_dualSpineLean")} upper={F(rt, "_upperBlend")} lower={F(rt, "_lowerBlend")} " +
                 $"procPalm→target={Vector3.Distance(palm, target):0.00} shoulder→target={Vector3.Distance(hum.RightForearm ? hum.RightForearm.parent.position : palm, target):0.00} retargeter={(rt ? rt.enabled.ToString() : "none")}");
        }

        private static void Shot(string label)
        {
            Camera cam = Camera.main;
            if (!cam) return;
            try
            {
                var rt = new RenderTexture(960, 540, 24);
                var prev = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prev;
                RenderTexture.active = rt;
                var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                Directory.CreateDirectory("Logs/AutoServiceShots");
                string file = $"Logs/AutoServiceShots/{_actions:00}_{_ctx}_{Sanitize(label)}.png";
                File.WriteAllBytes(file, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
            catch (Exception e) { Note("screenshot failed: " + e.Message); }
        }

        private static string Sanitize(string s)
        {
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++) if (!char.IsLetterOrDigit(chars[i])) chars[i] = '_';
            return new string(chars);
        }

        private static IEnumerator WaitParked(int bay, float max = 60f)
        {
            float t = 0;
            while (!Svc.HasParkedJob(bay) && t < max) { yield return .5f; t += .5f; }
            yield return 1.5f;
        }

        private static string Station(MechanicPartFault f) => f.Id switch
        {
            "brakes" or "susp" or "mod_rims" or "mod_lower" or "mod_neon" => "Wheel",
            "mod_spoiler" => "Rear",
            "mod_paint" or "mod_tint" => "Body",
            _ => "Hood"
        };

        private static string JobState(CustomerServiceJob j)
        {
            string s = $"{j.Accepted}{j.HoodOpen}{j.EngineChecked}{j.ObdConnected}{j.IsObdScanned}{j.IsInspected}{j.Verified}{j.Paid}|";
            foreach (var f in j.Faults) s += $"{f.Id}:{f.Stage}{(f.Discovered ? "d" : "")}{(f.IsFixed ? "f" : "")},";
            if (j.WashZones != null)
                for (int i = 0; i < j.WashZones.Length; i++) s += (int)KuzeyyakaAutoServiceComplex.GetWashPanelStage(j, i) + (j.WashZones[i] == WashZoneState.Waxed ? "w" : "");
            return s + $"{j.Vacuumed}{j.GlassDone}{j.TireShine}|lift{Svc.IsLiftUp(0)}";
        }

        // ------------------------------------------------------------------ scenario
        private static IEnumerator Play()
        {
            _ctx = "boot";
            float t = 0;
            while ((Svc == null || Mode == null || MainMenuController.Instance == null) && t < 40) { yield return .5f; t += .5f; }
            yield return 6f;
            if (Svc == null || Mode == null) { Fail("auto service or player missing in scene"); yield break; }
            Check(SceneManager.GetActiveScene().name == "GRIDROAM_GarageHarbor_Test", "running in the real GarageHarbor scene");

            _ctx = "menu";
            var menu = MainMenuController.Instance;
            if (menu && MainMenuController.IsMenuActive)
            {
                menu.EnterWorldAtSimulation(0); // "Oto Tamir & Modifiye" card → teleport
                t = 0;
                while (MainMenuController.IsMenuActive && t < 20) { yield return .5f; t += .5f; }
                yield return 3f;
            }
            else Fail("main menu was not active at boot");
            Vector3 p = Mode.FootController.transform.position;
            Mode.OnStatusMessage += m => Note("status: " + m.Replace("\n", " / "));
            Check(!MainMenuController.IsMenuActive && Vector2.Distance(new Vector2(p.x, p.z), new Vector2(113.5f, 25.5f)) < 3f,
                $"entered the auto service simulation from the main menu (Deniz at {p})");
            SaveManager.Instance.Data.money = 6000;
            if (Application.isBatchMode)
                foreach (var a in Mode.FootController.GetComponentsInChildren<Animator>())
                    a.cullingMode = AnimatorCullingMode.AlwaysAnimate; // nothing is "visible" without a Game view in batch mode

            yield return Decline();
            yield return Mechanic();
            yield return Wash();
            yield return Unreachable();
            _ctx = "done";
        }

        private static void RenderView(Vector3 pos, Vector3 look, float fov, int w, int h, string file)
        {
            Camera cam = Camera.main;
            var p0 = cam.transform.position; var r0 = cam.transform.rotation; float f0 = cam.fieldOfView, far0 = cam.farClipPlane;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
            cam.fieldOfView = fov;
            cam.farClipPlane = Mathf.Max(far0, 2500f);
            var rt = new RenderTexture(w, h, 24) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs/KeyArt");
            File.WriteAllBytes("Logs/KeyArt/" + file + ".png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            cam.transform.SetPositionAndRotation(p0, r0);
            cam.fieldOfView = f0; cam.farClipPlane = far0;
        }

        /// <summary>Renders only Deniz (moved to an empty layer) onto a transparent background, lit by the scene.</summary>
        private static void RenderCutout(Vector3 pos, Vector3 look, float fov, int size, string file)
        {
            var root = Mode.FootController.gameObject;
            var layers = new Dictionary<Transform, int>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) { layers[t] = t.gameObject.layer; t.gameObject.layer = 31; }
            var go = new GameObject("KeyArtCutoutCam");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(Camera.main);
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
            cam.fieldOfView = fov;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << 31;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs/KeyArt");
            File.WriteAllBytes("Logs/KeyArt/" + file + ".png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(go);
            foreach (var kv in layers) if (kv.Key) kv.Key.gameObject.layer = kv.Value;
        }

        private static IEnumerator KeyArt()
        {
            _ctx = "keyart";
            float t = 0;
            while ((MainMenuController.Instance == null || Mode == null) && t < 40) { yield return .5f; t += .5f; }
            yield return 5f;
            MainMenuController.Instance.EnterWorldAtSimulation(0);
            t = 0;
            while (MainMenuController.IsMenuActive && t < 20) { yield return .5f; t += .5f; }
            yield return 4f;
            foreach (var a in Mode.FootController.GetComponentsInChildren<Animator>())
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate; // batch mode has no visible renderers
            // Deniz on the Zümrüt Göleti fishing pier at sunset (pier tip from LakeFishingController).
            Vector3 pier = LakeFishingController.PierTipWorldPos;
            if (DayNightCycle.Instance) DayNightCycle.Instance.SetTimeOfDay(17.6f);
            Mode.FootController.TeleportTo(pier + new Vector3(.4f, .08f, 0), Quaternion.Euler(0, 90, 0));
            yield return 2f;
            var hum = Mode.FootController.GetComponentInChildren<ProceduralHumanoid>();
            Vector3 p = Mode.FootController.transform.position;
            Vector3 f = Mode.FootController.transform.forward, r = Mode.FootController.transform.right;
            int count = 0;
            // Real lake behind Deniz: camera on the shore side of the pier looking back over him at the lake.
            var shots = new List<(string n, Vector3 off, float up, float lookUp, float fov)>
            {
                ("near_l", f * 2.3f - r * .9f, 1.35f, 1.35f, 38),
                ("near_r", f * 2.3f + r * .9f, 1.35f, 1.35f, 38),
                ("low_l", f * 2.6f - r * .7f, .85f, 1.45f, 40),
                ("low_r", f * 2.6f + r * 1.1f, .85f, 1.45f, 40),
                ("mid_c", f * 3.2f + r * .2f, 1.25f, 1.2f, 44),
                ("wide_l", f * 3.6f - r * 1.6f, 1.1f, 1.1f, 50),
            };
            foreach (float hour in new[] { 17.2f, 18.0f, 18.5f })
            {
                if (DayNightCycle.Instance) DayNightCycle.Instance.SetTimeOfDay(hour);
                yield return 1.2f;
                foreach (var sh in shots)
                {
                    RenderView(p + sh.off + Vector3.up * sh.up, p + Vector3.up * sh.lookUp, sh.fov, 1024, 1024, $"real_{sh.n}_{hour * 10:000}");
                    count++;
                    yield return .1f;
                }
            }
            Note($"rendered {count} key-art frames");
        }

        private static IEnumerator MenuTags()
        {
            _ctx = "menu-tags";
            float t = 0;
            while ((MainMenuController.Instance == null || !MainMenuController.IsMenuActive) && t < 40) { yield return .5f; t += .5f; }
            yield return 4f;
            var menu = MainMenuController.Instance;
            if (!menu) { Fail("no main menu"); yield break; }
            menu.OpenDrawer(MenuDrawer.Simulations, true);
            yield return 1.5f;
            var labels = new List<string>();
            foreach (var txt in menu.GetComponentsInChildren<Text>(false))
                if (txt.name == "StatusLabel") labels.Add(txt.text);
            Note("status tags: " + string.Join(" | ", labels));
            Check(labels.Count == 5 && labels[0].Contains("GÜNCELLENDİ") && labels.FindAll(l => l.Contains("YAKINDA")).Count == 4,
                "auto service shows UPDATED, the other four show COMING SOON");
            // Overlay canvases are not drawn by Camera.Render: draw them through the camera for the screenshot.
            Camera cam = Camera.main;
            var canvases = new List<(Canvas c, RenderMode m, int o)>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.gameObject.activeInHierarchy)
                {
                    canvases.Add((c, c.renderMode, c.sortingOrder));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = cam.nearClipPlane + .05f;
                }
            yield return .3f;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            foreach (var c in canvases) { c.c.planeDistance = cam.nearClipPlane + .05f; }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs/AutoServiceShots");
            File.WriteAllBytes("Logs/AutoServiceShots/menu_simulations.png", tex.EncodeToPNG());
            foreach (var c in canvases) { c.c.renderMode = c.m; c.c.sortingOrder = c.o; }
            Note("menu screenshot saved");
        }

        private static IEnumerator Decline()
        {
            _ctx = "decline";
            yield return WaitParked(0);
            if (!Svc.HasParkedJob(0)) { Fail("no repair customer arrived"); yield break; }
            var job = Svc.GetJob(0);
            if (job.Accepted)
            {
                // The developer save held a job in progress: it was restored into the bay. Finish it first.
                Note($"restored job from save: {job.CarModel}, accepted={job.Accepted}, scanned={job.IsObdScanned}, complaint {job.ComplaintFaultId}");
                _ctx = "restored";
                yield return RepairLoop(job);
                _ctx = "decline";
                yield return WaitParked(0, 80f);
                if (!Svc.HasParkedJob(0)) { Fail("no customer after the restored job"); yield break; }
                job = Svc.GetJob(0);
            }
            int money = Money;
            yield return StandAt("MechanicGuest", 0, 1.0f);
            yield return Press("talk", "Konuş", "Talk");
            Note("customer says: " + CardDetail());
            yield return Press("decline", "Reddet", "Decline");
            yield return 1f;
            Check(job.Declined && !Svc.HasParkedJob(0) && Money == money, "declined customer leaves without payment");
        }

        private static IEnumerator Mechanic()
        {
            _ctx = "repair";
            yield return WaitParked(0, 80f);
            if (!Svc.HasParkedJob(0)) { Fail("no second repair customer"); yield break; }
            var job = Svc.GetJob(0);
            var npc = GameObject.Find("MechanicCustomerNPC");
            Vector3 door = KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(-1.63f, 0, .38f);
            Check(npc && Vector3.Distance(Flat(npc.transform.position), Flat(door)) < .6f, "customer got out of the car and waits by the door");
            Note($"job {job.CarModel}: complaint '{job.ComplaintTr}' → {job.ComplaintFaultId}; faults {string.Join(",", job.Faults.ConvertAll(f => f.Id))}");

            yield return StandAt("MechanicGuest", 0, 1.0f);
            yield return Press("talk", "Konuş", "Talk");
            string said = CardDetail();
            Check(said.Contains(job.ComplaintTr) || said.Contains(job.ComplaintEn), $"customer describes the real fault: \"{said}\"");
            yield return Press("accept", "Kabul", "Accept");
            Check(job.Accepted, "job accepted from the world card");
            yield return 6f;
            Vector3 bench = KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(-3.5f, 0, -2.94f);
            Check(npc && Vector3.Distance(Flat(npc.transform.position), Flat(bench)) < .3f, "customer walked to the waiting bench");
            Shot("customer_waiting");
            var hum = npc ? npc.GetComponentInChildren<ProceduralHumanoid>() : null;
            Check(hum && hum.IsSitting, "customer sits on the waiting bench");
            yield return RepairLoop(job);
        }

        private static IEnumerator RepairLoop(CustomerServiceJob job)
        {
            int moneyStart = Money, xpStart = Xp;
            bool interrupted = false;
            string last = "";
            int same = 0;
            for (int step = 0; step < 70 && !job.Paid; step++)
            {
                while (Svc.IsLiftMoving(0)) yield return .3f;
                string state = JobState(job);
                same = state == last ? same + 1 : 0;
                last = state;
                if (same >= 3) { Fail($"stuck (state {state}), card: {Captions()} / {CardDetail()}"); break; }

                if (Svc.IsJobComplete(0, out _))
                {
                    _ctx = "repair-deliver";
                    // Early delivery was refused all along; now talk to the customer at the bench.
                    yield return StandAt("MechanicGuest", 0, 1.0f);
                    yield return Press("talk", "Konuş", "Talk");
                    int m0 = Money, x0 = Xp;
                    yield return Press("deliver", "Teslim", "Hand over");
                    yield return .5f;
                    Check(job.Paid && Money > m0 && Xp > x0, $"delivery paid +{Money - m0} ₺, +{Xp - x0} XP, satisfaction {job.Satisfaction:0}");
                    Check(Svc.GetBayState(0) == ServiceBayState.DrivingOut, "customer drives away after delivery");
                    int m1 = Money;
                    Check(!Svc.TryDeliverCompletedCar(0, out _, out _) && Money == m1, "no second payment");
                    break;
                }
                if (!job.IsObdScanned)
                {
                    if (Svc.TryDeliverCompletedCar(0, out _, out string early)) Fail("delivered before diagnosis");
                    else if (step == 0) Note("early delivery refused: " + early);
                    yield return StandAt("Hood", 0);
                    yield return Press("hood step");
                    if (job.HoodOpen && step < 3) Shot("hood_open");
                    continue;
                }
                int idx = job.Faults.FindIndex(f => f.Discovered && !f.IsFixed && f.NeedsLift == Svc.IsLiftUp(0));
                if (idx >= 0)
                {
                    var f = job.Faults[idx];
                    if (!interrupted && !f.IsTuningMod)
                    {
                        // Walk away mid-work: nothing may be charged or advanced.
                        interrupted = true;
                        _ctx = "interrupt";
                        int m = Money, stage = f.Stage;
                        yield return StandAt(Station(f), 0);
                        var b = CardButtons();
                        if (b.Length > 0 && Tap(b[0].targetGraphic))
                        {
                            // Wait until Deniz is at the part with the tool out, then walk away mid-work.
                            var toolField = typeof(AutoServiceLiveActionRunner).GetField("_tool", BindingFlags.Instance | BindingFlags.NonPublic);
                            float w0 = 0;
                            while (Runner.IsRunning && w0 < 8 && !((toolField.GetValue(Runner) as Transform)?.gameObject.activeSelf ?? false)) { yield return .1f; w0 += .1f; }
                            Note($"interrupt after {w0:0.0}s, tool out={(toolField.GetValue(Runner) as Transform)?.gameObject.activeSelf}");
                            yield return .4f;
                            Mode.FootController.TeleportTo(KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(-3.2f, .12f, -6f), Quaternion.identity);
                            float w = 0;
                            while (Runner.IsRunning && w < 8) { yield return .2f; w += .2f; }
                            Check(!Runner.IsRunning && job.Faults[idx].Stage == stage && Money == m && !Mode.IsModalLocked,
                                $"interrupted {f.Id} stage {stage}: no progress, no charge, controls released");
                        }
                        _ctx = "repair";
                        continue;
                    }
                    yield return StandAt(Station(f), 0);
                    yield return Press($"{f.Id} {KuzeyyakaAutoServiceComplex.StageLabel(f, false)}");
                    continue;
                }
                bool needLiftToggle = job.Faults.Exists(f => f.Discovered && !f.IsFixed) ||
                                      (!job.IsInspected && !Svc.IsLiftUp(0)) || (job.IsInspected && Svc.IsLiftUp(0));
                if (!job.IsInspected && Svc.IsLiftUp(0))
                {
                    yield return StandAt("Wheel", 0);
                    yield return Press("under-car inspection", "incele", "Inspect");
                    continue;
                }
                if (needLiftToggle)
                {
                    yield return StandAt("Lift", 0, .2f);
                    yield return Press("lift", "Lift");
                    continue;
                }
                if (!job.Verified)
                {
                    if (Svc.TryDeliverCompletedCar(0, out _, out string pre)) Fail("delivered before the final check");
                    else Note("pre-check delivery refused: " + pre);
                    yield return StandAt("Hood", 0);
                    yield return Press("final check", "kontrol", "Check");
                    continue;
                }
                Fail("no next step found: " + state);
                break;
            }
            Check(job.Paid, "repair job completed end to end");
            Note($"repair money {Money - moneyStart:+0;-0} ₺ (parts spent included), XP +{Xp - xpStart}");
        }

        private static IEnumerator Wash()
        {
            _ctx = "wash";
            yield return WaitParked(1, 80f);
            if (!Svc.HasParkedJob(1)) { Fail("no wash customer"); yield break; }
            var job = Svc.GetJob(1);
            Note($"wash package {job.WashPackage}");
            yield return StandAt("WashGuest", 1, 1.0f);
            yield return Press("talk", "Konuş", "Talk");
            Note("customer says: " + CardDetail());
            yield return Press("accept", "Kabul", "Accept");
            Check(job.Accepted, "wash job accepted");

            string[] sideOf = { "FrontWash", "LeftWash", "LeftWash", "RightWash", "FrontWash", "RearWash", "RearWash", "RightWash", "LeftWash", "LeftWash", "RightWash" };
            var patches = new GameObject[8];
            var car = GameObject.Find("CustomerCar_Wash");
            for (int i = 0; i < 8; i++) { var tr = car ? car.transform.Find("MudPatch_" + i) : null; patches[i] = tr ? tr.gameObject : null; }

            string last = "";
            int same = 0;
            bool visualsChecked = false;
            for (int step = 0; step < 90 && !job.Paid; step++)
            {
                if (Svc.IsJobComplete(1, out _))
                {
                    _ctx = "wash-deliver";
                    yield return StandAt("WashGuest", 1, 1.0f);
                    yield return Press("talk", "Konuş", "Talk");
                    int m0 = Money, x0 = Xp;
                    yield return Press("deliver", "Teslim", "Hand over");
                    yield return .5f;
                    Check(job.Paid && Money > m0 && Xp > x0, $"wash delivery paid +{Money - m0} ₺, +{Xp - x0} XP");
                    int m1 = Money;
                    Check(!Svc.TryDeliverCompletedCar(1, out _, out _) && Money == m1, "no second wash payment");
                    break;
                }
                string state = JobState(job);
                same = state == last ? same + 1 : 0;
                last = state;
                if (same >= 4) { Fail($"wash stuck (state {state}), card: {Captions()} / {CardDetail()}"); break; }

                int zone = -1;
                for (int i = 0; i < 8 && zone < 0; i++)
                    if (KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, i) != WashPanelStage.Clean ||
                        (job.PackageNeedsDetail && job.WashZones[i] != WashZoneState.Waxed)) zone = i;
                if (zone < 0)
                {
                    if (job.PackageNeedsInterior && !job.Vacuumed) zone = 8;
                    else if (job.PackageNeedsInterior && !job.GlassDone) zone = 9;
                    else if (job.PackageNeedsDetail && !job.TireShine) zone = 10;
                }
                if (zone < 0) { Fail("wash: nothing left but job not complete: " + state); break; }

                if (!visualsChecked && zone == 0 && job.WashZones[0] == WashZoneState.Dirty && step == 0)
                {
                    if (Svc.TryDeliverCompletedCar(1, out _, out string early)) Fail("delivered a dirty car"); else Note("dirty delivery refused: " + early);
                }
                yield return StandAt(sideOf[zone], 1, .3f);
                var buttons = CardButtons();
                bool onlyCycle = buttons.Length == 1 && Caption(buttons[0]).Contains("›");
                if (onlyCycle) { yield return 1f; continue; } // foam soaking
                var before = zone < 8 ? KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, zone) : WashPanelStage.Dirty;
                yield return Press($"zone {zone} {before}", "Köpükle", "Süngerle", "Tazyikli", "Mikrofiber", "Cilala", "süpür", "Camları", "Lastikleri", "Foam", "Scrub", "rinse", "Wipe", "Wax", "Vacuum", "windows", "tyres");
                if (zone < 8 && patches[zone])
                {
                    var after = KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, zone);
                    var r = patches[zone].GetComponent<Renderer>();
                    string mat = patches[zone].activeSelf && r ? r.sharedMaterial.name : "hidden";
                    if (after == WashPanelStage.Foamed && !mat.Contains("foam")) Fail($"zone {zone} foamed but patch shows {mat}");
                    if (after == WashPanelStage.Rinsed && patches[zone].activeSelf && !job.Streaked[zone]) Fail($"zone {zone} rinsed but dirt patch still visible");
                    if (zone == 0 && after != before) { Note($"zone 0 {before}→{after}, patch={mat}"); visualsChecked = true; }
                    if (zone == 0 && after == WashPanelStage.Foamed) Shot("foamed_hood");
                }
            }
            Check(job.Paid, "wash job completed end to end");
        }

        /// <summary>A work spot inside a wall must never run the action callback.</summary>
        private static IEnumerator Unreachable()
        {
            _ctx = "unreachable";
            Mode.FootController.TeleportTo(KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(-3.2f, .12f, -6f), Quaternion.identity);
            yield return .5f;
            Vector3 inside = Vector3.zero;
            bool found = false;
            for (float x = -6f; x <= 6f && !found; x += .25f)
                for (float z = -2f; z <= 8f && !found; z += .25f)
                {
                    Vector3 c = KuzeyyakaAutoServiceComplex.Bay1Pos + new Vector3(x, .9f, z);
                    foreach (var col in Physics.OverlapSphere(c, .05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        if (col.GetComponentInParent<KuzeyyakaAutoServiceComplex>() && !col.GetComponentInParent<Rigidbody>() &&
                            col.bounds.size.y > 2f) { inside = new Vector3(c.x, 0, c.z); found = true; break; }
                }
            if (!found) { Note("no wall cell found for the unreachable test"); yield break; }
            bool ran = false;
            int money = Money;
            AutoServiceLiveActionRunner.EnsureInstance().RunAction(inside, inside + Vector3.up, "unreachable", Color.red, false, 1.2f, -1, () => ran = true);
            float t = 0;
            while ((Runner.IsRunning || t < .5f) && t < 20) { yield return .2f; t += .2f; }
            Check(!ran && Money == money && !Mode.IsModalLocked, $"spot inside a wall at {inside}: callback not run, controls released");
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }
}
#endif
