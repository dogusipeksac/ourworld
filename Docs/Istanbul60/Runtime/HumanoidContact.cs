using UnityEngine;

namespace OurWorld.Istanbul
{
    // Attach to the Animator object. Base Layer IK Pass required.
    [RequireComponent(typeof(Animator))]
    public sealed class HumanoidContact : MonoBehaviour
    {
        [SerializeField] LayerMask walkable;
        [SerializeField, Range(0f, 0.2f)] float ankleHeight = 0.085f;
        [SerializeField] Transform gaze;
        [SerializeField] Transform handGrip;
        [SerializeField] bool usePlantCurves;
        [SerializeField] bool useUpperLayer;
        [SerializeField] bool useStops;
        public bool Near, Grounded;
        public float HandWeight;
        public Transform Gaze { set => gaze = value; }
        public Transform Grip { set => handGrip = value; }

        static readonly int Left = Animator.StringToHash("PlantL");
        static readonly int Right = Animator.StringToHash("PlantR");
        static readonly int Lean = Animator.StringToHash("Lean");
        static readonly int Stop = Animator.StringToHash("Stop");
        static readonly int Pivot = Animator.StringToHash("Pivot");
        static readonly int Idle = Animator.StringToHash("Base Layer.Locomotion");
        Animator anim;
        int upper = -1;
        float look, grip, upperTarget, readyAt, expires;
        Vector3 lastLook, handPosition;
        Quaternion handRotation = Quaternion.identity;
        struct Contact { public float weight; public Vector3 point; public Quaternion rotation; }
        Contact left, right;

        void Awake()
        {
            anim = GetComponent<Animator>();
            if (useUpperLayer && anim.runtimeAnimatorController) upper = anim.GetLayerIndex("Upper");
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

        public void Intent(Vector3 velocity, Vector3 desired, bool grounded, float dt)
        {
            Grounded = grounded;
            if (!useStops || !anim || !anim.isActiveAndEnabled) return;
            float turn = Vector3.Dot(transform.right, desired - velocity);
            anim.SetFloat(Lean, grounded ? Mathf.Clamp(turn / 4f, -1f, 1f) : 0f, 0.12f, dt);
            if (!grounded || velocity.sqrMagnitude < 8f || Time.time < readyAt ||
                anim.IsInTransition(0) || anim.GetCurrentAnimatorStateInfo(0).fullPathHash != Idle) return;
            bool pivot = Vector3.Dot(velocity, desired) < -0.25f * velocity.magnitude * desired.magnitude;
            if (!pivot && desired.sqrMagnitude > 0.04f) return;
            readyAt = Time.time + 0.42f;
            expires = Time.time + 0.14f;
            anim.ResetTrigger(Stop);
            anim.ResetTrigger(Pivot);
            anim.SetTrigger(pivot ? Pivot : Stop);
        }

        public bool PlayUpper(int fullStateHash, Transform target = null)
        {
            if (upper < 1 || !anim.isActiveAndEnabled || !anim.HasState(upper, fullStateHash)) return false;
            handGrip = target;
            upperTarget = 1f;
            anim.CrossFadeInFixedTime(fullStateHash, 0.10f, upper, 0f);
            return true;
        }

        public void ReleaseUpper()
        {
            upperTarget = HandWeight = 0f;
            handGrip = null;
        }

        void Update()
        {
            if (expires > 0f && Time.time >= expires && anim.isActiveAndEnabled)
            {
                anim.ResetTrigger(Stop);
                anim.ResetTrigger(Pivot);
                expires = 0f;
            }
            if (upper > 0 && anim.isActiveAndEnabled)
                anim.SetLayerWeight(upper, Mathf.MoveTowards(anim.GetLayerWeight(upper), upperTarget, 8f * Time.deltaTime));
        }

        void OnDisable()
        {
            ReleaseUpper();
            left = right = default;
            grip = look = 0f;
            if (upper > 0 && anim) anim.SetLayerWeight(upper, 0f);
        }

        void OnAnimatorIK(int layer)
        {
            if (layer != 0 || !anim.isHuman) return;
            float step = Time.deltaTime * 10f;
            bool feet = Grounded && Near && anim.GetCurrentAnimatorStateInfo(0).fullPathHash == Idle;
            Solve(AvatarIKGoal.LeftFoot, Left, feet, step, ref left);
            Solve(AvatarIKGoal.RightFoot, Right, feet, step, ref right);

            bool visible = Near && gaze && (gaze.position - transform.position).sqrMagnitude < 16f &&
                           Vector3.Dot(transform.forward, gaze.position - transform.position) > 0f;
            if (visible) lastLook = gaze.position;
            look = Mathf.MoveTowards(look, visible ? 0.65f : 0f, step * 0.4f);
            anim.SetLookAtWeight(look, 0.1f, 0.8f, 0.2f, 0.55f);
            if (look > 0f) anim.SetLookAtPosition(lastLook);

            if (handGrip)
            {
                handPosition = handGrip.position;
                handRotation = handGrip.rotation;
            }
            grip = Mathf.MoveTowards(grip, Near && handGrip ? Mathf.Clamp01(HandWeight) : 0f, step);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, grip);
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, grip);
            if (grip <= 0f) return;
            anim.SetIKPosition(AvatarIKGoal.RightHand, handPosition);
            anim.SetIKRotation(AvatarIKGoal.RightHand, handRotation);
        }

        void Solve(AvatarIKGoal goal, int curve, bool probe, float step, ref Contact state)
        {
            float target = 0f;
            Vector3 p = anim.GetIKPosition(goal);
            if (probe && Physics.Raycast(p + Vector3.up * 0.22f, Vector3.down, out var hit,
                    0.55f, walkable, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.75f)
            {
                float dy = hit.point.y + ankleHeight - p.y;
                if (Mathf.Abs(dy) < 0.19f)
                {
                    target = usePlantCurves ? Mathf.Clamp01(anim.GetFloat(curve)) :
                        1f - Mathf.InverseLerp(0.035f, 0.135f, -dy);
                    state.point = p + Vector3.up * dy;
                    state.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * anim.GetIKRotation(goal);
                }
            }
            if (target <= 0f && (state.point - p).sqrMagnitude > 0.04f) state.weight = 0f;
            state.weight = Mathf.MoveTowards(state.weight, target, step * 1.6f);
            anim.SetIKPositionWeight(goal, state.weight);
            anim.SetIKRotationWeight(goal, state.weight * 0.8f);
            if (state.weight <= 0f) return;
            anim.SetIKPosition(goal, state.point);
            anim.SetIKRotation(goal, state.rotation);
        }
    }
}
