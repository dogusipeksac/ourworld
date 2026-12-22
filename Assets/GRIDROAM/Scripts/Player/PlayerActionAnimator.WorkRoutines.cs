using System;
using System.Collections;
using OurWorld.CameraSystem;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Player
{
    public partial class PlayerActionAnimator
    {
        private IEnumerator RunPaintHouseWall(PlayerModeController mode, ProceduralHumanoid hum, Transform target, Action triggerClimax)
        {
            const float total = 2.05f;
            float t = 0f;
            bool dipSoundPlayed = false;
            bool stroke1Played = false;
            bool stroke2Played = false;

            Transform tr = _foot.transform;
            Color paintCol = _activeCustomTint;
            paintCol.a = 1f;

            _groundProp = SpawnPaintBucketProp(tr.position + tr.forward * 0.42f + tr.right * 0.24f, paintCol);
            _heldProp = SpawnPaintRollerProp(hum.RightForearm, paintCol);
            _heldPropLocalRot = Quaternion.Euler(-38f, 0f, 0f);

            while (t < total)
            {
                if (ShouldAbort(mode)) yield break;
                t += Time.deltaTime;
                float norm = Mathf.Clamp01(t / total);
                float blend = EdgeBlend(norm, 0.08f, 0.90f);

                Vector3 fwd = tr.forward;
                Vector3 right = tr.right;
                Vector3 basePos = tr.position;
                Vector3 bucketPos = basePos + fwd * 0.42f + right * 0.24f + Vector3.up * 0.29f;

                Vector3 leftTarget;
                Vector3 rightTarget;
                float spineLean;
                float headPitch;
                float kneel = 0f;

                if (t < 0.48f)
                {
                    // Phase 1: Kneel slightly & dip the roller into the tinted paint bucket
                    float dipU = Mathf.Sin(Mathf.Clamp01(t / 0.48f) * Mathf.PI);
                    kneel = dipU * 0.45f * blend;
                    Vector3 dippedGrip = bucketPos - tr.rotation * Quaternion.Euler(74f, 0f, 0f) * Vector3.forward * 0.39f;
                    rightTarget = Vector3.Lerp(basePos + fwd * 0.36f + right * 0.12f + Vector3.up * 0.96f, dippedGrip, dipU);
                    leftTarget = basePos + fwd * 0.28f - right * 0.20f + Vector3.up * Mathf.Lerp(0.95f, 0.68f, dipU);
                    spineLean = Mathf.Lerp(10f, 32f, dipU) * blend;
                    headPitch = Mathf.Lerp(8f, 28f, dipU) * blend;
                    hum.SetLookAtPoint(true, bucketPos);
                    _heldPropLocalRot = Quaternion.Euler(Mathf.Lerp(-12f, 74f, dipU), 0f, 0f);

                    if (!dipSoundPlayed && t >= 0.23f)
                    {
                        dipSoundPlayed = true;
                        GameFeelAudio.PlayWaterSplash();
                        GameFeelAudio.SpawnBurst(bucketPos + Vector3.up * 0.05f, paintCol, count: 6, spread: 0.22f);
                    }
                }
                else
                {
                    // Phase 2: Two full vertical paint-roller strokes up and down the facade!
                    float rollTime = t - 0.48f;
                    float rollNorm = Mathf.Clamp01(rollTime / (total - 0.48f));
                    float strokeWave = Mathf.Sin(rollNorm * Mathf.PI * 2f - Mathf.PI * 0.5f) * 0.5f + 0.5f;
                    float lateralShift = Mathf.SmoothStep(-0.10f, 0.12f, (rollNorm - 0.4f) / 0.2f);
                    float wallY = Mathf.Lerp(0.92f, 1.72f, strokeWave);

                    Vector3 wallRollerPt = basePos + fwd * 0.74f + right * (0.10f + lateralShift) + Vector3.up * wallY;
                    _heldPropLocalRot = Quaternion.Euler(Mathf.Lerp(-12f, -52f, strokeWave), 0f, 0f);
                    Vector3 shaft = tr.rotation * _heldPropLocalRot * Vector3.forward;
                    float engage = Mathf.SmoothStep(0f, 1f, rollTime / 0.08f);
                    rightTarget = Vector3.Lerp(basePos + fwd * 0.36f + right * 0.12f + Vector3.up * 0.96f,
                        wallRollerPt - shaft * 0.39f, engage);
                    leftTarget = Vector3.Lerp(basePos + fwd * 0.28f - right * 0.20f + Vector3.up * 0.95f,
                        rightTarget + shaft * 0.11f, engage);
                    spineLean = Mathf.Lerp(14f, -4f, strokeWave) * blend;
                    headPitch = Mathf.Lerp(12f, -16f, strokeWave) * blend;
                    hum.SetLookAtPoint(true, wallRollerPt);

                    if (!stroke1Played && t >= 0.56f)
                    {
                        stroke1Played = true;
                        GameFeelAudio.PlayPaintRollerStroke();
                        GameFeelAudio.SpawnBurst(wallRollerPt, paintCol, count: 9, spread: 0.34f);
                        triggerClimax();
                    }
                    if (!stroke2Played && t >= 1.28f)
                    {
                        stroke2Played = true;
                        GameFeelAudio.PlayPaintRollerStroke();
                        GameFeelAudio.SpawnBurst(wallRollerPt, paintCol, count: 10, spread: 0.38f);
                    }
                }

                hum.SetKneel(kneel);
                hum.SetDualHandAction(true, leftTarget, rightTarget, blend, blend, spineLean, headPitch, 0.02f * blend);
                yield return null;
            }
        }

        private IEnumerator RunDeliverDoorstep(PlayerModeController mode, ProceduralHumanoid hum, Transform target, Action triggerClimax)
        {
            const float total = 1.38f;
            float t = 0f;
            bool bellPlayed = false;
            bool handedOff = false;

            Transform tr = _foot.transform;
            _heldLeftProp = SpawnThermalPizzaBoxProp(hum.LeftForearm);
            _leftGrip = new Vector3(0f, -0.028f, 0.04f);
            _heldLeftPropLocalRot = Quaternion.Euler(0f, 0f, 0f);

            while (t < total)
            {
                if (ShouldAbort(mode)) yield break;
                t += Time.deltaTime;
                float norm = Mathf.Clamp01(t / total);
                float blend = EdgeBlend(norm, 0.10f, 0.88f);

                Vector3 fwd = tr.forward;
                Vector3 right = tr.right;
                Vector3 basePos = tr.position;

                Vector3 leftTarget;
                Vector3 rightTarget;
                float spineLean;
                float headPitch;

                if (t < 0.52f)
                {
                    // Phase 1: Press apartment doorbell with right hand while balancing warm pizza box on left palm
                    float press = Mathf.Sin(Mathf.Clamp01(t / 0.52f) * Mathf.PI);
                    Vector3 bellPos = basePos + fwd * (0.44f + press * 0.16f) + right * 0.20f + Vector3.up * 1.34f;
                    rightTarget = bellPos;
                    leftTarget = basePos + fwd * 0.36f - right * 0.16f + Vector3.up * 1.06f;
                    spineLean = 8f * blend;
                    headPitch = 4f * blend;
                    hum.SetLookAtPoint(true, bellPos);

                    if (!bellPlayed && t >= 0.20f)
                    {
                        bellPlayed = true;
                        GameFeelAudio.PlayDoorbellChime();
                    }
                }
                else
                {
                    // Phase 2: Present warm box forward with both hands for realistic handoff
                    float give = Mathf.Sin(Mathf.Clamp01((t - 0.52f) / 0.86f) * Mathf.PI);
                    Vector3 boxCenter = basePos + fwd * Mathf.Lerp(0.38f, 0.62f, give) + Vector3.up * Mathf.Lerp(1.06f, 1.14f, give);
                    _twoHandSupport = Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.21f);
                    _leftGrip = Vector3.Lerp(new Vector3(0f, -0.028f, 0.04f), new Vector3(0.10f, -0.028f, 0.08f), _twoHandSupport);
                    leftTarget = boxCenter - right * 0.14f;
                    rightTarget = Vector3.Lerp(basePos + fwd * 0.44f + right * 0.20f + Vector3.up * 1.34f,
                        boxCenter + right * 0.14f, _twoHandSupport);
                    spineLean = Mathf.Lerp(8f, 15f, give) * blend;
                    headPitch = Mathf.Lerp(4f, 8f, give) * blend;
                    hum.SetLookAtPoint(true, basePos + fwd * 1.2f + Vector3.up * 1.52f);

                    if (!handedOff && t >= 0.92f)
                    {
                        handedOff = true;
                        if (_heldLeftProp != null)
                        {
                            Destroy(_heldLeftProp);
                            _heldLeftProp = null;
                        }
                        triggerClimax();
                    }
                }

                hum.SetDualHandAction(true, leftTarget, rightTarget, blend, blend, spineLean, headPitch, 0.015f * blend);
                yield return null;
            }
        }

        private IEnumerator RunLoadHeavyCargo(PlayerModeController mode, ProceduralHumanoid hum, Transform target, Action triggerClimax)
        {
            const float total = 1.42f;
            float t = 0f;
            bool grabbed = false;
            bool heaved = false;

            Transform tr = _foot.transform;
            ThirdPersonCameraRig cam = FindAnyObjectByType<ThirdPersonCameraRig>();

            while (t < total)
            {
                if (ShouldAbort(mode)) yield break;
                t += Time.deltaTime;
                float norm = Mathf.Clamp01(t / total);
                float blend = EdgeBlend(norm, 0.09f, 0.88f);

                Vector3 fwd = tr.forward;
                Vector3 right = tr.right;
                Vector3 basePos = tr.position;

                Vector3 groundGrab = basePos + fwd * 0.46f + Vector3.up * 0.36f;
                Vector3 chestHold = basePos + fwd * 0.40f + Vector3.up * 1.04f;

                float kneel;
                Vector3 boxPos;
                float spineLean;
                float headPitch;

                if (t < 0.52f)
                {
                    // Phase 1: Squat down & grip both sides of the crate
                    float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.46f));
                    kneel = down * 0.72f * blend;
                    boxPos = Vector3.Lerp(chestHold, groundGrab, down);
                    spineLean = Mathf.Lerp(8f, 34f, down) * blend;
                    headPitch = Mathf.Lerp(6f, 26f, down) * blend;
                    hum.SetLookAtPoint(true, groundGrab);

                    if (!grabbed && t >= 0.44f)
                    {
                        grabbed = true;
                        _heldLeftProp = SpawnCargoCrateProp(hum.LeftForearm);
                        _twoHandSupport = 1f;
                        _leftGrip = new Vector3(0.16f, 0.06f, 0.06f);
                        _heldLeftPropLocalRot = Quaternion.identity;
                        GameFeelAudio.PlayHeavyCrateThud();
                        VisualEffectsManager.SpawnFootDust(basePos + fwd * 0.42f, heavyLanding: false);
                        triggerClimax();
                    }
                }
                else
                {
                    // Phase 2: Drive through the legs & heave the heavy crate up to chest/trunk level
                    float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.52f) / 0.62f));
                    kneel = Mathf.Lerp(0.72f, 0f, lift) * blend;
                    boxPos = Vector3.Lerp(groundGrab, chestHold, lift);
                    spineLean = Mathf.Lerp(34f, -6f, lift) * blend;
                    headPitch = Mathf.Lerp(26f, 6f, lift) * blend;
                    hum.SetLookAtPoint(true, basePos + fwd * 1.1f + Vector3.up * 1.18f);

                    if (!heaved && t >= 0.96f)
                    {
                        heaved = true;
                        cam?.AddLandingDip(0.28f);
                    }
                }

                Vector3 leftTarget = boxPos - right * 0.23f;
                Vector3 rightTarget = boxPos + right * 0.23f;
                hum.SetKneel(kneel);
                hum.SetDualHandAction(true, leftTarget, rightTarget, blend, blend, spineLean, headPitch, 0.025f * blend);
                yield return null;
            }
        }

        private IEnumerator RunQuickGrabLitter(PlayerModeController mode, ProceduralHumanoid hum, Transform target, Action triggerClimax)
        {
            const float total = 0.48f;
            float t = 0f;
            bool pinched = false;

            _heldProp = SpawnLitterTongsProp(hum.RightForearm);
            _heldLeftProp = SpawnTrashSackProp(hum.LeftForearm);
            _leftGrip = new Vector3(0f, -0.03f, 0.02f);
            _heldPropLocalRot = Quaternion.Euler(28f, 0f, 0f);
            _heldLeftPropLocalRot = Quaternion.identity;

            Vector3 initialTrashWorld = target != null
                ? target.position + Vector3.up * 0.16f
                : _foot.transform.position + _foot.transform.forward * 0.55f + Vector3.up * 0.22f;

            while (t < total)
            {
                if (ShouldAbort(mode)) yield break;
                t += Time.deltaTime;
                float norm = Mathf.Clamp01(t / total);
                float blend = EdgeBlend(norm, 0.14f, 0.82f);

                Transform tr = _foot.transform;
                Vector3 fwd = tr.forward;
                Vector3 right = tr.right;
                Vector3 basePos = tr.position;

                Vector3 bagMouth = basePos + fwd * 0.30f - right * 0.24f + Vector3.up * 0.86f;
                Vector3 reachPt = basePos + fwd * 0.52f + right * 0.18f + Vector3.up * 0.36f;
                if ((initialTrashWorld - basePos).sqrMagnitude < 2.2f)
                {
                    reachPt = Vector3.Lerp(reachPt, initialTrashWorld, 0.45f);
                }

                // Move the claw tips, not the wrist, through the pickup point.
                float pinch = Mathf.SmoothStep(0f, 1f, norm / 0.42f);
                float drop = Mathf.SmoothStep(0f, 1f, (norm - 0.48f) / 0.34f);
                float dip = pinch * (1f - drop);
                _heldPropLocalRot = Quaternion.Euler(Mathf.Lerp(28f, 72f, pinch) - 25f * drop, -62f * drop, 0f);
                Vector3 tip = Vector3.Lerp(reachPt, bagMouth + Vector3.up * 0.08f, drop);
                Vector3 rightTarget = Vector3.Lerp(basePos + fwd * 0.36f + right * 0.22f + Vector3.up * 0.92f,
                    tip - tr.rotation * _heldPropLocalRot * Vector3.forward * 0.46f, pinch);
                if (!pinched && norm >= 0.42f)
                {
                    pinched = true;
                    GameFeelAudio.PlayTrashBagRustle();
                    triggerClimax();
                }

                hum.SetDualHandAction(true, bagMouth, rightTarget, blend * 0.85f, blend, 18f * dip * blend, 16f * dip * blend, 0.015f * blend);
                yield return null;
            }
        }

        private IEnumerator RunGarageMechanicWork(PlayerModeController mode, ProceduralHumanoid hum, Transform target, Action triggerClimax)
        {
            const float total = 1.65f;
            float t = 0f;
            bool burst1 = false;
            bool burst2 = false;

            Transform tr = _foot.transform;
            ThirdPersonCameraRig cam = FindAnyObjectByType<ThirdPersonCameraRig>();
            _heldProp = SpawnImpactWrenchProp(hum.RightForearm);
            _rightGrip = new Vector3(0f, -0.04f, 0.02f);
            _heldPropLocalRot = Quaternion.identity;

            while (t < total)
            {
                if (ShouldAbort(mode)) yield break;
                t += Time.deltaTime;
                float norm = Mathf.Clamp01(t / total);
                float blend = EdgeBlend(norm, 0.10f, 0.88f);

                Vector3 fwd = tr.forward;
                Vector3 right = tr.right;
                Vector3 basePos = tr.position;

                float boltOffset = Mathf.SmoothStep(-0.10f, 0.12f, (t - 0.62f) / 0.34f);
                float vib = ((t > 0.28f && t < 0.62f) || (t > 0.96f && t < 1.32f))
                    ? Mathf.Sin(t * 68f) * 0.018f
                    : 0f;

                Vector3 workPt = basePos + fwd * (0.56f + vib) + right * (0.06f + boltOffset) + Vector3.up * (1.02f + vib * 0.5f);
                Vector3 bracePt = basePos + fwd * 0.46f - right * 0.18f + Vector3.up * 1.10f;
                Vector3 socket = workPt + fwd * 0.14f;
                workPt = socket - tr.rotation * (new Vector3(0f, 0.04f, 0.215f) - _rightGrip);
                hum.SetLookAtPoint(true, socket);

                if (!burst1 && t >= 0.30f)
                {
                    burst1 = true;
                    GameFeelAudio.PlayImpactWrenchBurst();
                    VisualEffectsManager.SpawnCombatImpact(socket, -fwd + Vector3.up * 0.4f, heavy: false, new Color(1.0f, 0.78f, 0.24f));
                    cam?.AddFovImpulse(0.85f);
                }
                if (!burst2 && t >= 0.98f)
                {
                    burst2 = true;
                    GameFeelAudio.PlayImpactWrenchBurst();
                    VisualEffectsManager.SpawnCombatImpact(socket, -fwd + Vector3.up * 0.4f, heavy: false, new Color(1.0f, 0.84f, 0.32f));
                    cam?.AddFovImpulse(0.95f);
                    triggerClimax();
                }

                hum.SetDualHandAction(true, bracePt, workPt, blend * 0.85f, blend, 20f * blend, 14f * blend, 0.02f * blend);
                yield return null;
            }
        }

        // =====================================================================
        // REALISTIC HANDHELD & GROUND WORK PROPS
        // =====================================================================
        private static GameObject SpawnPaintBucketProp(Vector3 worldPos, Color paintCol)
        {
            GameObject root = new GameObject("TempPaintBucket");
            root.transform.position = worldPos;
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material bucketWhite = MakeSimpleMat(urpLit, new Color(0.92f, 0.93f, 0.95f), 0.55f, 0.05f);
            Material steel = MakeSimpleMat(urpLit, new Color(0.76f, 0.80f, 0.84f), 0.78f, 0.85f);
            Material paintMat = MakeSimpleMat(urpLit, paintCol, 0.68f, 0.0f);

            CreatePropPart("BucketBody", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.16f, 0f), new Vector3(0.28f, 0.16f, 0.28f), bucketWhite);
            CreatePropPart("BucketRim", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.315f, 0f), new Vector3(0.305f, 0.015f, 0.305f), steel);
            CreatePropPart("PaintLiquid", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.285f, 0f), new Vector3(0.258f, 0.012f, 0.258f), paintMat);
            CreatePropPart("ColorBand", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.21f, 0f), new Vector3(0.286f, 0.035f, 0.286f), paintMat);
            return root;
        }

        private static GameObject SpawnPaintRollerProp(Transform rightForearm, Color paintCol)
        {
            if (rightForearm == null) return null;
            GameObject root = new GameObject("HeldPaintRoller");
            root.transform.position = rightForearm.TransformPoint(new Vector3(0f, -0.305f, 0f));
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material gripMat = MakeSimpleMat(urpLit, new Color(0.86f, 0.32f, 0.14f), 0.38f, 0.05f);
            Material rodMat = MakeSimpleMat(urpLit, new Color(0.78f, 0.82f, 0.86f), 0.82f, 0.88f);
            Material rollerMat = MakeSimpleMat(urpLit, paintCol, 0.45f, 0.0f);

            CreatePropPart("Grip", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0f, 0.04f), new Vector3(0.036f, 0.095f, 0.036f), gripMat, Quaternion.Euler(90f, 0f, 0f));
            CreatePropPart("SteelRod", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0f, 0.24f), new Vector3(0.016f, 0.14f, 0.016f), rodMat, Quaternion.Euler(90f, 0f, 0f));
            CreatePropPart("RollerSleeve", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0f, 0.39f), new Vector3(0.068f, 0.125f, 0.068f), rollerMat, Quaternion.Euler(0f, 0f, 90f));
            return root;
        }

        private static GameObject SpawnThermalPizzaBoxProp(Transform leftForearm)
        {
            if (leftForearm == null) return null;
            GameObject root = new GameObject("HeldThermalPizzaBox");
            root.transform.position = leftForearm.TransformPoint(new Vector3(0f, -0.305f, 0f));
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material craftBox = MakeSimpleMat(urpLit, new Color(0.92f, 0.82f, 0.66f), 0.22f, 0.0f);
            Material redStripe = MakeSimpleMat(urpLit, new Color(0.82f, 0.18f, 0.15f), 0.35f, 0.0f);

            CreatePropPart("BoxBottom", PrimitiveType.Cube, root.transform,
                new Vector3(0.10f, 0.025f, 0.08f), new Vector3(0.36f, 0.052f, 0.36f), craftBox);
            CreatePropPart("BoxStripe", PrimitiveType.Cube, root.transform,
                new Vector3(0.10f, 0.053f, 0.08f), new Vector3(0.28f, 0.008f, 0.12f), redStripe);
            return root;
        }

        private static GameObject SpawnCargoCrateProp(Transform leftForearm)
        {
            if (leftForearm == null) return null;
            GameObject root = new GameObject("HeldCargoCrate");
            root.transform.position = leftForearm.TransformPoint(new Vector3(0f, -0.305f, 0f));
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material wood = MakeSimpleMat(urpLit, new Color(0.68f, 0.48f, 0.26f), 0.24f, 0.02f);
            Material strap = MakeSimpleMat(urpLit, new Color(0.16f, 0.46f, 0.72f), 0.42f, 0.10f);

            CreatePropPart("CrateBody", PrimitiveType.Cube, root.transform,
                new Vector3(0.16f, 0.06f, 0.06f), new Vector3(0.42f, 0.26f, 0.32f), wood);
            CreatePropPart("StrapA", PrimitiveType.Cube, root.transform,
                new Vector3(0.06f, 0.06f, 0.06f), new Vector3(0.032f, 0.27f, 0.33f), strap);
            CreatePropPart("StrapB", PrimitiveType.Cube, root.transform,
                new Vector3(0.26f, 0.06f, 0.06f), new Vector3(0.032f, 0.27f, 0.33f), strap);
            return root;
        }

        private static GameObject SpawnLitterTongsProp(Transform rightForearm)
        {
            if (rightForearm == null) return null;
            GameObject root = new GameObject("HeldLitterTongs");
            root.transform.position = rightForearm.TransformPoint(new Vector3(0f, -0.305f, 0f));
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material alum = MakeSimpleMat(urpLit, new Color(0.80f, 0.84f, 0.88f), 0.82f, 0.88f);
            Material orange = MakeSimpleMat(urpLit, new Color(0.94f, 0.46f, 0.12f), 0.42f, 0.05f);

            CreatePropPart("Handle", PrimitiveType.Cube, root.transform,
                new Vector3(0f, 0f, 0.02f), new Vector3(0.032f, 0.065f, 0.10f), orange);
            CreatePropPart("Shaft", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0f, 0.24f), new Vector3(0.016f, 0.19f, 0.016f), alum, Quaternion.Euler(90f, 0f, 0f));
            CreatePropPart("ClawL", PrimitiveType.Cube, root.transform,
                new Vector3(-0.028f, 0f, 0.44f), new Vector3(0.016f, 0.024f, 0.075f), orange, Quaternion.Euler(0f, -12f, 0f));
            CreatePropPart("ClawR", PrimitiveType.Cube, root.transform,
                new Vector3( 0.028f, 0f, 0.44f), new Vector3(0.016f, 0.024f, 0.075f), orange, Quaternion.Euler(0f,  12f, 0f));
            return root;
        }

        private static GameObject SpawnTrashSackProp(Transform leftForearm)
        {
            if (leftForearm == null) return null;
            GameObject root = new GameObject("HeldTrashSack");
            root.transform.position = leftForearm.TransformPoint(new Vector3(0f, -0.305f, 0f));
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material bagMat = MakeSimpleMat(urpLit, new Color(0.11f, 0.13f, 0.16f), 0.62f, 0.05f);
            Material tieMat = MakeSimpleMat(urpLit, new Color(0.92f, 0.56f, 0.14f), 0.40f, 0.0f);

            CreatePropPart("SackNeck", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, -0.05f, 0.02f), new Vector3(0.075f, 0.045f, 0.075f), tieMat);
            CreatePropPart("SackBody", PrimitiveType.Sphere, root.transform,
                new Vector3(0f, -0.22f, 0.02f), new Vector3(0.28f, 0.34f, 0.26f), bagMat);
            return root;
        }

        private static GameObject SpawnImpactWrenchProp(Transform rightForearm)
        {
            if (rightForearm == null) return null;
            GameObject root = new GameObject("HeldImpactWrench");
            root.transform.position = rightForearm.TransformPoint(new Vector3(0f, -0.305f, 0f));
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material redBody = MakeSimpleMat(urpLit, new Color(0.80f, 0.16f, 0.16f), 0.48f, 0.15f);
            Material darkSteel = MakeSimpleMat(urpLit, new Color(0.22f, 0.24f, 0.28f), 0.78f, 0.88f);

            CreatePropPart("Grip", PrimitiveType.Cube, root.transform,
                new Vector3(0f, -0.04f, 0.02f), new Vector3(0.036f, 0.11f, 0.048f), redBody, Quaternion.Euler(14f, 0f, 0f));
            CreatePropPart("MotorHousing", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.04f, 0.06f), new Vector3(0.068f, 0.085f, 0.068f), redBody, Quaternion.Euler(90f, 0f, 0f));
            CreatePropPart("AnvilSocket", PrimitiveType.Cylinder, root.transform,
                new Vector3(0f, 0.04f, 0.17f), new Vector3(0.034f, 0.045f, 0.034f), darkSteel, Quaternion.Euler(90f, 0f, 0f));
            return root;
        }
    }
}
