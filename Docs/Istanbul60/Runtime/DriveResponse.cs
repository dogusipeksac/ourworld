using UnityEngine;
using OurWorld.World;
using OurWorld.Vehicle;

namespace OurWorld.Istanbul
{
    // One instance per SedanVehicleController. No independent physics loop.
    public sealed class DriveResponse
    {
        public float Boost { get; private set; }
        float turbo, nextMarkL, nextMarkR, nextFlame;
        bool sport;

        public void Configure(int turboStage, bool sportExhaust)
        {
            turbo = Mathf.Clamp(turboStage, 0, 3) * 0.11f;
            sport = sportExhaust;
            Reset();
        }

        public void Reset()
        {
            Boost = nextMarkL = nextMarkR = nextFlame = 0f;
        }

        // Subtract only the unspooled part from the existing full-load multiplier.
        public float TorqueFactor(float full, float rpm, float throttle, bool canDrive, float dt)
        {
            float target = turbo > 0f ? StreetRules.BoostTarget(rpm, throttle, canDrive) : 0f;
            float tau = target > Boost ? 0.32f : 0.12f;
            Boost += (target - Boost) * (1f - Mathf.Exp(-dt / tau));
            return full - turbo * (1f - Boost);
        }

        public void Upshift(ParticleSystem flame, float rpm, float throttle)
        {
            if (!sport || !flame || rpm < 4200f || throttle < 0.65f || Time.time < nextFlame) return;
            nextFlame = Time.time + 0.45f;
            flame.Emit(3);
        }

        // Reuse the rear WheelHit from ComputeAbsBrakeTorque. One rear axle.
        public void Trace(bool left, in WheelHit hit, Rigidbody body, VehicleRoadSurface road,
                          bool submerged, float wet, ParticleSystem smoke)
        {
            ref float next = ref (left ? ref nextMarkL : ref nextMarkR);
            if (submerged || Time.fixedTime < next || hit.normal.y < 0.96f) return;
            Vector3 v = body.GetPointVelocity(hit.point);
            if (v.sqrMagnitude < 16f) return;
            float side = Vector3.Dot(v, hit.sidewaysDir);
            float longitudinal = Vector3.Dot(v, hit.forwardDir);
            float angle = StreetRules.SlipDegrees(side, longitudinal);
            float drift = Mathf.InverseLerp(7f, 24f, angle) * Mathf.InverseLerp(0.20f, 0.45f, Mathf.Abs(hit.sidewaysSlip));
            float lockup = Mathf.InverseLerp(0.38f, 0.85f, Mathf.Abs(hit.forwardSlip));
            float strength = Mathf.Max(drift, lockup);
            if (strength < 0.08f) return;
            next = Time.fixedTime + 0.065f;
            bool dirt = road == VehicleRoadSurface.Sand || road == VehicleRoadSurface.OffroadGrass;
            Color tint = dirt ? new Color(0.28f, 0.20f, 0.12f) : new Color(0.055f, 0.05f, 0.045f);
            tint.a = Mathf.Lerp(0.10f, 0.50f, strength) * (1f - 0.60f * Mathf.Clamp01(wet));
            WorldRealismAtmosphere.SpawnSkidMark(hit.point, v, 0.22f,
                Mathf.Clamp(v.magnitude * 0.085f, 0.38f, 1.6f), tint, dirt ? 4f : 7f);
            if (smoke && !dirt && wet < 0.35f && strength > 0.32f)
            {
                var particle = new ParticleSystem.EmitParams { position = hit.point + hit.normal * 0.04f };
                smoke.Emit(particle, strength > 0.7f ? 2 : 1);
            }
        }
    }
}
