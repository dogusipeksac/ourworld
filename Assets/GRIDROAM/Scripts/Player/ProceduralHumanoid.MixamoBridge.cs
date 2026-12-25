using OurWorld.World;
using UnityEngine;

namespace OurWorld.Player
{
    /// <summary>What a Mixamo skin can show for the current procedural state.</summary>
    public enum MixamoBridgeMode
    {
        Locomotion = 0,
        Unsupported = 1
    }

    /// <summary>
    /// Read-only view of the procedural rig's state & skeleton pivots for <see cref="MixamoNpcSkin"/>
    /// and <see cref="MixamoPoseRetargeter"/>: everyday walk/run/talk/wave clips play through Mixamo's
    /// Animator, while rich procedural & IK states (basketball, football, tennis, volleyball, mosque prayer,
    /// abdest, carrying boxes, sitting, driving, cycling, swimming, cat-petting, fishing, farming) are
    /// retargeted live onto the Mixamo Humanoid bones without hiding or swapping character meshes.
    /// </summary>
    public partial class ProceduralHumanoid
    {
        public Transform HipsPivot => hips;
        public Transform SpinePivot => spine;
        public Transform NeckPivot => neck;
        public Transform LeftShoulderPivot => lShoulder;
        public Transform LeftElbowPivot => lElbow;
        public Transform RightShoulderPivot => rShoulder;
        public Transform RightElbowPivot => rElbow;
        public Transform LeftHipPivot => lHip;
        public Transform LeftKneePivot => lKnee;
        public Transform LeftAnklePivot => lAnkle;
        public Transform RightHipPivot => rHip;
        public Transform RightKneePivot => rKnee;
        public Transform RightAnklePivot => rAnkle;
        public float HipsRestLocalY => hipsBaseY;
        public float LookIkWeight => _lookWeight;

        /// <summary>Mocap one-shot clip player on this character's Mixamo skin (null without a skin).</summary>
        public MixamoActionClipPlayer ActionClips { get; set; }

        /// <summary>Wrist, forearm and finger fitting on the visible body (null without a Mixamo skin).</summary>
        public HandGripLayer Grip { get; set; }

        /// <summary>Active firearm transform driven directly by MixamoPoseRetargeter's 2-bone weapon IK in LateUpdate.</summary>
        public Transform ActiveWeaponTransform { get; set; }
        public Vector3 ActiveWeaponGripOffset { get; set; }
        public Vector3 ActiveWeaponGripEuler { get; set; }
        public float WeaponForegripForward { get; set; } = 0.30f;
        /// <summary>0 = crisp tactical aim, 1 = sprinting low-ready weapon carry with rhythmic stride bob.</summary>
        public float WeaponRunBlend { get; set; }

        public bool WeaponAimActive => _weaponAimActive;
        public float WeaponAimBlend => _weaponAimBlend;
        public bool WeaponIsLongGun => _weaponIsLongGun;
        public float WeaponAimPitchDeg => _weaponAimPitchDeg;
        public float WeaponRecoilKick => _weaponRecoilKick;
        public float WeaponReloadPhase => _weaponReloadPhase;

        private const float LobDuration = 0.55f;
        private float _lobStarted = -10f;
        /// <summary>Support hand leaves the weapon and follows a grenade out; purely visual, the projectile is already on its way.</summary>
        public void PlayGrenadeLob() => _lobStarted = Time.time;
        /// <summary>0..1 while the throwing arm is out, 1 when it is back on the weapon.</summary>
        public float WeaponLobPhase => Mathf.Clamp01((Time.time - _lobStarted) / LobDuration);
        public int WeaponReloadStyle => _weaponReloadStyle;
        public int WeaponActionKind => _weaponActionKind;
        public float WeaponActionPhase => _weaponActionPhase;

        public void SetWeaponGripWorldPose(Vector3 pos, Quaternion rot)
        {
            WeaponGripWorldPos = pos;
            WeaponGripWorldRot = rot;
        }

        /// <summary>True while a mocap action clip poses the Mixamo body (head-look IK should stay off).</summary>
        public bool MocapActionPlaying => ActionClips != null && ActionClips.IsPlaying;

        public MixamoBridgeMode GetMixamoBridgeMode()
        {
            return NeedsProceduralRetarget(animatorHandlesCrouchAndRoll: false)
                ? MixamoBridgeMode.Unsupported
                : MixamoBridgeMode.Locomotion;
        }

        /// <summary>
        /// Live sport matches (basketball, football, volleyball, tennis…) set this on every participant: the whole
        /// Mixamo body then follows the procedural rig, whose gait is phase-locked to the real court speed and handles
        /// strafing/backpedalling. Mixamo's Animator only knows forward idle/walk/run, so on a court it slid sideways
        /// (or, for the seated match player whose Animator speed is 0, glided in Idle) and popped between
        /// Animator legs and procedural legs on every shot/pass. Mocap sport clips still show through while they play.
        /// </summary>
        public bool SportLocomotion { get; set; }

        /// <summary>Court-local planar velocity kept by live match movers so AI athletes accelerate, curve and brake
        /// instead of snapping to a new heading/speed each frame (state only; the rig itself never reads it).</summary>
        public Vector3 SportCourtVelocity { get; set; }

        /// <summary>
        /// Acceleration-limited step toward <paramref name="localTarget"/> for match AI (court-local space).
        /// Returns the new local position; <paramref name="speed"/>/<paramref name="localDir"/> describe the real motion.
        /// </summary>
        public Vector3 SteerCourtMove(Vector3 localPos, Vector3 localTarget, float maxSpeed, float approachGain,
            float dt, out float speed, out Vector3 localDir)
        {
            Vector3 delta = localTarget - localPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            Vector3 desired = dist > 0.14f ? delta * (Mathf.Min(maxSpeed, dist * approachGain) / dist) : Vector3.zero;
            Vector3 vel = SportCourtVelocity;
            vel.y = 0f;
            // Brake/cut harder than we accelerate, like a real athlete planting a foot.
            float accel = Vector3.Dot(desired, vel) < 0f || desired.sqrMagnitude < vel.sqrMagnitude ? 22f : 13f;
            vel = Vector3.MoveTowards(vel, desired, accel * Mathf.Max(0f, dt));
            if (vel.sqrMagnitude < 0.0004f && desired.sqrMagnitude < 0.0001f) vel = Vector3.zero;
            SportCourtVelocity = vel;
            speed = vel.magnitude;
            localDir = speed > 0.0001f ? vel / speed : Vector3.zero;
            return localPos + vel * dt;
        }

        /// <summary>Marks match athletes: sport locomotion on/off and (while the player watches/plays) full-rate posing.</summary>
        public static void SetSportMatchRigs(ProceduralHumanoid[] team, bool sportLocomotion, bool fullRatePose)
        {
            if (team == null) return;
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] == null) continue;
                team[i].SportLocomotion = sportLocomotion;
                team[i].AlwaysFullRatePose = fullRatePose;
            }
        }

        public bool NeedsProceduralRetarget(bool animatorHandlesCrouchAndRoll)
        {
            if (SportLocomotion && !MocapActionPlaying) return true;
            if (NeedsLowerBodyProceduralRetarget(animatorHandlesCrouchAndRoll)) return true;
            if (_hasDualAction || _dualLeftWeight > 0.02f || _dualRightWeight > 0.02f) return true;
            if (_carryLoadBlend > 0.02f || _carryReleaseTimer >= 0f || _carryThrowTimer >= 0f) return true;
            if (CarryableProp.CurrentlyHeld != null && CarryableProp.CurrentlyHeld.UsesRig(this)) return true;
            if (_consumeMode != 0 || _consumeWeight > 0.02f || _hasShelfReach || _shelfReachWeight > 0.02f) return true;
            if (_doorHandle != null || _weaponAimActive || _weaponAimBlend > 0.02f) return true;
            if (_punchTimer >= 0f && _movingPunchRetarget) return true;
            // The Mixamo wave clip is a 16-frame fragment (half a second of a 1.5 s wave), and the player's controller has none.
            if (_waveTimer >= 0f) return true;
            return false;
        }

        /// <summary>
        /// Returns true when Pelvis + Legs also need procedural retargeting (sitting, driving, cycling, swimming,
        /// mosque prayer, basketball/football/volleyball/tennis, kneeling/cat-petting, pickup/putdown crouch, knockdown, vault).
        /// Standing upper-body actions (walking while carrying a box, eating simit/drinking tea, aiming weapons) keep
        /// Mixamo's mocap locomotion on the legs while layering procedural IK onto Spine + Arms + Head!
        /// </summary>
        /// <summary>A procedural (non-mocap) sport action is playing: retargeters should blend in almost instantly
        /// so the short anticipation phase of a kick/shot is not swallowed by the cross-fade.</summary>
        public bool ProceduralSportActionPlaying => _sportAnimTimer >= 0f && !_sportClipActive;

        public bool NeedsLowerBodyProceduralRetarget(bool animatorHandlesCrouchAndRoll)
        {
            if (SportLocomotion && !MocapActionPlaying) return true;
            if (isSitting || isDrivingSeat || _autoSeatActive || _seatAmount > 0.02f || _seatedCheerTimer >= 0f) return true;
            if (_isSwimming || _cycling || _motorcyclePose) return true;
            if (_prayerStage != 0 || _prayerHandFade > 0.02f) return true;
            if ((_sportAnimTimer >= 0f && !_sportClipActive) || _tennisRacket != null) return true;
            if (_petFadeBlend > 0.02f || _kneelBlend > 0.02f || _kneelWeight > 0.02f) return true;
            if (CarryableProp.CurrentlyHeld != null && CarryableProp.CurrentlyHeld.UsesRig(this) && CarryableProp.CurrentlyHeld.PickupCrouch > 0.05f) return true;
            if (_hasDualAction && Mathf.Abs(_dualHipsDrop) > 0.04f) return true;
            if (_isLyingDown || _lyingBlend > 0.02f || _knockdownTimer >= 0f || _vaultTimer >= 0f) return true;
            if (_isSprintSliding || _slideBlend > 0.02f || KickPlaying) return true;
            // The dodge roll is always procedural: Mixamo's DiveRoll clip lasts ~3.9 s (with baked root travel) while the
            // gameplay roll lasts ~0.5 s, so the clip kept rolling/sliding after the player had already stood up.
            // A downloaded mocap roll clip (MixamoActionClipLibrary "DodgeRoll") is fitted to the gameplay duration instead.
            if (_dodgeRollTimer >= 0f && !_rollClipActive) return true;
            if (!animatorHandlesCrouchAndRoll && (_isCrouching || _crouchBlend > 0.02f)) return true;
            return false;
        }

        /// <summary>
        /// Safely clones a ProceduralHumanoid template (such as PlayerFootController.Humanoid, whose own
        /// renderers are hidden while Remy's MixamoVisualRoot is active) and ensures all body renderers on
        /// the clone are enabled and clean so spawned athletes, spectators, police & story NPCs are visible.
        /// </summary>
        public static ProceduralHumanoid CloneVisible(ProceduralHumanoid template, Transform parent)
        {
            if (template == null) return null;
            ProceduralHumanoid clone = Instantiate(template, parent);
            // CRITICAL: When the player is driving a car/bus, template.gameObject is inactive!
            // Always force the cloned NPC active so police officers & NPCs spawned while driving are NEVER invisible!
            clone.gameObject.SetActive(true);

            MixamoNpcSkin inheritedSkin = clone.GetComponent<MixamoNpcSkin>();
            if (inheritedSkin != null)
            {
                Destroy(inheritedSkin);
            }
            for (int i = clone.transform.childCount - 1; i >= 0; i--)
            {
                Transform ch = clone.transform.GetChild(i);
                if (ch != null && ch.name.StartsWith("MixamoSkin_", System.StringComparison.Ordinal))
                {
                    Destroy(ch.gameObject);
                }
            }

            Renderer[] rends = clone.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] != null) rends[i].enabled = true;
            }
            return clone;
        }

        public float BridgeSpeed => _speedMs;
        public bool BridgeGrounded => _grounded;
        public bool BridgeTalking => _talkingTimer > 0f;
        public bool BridgeWaving => _waveTimer >= 0f;
        public bool BridgeStartled => _startledTimer >= 0f;
        public bool BridgeHitReact => _hitReactTimer >= 0f;
        public bool BridgePunch => _punchTimer >= 0f;
    }
}
