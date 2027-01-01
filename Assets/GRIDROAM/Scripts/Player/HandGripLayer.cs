using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.Player
{
    public enum HoldKind { None, Rod, Ball, Face, FingersOnly }

    /// <summary>
    /// What one hand is touching this frame, in the space of <see cref="space"/> (world when null).
    /// Rod: a handle, edge or rim (axis + radius). Ball: small round item. Face: flat surface with an outward normal.
    /// </summary>
    public struct HandHold
    {
        public HoldKind kind;
        public Transform space;
        public Vector3 point, axis, normal;
        public float radius, halfLength;
        /// <summary>1 = index finger stays out on a trigger, key or button.</summary>
        public float indexOut;
        /// <summary>1 = thumb end of the hand follows +axis, -1 = the other end, 0 = whichever twists the arm less.</summary>
        public int thumbSide;
        /// <summary>A free tool (can, sack, tablet) comes along when the arm cannot quite get there; never set for tools touching the work.</summary>
        public bool follow; public bool under;

        public HandHold Carried() { HandHold h = this; h.follow = true; return h; }
        public HandHold Trigger(float index) { HandHold h = this; h.indexOut = index; return h; }

        public static HandHold Rod(Transform space, Vector3 point, Vector3 axis, float radius, float halfLength = 0.04f, int thumbSide = 0) =>
            new HandHold { kind = HoldKind.Rod, space = space, point = point, axis = axis, radius = radius, halfLength = halfLength, thumbSide = thumbSide };
        /// <summary>Palm below, fingers coming up the far side: rifle forends, long loads resting on the hand.</summary>
        public HandHold Under() { HandHold h = this; h.under = true; return h; }
        public static HandHold Face(Transform space, Vector3 point, Vector3 normal) =>
            new HandHold { kind = HoldKind.Face, space = space, point = point, normal = normal, radius = 0.12f };
        public static HandHold Press(Vector3 worldPoint, Vector3 normal) =>
            new HandHold { kind = HoldKind.Face, point = worldPoint, normal = normal, radius = 0.03f, indexOut = 1f };
        public static HandHold Fingers(float radius, float indexOut = 0f) =>
            new HandHold { kind = HoldKind.FingersOnly, radius = radius, indexOut = indexOut };
    }

    /// <summary>
    /// Last pose step of a visible Mixamo body: fits wrist, forearm roll and fingers to the thing the hand holds. The prop is
    /// never moved, so tool tips keep the contact point their own routine solved; the hand conforms to the handle instead.
    /// Runs after every prop owner. Skipped beyond <see cref="NearDistance"/>, where fingers are a few pixels.
    /// </summary>
    [DefaultExecutionOrder(960)]
    [DisallowMultipleComponent]
    public sealed class HandGripLayer : MonoBehaviour
    {
        public const float NearDistance = 18f;
        /// <summary>Distant citizens tick every third frame; their hold must survive the skipped ones.</summary>
        private const int HoldFrames = 3;

        private sealed class Hand
        {
            public bool left;
            public Transform upper, lower, wrist;
            public readonly Transform[] bones = new Transform[15];      // thumb, index, middle, ring, little x 3
            public readonly Quaternion[] open = new Quaternion[15];
            public readonly Quaternion[] shut = new Quaternion[3];      // thumb wrapped round a handle
            public readonly Vector3[] axis = new Vector3[15];
            public readonly float[] length = new float[15];
            public Vector3 f, k, n;                                     // finger, thumb-side and palm directions in wrist space
            public Vector3 palm;                                        // palm skin centre in wrist space
            public HandHold hold;
            public Vector3 fitted;                                      // where on the object the palm went this frame
            public Vector3 lastPoint, lastAxis, lastNormal;             // the same in body space, for letting go softly
            public int stamp = -10;
            public bool sticky;
            public float weight, arm;                                   // arm: how far the arm itself is led to the object
            public int side;
            public Transform autoProp;
            public HandHold autoHold;
        }

        private readonly Hand _l = new Hand { left = true }, _r = new Hand();
        private MixamoPoseRetargeter _retarget;
        private ProceduralHumanoid _hum;
        private bool _ready, _player;
        private static Camera _cam;
        private static int _camFrame = -1;

        public bool Ready => _ready;
        public float RightWeight => _r.weight;
        public float LeftWeight => _l.weight;

        internal void Bind(Animator anim, ProceduralHumanoid hum, MixamoPoseRetargeter retarget)
        {
            _hum = hum;
            _retarget = retarget;
            _player = hum.GetComponentInParent<PlayerFootController>() != null;
            hum.Grip = this;
            if (_ready) return;
            _ready = Capture(_l, anim, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftThumbProximal) &
                     Capture(_r, anim, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightThumbProximal);
        }

        private static bool Capture(Hand h, Animator anim, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones wrist, HumanBodyBones firstFinger)
        {
            h.upper = anim.GetBoneTransform(upper);
            h.lower = anim.GetBoneTransform(lower);
            h.wrist = anim.GetBoneTransform(wrist);
            if (h.upper == null || h.lower == null || h.wrist == null) return false;
            for (int i = 0; i < 15; i++)
            {
                h.bones[i] = anim.GetBoneTransform((HumanBodyBones)((int)firstFinger + i));
                if (h.bones[i] == null) return false;
            }
            Vector3 origin = h.wrist.position, middle = h.bones[6].position;
            Vector3 f = (middle - origin).normalized;
            Vector3 k = Vector3.ProjectOnPlane(h.bones[3].position - h.bones[12].position, f).normalized;
            Vector3 n = Vector3.Cross(f, k) * (h.left ? -1f : 1f);
            float palmLength = Vector3.Distance(origin, middle);
            for (int i = 0; i < 15; i++)
            {
                Transform b = h.bones[i];
                Vector3 tip = i % 3 < 2 ? h.bones[i + 1].position : b.childCount > 0 ? b.GetChild(0).position : b.position * 2f - h.bones[i - 1].position;
                h.length[i] = Mathf.Max(0.004f, Vector3.Distance(b.position, tip));
                h.open[i] = b.localRotation;
                Vector3 dir = (tip - b.position).normalized;
                h.axis[i] = Quaternion.Inverse(b.rotation) * Vector3.Cross(dir, n).normalized;
            }
            // Thumb: swing each bone toward the pose it takes across a handle.
            Vector3[] wrap =
            {
                (f * 0.62f + k * 0.42f + n * 0.66f).normalized,
                (f * 0.66f - k * 0.12f + n * 0.74f).normalized,
                (f * 0.52f - k * 0.62f + n * 0.58f).normalized
            };
            Quaternion parent = h.wrist.rotation;
            for (int i = 0; i < 3; i++)
            {
                Transform b = h.bones[i];
                Quaternion bind = parent * h.open[i];
                Vector3 childLocal = i < 2 ? h.bones[i + 1].localPosition : b.childCount > 0 ? b.GetChild(0).localPosition : h.bones[2].localPosition;
                Quaternion world = Quaternion.FromToRotation(bind * childLocal, wrap[i]) * bind;
                h.shut[i] = Quaternion.Inverse(parent) * world;
                parent = world;
            }
            Quaternion inv = Quaternion.Inverse(h.wrist.rotation);
            h.f = inv * f; h.k = inv * k; h.n = inv * n;
            h.palm = h.wrist.InverseTransformPoint(origin + f * (palmLength * 0.84f) + n * (palmLength * 0.17f));
            return true;
        }

        /// <summary>Call every frame while the hand is on the object; the hand lets go by itself when the calls stop.</summary>
        public void Hold(bool left, in HandHold hold)
        {
            Hand h = left ? _l : _r;
            h.hold = hold;
            h.stamp = Time.frameCount;
            h.sticky = false;
        }

        /// <summary>For things parented to the hand for good (cane, shopping bag): fingers stay closed until released.</summary>
        public void HoldSticky(bool left, in HandHold hold)
        {
            Hold(left, hold);
            (left ? _l : _r).sticky = hold.kind != HoldKind.None;
        }

        /// <summary>Works out the handle from the prop's own parts, once per prop, at the place the palm already is.</summary>
        public void HoldProp(bool left, Transform prop, Vector3 palmWorld)
        {
            if (prop == null || !_ready) return;
            Hand h = left ? _l : _r;
            if (h.autoProp != prop)
            {
                h.autoProp = prop;
                h.autoHold = Analyse(prop, palmWorld, transform.position);
            }
            HandHold hold = h.autoHold;
            if (hold.kind == HoldKind.Rod)
            {
                // Hands slide along a handle but never past its ends.
                Vector3 local = prop.InverseTransformPoint(palmWorld);
                float along = Mathf.Clamp(Vector3.Dot(local - hold.point, hold.axis), -hold.halfLength, hold.halfLength);
                hold.point += hold.axis * along;
            }
            Hold(left, hold);
        }

        private static readonly List<MeshFilter> Parts = new List<MeshFilter>(24);

        private static HandHold Analyse(Transform prop, Vector3 palm, Vector3 body)
        {
            prop.GetComponentsInChildren(false, Parts);
            MeshFilter best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < Parts.Count; i++)
            {
                Mesh mesh = Parts[i].sharedMesh;
                if (mesh == null) continue;
                Transform t = Parts[i].transform;
                Bounds b = mesh.bounds;
                Vector3 near = t.TransformPoint(b.ClosestPoint(t.InverseTransformPoint(palm)));
                Vector3 size = Vector3.Scale(b.size, Abs(t.lossyScale));
                // Being inside a big part must not hide the handle right next to the palm.
                float score = Vector3.Distance(near, palm) + Mathf.Min(0.03f, Mid(size) * 0.12f);
                if (Mathf.Min(size.x, Mathf.Min(size.y, size.z)) < 0.014f && Mid(size) > 0.06f) score += 0.03f;   // saucers and labels are not handles
                if (score < bestScore) { bestScore = score; best = Parts[i]; }
            }
            Parts.Clear();
            if (best == null) return new HandHold { kind = HoldKind.Ball, space = prop, point = prop.InverseTransformPoint(palm), radius = 0.03f };

            Transform p = best.transform;
            Bounds bounds = best.sharedMesh.bounds;
            Vector3 s = Vector3.Scale(bounds.size, Abs(p.lossyScale));
            int longest = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            int thinnest = s.x < s.y && s.x < s.z ? 0 : s.y < s.z ? 1 : 2;
            if (thinnest == longest) thinnest = (longest + 1) % 3;
            int middle = 3 - longest - thinnest;
            Vector3 centre = p.TransformPoint(bounds.center);
            Vector3 Axis(int i) => p.TransformDirection(i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward).normalized;
            HandHold hold = new HandHold { space = prop };
            if (s.y > 0.03f && Mathf.Max(s.x, s.z) <= 0.095f && best.sharedMesh.name.StartsWith("Cylinder"))
            {
                // Glasses, cups and cans are held round the side however short they are.
                longest = 1; middle = 0; thinnest = 2;
            }
            if (s[middle] <= 0.095f && (longest == 1 && middle == 0 && thinnest == 2 && best.sharedMesh.name.StartsWith("Cylinder") || s[longest] > s[middle] * 1.2f))
            {
                hold.kind = HoldKind.Rod;
                hold.axis = prop.InverseTransformDirection(Axis(longest));
                hold.radius = (s[middle] + s[thinnest]) * 0.25f;
                hold.halfLength = Mathf.Max(0f, s[longest] * 0.5f - 0.035f);
                hold.point = prop.InverseTransformPoint(centre);
            }
            else if (s[longest] <= 0.13f)
            {
                hold.kind = HoldKind.Ball;
                hold.radius = (s[longest] + s[middle]) * 0.25f;
                hold.point = prop.InverseTransformPoint(centre);
            }
            else
            {
                // Nearest side in the horizontal plane first: people take trays and boxes by the sides, not by the lid.
                Vector3 toPalm = palm - centre;
                int side = -1;
                float reach = -1f;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 a = Axis(i);
                    if (Mathf.Abs(a.y) > 0.6f) continue;
                    float d = Mathf.Abs(Vector3.Dot(toPalm, a)) / Mathf.Max(0.01f, s[i] * 0.5f);
                    if (d > reach) { reach = d; side = i; }
                }
                if (side < 0) side = middle;
                Vector3 outward = Axis(side) * (Vector3.Dot(toPalm, Axis(side)) < 0f ? -1f : 1f);
                Vector3 face = palm + outward * (s[side] * 0.5f - Vector3.Dot(toPalm, outward));
                for (int i = 0; i < 3; i++)
                {
                    if (i == side) continue;
                    Vector3 a = Axis(i);
                    float d = Vector3.Dot(face - centre, a), limit = Mathf.Max(0f, s[i] * 0.5f - 0.04f);
                    face += a * (Mathf.Clamp(d, -limit, limit) - d);
                }
                int up = Mathf.Abs(Axis(0).y) > 0.6f ? 0 : Mathf.Abs(Axis(1).y) > 0.6f ? 1 : 2;
                if (s[up] < 0.075f && up != side)
                {
                    int along = 3 - side - up;
                    hold.kind = HoldKind.Rod;
                    hold.axis = prop.InverseTransformDirection(Axis(along));
                    hold.radius = Mathf.Max(0.008f, s[up] * 0.5f);
                    hold.halfLength = s[along] * 0.3f;
                    hold.point = prop.InverseTransformPoint(face - outward * Mathf.Min(0.03f, s[side] * 0.2f));
                }
                else
                {
                    hold.kind = HoldKind.Face;
                    hold.radius = 0.12f;
                    hold.normal = prop.InverseTransformDirection(outward);
                    hold.point = prop.InverseTransformPoint(face);
                }
            }
            return hold;
        }

        private static float Mid(Vector3 s) => s.x + s.y + s.z - Mathf.Max(s.x, Mathf.Max(s.y, s.z)) - Mathf.Min(s.x, Mathf.Min(s.y, s.z));
        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        private void OnDisable()
        {
            _l.weight = _r.weight = _l.arm = _r.arm = 0f;
            if (_retarget != null) _retarget.KeepPose = false;
        }

        private bool Near()
        {
            if (_player || (_hum != null && _hum.AlwaysFullRatePose)) return true;
            if (_camFrame != Time.frameCount) { _camFrame = Time.frameCount; _cam = Camera.main; }
            return _cam == null || (_cam.transform.position - transform.position).sqrMagnitude < NearDistance * NearDistance;
        }

#if UNITY_EDITOR
        public static long CostTicks;
        public static int CostCalls;
        private void LateUpdate()
        {
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            Step();
            CostTicks += System.Diagnostics.Stopwatch.GetTimestamp() - from;
            CostCalls++;
        }
#else
        private void LateUpdate() => Step();
#endif

        private void Step()
        {
            if (!_ready || _hum == null || _retarget == null) return;
            bool active = Wants(_l, _hum.LeftContact.weight) | Wants(_r, _hum.RightContact.weight);
            if (!active || !_retarget.isActiveAndEnabled || !Near())
            {
                _l.weight = _r.weight = _l.arm = _r.arm = 0f;
                _retarget.KeepPose = false;
                return;
            }
            _retarget.KeepPose = true;
            float dt = Time.deltaTime;
            // The hand that carries the object goes first; the other one then finds it where it really is.
            bool rightFirst = _r.hold.follow;
            if (rightFirst) Tick(_r, _hum.RightContact.weight, dt);
            Tick(_l, _hum.LeftContact.weight, dt);
            if (!rightFirst) Tick(_r, _hum.RightContact.weight, dt);
        }

        private static bool Wants(Hand h, float contact) => h.weight > 0.001f || contact > 0.02f || h.sticky || Time.frameCount - h.stamp <= HoldFrames;

        private void Tick(Hand h, float contact, float dt)
        {
            bool held = h.hold.kind != HoldKind.None && (h.sticky || Time.frameCount - h.stamp <= HoldFrames) &&
                        (h.hold.space != null || h.hold.kind == HoldKind.FingersOnly || h.hold.kind == HoldKind.Face || h.hold.kind == HoldKind.Rod);
            h.weight = Mathf.MoveTowards(h.weight, held ? 1f : 0f, dt * (held ? 14f : 6f));
            float w = Mathf.SmoothStep(0f, 1f, h.weight);
            if (_player) h.arm = contact > 0.001f ? contact : 1f;
            else
            {
                // A faint arm target means the hand is on its way in or out. Only a hold nobody aims an arm for leads the arm alone.
                float want = contact > 0.001f ? contact : held && !_hum.HasDualAction ? 1f : 0f;
                h.arm = contact > 0.001f && contact > h.arm || want > h.arm && h.weight < 0.3f ? want : Mathf.MoveTowards(h.arm, want, dt * 8f);
            }
            if (held && h.hold.kind != HoldKind.FingersOnly && !h.sticky)
            {
                FitArm(h, w * h.arm, dt);
                Transform sp = h.hold.space;
                h.lastPoint = transform.InverseTransformPoint(h.fitted);
                h.lastAxis = transform.InverseTransformDirection(sp != null ? sp.TransformDirection(h.hold.axis) : h.hold.axis);
                h.lastNormal = transform.InverseTransformDirection(sp != null ? sp.TransformDirection(h.hold.normal) : h.hold.normal);
            }
            else if (!held && !_player && !h.sticky && h.weight > 0.001f && h.arm > 0.001f && (h.hold.kind == HoldKind.Rod || h.hold.kind == HoldKind.Face))
            {
                // Wrist and forearm unwind with the fading arm target instead of snapping straight the moment the tool is gone.
                HandHold real = h.hold;
                h.hold.space = transform; h.hold.follow = false; h.hold.halfLength = 0f;
                h.hold.point = h.lastPoint; h.hold.axis = h.lastAxis; h.hold.normal = h.lastNormal;
                FitArm(h, w * h.arm, dt);
                h.hold = real;
            }
            if (held || h.weight > 0.001f) Curl(h, h.hold.radius, h.hold.indexOut, h.hold.kind == HoldKind.Face ? 0.45f : 1f, w);
            else if (contact > 0.02f) Curl(h, 0.075f, 0f, 0.35f, contact);   // an empty working hand is relaxed, never a flat paddle
        }

        private void FitArm(Hand h, float w, float dt)
        {
            if (w <= 0.001f) return;
            HandHold hold = h.hold;
            Transform sp = hold.space;
            Vector3 point = sp != null ? sp.TransformPoint(hold.point) : hold.point;
            if (hold.kind == HoldKind.Rod && hold.halfLength > 0.05f)
            {
                // A handle just out of reach is taken a little closer to the body instead of grabbing air beside it.
                Vector3 dir = (sp != null ? sp.TransformDirection(hold.axis) : hold.axis).normalized, from = h.upper.position;
                float arm = (Vector3.Distance(from, h.lower.position) + Vector3.Distance(h.lower.position, h.wrist.position)) * 1.06f;
                Vector3 off = point - from;
                if (off.sqrMagnitude > arm * arm)
                {
                    float along = Vector3.Dot(off, dir), side = Mathf.Sqrt(Mathf.Max(0f, off.sqrMagnitude - along * along));
                    if (side < arm) point += dir * (Mathf.Sign(along) * Mathf.Sqrt(arm * arm - side * side) - along);
                }
            }
            h.fitted = point;
            Vector3 forearm = (h.wrist.position - h.lower.position).normalized;
            Quaternion rest = h.wrist.rotation;
            Quaternion frame = Quaternion.LookRotation(h.n, h.k);
            Vector3 palmDir, thumbDir;
            Vector3 lift = Vector3.zero;
            if (hold.kind == HoldKind.Rod)
            {
                Vector3 axis = (sp != null ? sp.TransformDirection(hold.axis) : hold.axis).normalized;
                Vector3 fingers = Vector3.ProjectOnPlane(forearm, axis);
                // Along the forearm the wrap direction is free: people come from the side and close the fingers downward, and
                // anything carried by a level handle hangs in hooked fingers.
                float free = 1f - fingers.magnitude;
                if (hold.follow) free = Mathf.Max(free, 0.6f);
                fingers -= Vector3.ProjectOnPlane(transform.up, axis) * (free * 0.9f);
                if (fingers.sqrMagnitude < 0.05f) fingers = Vector3.ProjectOnPlane(rest * h.f, axis);
                fingers.Normalize();
                float turnA = Vector3.Angle(rest * h.k, axis), turnB = 180f - turnA;
                if (hold.thumbSide != 0) h.side = hold.thumbSide;
                else if (h.side == 0 || h.weight < 0.15f) h.side = turnA <= turnB ? 1 : -1;
                else if ((h.side > 0 ? turnA : turnB) > 125f) h.side = -h.side;
                thumbDir = axis * h.side;
                palmDir = Vector3.Cross(fingers, thumbDir) * (h.left ? -1f : 1f);
                if (hold.under)
                {
                    // Palm up under the load, fingers running diagonally across it so the wrist stays nearly straight.
                    palmDir = Vector3.ProjectOnPlane(transform.up, axis).normalized;
                    fingers = (axis * 0.8f + Vector3.Cross(palmDir, axis) * (h.left ? 0.6f : -0.6f)).normalized;
                    thumbDir = Vector3.Cross(palmDir, fingers) * (h.left ? -1f : 1f);
                }
                lift = palmDir * hold.radius;
            }
            else if (hold.kind == HoldKind.Face)
            {
                palmDir = -(sp != null ? sp.TransformDirection(hold.normal) : hold.normal).normalized;
                Vector3 fingers = Vector3.ProjectOnPlane(forearm + transform.up * 0.25f, palmDir);
                if (fingers.sqrMagnitude < 0.03f) fingers = Vector3.ProjectOnPlane(transform.up, palmDir);
                fingers.Normalize();
                if (hold.indexOut > 0.5f)
                {
                    // Fingertip press: hand stays in line with the forearm, tip on the button.
                    Quaternion keep = rest;
                    Vector3 tip = h.bones[5].position + (h.bones[5].position - h.bones[4].position) - h.wrist.position;
                    Reach(h, point - tip, keep, w);
                    return;
                }
                thumbDir = Vector3.Cross(palmDir, fingers) * (h.left ? -1f : 1f);
            }
            else
            {
                palmDir = rest * h.n;
                thumbDir = rest * h.k;
                lift = palmDir * hold.radius;
            }

            Quaternion want = Quaternion.LookRotation(palmDir, thumbDir) * Quaternion.Inverse(frame);
            // Anatomical limits: the forearm rolls, the wrist itself only bends a little.
            Quaternion delta = want * Quaternion.Inverse(rest);
            Split(delta, forearm, out Quaternion swing, out float roll);
            roll = Mathf.Clamp(roll, -95f, 95f);
            swing.ToAngleAxis(out float bend, out Vector3 bendAxis);
            if (bend > 180f) bend -= 360f;
            if (Mathf.Abs(bend) > 0.01f) swing = Quaternion.AngleAxis(Mathf.Clamp(bend, -52f, 52f), bendAxis);
            Quaternion target = swing * Quaternion.AngleAxis(roll, forearm) * rest;
            target = Quaternion.Slerp(rest, target, w);
            if (hold.kind != HoldKind.Face) lift = target * h.n * hold.radius;
            h.lower.rotation = Quaternion.AngleAxis(roll * 0.5f * w, forearm) * h.lower.rotation;
            Vector3 offset = target * Vector3.Scale(h.palm, h.wrist.lossyScale) + lift;
            Reach(h, point - offset, target, w);
            if (hold.follow && sp != null)
            {
                Vector3 miss = h.wrist.position + offset - point;
                if (miss.sqrMagnitude > 1e-6f)
                {
                    sp.position += miss * w;
                    h.fitted = point + miss * w;
                }
            }
        }

        private static void Reach(Hand h, Vector3 wristTarget, Quaternion handRotation, float w)
        {
            Vector3 pole = h.lower.position - Vector3.Lerp(h.upper.position, h.wrist.position, 0.5f);
            float a = Vector3.Distance(h.upper.position, h.lower.position), b = Vector3.Distance(h.lower.position, h.wrist.position);
            MixamoPoseRetargeter.SolveMixamoTwoBoneIk(h.upper, h.lower, h.wrist, a, b, wristTarget, pole, w);
            h.wrist.rotation = handRotation;
        }

        private static void Split(Quaternion q, Vector3 axis, out Quaternion swing, out float roll)
        {
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            float d = q.x * axis.x + q.y * axis.y + q.z * axis.z;
            roll = 2f * Mathf.Atan2(d, q.w) * Mathf.Rad2Deg;
            if (roll > 180f) roll -= 360f;
            swing = q * Quaternion.Inverse(Quaternion.AngleAxis(roll, axis));
        }

        private static void Curl(Hand h, float radius, float indexOut, float amount, float w)
        {
            if (w <= 0.001f) return;
            for (int finger = 1; finger < 5; finger++)
            {
                float spread = finger == 1 ? 1f - indexOut * 0.85f : 1f;
                for (int j = 0; j < 3; j++)
                {
                    int i = finger * 3 + j;
                    // Chords of a circle around the handle: thin rod = fist, bottle = open C.
                    float bend = 2f * Mathf.Atan(h.length[i] / (2f * (radius + 0.010f))) * Mathf.Rad2Deg;
                    bend = j == 0 ? Mathf.Min(68f, bend * 0.80f) : j == 1 ? Mathf.Min(98f, bend * 1.08f) : Mathf.Min(62f, bend * 0.9f);
                    Quaternion pose = h.open[i] * Quaternion.AngleAxis(bend * amount * spread, h.axis[i]);
                    h.bones[i].localRotation = Quaternion.Slerp(h.bones[i].localRotation, pose, w);
                }
            }
            float close = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(0.012f, 0.06f, radius)) * amount;
            for (int i = 0; i < 3; i++)
                h.bones[i].localRotation = Quaternion.Slerp(h.bones[i].localRotation, Quaternion.Slerp(h.open[i], h.shut[i], close), w);
        }

#if UNITY_EDITOR
        /// <summary>QA: middle of the visible palm skin in the world.</summary>
        public Vector3 PalmWorld(bool left) => Palm(left);
#endif
        internal Vector3 Palm(bool left) { Hand h = left ? _l : _r; return h.wrist.TransformPoint(h.palm); }
#if UNITY_EDITOR
        /// <summary>QA: how strongly a pose routine still claims either arm.</summary>
        public float ArmLock => _hum == null ? 0f : _hum.IsSitting ? _hum.DualWeight : Mathf.Max(_hum.LeftContact.weight, _hum.RightContact.weight);

        /// <summary>QA: distance from the palm skin to the held surface, and wrist bend against the forearm.</summary>
        public bool Measure(bool left, out float gap, out float wristBend)
        {
            Hand h = left ? _l : _r;
            gap = wristBend = 0f;
            if (!_ready || h.weight < 0.98f || h.sticky || h.hold.kind == HoldKind.None || h.hold.kind == HoldKind.FingersOnly || h.hold.indexOut > 0.5f) return false;
            Vector3 point = h.fitted;
            Vector3 palm = h.wrist.TransformPoint(h.palm);
            float d = Vector3.Distance(palm, point);
            gap = h.hold.kind == HoldKind.Face ? d : Mathf.Abs(d - h.hold.radius);
            wristBend = Vector3.Angle(h.wrist.position - h.lower.position, h.wrist.rotation * h.f);
            return true;
        }
#endif
    }
}
