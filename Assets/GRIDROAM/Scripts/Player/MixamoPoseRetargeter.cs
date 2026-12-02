using UnityEngine;

namespace OurWorld.Player
{
    /// <summary>
    /// Live procedural-to-Humanoid bone retargeter ([DefaultExecutionOrder(220)] so it runs after both
    /// Unity's Animator and ProceduralHumanoid.LateUpdate).
    ///
    /// Keeps Mixamo characters (both Player Deniz/Remy and all Mixamo NPCs) visible 100% of the time:
    /// - During normal standing/walking/running/talking/waving/combat clips, Mixamo's mocap Animator drives the rig
    ///   (plus subtle head-look IK blending).
    /// - Whenever ProceduralHumanoid enters any custom gameplay or IK state (Basketball, Football, Tennis, Volleyball,
    ///   Mosque Prayer / Namaz Kıyam-Rükû-Secde-Tahiyyat, Abdest, Carrying Boxes/Damacana, Bench Sitting, Driving,
    ///   Cycling, Swimming, Petting Street Cats, Fishing, Farming, Weapon Aiming), smoothly blends Mixamo's Humanoid
    ///   bones onto ProceduralHumanoid's live pose with 0 MB extra animation clips.
    /// </summary>
    [DefaultExecutionOrder(220)]
    [DisallowMultipleComponent]
    public sealed class MixamoPoseRetargeter : MonoBehaviour
    {
        private ProceduralHumanoid _hum;
        private Animator _anim;
        private Transform _mixRoot;
        private bool _animatorHandlesCrouchAndRoll;
        private bool _calibrated;
        private float _upperBlend;
        private float _lowerBlend;

        private Transform _hips, _spine, _chest, _upperChest, _neck, _head;
        private Transform _lUArm, _lLArm, _lHand;
        private Transform _rUArm, _rLArm, _rHand;
        private Transform _lULeg, _lLLeg, _lFoot;
        private Transform _rULeg, _rLLeg, _rFoot;

        private Vector3 _bindHipsLocalPos;
        private float _hipsHeightScale = 1f;

        // Calibrated rest-pose rotations in Mixamo root space corresponding to ProceduralHumanoid's identity rest pose
        private Quaternion _qHips, _qSpine, _qChest, _qUpperChest, _qNeck, _qHead;
        private Quaternion _qLUArm, _qLLArm, _qLHand;
        private Quaternion _qRUArm, _qRLArm, _qRHand;
        private Quaternion _qLULeg, _qLLLeg, _qLFoot;
        private Quaternion _qRULeg, _qRLLeg, _qRFoot;

        public Transform MixamoRightHand => _rHand;
        public Transform MixamoLeftHand => _lHand;
        public Transform MixamoHead => _head;

        public static MixamoPoseRetargeter Attach(GameObject host, ProceduralHumanoid hum, Animator anim, Transform mixRoot, bool animatorHandlesCrouchAndRoll)
        {
            if (host == null || hum == null || anim == null || !anim.isHuman) return null;
            MixamoPoseRetargeter r = host.GetComponent<MixamoPoseRetargeter>();
            if (r == null) r = host.AddComponent<MixamoPoseRetargeter>();
            r.Initialize(hum, anim, mixRoot != null ? mixRoot : anim.transform, animatorHandlesCrouchAndRoll);
            hum.ActionClips = MixamoActionClipPlayer.Attach(host, anim);
            return r;
        }

        public void Initialize(ProceduralHumanoid hum, Animator anim, Transform mixRoot, bool animatorHandlesCrouchAndRoll)
        {
            _hum = hum;
            _anim = anim;
            _mixRoot = mixRoot != null ? mixRoot : anim.transform;
            _animatorHandlesCrouchAndRoll = animatorHandlesCrouchAndRoll;

            // Prevent premature SkinnedMeshRenderer / Animator frustum culling when crouching, praying Secde, or swimming!
            if (_anim.cullingMode == AnimatorCullingMode.CullCompletely)
            {
                _anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            SkinnedMeshRenderer[] smrs = _mixRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] == null) continue;
                Bounds b = smrs[i].localBounds;
                Vector3 ext = b.extents;
                if (ext.x < 0.95f || ext.y < 1.15f || ext.z < 0.95f)
                {
                    b.extents = new Vector3(Mathf.Max(ext.x, 0.95f), Mathf.Max(ext.y, 1.15f), Mathf.Max(ext.z, 0.95f));
                    smrs[i].localBounds = b;
                }
            }

            CaptureBindPose();
        }

        private void CaptureBindPose()
        {
            if (_calibrated || _anim == null || !_anim.isHuman || _mixRoot == null) return;

            _hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
            _spine = _anim.GetBoneTransform(HumanBodyBones.Spine);
            _chest = _anim.GetBoneTransform(HumanBodyBones.Chest);
            _upperChest = _anim.GetBoneTransform(HumanBodyBones.UpperChest);
            _neck = _anim.GetBoneTransform(HumanBodyBones.Neck);
            _head = _anim.GetBoneTransform(HumanBodyBones.Head);

            _lUArm = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _lLArm = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _lHand = _anim.GetBoneTransform(HumanBodyBones.LeftHand);

            _rUArm = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rLArm = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rHand = _anim.GetBoneTransform(HumanBodyBones.RightHand);

            _lULeg = _anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _lLLeg = _anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _lFoot = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);

            _rULeg = _anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _rLLeg = _anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            _rFoot = _anim.GetBoneTransform(HumanBodyBones.RightFoot);

            if (_hips == null || _spine == null || _lUArm == null || _rUArm == null || _lULeg == null || _rULeg == null)
            {
                return;
            }

            Quaternion rootInv = Quaternion.Inverse(_mixRoot.rotation);
            _bindHipsLocalPos = _mixRoot.InverseTransformPoint(_hips.position);
            float restY = _hum != null && _hum.HipsRestLocalY > 0.2f ? _hum.HipsRestLocalY : 0.95f;
            _hipsHeightScale = Mathf.Clamp(_bindHipsLocalPos.y / restY, 0.5f, 2.2f);

            // Upright torso & feet match ProceduralHumanoid's standing identity frame (+Z forward, +Y up)
            _qHips = BindInRoot(rootInv, _hips);
            _qSpine = BindInRoot(rootInv, _spine);
            _qChest = BindInRoot(rootInv, _chest);
            _qUpperChest = BindInRoot(rootInv, _upperChest);
            _qNeck = BindInRoot(rootInv, _neck);
            _qHead = BindInRoot(rootInv, _head);
            _qLFoot = BindInRoot(rootInv, _lFoot);
            _qRFoot = BindInRoot(rootInv, _rFoot);

            // Limbs: auto-measure actual bind bone direction (works identically for T-Pose, A-Pose, or Idle frame 0!)
            // and rotate bind pose into ProceduralHumanoid's straight-down (0, -1, 0) rest pose.
            _qLUArm = DownAlignedBind(rootInv, _lUArm, _lLArm);
            _qLLArm = DownAlignedBind(rootInv, _lLArm, _lHand);
            _qLHand = _lHand != null && _lLArm != null ? AlignDirToDown(rootInv, _lLArm.position, _lHand.position, _lHand.rotation) : Quaternion.identity;

            _qRUArm = DownAlignedBind(rootInv, _rUArm, _rLArm);
            _qRLArm = DownAlignedBind(rootInv, _rLArm, _rHand);
            _qRHand = _rHand != null && _rLArm != null ? AlignDirToDown(rootInv, _rLArm.position, _rHand.position, _rHand.rotation) : Quaternion.identity;

            _qLULeg = DownAlignedBind(rootInv, _lULeg, _lLLeg);
            _qLLLeg = DownAlignedBind(rootInv, _lLLeg, _lFoot);

            _qRULeg = DownAlignedBind(rootInv, _rULeg, _rLLeg);
            _qRLLeg = DownAlignedBind(rootInv, _rLLeg, _rFoot);

            _calibrated = true;
        }

        private static Quaternion BindInRoot(Quaternion rootInv, Transform bone)
        {
            return bone != null ? rootInv * bone.rotation : Quaternion.identity;
        }

        private static Quaternion DownAlignedBind(Quaternion rootInv, Transform parentBone, Transform childBone)
        {
            if (parentBone == null) return Quaternion.identity;
            if (childBone == null) return rootInv * parentBone.rotation;
            return AlignDirToDown(rootInv, parentBone.position, childBone.position, parentBone.rotation);
        }

        private static Quaternion AlignDirToDown(Quaternion rootInv, Vector3 fromWorld, Vector3 toWorld, Quaternion boneWorldRot)
        {
            Vector3 dirWorld = toWorld - fromWorld;
            if (dirWorld.sqrMagnitude < 1e-6f) return rootInv * boneWorldRot;
            Vector3 dirInRoot = (rootInv * dirWorld).normalized;
            Quaternion toDown = Quaternion.FromToRotation(dirInRoot, Vector3.down);
            return toDown * (rootInv * boneWorldRot);
        }

        private void LateUpdate()
        {
            if (!_calibrated || _hum == null || _anim == null || _mixRoot == null || _hips == null) return;
            if (_hum.HipsPivot == null) return;

            bool wantUpper = _hum.NeedsProceduralRetarget(_animatorHandlesCrouchAndRoll);
            bool wantLower = wantUpper && _hum.NeedsLowerBodyProceduralRetarget(_animatorHandlesCrouchAndRoll);
            float dt = Time.deltaTime;
            _upperBlend = Mathf.MoveTowards(_upperBlend, wantUpper ? 1f : 0f, dt * (wantUpper ? 11.5f : 7.5f));
            _lowerBlend = Mathf.MoveTowards(_lowerBlend, wantLower ? 1f : 0f, dt * (wantLower ? 11.5f : 7.5f));

            Quaternion humInv = Quaternion.Inverse(_hum.transform.rotation);
            Quaternion mixRot = _mixRoot.rotation;

            if (_upperBlend <= 0.001f && _lowerBlend <= 0.001f)
            {
                // Subtle natural head-look IK on top of Mixamo Idle/Walk clips when looking at nearby NPCs/shops
                float lookW = _hum.MocapActionPlaying ? 0f : Mathf.Clamp01(_hum.LookIkWeight) * 0.65f;
                if (lookW > 0.01f && _head != null && _hum.HeadPivot != null)
                {
                    Quaternion headTarget = mixRot * (humInv * _hum.HeadPivot.rotation) * _qHead;
                    _head.rotation = Quaternion.Slerp(_head.rotation, headTarget, lookW);
                }
                return;
            }

            float wUpper = Mathf.SmoothStep(0f, 1f, _upperBlend);
            float wLower = Mathf.SmoothStep(0f, 1f, _lowerBlend);

            Quaternion qHipsProc = humInv * _hum.HipsPivot.rotation;

            // 1. Pelvis world position & rotation (full weight for Prayer/Sports/Sitting/Swimming/Pickup-Crouch;
            //    during standing walk-carry, Mixamo's locomotion drives pelvis & legs!)
            if (wLower > 0.001f)
            {
                Vector3 procHipsDelta = _hum.HipsPivot.localPosition - new Vector3(0f, _hum.HipsRestLocalY, 0f);
                Vector3 targetHipsLocal = _bindHipsLocalPos + procHipsDelta * _hipsHeightScale;
                _hips.position = Vector3.Lerp(_hips.position, _mixRoot.TransformPoint(targetHipsLocal), wLower);
                ApplyBone(_hips, mixRot, qHipsProc, _qHips, wLower);
            }

            // 2. Curved multi-segment spine (splits ProceduralHumanoid's Spine bend smoothly across Spine + Chest + UpperChest)
            Quaternion qSpineFull = _hum.SpinePivot != null ? humInv * _hum.SpinePivot.rotation : qHipsProc;
            if (_chest != null)
            {
                Quaternion qSpineHalf = Quaternion.Slerp(qHipsProc, qSpineFull, 0.52f);
                ApplyBone(_spine, mixRot, qSpineHalf, _qSpine, wUpper);
                if (_upperChest != null)
                {
                    Quaternion qChestMid = Quaternion.Slerp(qHipsProc, qSpineFull, 0.80f);
                    ApplyBone(_chest, mixRot, qChestMid, _qChest, wUpper);
                    ApplyBone(_upperChest, mixRot, qSpineFull, _qUpperChest, wUpper);
                }
                else
                {
                    ApplyBone(_chest, mixRot, qSpineFull, _qChest, wUpper);
                }
            }
            else
            {
                ApplyBone(_spine, mixRot, qSpineFull, _qSpine, wUpper);
            }

            // 3. Neck & Head
            if (_hum.NeckPivot != null) ApplyBone(_neck, mixRot, humInv * _hum.NeckPivot.rotation, _qNeck, wUpper);
            if (_hum.HeadPivot != null) ApplyBone(_head, mixRot, humInv * _hum.HeadPivot.rotation, _qHead, wUpper);

            // 4. Arms & Hands (Basketball shot/pass, Namaz Kıyam/Rükû/Secde, Carrying boxes, Abdest, Fishing, Weapons!)
            if (_hum.LeftShoulderPivot != null) ApplyBone(_lUArm, mixRot, humInv * _hum.LeftShoulderPivot.rotation, _qLUArm, wUpper);
            if (_hum.LeftElbowPivot != null)
            {
                Quaternion qLElbow = humInv * _hum.LeftElbowPivot.rotation;
                ApplyBone(_lLArm, mixRot, qLElbow, _qLLArm, wUpper);
                ApplyBone(_lHand, mixRot, qLElbow, _qLHand, wUpper);
            }

            if (_hum.RightShoulderPivot != null) ApplyBone(_rUArm, mixRot, humInv * _hum.RightShoulderPivot.rotation, _qRUArm, wUpper);
            if (_hum.RightElbowPivot != null)
            {
                Quaternion qRElbow = humInv * _hum.RightElbowPivot.rotation;
                ApplyBone(_rLArm, mixRot, qRElbow, _qRLArm, wUpper);
                ApplyBone(_rHand, mixRot, qRElbow, _qRHand, wUpper);
            }

            // 5. Legs & Feet (Football kicks, Basketball jump, Sitting 90°, Cycling pedals, Namaz kneeling, Swimming kick!)
            if (wLower > 0.001f)
            {
                if (_hum.LeftHipPivot != null) ApplyBone(_lULeg, mixRot, humInv * _hum.LeftHipPivot.rotation, _qLULeg, wLower);
                if (_hum.LeftKneePivot != null) ApplyBone(_lLLeg, mixRot, humInv * _hum.LeftKneePivot.rotation, _qLLLeg, wLower);
                if (_hum.LeftAnklePivot != null) ApplyBone(_lFoot, mixRot, humInv * _hum.LeftAnklePivot.rotation, _qLFoot, wLower);

                if (_hum.RightHipPivot != null) ApplyBone(_rULeg, mixRot, humInv * _hum.RightHipPivot.rotation, _qRULeg, wLower);
                if (_hum.RightKneePivot != null) ApplyBone(_rLLeg, mixRot, humInv * _hum.RightKneePivot.rotation, _qRLLeg, wLower);
                if (_hum.RightAnklePivot != null) ApplyBone(_rFoot, mixRot, humInv * _hum.RightAnklePivot.rotation, _qRFoot, wLower);
            }

            // 6. Anchor active Tennis Racket directly into Mixamo's real RightHand palm!
            Transform racket = _hum.ActiveTennisRacket;
            if (racket != null && racket.gameObject.activeInHierarchy && _rHand != null)
            {
                Vector3 handDir = _rLArm != null && (_rHand.position - _rLArm.position).sqrMagnitude > 1e-5f
                    ? (_rHand.position - _rLArm.position).normalized
                    : _rHand.up;
                Vector3 palmCenter = _rHand.position + handDir * (0.055f * _mixRoot.lossyScale.y);
                Vector3 racketUp = racket.up;
                racket.position = palmCenter - racketUp * (0.09f * _hum.transform.lossyScale.y);
            }
        }

        private static void ApplyBone(Transform bone, Quaternion mixRot, Quaternion procInRoot, Quaternion bindInRoot, float weight)
        {
            if (bone == null) return;
            Quaternion target = mixRot * procInRoot * bindInRoot;
            bone.rotation = weight >= 0.999f ? target : Quaternion.Slerp(bone.rotation, target, weight);
        }
    }
}
