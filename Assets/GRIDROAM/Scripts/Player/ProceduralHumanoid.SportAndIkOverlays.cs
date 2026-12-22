using System;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Player
{
    public partial class ProceduralHumanoid
    {
        private void ApplyCarryPetAndSportOverlays(ref FramePose p)
        {
            if (p.petting)
            {
                // Kneel drop is handled cleanly by _kneelBlend; keep spine gently leaned & head warmly tilted toward cat
                p.targetHipsPos.y -= 0.05f * p.petCrouch;
                p.targetHipsPos.z -= 0.03f * p.petCrouch;
                p.targetSpineRot = Vector3.Lerp(p.targetSpineRot, new Vector3(28f, -8f, -4f), p.petCrouch);
                p.targetNeckRot.x = Mathf.Lerp(p.targetNeckRot.x, 12f, p.petCrouch);
                p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, 14f, p.petCrouch);
                p.targetHeadRot.z += 7f * p.petCrouch;
            }
            if (p.carrying)
            {
                float crouch = p.carry.PickupCrouch;
                float heaviness = p.carry.CarryHeaviness;
                // Squat lift with hips/knees (back stays straighter ~30 deg instead of hunched 53 deg)
                // and counter-lean backward while carrying heavier items.
                float squatDrop = Mathf.Lerp(0.38f, 0.48f, heaviness);
                float liftSpineLean = Mathf.Lerp(32f, 26f, heaviness);
                float carryCounterLean = p.carry.IsAttached ? -Mathf.Lerp(3.5f, 10.5f, heaviness) : 2f;

                p.targetHipsPos.y -= squatDrop * crouch;
                p.targetHipsPos.z -= 0.095f * crouch;
                p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x * 0.45f + carryCounterLean, liftSpineLean, crouch);
                p.targetSpineRot.y *= Mathf.Lerp(0.35f, 0.18f, heaviness);
                p.targetHeadRot.x += Mathf.Lerp(10f, 16f, heaviness) * crouch;

                if (p.carry.IsThrowing)
                {
                    float tp = p.carry.ThrowProgress;
                    float wind = tp < 0.64f
                        ? Mathf.SmoothStep(0f, 1f, tp / 0.64f)
                        : (1f - Mathf.SmoothStep(0f, 1f, (tp - 0.64f) / 0.36f));
                    float heave = tp >= 0.58f ? Mathf.SmoothStep(0f, 1f, (tp - 0.58f) / 0.42f) : 0f;
                    p.targetSpineRot.x += -14f * wind + 20f * heave;
                    p.targetHipsPos.z += -0.05f * wind + 0.07f * heave;
                }
            }
            else if (_carryReleaseTimer >= 0f)
            {
                float relU = Mathf.Clamp01(_carryReleaseTimer / CarryReleaseFadeDuration);
                float relEnv = 1f - Mathf.SmoothStep(0f, 1f, relU);
                p.targetHipsPos.y -= 0.42f * _carryReleaseCrouch * relEnv;
                p.targetHipsPos.z -= 0.08f * _carryReleaseCrouch * relEnv;
                p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 26f, _carryReleaseCrouch * relEnv);
            }
            else if (_carryThrowTimer >= 0f)
            {
                float fNorm = Mathf.Clamp01(_carryThrowTimer / CarryThrowFollowDuration);
                float fEnv = 1f - Mathf.SmoothStep(0f, 1f, fNorm);
                p.targetSpineRot.x += Mathf.Lerp(14f, 22f, _carryThrowHeaviness) * fEnv;
                p.targetHipsPos.z += 0.05f * fEnv;
                p.targetHipsPos.y -= 0.04f * fEnv;
            }

            // --- Dedicated Full-Body Sports Action Animations (Soccer, Basketball, Volleyball, Celebration) ---
            if (_sportAnimTimer >= 0f && _sportAnimKind != SportAnimKind.None &&
                !_isLyingDown && _prayerStage == 0 && _knockdownTimer < 0f &&
                _vaultTimer < 0f && _dodgeRollTimer < 0f && _slideBlend <= 0.02f)
            {
                ApplySportAnimOverlay(ref p);
            }

            p.swingTime = Time.time - _tennisContactAt;
            if (p.tennisStance)
            {
                float serveJump = 0f;
                if (_tennisServing && p.swingTime >= -0.22f && p.swingTime <= 0.22f)
                {
                    serveJump = Mathf.Sin(Mathf.InverseLerp(-0.22f, 0.22f, p.swingTime) * Mathf.PI) * 0.24f;
                }
                float readyBounce = Mathf.Abs(Mathf.Sin(_idleTime * 4.2f)) * 0.016f * (1f - p.moveBlend);
                p.targetHipsPos.y += serveJump - 0.072f + readyBounce;
                p.targetHipsRot.y *= 0.35f;
                p.targetSpineRot.x = _tennisServing && p.swingTime < 0.06f ? -14f : 14f;
                float windup = Mathf.Clamp01(1f - Mathf.Abs(p.swingTime + 0.14f) / 0.18f);
                float follow = Mathf.Clamp01(1f - Mathf.Abs(p.swingTime - 0.11f) / 0.20f);
                float sideSign = _tennisBackhand ? -1f : 1f;
                p.targetSpineRot.y += sideSign * (36f * windup - 42f * follow);
                p.targetHipsRot.y += sideSign * (14f * windup - 16f * follow);
                if (serveJump > 0.02f)
                {
                    p.targetLKneeRot.x = Mathf.Lerp(p.targetLKneeRot.x, 26f, serveJump / 0.24f);
                    p.targetRKneeRot.x = Mathf.Lerp(p.targetRKneeRot.x, 30f, serveJump / 0.24f);
                }
            }

            p.doorBodyWeight = 0f;
            if (!p.carrying && !p.petting && !p.tennisStance && !_isLyingDown && !_isSwimming && _doorHandle != null && _grounded)
            {
                float dElapsed = Time.time - _doorReachStarted;
                if (dElapsed < _doorReachDuration)
                {
                    float dIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dElapsed / _doorReachTime));
                    float releaseStart = Mathf.Max(_doorReachTime, _doorReachDuration * 0.64f);
                    float dOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dElapsed - releaseStart) / Mathf.Max(0.08f, _doorReachDuration - releaseStart)));
                    float doorScaleY = transform.lossyScale.y;
                    Vector3 nominalSh = transform.TransformPoint(new Vector3(_doorReachRight ? 0.21f : -0.21f, 1.38f, 0f));
                    float distFade = 1f - Mathf.InverseLerp(0.68f * doorScaleY, 1.18f * doorScaleY, Vector3.Distance(nominalSh, _doorHandle.position));
                    p.doorBodyWeight = dIn * dOut * distFade;
                    p.targetSpineRot.x += 7f * p.doorBodyWeight;
                    p.targetSpineRot.y += (_doorReachRight ? -11f : 11f) * p.doorBodyWeight;
                    p.targetHeadRot.y += (_doorReachRight ? 6f : -6f) * p.doorBodyWeight;
                }
            }

            if (!p.carrying && !p.petting)
            {
                if (_hasShelfReach && _shelfReachWeight > 0.01f)
                {
                    p.targetSpineRot.x += 9f * _shelfReachWeight;
                    p.targetSpineRot.y -= 10f * _shelfReachWeight;
                    p.targetHeadRot.x += 6f * _shelfReachWeight;
                }
                else if (_consumeMode == 1 && _consumeWeight > 0.01f)
                {
                    // Realistic drinking tilt: approach cup gently, tip head back smoothly on sip, subtle swallow bob between sips
                    float sip = Mathf.Clamp01(_consumeCyclePhase);
                    float swallowBob = Mathf.Sin((_idleTime + _noiseSeed) * 8.5f) * 2.2f * (1f - sip) * _consumeWeight;
                    float approachNod = Mathf.Sin(Mathf.Clamp01(sip * 2f) * Mathf.PI) * 4f * _consumeWeight;
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, -18f, sip * _consumeWeight) + approachNod + swallowBob;
                    p.targetHeadRot.y = Mathf.Lerp(p.targetHeadRot.y, 4f, sip * _consumeWeight * 0.5f);
                    p.targetNeckRot.x = Mathf.Lerp(p.targetNeckRot.x, -7f, sip * _consumeWeight);
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, -3.5f, sip * _consumeWeight);
                }
                else if (_consumeMode == 2 && _consumeWeight > 0.01f)
                {
                    // Realistic eating nod toward snack + subtle chewing micro-motion between bites
                    float bite = Mathf.Clamp01(_consumeCyclePhase);
                    float chew = Mathf.Sin((_idleTime + _noiseSeed) * 19f) * 3.0f * (1f - bite) * _consumeWeight;
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, 13f, bite * _consumeWeight) + chew;
                    p.targetHeadRot.y = Mathf.Lerp(p.targetHeadRot.y, 6f, bite * _consumeWeight * 0.65f);
                    p.targetHeadRot.z += 3.5f * bite * _consumeWeight;
                    p.targetNeckRot.x = Mathf.Lerp(p.targetNeckRot.x, 5f, bite * _consumeWeight);
                }
                else if (_hasDualAction)
                {
                    float actionBlend = Mathf.Max(_dualLeftWeight, _dualRightWeight);
                    if (actionBlend < 0.01f && (Mathf.Abs(_dualSpineLean) > 0.1f || Mathf.Abs(_dualHeadPitch) > 0.1f || Mathf.Abs(_dualHipsDrop) > 0.001f))
                    {
                        actionBlend = 1f;
                    }
                    p.targetHipsPos.y -= _dualHipsDrop * actionBlend;
                    p.targetSpineRot.x += _dualSpineLean;
                    p.targetNeckRot.x += _dualHeadPitch * 0.35f;
                    p.targetHeadRot.x += _dualHeadPitch * 0.65f;
                }
            }

            // One-knee kneel overlay (farm work, low interactions & cat petting; clamped to hipsBaseY * 0.5f)
            bool canKneel = _grounded && !isSitting && !_isLyingDown && !_isSwimming && _prayerStage == 0 && _knockdownTimer < 0f;
            float desiredKneel = p.petting ? Mathf.Max(_kneelWeight, p.petCrouch * 0.90f) : _kneelWeight;
            _activeKneelRight = p.petting ? true : _kneelRight;
            if (canKneel && (desiredKneel > 0.01f || _kneelBlend > 0.001f))
            {
                float kneelRate = p.petting ? 14f : 8f;
                _kneelBlend = Mathf.Lerp(_kneelBlend, desiredKneel, 1f - Mathf.Exp(-kneelRate * p.dt));
                if (desiredKneel <= 0.01f && _kneelBlend < 0.002f)
                {
                    _kneelBlend = 0f;
                }
                if (_kneelBlend > 0.01f)
                {
                    float kneelDrop = Mathf.Lerp(0f, hipsBaseY * 0.42f, _kneelBlend);
                    p.targetHipsPos.y = Mathf.Max(hipsBaseY - hipsBaseY * 0.5f, p.targetHipsPos.y - kneelDrop);
                    if (!p.petting) p.targetSpineRot.x += 6f * _kneelBlend;
                }
            }
            else if (!canKneel && _kneelBlend > 0f)
            {
                _kneelBlend = Mathf.Lerp(_kneelBlend, 0f, 1f - Mathf.Exp(-10f * p.dt));
                if (_kneelBlend < 0.002f) _kneelBlend = 0f;
            }
        }

        /// <summary>Smoothstep 0..1 between a and b.</summary>
        private static float Seg(float x, float a, float b)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - a) / Mathf.Max(1e-4f, b - a)));
        }

        /// <summary>Jump arc: 0 outside [a,b], sine hump inside.</summary>
        private static float Arc(float x, float a, float b)
        {
            if (x <= a || x >= b) return 0f;
            return Mathf.Sin((x - a) / (b - a) * Mathf.PI);
        }

        /// <summary>
        /// Keyframe track: Catmull-Rom style cubic Hermite through 4-6 (time, value) keys (times ascending in 0..1,
        /// unused trailing keys left at t=2). Tangents come from neighbouring keys so motion flows through poses
        /// instead of stopping at each one; ends are held flat.
        /// </summary>
        private static float Trk(float x, float t0, float v0, float t1, float v1, float t2, float v2, float t3, float v3,
                                 float t4 = 2f, float v4 = 0f, float t5 = 2f, float v5 = 0f)
        {
            Span<float> T = stackalloc float[6] { t0, t1, t2, t3, t4, t5 };
            Span<float> V = stackalloc float[6] { v0, v1, v2, v3, v4, v5 };
            int n = t4 > 1.5f ? 4 : (t5 > 1.5f ? 5 : 6);
            if (x <= T[0]) return V[0];
            if (x >= T[n - 1]) return V[n - 1];
            int i = 0;
            while (i < n - 2 && x > T[i + 1]) i++;
            float h = Mathf.Max(1e-4f, T[i + 1] - T[i]);
            float u = (x - T[i]) / h;
            float m0 = i == 0 ? 0f : (V[i + 1] - V[i - 1]) / (T[i + 1] - T[i - 1]) * h;
            float m1 = i + 1 >= n - 1 ? 0f : (V[i + 2] - V[i]) / (T[i + 2] - T[i]) * h;
            float u2 = u * u, u3 = u2 * u;
            return (2f * u3 - 3f * u2 + 1f) * V[i] + (u3 - 2f * u2 + u) * m0 + (-2f * u3 + 3f * u2) * V[i + 1] + (u3 - u2) * m1;
        }

        private void ApplySportAnimOverlay(ref FramePose p)
        {
            float sn = Mathf.Clamp01(_sportAnimTimer / Mathf.Max(0.1f, _sportAnimDuration));
            float env = Mathf.Sin(sn * Mathf.PI);

            switch (_sportAnimKind)
            {
                case SportAnimKind.SoccerKick:
                {
                    // Plant -> back-swing (heel to hip) -> hip-led whip through the ball (knee snaps straight just after
                    // the thigh) -> high follow-through rising onto the plant toe -> settle. Contralateral arm balance.
                    float w = Trk(sn, 0f, 0f, 0.07f, 1f, 0.84f, 1f, 1f, 0f);
                    float rHip = Trk(sn, 0f, 0f, 0.20f, 38f, 0.36f, -60f, 0.55f, -84f, 0.80f, -22f, 1f, 0f);
                    float rKnee = Trk(sn, 0f, 10f, 0.20f, 94f, 0.30f, 62f, 0.40f, 8f, 0.62f, 18f, 1f, 10f);
                    float rAnkle = Trk(sn, 0f, 0f, 0.22f, 12f, 0.36f, 36f, 0.62f, 20f, 1f, 0f);
                    float lHip = Trk(sn, 0f, 0f, 0.20f, -16f, 0.40f, -6f, 0.62f, 8f, 1f, 0f);
                    float lKnee = Trk(sn, 0f, 8f, 0.20f, 28f, 0.40f, 22f, 0.62f, 6f, 1f, 8f);
                    float drop = Trk(sn, 0f, 0f, 0.20f, 0.075f, 0.40f, 0.045f, 0.62f, -0.01f, 1f, 0f);
                    p.targetHipsPos.y -= drop * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, Trk(sn, 0f, 4f, 0.20f, -5f, 0.36f, 13f, 0.62f, 2f, 1f, 4f), w);
                    p.targetSpineRot.y += Trk(sn, 0f, 0f, 0.20f, 20f, 0.38f, -14f, 0.62f, -24f, 1f, 0f) * w;
                    p.targetSpineRot.z += Trk(sn, 0f, 0f, 0.20f, -7f, 0.40f, -10f, 0.70f, -4f, 1f, 0f) * w;
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, Trk(sn, 0f, 6f, 0.20f, 22f, 0.40f, 26f, 0.66f, 8f, 1f, 0f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(rHip, 0f, 6f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(rKnee, 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(rAnkle, 0f, 0f), w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(lHip, 0f, -5f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(lKnee, 0f, 0f), w);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(Trk(sn, 0f, 0f, 0.40f, 0f, 0.60f, 18f, 1f, 0f), 0f, 0f), w);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(Trk(sn, 0f, -10f, 0.20f, -30f, 0.38f, -64f, 0.62f, -46f, 1f, -10f), 0f, -52f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-30f, 0f, 0f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(Trk(sn, 0f, 0f, 0.20f, -22f, 0.38f, 36f, 0.62f, 26f, 1f, 0f), 0f, 36f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(-26f, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.SoccerSteal:
                {
                    // Low poke-tackle lunge: drop the hips, drive the right foot in to toe the ball away, recover
                    float w = Trk(sn, 0f, 0f, 0.08f, 1f, 0.82f, 1f, 1f, 0f);
                    float lunge = Trk(sn, 0f, 0f, 0.30f, 1f, 0.60f, 1f, 1f, 0f);
                    p.targetHipsPos.y -= 0.16f * lunge * w;
                    p.targetHipsPos.z += 0.10f * lunge * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 8f + 20f * lunge, w);
                    p.targetSpineRot.y += -18f * lunge * w;
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, 24f * lunge, w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(Trk(sn, 0f, 0f, 0.18f, -22f, 0.38f, -60f, 0.60f, -50f, 1f, 0f), -10f * lunge, 8f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(Trk(sn, 0f, 10f, 0.18f, 44f, 0.38f, 8f, 0.60f, 12f, 1f, 10f), 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(-12f * lunge, 0f, 0f), w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(22f * lunge, 0f, -6f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(12f + 44f * lunge, 0f, 0f), w);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(-38f * lunge, 0f, -42f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-34f, 0f, 0f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(22f * lunge, 0f, 42f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(-30f, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.BasketballJumpShot:
                {
                    // Gather & dip (ball to chest) -> leg drive -> ball to set point above the forehead -> elbow snaps
                    // straight at the apex (release) -> follow-through hold -> soft knee-bend landing.
                    float w = Trk(sn, 0f, 0f, 0.06f, 1f, 0.88f, 1f, 1f, 0f);
                    float crouch = Trk(sn, 0f, 0f, 0.16f, 1f, 0.26f, 0.15f, 0.32f, 0f, 0.86f, 0f, 0.94f, 0.6f) * (1f - Seg(sn, 0.94f, 1f));
                    float air = Arc(sn, 0.26f, 0.88f);
                    p.targetHipsPos.y += (air * 0.40f - crouch * 0.16f) * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 16f * crouch - 5f * air, w);
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, Trk(sn, 0f, 4f, 0.30f, -14f, 0.62f, -16f, 1f, 0f), w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(-38f * crouch - 10f * air, 0f, -6f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(-38f * crouch - 6f * air, 0f, 6f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(64f * crouch + 18f * air, 0f, 0f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(64f * crouch + 12f * air, 0f, 0f), w);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(-16f * crouch + 30f * air, 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(-16f * crouch + 30f * air, 0f, 0f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(Trk(sn, 0f, -42f, 0.16f, -58f, 0.34f, -132f, 0.55f, -164f, 0.78f, -152f, 1f, -42f), 0f, 10f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(Trk(sn, 0f, -84f, 0.16f, -92f, 0.36f, -112f, 0.52f, -10f, 0.78f, -14f, 1f, -60f), 0f, 0f), w);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(Trk(sn, 0f, -42f, 0.16f, -56f, 0.34f, -124f, 0.52f, -130f, 0.78f, -92f, 1f, -40f), 18f, -22f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(Trk(sn, 0f, -84f, 0.34f, -100f, 0.52f, -72f, 1f, -60f), 0f, 0f), w);
                    break;
                }
                case SportAnimKind.BasketballPass:
                {
                    // Ball pulled to the chest -> step into the pass with the left foot -> two-hand push with full elbow
                    // extension and thumbs-down finish -> recover.
                    float w = Trk(sn, 0f, 0f, 0.08f, 1f, 0.84f, 1f, 1f, 0f);
                    float load = Trk(sn, 0f, 0f, 0.25f, 1f, 0.42f, 0.3f, 1f, 0f);
                    float push = Trk(sn, 0f, 0f, 0.25f, 0f, 0.45f, 1f, 0.70f, 1f, 1f, 0f);
                    p.targetHipsPos.y -= (0.05f * load + 0.05f * push) * w;
                    p.targetHipsPos.z += 0.06f * push * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 6f + 12f * push - 4f * load, w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(Trk(sn, 0f, 0f, 0.25f, -10f, 0.45f, -30f, 0.75f, -24f, 1f, 0f), 0f, -4f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(Trk(sn, 0f, 8f, 0.25f, 22f, 0.45f, 28f, 1f, 8f), 0f, 0f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(18f * push, 0f, 4f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(10f + 22f * load + 8f * push, 0f, 0f), w);
                    float sh = Mathf.Lerp(-46f, -86f, push);
                    float el = Mathf.Lerp(-104f, -6f, push);
                    float spread = Mathf.Lerp(24f, 6f, push);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(sh, spread, -8f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(sh, -spread, 8f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(el, 0f, 0f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(el, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.VolleyballBump:
                {
                    // Low athletic ready stance, straight-arm platform in front, legs (not arms) lift the ball
                    float w = Trk(sn, 0f, 0f, 0.07f, 1f, 0.85f, 1f, 1f, 0f);
                    float lift = Trk(sn, 0f, 0f, 0.30f, 0f, 0.55f, 1f, 0.75f, 1f, 1f, 0f);
                    float crouch = 1f - 0.65f * lift;
                    p.targetHipsPos.y -= 0.20f * crouch * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 8f + 26f * crouch, w);
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, Mathf.Lerp(-6f, -18f, lift), w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(-6f - 34f * crouch, 0f, -12f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(-6f - 34f * crouch, 0f, 12f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(8f + 60f * crouch, 0f, 0f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(8f + 60f * crouch, 0f, 0f), w);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(-16f * crouch, 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(-16f * crouch, 0f, 0f), w);
                    float armPitch = Mathf.Lerp(-72f, -90f, lift);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(armPitch, 22f, -6f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(armPitch, -22f, 6f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-3f, 0f, 0f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(-3f, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.VolleyballSpike:
                {
                    // Penultimate crouch with both arms swung back -> double-arm lift into the jump -> bow-and-arrow cock
                    // (arched back, hitting elbow high & back) -> snap: trunk crunch + arm whip -> knees-soft landing.
                    float w = Trk(sn, 0f, 0f, 0.05f, 1f, 0.90f, 1f, 1f, 0f);
                    float crouch = Trk(sn, 0f, 0f, 0.14f, 1f, 0.24f, 0f, 0.86f, 0f, 0.94f, 0.55f) * (1f - Seg(sn, 0.94f, 1f));
                    float air = Arc(sn, 0.22f, 0.88f);
                    p.targetHipsPos.y += (air * 0.52f - crouch * 0.18f) * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, Trk(sn, 0f, 10f, 0.14f, 26f, 0.32f, -6f, 0.48f, -22f, 0.60f, 22f, 1f, 4f), w);
                    p.targetSpineRot.y += Trk(sn, 0f, 0f, 0.30f, 0f, 0.48f, 28f, 0.60f, -30f, 0.80f, -14f, 1f, 0f) * w;
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, Trk(sn, 0f, 6f, 0.30f, -20f, 0.50f, -24f, 0.62f, 10f, 1f, 0f), w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(-36f * crouch - 26f * air, 0f, -6f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(-36f * crouch - 8f * air, 0f, 6f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(62f * crouch + 30f * air, 0f, 0f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(62f * crouch + 50f * air, 0f, 0f), w);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(-14f * crouch + 26f * air, 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(-14f * crouch + 26f * air, 0f, 0f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(Trk(sn, 0f, -20f, 0.14f, 44f, 0.32f, -150f, 0.48f, -170f, 0.62f, -60f, 1f, -10f), -10f, 18f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(Trk(sn, 0f, -20f, 0.14f, -10f, 0.32f, -60f, 0.48f, -112f, 0.58f, -10f, 1f, -20f), 0f, 0f), w);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(Trk(sn, 0f, -20f, 0.14f, 44f, 0.32f, -160f, 0.48f, -150f, 0.62f, -40f, 1f, -10f), 0f, -20f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(Trk(sn, 0f, -20f, 0.32f, -14f, 0.48f, -30f, 0.62f, -60f, 1f, -20f), 0f, 0f), w);
                    break;
                }
                case SportAnimKind.VictoryJump:
                {
                    // Load (arms swing back) -> explosive tuck jump with both fists punched to the sky -> bouncy landing
                    float w = Trk(sn, 0f, 0f, 0.06f, 1f, 0.88f, 1f, 1f, 0f);
                    float crouch = Trk(sn, 0f, 0f, 0.14f, 1f, 0.24f, 0f, 0.84f, 0f, 0.93f, 0.6f) * (1f - Seg(sn, 0.93f, 1f));
                    float air = Arc(sn, 0.22f, 0.86f);
                    p.targetHipsPos.y += (air * 0.34f - crouch * 0.14f) * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 16f * crouch - 12f * air, w);
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, -16f * air, w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(-30f * crouch - 28f * air, 0f, -6f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(-30f * crouch - 22f * air, 0f, 6f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(50f * crouch + 56f * air, 0f, 0f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(50f * crouch + 48f * air, 0f, 0f), w);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(-12f * crouch + 28f * air, 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(-12f * crouch + 28f * air, 0f, 0f), w);
                    float arm = Trk(sn, 0f, 0f, 0.14f, 32f, 0.32f, -162f, 0.70f, -166f, 1f, -10f);
                    float elbow = Trk(sn, 0f, -20f, 0.32f, -52f, 0.60f, -30f, 1f, -10f);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(arm, 0f, -26f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(arm, 0f, 26f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(elbow, 0f, 0f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(elbow, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.SoccerSlideTackle:
                {
                    // Real grass slide tackle: drop quickly onto the outside of the trailing (left) hip & thigh, slide with the
                    // lead leg skimming just above the turf, trailing knee folded flat underneath, support hand brushing the
                    // grass behind, torso leaning back; then a short push back up.
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sn / 0.18f));
                    float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((sn - 0.74f) / 0.26f));
                    float slide = down * (1f - up);
                    float side = _sportAnimSide;
                    p.targetHipsPos.y = Mathf.Lerp(p.targetHipsPos.y, 0.31f, slide);
                    p.targetHipsRot.x = Mathf.Lerp(p.targetHipsRot.x, -32f, slide);
                    p.targetHipsRot.z = Mathf.Lerp(p.targetHipsRot.z, 26f * side, slide);
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 8f, slide);
                    p.targetSpineRot.z = Mathf.Lerp(p.targetSpineRot.z, -14f * side, slide);
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, 22f, slide);
                    Vector3 leadHip = new Vector3(-58f, 0f, 4f * side);
                    Vector3 leadKnee = new Vector3(6f, 0f, 0f);
                    Vector3 leadAnkle = new Vector3(-12f, 0f, 0f);
                    Vector3 trailHip = new Vector3(-28f, -26f * side, -30f * side);
                    Vector3 trailKnee = new Vector3(96f, 0f, 0f);
                    Vector3 trailSh = new Vector3(34f, 0f, -38f * side);
                    Vector3 trailEl = new Vector3(-12f, 0f, 0f);
                    Vector3 leadSh = new Vector3(-52f, 0f, 48f * side);
                    Vector3 leadEl = new Vector3(-24f, 0f, 0f);
                    if (side >= 0f)
                    {
                        p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, leadHip, slide);
                        p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, leadKnee, slide);
                        p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, leadAnkle, slide);
                        p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, trailHip, slide);
                        p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, trailKnee, slide);
                        p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, trailSh, slide);
                        p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, trailEl, slide);
                        p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, leadSh, slide);
                        p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, leadEl, slide);
                    }
                    else
                    {
                        p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, leadHip, slide);
                        p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, leadKnee, slide);
                        p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, leadAnkle, slide);
                        p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, trailHip, slide);
                        p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, trailKnee, slide);
                        p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, trailSh, slide);
                        p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, trailEl, slide);
                        p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, leadSh, slide);
                        p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, leadEl, slide);
                    }
                    break;
                }
                case SportAnimKind.SoccerFeint:
                {
                    // Step-over: the lead leg circles over the ball (in -> out), shoulders drop to that side selling the
                    // fake, then the body explodes the opposite way.
                    float s = _sportAnimSide;
                    float w = Trk(sn, 0f, 0f, 0.08f, 1f, 0.85f, 1f, 1f, 0f);
                    float shift = Trk(sn, 0f, 0f, 0.35f, 1f, 0.55f, 1f, 0.85f, -0.6f, 1f, 0f) * s;
                    p.targetHipsPos.y -= 0.12f * w;
                    p.targetHipsPos.x += 0.18f * shift * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 16f, w);
                    p.targetSpineRot.z += -20f * shift * w;
                    p.targetSpineRot.y += 14f * shift * w;
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, 14f, w);
                    float stepHip = Trk(sn, 0f, 0f, 0.18f, -58f, 0.38f, -26f, 0.60f, 0f, 1f, 0f);
                    float stepAbd = Trk(sn, 0f, 0f, 0.18f, -14f, 0.36f, 22f, 0.55f, 10f, 1f, 0f);
                    float stepKnee = Trk(sn, 0f, 10f, 0.18f, 82f, 0.38f, 36f, 0.60f, 14f, 1f, 10f);
                    if (s >= 0f)
                    {
                        p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(stepHip, 0f, stepAbd), w);
                        p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(stepKnee, 0f, 0f), w);
                        p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(34f, 0f, 0f), w);
                    }
                    else
                    {
                        p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(stepHip, 0f, -stepAbd), w);
                        p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(stepKnee, 0f, 0f), w);
                        p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(34f, 0f, 0f), w);
                    }
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(-24f, 0f, -44f + 14f * shift), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(-24f, 0f, 44f + 14f * shift), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-30f, 0f, 0f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(-30f, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.GoalkeeperDive:
                {
                    // Goalkeeper dive (sideSign = +1 right, -1 left): low side push-off -> horizontal flight with both hands
                    // stretched to the corner -> lands on the side on the grass -> quick recovery to the feet.
                    float s = _sportAnimSide;
                    float launch = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sn / 0.22f));
                    float recover = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((sn - 0.78f) / 0.22f));
                    float dive = launch * (1f - recover);
                    float flight = Mathf.Sin(Mathf.Clamp01((sn - 0.08f) / 0.52f) * Mathf.PI);
                    float landed = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((sn - 0.46f) / 0.22f));
                    float hipsY = Mathf.Lerp(0.72f + 0.22f * flight, 0.24f, landed);
                    p.targetHipsPos.y = Mathf.Lerp(p.targetHipsPos.y, hipsY, dive);
                    p.targetHipsPos.x += s * 0.55f * dive;
                    p.targetHipsRot.z = Mathf.Lerp(p.targetHipsRot.z, -84f * s, dive);
                    p.targetSpineRot.z = Mathf.Lerp(p.targetSpineRot.z, -10f * s, dive);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(-164f, 0f, -14f), dive);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(-164f, 0f, 14f), dive);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-8f, 0f, 0f), dive);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(-8f, 0f, 0f), dive);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(14f, 0f, -12f), dive);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(14f, 0f, 12f), dive);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(24f, 0f, 0f), dive);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(24f, 0f, 0f), dive);
                    break;
                }
                case SportAnimKind.VolleyballBlock:
                {
                    // Hands-up ready -> quick dip -> vertical jump, hands press forward over the net -> soft landing
                    float w = Trk(sn, 0f, 0f, 0.06f, 1f, 0.88f, 1f, 1f, 0f);
                    float crouch = Trk(sn, 0f, 0f, 0.12f, 1f, 0.22f, 0f, 0.86f, 0f, 0.94f, 0.5f) * (1f - Seg(sn, 0.94f, 1f));
                    float air = Arc(sn, 0.20f, 0.88f);
                    p.targetHipsPos.y += (air * 0.46f - crouch * 0.15f) * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 6f + 10f * crouch, w);
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, -8f, w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(-30f * crouch - 6f * air, 0f, -6f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(-30f * crouch - 6f * air, 0f, 6f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(54f * crouch + 18f * air, 0f, 0f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(54f * crouch + 18f * air, 0f, 0f), w);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(-12f * crouch + 24f * air, 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(-12f * crouch + 24f * air, 0f, 0f), w);
                    float arm = Trk(sn, 0f, -60f, 0.12f, -70f, 0.30f, -162f, 0.55f, -150f, 0.80f, -150f, 1f, -60f);
                    float elbow = Trk(sn, 0f, -90f, 0.12f, -96f, 0.30f, -12f, 0.80f, -10f, 1f, -80f);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(arm, 10f, -8f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(arm, -10f, 8f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(elbow, 0f, 0f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(elbow, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.VolleyballDiveSave:
                {
                    // Athletic forward sand pancake dive: body stretches horizontally near ground, arms extended forward!
                    float dive = Mathf.Sin(sn * Mathf.PI);
                    p.targetHipsPos.y -= 0.56f * dive;
                    p.targetHipsPos.z += 0.34f * dive;
                    p.targetHipsRot.x = Mathf.Lerp(p.targetHipsRot.x, 74f, dive);
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, -18f, dive);
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, -38f, dive);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(-164f, 14f, -8f), dive);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(-164f, -14f, 8f), dive);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-6f, 0f, 0f), dive);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(-6f, 0f, 0f), dive);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(36f, 0f, 0f), dive);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(44f, 0f, 0f), dive);
                    break;
                }
                case SportAnimKind.VolleyballTip:
                {
                    // Spike approach sold to the block, then a soft fingertip dink over it at the apex
                    float w = Trk(sn, 0f, 0f, 0.06f, 1f, 0.88f, 1f, 1f, 0f);
                    float crouch = Trk(sn, 0f, 0f, 0.12f, 1f, 0.22f, 0f, 0.86f, 0f, 0.94f, 0.5f) * (1f - Seg(sn, 0.94f, 1f));
                    float air = Arc(sn, 0.20f, 0.88f);
                    p.targetHipsPos.y += (air * 0.40f - crouch * 0.15f) * w;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 12f * crouch - 6f * air, w);
                    p.targetHeadRot.x = Mathf.Lerp(p.targetHeadRot.x, -18f * air, w);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(-30f * crouch - 14f * air, 0f, -6f), w);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(-30f * crouch - 6f * air, 0f, 6f), w);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(56f * crouch + 26f * air, 0f, 0f), w);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(56f * crouch + 36f * air, 0f, 0f), w);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(-12f * crouch + 24f * air, 0f, 0f), w);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(-12f * crouch + 24f * air, 0f, 0f), w);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(Trk(sn, 0f, -30f, 0.12f, 22f, 0.32f, -150f, 0.55f, -158f, 0.75f, -140f, 1f, -20f), -10f, 14f), w);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(Trk(sn, 0f, -30f, 0.32f, -52f, 0.50f, -40f, 0.60f, -14f, 1f, -20f), 0f, 0f), w);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(Trk(sn, 0f, -30f, 0.12f, 22f, 0.32f, -112f, 0.60f, -70f, 1f, -20f), 0f, -22f), w);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-30f, 0f, 0f), w);
                    break;
                }
                case SportAnimKind.SwimDiveStart:
                {
                    // Olympic streamlined arrow dive: holds crisp head-first entry through water splash before leveling into stroke
                    float entryIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sn / 0.22f));
                    float entryOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((sn - 0.84f) / 0.16f));
                    float diveW = entryIn * entryOut;
                    float pitchT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sn / 0.65f));
                    float arc = Mathf.Sin(sn * Mathf.PI);
                    p.targetHipsRot.x = Mathf.Lerp(p.targetHipsRot.x, Mathf.Lerp(28f, 96f, pitchT), diveW);
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 12f, diveW);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(-176f, 0f, -6f), diveW);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(-176f, 0f, 6f), diveW);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, Vector3.zero, diveW);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, Vector3.zero, diveW);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(12f * arc, 0f, -4f), diveW);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(12f * arc, 0f, 4f), diveW);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(6f, 0f, 0f), diveW);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(6f, 0f, 0f), diveW);
                    p.targetLAnkleRot = Vector3.Lerp(p.targetLAnkleRot, new Vector3(42f, 0f, 0f), diveW);
                    p.targetRAnkleRot = Vector3.Lerp(p.targetRAnkleRot, new Vector3(42f, 0f, 0f), diveW);
                    break;
                }
                case SportAnimKind.SwimFlipTurn:
                {
                    // Tucked 360-degree Olympic flip turn / mid-air diving somersault!
                    float tuck = Mathf.Sin(sn * Mathf.PI);
                    p.targetHipsRot.x = sn * 360f;
                    p.targetSpineRot.x = Mathf.Lerp(p.targetSpineRot.x, 42f, tuck);
                    p.targetLHipRot = Vector3.Lerp(p.targetLHipRot, new Vector3(-92f, 0f, -8f), tuck);
                    p.targetRHipRot = Vector3.Lerp(p.targetRHipRot, new Vector3(-92f, 0f, 8f), tuck);
                    p.targetLKneeRot = Vector3.Lerp(p.targetLKneeRot, new Vector3(115f, 0f, 0f), tuck);
                    p.targetRKneeRot = Vector3.Lerp(p.targetRKneeRot, new Vector3(115f, 0f, 0f), tuck);
                    p.targetLShoulderRot = Vector3.Lerp(p.targetLShoulderRot, new Vector3(-68f, 0f, -24f), tuck);
                    p.targetRShoulderRot = Vector3.Lerp(p.targetRShoulderRot, new Vector3(-68f, 0f, 24f), tuck);
                    p.targetLElbowRot = Vector3.Lerp(p.targetLElbowRot, new Vector3(-86f, 0f, 0f), tuck);
                    p.targetRElbowRot = Vector3.Lerp(p.targetRElbowRot, new Vector3(-86f, 0f, 0f), tuck);
                    break;
                }
            }
        }

        private void ApplyCoreBoneTransformsAndFootPlanting(ref FramePose p)
        {
            if (chestVisual != null)
            {
                float breathScale = 1f + p.breathWave * 0.018f * (1f - p.moveBlend);
                Vector3 targetScale = new Vector3(
                    _chestBaseScale.x * breathScale,
                    _chestBaseScale.y,
                    _chestBaseScale.z * breathScale);
                chestVisual.localScale = Vector3.Lerp(chestVisual.localScale, targetScale, 1f - Mathf.Exp(-6f * p.dt));
            }

            bool snappyAction = _landSquatTimer >= 0f || p.carrying || p.petting || _carryThrowTimer >= 0f ||
                                _punchTimer >= 0f || _hitReactTimer >= 0f || _vaultTimer >= 0f || _sportAnimTimer >= 0f;
            // Full 360° spins (dodge roll, swim flip turn) must follow the timeline exactly: exponential smoothing
            // lags a fast-spinning target and left the body leaning back/upside-down when the roll ended.
            bool spinAction = _dodgeRollTimer >= 0f ||
                              (_sportAnimTimer >= 0f && _sportAnimKind == SportAnimKind.SwimFlipTurn);
            float damp = _isLyingDown ? 5.5f : (_prayerStage > 0 ? 6.5f : (spinAction ? 34f : (snappyAction ? 26f : (_grounded ? 15f : 11f))));
            _baseHipsLocalPos = Vector3.Lerp(_baseHipsLocalPos, p.targetHipsPos, 1f - Mathf.Exp(-damp * p.dt));
            hips.localPosition = _baseHipsLocalPos;
            if (spinAction) hips.localRotation = Quaternion.Euler(p.targetHipsRot);
            else SmoothRotate(hips, p.targetHipsRot, damp, p.dt);
            SmoothRotate(spine, p.targetSpineRot, damp, p.dt);
            SmoothRotate(neck, p.targetNeckRot, damp, p.dt);
            SmoothRotate(head, p.targetHeadRot, _isLyingDown ? 4.5f : (_prayerStage > 0 ? 6.0f : 9f), p.dt);

            SmoothRotate(lHip, p.targetLHipRot, damp, p.dt);
            SmoothRotate(rHip, p.targetRHipRot, damp, p.dt);
            SmoothRotate(lKnee, p.targetLKneeRot, damp, p.dt);
            SmoothRotate(rKnee, p.targetRKneeRot, damp, p.dt);
            SmoothRotate(lAnkle, p.targetLAnkleRot, damp, p.dt);
            SmoothRotate(rAnkle, p.targetRAnkleRot, damp, p.dt);

            SmoothRotate(lShoulder, p.targetLShoulderRot, damp, p.dt);
            SmoothRotate(rShoulder, p.targetRShoulderRot, damp, p.dt);
            SmoothRotate(lElbow, p.targetLElbowRot, damp, p.dt);
            SmoothRotate(rElbow, p.targetRElbowRot, damp, p.dt);

            p.leftGrip = Vector3.zero;
            p.rightGrip = Vector3.zero;
            p.carryWeight = 0f;
            if (p.carrying)
            {
                p.carryWeight = p.carry.UpdateGrip(this, hips.position, out p.leftGrip, out p.rightGrip);
                if (p.carryWeight > 0f)
                {
                    Vector3 leftReach = ShoulderReach(lShoulder, lElbow, p.leftGrip);
                    Vector3 rightReach = ShoulderReach(rShoulder, rElbow, p.rightGrip);
                    Vector3 reach = leftReach.sqrMagnitude > rightReach.sqrMagnitude ? leftReach : rightReach;
                    hips.position += Vector3.ClampMagnitude(reach, 0.16f * transform.lossyScale.y) * p.carryWeight;
                }
            }
            if (p.petting)
            {
                Vector3 reach = ShoulderReach(rShoulder, rElbow, p.petHand);
                hips.position += Vector3.ClampMagnitude(reach, 0.13f * transform.lossyScale.y) * p.petWeight;
            }
            else if (p.doorBodyWeight > 0.01f && _doorHandle != null)
            {
                Transform dSh = _doorReachRight ? rShoulder : lShoulder;
                Transform dElb = _doorReachRight ? rElbow : lElbow;
                Vector3 dReach = ShoulderReach(dSh, dElb, _doorHandle.position);
                hips.position += Vector3.ClampMagnitude(dReach, 0.08f * transform.lossyScale.y) * p.doorBodyWeight;
            }

            bool sportAirOrKick = _sportAnimTimer >= 0f &&
                                  (_sportAnimKind == SportAnimKind.SoccerKick ||
                                   _sportAnimKind == SportAnimKind.SoccerSteal ||
                                   _sportAnimKind == SportAnimKind.SoccerSlideTackle ||
                                   _sportAnimKind == SportAnimKind.SoccerFeint ||
                                   _sportAnimKind == SportAnimKind.GoalkeeperDive ||
                                   _sportAnimKind == SportAnimKind.BasketballJumpShot ||
                                   _sportAnimKind == SportAnimKind.BasketballPass ||
                                   _sportAnimKind == SportAnimKind.VolleyballSpike ||
                                   _sportAnimKind == SportAnimKind.VolleyballBlock ||
                                   _sportAnimKind == SportAnimKind.VolleyballDiveSave ||
                                   _sportAnimKind == SportAnimKind.VolleyballTip ||
                                   _sportAnimKind == SportAnimKind.SwimDiveStart ||
                                   _sportAnimKind == SportAnimKind.SwimFlipTurn ||
                                   _sportAnimKind == SportAnimKind.VictoryJump);
            bool tennisJumpServe = p.tennisStance && _tennisServing && p.swingTime >= -0.22f && p.swingTime <= 0.22f;

            float footPlantWeight = _knockdownTimer >= 0f ? p.knockdownFootBlend : DodgeRollFootPlantWeight();
            // Keep feet cleanly planted during jabs/hooks (zero leg-snap pop!), and smoothly blend out ONLY for the front push kick
            if (_punchTimer >= 0f && _combatMoveIndex == 2)
            {
                float kickNorm = Mathf.Clamp01(_punchTimer / KickDuration);
                float kickEnv = Mathf.Sin(kickNorm * Mathf.PI);
                footPlantWeight *= Mathf.Clamp01(1f - kickEnv * 1.45f);
            }
            // Kicks/jump shots/spikes free the legs from the gait IK. Releasing/re-engaging that IK in a single frame
            // snapped the legs from the action pose straight onto the running stride when the action ended (the
            // "stuck then pop" on every shot/pass -> run). Fade it: out fast as the action starts, back in over ~0.2 s.
            bool sportFeetFree = sportAirOrKick || tennisJumpServe;
            _sportFeetFreeBlend = Mathf.MoveTowards(_sportFeetFreeBlend, sportFeetFree ? 1f : 0f,
                p.dt * (sportFeetFree ? 20f : 5f));
            footPlantWeight *= 1f - Mathf.SmoothStep(0f, 1f, _sportFeetFreeBlend);
            if (_grounded && !_isSwimming && !_isLyingDown && _prayerStage == 0 && _vaultTimer < 0f &&
                footPlantWeight > 0.005f &&
                lAnkle != null && rAnkle != null)
            {
                bool stationaryGround = _speedMs < 0.015f && p.absYawRate < 0.25f && _turnInPlaceWeight < 0.01f;
                PlantFeet(p.strideLength, p.stance, p.runBlend, p.tennisStance, p.localTravel, p.dt,
                    footPlantWeight, p.startledStepW, p.hitStaggerW, stationaryGround);
            }
            else
            {
                _smoothedPelvisDrop = Mathf.Lerp(_smoothedPelvisDrop, 0f, 1f - Mathf.Exp(-10f * p.dt));
            }
        }

        private float _sportFeetFreeBlend;

        private void ApplyPostTransformHandIk(ref FramePose p)
        {
            ApplyPrayerHandIk(ref p);
            ApplyCarryPetVaultSwimDoorIk(ref p);
            ApplyWeaponAimPoseIk(ref p);
        }

        private void ApplyPrayerHandIk(ref FramePose p)
        {
            // Smoothly blended 2-bone IK hand placements for every Prayer (Namaz) stage so hands glide naturally between ears, abdomen, knees, carpet & thighs!
            if (_prayerStage > 0 && _prayerStage != 6 && !_isLyingDown && lShoulder != null && lElbow != null && rShoulder != null && rElbow != null)
            {
                Vector3 leftWorld = Vector3.zero;
                Vector3 rightWorld = Vector3.zero;
                Vector3 leftPole = -transform.right;
                Vector3 rightPole = transform.right;
                bool hasTargets = false;

                if (_prayerStage == 5 && head != null)
                {
                    // İftitah Tekbiri: hands raised so the thumbs reach the earlobes, palms toward the Kıble,
                    // elbows hanging down & slightly forward (not flared out to the sides)
                    float s = transform.lossyScale.y;
                    leftWorld = head.position + (-transform.right * 0.15f + transform.forward * 0.07f + transform.up * 0.06f) * s;
                    rightWorld = head.position + (transform.right * 0.15f + transform.forward * 0.07f + transform.up * 0.06f) * s;
                    leftPole = -transform.right * 0.45f - transform.up + transform.forward * 0.35f;
                    rightPole = transform.right * 0.45f - transform.up + transform.forward * 0.35f;
                    hasTargets = true;
                }
                else if (_prayerStage == 1 && spine != null)
                {
                    // Kıyam (Hanefî): hands joined just below the navel, right hand over the left wrist,
                    // forearms close to the belly with relaxed elbows at the sides
                    float s = transform.lossyScale.y;
                    leftWorld = spine.position + (transform.forward * 0.155f - transform.up * 0.035f - transform.right * 0.012f) * s;
                    rightWorld = spine.position + (transform.forward * 0.175f - transform.up * 0.02f + transform.right * 0.02f) * s;
                    leftPole = -transform.right * 0.5f - transform.up - transform.forward * 0.25f;
                    rightPole = transform.right * 0.5f - transform.up - transform.forward * 0.25f;
                    hasTargets = true;
                }
                else if (_prayerStage == 2 && lKnee != null && rKnee != null)
                {
                    // Rükû: both palms directly grasping the knees
                    leftWorld = lKnee.position + transform.forward * 0.04f + transform.up * 0.02f;
                    rightWorld = rKnee.position + transform.forward * 0.04f + transform.up * 0.02f;
                    hasTargets = true;
                }
                else if (_prayerStage == 3)
                {
                    // Secde: both palms flat on the carpet at ear level beside the head (fingers toward the Kıble),
                    // elbows lifted off the floor and held away from the sides
                    leftWorld = transform.TransformPoint(new Vector3(-0.21f, 0.04f, 0.60f));
                    rightWorld = transform.TransformPoint(new Vector3(0.21f, 0.04f, 0.60f));
                    leftPole = -transform.right + transform.up * 0.9f - transform.forward * 0.2f;
                    rightPole = transform.right + transform.up * 0.9f - transform.forward * 0.2f;
                    hasTargets = true;
                }
                else if (_prayerStage == 4 && lKnee != null && rKnee != null)
                {
                    // Oturuş / Tahiyyat & Selam: both palms resting cleanly on thighs just behind knees
                    leftWorld = lKnee.position - transform.forward * 0.09f + transform.up * 0.085f;
                    rightWorld = rKnee.position - transform.forward * 0.09f + transform.up * 0.085f;
                    hasTargets = true;
                }

                if (hasTargets)
                {
                    Vector3 targetL = transform.InverseTransformPoint(leftWorld);
                    Vector3 targetR = transform.InverseTransformPoint(rightWorld);
                    if (!_prayerHandsInit)
                    {
                        _prayerLeftHandLocal = targetL;
                        _prayerRightHandLocal = targetR;
                        _prayerHandsInit = true;
                    }
                    else
                    {
                        float hBlend = 1f - Mathf.Exp(-8.5f * p.dt);
                        _prayerLeftHandLocal = Vector3.Lerp(_prayerLeftHandLocal, targetL, hBlend);
                        _prayerRightHandLocal = Vector3.Lerp(_prayerRightHandLocal, targetR, hBlend);
                    }
                    _prayerHandFade = Mathf.MoveTowards(_prayerHandFade, 1f, p.dt * 6f);
                    AimHand(lShoulder, lElbow, transform.TransformPoint(_prayerLeftHandLocal), leftPole, _prayerHandFade);
                    AimHand(rShoulder, rElbow, transform.TransformPoint(_prayerRightHandLocal), rightPole, _prayerHandFade);
                }
            }
            else if (_prayerHandFade > 0.005f && _prayerHandsInit && !_isLyingDown && lShoulder != null && lElbow != null && rShoulder != null && rElbow != null)
            {
                _prayerHandFade = Mathf.MoveTowards(_prayerHandFade, 0f, p.dt * 4.2f);
                if (_prayerHandFade > 0.005f)
                {
                    AimHand(lShoulder, lElbow, transform.TransformPoint(_prayerLeftHandLocal), -transform.right, _prayerHandFade);
                    AimHand(rShoulder, rElbow, transform.TransformPoint(_prayerRightHandLocal), transform.right, _prayerHandFade);
                }
                else
                {
                    _prayerHandsInit = false;
                }
            }
        }

        private void ApplyCarryPetVaultSwimDoorIk(ref FramePose p)
        {
            if (p.carryWeight > 0f)
            {
                AimHand(lShoulder, lElbow, p.leftGrip, -transform.right, p.carryWeight);
                AimHand(rShoulder, rElbow, p.rightGrip, transform.right, p.carryWeight);
            }
            else if (_carryReleaseTimer >= 0f)
            {
                float relW = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_carryReleaseTimer / CarryReleaseFadeDuration));
                if (relW > 0.005f)
                {
                    AimHand(lShoulder, lElbow, _carryReleaseLeft, -transform.right, relW);
                    AimHand(rShoulder, rElbow, _carryReleaseRight, transform.right, relW);
                }
            }
            else if (_carryThrowTimer >= 0f)
            {
                float fNorm = Mathf.Clamp01(_carryThrowTimer / CarryThrowFollowDuration);
                float arc = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fNorm / 0.35f));
                float fW = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((fNorm - 0.14f) / 0.86f));
                if (fW > 0.005f)
                {
                    Vector3 followOff = new Vector3(0f, 0.08f * arc, 0.15f * arc);
                    AimHand(lShoulder, lElbow, transform.TransformPoint(_carryThrowLeftLocal + followOff), -transform.right, fW);
                    AimHand(rShoulder, rElbow, transform.TransformPoint(_carryThrowRightLocal + followOff), transform.right, fW);
                }
            }
            if (p.petting)
            {
                AimHand(rShoulder, rElbow, p.petHand, transform.right, p.petWeight);
                if (lKnee != null)
                    AimHand(lShoulder, lElbow, lKnee.position + transform.up * 0.09f - transform.right * 0.03f,
                        -transform.right, p.petWeight);
            }
            else if (_petFadeBlend > 0.005f)
            {
                AimHand(rShoulder, rElbow, _lastPetHandWorld, transform.right, _petFadeBlend);
                if (lKnee != null)
                    AimHand(lShoulder, lElbow, lKnee.position + transform.up * 0.09f - transform.right * 0.03f,
                        -transform.right, _petFadeBlend);
            }
            if (_vaultTimer >= 0f && _vaultSupport.HasValue && rShoulder != null)
            {
                Vector3 palm = _vaultSupport.Value + transform.right * 0.12f;
                float time = _vaultTimer / VaultDuration;
                float plant = Mathf.SmoothStep(0f, 1f, (time - 0.13f) / 0.15f) *
                    (1f - Mathf.SmoothStep(0f, 1f, (time - 0.50f) / 0.18f));
                float reachable = 1f - Mathf.InverseLerp(0.51f, 0.74f, Vector3.Distance(rShoulder.position, palm));
                AimHand(rShoulder, rElbow, palm, transform.right, plant * reachable);
            }
            if (_diving) AimDiver();
            else if (_isSwimming && !_swimBreaststroke)
            {
                float strokeBlend = Mathf.SmoothStep(0f, 1f, _swimSpeed / 1.70f);
                AimHand(lShoulder, lElbow, SwimHand(-1f, _swimPhase), -transform.right, strokeBlend);
                AimHand(rShoulder, rElbow, SwimHand(1f, _swimPhase + Mathf.PI), transform.right, strokeBlend);
            }
            else if (!p.carrying && !p.petting && !p.tennisStance && !_isLyingDown && _doorHandle != null && _grounded)
            {
                float elapsed = Time.time - _doorReachStarted;
                Transform reachSh = _doorReachRight ? rShoulder : lShoulder;
                Transform reachElb = _doorReachRight ? rElbow : lElbow;
                float doorScaleY = transform.lossyScale.y;
                float reachFade = reachSh != null
                    ? (1f - Mathf.InverseLerp(0.68f * doorScaleY, 1.18f * doorScaleY, Vector3.Distance(reachSh.position, _doorHandle.position)))
                    : 1f;
                float weight = p.doorBodyWeight * reachFade;
                if (weight > 0.005f)
                {
                    AimHand(reachSh, reachElb, _doorHandle.position, transform.right * (_doorReachRight ? 1f : -1f), weight);
                    Grip?.Hold(!_doorReachRight, HandHold.Fingers(0.018f));
                }
                if (elapsed >= _doorReachDuration) _doorHandle = null;
            }

            if (p.tennisStance) ApplyTennisRacketPose(p.swingTime);

            // Shop shelf IK reach & drink/eat mouth-target IK overlay
            if (!p.carrying && !p.petting && _carryReleaseTimer < 0f && _carryThrowTimer < 0f &&
                !p.tennisStance && !_isSwimming && !_isLyingDown && rShoulder != null && rElbow != null)
            {
                if (_hasShelfReach && _shelfReachWeight > 0.01f)
                {
                    AimHand(rShoulder, rElbow, _shelfReachWorldPos, transform.right, _shelfReachWeight);
                    Grip?.Hold(false, HandHold.Fingers(0.042f));
                }
                else if (_consumeMode > 0 && _consumeWeight > 0.01f && head != null)
                {
                    float phase = Mathf.Clamp01(_consumeCyclePhase);
                    Vector3 holdPos = head.position + transform.forward * 0.28f + transform.right * 0.14f - transform.up * 0.24f;
                    Vector3 mouthPos = _consumeMode == 1
                        ? head.position + transform.forward * 0.17f + transform.right * 0.03f - transform.up * 0.01f
                        : head.position + transform.forward * 0.19f + transform.right * 0.04f - transform.up * 0.06f;
                    Vector3 handTarget = Vector3.Lerp(holdPos, mouthPos, phase);
                    AimHand(rShoulder, rElbow, handTarget, transform.right, _consumeWeight);
                }
            }

            // Dual-hand physical interaction IK overlay (washing face/hands, abdest, typing, ATM, remote, etc.)
            if (!p.carrying && !p.petting && _carryReleaseTimer < 0f && _carryThrowTimer < 0f &&
                !p.tennisStance && !_isSwimming && !_isLyingDown && _hasDualAction)
            {
                if (_dualLeftWeight > 0.01f && lShoulder != null && lElbow != null)
                {
                    AimHand(lShoulder, lElbow, _dualLeftTarget, -transform.right, _dualLeftWeight);
                }
                if (_dualRightWeight > 0.01f && rShoulder != null && rElbow != null)
                {
                    AimHand(rShoulder, rElbow, _dualRightTarget, transform.right, _dualRightWeight);
                }
            }
        }

        private void ApplyWeaponAimPoseIk(ref FramePose p)
        {
            // Shooting Range two-handed sporting firearm stance (smooth raise/lower, weapon switch blend, pump/bolt/reload hand sync)
            float weaponAimTarget = _weaponAimActive ? 1f : 0f;
            _weaponAimBlend = Mathf.Lerp(_weaponAimBlend, weaponAimTarget, 1f - Mathf.Exp(-14f * p.dt));
            if (_weaponAimBlend < 0.004f && !_weaponAimActive) _weaponAimBlend = 0f;
            _weaponLongGunBlend = Mathf.Lerp(_weaponLongGunBlend, _weaponIsLongGun ? 1f : 0f, 1f - Mathf.Exp(-11f * p.dt));

            if (_weaponAimBlend > 0.005f && rShoulder != null && rElbow != null && lShoulder != null && lElbow != null)
            {
                float longW = _weaponLongGunBlend;
                float reloadDip = _weaponReloadPhase > 0.005f ? Mathf.Sin(_weaponReloadPhase * Mathf.PI) : 0f;
                float kickPitch = _weaponRecoilKick * Mathf.Lerp(14.0f, 9.5f, longW);
                float raiseDrop = (1f - _weaponAimBlend) * 24f;
                Quaternion aimRot = transform.rotation * Quaternion.Euler(
                    _weaponAimPitchDeg - kickPitch + reloadDip * 18f + raiseDrop,
                    0f,
                    reloadDip * -14f);
                Vector3 aimFwd = aimRot * Vector3.forward;
                Vector3 aimRight = aimRot * Vector3.right;
                Vector3 aimUp = aimRot * Vector3.up;

                if (spine != null)
                {
                    Quaternion aimSpine = Quaternion.Euler(
                        4f - _weaponRecoilKick * 3.5f,
                        Mathf.Lerp(-6f, -14f, longW),
                        0f);
                    spine.localRotation = Quaternion.Slerp(spine.localRotation, aimSpine, _weaponAimBlend);
                }
                if (head != null)
                {
                    Quaternion aimHead = Quaternion.Euler(
                        Mathf.Clamp(_weaponAimPitchDeg * 0.55f, -24f, 24f),
                        Mathf.Lerp(6f, 14f, longW),
                        Mathf.Lerp(0f, 5f, longW));
                    head.localRotation = Quaternion.Slerp(head.localRotation, aimHead, _weaponAimBlend);
                }

                Vector3 rPistol = rShoulder.position
                    + aimFwd * (0.42f - _weaponRecoilKick * 0.055f)
                    - aimRight * 0.11f
                    + aimUp * (0.045f + _weaponRecoilKick * 0.025f);
                Vector3 rLong = rShoulder.position
                    + aimFwd * (0.27f - _weaponRecoilKick * 0.050f)
                    - aimRight * 0.03f
                    - aimUp * (0.015f - _weaponRecoilKick * 0.018f);
                Vector3 rBase = Vector3.Lerp(rPistol, rLong, longW);
                rBase -= aimUp * (reloadDip * 0.12f + (1f - _weaponAimBlend) * 0.16f);

                Vector3 lPistol = rBase - aimFwd * 0.018f - aimRight * 0.028f - aimUp * 0.025f;
                Vector3 lLong = rBase + aimFwd * 0.31f - aimRight * 0.025f + aimUp * 0.015f;
                Vector3 lTarget = Vector3.Lerp(lPistol, lLong, longW);
                Vector3 rHandTarget = rBase;

                if (_weaponReloadPhase > 0.02f)
                {
                    if (_weaponReloadStyle == 1)
                    {
                        // Shotgun shell-by-shell feed: 3 rhythmic dips from hip shell pouch into underside loading port
                        float shellPhase = Mathf.Repeat(_weaponReloadPhase * 3f, 1f);
                        float shellDip = Mathf.Sin(shellPhase * Mathf.PI);
                        lTarget = rBase + aimFwd * 0.14f - aimUp * (0.045f + shellDip * 0.28f) - aimRight * (0.03f + shellDip * 0.10f);
                    }
                    else if (_weaponReloadStyle == 2)
                    {
                        // Sniper reload: 0..0.72 mag swap with left hand, 0.72..1.0 right hand racks bolt cleanly
                        if (_weaponReloadPhase < 0.72f)
                        {
                            float magNorm = _weaponReloadPhase / 0.72f;
                            float pouchPull = Mathf.Sin(Mathf.Clamp01(magNorm * 1.35f) * Mathf.PI);
                            lTarget = rBase + aimFwd * 0.14f - aimUp * (0.06f + pouchPull * 0.32f) - aimRight * (0.04f + pouchPull * 0.08f);
                        }
                        else
                        {
                            float boltCycle = Mathf.Clamp01((_weaponReloadPhase - 0.72f) / 0.28f);
                            float liftW = Mathf.Sin(boltCycle * Mathf.PI);
                            float pullBack = Mathf.Sin(Mathf.Clamp01((boltCycle - 0.15f) / 0.70f) * Mathf.PI);
                            rHandTarget = rBase + aimUp * (0.065f * liftW) + aimRight * (0.06f * liftW) + aimFwd * (0.055f - 0.075f * pullBack);
                        }
                    }
                    else
                    {
                        // Pistol / Carbine mag swap: left hand drops to belt pouch then seats magazine into magwell
                        float pouchPull = Mathf.Sin(Mathf.Clamp01(_weaponReloadPhase * 1.45f) * Mathf.PI);
                        lTarget = rBase + aimFwd * Mathf.Lerp(0.01f, 0.12f, longW)
                            - aimUp * (0.06f + pouchPull * 0.34f)
                            - aimRight * (0.04f + pouchPull * 0.08f);
                    }
                }
                else if (_weaponActionKind == 1 && _weaponActionPhase > 0.005f)
                {
                    // Shotgun pump cycle: left hand tracks forend pump slider back and forward cleanly
                    float pumpBack = Mathf.Sin(_weaponActionPhase * Mathf.PI);
                    lTarget -= aimFwd * (pumpBack * 0.095f);
                }
                else if (_weaponActionKind == 2 && _weaponActionPhase > 0.005f)
                {
                    // Sniper bolt cycle: right hand lifts off grip to bolt handle, pulls back, pushes forward & locks
                    float liftW = Mathf.Sin(_weaponActionPhase * Mathf.PI);
                    float pullBack = Mathf.Sin(Mathf.Clamp01((_weaponActionPhase - 0.15f) / 0.70f) * Mathf.PI);
                    rHandTarget = rBase + aimUp * (0.065f * liftW) + aimRight * (0.06f * liftW) + aimFwd * (0.055f - 0.075f * pullBack);
                }

                AimHand(rShoulder, rElbow, rHandTarget, transform.right * 0.75f - Vector3.up * 0.55f, _weaponAimBlend);
                AimHand(lShoulder, lElbow, lTarget, -transform.right * 0.75f - Vector3.up * 0.55f, _weaponAimBlend);

                WeaponGripWorldPos = rBase;
                WeaponGripWorldRot = aimRot;
            }
        }
    }
}
