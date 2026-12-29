using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.World
{
    public sealed partial class IslandTaxiSystem
    {
        public const int PassengerFare = 200;
        private enum RidePhase { Idle, Coming, Waiting, Riding, Stopping }
        private RidePhase _phase;
        public bool RideActive => _phase != RidePhase.Idle;
        public bool HasRider => _phase == RidePhase.Riding || _phase == RidePhase.Stopping;
        private readonly List<Vector3> _approach = new(), _trip = new();
        private readonly List<Renderer> _hidden = new();
        private PlayerModeController _rider;
        private ThirdPersonCameraRig _rig;
        private Camera _camera;
        private float _clip, _fov, _yaw, _pitch, _wait, _speed;
        private int _next;
        private string _destination;
        private GameObject _controls;
        private Text _button;
        private Vector3 _lastSeat, _pickup, _target;
        private static bool English => LocalizationService.IsEnglish;

        public bool RequestRide(Vector3 target, string label, out string error)
        {
            error = English ? "Taxi unavailable right now." : "Taksi şu an müsait değil.";
            var mode = PlayerModeController.Instance;
            if (RideActive || mode == null || mode.FootController == null || mode.CurrentMode != ControlMode.OnFoot ||
                _liveTaxi == null || _playerDrivingLiveTaxi || Meter.Active || _liveTaxi.HasSeatedPassenger ||
                _liveTaxiRb == null || !_liveTaxiRb.isKinematic || IslandBusSystem.Instance?.IsPlayerOnBus == true) return false;
            if (SaveManager.Instance?.Data == null || SaveManager.Instance.Data.money < PassengerFare)
            {
                error = English ? $"Taxi fare: {PassengerFare} ₺. Insufficient funds." : $"Taksi ücreti {PassengerFare} ₺. Bakiye yetersiz.";
                return false;
            }
            if (!MapGpsRouter.TaxiRoute(mode.ActiveWorldPosition, target, _approach, _trip))
            {
                error = English ? "Select a destination farther away." : "Daha uzak bir hedef seç.";
                return false;
            }
            // Bias the centreline toward the right-hand lane. Taper the offset
            // at intersections so the taxi stays inside the turning radius.
            Lane(_approach);
            Lane(_trip);
            RoundCorners(_trip);
            RoundCorners(_approach);
            _rider = mode;
            _destination = label;
            _target = target;
            _phase = RidePhase.Coming;
            _speed = _wait = 0;
            _next = 1;
            _boardTrigger.enabled = false;
            _aiDriverVisual.SetActive(true);
            _pickup = Road(_approach[^1]);
            var car = _liveTaxi.transform;
            // Sync the kinematic pose too. Otherwise interpolation can put the cab
            // back on its old cruise route during the next physics step.
            _liveTaxiRb.position = Road(_approach[0]);
            _liveTaxiRb.rotation = Quaternion.LookRotation(_approach[1] - _approach[0]);
            car.SetPositionAndRotation(_liveTaxiRb.position, _liveTaxiRb.rotation);
            PhonePanelController.Instance?.SetCustomWaypoint(_pickup, English ? "Taxi pickup" : "Taksi buluşma noktası");
            ShowRideControls();
            mode.RaiseStatusMessage(English ? "Taxi on the way. Meet it at the pin." : "Taksi geliyor. Haritadaki buluşma noktasına git.");
            return true;
        }

        private static void Lane(List<Vector3> path)
        {
            Vector3 initial = path[1] - path[0];
            for (int i = path.Count - 1; i >= 0; i--)
            {
                Vector3 direction = i > 0 ? path[i] - path[i - 1] : initial;
                path[i] += Vector3.Cross(Vector3.up, direction.normalized) * 1.35f;
            }
        }

        private static void RoundCorners(List<Vector3> path)
        {
            for (int i = path.Count - 2; i > 0; i--)
            {
                Vector3 p = path[i], before = path[i - 1] - p, after = path[i + 1] - p;
                if (Vector3.Dot(before.normalized, after.normalized) < -.98f) continue;
                float radius = Mathf.Min(3.4f, .42f * Mathf.Min(before.magnitude, after.magnitude));
                Vector3 a = p + before.normalized * radius, b = p + after.normalized * radius;
                path[i] = a;
                for (int j = 1; j <= 4; j++)
                {
                    float t = j * .25f;
                    path.Insert(i + j, Vector3.Lerp(Vector3.Lerp(a, p, t), Vector3.Lerp(p, b, t), t));
                }
            }
        }

        private static Vector3 Road(Vector3 p)
        {
            p.y = .25f;
            if (Mathf.Abs(p.z) < 8f && Mathf.Abs(p.x + 660f) <= 109f)
                p.y += WestShoreIslandExpansion.BridgeRoadY(p.x, out _);
            return p;
        }

        private void ShowRideControls()
        {
            _controls = new GameObject("TaxiControls", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = _controls.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;
            var scaler = _controls.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            var button = OurWorldUiKit.CreatePillButton("TaxiAction", canvas.transform,
                English ? "Cancel taxi" : "Taksiyi iptal et", 19, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark,
                Color.clear, out _button, () =>
                {
                    if (!HasRider) EndRide(false);
                    else if (_phase == RidePhase.Riding)
                    {
                        _phase = RidePhase.Stopping;
                        _button.text = English ? "Stopping…" : "Duruyor…";
                    }
                });
            var rt = (RectTransform)button.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, 0);
            rt.sizeDelta = new Vector2(300, 54);
            rt.anchoredPosition = new Vector2(0, 66);
        }

        private void UpdateRide()
        {
            if (_rider == null || _rider.FootController == null || _liveTaxi == null ||
                _rider.CurrentMode != ControlMode.OnFoot || IslandBusSystem.Instance?.IsPlayerOnBus == true)
            {
                EndRide(false, true);
                return;
            }
            if (MainMenuController.IsMenuActive || Time.deltaTime <= 0) return;
            var car = _liveTaxi.transform;

            if (_phase == RidePhase.Waiting)
            {
                _wait += Time.deltaTime;
                if (_wait > 120f) { EndRide(false); return; }
                if (_rider.IsModalLocked || Vector3.Distance(_rider.ActiveWorldPosition, car.position) > 5f) return;
                Board();
                return;
            }
            if (HasRider && (_rig == null || _camera == null)) { EndRide(false); return; }
            if (HasRider && (_rider.FootController.transform.position - _lastSeat).sqrMagnitude > 100f)
            {
                EndRide(false, true);
                return;
            }
            // Keep braking and cornering stable on slow frames without stretching the ride.
            float remaining = Mathf.Min(Time.deltaTime, .33f);
            while (remaining > 0 && RideActive && _phase != RidePhase.Waiting)
            {
                float dt = Mathf.Min(remaining, .05f);
                DriveStep(car, dt);
                remaining -= dt;
            }
        }

        private void DriveStep(Transform car, float dt)
        {
            var path = HasRider ? _trip : _approach;
            Vector3 delta = Road(path[_next]) - car.position;
            float distance = delta.magnitude;
            bool last = _next == path.Count - 1;
            bool stopping = _phase == RidePhase.Stopping && !WestShoreIslandExpansion.InStrait(car.position.x, car.position.z);
            float limit = HasRider ? 12f : 8f;
            if (last) limit = Mathf.Min(limit, Mathf.Sqrt(9f * distance));
            else if (distance < 10f && Vector3.Angle(delta, path[_next + 1] - path[_next]) > 25f)
                limit = Mathf.Min(limit, 3f + distance * .65f);
            if (!HasRider && distance < 7f && last && Vector3.Distance(car.position, _rider.ActiveWorldPosition) < 3.6f)
            {
                _phase = RidePhase.Waiting;
                _speed = 0;
                return;
            }
            float gap = TrafficSignalNetwork.QueryVehicleStopGap(car.position, car.forward, out _, out _);
            // Only follow traffic on the road ahead, not cars on the far side of a turn.
            float straight = distance;
            for (int i = _next; i + 1 < path.Count && straight < 25f; i++)
            {
                Vector3 leg = path[i + 1] - path[i];
                if (Vector3.Dot(leg.normalized, car.forward) < .9f) break;
                straight += leg.magnitude;
            }
            var traffic = AmbientTrafficManager.Instance;
            if (traffic != null)
            {
                for (int i = 0; i < traffic.ActiveVehicleCount; i++)
                {
                    if (!traffic.TryGetActiveVehicleState(i, out var other, out var heading, out _)) continue;
                    Vector3 offset = other - car.position;
                    float ahead = Vector3.Dot(offset, car.forward);
                    if (ahead > 0 && ahead <= straight + 1f && Mathf.Abs(Vector3.Dot(offset, car.right)) < 1.8f &&
                        Mathf.Abs(offset.y) < 2f && Vector3.Dot(heading, car.forward) > .4f)
                        gap = Mathf.Min(gap, Mathf.Max(0, ahead - 5f));
                }
            }
            limit = Mathf.Min(limit, Mathf.Sqrt(9f * Mathf.Max(0, gap - .3f)));
            float angle = Vector3.Angle(car.forward, delta);
            if (distance > .001f) car.rotation = Quaternion.RotateTowards(car.rotation, Quaternion.LookRotation(delta), 100f * dt);
            _speed = Mathf.MoveTowards(_speed, stopping || angle > 55f ? 0 : limit, dt * (_speed > limit || stopping ? 6f : 3.8f));
            if (angle < 55f)
            {
                float step = Mathf.Min(_speed * dt, Mathf.Min(distance, gap));
                car.position = Road(car.position + delta.normalized * step);
                foreach (var axle in _liveTaxi.AxleInfos)
                {
                    float spin = step * Mathf.Rad2Deg / .33f;
                    axle.leftWheelVisual?.Rotate(spin, 0, 0);
                    axle.rightWheelVisual?.Rotate(spin, 0, 0);
                }
            }
            if (HasRider) Seat();
            if (stopping && _speed < .05f) { EndRide(false); return; }
            if (distance > (last ? .15f : .45f)) return;
            if (!last) { _next++; return; }
            _speed = 0;
            if (HasRider) { EndRide(true); return; }
            _phase = RidePhase.Waiting;
            _rider.RaiseStatusMessage(English ? "Taxi here. Approach to board for 200 ₺." : "Taksi geldi. Binmek için yaklaş. Ücret 200 ₺.");
        }

        private void Board()
        {
            _rig = FindAnyObjectByType<ThirdPersonCameraRig>();
            _camera = Camera.main;
            if (_rig == null || _rig.ExternalCameraControl || _camera == null || PrisonSystem.IsPlayerInPrison ||
                PoliceWantedSystem.Instance?.IsWanted == true || PlayerShoppingCart.HasActiveItems ||
                PlayerActionAnimator.IsBusyOn(_rider) || SaveManager.Instance?.Data == null ||
                !SaveManager.Instance.TrySpend(PassengerFare))
            {
                EndRide(false);
                return;
            }
            _phase = RidePhase.Riding;
            _next = 1;
            _clip = _camera.nearClipPlane;
            _fov = _camera.fieldOfView;
            _yaw = 0;
            _pitch = 3;
            _rig.ExternalCameraControl = true;
            _camera.nearClipPlane = .05f;
            _camera.fieldOfView = 76;
            _rider.SetModalLock(this, true);
            _rider.FootController.SetSeatedState(true);
            foreach (var r in _rider.FootController.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { _hidden.Add(r); r.enabled = false; }
            Seat();
            _button.text = English ? "Get off early" : "Erken in";
            PhonePanelController.Instance?.SetCustomWaypoint(_target, _destination);
            _rider.RaiseStatusMessage(English ? "Taxi −200 ₺ · Drag to look around" : "Taksi −200 ₺ · Etrafa bakmak için kaydır");
        }

        private void Seat()
        {
            Transform car = _liveTaxi.transform;
            _lastSeat = car.TransformPoint(.36f, .35f, -.1f);
            _rider.FootController.transform.SetPositionAndRotation(_lastSeat, car.rotation);
        }

        private void LateUpdate()
        {
            if (!HasRider || _camera == null || _liveTaxi == null || Time.timeScale == 0) return;
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.isPressed && !pointer.press.wasPressedThisFrame)
            {
                Vector2 drag = pointer.delta.ReadValue() * (150f / Mathf.Max(1, Screen.width));
                _yaw = Mathf.Clamp(_yaw + drag.x, -110f, 110f);
                _pitch = Mathf.Clamp(_pitch - drag.y, -32f, 40f);
            }
            Transform car = _liveTaxi.transform;
            Vector3 eye = car.InverseTransformPoint(_liveTaxi.GetFirstPersonCockpitEyeWorldPos());
            eye.x = Mathf.Abs(eye.x);
            _camera.transform.SetPositionAndRotation(car.TransformPoint(eye), car.rotation * Quaternion.Euler(_pitch, _yaw, 0));
        }

        private void OnDisable()
        {
            if (RideActive) EndRide(false, true);
        }

        private void EndRide(bool arrived, bool interrupted = false)
        {
            bool seated = HasRider;
            _phase = RidePhase.Idle;
            _resumeAiTimer = 4;
            _aiSpeed = 0;
            if (_controls != null) Destroy(_controls);
            if (_boardTrigger != null) _boardTrigger.enabled = true;
            if (seated)
            {
                foreach (var r in _hidden) if (r != null) r.enabled = true;
                _hidden.Clear();
                if (_rider != null)
                {
                    var foot = _rider.FootController;
                    if (foot != null && _rider.CurrentMode == ControlMode.OnFoot)
                    {
                        foot.SetSeatedState(false);
                        if (!interrupted && _liveTaxi != null)
                        {
                            var car = _liveTaxi.transform;
                            Vector3 exit = car.position + car.right * 2.2f;
                            if (WorldPlacementValidator.TryFindFreeStandingSpot(exit, 5f, out var free)) exit = free;
                            foot.TeleportTo(exit + Vector3.up * .15f, car.rotation);
                        }
                    }
                    _rider.SetModalLock(this, false);
                }
                if (_camera != null) { _camera.nearClipPlane = _clip; _camera.fieldOfView = _fov; }
                if (_rig != null) { _rig.ExternalCameraControl = false; _rig.SnapBehindTargetImmediate(); }
            }
            if (interrupted) return;
            if (seated && Vector3.Distance(_rider.ActiveWorldPosition, _target) > 6f)
                PhonePanelController.Instance?.SetCustomWaypoint(_target, _destination);
            else PhonePanelController.Instance?.ClearCustomWaypoint();
            _rider.RaiseStatusMessage(arrived ? (English ? $"Arrived near {_destination}" : $"{_destination} yakınında indin.")
                : seated ? (English ? "Left the taxi." : "Taksiden indin.") : (English ? "Taxi cancelled. No charge." : "Taksi iptal edildi. Ücret alınmadı."));
        }
    }
}
