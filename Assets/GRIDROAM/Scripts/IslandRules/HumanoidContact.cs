using UnityEngine;

namespace OurWorld.IslandRules
{
    // Base layer only. Existing MixamoPoseRetargeter owns the gaze and action poses.
    [RequireComponent(typeof(Animator))]
    public sealed class HumanoidContact : MonoBehaviour
    {
        static readonly int Idle = Animator.StringToHash("Base Layer.Locomotion");
        Animator anim;
        Transform owner;
        float leftWeight, rightWeight;
        float pelvisOffset;
        float leftToeLen = 0.14f, rightToeLen = 0.14f;
        readonly RaycastHit[] hits = new RaycastHit[6];
        public bool Grounded { get; set; }

        struct FootSample
        {
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 footFwd;
            public Vector3 flatFwd;
            public Vector3 surfaceNormal;
            public float dy;
            public float plantTarget;
            public bool hasHit;
            public bool stepRiser;
        }

        public void Bind(Animator animator, Transform root)
        {
            anim = animator;
            owner = root;
            leftToeLen = MeasureToeLength(animator, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
            rightToeLen = MeasureToeLength(animator, HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
        }

        static float MeasureToeLength(Animator a, HumanBodyBones footBone, HumanBodyBones toeBone)
        {
            if (!a || !a.isHuman) return 0.14f;
            Transform foot = a.GetBoneTransform(footBone);
            Transform toe = a.GetBoneTransform(toeBone);
            if (!foot || !toe) return 0.14f;
            Vector3 d = toe.position - foot.position;
            d.y = 0f;
            float len = d.magnitude;
            return len > 0.05f ? Mathf.Clamp(len, 0.10f, 0.20f) : 0.14f;
        }

        // Call while the skin is hidden and the Animator object is active.
        public static bool PrimeNpc(Animator a, float phase)
        {
            if (!a || !a.gameObject.activeInHierarchy || !a.avatar || !a.avatar.isValid ||
                !a.avatar.isHuman || !a.runtimeAnimatorController) return false;
            a.enabled = true;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Rebind();
            bool valid = a.HasState(0, Idle);
            if (valid)
            {
                a.Play(Idle, 0, Mathf.Repeat(phase, 1f));
                a.Update(0f);
                valid = a.GetCurrentAnimatorStateInfo(0).fullPathHash == Idle &&
                        a.GetCurrentAnimatorClipInfoCount(0) > 0;
            }
            a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            if (!valid) a.enabled = false;
            return valid;
        }

        void OnDisable()
        {
            Grounded = false;
            leftWeight = rightWeight = 0f;
            pelvisOffset = 0f;
        }

        void OnAnimatorIK(int layer)
        {
            if (layer != 0 || !anim || !anim.isHuman || !owner) return;
            bool probe = Grounded && anim.GetCurrentAnimatorStateInfo(0).fullPathHash == Idle;
            FootSample left = SampleFoot(AvatarIKGoal.LeftFoot, anim.leftFeetBottomHeight, leftToeLen, probe);
            FootSample right = SampleFoot(AvatarIKGoal.RightFoot, anim.rightFeetBottomHeight, rightToeLen, probe);

            // Lower the pelvis toward whichever planted foot sits on a lower step or slope so the leg can reach down
            // instead of hovering above the tread.
            float desiredPelvis = 0f;
            if (probe)
            {
                if (left.hasHit && left.dy < 0f)
                    desiredPelvis = Mathf.Min(desiredPelvis, left.dy * left.plantTarget);
                if (right.hasHit && right.dy < 0f)
                    desiredPelvis = Mathf.Min(desiredPelvis, right.dy * right.plantTarget);
                desiredPelvis = Mathf.Clamp(desiredPelvis, -0.18f, 0f);
            }
            float pelvisRate = desiredPelvis < pelvisOffset ? 3.2f : 1.8f;
            pelvisOffset = Mathf.MoveTowards(pelvisOffset, desiredPelvis, pelvisRate * Time.deltaTime);
            if (pelvisOffset < -0.0005f)
                anim.bodyPosition += Vector3.up * pelvisOffset;

            ApplyFoot(AvatarIKGoal.LeftFoot, in left, pelvisOffset, ref leftWeight);
            ApplyFoot(AvatarIKGoal.RightFoot, in right, pelvisOffset, ref rightWeight);
        }

        bool TrySampleSurface(Vector3 pos, float probeTopY, float maxDist, out RaycastHit bestHit)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(pos.x, probeTopY, pos.z), Vector3.down,
                hits, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].normal.y < 0.76f || hits[i].collider.transform.IsChildOf(owner)) continue;
                if (best < 0 || hits[i].distance < hits[best].distance) best = i;
            }
            if (best < 0)
            {
                bestHit = default;
                return false;
            }
            bestHit = hits[best];
            return true;
        }

        FootSample SampleFoot(AvatarIKGoal goal, float sole, float toeLen, bool probe)
        {
            Vector3 p = anim.GetIKPosition(goal);
            Quaternion footRot = anim.GetIKRotation(goal);
            float soleClamped = Mathf.Clamp(sole, 0.04f, 0.15f);
            float probeTop = p.y + 0.44f;
            RaycastHit groundHit = default;
            bool hasHit = probe && TrySampleSurface(p, probeTop, 0.88f, out groundHit);
            float surfaceY = hasHit ? groundHit.point.y : 0f;
            float toeSurfaceY = surfaceY;
            Vector3 surfaceNormal = hasHit ? groundHit.normal : Vector3.up;
            float stepPitchLift = 0f;
            bool stepRiser = false;
            Vector3 footFwd = footRot * Vector3.forward;
            Vector3 flatFwd = new Vector3(footFwd.x, 0f, footFwd.z);
            if (flatFwd.sqrMagnitude > 0.0001f)
                flatFwd /= Mathf.Sqrt(flatFwd.sqrMagnitude);
            else
                flatFwd = owner.forward;

            // Probe ahead under the toes too so sharp step risers lift the foot before the toe clips into the next step.
            // Comparing against the ankle hit's tangent plane keeps flat ground, ramps, and side-slopes unchanged.
            if (hasHit)
            {
                Vector3 toeProbe = p + flatFwd * toeLen;
                if (TrySampleSurface(toeProbe, probeTop, 0.88f, out RaycastHit toeHit))
                {
                    toeSurfaceY = toeHit.point.y;
                    float dx = toeProbe.x - groundHit.point.x;
                    float dz = toeProbe.z - groundHit.point.z;
                    float planeYAtToe = groundHit.point.y - (groundHit.normal.x * dx + groundHit.normal.z * dz) / groundHit.normal.y;
                    float stepExcess = toeHit.point.y - planeYAtToe;
                    if (stepExcess > 0.015f && stepExcess <= 0.36f)
                    {
                        stepRiser = true;
                        surfaceY = toeHit.point.y;
                        surfaceNormal = toeHit.normal;
                        if (footFwd.y < 0f)
                            stepPitchLift = Mathf.Min(0.14f, -footFwd.y * toeLen + 0.015f);
                    }
                }
            }

            float soleVertical = soleClamped / Mathf.Max(0.76f, surfaceNormal.y);
            float dy = hasHit ? surfaceY + soleVertical + stepPitchLift - p.y : 0f;
            if (hasHit && footFwd.y < -0.05f)
            {
                // During stair walking swing/push-off, a nose-down toe hangs below the ankle; lift enough to keep
                // the toe bone above the step surface and never pull a nose-down swinging foot downward.
                float predictedToeY = p.y - soleClamped + 0.015f + footFwd.y * toeLen;
                float toeClearLift = (toeSurfaceY + 0.010f) - predictedToeY;
                if (toeClearLift > dy)
                    dy = toeClearLift;
                else if (dy < 0f && footFwd.y < -0.15f)
                    dy = 0f;
            }
            dy = Mathf.Clamp(dy, -0.26f, 0.36f);

            // Judge plantedness from clip-space lift rather than -dy so a trailing planted foot on a lower step
            // keeps full IK weight while drop-offs still release cleanly.
            float clipLift = p.y - soleClamped - anim.transform.position.y;
            float dropFade = 1f - Mathf.InverseLerp(0.22f, 0.30f, -dy);
            float plantTarget = hasHit ? (1f - Mathf.InverseLerp(0.025f, 0.105f, clipLift)) * dropFade : 0f;

            return new FootSample
            {
                pos = p,
                rot = footRot,
                footFwd = footFwd,
                flatFwd = flatFwd,
                surfaceNormal = surfaceNormal,
                dy = dy,
                plantTarget = plantTarget,
                hasHit = hasHit,
                stepRiser = stepRiser
            };
        }

        void ApplyFoot(AvatarIKGoal goal, in FootSample s, float pelvisDrop, ref float weight)
        {
            // Account for pelvis lowering: an un-pinned swinging foot drops by pelvisDrop (<= 0),
            // so effectiveDy detects when that drop would push the foot into a step riser or slope.
            float effectiveDy = s.dy - pelvisDrop;
            float clearTarget = s.hasHit ? Mathf.InverseLerp(-0.015f, 0.005f, effectiveDy) : 0f;
            float target = s.hasHit ? Mathf.Max(s.plantTarget, clearTarget) : 0f;

            // Never lag behind when lifting a foot out of a step riser or slope surface.
            if (effectiveDy > 0f && target > weight)
                weight = target;
            else
                weight = Mathf.MoveTowards(weight, target, 14f * Time.deltaTime);

            float w = target > 0f ? weight : 0f;
            anim.SetIKPositionWeight(goal, w);
            anim.SetIKRotationWeight(goal, w * 0.95f);
            if (w <= 0f) return;

            // Planted feet track s.dy (including down onto lower treads); swinging feet held up against pelvisDrop
            // never get pulled below their clip height.
            float appliedDy = Mathf.Lerp(Mathf.Max(s.dy, 0f), s.dy, s.plantTarget);
            anim.SetIKPosition(goal, s.pos + Vector3.up * appliedDy);
            Quaternion targetRot = s.rot;
            if (s.stepRiser && s.footFwd.y < -0.05f)
                targetRot = Quaternion.FromToRotation(s.footFwd, s.flatFwd) * targetRot;
            anim.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, s.surfaceNormal) * targetRot);
        }
    }
}
