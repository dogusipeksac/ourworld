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
        private bool _ownsCulling;
        private AnimatorCullingMode _previousCulling;

        // CullUpdateTransforms can restore the Animator pose at camera culling, after LateUpdate.
        // Keep full evaluation only while a procedural layer owns visible bones.
        private void SetPoseEvaluation(bool active)
        {
            if (_anim == null || active == _ownsCulling) return;
            if (active)
            {
                _previousCulling = _anim.cullingMode;
                _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            else if (_anim.cullingMode == AnimatorCullingMode.AlwaysAnimate)
                _anim.cullingMode = _previousCulling;
            _ownsCulling = active;
        }
        /// <summary>HandGripLayer poses fingers after this component; the Animator must not restore them at culling.</summary>
        internal bool KeepPose { get; set; }
        private Vector3 _leftPalm, _rightPalm;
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

        /// <summary>Hangs worn gear on a bone of the visible body. The gear is modelled standing upright: +Y up, +Z forward, origin at the joint.</summary>
        internal bool Wear(Transform gear, HumanBodyBones joint)
        {
            if (!_calibrated) return false;
            Transform bone; Quaternion bind;
            switch (joint)
            {
                case HumanBodyBones.Head: bone = _head; bind = _qHead; break;
                case HumanBodyBones.LeftFoot: bone = _lFoot; bind = _qLFoot; break;
                case HumanBodyBones.RightFoot: bone = _rFoot; bind = _qRFoot; break;
                case HumanBodyBones.LeftHand when _lHand != null: bone = _lHand; bind = _qLHand; break;
                case HumanBodyBones.RightHand when _rHand != null: bone = _rHand; bind = _qRHand; break;
                case HumanBodyBones.UpperChest when _upperChest != null: bone = _upperChest; bind = _qUpperChest; break;
                case HumanBodyBones.Chest when _chest != null: bone = _chest; bind = _qChest; break;
                default: bone = _spine; bind = _qSpine; break;
            }
            if (bone == null) return false;
            gear.SetParent(bone, false);
            gear.localPosition = Vector3.zero;
            gear.localRotation = Quaternion.Inverse(bind);
            Vector3 s = bone.lossyScale;
            gear.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            return true;
        }

        internal Vector3 PalmPosition(bool left)
        {
            Transform hand = left ? _lHand : _rHand;
            return hand.TransformPoint(left ? _leftPalm : _rightPalm);
        }

        private void OnDisable()
        {
            SetPoseEvaluation(false);
            _upperBlend = 0f;
            _lowerBlend = 0f;
        }

        public static MixamoPoseRetargeter Attach(GameObject host, ProceduralHumanoid hum, Animator anim, Transform mixRoot, bool animatorHandlesCrouchAndRoll)
        {
            if (host == null || hum == null || anim == null || !anim.isHuman) return null;
            MixamoPoseRetargeter r = host.GetComponent<MixamoPoseRetargeter>();
            if (r == null) r = host.AddComponent<MixamoPoseRetargeter>();
            r.Initialize(hum, anim, mixRoot != null ? mixRoot : anim.transform, animatorHandlesCrouchAndRoll);
            hum.ActionClips = MixamoActionClipPlayer.Attach(host, anim);
            if (!host.TryGetComponent(out HandGripLayer grip)) grip = host.AddComponent<HandGripLayer>();
            grip.Bind(anim, hum, r);
            return r;
        }

        public void Initialize(ProceduralHumanoid hum, Animator anim, Transform mixRoot, bool animatorHandlesCrouchAndRoll)
        {
            _hum = hum;
            _anim = anim;
            _mixRoot = mixRoot != null ? mixRoot : anim.transform;
            _animatorHandlesCrouchAndRoll = animatorHandlesCrouchAndRoll;

            // Only the Player (on-foot or seated behind the wheel) needs CullUpdateTransforms;
            // ALL NPCs use CullCompletely so off-screen/behind-camera NPCs cost 0.00 ms of Mecanim & skinning on Android!
            bool isPlayer = hum != null && (hum.GetComponentInParent<PlayerFootController>() != null || hum.GetComponent<SeatedPlayerDriverSkin>() != null);
            _anim.cullingMode = isPlayer ? AnimatorCullingMode.CullUpdateTransforms : AnimatorCullingMode.CullCompletely;
            SkinnedMeshRenderer[] smrs = _mixRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (!_mixRoot.name.StartsWith("MixamoSkin_", System.StringComparison.Ordinal)) CharacterLook.WearPlayer(smrs); // Remy: the player and copies of the player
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

            _leftPalm = PalmOffset(_lLArm, _lHand, HumanBodyBones.LeftMiddleProximal);
            _rightPalm = PalmOffset(_rLArm, _rHand, HumanBodyBones.RightMiddleProximal);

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
            ApplyPose(Time.deltaTime);
            if (_hum != null && _hum.SportLocomotion) KeepFeetOnCourt();
        }

        /// <summary>Crouches of the jump clips lower the pelvis more than these legs bend: stand on the sand, not in it. A dive is left alone.</summary>
        private void KeepFeetOnCourt()
        {
            if (!_calibrated || _hips == null || _lFoot == null || _rFoot == null || _hum.DivingForBall) return;
            float floor = _hum.transform.position.y, scale = _hum.transform.lossyScale.y;
            float low = float.MaxValue;
            for (int i = 0; i < 2; i++)
            {
                Transform foot = i == 0 ? _lFoot : _rFoot;
                low = Mathf.Min(low, foot.position.y - 0.05f * scale);
                if (foot.childCount > 0) low = Mathf.Min(low, foot.GetChild(0).position.y);
            }
            float sunk = floor - low;
            if (sunk > 0.002f) _hips.position += Vector3.up * Mathf.Min(sunk, 0.3f * scale);
        }

        private Vector3 _reachLean;      // extra trunk rotation (root space axis * degrees) for bodies with shorter arms

        /// <summary>People lean from the hips and turn a shoulder forward when a handle is a few centimetres too far.</summary>
        private void LeanIntoReach(float weight, float dt)
        {
            Vector3 want = Vector3.zero;
            if (_spine != null) want = Shortfall(_lUArm, _lLArm, _lHand, _leftPalm, _hum.LeftContact) + Shortfall(_rUArm, _rLArm, _rHand, _rightPalm, _hum.RightContact);
            want = Vector3.ClampMagnitude(want, 17f);
            _reachLean = Vector3.Lerp(_reachLean, want, 1f - Mathf.Exp(-9f * dt));
            float angle = _reachLean.magnitude;
            if (angle < 0.2f) return;
            Vector3 axis = _mixRoot.rotation * (_reachLean / angle);
            Quaternion neck = _neck != null ? _neck.rotation : Quaternion.identity;
            _spine.rotation = Quaternion.AngleAxis(angle * weight, axis) * _spine.rotation;
            // Eyes stay on the work instead of dropping with the chest.
            if (_neck != null) _neck.rotation = Quaternion.Slerp(_neck.rotation, neck, 0.7f);
        }

        private Vector3 Shortfall(Transform upper, Transform lower, Transform hand, Vector3 palm, in ProceduralHumanoid.PalmContact contact)
        {
            if (contact.weight < 0.5f || upper == null || lower == null || hand == null) return Vector3.zero;
            Vector3 shoulder = upper.position, to = contact.point - shoulder, lever = shoulder - _spine.position;
            float arm = Vector3.Distance(shoulder, lower.position) + Vector3.Distance(lower.position, hand.position) + Vector3.Distance(hand.position, hand.TransformPoint(palm)) * 0.75f;
            float missing = to.magnitude - arm * 0.97f;
            // The current lean is not in the pose yet, so this is the full amount needed; far targets are not worth bowing for.
            if (missing <= 0f || missing > 0.35f) return Vector3.zero;
            Vector3 axis = Vector3.Cross(lever, to);
            float across = axis.magnitude / Mathf.Max(0.01f, to.magnitude);      // lever arm that actually shortens the distance
            if (across < 0.08f) return Vector3.zero;
            return Quaternion.Inverse(_mixRoot.rotation) * axis.normalized * (missing / across * Mathf.Rad2Deg * contact.weight);
        }

#if UNITY_EDITOR
        public float PreviewBlend => _upperBlend;
        public void PreviewPose(float dt) => ApplyPose(dt);
#endif

        private void ApplyPose(float dt)
        {
            if (!_calibrated || _hum == null || _anim == null || _mixRoot == null || _hips == null) return;
            if (_hum.HipsPivot == null) return;

            bool wantUpper = _hum.NeedsProceduralRetarget(_animatorHandlesCrouchAndRoll);
            bool wantLower = wantUpper && _hum.NeedsLowerBodyProceduralRetarget(_animatorHandlesCrouchAndRoll);
            float inRate = (_hum.ProceduralSportActionPlaying || _hum.IsMovingPunchRetargeting) ? 30f : 11.5f;
            _upperBlend = Mathf.MoveTowards(_upperBlend, wantUpper ? 1f : 0f, dt * (wantUpper ? inRate : 7.5f));
            _lowerBlend = Mathf.MoveTowards(_lowerBlend, wantLower ? 1f : 0f, dt * (wantLower ? inRate : 7.5f));
            if (_hum.SportLocomotion && !wantLower && _hum.ActionClips != null && _hum.ActionClips.IsPlaying)
            {
                // Sport match: cross-fade the procedural court gait directly against the mocap clip's own fade so a
                // shot/kick clip flows back into the running legs instead of dipping through Animator idle/forward-run.
                float procW = 1f - Mathf.Clamp01(_hum.ActionClips.Weight);
                _upperBlend = Mathf.Max(procW, wantUpper ? _upperBlend : 0f);
                _lowerBlend = procW;
            }

            SetPoseEvaluation(_upperBlend > 0.001f || _lowerBlend > 0.001f || KeepPose);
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

            // Direct analytical 2-bone Mixamo Weapon Hold IK (runs over BOTH standing Mixamo legs AND crouched procedural legs!)
            if (_hum.WeaponAimBlend > 0.01f && _rUArm != null && _rLArm != null && _rHand != null && _lUArm != null && _lLArm != null && _lHand != null)
            {
                if (wLower > 0.001f)
                {
                    if (_hum.LeftHipPivot != null) ApplyBone(_lULeg, mixRot, humInv * _hum.LeftHipPivot.rotation, _qLULeg, wLower);
                    if (_hum.LeftKneePivot != null) ApplyBone(_lLLeg, mixRot, humInv * _hum.LeftKneePivot.rotation, _qLLLeg, wLower);
                    if (_hum.LeftAnklePivot != null) ApplyBone(_lFoot, mixRot, humInv * _hum.LeftAnklePivot.rotation, _qLFoot, wLower);
                    if (_hum.RightHipPivot != null) ApplyBone(_rULeg, mixRot, humInv * _hum.RightHipPivot.rotation, _qRULeg, wLower);
                    if (_hum.RightKneePivot != null) ApplyBone(_rLLeg, mixRot, humInv * _hum.RightKneePivot.rotation, _qRLLeg, wLower);
                    if (_hum.RightAnklePivot != null) ApplyBone(_rFoot, mixRot, humInv * _hum.RightAnklePivot.rotation, _qRFoot, wLower);
                }
                float weaponW = Mathf.Clamp01(wUpper * _hum.WeaponAimBlend);
                ApplyDirectMixamoWeaponHold(mixRot, weaponW);
                return;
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

            // Rotations alone cannot preserve world-space contacts across different arm lengths.
            LeanIntoReach(wUpper, dt);
            CorrectPalm(_lUArm, _lLArm, _lHand, _leftPalm, _hum.LeftContact, wUpper);
            CorrectPalm(_rUArm, _rLArm, _rHand, _rightPalm, _hum.RightContact, wUpper);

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
                if (_hum.Grip != null) _hum.Grip.Hold(false, HandHold.Rod(racket, Vector3.up * 0.09f, Vector3.up, 0.016f, 0.02f, 1));
            }
        }

        private void ApplyDirectMixamoWeaponHold(Quaternion mixRot, float weight)
        {
            bool isLong = _hum.WeaponIsLongGun;
            float longW = isLong ? 1f : 0f;
            float runW = Mathf.Clamp01(_hum.WeaponRunBlend);
            float recoil = Mathf.Clamp01(_hum.WeaponRecoilKick);
            float reload = Mathf.Clamp01(_hum.WeaponReloadPhase);
            float reloadDip = reload > 0.005f ? Mathf.Sin(reload * Mathf.PI) : 0f;
            float pitchDeg = Mathf.Clamp(_hum.WeaponAimPitchDeg, -42f, 42f);

            // 1. Stabilize Spine / Chest / UpperChest over Mixamo's running legs so the weapon never twists off-target!
            // Rifle stance: stock shoulder back, support shoulder toward the target, otherwise the left arm cannot reach the forend.
            float torsoYaw = Mathf.Lerp(-6f, 24f, longW) - runW * 5f;
            float torsoPitch = 4f + runW * 7f - recoil * 3f + Mathf.Clamp(pitchDeg * 0.25f, -10f, 10f);
            Quaternion qTorso = Quaternion.Euler(torsoPitch, torsoYaw, 0f);
            if (_chest != null)
            {
                ApplyBone(_spine, mixRot, Quaternion.Slerp(Quaternion.identity, qTorso, 0.45f), _qSpine, weight);
                if (_upperChest != null)
                {
                    ApplyBone(_chest, mixRot, Quaternion.Slerp(Quaternion.identity, qTorso, 0.78f), _qChest, weight);
                    ApplyBone(_upperChest, mixRot, qTorso, _qUpperChest, weight);
                }
                else
                {
                    ApplyBone(_chest, mixRot, qTorso, _qChest, weight);
                }
            }
            else
            {
                ApplyBone(_spine, mixRot, qTorso, _qSpine, weight);
            }

            // Keep neck & head aligned downrange tracking vertical aim pitch
            Quaternion qHeadAim = Quaternion.Euler(Mathf.Clamp(pitchDeg * 0.55f, -22f, 22f), 0f, Mathf.Lerp(0f, 4f, longW) * (1f - runW));
            ApplyBone(_neck, mixRot, Quaternion.Slerp(qTorso, qHeadAim, 0.55f), _qNeck, weight);
            ApplyBone(_head, mixRot, qHeadAim, _qHead, weight);

            // 2. Compute crisp weapon orientation (tactical low-ready cant + stride bob while sprinting, snaps straight on fire/ADS)
            float bobPhase = Time.time * 10.5f;
            float bobX = Mathf.Cos(bobPhase) * 0.022f * runW;
            float bobY = Mathf.Sin(bobPhase * 2f) * 0.018f * runW;
            float recoilPitch = recoil * Mathf.Lerp(10.5f, 7.2f, longW);

            float cantPitch = runW * (isLong ? 11f : 13f);
            float cantYaw = -runW * (isLong ? 24f : 10f);
            float cantRoll = runW * (isLong ? 11f : 4f);

            Quaternion aimRot = mixRot * Quaternion.Euler(
                pitchDeg - recoilPitch + reloadDip * 18f + cantPitch,
                cantYaw,
                reloadDip * -16f + cantRoll);

            Vector3 aimFwd = aimRot * Vector3.forward;
            Vector3 aimRight = aimRot * Vector3.right;
            Vector3 aimUp = aimRot * Vector3.up;

            // 3. Measure Mixamo's REAL live shoulder positions & bone lengths after torso stabilization (scale-invariant!)
            Vector3 rShPos = _rUArm.position;
            Vector3 lShPos = _lUArm.position;
            Vector3 shMid = (rShPos + lShPos) * 0.5f;
            float rL1 = Mathf.Max(0.14f, Vector3.Distance(rShPos, _rLArm.position));
            float rL2 = Mathf.Max(0.14f, Vector3.Distance(_rLArm.position, _rHand.position));
            float lL1 = Mathf.Max(0.14f, Vector3.Distance(lShPos, _lLArm.position));
            float lL2 = Mathf.Max(0.14f, Vector3.Distance(_lLArm.position, _lHand.position));
            float armReach = Mathf.Max(0.42f, rL1 + rL2);

            // Long gun: grip sits directly in front of right shoulder pocket so buttstock nests against chest cleanly.
            // Pistol: extended two-handed stance centered cleanly in front of chest.
            Vector3 gripLong = rShPos
                + aimFwd * (armReach * 0.52f - recoil * 0.042f)
                - aimRight * (armReach * 0.14f)
                - aimUp * (armReach * 0.14f);
            Vector3 gripPistol = shMid
                + aimFwd * (armReach * 0.76f - recoil * 0.045f)
                + aimRight * (armReach * 0.04f)
                - aimUp * (armReach * 0.05f);

            Vector3 gripPos = Vector3.Lerp(gripPistol, gripLong, longW)
                + aimRight * bobX
                + aimUp * (bobY - reloadDip * 0.08f);

            // Foregrip / support hand target
            float foreFwd = isLong ? Mathf.Clamp(_hum.WeaponForegripForward, 0.22f, 0.36f) : 0f;
            Vector3 leftGripTarget = isLong
                ? gripPos + aimFwd * foreFwd + aimUp * 0.015f - aimRight * 0.018f
                : gripPos - aimFwd * 0.016f - aimRight * 0.026f - aimUp * 0.022f;

            if (reload > 0.02f)
            {
                int reloadStyle = _hum.WeaponReloadStyle;
                if (reloadStyle == 1)
                {
                    // Shotgun shell-by-shell feed: rhythmic dips from belt pouch into underside loading port
                    float shellPhase = Mathf.Repeat(reload * 3f, 1f);
                    float shellDip = Mathf.Sin(shellPhase * Mathf.PI);
                    leftGripTarget = gripPos + aimFwd * 0.14f
                        - aimUp * (0.04f + shellDip * 0.26f)
                        - aimRight * (0.03f + shellDip * 0.08f);
                }
                else if (reloadStyle == 2)
                {
                    // Sniper reload: 0..0.72 left-hand mag swap, 0.72..1.0 right-hand bolt rack
                    if (reload < 0.72f)
                    {
                        float magNorm = reload / 0.72f;
                        float pull = Mathf.Sin(Mathf.Clamp01(magNorm * 1.25f) * Mathf.PI);
                        leftGripTarget = gripPos + aimFwd * 0.14f
                            - aimUp * (0.06f + pull * 0.28f)
                            - aimRight * (0.04f + pull * 0.08f);
                    }
                    else
                    {
                        float boltCycle = Mathf.Clamp01((reload - 0.72f) / 0.28f);
                        float liftW = Mathf.Sin(boltCycle * Mathf.PI);
                        float pullBack = Mathf.Sin(Mathf.Clamp01((boltCycle - 0.15f) / 0.70f) * Mathf.PI);
                        gripPos += aimUp * (0.055f * liftW) + aimRight * (0.05f * liftW) + aimFwd * (0.045f - 0.070f * pullBack);
                    }
                }
                else
                {
                    float pull = Mathf.Sin(Mathf.Clamp01(reload * 1.45f) * Mathf.PI);
                    leftGripTarget = gripPos + aimFwd * (isLong ? 0.12f : 0.01f)
                        - aimUp * (0.06f + pull * 0.30f)
                        - aimRight * (0.04f + pull * 0.08f);
                }
            }
            else if (_hum.WeaponActionKind == 1 && _hum.WeaponActionPhase > 0.005f)
            {
                // Shotgun pump cycle: support hand slides forend back and forward
                float pumpBack = Mathf.Sin(_hum.WeaponActionPhase * Mathf.PI);
                leftGripTarget -= aimFwd * (pumpBack * 0.095f);
            }
            else if (_hum.WeaponActionKind == 2 && _hum.WeaponActionPhase > 0.005f)
            {
                // Sniper bolt-action cycle: firing hand lifts to bolt handle and cycles back-forward
                float act = _hum.WeaponActionPhase;
                float liftW = Mathf.Sin(act * Mathf.PI);
                float pullBack = Mathf.Sin(Mathf.Clamp01((act - 0.15f) / 0.70f) * Mathf.PI);
                gripPos += aimUp * (0.055f * liftW) + aimRight * (0.05f * liftW) + aimFwd * (0.045f - 0.070f * pullBack);
            }

            // Grenade: the free hand whips past the head, follows the throw down and returns to the weapon.
            float lob = _hum.WeaponLobPhase, lobW = 0f;
            if (lob < 1f)
            {
                lobW = Mathf.SmoothStep(0f, 1f, lob / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (lob - 0.55f) / 0.45f));
                float swing = Mathf.SmoothStep(0f, 1f, (lob - 0.10f) / 0.45f);
                Vector3 outHand = lShPos + (aimFwd * Mathf.Lerp(0.42f, 0.86f, Mathf.Sin(swing * Mathf.PI * 0.75f)) + aimUp * Mathf.Lerp(0.72f, -0.18f, swing) - aimRight * 0.12f) * (lL1 + lL2);
                leftGripTarget = Vector3.Lerp(leftGripTarget, outHand, lobW);
            }

            // Offset targets from palm center back to wrist joint so Mixamo's fingers wrap directly onto the grip & foregrip!
            float wristBack = 0.052f * Mathf.Max(0.6f, _mixRoot.lossyScale.y);
            Vector3 rWristTarget = gripPos - aimFwd * wristBack;
            Vector3 lWristTarget = isLong
                ? leftGripTarget - aimRight * (wristBack * 0.55f) - aimUp * (wristBack * 0.70f)
                : leftGripTarget - aimFwd * wristBack;

            // 4. Solve exact analytical 2-bone IK directly on Mixamo's real Right & Left arm chains
            SolveMixamoTwoBoneIk(_rUArm, _rLArm, _rHand, rL1, rL2, rWristTarget, aimRight * 0.76f - aimUp * 0.65f, weight);
            SolveMixamoTwoBoneIk(_lUArm, _lLArm, _lHand, lL1, lL2, lWristTarget, -aimRight * 0.45f - aimUp * 0.89f, weight);

            // Zero-twist calibrated wrist orientation (thumb-up pistol grip on right hand; palm-under rifle cradle / cup on left hand)
            Quaternion rHandTarget = aimRot * Quaternion.Euler(-90f, 0f, 0f) * _qRHand;
            _rHand.rotation = weight >= 0.999f ? rHandTarget : Quaternion.Slerp(_rHand.rotation, rHandTarget, weight);
            Quaternion lHandLocal = isLong ? Quaternion.Euler(-90f, 18f, -55f) : Quaternion.Euler(-90f, 0f, 0f);
            Quaternion lHandTarget = aimRot * lHandLocal * _qLHand;
            _lHand.rotation = Quaternion.Slerp(_lHand.rotation, lHandTarget, weight * (1f - lobW));      // the throwing hand follows its forearm

            if (_hum.Grip != null)
            {
                _hum.Grip.Hold(false, HandHold.Fingers(0.017f, 1f));
                _hum.Grip.Hold(true, HandHold.Fingers(isLong ? 0.026f : 0.030f));
            }

            // 5. Anchor 3D weapon directly into the solved Right Hand palm in this exact LateUpdate frame (zero lag!)
            Vector3 solvedGripPos = Vector3.Lerp(gripPos, _rHand.position + aimFwd * wristBack, 0.85f);
            _hum.SetWeaponGripWorldPose(solvedGripPos, aimRot);
            // Support hand cradles the forend from below; while it is away (magazine, shells) only its fingers are shaped.
            if (_hum.Grip != null && isLong && reload <= 0.02f && lobW < 0.02f)
            {
                float slide = Vector3.Dot(leftGripTarget - gripPos, aimFwd);
                _hum.Grip.Hold(true, HandHold.Rod(null, solvedGripPos + aimFwd * slide + aimUp * 0.030f, aimFwd, 0.030f, 0.16f).Under());
            }

            Transform weaponTf = _hum.ActiveWeaponTransform;
            if (weaponTf != null && weaponTf.gameObject.activeInHierarchy)
            {
                Quaternion finalGunRot = aimRot * Quaternion.Euler(_hum.ActiveWeaponGripEuler);
                weaponTf.SetPositionAndRotation(solvedGripPos + finalGunRot * _hum.ActiveWeaponGripOffset, finalGunRot);
            }
        }

        private Vector3 PalmOffset(Transform elbow, Transform hand, HumanBodyBones finger)
        {
            if (hand == null || elbow == null) return Vector3.zero;
            Transform knuckle = _anim.GetBoneTransform(finger);
            Vector3 offset = knuckle != null ? (knuckle.position - hand.position) * 0.7f
                                             : (hand.position - elbow.position) * 0.2f;
            return hand.InverseTransformVector(offset);
        }

        private static void CorrectPalm(Transform upper, Transform mid, Transform hand, Vector3 offset,
            ProceduralHumanoid.PalmContact contact, float blend)
        {
            float weight = contact.weight * blend;
            if (weight <= 0.001f || upper == null || mid == null || hand == null) return;
            // Treat forearm + palm as one rigid link so a correction never twists the wrist.
            float arm = Vector3.Distance(upper.position, mid.position);
            float forearm = Vector3.Distance(mid.position, hand.TransformPoint(offset));
            if (arm < 0.01f || forearm < 0.01f) return;
            SolveMixamoTwoBoneIk(upper, mid, hand, arm, forearm, contact.point, contact.pole, weight, offset);
        }

        internal static void SolveMixamoTwoBoneIk(
            Transform upper, Transform mid, Transform end,
            float len1, float len2,
            Vector3 targetPos, Vector3 poleDir, float weight, Vector3 endOffset = default)
        {
            if (upper == null || mid == null || end == null || weight <= 0.001f) return;

            Quaternion origUpper = upper.rotation;
            Quaternion origMid = mid.rotation;

            Vector3 upperPos = upper.position;
            Vector3 toTarget = targetPos - upperPos;
            float rawDist = toTarget.magnitude;
            if (rawDist < 1e-4f) return;

            float minDist = Mathf.Abs(len1 - len2) + 0.015f;
            float maxDist = (len1 + len2) * 0.992f;
            float dist = Mathf.Clamp(rawDist, minDist, maxDist);
            Vector3 dir = toTarget / rawDist;

            float cosA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

            Vector3 bend = poleDir - dir * Vector3.Dot(poleDir, dir);
            if (bend.sqrMagnitude < 1e-4f) bend = Vector3.Cross(dir, Vector3.up);
            if (bend.sqrMagnitude < 1e-4f) bend = Vector3.right;
            bend.Normalize();

            Vector3 elbowPos = upperPos + dir * (len1 * cosA) + bend * (len1 * sinA);
            Vector3 desiredUpperDir = (elbowPos - upperPos).normalized;
            Vector3 desiredLowerDir = (upperPos + dir * dist - elbowPos).normalized;

            Vector3 curUpperDir = mid.position - upper.position;
            if (curUpperDir.sqrMagnitude > 1e-6f)
            {
                upper.rotation = Quaternion.FromToRotation(curUpperDir.normalized, desiredUpperDir) * upper.rotation;
            }

            Vector3 curLowerDir = end.TransformPoint(endOffset) - mid.position;
            if (curLowerDir.sqrMagnitude > 1e-6f)
            {
                mid.rotation = Quaternion.FromToRotation(curLowerDir.normalized, desiredLowerDir) * mid.rotation;
            }

            if (weight < 0.999f)
            {
                upper.rotation = Quaternion.Slerp(origUpper, upper.rotation, weight);
                mid.rotation = Quaternion.Slerp(origMid, mid.rotation, weight);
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
