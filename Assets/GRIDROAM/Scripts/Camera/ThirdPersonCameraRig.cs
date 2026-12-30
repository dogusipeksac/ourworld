using System.Collections.Generic;
using OurWorld.Input;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.CameraSystem
{
    /// <summary>
    /// Smooth third-person camera supporting On-Foot, Seated, Indoor, and Driving modes,
    /// touch/mouse orbit, gentle driving auto-align, indoor max-distance pull-in, and
    /// multi-hit SphereCast wall collision so the camera never clips through walls.
    /// </summary>
    public class ThirdPersonCameraRig : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Transform target;

        [Header("On-Foot & Seated Profiles")]
        [SerializeField] private Vector3 footPivotOffset = new Vector3(0f, 1.55f, 0f);
        [SerializeField] private Vector3 seatedPivotOffset = new Vector3(0f, 0.95f, 0f);
        [SerializeField] private float footDistance = 4.6f;
        [SerializeField] private float footMinPitch = -18f;
        [SerializeField] private float footMaxPitch = 58f;

        [Header("Driving Profile")]
        [SerializeField] private Vector3 drivingPivotOffset = new Vector3(0f, 1.85f, 0f);
        [SerializeField] private float drivingDistance = 7.4f;
        [SerializeField] private float drivingSpeedExtraDistance = 1.35f;
        [SerializeField] private float drivingDefaultPitch = 16f;
        [SerializeField] private float drivingAutoAlignDelay = 1.4f;
        [SerializeField] private float drivingAutoAlignSpeed = 3.2f;
        [SerializeField] private float baseFov = 58f;
        [SerializeField] private float drivingMaxFov = 68f;
        [SerializeField] private float fovMaxSpeedKmh = 120f;
        [SerializeField] private float fovSmoothSpeed = 5.5f;

        [Header("Smoothing & Collision")]
        [SerializeField] private float pivotFollowSpeed = 14f;
        [SerializeField] private float distanceBlendSpeed = 6f;
        [SerializeField] private float collisionRadius = 0.25f;
        [SerializeField] private float minCollisionDistance = 0.45f;
        [SerializeField] private LayerMask collisionMask = ~0;

        private readonly RaycastHit[] _sphereHits = new RaycastHit[16];
        private readonly Collider[] _camOverlapCols = new Collider[8];
        private readonly Dictionary<Object, float> _indoorZones = new Dictionary<Object, float>();

        private Camera _camera;
        private Rigidbody _targetRb;
        private float _yaw;
        private float _pitch = 16f;
        private float _currentDistance;
        private float _smoothedCollisionDist;
        private bool _collisionDistInit;
        private Vector3 _smoothedPivot;
        private bool _isDrivingMode;
        private bool _isSeatedMode;
        private bool _sportCameraActive;
        private float _sportCameraDistance = 7.8f;
        private float _sportCameraPitch = 24f;
        private float _sportCameraFov = 62f;
        private float? _sportLockedYaw;
        private float _timeSinceManualLook = 99f;

        // Dynamic game-feel channels (sprint FOV/pullback, landing spring dip, nitro/shift FOV impulse,
        // organic grounded stride bob, driving G-force bank & turn look-ahead, surface vibration & underwater sway)
        private float _sprintMotion01;
        private float _smoothedSprint01;
        private bool _nitroBoostActive;
        private float _nitroBoostBlend;
        private float _fovImpulse;
        private float _landingDipY;
        private float _landingDipVel;
        private float _footStrideSpeed;
        private float _stridePhase;
        private bool _underwaterActive;
        private float _driveCornerG;
        private float _smoothedDriveRollDeg;
        private float _smoothedCornerLookAheadYaw;
        private float _surfaceVibAmp;
        private float _surfaceVibDecay;

        // Strictly 2 Camera Modes ONLY: Third Person (default) & First Person!
        private bool _isFirstPerson;
        private bool _isCrouchingFp;
        private float _fpEyeHeightCurrent = 1.62f;
        private float _fpDriveLookYawOffset;
        private float _fpDriveLookPitch = 3f;
        private float _defaultNearClip = 0.2f;
        private bool _nearClipSaved;
        private Transform _cachedSedanTarget;
        private SedanVehicleController _cachedSedan;
        private Transform _cachedDriveBoundsTarget;
        private float _driveRoofHeight = 1.65f;
        private float _driveBodyHalfLength = 2.25f;
        private float _driveRoofLift;

        public bool IsFirstPerson => _isFirstPerson;
        public bool IsAimOrSportOverride => _aimCameraActive || _sportCameraActive;
        public int CameraPresetIndex => _isFirstPerson ? 1 : 0;
        public event System.Action<bool> OnCameraModeChanged;

        public void SetCrouchEyeMode(bool crouching)
        {
            _isCrouchingFp = crouching;
        }

        public void SetFirstPerson(bool firstPerson)
        {
            if (_isFirstPerson == firstPerson) return;
            _isFirstPerson = firstPerson;
            if (_isFirstPerson)
            {
                _fpDriveLookYawOffset = 0f;
                _fpDriveLookPitch = 3f;
                _pitch = Mathf.Clamp(_pitch, -20f, 20f);
                if (target != null && !_isDrivingMode)
                {
                    _fpEyeHeightCurrent = _isSeatedMode ? 1.22f : (_isCrouchingFp ? 1.08f : 1.62f);
                }
            }
            else
            {
                _pitch = _isDrivingMode ? drivingDefaultPitch : 14f;
                _collisionDistInit = false;
                _driveRoofLift = 0f;
            }
            OnCameraModeChanged?.Invoke(_isFirstPerson);
        }

        public int CycleCameraPreset()
        {
            SetFirstPerson(!_isFirstPerson);
            return CameraPresetIndex;
        }

        public string GetCameraPresetLabel(bool isEn)
        {
            return _isFirstPerson
                ? (isEn ? "First Person" : "1. Şahıs Kamera")
                : (isEn ? "Third Person" : "3. Şahıs Kamera");
        }

        public void SetSprintMotion(float sprint01)
        {
            _sprintMotion01 = Mathf.Clamp01(sprint01);
        }

        public void SetFootStrideMotion(float footSpeedMs, bool isUnderwater)
        {
            _footStrideSpeed = Mathf.Max(0f, footSpeedMs);
            _underwaterActive = isUnderwater;
        }

        public void SetDrivingDynamics(float lateralCornerG, float roadRoughness01)
        {
            _driveCornerG = Mathf.Clamp(lateralCornerG, -1.5f, 1.5f);
            _surfaceVibAmp = Mathf.Max(_surfaceVibAmp, Mathf.Clamp01(roadRoughness01) * 0.022f);
            _surfaceVibDecay = 0.14f;
        }

        public void SetNitroBoost(bool active)
        {
            _nitroBoostActive = active;
        }

        public void AddFovImpulse(float degrees)
        {
            _fovImpulse = Mathf.Clamp(_fovImpulse + degrees, -4.5f, 8.5f);
        }

        public void AddLandingDip(float strength01)
        {
            float clamped = Mathf.Clamp01(strength01);
            float kick = Mathf.Lerp(-1.35f, -3.45f, clamped);
            _landingDipVel = Mathf.Min(_landingDipVel, kick);
        }

        // Over-the-shoulder TPS Aiming / ADS / Sniper Scope profile (Shooting Range)
        private bool _aimCameraActive;
        private Vector3 _aimShoulderOffset = new Vector3(0.48f, 1.56f, 0f);
        private float _aimDistance = 2.15f;
        private float _aimFov = 50f;
        private float _aimSensScale = 0.72f;
        private float _aimMinPitch = -32f;
        private float _aimMaxPitch = 42f;
        private float _aimYawCenter = 180f;
        private float _aimYawMaxHalfArc = 64f;
        private float _aimSwayPitch;
        private float _aimSwayYaw;

        public void SetAimCameraOverride(
            bool active,
            Vector3 shoulderOffset,
            float distance,
            float fov,
            float sensScale = 0.72f,
            float minPitch = -32f,
            float maxPitch = 42f,
            float yawCenterDeg = 180f,
            float yawMaxHalfArcDeg = 64f)
        {
            _aimCameraActive = active;
            _aimShoulderOffset = shoulderOffset;
            _aimDistance = distance;
            _aimFov = fov;
            _aimSensScale = Mathf.Clamp(sensScale, 0.08f, 1.5f);
            _aimMinPitch = minPitch;
            _aimMaxPitch = maxPitch;
            _aimYawCenter = yawCenterDeg;
            _aimYawMaxHalfArc = Mathf.Clamp(yawMaxHalfArcDeg, 10f, 180f);
            if (!active)
            {
                _aimSwayPitch = 0f;
                _aimSwayYaw = 0f;
            }
        }

        public void SetAimAngles(float yawDeg, float pitchDeg)
        {
            _yaw = yawDeg;
            _pitch = pitchDeg;
            SnapAimPivotImmediate();
        }

        public void SnapAimPivotImmediate()
        {
            if (target == null) return;
            Vector3 aimRight = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
            _smoothedPivot = target.position
                + Vector3.up * _aimShoulderOffset.y
                + aimRight * _aimShoulderOffset.x;
            _currentDistance = _aimDistance;
        }

        public void AddAimDelta(float yawDeltaDeg, float pitchDeltaDeg)
        {
            _yaw += yawDeltaDeg;
            _pitch += pitchDeltaDeg;
        }

        public void ApplyAimKick(float pitchUpDeg, float yawDeg)
        {
            _pitch -= pitchUpDeg;
            _yaw += yawDeg;
        }

        public void SetAimSway(float swayPitchDeg, float swayYawDeg)
        {
            _aimSwayPitch = swayPitchDeg;
            _aimSwayYaw = swayYawDeg;
        }

        public float Pitch => _pitch;

        public Ray GetAimRay()
        {
            return new Ray(transform.position, transform.forward);
        }

        public void SetSportCameraOverride(bool active, float distance = 7.8f, float pitch = 24f, float fov = 62f, float? lockYaw = null)
        {
            _sportCameraActive = active;
            _sportCameraDistance = distance;
            _sportCameraPitch = pitch;
            _sportCameraFov = fov;
            _sportLockedYaw = lockYaw;
            if (active)
            {
                _pitch = pitch;
                if (lockYaw.HasValue) _yaw = lockYaw.Value;
                _timeSinceManualLook = 99f;
            }
        }

        public float Yaw => _yaw;
        public Vector3 FlatForward => Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
        public Vector3 FlatRight => Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
        public bool IsIndoors => _indoorZones.Count > 0;
        public bool ExternalCameraControl { get; set; }

        public void SnapBehindTargetImmediate()
        {
            if (target == null) return;
            _yaw = target.eulerAngles.y;
            _pitch = _isFirstPerson ? 3f : (_isDrivingMode ? drivingDefaultPitch : 14f);
            _fpDriveLookYawOffset = 0f;
            _fpDriveLookPitch = 3f;
            Vector3 offset = _isDrivingMode ? drivingPivotOffset : (_isSeatedMode ? seatedPivotOffset : footPivotOffset);
            _smoothedPivot = target.position + offset;
            _currentDistance = _isDrivingMode ? drivingDistance : GetEffectiveFootMaxDistance();
            _smoothedCollisionDist = _currentDistance;
            _collisionDistInit = true;
            _driveRoofLift = 0f;
            _landingDipY = 0f;
            _landingDipVel = 0f;
        }

        public bool TryGetGameplayPose(out Vector3 position, out Quaternion rotation, out float fov)
        {
            position = transform.position;
            rotation = transform.rotation;
            fov = _camera != null ? _camera.fieldOfView : baseFov;
            if (target == null) return false;

            if (_isFirstPerson && !_sportCameraActive)
            {
                if (_isDrivingMode)
                {
                    position = target.position + target.up * 1.42f + target.forward * 0.62f;
                    rotation = Quaternion.LookRotation(target.forward, Vector3.up) * Quaternion.Euler(3f, 0f, 0f);
                }
                else
                {
                    float eyeH = _isSeatedMode ? 1.22f : (_isCrouchingFp ? 1.08f : 1.62f);
                    position = target.position + Vector3.up * eyeH;
                    rotation = Quaternion.Euler(Mathf.Clamp(_pitch, -68f, 72f), _yaw, 0f);
                }
                if (_camera == null) _camera = GetComponent<Camera>();
                float aspFp = (_camera != null && _camera.aspect > 0.1f) ? _camera.aspect : (16f / 9f);
                float tabFp = aspFp < 1.70f ? Mathf.Clamp((1.70f - aspFp) * 20f, 0f, 10f) : 0f;
                fov = 68f + tabFp;
                return true;
            }

            Vector3 offset = _isDrivingMode ? drivingPivotOffset : (_isSeatedMode ? seatedPivotOffset : footPivotOffset);
            Vector3 pivot = target.position + offset;
            float dist = _sportCameraActive
                ? _sportCameraDistance
                : (_isDrivingMode ? drivingDistance : GetEffectiveFootMaxDistance());
            float yaw = (_sportCameraActive && _sportLockedYaw.HasValue) ? _sportLockedYaw.Value : _yaw;
            float pitch = _sportCameraActive
                ? _sportCameraPitch
                : Mathf.Clamp(_pitch, _isDrivingMode ? 4f : footMinPitch, _isDrivingMode ? 42f : footMaxPitch);

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 backDir = rot * Vector3.back;
            float safeDist = ComputeCollisionAdjustedDistance(pivot, backDir, dist);
            Vector3 boomOrigin = pivot;
            Vector3 lookPivot = pivot;
            if (_isDrivingMode && !_sportCameraActive)
            {
                float lift = ComputeDrivingRoofLiftTarget(pivot, safeDist, out _);
                if (lift > 0.001f)
                {
                    boomOrigin = pivot + Vector3.up * lift;
                    safeDist = ComputeCollisionAdjustedDistance(boomOrigin, backDir, dist);
                    lookPivot = pivot + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (lift * 1.25f);
                }
            }
            position = boomOrigin + backDir * safeDist;
            if (!_isDrivingMode)
            {
                float minCamY = target.position.y + 0.55f;
                if (position.y < minCamY) position.y = minCamY;
            }
            Vector3 lookDir = lookPivot - position;
            rotation = lookDir.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.Euler(pitch, yaw, 0f);

            if (_camera == null) _camera = GetComponent<Camera>();
            float aspect = (_camera != null && _camera.aspect > 0.1f) ? _camera.aspect : (16f / 9f);
            float tabletFovBoost = aspect < 1.70f ? Mathf.Clamp((1.70f - aspect) * 26f, 0f, 12f) : 0f;
            fov = baseFov + tabletFovBoost;
            return true;
        }

        private void Start()
        {
            _camera = GetComponent<Camera>();
            _currentDistance = footDistance;
            if (target != null)
            {
                _targetRb = target.GetComponent<Rigidbody>();
                _yaw = target.eulerAngles.y;
                _smoothedPivot = target.position + footPivotOffset;
            }
        }

        public void SetTarget(Transform newTarget, bool drivingMode, bool snapBehindTarget = false)
        {
            ShowBody(true);
            target = newTarget;
            _isDrivingMode = drivingMode;
            if (drivingMode)
            {
                _isSeatedMode = false;
                _sprintMotion01 = 0f;
                _footStrideSpeed = 0f;
                _underwaterActive = false;
                _fpDriveLookYawOffset = 0f;
                _fpDriveLookPitch = 3f;
            }
            else
            {
                _nitroBoostActive = false;
                _driveCornerG = 0f;
                _surfaceVibAmp = 0f;
                _driveRoofLift = 0f;
            }
            _targetRb = target != null ? target.GetComponent<Rigidbody>() : null;

            if (target != null && snapBehindTarget)
            {
                _yaw = (_sportCameraActive && _sportLockedYaw.HasValue) ? _sportLockedYaw.Value : target.eulerAngles.y;
                _pitch = _sportCameraActive ? _sportCameraPitch : (drivingMode ? drivingDefaultPitch : 14f);
                Vector3 offset = drivingMode ? drivingPivotOffset : (_isSeatedMode ? seatedPivotOffset : footPivotOffset);
                _smoothedPivot = target.position + offset;
                _currentDistance = _sportCameraActive
                    ? _sportCameraDistance
                    : (drivingMode ? drivingDistance : GetEffectiveFootMaxDistance());
                _smoothedCollisionDist = _currentDistance;
                _collisionDistInit = true;
                _driveRoofLift = 0f;
                _landingDipY = 0f;
                _landingDipVel = 0f;
            }
        }

        public void SetSeatedMode(bool seated)
        {
            _isSeatedMode = seated;
        }

        public void SetIndoorZone(Object zoneKey, bool inside, float maxDistance = 2.2f)
        {
            if (zoneKey == null) return;
            if (inside)
            {
                _indoorZones[zoneKey] = Mathf.Max(1.2f, maxDistance);
            }
            else
            {
                _indoorZones.Remove(zoneKey);
            }
        }

        private float GetEffectiveFootMaxDistance()
        {
            float dist = footDistance;
            if (_indoorZones.Count > 0)
            {
                foreach (KeyValuePair<Object, float> kvp in _indoorZones)
                {
                    if (kvp.Key != null && kvp.Value < dist)
                    {
                        dist = kvp.Value;
                    }
                }
            }
            return dist;
        }

        private void LateUpdate()
        {
            if (ExternalCameraControl || target == null)
            {
                return;
            }

            InputHub input = InputHub.Instance;
            if (input != null)
            {
                Vector2 look = input.LookDelta;
                if (look.sqrMagnitude > 0.00001f)
                {
                    float scale = _aimCameraActive ? _aimSensScale : (_isFirstPerson ? 0.85f : 1f);
                    if (_isFirstPerson && _isDrivingMode && !_aimCameraActive && !_sportCameraActive)
                    {
                        _fpDriveLookYawOffset = Mathf.Clamp(_fpDriveLookYawOffset + look.x * scale, -85f, 85f);
                        _fpDriveLookPitch = Mathf.Clamp(_fpDriveLookPitch - look.y * scale, -22f, 26f);
                    }
                    else
                    {
                        _yaw += look.x * scale;
                        _pitch -= look.y * scale;
                    }
                    _timeSinceManualLook = 0f;
                }
                else
                {
                    _timeSinceManualLook += Time.deltaTime;
                }
            }

            if (_aimCameraActive)
            {
                float yawDelta = Mathf.DeltaAngle(_aimYawCenter, _yaw);
                yawDelta = Mathf.Clamp(yawDelta, -_aimYawMaxHalfArc, _aimYawMaxHalfArc);
                _yaw = _aimYawCenter + yawDelta;
                _pitch = Mathf.Clamp(_pitch, _aimMinPitch, _aimMaxPitch);

                float dt = Time.deltaTime;
                Vector3 aimRight = Quaternion.Euler(0f, _yaw, 0f) * Vector3.right;
                Vector3 desiredAimPivot = target.position
                    + Vector3.up * _aimShoulderOffset.y
                    + aimRight * _aimShoulderOffset.x;
                if (_aimDistance <= 0.03f)
                {
                    // True 1:1 CS2 First-Person Eye Lock (player body hidden): zero horizontal lag on counter-strafe!
                    _smoothedPivot = new Vector3(
                        desiredAimPivot.x,
                        Mathf.Lerp(_smoothedPivot.y, desiredAimPivot.y, 1f - Mathf.Exp(-24f * dt)),
                        desiredAimPivot.z);
                    _currentDistance = _aimDistance;
                }
                else
                {
                    _smoothedPivot = Vector3.Lerp(_smoothedPivot, desiredAimPivot, 1f - Mathf.Exp(-18f * dt));
                    _currentDistance = Mathf.Lerp(_currentDistance, _aimDistance, 1f - Mathf.Exp(-14f * dt));
                }

                if (_camera == null) _camera = GetComponent<Camera>();
                if (_camera != null)
                {
                    float aspect = _camera.aspect > 0.1f ? _camera.aspect : (16f / 9f);
                    float tabletBoost = (_aimFov >= 28f && aspect < 1.70f)
                        ? Mathf.Clamp((1.70f - aspect) * 18f, 0f, 8f)
                        : 0f;
                    _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, _aimFov + tabletBoost, 1f - Mathf.Exp(-18f * dt));
                }

                Quaternion aimRot = Quaternion.Euler(_pitch + _aimSwayPitch, _yaw + _aimSwayYaw, 0f);
                Vector3 aimShake = Vector3.zero;
                if (_shakeTimer > 0f)
                {
                    _shakeTimer -= Time.unscaledDeltaTime;
                    if (_shakeTimer <= 0f)
                    {
                        _shakeTimer = 0f;
                        _shakeIntensity = 0f;
                    }
                    else
                    {
                        float amp = _shakeIntensity * Mathf.Clamp01(_shakeTimer / Mathf.Max(0.01f, _shakeDuration));
                        aimShake = new Vector3(
                            (Mathf.PerlinNoise(Time.unscaledTime * 54f, 1.3f) - 0.5f) * 2f * amp,
                            (Mathf.PerlinNoise(2.7f, Time.unscaledTime * 54f) - 0.5f) * 2f * amp,
                            0f);
                    }
                }

                Vector3 aimCamPos;
                if (_aimDistance <= 0.03f)
                {
                    // True 1:1 CS2 First-Person Eye pivot: rotate cleanly around neck with zero wall-peeking boom offset!
                    aimCamPos = _smoothedPivot + aimRot * (aimShake * 0.18f);
                }
                else if (_aimDistance <= 0.15f)
                {
                    // Full-screen Sniper Scope view (Shooting Range): sit cleanly ahead of unhidden player head!
                    aimCamPos = _smoothedPivot + (aimRot * Vector3.forward) * 0.52f + aimRot * (aimShake * 0.2f);
                }
                else
                {
                    Vector3 aimBack = aimRot * Vector3.back;
                    ShowBody(true);
                    float safeAimDist = ComputeCollisionAdjustedDistance(_smoothedPivot, aimBack, _currentDistance);
                    aimCamPos = _smoothedPivot + aimBack * safeAimDist + aimRot * aimShake;
                }

                transform.position = aimCamPos;
                transform.rotation = aimRot;
                return;
            }

            if (_sportCameraActive && _sportLockedYaw.HasValue)
            {
                _yaw = Mathf.LerpAngle(_yaw, _sportLockedYaw.Value, 1f - Mathf.Exp(-5.5f * Time.deltaTime));
                _pitch = Mathf.Lerp(_pitch, _sportCameraPitch, 1f - Mathf.Exp(-4.5f * Time.deltaTime));
            }
            else if (_sportCameraActive && _timeSinceManualLook > 1.8f)
            {
                _pitch = Mathf.Lerp(_pitch, _sportCameraPitch, 1f - Mathf.Exp(-3.0f * Time.deltaTime));
            }
            else if (_isDrivingMode && _timeSinceManualLook > drivingAutoAlignDelay)
            {
                float targetYaw = target.eulerAngles.y;
                _yaw = Mathf.LerpAngle(_yaw, targetYaw, 1f - Mathf.Exp(-drivingAutoAlignSpeed * Time.deltaTime));
                _pitch = Mathf.Lerp(_pitch, drivingDefaultPitch, 1f - Mathf.Exp(-2.2f * Time.deltaTime));
            }

            float dtNorm = Time.deltaTime;
            // Critically-damped vertical spring for tactile jump/vault landing dip
            if (Mathf.Abs(_landingDipY) > 0.0005f || Mathf.Abs(_landingDipVel) > 0.005f)
            {
                const float springK = 145f;
                const float springDamp = 19.5f;
                float springAccel = -springK * _landingDipY - springDamp * _landingDipVel;
                _landingDipVel += springAccel * dtNorm;
                _landingDipY = Mathf.Clamp(_landingDipY + _landingDipVel * dtNorm, -0.26f, 0.08f);
            }
            else
            {
                _landingDipY = 0f;
                _landingDipVel = 0f;
            }

            // Smooth sprint & nitro motion channels + decaying FOV impulse + organic stride / driving G-force feel
            _smoothedSprint01 = Mathf.Lerp(_smoothedSprint01, _isDrivingMode || _sportCameraActive ? 0f : _sprintMotion01, 1f - Mathf.Exp(-6.5f * dtNorm));
            _nitroBoostBlend = Mathf.Lerp(_nitroBoostBlend, _isDrivingMode && _nitroBoostActive ? 1f : 0f, 1f - Mathf.Exp(-8.5f * dtNorm));
            _fovImpulse = Mathf.Lerp(_fovImpulse, 0f, 1f - Mathf.Exp(-7.5f * dtNorm));
            if (Mathf.Abs(_fovImpulse) < 0.02f) _fovImpulse = 0f;

            // Grounded micro stride bob (never nauseating; automatically disabled indoors, seated, sport, aiming)
            Vector3 organicMicroOffset = Vector3.zero;
            if (!_isDrivingMode && !_isSeatedMode && !_sportCameraActive && !_underwaterActive && _footStrideSpeed > 0.35f)
            {
                float paceNorm = Mathf.InverseLerp(0.35f, 4.4f, _footStrideSpeed);
                float freq = Mathf.Lerp(1.85f, 2.95f, paceNorm);
                _stridePhase += dtNorm * freq * Mathf.PI * 2f;
                if (_stridePhase > Mathf.PI * 200f) _stridePhase -= Mathf.PI * 200f;
                float ampY = Mathf.Lerp(0.011f, 0.026f, paceNorm);
                float ampX = Mathf.Lerp(0.006f, 0.014f, paceNorm);
                organicMicroOffset = new Vector3(
                    Mathf.Cos(_stridePhase * 0.5f) * ampX,
                    Mathf.Sin(_stridePhase) * ampY,
                    0f);
            }
            else if (_underwaterActive)
            {
                float uwT = Time.time;
                organicMicroOffset = new Vector3(
                    Mathf.Sin(uwT * 1.15f) * 0.032f,
                    Mathf.Cos(uwT * 0.85f) * 0.028f,
                    0f);
            }

            // Smooth driving corner roll, turn look-ahead & subtle road surface vibration
            float targetRoll = _isDrivingMode ? Mathf.Clamp(-_driveCornerG * 1.45f, -1.75f, 1.75f) : (_underwaterActive ? Mathf.Sin(Time.time * 0.72f) * 1.1f : 0f);
            _smoothedDriveRollDeg = Mathf.Lerp(_smoothedDriveRollDeg, targetRoll, 1f - Mathf.Exp(-6.2f * dtNorm));
            float targetLookAhead = (_isDrivingMode && _timeSinceManualLook > 0.65f) ? Mathf.Clamp(_driveCornerG * 3.1f, -3.4f, 3.4f) : 0f;
            _smoothedCornerLookAheadYaw = Mathf.Lerp(_smoothedCornerLookAheadYaw, targetLookAhead, 1f - Mathf.Exp(-4.2f * dtNorm));
            if (_surfaceVibDecay > 0f)
            {
                _surfaceVibDecay -= dtNorm;
                if (_surfaceVibDecay <= 0f) _surfaceVibAmp = 0f;
            }
            else
            {
                _surfaceVibAmp = Mathf.MoveTowards(_surfaceVibAmp, 0f, dtNorm * 0.14f);
            }
            if (!_isDrivingMode)
            {
                _driveCornerG = Mathf.MoveTowards(_driveCornerG, 0f, dtNorm * 6f);
            }

            Vector3 desiredOffset = _isDrivingMode
                ? drivingPivotOffset
                : (_isSeatedMode ? seatedPivotOffset : footPivotOffset);
            bool diving = !_isDrivingMode && OurWorld.Diving.DiveSystem.Active;
            // Over the diver's shoulder in the frame of the view, so the body never hides the aim point.
            if (diving) desiredOffset = Vector3.up * OurWorld.Diving.DiveSystem.BodyCentre + Quaternion.Euler(_pitch, _yaw, 0f) * new Vector3(0.5f, 0.62f, 0f);
            Vector3 desiredPivot = target.position + desiredOffset + Vector3.up * _landingDipY;
            float horizK = 1f - Mathf.Exp(-pivotFollowSpeed * dtNorm);
            // Slightly gentler vertical follow on foot smooths out stair steps & sidewalk curbs cleanly
            float vertFollow = _isDrivingMode ? pivotFollowSpeed : 11.5f;
            float vertK = 1f - Mathf.Exp(-vertFollow * dtNorm);
            _smoothedPivot = new Vector3(
                Mathf.Lerp(_smoothedPivot.x, desiredPivot.x, horizK),
                Mathf.Lerp(_smoothedPivot.y, desiredPivot.y, vertK),
                Mathf.Lerp(_smoothedPivot.z, desiredPivot.z, horizK));

            // Automatic overhead ceiling detection: works inside ANY house, shop, porch or garage
            // even before an InteriorZone trigger fires so the camera can NEVER float above a roof!
            bool hasOverheadCeiling = false;
            float ceilingY = float.MaxValue;
            if (!_isDrivingMode && !diving &&
                Physics.Raycast(_smoothedPivot, Vector3.up, out RaycastHit ceilHit, 4.2f, collisionMask, QueryTriggerInteraction.Ignore))
            {
                if (ceilHit.transform != null && ceilHit.transform != target && !ceilHit.transform.IsChildOf(target))
                {
                    hasOverheadCeiling = true;
                    ceilingY = ceilHit.point.y;
                }
            }

            bool effectivelyIndoors = !_isDrivingMode && (IsIndoors || hasOverheadCeiling);

            float minPitch = _isDrivingMode ? 4f : (hasOverheadCeiling ? -10f : footMinPitch);
            float maxPitch = _isDrivingMode ? 42f : (hasOverheadCeiling ? 22f : footMaxPitch);
            if (diving) { minPitch = -68f; maxPitch = 72f; }
            _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);

            float speedFactor = 0f;
            if (_isDrivingMode && _targetRb != null)
            {
                float speedKmh = _targetRb.linearVelocity.magnitude * 3.6f;
                speedFactor = Mathf.InverseLerp(0f, fovMaxSpeedKmh, speedKmh);
            }

            // =================================================================
            // FIRST-PERSON CAMERA MODE (On-Foot Eye-Level + Driving Cockpit/Windshield)
            // =================================================================
            if (_isFirstPerson && !_sportCameraActive)
            {
                Vector3 fpShake = Vector3.zero;
                if (_shakeTimer > 0f)
                {
                    _shakeTimer -= Time.unscaledDeltaTime;
                    if (_shakeTimer <= 0f)
                    {
                        _shakeTimer = 0f;
                        _shakeIntensity = 0f;
                    }
                    else
                    {
                        float amp = _shakeIntensity * Mathf.Clamp01(_shakeTimer / Mathf.Max(0.01f, _shakeDuration));
                        fpShake = new Vector3(
                            (Mathf.PerlinNoise(Time.unscaledTime * 42f, 1.3f) - 0.5f) * 2f * amp * 0.55f,
                            (Mathf.PerlinNoise(2.7f, Time.unscaledTime * 42f) - 0.5f) * 2f * amp * 0.55f,
                            0f);
                    }
                }

                if (_camera == null) _camera = GetComponent<Camera>();
                if (_camera != null && !_nearClipSaved)
                {
                    _defaultNearClip = Mathf.Max(0.15f, _camera.nearClipPlane);
                    _nearClipSaved = true;
                }
                float aspectFp = (_camera != null && _camera.aspect > 0.1f) ? _camera.aspect : (16f / 9f);
                float tabletBoostFp = aspectFp < 1.70f ? Mathf.Clamp((1.70f - aspectFp) * 20f, 0f, 10f) : 0f;

                if (_isDrivingMode)
                {
                    // Gently auto-center driver's head straight ahead after 1.15s of no manual look
                    if (_timeSinceManualLook > 1.15f)
                    {
                        _fpDriveLookYawOffset = Mathf.Lerp(_fpDriveLookYawOffset, 0f, 1f - Mathf.Exp(-5.5f * dtNorm));
                        _fpDriveLookPitch = Mathf.Lerp(_fpDriveLookPitch, 2.5f, 1f - Mathf.Exp(-4.5f * dtNorm));
                    }

                    if (_cachedSedanTarget != target)
                    {
                        _cachedSedanTarget = target;
                        _cachedSedan = target != null ? target.GetComponent<SedanVehicleController>() : null;
                    }

                    // True 3D Cockpit Driver Eye Position (behind rotating leather steering wheel & glowing gauges!)
                    Vector3 driveEye = _cachedSedan != null
                        ? _cachedSedan.GetFirstPersonCockpitEyeWorldPos()
                        : (target.position + target.right * -0.36f + target.up * 1.21f - target.forward * 0.05f);

                    if (_surfaceVibAmp > 0.001f)
                    {
                        fpShake += new Vector3(
                            (Mathf.PerlinNoise(Time.time * 38f, 9.2f) - 0.5f) * 2f * _surfaceVibAmp * 0.45f,
                            (Mathf.PerlinNoise(5.4f, Time.time * 44f) - 0.5f) * 2f * _surfaceVibAmp * 0.7f,
                            0f);
                    }

                    Quaternion baseCarRot = Quaternion.LookRotation(target.forward, Vector3.up);
                    Quaternion fpDriveRot = baseCarRot * Quaternion.Euler(_fpDriveLookPitch, _fpDriveLookYawOffset + _smoothedCornerLookAheadYaw * 0.35f, _smoothedDriveRollDeg * 0.75f);
                    _yaw = fpDriveRot.eulerAngles.y;

                    if (_camera != null)
                    {
                        _camera.nearClipPlane = 0.075f;
                        float fpDriveFov = Mathf.Lerp(68f, 79f, speedFactor) + _nitroBoostBlend * 7.5f + tabletBoostFp + _fovImpulse;
                        _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, Mathf.Clamp(fpDriveFov, 60f, 92f), 1f - Mathf.Exp(-fovSmoothSpeed * dtNorm));
                    }

                    transform.SetPositionAndRotation(driveEye + fpDriveRot * fpShake, fpDriveRot);
                    return;
                }

                // Restore standard near clip outside First-Person Cockpit Driving
                if (_camera != null && _nearClipSaved && Mathf.Abs(_camera.nearClipPlane - _defaultNearClip) > 0.01f)
                {
                    _camera.nearClipPlane = _defaultNearClip;
                }

                // On-Foot / Seated / Crouch / Swimming Eye-Level First Person
                float targetEyeH = _isSeatedMode ? 1.22f : (_underwaterActive ? 1.44f : (_isCrouchingFp ? 1.08f : 1.62f));
                _fpEyeHeightCurrent = Mathf.Lerp(_fpEyeHeightCurrent, targetEyeH, 1f - Mathf.Exp(-12f * dtNorm));
                _pitch = Mathf.Clamp(_pitch, _isSeatedMode ? -42f : -68f, _isSeatedMode ? 50f : 72f);

                Quaternion fpRot = Quaternion.Euler(_pitch, _yaw, _underwaterActive ? _smoothedDriveRollDeg : 0f);
                Vector3 headBob = organicMicroOffset * 1.15f;
                Vector3 eyePos = target.position + Vector3.up * (_fpEyeHeightCurrent + _landingDipY) + fpRot * (headBob + fpShake);

                if (diving)
                {
                    eyePos = target.position + Vector3.up * OurWorld.Diving.DiveSystem.BodyCentre + fpRot * (new Vector3(0f, 0.12f, 0.7f) + headBob + fpShake);
                    eyePos.y = Mathf.Min(eyePos.y, OurWorld.Diving.DiveSystem.Instance.CameraCeiling);
                }
                // Clamp cleanly below ceiling so player never peeks through a low roof
                if (hasOverheadCeiling && eyePos.y > ceilingY - 0.16f)
                {
                    eyePos.y = ceilingY - 0.16f;
                }

                if (_camera != null)
                {
                    float fpFootFov = 68f + _smoothedSprint01 * 5.0f + tabletBoostFp + _fovImpulse;
                    _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, Mathf.Clamp(fpFootFov, 58f, 88f), 1f - Mathf.Exp(-fovSmoothSpeed * dtNorm));
                }

                transform.SetPositionAndRotation(eyePos, fpRot);
                return;
            }

            // =================================================================
            // THIRD-PERSON CAMERA MODE (Single Clean Standard View)
            // =================================================================
            float footSprintPull = effectivelyIndoors ? 0f : _smoothedSprint01 * 0.34f;
            float desiredDistance = _sportCameraActive
                ? _sportCameraDistance
                : (_isDrivingMode
                    ? (drivingDistance + speedFactor * drivingSpeedExtraDistance + _nitroBoostBlend * 0.62f)
                    : (hasOverheadCeiling
                        ? Mathf.Min(GetEffectiveFootMaxDistance(), 1.90f)
                        : (GetEffectiveFootMaxDistance() + footSprintPull)));
            float distSpeed = effectivelyIndoors ? distanceBlendSpeed * 2.2f : distanceBlendSpeed;
            _currentDistance = Mathf.Lerp(_currentDistance, desiredDistance, 1f - Mathf.Exp(-distSpeed * dtNorm));

            if (_camera == null) _camera = GetComponent<Camera>();
            if (_camera != null)
            {
                if (_nearClipSaved && Mathf.Abs(_camera.nearClipPlane - _defaultNearClip) > 0.01f)
                {
                    _camera.nearClipPlane = _defaultNearClip;
                }
                float sprintFovKick = effectivelyIndoors ? 0f : _smoothedSprint01 * 4.2f;
                float nitroFovKick = _nitroBoostBlend * 6.5f;
                float baseTargetFov = _sportCameraActive
                    ? _sportCameraFov
                    : (_isDrivingMode
                        ? Mathf.Lerp(baseFov, drivingMaxFov, speedFactor) + nitroFovKick
                        : (effectivelyIndoors ? 66f : baseFov + sprintFovKick));
                // Preserve wide horizontal view on 4:3 iPads, 16:10 Android tablets & foldables
                float aspect = _camera.aspect > 0.1f ? _camera.aspect : (16f / 9f);
                float tabletFovBoost = aspect < 1.70f ? Mathf.Clamp((1.70f - aspect) * 26f, 0f, 12f) : 0f;
                float desiredFov = Mathf.Clamp(baseTargetFov + tabletFovBoost + _fovImpulse, 44f, 88f);
                _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, desiredFov, 1f - Mathf.Exp(-fovSmoothSpeed * dtNorm));
            }

            Quaternion rotation = Quaternion.Euler(_pitch, _yaw + _smoothedCornerLookAheadYaw, 0f);
            Vector3 backDir = rotation * Vector3.back;

            // Smooth wall-collision distance: instant pull-in (never clips into walls), silky ease-out (zero lamppost/corner jitter!)
            Vector3 boomOrigin = _smoothedPivot;
            Vector3 safeOrigin = desiredPivot;
            Vector3 lookPivot = _smoothedPivot;
            float rawCollisionDist = ComputeCollisionAdjustedDistance(_smoothedPivot, backDir, _currentDistance);

            // Driving-only tight-rear wall protection: when there is no room behind the vehicle,
            // smoothly elevate the camera above the vehicle roof so it stays outside both the wall and the car body.
            if (_isDrivingMode && !_sportCameraActive)
            {
                float rawBaseDist = rawCollisionDist;
                float desiredLift = ComputeDrivingRoofLiftTarget(_smoothedPivot, rawBaseDist, out float maxSafeUp);
                float liftSpeed = desiredLift > _driveRoofLift ? 12f : 5.5f;
                _driveRoofLift = Mathf.Lerp(_driveRoofLift, desiredLift, 1f - Mathf.Exp(-liftSpeed * dtNorm));
                if (rawBaseDist < _driveBodyHalfLength + 0.15f)
                {
                    float minImmediateRoofClear = Mathf.Max(0f, (target.position.y + _driveRoofHeight + 0.25f) - _smoothedPivot.y);
                    float cappedMinLift = Mathf.Min(minImmediateRoofClear, maxSafeUp);
                    if (_driveRoofLift < cappedMinLift) _driveRoofLift = cappedMinLift;
                }
                if (_driveRoofLift > maxSafeUp) _driveRoofLift = maxSafeUp;
                if (_driveRoofLift < 0.002f && desiredLift <= 0f) _driveRoofLift = 0f;

                if (_driveRoofLift > 0.001f)
                {
                    boomOrigin = _smoothedPivot + Vector3.up * _driveRoofLift;
                    safeOrigin = desiredPivot + Vector3.up * _driveRoofLift;
                    rawCollisionDist = ComputeCollisionAdjustedDistance(boomOrigin, backDir, _currentDistance);
                    Vector3 flatLookFwd = Quaternion.Euler(0f, _yaw + _smoothedCornerLookAheadYaw, 0f) * Vector3.forward;
                    lookPivot = _smoothedPivot + flatLookFwd * (_driveRoofLift * 1.25f);
                }
            }
            else
            {
                _driveRoofLift = 0f;
            }

            if (!_collisionDistInit)
            {
                _smoothedCollisionDist = rawCollisionDist;
                _collisionDistInit = true;
            }
            else if (rawCollisionDist < _smoothedCollisionDist)
            {
                _smoothedCollisionDist = rawCollisionDist;
            }
            else
            {
                _smoothedCollisionDist = Mathf.Lerp(_smoothedCollisionDist, rawCollisionDist, 1f - Mathf.Exp(-6.8f * dtNorm));
            }
            float finalDistance = Mathf.Min(_smoothedCollisionDist, _currentDistance);

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                if (_shakeTimer <= 0f)
                {
                    _shakeTimer = 0f;
                    _shakeIntensity = 0f;
                }
                else
                {
                    float amp = _shakeIntensity * Mathf.Clamp01(_shakeTimer / Mathf.Max(0.01f, _shakeDuration));
                    shakeOffset = new Vector3(
                        (Mathf.PerlinNoise(Time.unscaledTime * 42f, 1.3f) - 0.5f) * 2f * amp,
                        (Mathf.PerlinNoise(2.7f, Time.unscaledTime * 42f) - 0.5f) * 2f * amp,
                        0f);
                }
            }
            if (_nitroBoostBlend > 0.05f)
            {
                float nitroAmp = 0.032f * _nitroBoostBlend;
                shakeOffset += new Vector3(
                    (Mathf.PerlinNoise(Time.unscaledTime * 55f, 4.1f) - 0.5f) * 2f * nitroAmp,
                    (Mathf.PerlinNoise(7.3f, Time.unscaledTime * 55f) - 0.5f) * 2f * nitroAmp,
                    0f);
            }
            if (_surfaceVibAmp > 0.001f && _isDrivingMode)
            {
                shakeOffset += new Vector3(
                    (Mathf.PerlinNoise(Time.time * 38f, 9.2f) - 0.5f) * 2f * _surfaceVibAmp * 0.6f,
                    (Mathf.PerlinNoise(5.4f, Time.time * 44f) - 0.5f) * 2f * _surfaceVibAmp,
                    0f);
            }
            if (!effectivelyIndoors)
            {
                shakeOffset += organicMicroOffset;
            }

            Vector3 worldShake = rotation * shakeOffset;
            Vector3 finalPos = boomOrigin + backDir * finalDistance + worldShake;

            // Hard safety clamp below overhead ceiling & above floor so camera NEVER clips through roof slabs!
            if (hasOverheadCeiling)
            {
                float maxCamY = ceilingY - 0.36f;
                if (finalPos.y > maxCamY)
                {
                    finalPos.y = maxCamY;
                }
            }
            if (!_isDrivingMode)
            {
                float minCamY = target.position.y + (diving ? -6f : 0.55f);
                if (diving) finalPos.y = Mathf.Min(finalPos.y, OurWorld.Diving.DiveSystem.Instance.CameraCeiling);
                if (finalPos.y < minCamY)
                {
                    finalPos.y = minCamY;
                }
            }

            // Multi-hit linecast from un-lagged pivot + solid-interior overlap guard:
            // prevents the camera from ever sitting inside solid building geometry in tight alleys or corners.
            finalPos = ResolveFinalCameraPos(safeOrigin, boomOrigin, finalPos);

            transform.position = finalPos;
            ShowBody(_isDrivingMode || (finalPos - _smoothedPivot).sqrMagnitude > (_bodyHidden ? 0.8f * 0.8f : 0.65f * 0.65f));
            transform.LookAt(lookPivot + worldShake * 0.45f);
            if (Mathf.Abs(_smoothedDriveRollDeg) > 0.01f)
            {
                transform.Rotate(0f, 0f, _smoothedDriveRollDeg, Space.Self);
            }
        }

        private bool _bodyHidden;
        private readonly List<Renderer> _hiddenParts = new List<Renderer>();

        /// <summary>With the back to a wall the camera ends up inside the head: the body is not drawn then.</summary>
        private void ShowBody(bool show)
        {
            if (show != _bodyHidden) return;
            _bodyHidden = !show;
            if (show)
            {
                foreach (Renderer r in _hiddenParts) if (r != null) r.forceRenderingOff = false;
                _hiddenParts.Clear();
                return;
            }
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; _hiddenParts.Add(r); }
        }

        private void OnDisable() => ShowBody(true);

        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeIntensity;

        public void AddShake(float intensity, float duration = 0.18f)
        {
            float activeAmp = _shakeTimer > 0f
                ? _shakeIntensity * Mathf.Clamp01(_shakeTimer / Mathf.Max(0.01f, _shakeDuration))
                : 0f;
            float clampedDur = Mathf.Max(0.05f, duration);
            _shakeIntensity = Mathf.Max(activeAmp, intensity);
            _shakeTimer = Mathf.Max(_shakeTimer, clampedDur);
            _shakeDuration = Mathf.Max(_shakeTimer, clampedDur);
        }

        private void EnsureDrivingVehicleBounds()
        {
            if (_cachedDriveBoundsTarget == target) return;
            _cachedDriveBoundsTarget = target;
            _driveRoofHeight = 1.65f;
            _driveBodyHalfLength = 2.25f;
            if (target == null) return;

            VehicleRig rig = target.GetComponentInChildren<VehicleRig>(true);
            if (rig != null)
            {
                Chassis ch = Chassis.Of(rig.Style);
                _driveRoofHeight = ch.height + 0.14f;
                _driveBodyHalfLength = Mathf.Max(1.6f, ch.length * 0.5f);
                return;
            }

            Collider[] cols = target.GetComponentsInChildren<Collider>(false);
            float maxTopLocal = 0f;
            float maxHoriz = 0f;
            bool found = false;
            Vector3 origin = target.position;
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null || c.isTrigger) continue;
                Bounds b = c.bounds;
                float top = b.max.y - origin.y;
                if (top > maxTopLocal) maxTopLocal = top;
                float ext = Mathf.Max(
                    Mathf.Abs(b.max.x - origin.x), Mathf.Abs(b.min.x - origin.x),
                    Mathf.Abs(b.max.z - origin.z), Mathf.Abs(b.min.z - origin.z));
                if (ext > maxHoriz) maxHoriz = ext;
                found = true;
            }
            if (found)
            {
                _driveRoofHeight = Mathf.Clamp(maxTopLocal + 0.12f, 1.25f, 3.4f);
                _driveBodyHalfLength = Mathf.Clamp(maxHoriz, 1.1f, 3.8f);
            }
        }

        private float ComputeDrivingRoofLiftTarget(Vector3 pivot, float rawBaseDist, out float maxSafeUp)
        {
            EnsureDrivingVehicleBounds();

            float clearDist = _driveBodyHalfLength + 1.05f;
            float fullLiftDist = Mathf.Max(0.8f, _driveBodyHalfLength * 0.85f);
            float squeeze01 = Mathf.Clamp01((clearDist - rawBaseDist) / Mathf.Max(0.4f, clearDist - fullLiftDist));

            float roofClearY = target.position.y + _driveRoofHeight + 0.85f;
            float minLiftAbovePivot = Mathf.Max(0.65f, roofClearY - pivot.y);
            float maxDesiredLift = minLiftAbovePivot + 1.15f;

            if (squeeze01 <= 0.0001f && _driveRoofLift <= 0.001f)
            {
                maxSafeUp = maxDesiredLift;
                return 0f;
            }

            maxSafeUp = ComputeCollisionAdjustedDistance(pivot, Vector3.up, maxDesiredLift);
            if (maxSafeUp <= 0.06f) maxSafeUp = 0f;

            if (squeeze01 <= 0.0001f)
            {
                return 0f;
            }

            return Mathf.Min(maxDesiredLift * squeeze01, maxSafeUp);
        }

        private bool IsCameraBlockingCollider(Collider col)
        {
            if (col == null || col.isTrigger) return false;
            Transform tr = col.transform;
            if (tr == null || tr == target || tr.IsChildOf(target)) return false;
            if (OurWorld.Player.PlayerModeController.IsPerson(col)) return false;
            return true;
        }

        private bool IsPointInsideSolidGeometry(Vector3 point, Vector3 anchor)
        {
            int n = Physics.OverlapSphereNonAlloc(point, 0.14f, _camOverlapCols, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = _camOverlapCols[i];
                if (!IsCameraBlockingCollider(c)) continue;
                if (c.bounds.size.magnitude < 0.35f) continue;
                if (!(c is MeshCollider mc) || mc.convex)
                {
                    Vector3 closest = c.ClosestPoint(point);
                    if ((closest - point).sqrMagnitude < 0.14f * 0.14f) return true;
                }
                else
                {
                    Vector3 seg = point - anchor;
                    float segLen = seg.magnitude;
                    if (segLen > 0.001f)
                    {
                        Vector3 dir = seg / segLen;
                        if (mc.Raycast(new Ray(anchor, dir), out _, segLen) ||
                            mc.Raycast(new Ray(point, -dir), out _, segLen))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private Vector3 ResolveFinalCameraPos(Vector3 safePivot, Vector3 smoothedPivot, Vector3 candidatePos)
        {
            Vector3 anchor = IsPointInsideSolidGeometry(smoothedPivot, safePivot) ? safePivot : smoothedPivot;
            Vector3 toCam = candidatePos - anchor;
            float dist = toCam.magnitude;
            if (dist > 0.001f)
            {
                Vector3 dir = toCam / dist;
                int hitCount = Physics.RaycastNonAlloc(anchor, dir, _sphereHits, dist, collisionMask, QueryTriggerInteraction.Ignore);
                float bestDist = dist;
                for (int i = 0; i < hitCount; i++)
                {
                    if (!IsCameraBlockingCollider(_sphereHits[i].collider)) continue;
                    if (_sphereHits[i].distance < bestDist) bestDist = _sphereHits[i].distance;
                }
                if (bestDist < dist)
                {
                    float safeDist = Mathf.Max(0.02f, bestDist - 0.16f);
                    candidatePos = anchor + dir * safeDist;
                    _smoothedCollisionDist = Mathf.Min(_smoothedCollisionDist, safeDist);
                }
            }

            if (IsPointInsideSolidGeometry(candidatePos, anchor))
            {
                // Step back monotonically toward the safe player pivot so corners or micro-shake never leave the camera inside a building.
                Vector3 pullOrigin = IsPointInsideSolidGeometry(anchor, safePivot) ? safePivot : anchor;
                Vector3 seg = candidatePos - pullOrigin;
                float segLen = seg.magnitude;
                bool resolved = false;
                if (segLen > 0.02f)
                {
                    for (int step = 3; step >= 1; step--)
                    {
                        float t = step * 0.25f;
                        Vector3 probe = pullOrigin + seg * t;
                        if (!IsPointInsideSolidGeometry(probe, pullOrigin))
                        {
                            candidatePos = probe;
                            _smoothedCollisionDist = Mathf.Min(_smoothedCollisionDist, segLen * t);
                            resolved = true;
                            break;
                        }
                    }
                }
                if (!resolved)
                {
                    candidatePos = pullOrigin;
                    _smoothedCollisionDist = Mathf.Min(_smoothedCollisionDist, 0.05f);
                }
            }

            return candidatePos;
        }

        private float ComputeCollisionAdjustedDistance(Vector3 origin, Vector3 direction, float maxDist)
        {
            int hitCount = Physics.SphereCastNonAlloc(
                origin,
                collisionRadius,
                direction,
                _sphereHits,
                maxDist,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            float closest = maxDist;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _sphereHits[i].collider;
                if (!IsCameraBlockingCollider(col))
                {
                    continue;
                }

                float d = _sphereHits[i].distance;
                if (d <= 0.0001f)
                {
                    // Sphere started touching a nearby wall: measure true ray distance along backDir so side walls
                    // do not falsely collapse the boom, while a wall directly behind pulls in cleanly.
                    if (col.Raycast(new Ray(origin, direction), out RaycastHit rayHit, maxDist))
                    {
                        d = rayHit.distance;
                    }
                    else
                    {
                        // Check slightly inward against the wall normal if origin itself is inside/flush with the collider
                        Vector3 cp = (!(col is MeshCollider mc) || mc.convex) ? col.ClosestPoint(origin) : origin;
                        if ((cp - origin).sqrMagnitude < 0.0004f) d = 0f;
                        else continue;
                    }
                }

                if (d < closest)
                {
                    closest = d;
                }
            }

            if (closest < maxDist)
            {
                // Never clamp outward past a wall: ShowBody hides the player mesh when pulled close against a wall.
                return Mathf.Max(0.05f, closest - 0.14f);
            }

            return maxDist;
        }
    }
}
