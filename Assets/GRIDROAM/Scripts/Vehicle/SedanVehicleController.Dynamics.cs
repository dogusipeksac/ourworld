using System;
using OurWorld.Automotive;
using UnityEngine;

namespace OurWorld.Vehicle
{
    /// <summary>Tuning, wear and driver-assist inputs. Without a profile (town cars, police, valet cars) nothing here changes the drive.</summary>
    public partial class SedanVehicleController
    {
        /// <summary>Visual wheels in the order front left, front right, rear left, rear right.</summary>
        public System.Collections.Generic.IEnumerable<Transform> WheelVisuals { get { foreach (AxleInfo a in axleInfos) { yield return a.leftWheelVisual; yield return a.rightWheelVisual; } } }

        /// <summary>Turns with the front wheels; cabin parts hang from it.</summary>
        public Transform SteeringColumn => steeringWheelTransform != null ? steeringWheelTransform : BodyVisualRoot != null ? BodyVisualRoot.Find("SteeringWheel") : null;

        /// <summary>Parts and settings of the player's car; null on every other car.</summary>
        public DynamicsProfile Dynamics { get; private set; }
        /// <summary>Losses from wear and faults, refreshed by AutomotiveRuntime.</summary>
        public ConditionEffects Condition { get; set; } = ConditionEffects.Healthy;
        /// <summary>Heat limits, 1 = none.</summary>
        public float LiveTorque { get; set; } = 1f;
        public float LiveBrake { get; set; } = 1f;
        public float LiveLights { get; set; } = 1f;
        public int ShiftCount { get; private set; }

        /// <summary>metres, seconds, mean throttle, mean brake: raised about twice a second while the owner drives.</summary>
        public event Action<float, float, float, float> OnDriveSample;

        private float serviceBrakeLast;
        private bool _externalActive, _stockCached;
        private float _exSteer, _exThrottle, _exBrake;
        private bool _exHandbrake;
        private float _stockMass, _stockRedline, _stockUpshift;
        private Vector3 _stockCom;
        private JointSpring[] _stockSprings;

        public float SteerAngle => _currentSteerAngle;
        public float Wheelbase => wheelbase;
        public float UpshiftNow => upshiftRpm;
        public float MaxSteerAngle => maxSteeringAngleLowSpeed;
        public bool ExternallyDriven => _externalActive;
        public float MaxTorqueNow => EvaluateEngineTorque(EngineRpm) * DynTorque(EngineRpm, SpeedKmh);

        /// <summary>Lets the parking assistant drive. Brake is a brake here: it never turns into reverse.</summary>
        public void SetExternalControl(float steerDegrees, float throttle, float brake, bool handbrake = false)
        {
            _externalActive = true;
            _isParkedSleeping = false;
            _exSteer = Mathf.Clamp(steerDegrees / maxSteeringAngleLowSpeed, -1f, 1f);
            _exThrottle = Mathf.Clamp(throttle, -1f, 1f); _exBrake = Mathf.Clamp01(brake); _exHandbrake = handbrake;
            if (_rb != null && _rb.IsSleeping()) _rb.WakeUp();
        }

        /// <summary>Farm machines: engine cuts at this speed; 0 = no limit.</summary>
        public float SpeedCapKmh { get; set; }
        /// <summary>Extra pull for heavy, slow vehicles.</summary>
        public float GruntFactor { get; set; } = 1f;
        private void ApplySpeedCap(ref float throttle, ref float brake)
        {
            if (SpeedCapKmh <= 0f) return; float v = ForwardSpeedMs * 3.6f, room = Mathf.Clamp01((SpeedCapKmh - Mathf.Abs(v)) / 3f);
            if (v > -.5f) throttle *= room; else brake *= Mathf.Clamp01((SpeedCapKmh * .4f + v) / 3f);
        }

        public void ClearExternalControl() => _externalActive = false;

        private void ApplyExternalControl(ref float steer, ref float throttle, ref float brake, ref bool handbrake)
        {
            if (!_externalActive) return;
            steer = _exSteer; throttle = brake = 0f;
            handbrake = _exHandbrake || (_exBrake > .5f && Mathf.Abs(ForwardSpeedMs) < .6f);
            if (_exBrake > .01f) { if (ForwardSpeedMs > .6f) brake = _exBrake; else if (ForwardSpeedMs < -.6f) throttle = _exBrake; }
            else if (_exThrottle > 0f) throttle = _exThrottle;
            else brake = -_exThrottle;
        }

        private float DynShift => Dynamics != null ? Dynamics.ShiftTime * Condition.ShiftTime : 1f;
        private float DynEfficiency => Dynamics != null ? Dynamics.Efficiency * Condition.Efficiency : 1f;
        private float DynBrake => Dynamics != null ? Dynamics.Brake / _tuningBrakeMult * Condition.Brake * LiveBrake : 1f;
        private float DynSteerRate => Dynamics != null ? Dynamics.SteerRate : 1f;
        private float DynTorque(float rpm, float speedKmh) => Dynamics == null ? GruntFactor : Dynamics.Curve(rpm) * Condition.Torque * LiveTorque * (speedKmh < 25f ? Dynamics.Launch : 1f);
        private float GearRatio(int index) => Dynamics == null ? gearRatios[index] : 1f + (gearRatios[index] - 1f) * Dynamics.GearSpread;

        private float DynSteerPull(float forwardMs, float brake)
        {
            if (Dynamics == null) return 0f;
            float rolling = Mathf.Clamp01(Mathf.Abs(forwardMs) / 12f);
            return Condition.SteerPull * rolling * .8f + (brake > .1f ? Condition.BrakeShake * rolling * Mathf.Sin(Time.fixedTime * 42f) * brake * .9f : 0f);
        }

        private void ApplyWheelGrip(AxleInfo axle, bool front, float surface)
        {
            float grip = (front ? Dynamics.FrontGrip * Condition.FrontGrip : Dynamics.RearGrip) * surface;
            SetStiffness(axle.leftWheel, front, grip);
            SetStiffness(axle.rightWheel, front, grip);
        }

        private void SetStiffness(WheelCollider w, bool front, float grip)
        {
            WheelFrictionCurve f = w.forwardFriction;
            float want = 1.6f * grip * Dynamics.Traction;
            if (Mathf.Abs(f.stiffness - want) > .004f) { f.stiffness = want; w.forwardFriction = f; }
            if (!front) return;
            WheelFrictionCurve s = w.sidewaysFriction;
            want = 1.8f * grip;
            if (Mathf.Abs(s.stiffness - want) > .004f) { s.stiffness = want; w.sidewaysFriction = s; }
        }

        private void ApplyAero(float speed)
        {
            Vector3 down = -transform.up * (downforceFactor * speed);
            _rb.AddForceAtPosition(down * Dynamics.DownF, transform.TransformPoint(new Vector3(0f, centerOfMassOffset.y, wheelbase * .5f)), ForceMode.Force);
            _rb.AddForceAtPosition(down * Dynamics.DownR, transform.TransformPoint(new Vector3(0f, centerOfMassOffset.y, -wheelbase * .5f)), ForceMode.Force);
        }

        /// <summary>Fits a tuning profile. Mass, springs, gearing and driven wheels change on the real rigid body and wheel colliders.</summary>
        public void ApplyDynamics(DynamicsProfile p)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (p == null || _rb == null || axleInfos == null) return;
            if (!_stockCached)
            {
                _stockCached = true;
                _stockMass = _rb.mass; _stockCom = _rb.centerOfMass; _stockRedline = redlineRpm; _stockUpshift = upshiftRpm;
                _stockSprings = new JointSpring[axleInfos.Count];
                for (int i = 0; i < axleInfos.Count; i++) _stockSprings[i] = axleInfos[i].leftWheel.suspensionSpring;
            }
            Dynamics = p;
            _rb.mass = _stockMass / VehiclePerformanceCalculator.BaseMass * p.MassKg;
            _rb.centerOfMass = _stockCom + Vector3.up * (p.RideHeight * .004f);
            redlineRpm = _stockRedline + p.RedlineAdd; upshiftRpm = _stockUpshift + p.RedlineAdd * .9f;
            _tuningTurboMult = p.Torque; _nitroStage = p.NitroStage; _dealershipTorqueMult = p.SpecTorque;
            ApplySprings();
            foreach (AxleInfo a in axleInfos) a.motor = a.steering ? p.FrontTorque > 0f : p.FrontTorque < 1f;
        }

        /// <summary>Springs and dampers with wear; the runtime calls it when the condition changes.</summary>
        public void ApplySprings()
        {
            if (Dynamics == null || !_stockCached) return;
            for (int i = 0; i < axleInfos.Count; i++)
            {
                JointSpring s = _stockSprings[i];
                s.spring *= axleInfos[i].steering ? Dynamics.SpringF : Dynamics.SpringR;
                s.damper *= Dynamics.Damper * Condition.Damper;
                s.targetPosition = Mathf.Clamp(s.targetPosition - Dynamics.RideHeight * .02f, .2f, .8f);
                axleInfos[i].leftWheel.suspensionSpring = s;
                axleInfos[i].rightWheel.suspensionSpring = s;
            }
        }

        /// <summary>Overall dirt from the surface mask; also dulls the paint.</summary>
        public void SetDirtiness(float value)
        {
            _dirtiness01 = Mathf.Clamp01(value);
            if (Mathf.Abs(_dirtiness01 - _appliedDirtiness) < .05f) return;
            _appliedDirtiness = _dirtiness01;
            if (VehicleGarage.Active == null || !VehicleGarage.Active.look.customPaint) ApplyPaintDirtinessVisual();
        }
    }
}
