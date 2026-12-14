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
        readonly RaycastHit[] hits = new RaycastHit[6];
        public bool Grounded { get; set; }

        public void Bind(Animator animator, Transform root)
        {
            anim = animator;
            owner = root;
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
        }

        void OnAnimatorIK(int layer)
        {
            if (layer != 0 || !anim || !anim.isHuman || !owner) return;
            bool probe = Grounded && anim.GetCurrentAnimatorStateInfo(0).fullPathHash == Idle;
            Solve(AvatarIKGoal.LeftFoot, anim.leftFeetBottomHeight, probe, ref leftWeight);
            Solve(AvatarIKGoal.RightFoot, anim.rightFeetBottomHeight, probe, ref rightWeight);
        }

        void Solve(AvatarIKGoal goal, float sole, bool probe, ref float weight)
        {
            Vector3 p = anim.GetIKPosition(goal);
            int count = probe ? Physics.RaycastNonAlloc(p + Vector3.up * 0.25f, Vector3.down,
                hits, 0.62f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) : 0;
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].normal.y < 0.76f || hits[i].collider.transform.IsChildOf(owner)) continue;
                if (best < 0 || hits[i].distance < hits[best].distance) best = i;
            }
            float dy = best < 0 ? 0f : hits[best].point.y + Mathf.Clamp(sole, 0.04f, 0.15f) - p.y;
            // Preserve the swing phase and release on drop-offs.
            float target = best < 0 || dy > 0.18f ? 0f : 1f - Mathf.InverseLerp(0.025f, 0.105f, -dy);
            weight = Mathf.MoveTowards(weight, target, 14f * Time.deltaTime);
            float w = target > 0f ? weight : 0f;
            anim.SetIKPositionWeight(goal, w);
            anim.SetIKRotationWeight(goal, w * 0.75f);
            if (w <= 0f) return;
            anim.SetIKPosition(goal, p + Vector3.up * dy);
            anim.SetIKRotation(goal, Quaternion.FromToRotation(Vector3.up, hits[best].normal) * anim.GetIKRotation(goal));
        }
    }
}
