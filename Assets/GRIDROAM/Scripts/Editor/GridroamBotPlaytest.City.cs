#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode city: a deep city playtest. Unlike "explore" (press interact, check for exceptions) every step
    /// checks the OUTCOME the player would expect:
    ///   1. every interactable kind: did anything react (dead prompt?), does the player get control back,
    ///      is the camera still on the player, money never negative, broke-player purchases refused
    ///   2. services: fuel pump fills the tank, garage / ATM repair the car
    ///   3. rides: bicycle / motorcycle / town vehicles actually move and can be left
    ///   4. phone: every tab opens, fast travel to every landmark lands on solid ground and is walkable
    ///   5. police: wanted stars, taxi refused while wanted, clearing works
    ///   6. knockout: player at 0 HP recovers with control
    ///   7. day/night jump, save data JSON round trip
    ///   8. driving a lap of the traffic route with a pure-pursuit driver: stuck spots, flips, invisible walls
    /// A watchdog runs every frame for the whole run (time scale stuck, modal lock stuck, frame spikes,
    /// duplicate singletons / listeners / event systems, NaN, falling, money &lt; 0).
    /// Report: Logs/BotCityReport.txt. Run: -botMode city -botSeconds 1800 [-botCityOnly kinds,services,rides,phone,police,knockout,time,save,drive,competitions,menus]
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        // ------------------------------------------------------------------ watchdog
        private static double _wdNext, _wdTimeScaleOffSince = -1, _wdModalSince = -1, _wdLastFrame;
        private static readonly HashSet<string> _wdOnce = new HashSet<string>();
        private static readonly List<string> _statusLog = new List<string>();
        private static int _bugCount;

        private static void Bug(string msg)
        {
            _bugCount++;
            Note("BUG: " + msg);
        }

        private static void WdOnce(string key, string msg)
        {
            if (_wdOnce.Add(key)) Bug(msg);
        }

        private static void Watchdog()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Watchdog; return; }
            double now = EditorApplication.timeSinceStartup;
            double frame = now - _wdLastFrame;
            _wdLastFrame = now;
            if (frame > 0.6 && frame < 30 && _context != "boot") WdOnce("spike|" + _context, $"frame hitch {frame * 1000:F0} ms during '{_context}'");
            if (now < _wdNext || Mode == null) return;
            _wdNext = now + 0.5;

            bool menu = MainMenuController.IsMenuActive;
            if (!menu && Mathf.Abs(Time.timeScale - 1f) > 0.01f)
            {
                if (_wdTimeScaleOffSince < 0) _wdTimeScaleOffSince = now;
                else if (now - _wdTimeScaleOffSince > 6) WdOnce("ts|" + Time.timeScale.ToString("F2"), $"Time.timeScale stuck at {Time.timeScale:F2} for 6s+ with no menu open (during '{_context}', fixedDt={Time.fixedDeltaTime:F4})");
            }
            else _wdTimeScaleOffSince = -1;
            if (!menu && Mathf.Abs(Time.timeScale - 1f) < 0.01f && Mathf.Abs(Time.fixedDeltaTime - 0.02f) > 0.001f)
                WdOnce("fdt", $"Time.fixedDeltaTime left at {Time.fixedDeltaTime:F4} while timeScale=1 (physics runs at the wrong rate) during '{_context}'");

            if (Mode.IsModalLocked)
            {
                if (_wdModalSince < 0) _wdModalSince = now;
                else if (now - _wdModalSince > 45 && !_context.StartsWith("menu")) WdOnce("modal|" + DescribeModal(), $"modal lock held 45s+: {DescribeModal()} (during '{_context}')");
            }
            else _wdModalSince = -1;

            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                if (sm.Data.money < 0) WdOnce("money<0|" + _context, $"money went negative ({sm.Data.money}) during '{_context}'");
                if (float.IsNaN(sm.Data.health) || float.IsNaN(sm.Data.hunger) || float.IsNaN(sm.Data.energy)) WdOnce("needsnan", "player needs became NaN during " + _context);
            }
            Vector3 p = Mode.ActiveWorldPosition;
            if (float.IsNaN(p.x + p.y + p.z)) WdOnce("posnan|" + _context, "player position NaN during " + _context);
            else if (p.y < -12f) WdOnce("fall|" + _context, $"player fell through the world at {p:F1} during '{_context}'");

            if (now - _wdDupCheck > 1)
            {
                _wdDupCheck = now;
                int listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(l => l.enabled);
                if (listeners != 1) WdOnce("al" + listeners, $"{listeners} active AudioListeners (should be 1) during '{_context}'");
                int es = UnityEngine.Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
                if (es != 1) WdOnce("es" + es, $"{es} EventSystems (should be 1) during '{_context}'");
                int pmc = UnityEngine.Object.FindObjectsByType<PlayerModeController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
                if (pmc != 1) WdOnce("pmc" + pmc, $"{pmc} PlayerModeControllers during '{_context}'");
                Camera cam = Camera.main;
                if (cam == null) WdOnce("nocam|" + _context, "no main camera during " + _context);
                else if (!menu && Mode.CurrentMode == ControlMode.OnFoot && !InteriorZone.IsPlayerInsideAny &&
                         Vector3.Distance(cam.transform.position, p) > 30f)
                {
                    if (_wdCamFarSince < 0) _wdCamFarSince = now;
                    else if (now - _wdCamFarSince > 4)
                        WdOnce("camfar|" + _context, $"camera stays {Vector3.Distance(cam.transform.position, p):F0} m away from the on-foot player for 4 s+ during '{_context}'");
                }
                else _wdCamFarSince = -1;
            }
        }
        private static double _wdDupCheck, _wdCamFarSince = -1;

        // ------------------------------------------------------------------ snapshots
        private struct Snap
        {
            public int Money, Status, Buttons;
            public ControlMode Mode;
            public Vector3 Pos;
            public bool Modal, Phone, Dialogue, Held, Inside, MoveEnabled;
            public float Health, Hunger, Energy, Hour, Fuel, CarHp;
            public int Wanted;
            public int Bubbles;
            public float World; // pose hash of the interactable's own hierarchy (doors, machines, props)

            public string Diff(Snap b)
            {
                var d = new List<string>();
                if (Money != b.Money) d.Add($"money {Money}→{b.Money}");
                if (Status != b.Status) d.Add("status msg");
                if (Mode != b.Mode) d.Add($"mode {Mode}→{b.Mode}");
                if (Vector3.Distance(Pos, b.Pos) > 1.5f) d.Add($"moved {Vector3.Distance(Pos, b.Pos):F1}m");
                if (Modal != b.Modal) d.Add("modal " + b.Modal);
                if (Phone != b.Phone) d.Add("phone");
                if (Dialogue != b.Dialogue) d.Add("dialogue");
                if (Held != b.Held) d.Add("held " + b.Held);
                if (Inside != b.Inside) d.Add("inside " + b.Inside);
                if (MoveEnabled != b.MoveEnabled) d.Add("movement " + b.MoveEnabled);
                if (Mathf.Abs(Health - b.Health) > 0.5f) d.Add($"hp {Health:F0}→{b.Health:F0}");
                if (Mathf.Abs(Hunger - b.Hunger) > 0.5f) d.Add($"hunger {Hunger:F0}→{b.Hunger:F0}");
                if (Mathf.Abs(Energy - b.Energy) > 0.5f) d.Add($"energy {Energy:F0}→{b.Energy:F0}");
                if (Mathf.Abs(Mathf.DeltaAngle(Hour * 15f, b.Hour * 15f)) > 7.5f) d.Add($"hour {Hour:F1}→{b.Hour:F1}");
                if (Mathf.Abs(Fuel - b.Fuel) > 0.01f) d.Add($"fuel {Fuel:F2}→{b.Fuel:F2}");
                if (Mathf.Abs(CarHp - b.CarHp) > 0.01f) d.Add($"carHp {CarHp:F2}→{b.CarHp:F2}");
                if (Wanted != b.Wanted) d.Add($"wanted {Wanted}→{b.Wanted}");
                if (Buttons != b.Buttons) d.Add($"ui buttons {Buttons}→{b.Buttons}");
                if (Bubbles != b.Bubbles) d.Add("speech bubble");
                if (Mathf.Abs(World - b.World) > 0.01f) d.Add("object moved/animated");
                return string.Join(", ", d);
            }
        }

        private static Transform _snapSubject;

        private static float PoseHash(Transform root)
        {
            if (root == null) return 0f;
            float h = 0f;
            int n = 0;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
            {
                if (++n > 80) break;
                h += t.localPosition.x * 1.3f + t.localPosition.y * 1.7f + t.localPosition.z * 1.1f + t.localRotation.x + t.localRotation.y * 2f + t.localRotation.z * 3f + (t.gameObject.activeSelf ? 0.5f : 0f);
            }
            return h;
        }

        private static Snap TakeSnap()
        {
            SaveManager sm = SaveManager.Instance;
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            SedanVehicleController car = Mode.CurrentVehicle != null ? Mode.CurrentVehicle : Mode.PlayerSedan;
            VehicleDamageSystem dmg = car != null ? car.GetComponent<VehicleDamageSystem>() : null;
            return new Snap
            {
                Money = sm != null ? sm.Data.money : 0,
                Status = _statusLog.Count,
                Buttons = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(b => b.isActiveAndEnabled),
                Mode = Mode.CurrentMode,
                Pos = Mode.ActiveWorldPosition,
                Modal = Mode.IsModalLocked,
                Phone = PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen,
                Dialogue = OurWorld.Missions.MissionManager.Instance != null && OurWorld.Missions.MissionManager.Instance.IsDialoguePlaying,
                Held = CarryableProp.CurrentlyHeld != null,
                Inside = InteriorZone.IsPlayerInsideAny,
                MoveEnabled = !Equals(Priv(Mode.FootController, "_movementEnabled"), false),
                Health = needs != null ? needs.Health : 0f,
                Hunger = needs != null ? needs.Hunger : 0f,
                Energy = needs != null ? needs.Energy : 0f,
                Hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 0f,
                Fuel = car != null ? car.Fuel : 0f,
                CarHp = dmg != null ? dmg.HealthNormalized : 1f,
                Wanted = PoliceWantedSystem.Instance != null ? PoliceWantedSystem.Instance.WantedLevel : 0,
                Bubbles = GameObject.Find("OurWorld_NpcSpeechBubbles") is GameObject bub ? bub.GetComponentsInChildren<Canvas>(false).Length : 0,
                World = PoseHash(_snapSubject),
            };
        }

        private static void SetMoney(int amount)
        {
            if (SaveManager.Instance != null) SaveManager.Instance.Data.money = amount;
        }

        private static bool CityStep(string name)
        {
            string only = Arg("-botCityOnly", "");
            return string.IsNullOrEmpty(only) || only.Split(',').Contains(name);
        }

        // ------------------------------------------------------------------ the run
        private static IEnumerator PlayCity()
        {
            _context = "boot";
            _wdLastFrame = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Watchdog;
            EditorApplication.update += Watchdog;
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            if (Mode == null || Hub == null) { Note("FATAL: PlayerModeController/InputHub missing"); yield break; }
            yield return CloseEverything();
            Mode.OnStatusMessage += m => { if (!string.IsNullOrEmpty(m)) _statusLog.Add($"[{_context}] {m.Replace('\n', ' ')}"); };
            if (SaveManager.Instance != null) SaveManager.Instance.Data.hasVehicleKeys = true;
            Vector3 home = Mode.ActiveWorldPosition;
            Note($"city bot start at {home:F1}");

            if (CityStep("kinds")) { yield return CityKinds(); yield return BackHome(home); }
            if (CityStep("services")) { yield return CityServices(); yield return BackHome(home); }
            if (CityStep("rides")) { yield return CityRides(); yield return BackHome(home); }
            if (CityStep("phone")) { yield return CityPhone(); yield return BackHome(home); }
            if (CityStep("police")) { yield return CityPolice(); yield return BackHome(home); }
            if (CityStep("knockout")) { yield return CityKnockout(); yield return BackHome(home); }
            if (CityStep("time")) { yield return CityTime(); }
            if (CityStep("save")) CitySaveRoundTrip();
            if (CityStep("drive")) { yield return CityDrive(); yield return BackHome(home); }
            if (CityStep("competitions")) { yield return CityCompetitions(); yield return BackHome(home); }
            if (CityStep("menus")) { yield return CityMenus(); yield return BackHome(home); }

            _context = "summary";
            Note($"city bot done: {_bugCount} bug notes, {Issues.Count} unique errors/exceptions, {_statusLog.Count} status messages seen");
            EditorApplication.update -= Watchdog;
        }

        private static IEnumerator BackHome(Vector3 home)
        {
            _context = "reset";
            yield return CloseEverything();
            if (PoliceWantedSystem.Instance != null) PoliceWantedSystem.Instance.ClearWantedQuietly();
            if (Mode.CurrentMode == ControlMode.OnFoot) Mode.FootController.TeleportTo(Ground(home), Quaternion.identity);
            if (PlayerNeedsController.Instance != null) PlayerNeedsController.Instance.SetHealth(100f);
            SetMoney(500);
            yield return 1f;
        }

        /// <summary>After an interaction is closed: the player must be on foot, able to move and actually move.</summary>
        private static IEnumerator CheckControlBack(string what)
        {
            yield return CloseEverything();
            if (Mode.CurrentMode != ControlMode.OnFoot) { Bug($"{what}: still in mode {Mode.CurrentMode} after closing everything"); Mode.SetOnFootMode(true); yield return 0.3f; }
            if (Equals(Priv(Mode.FootController, "_movementEnabled"), false))
            {
                for (int i = 0; i < 20 && Equals(Priv(Mode.FootController, "_movementEnabled"), false); i++) yield return 0.5f;
                if (Equals(Priv(Mode.FootController, "_movementEnabled"), false)) { Bug($"{what}: movement still disabled 10s after closing (" + PlayerDiag(Mode.ActiveWorldPosition) + ")"); Mode.FootController.SetMovementEnabled(true); }
            }
            if (Mathf.Abs(Time.timeScale - 1f) > 0.01f && !MainMenuController.IsMenuActive) Bug($"{what}: timeScale={Time.timeScale:F2} after closing");
            // on-foot HUD buttons must come back (4v4 arena used to leave Sprint/Jump hidden for good)
            yield return 0.3f;
            var hud = UnityEngine.Object.FindAnyObjectByType<GameHUDController>();
            Transform foot = hud != null ? Priv(hud, "onFootControlsRoot") is GameObject g ? g.transform : null : null;
            if (foot != null && Mode.CurrentMode == ControlMode.OnFoot)
            {
                var missing = new[] { "Btn_Sprint", "Btn_Attack", "Btn_Jump" }
                    .Where(n => { Transform t = foot.Find(n); return t != null && !t.gameObject.activeInHierarchy; }).ToList();
                if (!foot.gameObject.activeInHierarchy) missing.Insert(0, "OnFootControls");
                if (missing.Count > 0) Bug($"{what}: on-foot buttons still hidden afterwards: {string.Join(", ", missing)}");
            }
        }

        // ------------------------------------------------------------------ 1. every kind
        private static readonly HashSet<InteractableKind> PaidKinds = new HashSet<InteractableKind>
        {
            InteractableKind.ShopCounter, InteractableKind.VendingMachine, InteractableKind.FuelPump, InteractableKind.ShopItem,
            InteractableKind.FarmMarket, InteractableKind.CarWashStation, InteractableKind.HomeDecorBoard
        };

        private static IEnumerator CityKinds()
        {
            Mode.RefreshInteractablesCache();
            var rng = new System.Random(77);
            if (Arg("-botKindIds", "").Contains("mall")) { Mode.FootController.TeleportTo(KuzeyPlazaMallBuilder.MallCenter + new Vector3(3f, 0.2f, -9f), Quaternion.identity); yield return 3f; Mode.RefreshInteractablesCache(); } // the inside of the mall sleeps until you are near
            InteractableTrigger[] all = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(t => t != null && t.enabled).ToArray();
            string only = Arg("-botKindIds", ""); // regular expression on the id: test just these (with a high -botPerKind)
            if (only.Length > 0) all = all.Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.InteractableId ?? "", only)).ToArray();
            int perKind = int.Parse(Arg("-botPerKind", "4"));
            var picks = all.GroupBy(t => t.Kind).SelectMany(g => g.OrderBy(_ => rng.Next()).Take(perKind)).ToList();
            Note($"[kinds] {all.Length} interactables in {all.Select(t => t.Kind).Distinct().Count()} kinds; testing {picks.Count} ({perKind}/kind)");
            var dead = new Dictionary<InteractableKind, List<string>>();
            var unreachable = new Dictionary<InteractableKind, int>();

            foreach (InteractableTrigger t in picks)
            {
                if (t == null || !t.isActiveAndEnabled) continue;
                if (t.Kind == InteractableKind.FuelPump) continue; // used from the car only (tested in services)
                string label = $"{t.Kind} '{t.InteractableId}' ({t.name}) @ {t.transform.position:F0}";
                _context = "kind " + label;
                yield return CloseEverything();
                SetMoney(PaidKinds.Contains(t.Kind) && rng.Next(2) == 0 ? 0 : 500);
                int moneyBefore = SaveManager.Instance.Data.money;

                // stand next to it on the near side
                Vector3 tp = t.transform.position;
                Vector3 dir = Mode.ActiveWorldPosition - tp; dir.y = 0;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                Vector3 stand = Ground(tp + dir.normalized * Mathf.Min(1.3f, t.InteractionRadius * 0.55f));
                Mode.FootController.TeleportTo(stand, Quaternion.LookRotation(-dir.normalized));
                yield return 0.7f;
                if (Mode.NearestInteractable != t)
                {
                    // try the other three sides before calling it unreachable
                    bool found = false; string tried = $" radius {t.InteractionRadius:F1}";
                    foreach (Vector3 side in new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left })
                    {
                        Mode.FootController.TeleportTo(Ground(tp + side * Mathf.Min(1.3f, t.InteractionRadius * 0.55f)), Quaternion.LookRotation(-side));
                        yield return 0.5f;
                        if (Mode.NearestInteractable == t) { found = true; break; }
                        tried += $" [{Mode.ActiveWorldPosition - tp:F1} d{Vector3.Distance(Mode.ActiveWorldPosition, tp):F1}]" + (Physics.Linecast(Mode.ActiveWorldPosition + Vector3.up * 1.15f, tp + Vector3.up * (t.Kind == InteractableKind.ShopItem ? .12f : .85f), out RaycastHit wall, ~0, QueryTriggerInteraction.Ignore) ? $"<{wall.collider.name} top {wall.collider.bounds.max.y - Mode.ActiveWorldPosition.y:F1}>" : "<clear>");
                    }
                    if (!found)
                    {
                        unreachable[t.Kind] = unreachable.TryGetValue(t.Kind, out int u) ? u + 1 : 1;
                        if (unreachable[t.Kind] <= (only.Length > 0 ? 40 : 2)) Note($"no prompt next to {label}: nearest={Mode.NearestInteractable?.InteractableId ?? "none"}{tried}");
                        continue;
                    }
                }

                _snapSubject = t.transform.parent != null && t.transform.parent.childCount < 40 ? t.transform.parent : t.transform;
                Snap before = TakeSnap();
                Hub.TriggerTouchInteract();
                yield return 1.6f;
                Snap after = TakeSnap();
                string diff = before.Diff(after);
                if (string.IsNullOrEmpty(diff))
                {
                    // second press (two-step interactions like ATM "press again")
                    Hub.TriggerTouchInteract();
                    yield return 1.4f;
                    after = TakeSnap();
                    diff = before.Diff(after);
                }
                if (string.IsNullOrEmpty(diff))
                {
                    if (!dead.TryGetValue(t.Kind, out List<string> l)) dead[t.Kind] = l = new List<string>();
                    l.Add($"{t.InteractableId}@{tp:F0}");
                }
                if (moneyBefore == 0 && after.Money < 0) Bug($"{label}: broke player went to {after.Money} ₺");
                if (moneyBefore == 0 && after.Money == 0 && (after.Hunger > before.Hunger + 0.5f || after.Energy > before.Energy + 1f) && PaidKinds.Contains(t.Kind))
                    Bug($"{label}: broke player got the item for free ({before.Diff(after)})");
                if (after.Money - moneyBefore > 2000) Bug($"{label}: gave {after.Money - moneyBefore} ₺ in one interaction");

                // play a little in whatever mode we ended up in
                if (Mode.CurrentMode != ControlMode.OnFoot || Mode.IsModalLocked)
                {
                    Hub.SetTouchMove(new Vector2(0.2f, 1f));
                    yield return 1f;
                    Hub.SetTouchMove(Vector2.zero);
                }
                yield return CheckControlBack(label);
                if (rng.Next(3) == 0)
                {
                    Vector3 s = Mode.ActiveWorldPosition;
                    Hub.SetTouchMove(new Vector2(0f, -1f));
                    yield return 1.2f;
                    Hub.SetTouchMove(Vector2.zero);
                    if (Vector3.Distance(s, Mode.ActiveWorldPosition) < 0.3f && !Mode.IsModalLocked)
                        Note($"info: could not step back from {label} (stuck against something? {PlayerDiag(s)})");
                }
            }
            foreach (var kv in dead)
                Bug($"DEAD prompt — interact shows but nothing happens: {kv.Key} x{kv.Value.Count}: {string.Join(" ", kv.Value.Take(6))}");
            if (unreachable.Count > 0) Note("[kinds] prompt never shown (unreachable/blocked) by kind: " + string.Join(", ", unreachable.Select(kv => kv.Key + ":" + kv.Value)));
        }

        // ------------------------------------------------------------------ 2. services
        private static IEnumerator CityServices()
        {
            _context = "services";
            yield return EnsureDriving();
            SedanVehicleController car = Mode.CurrentVehicle;
            if (car == null) { Bug("services: could not drive the player sedan"); yield break; }
            VehicleDamageSystem dmg = car.GetComponent<VehicleDamageSystem>();
            FieldInfo hpField = typeof(VehicleDamageSystem).GetField("_health", BindingFlags.Instance | BindingFlags.NonPublic);

            // --- fuel pump
            InteractableTrigger pump = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(t => t.Kind == InteractableKind.FuelPump).OrderBy(t => (t.transform.position - car.transform.position).sqrMagnitude).FirstOrDefault();
            if (pump == null) Bug("services: no fuel pump in the world");
            else
            {
                _context = $"fuel pump '{pump.InteractableId}' @ {pump.transform.position:F0}";
                car.SetFuel(0.08f);
                SetMoney(500);
                Vector3 side = Vector3.ProjectOnPlane(pump.transform.right, Vector3.up).normalized;
                if (side.sqrMagnitude < 0.1f) side = Vector3.right;
                car.TeleportAndReset(Ground(pump.transform.position + side * 2.6f) + Vector3.up * 0.3f, Quaternion.LookRotation(Vector3.Cross(side, Vector3.up)));
                yield return 1.5f;
                Snap b = TakeSnap();
                Mode.RefreshInteractablesCache();
                yield return 0.5f;
                bool fromCar = Mode.NearestInteractable == pump;
                if (fromCar) { Hub.TriggerTouchInteract(); yield return 4f; }
                if (car.Fuel < 0.2f)
                {
                    // on foot at the pump
                    Mode.TryExitVehicle();
                    yield return 1.2f;
                    yield return WalkInto(pump.transform.position + side * 0.9f);
                    Mode.RefreshInteractablesCache();
                    yield return 0.5f;
                    if (Mode.NearestInteractable == pump) { Hub.TriggerTouchInteract(); yield return 4f; Hub.TriggerTouchInteract(); yield return 3f; }
                    else Note($"fuel pump: no prompt on foot either (nearest={Mode.NearestInteractable?.InteractableId ?? "none"})");
                }
                Snap a = TakeSnap();
                Note($"fuel pump: fromCar={fromCar} fuel {b.Fuel:F2}→{car.Fuel:F2} money {b.Money}→{a.Money}");
                if (car.Fuel < 0.2f) Bug($"fuel pump did not refuel the car (fuel {car.Fuel:F2}) — {b.Diff(a)}");
                else if (a.Money >= b.Money) Bug("fuel pump refuelled for free");
                yield return CloseEverything();
                yield return EnsureDriving();
            }

            // --- garage repair (free) and ATM repair (paid)
            if (dmg == null || hpField == null) { Bug("services: sedan has no VehicleDamageSystem"); yield break; }
            float maxHp = 100f;
            FieldInfo mf = typeof(VehicleDamageSystem).GetField("maxHealth", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mf != null) maxHp = Convert.ToSingle(mf.GetValue(dmg));

            if (RepairServiceLocator.Instance != null)
            {
                foreach (RepairServiceLocator.RepairSpot spot in RepairServiceLocator.Instance.Spots.Where(x => x.Position != RepairServiceLocator.ServicePosition).ToList()) // the bay has its own bot
                {
                    _context = $"repair at {spot.NameTr} @ {spot.Position:F0}";
                    yield return EnsureDriving();
                    car = Mode.CurrentVehicle;
                    if (car == null) break;
                    hpField.SetValue(dmg, maxHp * 0.25f);
                    SetMoney(500);
                    Vector3 approach = SedanVehicleController.FindClearSpot(car, Ground(spot.Position) + Vector3.up * 0.3f, Quaternion.identity);
                    car.TeleportAndReset(approach, Quaternion.identity);
                    yield return 1f;
                    Hub.SetTouchBrake(true);
                    yield return 1.5f;
                    Hub.ClearDrivingTouchInputs();
                    yield return 2f;
                    if (dmg.HealthNormalized < 0.5f)
                    {
                        Mode.RefreshInteractablesCache();
                        yield return 0.4f;
                        for (int press = 0; press < 2 && dmg.HealthNormalized < 0.5f; press++)
                        {
                            if (Mode.NearestInteractable != null) { Hub.TriggerTouchInteract(); yield return 3f; }
                        }
                    }
                    if (dmg.HealthNormalized < 0.5f && Mode.IsDriving)
                    {
                        Mode.TryExitVehicle();
                        yield return 1.2f;
                        Mode.RefreshInteractablesCache();
                        yield return 0.5f;
                        for (int press = 0; press < 2 && dmg.HealthNormalized < 0.5f; press++)
                        {
                            if (Mode.NearestInteractable != null) { Hub.TriggerTouchInteract(); yield return 3f; }
                        }
                    }
                    if (dmg.HealthNormalized < 0.5f)
                    {
                        // a player parks next to the terminal, gets out and uses it on foot (ATMs sit on shop facades)
                        if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return 1.2f; }
                        InteractableTrigger term = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                            .Where(t => t.Kind == InteractableKind.AtmTerminal || t.Kind == InteractableKind.CarWashStation)
                            .OrderBy(t => Vector3.Distance(t.transform.position, spot.Position)).FirstOrDefault();
                        if (term != null && Vector3.Distance(term.transform.position, spot.Position) < 12f)
                        {
                            float r = Mathf.Min(1.3f, term.InteractionRadius * 0.55f);
                            foreach (Vector3 side in new[] { term.transform.forward, -term.transform.forward, term.transform.right, -term.transform.right })
                            {
                                Vector3 sd = Flat(side).normalized;
                                Mode.FootController.TeleportTo(Ground(term.transform.position + sd * r), Quaternion.LookRotation(-sd));
                                yield return 0.6f;
                                if (Mode.NearestInteractable == term) break;
                            }
                            if (Mode.NearestInteractable == term)
                            {
                                // ATM: first press previews the service, second press within 6 s confirms it
                                for (int press = 0; press < 4 && dmg.HealthNormalized < 0.5f; press++) { Hub.TriggerTouchInteract(); yield return 2.6f; }
                                if (dmg.HealthNormalized < 0.5f) yield return 6f; // car wash runs a short sequence
                            }
                            else Note($"repair at {spot.NameTr}: no prompt at the terminal (nearest={Mode.NearestInteractable?.InteractableId ?? "none"})");
                        }
                        else Note($"repair at {spot.NameTr}: no terminal within 12 m of the map pin");
                    }
                    Note($"repair at {spot.NameTr}: car hp → {dmg.HealthNormalized:F2}, money 500 → {SaveManager.Instance.Data.money} (advertised {spot.Price}), car stopped at {car.transform.position:F1} ({Vector3.Distance(Flat(car.transform.position), Flat(spot.Position)):F1} m from pin), last msg: {_statusLog.LastOrDefault()}");
                    if (dmg.HealthNormalized < 0.5f) Bug($"{spot.NameTr} (advertised as repair on the map) did not repair the car at {spot.Position:F0}. nearest prompt={Mode.NearestInteractable?.InteractableId ?? "none"}");
                    yield return CloseEverything();
                }
            }
            dmg.RepairFull();
        }

        // ------------------------------------------------------------------ 3. rides
        private static IEnumerator CityRides()
        {
            var kinds = new[] { InteractableKind.Bicycle, InteractableKind.Motorcycle, InteractableKind.TownVehicle };
            foreach (InteractableKind k in kinds)
            {
                InteractableTrigger[] rides = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Where(t => t.Kind == k && t.isActiveAndEnabled && !t.InteractableId.StartsWith("valet_")).Take(2).ToArray();
                if (rides.Length == 0) { Note($"rides: no {k} found"); continue; }
                foreach (InteractableTrigger r in rides)
                {
                    _context = $"ride {k} '{r.InteractableId}' @ {r.transform.position:F0}";
                    yield return CloseEverything();
                    yield return WalkInto(r.transform.position + Vector3.ProjectOnPlane(r.transform.right, Vector3.up).normalized * 1.6f);
                    Mode.RefreshInteractablesCache();
                    yield return 0.6f;
                    if (Mode.NearestInteractable != r) { Note($"ride: no prompt at {k} (nearest={Mode.NearestInteractable?.InteractableId ?? "none"})"); continue; }
                    Hub.TriggerTouchInteract();
                    yield return 2f;
                    if (Mode.CurrentMode == ControlMode.OnFoot) { Bug($"{k} '{r.InteractableId}': interact did not mount the ride"); continue; }
                    Vector3 s = Mode.ActiveWorldPosition;
                    ControlMode m = Mode.CurrentMode;
                    Hub.SetTouchGas(true); Hub.SetTouchMove(new Vector2(0f, 1f));
                    yield return 4f;
                    Hub.ClearDrivingTouchInputs();
                    Hub.SetTouchMove(Vector2.zero);
                    float moved = Vector3.Distance(Flat(s), Flat(Mode.ActiveWorldPosition));
                    Note($"ride {k}: mode={m} moved {moved:F1} m in 4 s");
                    if (moved < 3f)
                    {
                        Transform tr = Mode.CurrentVehicle != null ? Mode.CurrentVehicle.transform : Mode.FootController.transform;
                        string ahead = Physics.Raycast(tr.position + Vector3.up * 0.7f, tr.forward, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore) ? $"{h.collider.name}@{h.distance:F1}m" : "clear";
                        Bug($"{k} '{r.InteractableId}' barely moves with full input ({moved:F1} m in 4 s, ahead={ahead})");
                    }
                    yield return CheckControlBack($"ride {k}");
                }
            }
        }

        // ------------------------------------------------------------------ 4. phone + fast travel
        private static IEnumerator CityPhone()
        {
            _context = "phone tabs";
            PhonePanelController phone = PhonePanelController.Instance;
            if (phone == null) { Bug("no PhonePanelController"); yield break; }
            yield return CloseEverything();
            phone.Open();
            yield return 1f;
            if (!phone.IsOpen) { Bug("phone.Open() did not open the phone"); yield break; }
            var tabs = phone.GetComponentsInChildren<UnityEngine.UI.Button>(false)
                .Where(b => b.isActiveAndEnabled && (b.name.IndexOf("Tab", StringComparison.OrdinalIgnoreCase) >= 0 || b.name.IndexOf("App", StringComparison.OrdinalIgnoreCase) >= 0))
                .Select(b => b.name).Distinct().ToList();
            Note($"phone tabs/apps: {string.Join(", ", tabs)}");
            foreach (string name in tabs)
            {
                _context = "phone " + name;
                UnityEngine.UI.Button b = phone.GetComponentsInChildren<UnityEngine.UI.Button>(false).FirstOrDefault(x => x.name == name && x.isActiveAndEnabled);
                if (b == null) continue;
                int errs = Issues.Count;
                b.onClick.Invoke();
                yield return 0.8f;
                if (!phone.IsOpen) { Note($"phone closed after pressing {name}"); phone.Open(); yield return 0.6f; }
                if (Issues.Count > errs) Bug($"phone button {name} logged an error");
            }
            phone.Close();
            yield return 0.6f;

            // fast travel to every landmark pin
            MethodInfo travel = typeof(PhonePanelController).GetMethod("HandleFastTravelToWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);
            var targets = new List<(string, Vector3)>
            {
                ("Atlas AVM", new Vector3(-116f, 0.2f, -58f)), ("Oto Galeri", new Vector3(-115f, 0.2f, 56f)), ("Çiftlik", new Vector3(182f, 0.2f, 0f)),
                ("Gölet", new Vector3(-164f, 0.2f, 0f)), ("Saat Kulesi", new Vector3(0f, 0.2f, 136f)), ("Havadis", new Vector3(-16f, 0.2f, 186f)),
                ("Kadife", new Vector3(-12f, 0.2f, -186f)), ("4v4 Arena", new Vector3(96f, 0.2f, -206f)), ("Spor", new Vector3(-14f, 0.2f, -29f)),
                ("Ev No:48", new Vector3(-62f, 0.2f, 4f)), ("Tamirci", RepairServiceLocator.ServicePosition), ("Yıkama", CarWashStationController.StationWorldPos),
                ("Vale", ValetParkingJob.StandPosition),
            };
            int playerMask = ~LayerMask.GetMask("Ignore Raycast");
            foreach ((string name, Vector3 pos) in targets)
            {
                _context = "fast travel → " + name;
                yield return CloseEverything();
                SetMoney(500);
                phone.SetCustomWaypoint(pos, name);
                phone.Open();
                yield return 0.4f;
                travel?.Invoke(phone, null);
                yield return 3f;
                yield return CloseEverything();
                Vector3 p = Mode.ActiveWorldPosition;
                float d = Vector3.Distance(Flat(p), Flat(pos));
                int paid = 500 - SaveManager.Instance.Data.money;
                if (d > 30f) { Bug($"fast travel to {name}: landed {d:F0} m away at {p:F1} (paid {paid} ₺) last status: {_statusLog.LastOrDefault()}"); continue; }
                bool grounded = Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out RaycastHit g, 3f, ~0, QueryTriggerInteraction.Ignore);
                if (!grounded) Bug($"fast travel to {name}: nothing under the player at {p:F1}");
                // walk a bit in four directions: at least one must move us
                float best = 0f;
                foreach (Vector2 dir in new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left })
                {
                    Vector3 s = Mode.ActiveWorldPosition;
                    Hub.SetTouchMove(dir);
                    yield return 0.8f;
                    Hub.SetTouchMove(Vector2.zero);
                    best = Mathf.Max(best, Vector3.Distance(Flat(s), Flat(Mode.ActiveWorldPosition)));
                    if (best > 1.5f) break;
                }
                Note($"fast travel {name}: {d:F1} m from pin, paid {paid} ₺, ground={(grounded ? g.collider.name : "NONE")}, walk test {best:F1} m");
                if (best < 0.5f) Bug($"fast travel to {name}: player is boxed in at {p:F1} (cannot walk any direction)");
                if (paid != 25) Note($"info: fast travel to {name} cost {paid} ₺ (expected 25)");
            }
            phone.ClearCustomWaypoint();
        }

        // ------------------------------------------------------------------ 5. police
        private static IEnumerator CityPolice()
        {
            _context = "police";
            PoliceWantedSystem pw = PoliceWantedSystem.Instance;
            if (pw == null) { Note("no PoliceWantedSystem"); yield break; }
            yield return CloseEverything();
            pw.SetWantedLevel(2);
            yield return 6f;
            if (pw.WantedLevel <= 0) Bug("wanted level 2 dropped to 0 within 6 s without escaping");
            int police = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(t => t.name.IndexOf("Police", StringComparison.OrdinalIgnoreCase) >= 0 && t.parent == null);
            Note($"police: wanted={pw.WantedLevel} police roots={police}");

            // taxi must refuse while wanted
            PhonePanelController phone = PhonePanelController.Instance;
            MethodInfo travel = typeof(PhonePanelController).GetMethod("HandleFastTravelToWaypoint", BindingFlags.Instance | BindingFlags.NonPublic);
            if (phone != null && travel != null)
            {
                Vector3 s = Mode.ActiveWorldPosition;
                phone.SetCustomWaypoint(new Vector3(0f, 0.2f, 136f), "test");
                travel.Invoke(phone, null);
                yield return 2f;
                if (Vector3.Distance(s, Mode.ActiveWorldPosition) > 20f) Bug("fast travel taxi worked while wanted");
                phone.ClearCustomWaypoint();
                yield return CloseEverything();
            }
            // run away for 25 s, then report the level
            Vector3 start = Mode.ActiveWorldPosition;
            Hub.SetTouchSprint(true);
            for (int i = 0; i < 25; i++) { Hub.SetTouchMove(new Vector2(Mathf.Sin(i * 0.4f), 1f).normalized); yield return 1f; }
            Hub.SetTouchMove(Vector2.zero);
            Hub.SetTouchSprint(false);
            Note($"police: after 25 s running {Vector3.Distance(start, Mode.ActiveWorldPosition):F0} m, wanted={pw.WantedLevel}, hp={PlayerNeedsController.Instance?.Health:F0}, mode={Mode.CurrentMode}");
            pw.ClearWantedQuietly();
            yield return 2f;
            if (pw.WantedLevel != 0) Bug("ClearWantedQuietly did not clear the wanted level");
            yield return CheckControlBack("police chase");
        }

        // ------------------------------------------------------------------ 6. knockout
        private static IEnumerator CityKnockout()
        {
            _context = "knockout";
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            if (needs == null) { Note("no PlayerNeedsController"); yield break; }
            yield return CloseEverything();
            SetMoney(500);
            Vector3 p = Mode.ActiveWorldPosition;
            needs.TakeDamage(500f, p + Vector3.forward * 1.5f, "Bot", heavyHit: true);
            for (int i = 0; i < 30 && (needs.Health < 5f || Mode.IsModalLocked); i++) yield return 1f;
            yield return 2f;
            Note($"knockout: hp={needs.Health:F0} money 500→{SaveManager.Instance.Data.money} pos {p:F0}→{Mode.ActiveWorldPosition:F0} modal={Mode.IsModalLocked} mode={Mode.CurrentMode}");
            if (needs.Health < 5f) Bug("player never recovered from a knockout (30 s)");
            yield return CheckControlBack("knockout");
            Vector3 s = Mode.ActiveWorldPosition;
            Hub.SetTouchMove(Vector2.up);
            yield return 1.2f;
            Hub.SetTouchMove(Vector2.zero);
            if (Vector3.Distance(Flat(s), Flat(Mode.ActiveWorldPosition)) < 0.5f) Bug("player cannot walk after recovering from a knockout: " + PlayerDiag(s));
        }

        // ------------------------------------------------------------------ 7. time + save
        private static IEnumerator CityTime()
        {
            _context = "day/night";
            DayNightCycle dn = DayNightCycle.Instance;
            if (dn == null) { Note("no DayNightCycle"); yield break; }
            foreach (float h in new[] { 21.5f, 2f, 6.5f, 12f })
            {
                int errs = Issues.Count;
                dn.SetTimeOfDay(h);
                yield return 2.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(dn.CurrentHour * 15f, h * 15f)) > 15f) Bug($"SetTimeOfDay({h}) → CurrentHour {dn.CurrentHour:F1}");
                if (Issues.Count > errs) Bug($"switching to {h}:00 logged errors");
            }
        }

        private static void CitySaveRoundTrip()
        {
            _context = "save round trip";
            SaveManager sm = SaveManager.Instance;
            if (sm == null) return;
            try
            {
                string a = JsonUtility.ToJson(sm.Data);
                var copy = JsonUtility.FromJson(a, sm.Data.GetType());
                string b = JsonUtility.ToJson(copy);
                if (a != b) Bug($"SaveData JSON round trip changes the data ({a.Length} vs {b.Length} chars)");
                else Note($"save round trip ok ({a.Length} chars)");
            }
            catch (Exception e) { Bug("SaveData JSON round trip threw: " + e.Message); }
        }

        // ------------------------------------------------------------------ 8. drive the traffic route
        private static IEnumerator CityDrive()
        {
            _context = "drive route";
            AmbientTrafficManager atm = AmbientTrafficManager.Instance;
            var wps = atm != null ? Priv(atm, "loopWaypoints") as List<Transform> : null;
            if (wps == null || wps.Count < 4) { Note("drive: no traffic waypoints"); yield break; }
            yield return EnsureDriving();
            SedanVehicleController car = Mode.CurrentVehicle;
            if (car == null) yield break;
            car.SetFuel(1f);
            int count = Mathf.Min(wps.Count, int.Parse(Arg("-botDriveWaypoints", "40")));
            Vector3 first = wps[0].position;
            car.TeleportAndReset(Ground(first) + Vector3.up * 0.3f, Quaternion.LookRotation(Flat(wps[1].position - first)));
            yield return 1f;
            int reached = 0, stuckSpots = 0, flips = 0;
            float driven = 0f;
            Vector3 last = car.transform.position;
            for (int i = 1; i < count; i++)
            {
                Vector3 target = wps[i].position;
                _context = $"drive route wp {i}/{count} → {target:F0}";
                double until = EditorApplication.timeSinceStartup + 18;
                double slowSince = -1;
                bool ok = false;
                while (EditorApplication.timeSinceStartup < until)
                {
                    Vector3 to = Flat(target - car.transform.position);
                    if (to.magnitude < 5f) { ok = true; break; }
                    float ang = Vector3.SignedAngle(Flat(car.transform.forward), to, Vector3.up);
                    Hub.SetTouchSteerLeft(ang < -6f);
                    Hub.SetTouchSteerRight(ang > 6f);
                    bool sharp = Mathf.Abs(ang) > 50f;
                    Hub.SetTouchGas(!sharp || car.SpeedKmh < 12f);
                    Hub.SetTouchBrake(sharp && car.SpeedKmh > 25f);
                    if (car.SpeedKmh > 55f) Hub.SetTouchGas(false);
                    yield return 0.1f;
                    driven += Vector3.Distance(last, car.transform.position);
                    last = car.transform.position;
                    if (Vector3.Dot(car.transform.up, Vector3.up) < 0.3f)
                    {
                        flips++;
                        Bug($"car flipped near {car.transform.position:F0} going to waypoint {i}");
                        break;
                    }
                    if (car.SpeedKmh < 2f)
                    {
                        if (slowSince < 0) slowSince = EditorApplication.timeSinceStartup;
                        else if (EditorApplication.timeSinceStartup - slowSince > 3.5)
                        {
                            stuckSpots++;
                            Vector3 o = car.transform.position + Vector3.up * 0.7f;
                            Collider hit = Physics.OverlapBox(o + car.transform.forward * 2.6f, new Vector3(1f, 0.6f, 0.8f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                                .FirstOrDefault(c => !c.transform.IsChildOf(car.transform));
                            string what = hit == null ? "nothing in front" :
                                $"{HierPath(hit.transform, 3)} visible={(hit.GetComponentInChildren<Renderer>() != null && hit.GetComponentInChildren<Renderer>().enabled)}";
                            RaycastHit uh = Physics.RaycastAll(car.transform.position + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore)
                                .Where(h => !h.collider.transform.IsChildOf(car.transform)).OrderBy(h => h.distance).FirstOrDefault();
                            string under = uh.collider != null ? $"{HierPath(uh.collider.transform, 3)} y={uh.point.y:F2}" : "nothing";
                            var dmgSys = car.GetComponent<VehicleDamageSystem>();
                            bool stalled = dmgSys != null && dmgSys.IsStalled;
                            string carState = $"hp={(dmgSys != null ? dmgSys.HealthNormalized : -1):F2} fuel={car.Fuel:F2} stalled={stalled} driving={Mode.IsDriving} modal={Mode.IsModalLocked}";
                            var touching = Physics.OverlapBox(car.transform.position + Vector3.up * 0.6f, new Vector3(1.1f, 0.5f, 2.4f), car.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                                .Where(c => !c.transform.IsChildOf(car.transform)).Select(c => HierPath(c.transform, 2)).Distinct().Take(4);
                            if (stalled || car.Fuel <= 0.01f)
                            {
                                Note($"info: bot's car {(stalled ? "engine wrecked" : "out of fuel")} at {car.transform.position:F1} — repairing/refuelling to continue ({carState})");
                                dmgSys?.RepairFull();
                                car.SetFuel(1f);
                            }
                            else if (touching.Any(n => n.Contains("Traffic")) || what.Contains("Traffic") || what.Contains("Car"))
                                Note($"info: stuck behind/on traffic at {car.transform.position:F1}");
                            else Bug($"car stuck with full gas at {car.transform.position:F1} tilt={Vector3.Angle(car.transform.up, Vector3.up):F0}° (wp {i}) — ahead: {what}; under: {under}; {carState}; touching: {string.Join(" | ", touching)}");
                            // reverse out, then hop to the waypoint
                            Hub.ClearDrivingTouchInputs();
                            break;
                        }
                    }
                    else slowSince = -1;
                }
                Hub.ClearDrivingTouchInputs();
                if (ok) { reached++; continue; }
                // unstick: put the car on the waypoint facing the next one
                Vector3 next = wps[(i + 1) % wps.Count].position;
                car.TeleportAndReset(Ground(target) + Vector3.up * 0.3f, Quaternion.LookRotation(Flat(next - target).sqrMagnitude > 0.01f ? Flat(next - target) : Vector3.forward));
                last = car.transform.position;
                yield return 0.8f;
            }
            Note($"drive route: reached {reached}/{count - 1} waypoints, {driven:F0} m, stuck spots {stuckSpots}, flips {flips}");
            Hub.ClearDrivingTouchInputs();
            Hub.SetTouchBrake(true);
            yield return 1.5f;
            Hub.ClearDrivingTouchInputs();
            yield return CheckControlBack("drive route");
        }
    }
}
#endif
