using System;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Articulated, paint-matched car door rig mounted flush along the front doorway during a GTA carjacking
    /// so the player visibly grabs the chrome handle, swings the driver door open (0° -> +68°), drags the seated
    /// driver out through the open doorway, watches any front passenger swing the right door open (0° -> -64°)
    /// and climb out, and then slams the door cleanly shut before driving off.
    /// Zero colliders, zero material leaks, auto-cleans up immediately after closing.
    /// </summary>
    public sealed class HijackSwingingDoor : MonoBehaviour
    {
        private Transform _hinge;
        private Transform _handle;
        private Renderer[] _renderers;
        private bool _renderersVisible;
        private float _currentAngle;
        private float _targetAngle;
        private float _speedDegPerSec = 310f;
        private bool _closingToDestroy;
        private float _closeDelay;
        private bool _slamPlayed;
        private SedanVehicleController _vehicle;
        private bool _leftSide;

        private static Material _sharedTrimMat;
        private static Material _sharedGlassMat;
        private static Material _sharedChromeMat;

        public Transform HandleTransform => _handle != null ? _handle : transform;
        public float CurrentAngle => _currentAngle;
        public bool AreVisualsVisible => _renderersVisible;

        public static HijackSwingingDoor Attach(SedanVehicleController vehicle, bool leftSide)
        {
            if (vehicle == null) return null;

            VehicleRig rig = vehicle.GetComponentInChildren<VehicleRig>(true);
            CoachStyle style = rig != null ? rig.Style : CoachStyle.Classic;
            Chassis c = Chassis.Of(style);

            Transform parent = vehicle.BodyVisualRoot != null ? vehicle.BodyVisualRoot : vehicle.transform;
            GameObject host = new GameObject(leftSide ? "HijackDoor_Left" : "HijackDoor_Right");
            host.transform.SetParent(parent, false);

            // Compute exact front door hinge & panel dimensions matching Chassis.Of(style)
            VehicleOccupants.GetSteeringWheelSpec(style, out Vector3 swCenter, out _, out _);
            float baseSeatZ = style == CoachStyle.Van ? 0.86f : style == CoachStyle.Pickup ? 0.12f : style == CoachStyle.GT ? -0.086f : -0.25f;
            float seatZ = Mathf.Clamp(swCenter.z - 0.50f, baseSeatZ - 0.04f, swCenter.z - 0.42f);

            float sideSign = leftSide ? -1f : 1f;
            float halfW = c.width * 0.5f;
            float doorLen = style == CoachStyle.Coupe || style == CoachStyle.GT ? 1.06f : 0.94f;
            float hingeZ = Mathf.Min(c.front - 0.18f, seatZ + 0.62f);
            float sillY = Mathf.Clamp(c.belt - 0.54f, 0.28f, 0.56f);
            float lowerH = Mathf.Max(0.42f, c.belt - sillY);
            float windowH = Mathf.Max(0.28f, (c.height - c.belt) * 0.86f);

            host.transform.localPosition = new Vector3(sideSign * (halfW + 0.014f), sillY, hingeZ);
            host.transform.localRotation = Quaternion.identity;

            EnsureSharedDoorMats();
            Material paintMat = FindCarPaintMaterial(vehicle.gameObject) ?? _sharedTrimMat;

            // Lower painted metal door leaf extending backward (-Z) from the front A-pillar hinge
            float thick = 0.055f;
            float inShift = -sideSign * (thick * 0.5f);
            MakePart("DoorSkin", PrimitiveType.Cube, host.transform,
                new Vector3(inShift, lowerH * 0.5f, -doorLen * 0.5f),
                new Vector3(thick, lowerH, doorLen), paintMat);

            // Inner dark cabin door card
            MakePart("DoorCardInner", PrimitiveType.Cube, host.transform,
                new Vector3(-sideSign * (thick + 0.012f), lowerH * 0.50f, -doorLen * 0.50f),
                new Vector3(0.022f, lowerH * 0.88f, doorLen * 0.92f), _sharedTrimMat);

            // Beltline rubber weatherstrip
            MakePart("BeltTrim", PrimitiveType.Cube, host.transform,
                new Vector3(inShift, lowerH + 0.012f, -doorLen * 0.5f),
                new Vector3(thick + 0.012f, 0.028f, doorLen + 0.01f), _sharedTrimMat);

            // Upper window frame with authentic inward greenhouse tumblehome so the open door matches Coach_*.fbx rooflines
            float topSlopeZ = doorLen * 0.30f;
            float tumbleIn = -sideSign * 0.115f;

            Vector3 bBot = new Vector3(inShift, lowerH, -doorLen + 0.024f);
            Vector3 bTop = new Vector3(inShift + tumbleIn, lowerH + windowH, -doorLen + 0.055f);
            Vector3 bDelta = bTop - bBot;
            Transform bRail = MakePart("WindowRearPillar", PrimitiveType.Cube, host.transform,
                (bBot + bTop) * 0.5f,
                new Vector3(0.036f, bDelta.magnitude, 0.044f), _sharedTrimMat);
            bRail.localRotation = Quaternion.FromToRotation(Vector3.up, bDelta.normalized);

            MakePart("WindowTopRail", PrimitiveType.Cube, host.transform,
                new Vector3(inShift + tumbleIn, lowerH + windowH, -(doorLen + topSlopeZ) * 0.5f),
                new Vector3(0.036f, 0.034f, Mathf.Max(0.24f, doorLen - topSlopeZ - 0.04f)), _sharedTrimMat);

            // Sloped front A-pillar glass edge leaning inward with cabin greenhouse
            Vector3 aBot = new Vector3(inShift, lowerH, -0.02f);
            Vector3 aTop = new Vector3(inShift + tumbleIn, lowerH + windowH, -topSlopeZ);
            Vector3 aDelta = aTop - aBot;
            Transform aRail = MakePart("WindowFrontPillar", PrimitiveType.Cube, host.transform,
                (aBot + aTop) * 0.5f,
                new Vector3(0.034f, aDelta.magnitude, 0.036f), _sharedTrimMat);
            aRail.localRotation = Quaternion.FromToRotation(Vector3.up, aDelta.normalized);

            // Semi-transparent tinted door window pane matching the inward tumblehome tilt
            Transform glassTr = MakePart("DoorGlass", PrimitiveType.Cube, host.transform,
                new Vector3(inShift + tumbleIn * 0.5f, lowerH + windowH * 0.48f, -(doorLen + topSlopeZ * 0.55f) * 0.5f),
                new Vector3(0.010f, windowH * 0.88f, Mathf.Max(0.24f, doorLen - topSlopeZ * 0.65f)), _sharedGlassMat);
            float glassTiltDeg = sideSign * Mathf.Atan2(Mathf.Abs(tumbleIn), Mathf.Max(0.15f, windowH)) * Mathf.Rad2Deg;
            glassTr.localRotation = Quaternion.Euler(0f, 0f, glassTiltDeg);

            // Crisp exterior chrome door handle (exact IK grab target for PlayDoorReach!)
            Transform handleRoot = new GameObject("DoorHandle").transform;
            handleRoot.SetParent(host.transform, false);
            handleRoot.localPosition = new Vector3(sideSign * 0.015f, lowerH - 0.11f, -doorLen + 0.18f);
            MakePart("HandleBar", PrimitiveType.Cube, handleRoot,
                Vector3.zero, new Vector3(0.024f, 0.026f, 0.145f), _sharedChromeMat);

            HijackSwingingDoor door = host.AddComponent<HijackSwingingDoor>();
            door._hinge = host.transform;
            door._handle = handleRoot;
            door._vehicle = vehicle;
            door._leftSide = leftSide;
            door._renderers = host.GetComponentsInChildren<Renderer>(true);
            // Keep door visuals hidden while closed (0 deg) so the car's original Coach body has zero frame overhang;
            // visuals appear the instant the hinge begins swinging open (> 1.2 deg)!
            door.SetRenderersVisible(false, force: true);
            return door;
        }

        private void SetRenderersVisible(bool visible, bool force = false)
        {
            if (!force && visible == _renderersVisible) return;
            _renderersVisible = visible;
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null) _renderers[i].enabled = visible;
            }
        }

        public void Open(float openAngleDeg, float speedDegPerSec = 310f)
        {
            _closingToDestroy = false;
            _targetAngle = openAngleDeg;
            _speedDegPerSec = speedDegPerSec;
        }

        public void CloseAndDestroy(float delaySeconds = 0.05f, float speedDegPerSec = 340f)
        {
            _closingToDestroy = true;
            _closeDelay = Mathf.Max(0f, delaySeconds);
            _speedDegPerSec = speedDegPerSec;
            _slamPlayed = false;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_closingToDestroy)
            {
                if (_closeDelay > 0f)
                {
                    _closeDelay -= dt;
                    return;
                }
                _targetAngle = 0f;
            }

            _currentAngle = Mathf.MoveTowards(_currentAngle, _targetAngle, _speedDegPerSec * dt);
            SetRenderersVisible(Mathf.Abs(_currentAngle) >= 1.2f);
            if (_hinge != null)
            {
                _hinge.localRotation = Quaternion.Euler(0f, _currentAngle, 0f);
            }

            if (_closingToDestroy && Mathf.Abs(_currentAngle) <= 0.5f)
            {
                SetRenderersVisible(false);
                if (!_slamPlayed)
                {
                    _slamPlayed = true;
                    if (_vehicle != null)
                    {
                        _vehicle.TriggerDoorSuspensionJolt(leftSide: _leftSide, strength: 0.72f);
                    }
                }
                Destroy(gameObject);
            }
        }

        private static Transform MakePart(string name, PrimitiveType prim, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(prim);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go.transform;
        }

        private static Material FindCarPaintMaterial(GameObject car)
        {
            if (car == null) return null;
            Renderer[] rends = car.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null || r.sharedMaterial == null) continue;
                string n = r.name;
                if (n.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.sharedMaterial.name.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return r.sharedMaterial;
                }
            }
            return null;
        }

        private static Shader _cachedDoorLitShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSharedDoorAssets()
        {
            void SafeDestroy(ref Material m)
            {
                if (m == null) return;
                if (Application.isPlaying) Destroy(m);
                else DestroyImmediate(m);
                m = null;
            }
            SafeDestroy(ref _sharedTrimMat);
            SafeDestroy(ref _sharedChromeMat);
            SafeDestroy(ref _sharedGlassMat);
            _cachedDoorLitShader = null;
        }

        private static void EnsureSharedDoorMats()
        {
            if (_sharedTrimMat != null && _sharedGlassMat != null && _sharedChromeMat != null) return;
            if (_cachedDoorLitShader == null)
            {
                _cachedDoorLitShader = Shader.Find("Universal Render Pipeline/Lit")
                                       ?? Resources.Load<Shader>("Shaders/GridroamMobilePBR")
                                       ?? Shader.Find("Standard");
            }
            Shader lit = _cachedDoorLitShader;
            if (lit == null) return;

            if (_sharedTrimMat == null)
            {
                _sharedTrimMat = new Material(lit) { name = "MAT_HijackDoorTrim", enableInstancing = true };
                if (_sharedTrimMat.HasProperty("_BaseColor")) _sharedTrimMat.SetColor("_BaseColor", new Color(0.08f, 0.09f, 0.11f, 1f));
                if (_sharedTrimMat.HasProperty("_Smoothness")) _sharedTrimMat.SetFloat("_Smoothness", 0.35f);
            }
            if (_sharedChromeMat == null)
            {
                _sharedChromeMat = new Material(lit) { name = "MAT_HijackDoorChrome", enableInstancing = true };
                if (_sharedChromeMat.HasProperty("_BaseColor")) _sharedChromeMat.SetColor("_BaseColor", new Color(0.78f, 0.82f, 0.88f, 1f));
                if (_sharedChromeMat.HasProperty("_Metallic")) _sharedChromeMat.SetFloat("_Metallic", 0.85f);
                if (_sharedChromeMat.HasProperty("_Smoothness")) _sharedChromeMat.SetFloat("_Smoothness", 0.82f);
            }
            if (_sharedGlassMat == null)
            {
                _sharedGlassMat = new Material(lit) { name = "MAT_HijackDoorGlass", enableInstancing = true };
                if (_sharedGlassMat.HasProperty("_BaseColor")) _sharedGlassMat.SetColor("_BaseColor", new Color(0.14f, 0.22f, 0.28f, 0.56f));
                if (_sharedGlassMat.HasProperty("_Smoothness")) _sharedGlassMat.SetFloat("_Smoothness", 0.94f);
                if (_sharedGlassMat.HasProperty("_Surface")) _sharedGlassMat.SetFloat("_Surface", 1f);
                if (_sharedGlassMat.HasProperty("_ZWrite")) _sharedGlassMat.SetFloat("_ZWrite", 0f);
                if (_sharedGlassMat.HasProperty("_SrcBlend")) _sharedGlassMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_sharedGlassMat.HasProperty("_DstBlend")) _sharedGlassMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _sharedGlassMat.renderQueue = 3000;
                _sharedGlassMat.SetOverrideTag("RenderType", "Transparent");
            }
        }
    }

    /// <summary>
    /// GTA-style zero-teleport carjacking occupant actor:
    /// Starts seated inside the exact vehicle seat (zero pop/teleport), reacts when the door swings open,
    /// is continuously dragged from the driver's seat through the open doorway onto the asphalt (or, for a
    /// front passenger, climbs continuously out the right passenger door onto the street), then gets up
    /// to angrily chase the stolen car or sprints away down the sidewalk.
    /// Auto-cleans up once far away or after lifetime expires (zero scene leaks).
    /// </summary>
    public sealed class EvictedVehicleOccupantActor : MonoBehaviour
    {
        private enum State
        {
            SeatedWaiting = 0,
            BeingPulledOut = 1,
            ThrownOut = 2,
            PassengerSeatedWaiting = 3,
            StepOutPassenger = 4,
            PanicPause = 5,
            GetUp = 6,
            ChaseCar = 7,
            FleeSidewalk = 8
        }

        private ProceduralHumanoid _hum;
        private Rigidbody _rb;
        private CapsuleCollider _col;
        private Transform _stolenCar;
        private SedanVehicleController _stolenController;
        private State _state;
        private Vector3 _vel;

        // Continuous seat -> open door -> street trajectory (eliminates any teleportation!)
        private Vector3 _seatWorldPos;
        private Vector3 _doorSillWorldPos;
        private Vector3 _exitWorldPos;
        private Quaternion _seatWorldRot;
        private Quaternion _exitWorldRot;
        private Vector3 _ejectDir;
        private float _trajDuration;
        private float _trajElapsed;
        private bool _knockdownTriggered;
        private bool _stoodUpOutside;
        private bool _doorJoltFired;

        private float _stateTimer;
        private float _colliderEnableTimer;
        private float _lifeTimer;
        private float _groundY;
        private bool _isDriver;
        private bool _willChase;
        private Vector3 _fleeGoal;
        private float _shoutCooldown;

        public bool IsDriver => _isDriver;
        public bool IsSteppingOut => _state == State.StepOutPassenger || _state == State.PassengerSeatedWaiting;
        public bool IsSeatedOrBeingPulled => _state == State.SeatedWaiting || _state == State.BeingPulledOut;

        private static readonly string[] DriverShoutTr =
        {
            "Hey!! Arabamı mı çalıyorsun?! İmdat!",
            "Ne yapıyorsun be?! İn arabamdan!",
            "İmdat! Hırsız var, arabamı çaldı!",
            "Dur orada! Zabıta çağırıyorum!"
        };
        private static readonly string[] DriverShoutEn =
        {
            "Hey!! Are you stealing my car?!",
            "What the— get out of my car!",
            "Help! Somebody stole my car!",
            "Stop right there! I'm calling security!"
        };
        private static readonly string[] ChaseShoutTr =
        {
            "Dur! Geri ver arabamı!",
            "Kaçamazsın, plakanı aldım!",
            "İn aşağı diyorum sana!"
        };
        private static readonly string[] ChaseShoutEn =
        {
            "Hey! Give me back my car!",
            "Stop right there, get out!",
            "You won't get away with this!"
        };
        private static readonly string[] PassengerShoutTr =
        {
            "Ayy! Arabayı çalıyorlar, çabuk inelim!",
            "İmdat! Bırak bizi, iniyorum!",
            "Ne oluyor?! Hırsız var, kaç!",
            "Dur! İniyorum, yaklaşma bana!"
        };
        private static readonly string[] PassengerShoutEn =
        {
            "Whoa! Carjacker— I'm getting out!",
            "Help! Let me out of here!",
            "Oh no, they're stealing the car! Run!",
            "Stop! I'm getting out, stay back!"
        };

        public static EvictedVehicleOccupantActor SpawnSingle(
            Transform carTransform,
            string characterKey,
            int lookSeed,
            bool isElder,
            Color? uniformColor,
            bool isDriver,
            SedanVehicleController stolenController = null,
            bool startSeatedInside = false)
        {
            if (carTransform == null || string.IsNullOrEmpty(characterKey)) return null;

            Vector3 carPos = carTransform.position;
            Vector3 carFwd = carTransform.forward;
            carFwd.y = 0f;
            if (carFwd.sqrMagnitude < 0.001f) carFwd = Vector3.forward;
            carFwd.Normalize();
            Vector3 carRight = Vector3.Cross(Vector3.up, carFwd).normalized;

            VehicleRig rig = carTransform.GetComponentInChildren<VehicleRig>(true);
            CoachStyle style = rig != null ? rig.Style : CoachStyle.Classic;
            Chassis ch = Chassis.Of(style);
            float halfW = ch.width * 0.5f;

            // Exact seat-origin coordinates matching cabin cushion height while keeping seated feet above low Coupe/GT floorpans
            float seatHeight = Mathf.Clamp(ch.height - 0.96f, 0.36f, 0.68f);
            float baseSeatZ = style == CoachStyle.Van ? 0.86f : style == CoachStyle.Pickup ? 0.12f : style == CoachStyle.GT ? -0.086f : -0.25f;
            VehicleOccupants.GetSteeringWheelSpec(style, out Vector3 swCenter, out _, out _);
            float drvSeatZ = Mathf.Clamp(swCenter.z - 0.50f, baseSeatZ - 0.04f, swCenter.z - 0.42f);

            float sideSign = isDriver ? -1f : 1f;
            bool paxFallbackLeft = false;
            if (!isDriver)
            {
                Vector3 probeRight = carPos + carRight * (halfW + 0.56f) + carFwd * (baseSeatZ + 0.08f);
                if (!IsDoorExitClear(probeRight, carTransform))
                {
                    sideSign = -1f;
                    paxFallbackLeft = true;
                }
            }

            float seatLocalZ = isDriver ? drvSeatZ : baseSeatZ;
            Vector3 seatWorld = carTransform.TransformPoint(new Vector3(isDriver ? -0.38f : 0.38f, seatHeight, seatLocalZ));
            float fwdSill = isDriver
                ? (seatLocalZ + 0.04f)
                : (paxFallbackLeft ? (seatLocalZ - 0.38f) : (seatLocalZ + 0.06f));
            // Door sill lies cleanly OUTSIDE the car roofline (halfW + 0.38m) so occupant never stands up inside the roof!
            Vector3 sillWorld = carPos + carRight * (sideSign * (halfW + 0.38f)) + carFwd * fwdSill;
            Vector3 exitWorld = isDriver
                ? carPos - carRight * (halfW + 1.04f) + carFwd * (seatLocalZ + 0.05f)
                : carPos + carRight * (sideSign * (halfW + 1.06f)) + carFwd * (fwdSill - 0.12f);

            float groundY = SampleRoadGroundY(exitWorld, carPos.y);
            sillWorld.y = groundY + (isDriver ? 0.03f : 0.02f);
            exitWorld.y = groundY + (isDriver ? 0.05f : 0.01f);

            Quaternion seatRot = Quaternion.LookRotation(carFwd, Vector3.up);
            Quaternion exitRot = isDriver
                ? Quaternion.LookRotation(carRight, Vector3.up) // Facing back toward car door as they get pulled out!
                : Quaternion.LookRotation(carRight * sideSign, Vector3.up); // Stepping outward onto curb!

            GameObject go = new GameObject($"Evicted{(isDriver ? "Driver" : "Passenger")}_{characterKey}");
            if (startSeatedInside)
            {
                go.transform.position = seatWorld;
                go.transform.rotation = seatRot;
            }
            else
            {
                go.transform.position = isDriver ? exitWorld : sillWorld;
                go.transform.rotation = exitRot;
            }

            bool narrow = characterKey == "Elif" || characterKey == "Defne" || characterKey == "Ayla";
            ProceduralHumanoid hum = ProceduralHumanoid.BuildWithCustomParts(
                go.transform,
                mountPart: null,
                height: narrow ? 1.70f : 1.78f,
                shoulderX: narrow ? 0.174f : 0.200f,
                hipX: narrow ? 0.102f : 0.106f,
                shoulderY: 0.382f);
            hum.AlwaysFullRatePose = true;

            // Attach the EXACT same Mixamo character model & CharacterLook seed that was sitting inside the car!
            MixamoNpcSkin.TryAttachExact(hum, characterKey, lookSeed, isElder, uniformColor);

            CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.88f, 0f);
            cap.radius = 0.28f;
            cap.height = 1.76f;
            cap.enabled = false;

            Rigidbody rb = WorldPhysicsSolidifier.EnsureKinematicRigidbody(go);

            EvictedVehicleOccupantActor actor = go.AddComponent<EvictedVehicleOccupantActor>();
            actor._hum = hum;
            actor._rb = rb;
            actor._col = cap;
            actor._colliderEnableTimer = startSeatedInside ? 1.60f : (isDriver ? 0.48f : 0.56f);
            actor._stolenCar = carTransform;
            actor._stolenController = stolenController;
            actor._seatWorldPos = seatWorld;
            actor._doorSillWorldPos = sillWorld;
            actor._exitWorldPos = exitWorld;
            actor._seatWorldRot = seatRot;
            actor._exitWorldRot = exitRot;
            actor._groundY = groundY;
            actor._isDriver = isDriver;
            actor._lifeTimer = 26f;
            actor._willChase = isDriver && !isElder && UnityEngine.Random.value < 0.42f;
            actor._ejectDir = (carRight * sideSign + carFwd * (isDriver ? 0.14f : -0.22f)).normalized;

            Vector3 sidewalkEscape = exitWorld + carRight * (sideSign * 3.2f) - carFwd * 14f;
            actor._fleeGoal = NpcSmartNavigation.SnapPointOffRoadwayToSidewalk(sidewalkEscape, 2.2f);

            if (startSeatedInside)
            {
                if (isDriver)
                {
                    actor._state = State.SeatedWaiting;
                    hum.SetSitting(true, driving: true);
                    if (stolenController != null && stolenController.SteeringColumn != null)
                    {
                        hum.SetSteeringWheel(stolenController.SteeringColumn);
                    }
                }
                else
                {
                    actor._state = State.PassengerSeatedWaiting;
                    hum.SetSitting(true, driving: false);
                }
            }
            else
            {
                if (isDriver)
                {
                    actor.BeginImmediateThrow();
                }
                else
                {
                    actor.BeginPassengerBailOut(fromSeated: false);
                }
            }

            return actor;
        }

        /// <summary>Called the instant the player grabs the handle and swings the driver's door open.</summary>
        public void NotifyDoorOpened(Vector3 lookAtPlayerPos)
        {
            if (_hum == null) return;
            _hum.SetLookAtPoint(true, lookAtPlayerPos + Vector3.up * 1.48f);
            bool en = LocalizationService.IsEnglish;
            if (_isDriver)
            {
                string line = en
                    ? DriverShoutEn[UnityEngine.Random.Range(0, DriverShoutEn.Length)]
                    : DriverShoutTr[UnityEngine.Random.Range(0, DriverShoutTr.Length)];
                NpcSpeechBubbleManager.Say(transform, en ? "Driver" : "Sürücü", line, 3.6f, NpcBubbleMood.Alert, 2.0f);
            }
        }

        /// <summary>
        /// Continuously drags the seated driver FROM the driver's seat, THROUGH the open left doorway,
        /// and throws them onto the asphalt with knockdown physics — ZERO teleport!
        /// </summary>
        public void BeginPullOut()
        {
            if (!_isDriver || _state == State.BeingPulledOut || _state == State.ThrownOut) return;
            _hum?.SetSteeringWheel(null);
            // Stay crouched/seated while sliding laterally out of the cabin doorway so the head never clips the roof!
            _hum?.SetSitting(true, driving: false);
            _state = State.BeingPulledOut;
            _trajDuration = 0.44f;
            _trajElapsed = 0f;
            _knockdownTriggered = false;
            _stoodUpOutside = false;
            _colliderEnableTimer = 0.68f;
        }

        /// <summary>
        /// Continuously moves the seated front passenger FROM the right seat, THROUGH the open right doorway,
        /// onto the curb/asphalt with animated Mixamo leg stride, then panics and sprints down the sidewalk!
        /// </summary>
        public void BeginPassengerBailOut(bool fromSeated = true)
        {
            if (_isDriver || _state == State.StepOutPassenger || _state == State.FleeSidewalk) return;
            // Stay crouched/seated until clearing the right roofline (u >= 0.48), then stand up cleanly outside!
            if (fromSeated)
            {
                _hum?.SetSitting(true, driving: false);
                _stoodUpOutside = false;
            }
            else
            {
                _hum?.SetSitting(false);
                _stoodUpOutside = true;
            }
            _state = State.StepOutPassenger;
            _trajDuration = fromSeated ? 0.56f : 0.44f;
            _trajElapsed = fromSeated ? 0f : 0.27f;
            _doorJoltFired = !fromSeated;
            _colliderEnableTimer = 0.65f;

            bool en = LocalizationService.IsEnglish;
            string line = en
                ? PassengerShoutEn[UnityEngine.Random.Range(0, PassengerShoutEn.Length)]
                : PassengerShoutTr[UnityEngine.Random.Range(0, PassengerShoutTr.Length)];
            NpcSpeechBubbleManager.Say(transform, en ? "Passenger" : "Yolcu", line, 3.4f, NpcBubbleMood.Alert, 2.0f);
        }

        private void BeginImmediateThrow()
        {
            _state = State.ThrownOut;
            _stateTimer = 1.35f;
            _vel = _ejectDir * 2.85f + Vector3.up * 0.30f;
            _hum?.PlayKnockdown(1.35f);

            bool en = LocalizationService.IsEnglish;
            string line = en
                ? DriverShoutEn[UnityEngine.Random.Range(0, DriverShoutEn.Length)]
                : DriverShoutTr[UnityEngine.Random.Range(0, DriverShoutTr.Length)];
            NpcSpeechBubbleManager.Say(transform, en ? "Driver" : "Sürücü", line, 3.4f, NpcBubbleMood.Alert, 2.0f);
        }

        private static readonly Collider[] ExitProbeHits = new Collider[12];

        private static bool IsDoorExitClear(Vector3 worldPos, Transform ignoreCar)
        {
            Vector3 p0 = new Vector3(worldPos.x, worldPos.y + 0.55f, worldPos.z);
            Vector3 p1 = new Vector3(worldPos.x, worldPos.y + 1.45f, worldPos.z);
            int hits = Physics.OverlapCapsuleNonAlloc(p0, p1, 0.32f, ExitProbeHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider c = ExitProbeHits[i];
                if (c == null || c.isTrigger) continue;
                if (ignoreCar != null && c.transform.IsChildOf(ignoreCar)) continue;
                if (c.GetComponentInParent<PlayerFootController>() != null) continue;
                if (c.GetComponentInParent<EvictedVehicleOccupantActor>() != null) continue;
                return false;
            }
            return true;
        }

        private bool SeenByCamera()
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 v = cam.WorldToViewportPoint(transform.position + Vector3.up);
            return v.z > -1f && v.x > -0.15f && v.x < 1.15f && v.y > -0.25f && v.y < 1.25f;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            _lifeTimer -= dt;
            if (_shoutCooldown > 0f) _shoutCooldown -= dt;
            if (_col != null && !_col.enabled && _state != State.SeatedWaiting && _state != State.PassengerSeatedWaiting)
            {
                _colliderEnableTimer -= dt;
                if (_colliderEnableTimer <= 0f) _col.enabled = true;
            }

            Vector3 playerPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : Vector3.zero;
            // Nobody dissolves before the player's eyes: after their time they go once out of sight, after a minute more in any case.
            float awaySq = (transform.position - playerPos).sqrMagnitude;
            if (awaySq > 64f * 64f || (_lifeTimer <= 0f && (awaySq > 34f * 34f || _lifeTimer < -60f || !SeenByCamera())))
            {
                Destroy(gameObject);
                return;
            }

            if (_state == State.SeatedWaiting || _state == State.PassengerSeatedWaiting)
            {
                // Stay anchored cleanly inside the stationary car seat while the player approaches & opens the door
                transform.position = _seatWorldPos;
                transform.rotation = _seatWorldRot;
                _hum?.SetLocomotion(0f, true, 0f);
                return;
            }

            if (_state == State.BeingPulledOut)
            {
                // Continuous 2-segment pull trajectory: Seat -> Open Left Door Sill -> Street Release (ZERO teleport!)
                _trajElapsed += dt;
                float u = Mathf.Clamp01(_trajElapsed / Mathf.Max(0.18f, _trajDuration));
                Vector3 pos = EvaluateTwoStage(_seatWorldPos, _doorSillWorldPos, _exitWorldPos, u);
                transform.position = pos;
                transform.rotation = Quaternion.Slerp(_seatWorldRot, _exitWorldRot, Mathf.SmoothStep(0f, 1f, u));

                // Trigger stand-release + knockdown ONLY once fully outside the car roofline (u >= 0.48) — zero roof clipping!
                if (!_knockdownTriggered && u >= 0.48f)
                {
                    _knockdownTriggered = true;
                    _stoodUpOutside = true;
                    _hum?.SetSitting(false);
                    _hum?.SetLookAtPoint(false, Vector3.zero);
                    _hum?.PlayKnockdown(1.28f);
                }

                if (u >= 1f)
                {
                    _state = State.ThrownOut;
                    _stateTimer = 1.05f;
                    _vel = _ejectDir * 2.15f + Vector3.up * 0.15f;
                }
                return;
            }

            if (_state == State.StepOutPassenger)
            {
                _trajElapsed += dt;
                if (!_doorJoltFired && _trajElapsed >= 0.06f)
                {
                    _doorJoltFired = true;
                    GameFeelAudio.PlayCarDoorOpenAndClose();
                    _stolenController?.TriggerDoorSuspensionJolt(leftSide: false, strength: 0.95f);
                }

                // Continuous 2-segment step-out: Right Seat -> Open Right Door Sill (crouched) -> Stand & Curb/Street (ZERO roof clip!)
                float u = Mathf.Clamp01(_trajElapsed / Mathf.Max(0.18f, _trajDuration));
                if (!_stoodUpOutside && u >= 0.48f)
                {
                    _stoodUpOutside = true;
                    _hum?.SetSitting(false);
                }

                Vector3 prev = transform.position;
                Vector3 nextPos = EvaluateTwoStage(_seatWorldPos, _doorSillWorldPos, _exitWorldPos, u);
                transform.position = nextPos;

                Vector3 outDir = nextPos - prev;
                outDir.y = 0f;
                if (!_stoodUpOutside)
                {
                    transform.rotation = Quaternion.Slerp(_seatWorldRot, _exitWorldRot, Mathf.SmoothStep(0f, 1f, u / 0.48f));
                    _hum?.SetLocomotion(0f, true, 0f);
                }
                else
                {
                    if (outDir.sqrMagnitude > 0.00001f)
                    {
                        outDir.Normalize();
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(outDir, Vector3.up), 1f - Mathf.Exp(-14f * dt));
                    }
                    _hum?.SetLocomotion(2.65f, true, 0f, outDir);
                }

                if (u >= 1f)
                {
                    _state = State.PanicPause;
                    _stateTimer = 0.22f;
                    if (_stolenCar != null) _hum?.PlayStartled(0.45f, _stolenCar.position);
                }
                return;
            }

            if (_state == State.PanicPause)
            {
                _stateTimer -= dt;
                if (_stolenCar != null)
                {
                    Vector3 look = _stolenCar.position - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                }
                _hum?.SetLocomotion(0f, true, 0f);
                if (_stateTimer <= 0f)
                {
                    _state = State.FleeSidewalk;
                    _stateTimer = 11f;
                }
                return;
            }

            if (_state == State.ThrownOut)
            {
                _stateTimer -= dt;
                Vector3 pos = transform.position;

                // Vertical arc onto road surface + horizontal slide friction
                _vel.y -= 17.5f * dt;
                Vector3 horiz = new Vector3(_vel.x, 0f, _vel.z);
                float drag = pos.y <= _groundY + 0.05f ? 7.2f : 1.6f;
                horiz = Vector3.MoveTowards(horiz, Vector3.zero, drag * dt);
                _vel.x = horiz.x;
                _vel.z = horiz.z;

                Vector3 nextPos = pos + _vel * dt;
                if (nextPos.y <= _groundY)
                {
                    nextPos.y = _groundY;
                    _vel.y = 0f;
                }

                // Keep sliding out cleanly without clipping through buildings
                Vector3 step = nextPos - pos;
                Vector3 stepH = new Vector3(step.x, 0f, step.z);
                if (stepH.sqrMagnitude > 0.00001f)
                {
                    Vector3 dirRef = stepH.normalized;
                    NpcSmartNavigation.MoveActorSafely(transform, _rb, stepH, ref dirRef, false, bodyRadius: 0.28f);
                }
                Vector3 cur = transform.position;
                cur.y = nextPos.y;
                transform.position = cur;

                _hum?.SetLocomotion(0f, cur.y <= _groundY + 0.06f, _vel.y);

                if (_stateTimer <= 0f)
                {
                    if (_isDriver)
                    {
                        _state = State.GetUp;
                        _stateTimer = 0.35f;
                    }
                    else
                    {
                        _state = State.FleeSidewalk;
                        _stateTimer = 10f;
                    }
                }
                return;
            }

            if (_state == State.GetUp)
            {
                _stateTimer -= dt;
                _hum?.SetLocomotion(0f, true, 0f);
                if (_stateTimer <= 0f)
                {
                    if (_willChase && _stolenCar != null)
                    {
                        _state = State.ChaseCar;
                        _stateTimer = 7.5f;
                        bool en = LocalizationService.IsEnglish;
                        NpcSpeechBubbleManager.Say(
                            transform,
                            en ? "Driver" : "Sürücü",
                            en ? ChaseShoutEn[UnityEngine.Random.Range(0, ChaseShoutEn.Length)]
                               : ChaseShoutTr[UnityEngine.Random.Range(0, ChaseShoutTr.Length)],
                            2.8f,
                            NpcBubbleMood.Alert,
                            2.0f);
                    }
                    else
                    {
                        _state = State.FleeSidewalk;
                        _stateTimer = 10f;
                    }
                }
                return;
            }

            if (_state == State.ChaseCar)
            {
                _stateTimer -= dt;
                if (_stolenCar == null || _stateTimer <= 0f)
                {
                    _state = State.FleeSidewalk;
                    _stateTimer = 8f;
                    return;
                }

                // Aim toward driver's door of the stolen car
                Vector3 target = _stolenCar.position - _stolenCar.right * 1.45f;
                Vector3 toTarget = target - transform.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;
                if (dist > 34f)
                {
                    _state = State.FleeSidewalk;
                    _stateTimer = 7f;
                    return;
                }

                if (dist > 1.35f)
                {
                    Vector3 desired = toTarget / dist;
                    Vector3 steer = NpcSmartNavigation.ComputeSmartSteering(transform, desired, 1.8f, 0.28f, avoidPlayer: false);
                    Vector3 keep = steer;
                    float spd = 4.15f;
                    NpcSmartNavigation.MoveActorSafely(transform, _rb, steer * (spd * dt), ref keep, false, bodyRadius: 0.28f, urgent: true);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(steer, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                    _hum?.SetLocomotion(NpcPathPlanner.ShownSpeed(transform, spd, dt), true, 0f, steer);
                }
                else
                {
                    // Caught up to the stopped car: bang angrily / shake fist!
                    Vector3 face = (_stolenCar.position - transform.position);
                    face.y = 0f;
                    if (face.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), 1f - Mathf.Exp(-12f * dt));
                    _hum?.SetLocomotion(0f, true, 0f);
                    if (_shoutCooldown <= 0f)
                    {
                        _shoutCooldown = 1.6f;
                        _hum?.PlayPunch();
                    }
                }
                return;
            }

            // State.FleeSidewalk
            _stateTimer -= dt;
            Vector3 toFlee = _fleeGoal - transform.position;
            toFlee.y = 0f;
            float fleeDist = toFlee.magnitude;
            if (fleeDist > 1.2f && _stateTimer > 0f)
            {
                Vector3 dir = toFlee / fleeDist;
                Vector3 steer = NpcSmartNavigation.ComputeSmartSteering(transform, dir, 1.8f, 0.28f, avoidPlayer: false);
                Vector3 keep = steer;
                float fleeSpd = _isDriver ? 3.85f : 4.20f;
                NpcSmartNavigation.MoveActorSafely(transform, _rb, steer * (fleeSpd * dt), ref keep, true, bodyRadius: 0.28f, urgent: true);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(steer, Vector3.up), 1f - Mathf.Exp(-10f * dt));
                _hum?.SetLocomotion(NpcPathPlanner.ShownSpeed(transform, fleeSpd, dt), true, 0f, steer);
            }
            else
            {
                _hum?.SetLocomotion(0f, true, 0f);
            }
        }

        private static Vector3 EvaluateTwoStage(Vector3 a, Vector3 b, Vector3 c, float u)
        {
            u = Mathf.Clamp01(u);
            if (u <= 0.48f)
            {
                float t = Mathf.SmoothStep(0f, 1f, u / 0.48f);
                return Vector3.Lerp(a, b, t);
            }
            else
            {
                float t = Mathf.SmoothStep(0f, 1f, (u - 0.48f) / 0.52f);
                return Vector3.Lerp(b, c, t);
            }
        }

        private static readonly RaycastHit[] GroundRayHits = new RaycastHit[8];

        private static float SampleRoadGroundY(Vector3 pos, float fallbackCarY)
        {
            // Road surface beneath a car door can never sit above the car's own wheel/floor height!
            float maxValidY = fallbackCarY + 0.16f;
            int count = Physics.RaycastNonAlloc(
                new Vector3(pos.x, fallbackCarY + 0.65f, pos.z),
                Vector3.down,
                GroundRayHits,
                4.0f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            float y = Mathf.Max(0.04f, fallbackCarY - 0.10f);
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = GroundRayHits[i];
                if (h.collider == null || h.normal.y < 0.65f || h.point.y > maxValidY) continue;
                if (h.collider is CharacterController) continue;
                if (h.collider.GetComponentInParent<PlayerFootController>() != null ||
                    h.collider.GetComponentInParent<ProceduralHumanoid>() != null ||
                    h.collider.GetComponentInParent<VehicleRig>() != null ||
                    h.collider.GetComponentInParent<SedanVehicleController>() != null) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    y = h.point.y + 0.02f;
                }
            }
            return y;
        }
    }

    public static class VehicleHijackEjection
    {
        public static int SpawnEvictedOccupants(
            Transform carTransform,
            VehicleOccupants.OccupantSnapshot snapshot,
            SedanVehicleController stolenController = null)
        {
            var (driver, passenger) = SpawnStagedOccupants(carTransform, snapshot, stolenController, startSeatedInside: false);
            return (driver != null ? 1 : 0) + (passenger != null ? 1 : 0);
        }

        public static (EvictedVehicleOccupantActor driver, EvictedVehicleOccupantActor passenger) SpawnStagedOccupants(
            Transform carTransform,
            VehicleOccupants.OccupantSnapshot snapshot,
            SedanVehicleController stolenController = null,
            bool startSeatedInside = true)
        {
            if (carTransform == null || (!snapshot.HasDriver && !snapshot.HasPassenger))
                return (null, null);

            EvictedVehicleOccupantActor driver = null;
            EvictedVehicleOccupantActor pax = null;

            if (snapshot.HasDriver && !string.IsNullOrEmpty(snapshot.DriverKey))
            {
                driver = EvictedVehicleOccupantActor.SpawnSingle(
                    carTransform,
                    snapshot.DriverKey,
                    snapshot.DriverLookSeed,
                    snapshot.DriverIsElder,
                    snapshot.DriverHasUniform ? snapshot.DriverUniformColor : (Color?)null,
                    isDriver: true,
                    stolenController: stolenController,
                    startSeatedInside: startSeatedInside);
            }

            if (snapshot.HasPassenger && !string.IsNullOrEmpty(snapshot.PassengerKey))
            {
                pax = EvictedVehicleOccupantActor.SpawnSingle(
                    carTransform,
                    snapshot.PassengerKey,
                    snapshot.PassengerLookSeed,
                    snapshot.PassengerIsElder,
                    uniformColor: null,
                    isDriver: false,
                    stolenController: stolenController,
                    startSeatedInside: startSeatedInside);
            }

            return (driver, pax);
        }
    }
}
