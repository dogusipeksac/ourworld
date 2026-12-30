using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.Fishing
{
    /// <summary>Small boat moored at the ocean pier nearest to the player (east, and one ashore of every wreck): drive it out, stop, and fish coastal or deep water.</summary>
    public sealed class FishingSkiff : MonoBehaviour
    {
        public static FishingSkiff Instance { get; private set; }
        public bool Aboard { get; private set; }
        /// <summary>Lying at anchor while the player dives from it.</summary>
        public bool Anchored { get; private set; }
        private LineRenderer _anchorLine;
        private Material _anchorMat;
        private float _dry;

        private const float MinOffshore = 26f, MaxOffshore = 285f, DeepFrom = 130f, TopSpeed = 13f;
        private Transform _boat;
        private Vector3 _mooring, _pierExit, _out, _right;
        private float _speed, _yaw, _wake, _angle, _homeYaw, _homeClock;
        private Transform _post;
        private GameObject _hud;
        private Text _label;
        private bool _subscribed;
        private float _labelClock;

        private void Awake() => Instance = this;

        private void Start()
        {
            Home(0f);
            var go = new GameObject("FishingSkiff");
            go.transform.SetParent(transform, false);
            OurWorld.Vehicle.VehicleRig.Marine(go.transform, OurWorld.Vehicle.MarineStyle.Skiff, new Color(0.16f, 0.42f, 0.62f));
            _boat = go.transform;
            Moor();
            var post = new GameObject("FishingSkiffBoarding");
            post.transform.SetParent(transform, false);
            _post = post.transform;
            _post.position = PostAt;
            var trig = post.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, "fishing_skiff", "Balıkçı Teknesi", 2.6f);
            trig.MovesAtRuntime = true;
            trig.SetCustomPrompt("Balıkçı Teknesiyle Açıl", "Take the Fishing Skiff Out");
            BuildHud();
        }

        private void OnDestroy()
        {
            if (_anchorMat != null) Destroy(_anchorMat);
            if (_subscribed && PlayerModeController.Instance != null) PlayerModeController.Instance.OnInteracted -= HandleInteracted;
            if (Instance == this) Instance = null;
        }

        private void HandleInteracted(InteractableTrigger t) { if (t != null && t.InteractableId == "fishing_skiff") StartCoroutine(BoardWhenFree()); }

        /// <summary>The reach animation that raises the interaction still holds the player for a moment.</summary>
        private System.Collections.IEnumerator BoardWhenFree()
        {
            for (float t = 0f; t < 3f && !Board() && !Aboard; t += Time.deltaTime) yield return null;
        }

        private Vector3 PostAt => _pierExit + _out - Vector3.up * .04f + _right * 1.7f;

        /// <summary>Takes the pier on the shore at a polar angle as the home of the boat.</summary>
        private void Home(float angle)
        {
            _angle = angle;
            _out = SeaWrecks.Outward(angle);
            _right = new Vector3(_out.z, 0f, -_out.x);
            _homeYaw = Mathf.Atan2(_out.x, _out.z) * Mathf.Rad2Deg;
            Vector3 c = SeaWrecks.PierAt(angle);
            _mooring = c + _out * 6f + _right * 4.1f + Vector3.up * (IslandDesertedOceanBuilder.OceanSurfaceY + .02f);
            _pierExit = c + _out * 5f + Vector3.up * .6f;
        }

        private void NearestHome(Vector3 me)
        {
            _homeClock -= Time.deltaTime;
            if (_homeClock > 0f) return;
            _homeClock = 1.5f;
            float best = 0f, near = (SeaWrecks.PierAt(0f) - me).sqrMagnitude;
            foreach (SeaWrecks.Yard y in SeaWrecks.Yards)
            {
                float d = (SeaWrecks.PierAt(y.Angle) - me).sqrMagnitude;
                if (d < near) { near = d; best = y.Angle; }
            }
            if (Mathf.Approximately(best, _angle) || (_mooring - me).sqrMagnitude < 90f * 90f) return;
            Home(best);
            _post.position = PostAt;
            Moor();
        }

        private void Moor()
        {
            _boat.SetPositionAndRotation(_mooring, Quaternion.Euler(0f, _homeYaw, 0f));
            _yaw = _homeYaw;
            _speed = 0f;
        }

        public bool Board()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (Aboard || pm == null || pm.FootController == null || pm.IsModalLocked) return false;
            if (NavalFleetManager.Instance != null && NavalFleetManager.Instance.IsPiloting)
                NavalFleetManager.Instance.DockToNearestPier();
            if (pm.IsDriving) pm.TryExitVehicle();
            Aboard = true;
            Weigh();
            _boat.position = _mooring + _out * 18f + _right * 1.9f;
            pm.FootController.SetSeatedState(true);
            pm.FootController.Humanoid?.SetSitting(true, driving: false);
            Ride(pm);
            _hud.SetActive(true);
            pm.RaiseStatusMessage(LocalizationService.IsEnglish ? "Head offshore; stop the boat to fish. Deep water starts at 130 m." : "Açığa çık, balık tutmak için tekneyi durdur. Derin su 130 metreden sonra başlar.");
            return true;
        }

        public void Return() => Leave(toPier: true);
        public void AbandonForTeleport() => Leave(toPier: false);

        private void Leave(bool toPier)
        {
            if (!Aboard) return;
            FishingSession s = FishingSession.Instance;
            if (s != null && s.IsFishing && s.Spot.Boat) s.StopFishing();
            Aboard = false;
            _hud.SetActive(false);
            Moor();
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null) return;
            pm.FootController.Humanoid?.SetSitting(false);
            pm.FootController.SetSeatedState(false);
            if (toPier) pm.FootController.TeleportTo(_pierExit, Quaternion.Euler(0f, _homeYaw, 0f));
        }

        /// <summary>Drops anchor and rolls the player over the side into a dive.</summary>
        public void DiveFromBoat()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (!Aboard || pm == null || pm.FootController == null) return;
            if (Mathf.Abs(_speed) > 1f) { pm.RaiseStatusMessage(LocalizationService.IsEnglish ? "Stop the boat first" : "Önce tekneyi durdur"); return; }
            Aboard = false; Anchored = true; _speed = 0f; _dry = 0f;
            _hud.SetActive(false);
            pm.FootController.Humanoid?.SetSitting(false);
            pm.FootController.SetSeatedState(false);
            Vector3 p = _boat.position + _boat.right * 2.3f;
            p.y = IslandDesertedOceanBuilder.OceanSurfaceY - 1.1f;
            pm.FootController.TeleportTo(p, Quaternion.Euler(0f, _yaw + 90f, 0f));
            if (_anchorLine == null)
            {
                _anchorMat = new Material(Resources.Load<Shader>("Diving/DiveCreature")) { name = "AnchorLine" };
                _anchorLine = new GameObject("AnchorLine").AddComponent<LineRenderer>();
                _anchorLine.transform.SetParent(transform, false);
                _anchorLine.sharedMaterial = _anchorMat; _anchorLine.widthMultiplier = .035f; _anchorLine.positionCount = 2;
                _anchorLine.startColor = _anchorLine.endColor = new Color(.9f, .85f, .7f);
            }
            _anchorLine.gameObject.SetActive(true);
            StartCoroutine(PlungeWhenWet());
        }

        private System.Collections.IEnumerator PlungeWhenWet()
        {
            OurWorld.Diving.DiveSystem dive = OurWorld.Diving.DiveSystem.Instance;
            for (float t = 0f; t < 2f && dive != null && !dive.IsDiving; t += Time.deltaTime) { dive.RequestDive(); yield return null; }
        }

        private void Weigh() { Anchored = false; if (_anchorLine != null) _anchorLine.gameObject.SetActive(false); }

        public bool CanClimb(Vector3 from) => Anchored && (new Vector2(from.x, from.z) - new Vector2(_boat.position.x, _boat.position.z)).sqrMagnitude < 36f;

        public void ClimbAboard()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (pm == null || pm.FootController == null || !CanClimb(pm.FootController.transform.position)) return;
            Weigh();
            Aboard = true;
            pm.FootController.SetSeatedState(true);
            pm.FootController.Humanoid?.SetSitting(true, driving: false);
            Ride(pm);
            _hud.SetActive(true);
        }

        private void HoldAnchor(PlayerModeController pm, float bob)
        {
            Vector3 b = _boat.position; b.y = _mooring.y + bob; _boat.position = b;
            _boat.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * 1.6f, _yaw, Mathf.Sin(Time.time * .9f) * 1.8f);
            Vector3 bow = _boat.TransformPoint(new Vector3(0f, .1f, 2f));
            _anchorLine.SetPosition(0, bow);
            _anchorLine.SetPosition(1, new Vector3(bow.x + 1.5f, OurWorld.Diving.DiveReef.FloorAt(bow.x + 1.5f, bow.z), bow.z));
            // The boat goes home once its diver has left the water or swum off.
            bool gone = pm == null || pm.FootController == null || !pm.FootController.IsSwimming || (pm.FootController.transform.position - _boat.position).sqrMagnitude > 200f * 200f;
            _dry = gone ? _dry + Time.deltaTime : 0f;
            if (_dry > 6f) { Weigh(); Moor(); }
        }

        private float Offshore => IslandDesertedOceanBuilder.SignedDistanceToCoast(_boat.position.x, _boat.position.z);

        private void Fish()
        {
            if (Mathf.Abs(_speed) > 1f) { PlayerModeController.Instance?.RaiseStatusMessage(LocalizationService.IsEnglish ? "Stop the boat first" : "Önce tekneyi durdur"); return; }
            var spot = new FishingSpot
            {
                Loc = FishingCatalog.Location(Offshore >= DeepFrom ? "skiff_deep" : "skiff_coast"), Stand = _boat.position + Vector3.up * .48f, Yaw = _yaw,
                SurfaceY = IslandDesertedOceanBuilder.OceanSurfaceY, BedY = -3.15f, EdgeM = 3.1f, Boat = true
            };
            FishingSession.Instance?.BeginFishing(PlayerModeController.Instance, spot);
        }

        /// <summary>Moves the boat for tests and fast positioning; keeps the offshore limits.</summary>
        public void PlaceOffshore(float metres)
        {
            _boat.position = _mooring + _out * (Mathf.Clamp(metres, MinOffshore, MaxOffshore) - 16f) + _right * 1.9f;
            _speed = 0f;
            Ride(PlayerModeController.Instance);
        }

        private void Update()
        {
            PlayerModeController pm = PlayerModeController.Instance;
            if (!_subscribed && pm != null) { pm.OnInteracted += HandleInteracted; pm.RefreshInteractablesCache(); _subscribed = true; }
            float bob = Mathf.Sin(Time.time * 1.7f) * .05f;
            if (Anchored) { HoldAnchor(pm, bob); return; }
            if (!Aboard)
            {
                if (pm != null) NearestHome(pm.ActiveWorldPosition);
                Vector3 m = _mooring; m.y += bob; _boat.position = m;
                return;
            }
            if (pm == null || pm.FootController == null) return;
            if (pm.IsDriving || pm.FootController.IsSwimming) { Return(); return; }
            // Something else moved the player away (fast travel, menu teleport, mission): the trip is over.
            if (pm.CurrentMode != ControlMode.OnFoot || (pm.FootController.transform.position - _boat.position).sqrMagnitude > 12f * 12f) { Leave(toPier: false); return; }
            bool fishing = FishingSession.Instance != null && FishingSession.Instance.IsFishing && FishingSession.Instance.Spot.Boat;
            if (_hud.activeSelf == fishing) _hud.SetActive(!fishing);
            float dt = Time.deltaTime;
            Vector2 move = Vector2.zero;
            if (!pm.IsModalLocked)
            {
                move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) move.y = 1f; else if (k.sKey.isPressed || k.downArrowKey.isPressed) move.y = -1f;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) move.x = 1f; else if (k.aKey.isPressed || k.leftArrowKey.isPressed) move.x = -1f;
                }
            }
            if (!fishing)
            {
                _speed = Mathf.Lerp(_speed, move.y * (move.y > 0f ? TopSpeed : 4f), 1f - Mathf.Exp(-1.4f * dt));
                _yaw += move.x * 62f * dt * Mathf.Clamp01(.3f + Mathf.Abs(_speed) / 6f);
                Vector3 next = _boat.position + Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * (_speed * dt);
                float off = IslandDesertedOceanBuilder.SignedDistanceToCoast(next.x, next.z);
                if (off >= MinOffshore && off <= MaxOffshore) _boat.position = next;
                else
                {
                    // Slide back toward the navigable band instead of sticking to its edge.
                    float here = Offshore;
                    if ((off < MinOffshore && off > here) || (off > MaxOffshore && off < here)) _boat.position = next; else _speed *= .85f;
                }
                MarineWakeSystem.EnsureInstance().ReportVessel(
                    _boat,
                    OurWorld.Vehicle.MarineStyle.Skiff,
                    _boat.position,
                    _boat.forward,
                    _boat.right,
                    4.9f,
                    0.91f,
                    _speed,
                    TopSpeed,
                    IslandDesertedOceanBuilder.OceanSurfaceY);
            }
            else _speed = 0f;
            Vector3 p = _boat.position; p.y = _mooring.y + bob; _boat.position = p;
            _boat.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * 1.6f - _speed * .3f, _yaw, Mathf.Sin(Time.time * .9f) * 1.8f - move.x * 5f);
            Ride(pm);
            _labelClock -= dt;
            if (_labelClock <= 0f)
            {
                _labelClock = .4f;
                LocationDef loc = FishingCatalog.Location(Offshore >= DeepFrom ? "skiff_deep" : "skiff_coast");
                _label.text = $"{loc.Name}\n<size=15><color=#BFD2DC>{Offshore:0} m · {(LocalizationService.IsEnglish ? "depth" : "derinlik")} {loc.farDepth:0} m</color></size>";
            }
        }

        private void Ride(PlayerModeController pm)
        {
            if (pm != null && pm.FootController != null) pm.FootController.TeleportTo(_boat.position + Vector3.up * .48f, Quaternion.Euler(0f, _yaw, 0f));
        }

        private void BuildHud()
        {
            var c = new GameObject("Canvas_FishingSkiff", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            c.transform.SetParent(transform, false);
            c.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            c.GetComponent<Canvas>().sortingOrder = 186;
            OurWorldUiKit.ApplyResponsiveScaler(c.GetComponent<CanvasScaler>());
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(c.transform);
            _hud = new GameObject("SkiffBar", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)_hud.transform;
            rt.SetParent(safe, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -78f);
            rt.sizeDelta = new Vector2(690f, 72f);
            OurWorldUiKit.ApplyRounded(_hud.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(.05f, .09f, .14f, .86f));
            _label = OurWorldUiKit.CreateStretchText("Label", _hud.transform, "", 19, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, 22f, 4f);
            _label.supportRichText = true;
            Button Btn(string name, string text, Color bg, Color fg, float x, float w, System.Action go)
            {
                Button b = OurWorldUiKit.CreatePillButton(name, _hud.transform, text, 17, bg, fg, Color.clear, out _, go);
                var r = (RectTransform)b.transform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(1f, .5f);
                r.anchoredPosition = new Vector2(x, 0f); r.sizeDelta = new Vector2(w, 50f);
                return b;
            }
            bool en = LocalizationService.IsEnglish;
            Btn("SkiffReturn", en ? "Dock" : "İskeleye Dön", new Color(.2f, .27f, .36f), Color.white, -12f, 142f, Return);
            Btn("SkiffFish", en ? "Fish Here" : "Balık Tut", OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, -164f, 142f, Fish);
            Btn("SkiffDive", en ? "Dive" : "Dal", OurWorldUiKit.AccentSky, OurWorldUiKit.InkDark, -316f, 96f, DiveFromBoat);
            _hud.SetActive(false);
        }
    }
}
