using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Missions
{
    public enum TailWarningState
    {
        None,
        Safe,
        TooClose,
        TooFar
    }

    /// <summary>
    /// Data-driven mission runner supporting sequential steps, NPC dialogues, timers,
    /// vehicle enter/exit checks, tail distance monitoring, failure/retry, local save, and Free Roam.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        [Header("Data")]
        [SerializeField] private MissionCatalog missionCatalog;

        [Header("Scene Visuals")]
        [SerializeField] private ObjectiveBeacon objectiveBeacon;

        [Header("Timing")]
        [SerializeField] private float missionCompleteBannerSeconds = 2.6f;

        private MissionData _activeMission;
        private int _currentStepIndex = -1;
        private WorldAnchor _currentTargetAnchor;
        private bool _isFailed;
        private bool _isInFreeRoam;

        // Timer state
        private bool _hasActiveTimer;
        private float _remainingTime;

        // Tail state (ready for Mission 4)
        private float _tailGraceTimer;
        private TailWarningState _tailWarningState = TailWarningState.None;
        private float _swimStepTimer;
        private float _stealthWarnCooldown;
        private float _wantedWarnCooldown;
        private bool _evadeStepArmed;
        private bool _stepInteractionAnimating;
        private int _missionHardCollisions;
        private int _missionRetryCount;
        private float _currentStepTotalTime;
        private float _worstTimedStepRemainingRatio = 1f;
        private bool _missionHadVehicleDeliveryStep;
        private SedanVehicleController _trackedMissionVehicle;

        // Dialogue state
        private DialogueData _activeDialogue;
        private int _dialogueLineIndex;
        private Action _onDialogueCompleted;
        private bool _dialogueWaitingForChoice;

        public MissionCatalog Catalog => missionCatalog;
        public ObjectiveBeacon Beacon => objectiveBeacon;
        public int MissionHardCollisions => _missionHardCollisions;
        public int MissionRetryCount => _missionRetryCount;
        public float CurrentStepTotalTime => _currentStepTotalTime;
        public float WorstTimedStepRemainingRatio => _worstTimedStepRemainingRatio;
        public bool CurrentDialogueHasChoices => _activeDialogue != null && _activeDialogue.choices != null && _activeDialogue.choices.Count > 0;
        public bool IsWaitingForDialogueChoice => _dialogueWaitingForChoice;
        public string CustomCompletionSubtitle { get; set; }
        public MissionData ActiveMission => _activeMission;
        public int TotalMissionCount => missionCatalog != null && missionCatalog.missions != null ? missionCatalog.missions.Count : 0;
        public int ActiveMissionIndex
        {
            get
            {
                if (_activeMission == null || missionCatalog == null || missionCatalog.missions == null) return 0;
                int idx = missionCatalog.missions.IndexOf(_activeMission);
                return idx >= 0 ? idx + 1 : 0;
            }
        }
        public int CurrentStepNumber => _currentStepIndex >= 0 ? _currentStepIndex + 1 : 0;
        public int ActiveMissionStepCount => _activeMission != null && _activeMission.steps != null ? _activeMission.steps.Count : 0;
        public MissionStepData CurrentStep =>
            (_activeMission != null && _currentStepIndex >= 0 && _currentStepIndex < _activeMission.steps.Count)
                ? _activeMission.steps[_currentStepIndex]
                : null;
        public WorldAnchor CurrentTargetAnchor => _currentTargetAnchor;
        public bool IsFailed => _isFailed;
        public bool IsInFreeRoam => _isInFreeRoam;
        public bool IsDialoguePlaying => _activeDialogue != null;
        public bool HasActiveTimer => _hasActiveTimer;
        public float RemainingTime => _remainingTime;
        public TailWarningState CurrentTailWarning => _tailWarningState;

        public event Action<MissionData, MissionStepData> OnObjectiveChanged;
        public event Action<string, string> OnDialogueLineShown;
        public event Action<DialogueData> OnDialogueChoicesShown;
        public event Action OnDialogueClosed;
        public event Action<string> OnMissionCompletedBanner;
        public event Action<MissionData> OnMissionCompleted;
        public event Action<string> OnMissionFailed;
        public event Action<MissionData> OnMissionCancelled;
        public event Action<MissionData> OnMissionRetried;
        public event Action OnEnteredFreeRoam;
        public event Action<TailWarningState, float> OnTailStatusChanged;

        public void Configure(MissionCatalog catalog, ObjectiveBeacon beacon)
        {
            missionCatalog = catalog;
            objectiveBeacon = beacon;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            // Clone MissionCatalog at runtime so dynamic chapter expansions (e.g. Chapter 6)
            // never mutate or leave destroyed null entries in the serialized ScriptableObject asset!
            if (missionCatalog != null)
            {
                missionCatalog = Instantiate(missionCatalog);
                if (missionCatalog.missions != null)
                {
                    missionCatalog.missions.RemoveAll(m => m == null);
                }
            }
        }

        private void Start()
        {
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted += HandleInteracted;
                PlayerModeController.Instance.OnEnteredVehicle += HandleEnteredVehicle;
                PlayerModeController.Instance.OnExitedVehicle += HandleExitedVehicle;
            }

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnContinueDialoguePressed += AdvanceDialogue;
                InputHub.Instance.OnRetryPressed += HandleRetryShortcut;
            }

            SportMatchEvents.OnMatchFinished += HandleSportMatchFinished;

            StartFromSavedProgress();
        }

        private void OnDestroy()
        {
            if (_trackedMissionVehicle != null)
            {
                _trackedMissionVehicle.OnCollisionImpulse -= HandleMissionVehicleCollision;
                _trackedMissionVehicle = null;
            }
            SportMatchEvents.OnMatchFinished -= HandleSportMatchFinished;

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.OnInteracted -= HandleInteracted;
                PlayerModeController.Instance.OnEnteredVehicle -= HandleEnteredVehicle;
                PlayerModeController.Instance.OnExitedVehicle -= HandleExitedVehicle;
            }

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnContinueDialoguePressed -= AdvanceDialogue;
                InputHub.Instance.OnRetryPressed -= HandleRetryShortcut;
            }
        }

        public void StartFromSavedProgress()
        {
            if (missionCatalog == null || missionCatalog.missions.Count == 0)
            {
                EnterFreeRoam();
                return;
            }

            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : new SaveData();

            // GTA-style Free-Roam default: if player was roaming freely (or starting fresh in Sultanbeyli),
            // let them roam & pick up missions from street/map markers instead of force-locking a mission!
            if (save.savedInFreeRoam)
            {
                EnterFreeRoam();
                return;
            }

            MissionData activeSaved = !string.IsNullOrEmpty(save.savedActiveMissionId)
                ? missionCatalog.GetById(save.savedActiveMissionId)
                : null;
            if (activeSaved != null && !save.completedMissionIds.Contains(activeSaved.missionId))
            {
                StartMission(activeSaved);
                return;
            }

            // If savedActiveMissionId belongs to a runtime mission installer (e.g. sb01..sb03) that installs 1 frame later,
            // stay cleanly in Free Roam for this frame without overwriting savedActiveMissionId!
            if (!string.IsNullOrEmpty(save.savedActiveMissionId))
            {
                EnterFreeRoam(preservePendingSavedMission: true);
                return;
            }

            EnterFreeRoam();
        }

        public void StartMission(MissionData mission)
        {
            if (mission == null || mission.steps == null || mission.steps.Count == 0)
            {
                EnterFreeRoam();
                return;
            }

            StopAllCoroutines();
            if (PrisonSystem.Instance != null && PrisonSystem.Instance.IsInPrison)
            {
                PrisonSystem.Instance.ReleaseQuietlyForMission(teleportToGate: true);
            }
            ChapterSevenEightStoryExpansion.Instance?.ClearActiveHostiles();
            _activeMission = mission;
            _currentStepIndex = -1;
            _isFailed = false;
            _isInFreeRoam = false;
            _hasActiveTimer = false;
            _evadeStepArmed = false;
            _stepInteractionAnimating = false;
            _missionHardCollisions = 0;
            _missionRetryCount = 0;
            _currentStepTotalTime = 0f;
            _worstTimedStepRemainingRatio = 1f;
            CustomCompletionSubtitle = null;
            _missionHadVehicleDeliveryStep = false;
            _tailWarningState = TailWarningState.None;

            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.savedInFreeRoam = false;
                SaveManager.Instance.Data.savedActiveMissionId = mission.missionId;
                SaveManager.Instance.Save();
            }

            AdvanceToNextStep();
        }

        public bool JumpToMissionById(string missionId)
        {
            if (missionCatalog == null || string.IsNullOrEmpty(missionId)) return false;
            MissionData target = missionCatalog.GetById(missionId);
            if (target == null) return false;
            if (SaveManager.Instance != null && !SaveManager.Instance.Data.hasVehicleKeys)
            {
                SaveManager.Instance.SetVehicleKeysUnlocked(true);
            }
            CloseDialogueImmediate();
            StartMission(target);
            return true;
        }

        /// <summary>
        /// 1-Tap Quick-Approach Mission Launcher: brings the player cleanly within 7-9m of Step 1's target
        /// (with PlayerSedan fueled, repaired, and parked nearby when the mission uses driving) and begins immediately.
        /// </summary>
        public bool StartMissionWithQuickApproach(MissionData mission)
        {
            if (mission == null || mission.steps == null || mission.steps.Count == 0)
            {
                return false;
            }

            if (SaveManager.Instance != null && !SaveManager.Instance.Data.hasVehicleKeys)
            {
                SaveManager.Instance.SetVehicleKeysUnlocked(true);
            }

            CloseDialogueImmediate();
            if (PrisonSystem.Instance != null && PrisonSystem.Instance.IsInPrison)
            {
                PrisonSystem.Instance.ReleaseQuietlyForMission(teleportToGate: true);
            }
            PoliceWantedSystem.Instance?.ClearWantedQuietly();

            PlayerModeController mode = PlayerModeController.Instance;
            MissionStepData firstStep = mission.steps[0];
            WorldAnchor anchor = !string.IsNullOrEmpty(firstStep.targetAnchorId)
                ? WorldAnchorRegistry.Get(firstStep.targetAnchorId)
                : null;
            if (anchor == null && !string.IsNullOrEmpty(mission.retryPlayerAnchorId))
            {
                anchor = WorldAnchorRegistry.Get(mission.retryPlayerAnchorId);
            }

            bool missionUsesCar = false;
            for (int i = 0; i < mission.steps.Count; i++)
            {
                MissionStepData s = mission.steps[i];
                if (s != null && (s.requiresVehicle || s.stepType == MissionStepType.EnterVehicle ||
                    s.stepType == MissionStepType.DeliverToZone || s.stepType == MissionStepType.TailVehicle ||
                    s.stepType == MissionStepType.EvadePolice))
                {
                    missionUsesCar = true;
                    break;
                }
            }

            if (mode != null && anchor != null)
            {
                Vector3 anchorPos = anchor.transform.position;
                bool startInCar = firstStep.requiresVehicle && mode.PlayerSedan != null;

                if (mode.IsDriving && !startInCar)
                {
                    mode.SetOnFootMode(snapCamera: true);
                }

                float approachDist = firstStep.stepType == MissionStepType.TalkToNpc ||
                                     firstStep.stepType == MissionStepType.InspectTarget
                    ? 5.8f
                    : 14.5f;

                if (TryFindSafeMissionSpotNear(anchorPos, approachDist, forVehicle: startInCar, out Vector3 safeSpot))
                {
                    Vector3 lookDir = anchorPos - safeSpot;
                    lookDir.y = 0f;
                    Quaternion faceRot = lookDir.sqrMagnitude > 0.04f
                        ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                        : Quaternion.identity;

                    if (startInCar && mode.PlayerSedan != null)
                    {
                        PreparePlayerSedanForMission(mode.PlayerSedan, safeSpot, faceRot);
                        mode.ForceVehicleMode(snapCamera: true);
                    }
                    else if (mode.FootController != null)
                    {
                        mode.SetOnFootMode(snapCamera: true);
                        mode.FootController.TeleportTo(safeSpot, faceRot);
                        if (missionUsesCar && mode.PlayerSedan != null &&
                            TryFindSafeMissionSpotNear(safeSpot, 8.2f, forVehicle: true, out Vector3 carSpot, faceRot, mode.PlayerSedan.transform))
                        {
                            PreparePlayerSedanForMission(mode.PlayerSedan, carSpot, faceRot);
                        }
                    }
                }
            }

            StartMission(mission);
            return true;
        }

        public void NotifyHostilesDefeated(string targetAnchorId)
        {
            MissionStepData step = CurrentStep;
            if (step == null || _isFailed || IsDialoguePlaying) return;
            if (step.stepType != MissionStepType.DefeatHostiles) return;
            if (!string.Equals(step.targetAnchorId, targetAnchorId, StringComparison.OrdinalIgnoreCase)) return;

            GameFeelAudio.PlayMilestoneFanfare();
            CompleteCurrentStep(step);
        }

        public void FailActiveCombatStepOnPlayerKnockout()
        {
            MissionStepData step = CurrentStep;
            if (step == null || _isFailed) return;
            if (step.stepType != MissionStepType.DefeatHostiles) return;

            FailActiveMission("ch78.fail.ko");
        }

        public void EnterFreeRoam(bool preservePendingSavedMission = false)
        {
            StopAllCoroutines();
            ChapterSevenEightStoryExpansion.Instance?.ClearActiveHostiles();
            _activeMission = null;
            _currentStepIndex = -1;
            _currentTargetAnchor = null;
            _isFailed = false;
            _isInFreeRoam = true;
            _hasActiveTimer = false;
            _evadeStepArmed = false;
            _stepInteractionAnimating = false;
            _missionHardCollisions = 0;
            _missionRetryCount = 0;
            _currentStepTotalTime = 0f;
            _worstTimedStepRemainingRatio = 1f;
            CustomCompletionSubtitle = null;
            _missionHadVehicleDeliveryStep = false;
            _tailWarningState = TailWarningState.None;

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetDialogueActive(false);
            }

            if (!preservePendingSavedMission && SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.savedInFreeRoam = true;
                SaveManager.Instance.Data.savedActiveMissionId = string.Empty;
                SaveManager.Instance.Save();
            }

            if (objectiveBeacon != null)
            {
                objectiveBeacon.SetVisible(false);
            }

            OnEnteredFreeRoam?.Invoke();
            OnObjectiveChanged?.Invoke(null, null);
        }

        public void CancelActiveMission(bool notifyToast = true)
        {
            if (_activeMission == null && !_isFailed)
            {
                return;
            }

            MissionData cancelled = _activeMission;
            _isFailed = false;
            CloseDialogueImmediate();
            ChapterSevenEightStoryExpansion.Instance?.ClearActiveHostiles();
            PoliceWantedSystem.Instance?.ClearWantedQuietly();

            OnMissionCancelled?.Invoke(cancelled);
            EnterFreeRoam();

            if (notifyToast && PlayerModeController.Instance != null)
            {
                bool en = LocalizationService.IsEnglish;
                PlayerModeController.Instance.RaiseStatusMessage(en
                    ? "Mission cancelled — you can start it again anytime at its map marker."
                    : "Görev iptal edildi — Haritadaki ★ görev noktasından istediğin zaman tekrar alabilirsin.");
            }
        }

        public void FailActiveMissionFromExternal(string reasonKey)
        {
            if (_activeMission == null || _isInFreeRoam || _isFailed) return;
            FailActiveMission(reasonKey);
        }

        public void RetryCurrentMission()
        {
            if (_activeMission == null)
            {
                return;
            }

            MissionData missionToRetry = _activeMission;
            int resumeStep = Mathf.Clamp(_currentStepIndex, 0, missionToRetry.steps != null ? Mathf.Max(0, missionToRetry.steps.Count - 1) : 0);
            _isFailed = false;
            CloseDialogueImmediate();
            bool wasInPrison = PrisonSystem.Instance != null && PrisonSystem.Instance.IsInPrison;
            if (wasInPrison)
            {
                PrisonSystem.Instance.ReleaseQuietlyForMission(teleportToGate: true);
            }
            ChapterSevenEightStoryExpansion.Instance?.ClearActiveHostiles();
            PoliceWantedSystem.Instance?.ClearWantedQuietly();
            _missionRetryCount++;
            OnMissionRetried?.Invoke(missionToRetry);

            // Restore player health & vehicle fuel cleanly on retry.
            PlayerNeedsController.Instance?.RestoreHealth(100f);
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.PlayerSedan != null)
            {
                mode.PlayerSedan.RepairVehicleCareVisuals();
                if (mode.PlayerSedan.Fuel < 0.55f)
                {
                    mode.PlayerSedan.SetFuel(0.80f);
                }
            }

            // Checkpoint retry: if player already passed Step 1, resume right at the failed step!
            if (resumeStep > 0)
            {
                if (wasInPrison && mode != null)
                {
                    WorldAnchor retryAnchor = WorldAnchorRegistry.Get(missionToRetry.retryPlayerAnchorId);
                    if (retryAnchor != null && mode.FootController != null)
                    {
                        mode.FootController.TeleportTo(retryAnchor.transform.position, retryAnchor.transform.rotation);
                    }
                }
                StopAllCoroutines();
                _hasActiveTimer = false;
                _evadeStepArmed = false;
                _stepInteractionAnimating = false;
                _tailWarningState = TailWarningState.None;
                _currentStepIndex = resumeStep - 1;
                AdvanceToNextStep();
                mode?.RaiseStatusMessage(LocalizationService.IsEnglish
                    ? $"⚡ Checkpoint resumed (Step {resumeStep + 1}/{missionToRetry.steps.Count})"
                    : $"⚡ Kontrol noktasından devam! (Aşama {resumeStep + 1}/{missionToRetry.steps.Count})");
                return;
            }

            // Step 0 retry: reset player & vehicle to safe retry anchors.
            if (mode != null)
            {
                WorldAnchor vehicleAnchor = WorldAnchorRegistry.Get(missionToRetry.retryVehicleAnchorId);
                if (vehicleAnchor != null && mode.PlayerSedan != null)
                {
                    Vector3 retryCarPos = SedanVehicleController.FindClearSpot(mode.PlayerSedan, vehicleAnchor.transform.position, vehicleAnchor.transform.rotation);
                    mode.PlayerSedan.TeleportAndReset(retryCarPos, vehicleAnchor.transform.rotation);
                    if (mode.PlayerSedan.Fuel < 0.25f)
                    {
                        mode.PlayerSedan.SetFuel(0.6f);
                    }
                }

                WorldAnchor playerAnchor = WorldAnchorRegistry.Get(missionToRetry.retryPlayerAnchorId);
                if (playerAnchor != null && mode.FootController != null)
                {
                    mode.FootController.TeleportTo(playerAnchor.transform.position, playerAnchor.transform.rotation);
                }

                if (missionToRetry.retryStartInVehicle && mode.HasVehicleKeys)
                {
                    mode.ForceVehicleMode(snapCamera: true);
                }
                else
                {
                    mode.SetOnFootMode(snapCamera: true);
                }
            }

            StartMission(missionToRetry);
        }

        public void ResetProgressAndRestart()
        {
            CloseDialogueImmediate();
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.ResetSave();
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                WorldAnchor vehicleAnchor = WorldAnchorRegistry.Get("spawn_garage_sedan");
                if (vehicleAnchor != null && mode.PlayerSedan != null)
                {
                    Vector3 resetCarPos = SedanVehicleController.FindClearSpot(mode.PlayerSedan, vehicleAnchor.transform.position, vehicleAnchor.transform.rotation);
                    mode.PlayerSedan.TeleportAndReset(resetCarPos, vehicleAnchor.transform.rotation);
                    mode.PlayerSedan.SetFuel(0.8f);
                }

                WorldAnchor playerAnchor = WorldAnchorRegistry.Get("spawn_garage_foot");
                if (playerAnchor != null && mode.FootController != null)
                {
                    mode.FootController.TeleportTo(playerAnchor.transform.position, playerAnchor.transform.rotation);
                }

                mode.SetOnFootMode(snapCamera: true);
            }

            StartFromSavedProgress();
        }

        private void HandleRetryShortcut()
        {
            if (_isFailed)
            {
                RetryCurrentMission();
            }
        }

        private void AdvanceToNextStep()
        {
            if (_activeMission == null)
            {
                return;
            }

            _currentStepIndex++;
            _hasActiveTimer = false;
            _tailGraceTimer = 0f;
            _swimStepTimer = 0f;
            _evadeStepArmed = false;
            _tailWarningState = TailWarningState.None;

            if (_currentStepIndex >= _activeMission.steps.Count)
            {
                CompleteActiveMission();
                return;
            }

            MissionStepData step = _activeMission.steps[_currentStepIndex];
            _currentTargetAnchor = WorldAnchorRegistry.Get(step.targetAnchorId);

            if (step.setTimeOfDayHours >= 0f && DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.SetTimeOfDay(step.setTimeOfDayHours);
            }

            if (step.timeLimitSeconds > 0f)
            {
                _hasActiveTimer = true;
                // Mobile-friendly generous time limits (1.8x, minimum 90s)
                _remainingTime = Mathf.Max(90f, step.timeLimitSeconds * 1.8f);
                _currentStepTotalTime = _remainingTime;
            }
            else
            {
                _currentStepTotalTime = 0f;
            }

            StageVehicleNearPlayerIfNeeded(step);

            if (step.stepType == MissionStepType.DeliverToZone && step.requiresVehicle)
            {
                _missionHadVehicleDeliveryStep = true;
            }

            // GTA Action Step Initialization (Police Pursuit / Gang Ambush)
            if (step.stepType == MissionStepType.EvadePolice)
            {
                if (PoliceWantedSystem.PoliceSystemEnabled)
                {
                    int rawStars = step.wantedStarsToTrigger > 0 ? step.wantedStarsToTrigger : 2;
                    int stars = Mathf.Clamp(rawStars - 1, 1, 2);
                    PoliceWantedSystem.EnsureInstance()?.SetWantedLevel(stars, announce: true);
                }
                _evadeStepArmed = true;
            }
            else if (step.stepType == MissionStepType.DefeatHostiles)
            {
                ChapterSevenEightStoryExpansion.Instance?.BeginHostileEncounter(
                    step.targetAnchorId,
                    Mathf.Max(1, step.hostileCount),
                    _activeMission.missionId);
            }

            UpdateBeaconForCurrentStep();
            OnObjectiveChanged?.Invoke(_activeMission, step);
        }

        private void UpdateBeaconForCurrentStep()
        {
            if (objectiveBeacon == null)
            {
                return;
            }

            MissionStepData step = CurrentStep;
            if (step == null || _currentTargetAnchor == null)
            {
                objectiveBeacon.SetVisible(false);
                return;
            }

            float radius = step.triggerRadius > 0f ? step.triggerRadius : _currentTargetAnchor.DefaultRadius;
            objectiveBeacon.SetStepTheme(step.stepType);
            objectiveBeacon.SetTarget(_currentTargetAnchor.transform.position, radius);
        }

        private void StageVehicleNearPlayerIfNeeded(MissionStepData step)
        {
            if (step == null || step.requiresOnFoot) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsDriving || mode.PlayerSedan == null || !mode.HasVehicleKeys) return;

            Vector3 playerPos = mode.ActiveWorldPosition;
            float targetDist = _currentTargetAnchor != null
                ? Vector3.Distance(playerPos, _currentTargetAnchor.transform.position)
                : 0f;

            bool needsCarNow = step.stepType == MissionStepType.EnterVehicle ||
                               step.requiresVehicle ||
                               (step.timeLimitSeconds > 0f && targetDist > 115f);
            if (!needsCarNow) return;

            float sedanDist = Vector3.Distance(playerPos, mode.PlayerSedan.transform.position);
            if (sedanDist <= 26f)
            {
                if (mode.PlayerSedan.Fuel < 0.35f) mode.PlayerSedan.SetFuel(0.75f);
                return;
            }

            Vector3 dir = _currentTargetAnchor != null
                ? (_currentTargetAnchor.transform.position - playerPos)
                : mode.transform.forward;
            dir.y = 0f;
            Quaternion stageRot = dir.sqrMagnitude > 0.04f
                ? Quaternion.LookRotation(dir.normalized, Vector3.up)
                : Quaternion.identity;

            if (TryFindSafeMissionSpotNear(playerPos, 7.8f, forVehicle: true, out Vector3 carSpot, stageRot, mode.PlayerSedan.transform))
            {
                Vector3 finalDir = _currentTargetAnchor != null
                    ? (_currentTargetAnchor.transform.position - carSpot)
                    : mode.transform.forward;
                finalDir.y = 0f;
                Quaternion rot = finalDir.sqrMagnitude > 0.04f
                    ? Quaternion.LookRotation(finalDir.normalized, Vector3.up)
                    : stageRot;
                PreparePlayerSedanForMission(mode.PlayerSedan, carSpot, rot);
                mode.RaiseStatusMessage(LocalizationService.IsEnglish
                    ? "🚗 Your car is fueled & staged right beside you!"
                    : "🚗 Aracın yakıtı dolu şekilde hemen yanına hazırlandı!");
            }
        }

        private static void PreparePlayerSedanForMission(SedanVehicleController sedan, Vector3 worldPos, Quaternion rot)
        {
            if (sedan == null) return;
            sedan.RepairVehicleCareVisuals();
            if (sedan.Fuel < 0.65f) sedan.SetFuel(0.85f);
            Vector3 groundedPos = SedanVehicleController.FindClearSpot(sedan, worldPos, rot);
            sedan.TeleportAndReset(groundedPos, rot);
        }

        public static bool TryFindSafeMissionSpotNear(
            Vector3 center,
            float preferredRadius,
            bool forVehicle,
            out Vector3 safePos,
            Quaternion? vehicleRot = null,
            Transform ignoreRoot = null)
        {
            float minX = OurWorld.UI.OurWorldCartographicMap.WorldMinX + 18f;
            float maxX = OurWorld.UI.OurWorldCartographicMap.WorldMaxX - 18f;
            float minZ = OurWorld.UI.OurWorldCartographicMap.WorldMinZ + 18f;
            float maxZ = OurWorld.UI.OurWorldCartographicMap.WorldMaxZ - 18f;
            Quaternion checkRot = vehicleRot ?? Quaternion.identity;

            float[] radii = forVehicle
                ? new[] { preferredRadius, preferredRadius + 3.5f, Mathf.Max(4.2f, preferredRadius - 2.6f), preferredRadius + 7.5f, preferredRadius + 12.0f, preferredRadius + 17.5f }
                : new[] { preferredRadius, preferredRadius + 3.5f, Mathf.Max(3.5f, preferredRadius - 2.6f), preferredRadius + 7.5f };

            bool hasFallbackSpot = false;
            Vector3 fallbackSpot = center;

            for (int rIdx = 0; rIdx < radii.Length; rIdx++)
            {
                float rad = radii[rIdx];
                int samples = forVehicle ? 16 : 10;
                for (int s = 0; s < samples; s++)
                {
                    float ang = (s / (float)samples) * Mathf.PI * 2f;
                    Vector3 cand = new Vector3(
                        Mathf.Clamp(center.x + Mathf.Cos(ang) * rad, minX, maxX),
                        center.y,
                        Mathf.Clamp(center.z + Mathf.Sin(ang) * rad, minZ, maxZ));

                    // Avoid lake, marina water, and strait water footprints.
                    if (cand.x <= -166f && cand.x >= -226f && cand.z >= -46f && cand.z <= 46f) continue;
                    if (cand.x >= -430f && cand.x <= -358f && cand.z >= -416f && cand.z <= -372f) continue;
                    if (cand.x >= -746f && cand.x <= -574f && cand.z >= -442f && cand.z <= 442f && Mathf.Abs(cand.z) >= 12f) continue;

                    bool onBridge = cand.x >= -765f && cand.x <= -555f && Mathf.Abs(cand.z) < 12f;
                    float deckY = onBridge ? WestShoreIslandExpansion.BridgeRoadY(cand.x, out _) : 0f;
                    float minAllowedY = onBridge ? deckY - 0.6f : -0.35f;
                    float maxAllowedY = onBridge ? deckY + 0.6f : 1.15f;
                    float rayStartY = onBridge ? deckY + 12f : 34f;

                    // Raycast through any dynamic/static vehicle roofs, people, or canopies so cars NEVER spawn on top of another car!
                    if (!SedanVehicleController.TrySampleDrivableGroundY(
                            cand, rayStartY, 38f, minAllowedY, maxAllowedY, ignoreRoot,
                            out float sampledGroundY, out bool isRoadSurface, rejectWater: !onBridge, allowUnderRoof: false))
                    {
                        continue;
                    }

                    Vector3 groundPoint = new Vector3(cand.x, sampledGroundY, cand.z);
                    bool clear = forVehicle
                        ? SedanVehicleController.IsVehicleFootprintClear(groundPoint, checkRot, ignoreRoot)
                        : !Physics.CheckCapsule(
                            groundPoint + Vector3.up * 0.48f,
                            groundPoint + Vector3.up * 1.65f,
                            0.38f,
                            Physics.DefaultRaycastLayers,
                            QueryTriggerInteraction.Ignore);

                    if (!clear) continue;

                    if (forVehicle)
                    {
                        // Do not stage a car on the other side of a solid wall/fence where the player cannot drive it out.
                        Vector3 losFrom = new Vector3(center.x, sampledGroundY + 1.1f, center.z);
                        Vector3 losTo = new Vector3(cand.x, sampledGroundY + 1.1f, cand.z);
                        if (Physics.Linecast(losFrom, losTo, out RaycastHit wallHit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                            !SedanVehicleController.IsNonGroundSurfaceCollider(wallHit.collider) &&
                            (ignoreRoot == null || !wallHit.collider.transform.IsChildOf(ignoreRoot)))
                        {
                            continue;
                        }

                        Vector3 carPos = new Vector3(cand.x, sampledGroundY + SedanVehicleController.VehicleGroundClearanceY, cand.z);
                        if (isRoadSurface || onBridge)
                        {
                            safePos = carPos;
                            return true;
                        }
                        if (!hasFallbackSpot)
                        {
                            hasFallbackSpot = true;
                            fallbackSpot = carPos;
                        }
                    }
                    else
                    {
                        safePos = new Vector3(cand.x, sampledGroundY + SedanVehicleController.VehicleGroundClearanceY, cand.z);
                        return true;
                    }
                }
            }

            if (forVehicle)
            {
                if (hasFallbackSpot)
                {
                    safePos = fallbackSpot;
                    return true;
                }
                // Never force-teleport a vehicle onto an occupied/unverified spot or directly onto the player!
                safePos = center;
                return false;
            }

            safePos = new Vector3(Mathf.Clamp(center.x, minX, maxX), 0.18f, Mathf.Clamp(center.z, minZ, maxZ));
            return true;
        }

        private void Update()
        {
            MissionStepData step = CurrentStep;
            if (_activeMission == null || step == null || _isFailed || IsDialoguePlaying)
            {
                return;
            }

            if (_hasActiveTimer)
            {
                _remainingTime -= Time.deltaTime;
                if (_remainingTime <= 0f)
                {
                    _remainingTime = 0f;
                    FailActiveMission("ui.fail.timeout");
                    return;
                }
            }

            // GTA EvadePolice step completes anywhere on the map once Wanted Level reaches 0 (unless Busted)!
            if (step.stepType == MissionStepType.EvadePolice)
            {
                PoliceWantedSystem pws = PoliceWantedSystem.Instance;
                if (pws != null && pws.IsBusting) return;

                if (_evadeStepArmed && (pws == null || !pws.IsWanted))
                {
                    _evadeStepArmed = false;
                    if (pws != null && pws.WasLastClearByBusted)
                    {
                        FailActiveMission("ch78.fail.busted");
                        return;
                    }
                    if (PoliceWantedSystem.PoliceSystemEnabled) GameFeelAudio.PlayMilestoneFanfare();
                    CompleteCurrentStep(step);
                }
                return;
            }

            if (_currentTargetAnchor == null && !string.IsNullOrEmpty(step.targetAnchorId))
            {
                _currentTargetAnchor = WorldAnchorRegistry.Get(step.targetAnchorId);
                UpdateBeaconForCurrentStep();
            }

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || _currentTargetAnchor == null)
            {
                return;
            }

            // Follow moving anchors (like vehicles) with the 3D beacon.
            if (objectiveBeacon != null && objectiveBeacon.gameObject.activeSelf)
            {
                objectiveBeacon.transform.position = _currentTargetAnchor.transform.position;
            }

            Vector3 playerPos = mode.ActiveWorldPosition;
            float dist = Vector3.Distance(playerPos, _currentTargetAnchor.transform.position);

            if (step.stepType == MissionStepType.ReachLocation || step.stepType == MissionStepType.DeliverToZone)
            {
                if (_wantedWarnCooldown > 0f) _wantedWarnCooldown -= Time.deltaTime;
                bool carNearby = mode.PlayerSedan != null &&
                                 Vector3.Distance(mode.PlayerSedan.transform.position, _currentTargetAnchor.transform.position) <= 18f;
                bool modeMatches = (!step.requiresVehicle || mode.IsDriving || carNearby) && (!step.requiresOnFoot || !mode.IsDriving);
                float baseRadius = step.triggerRadius > 0f ? step.triggerRadius : _currentTargetAnchor.DefaultRadius;
                float minRadius = (mode.IsDriving || step.requiresVehicle) ? 11.5f : 7.5f;
                float radius = Mathf.Max(baseRadius * 1.50f, minRadius);
                if (modeMatches && dist <= radius)
                {
                    if (step.requiresClearWanted && PoliceWantedSystem.Instance != null && PoliceWantedSystem.Instance.IsWanted)
                    {
                        if (_wantedWarnCooldown <= 0f)
                        {
                            _wantedWarnCooldown = 3.0f;
                            bool enW = LocalizationService.IsEnglish;
                            mode.RaiseStatusMessage(enW
                                ? "🚨 Lose the police first! Hide out of sight in a side street before completing delivery!"
                                : "🚨 Polis peşindeyken teslimat yapamazsın! Önce ara sokakta saklanıp takibi atlat!");
                        }
                        return;
                    }
                    CompleteCurrentStep(step);
                }
            }
            else if (step.stepType == MissionStepType.StealthReach)
            {
                if (_stealthWarnCooldown > 0f) _stealthWarnCooldown -= Time.deltaTime;
                float baseRadius = step.triggerRadius > 0f ? step.triggerRadius : Mathf.Max(3.5f, _currentTargetAnchor.DefaultRadius);
                float radius = Mathf.Max(baseRadius * 1.4f, 6.5f);
                bool onFoot = mode.CurrentMode == ControlMode.OnFoot && mode.FootController != null;
                bool quietOrCrouching = onFoot && (mode.FootController.IsCrouching || mode.FootController.CurrentSpeed <= 2.4f);
                if (dist <= radius)
                {
                    if (quietOrCrouching)
                    {
                        GameFeelAudio.PlayCoinChime();
                        CompleteCurrentStep(step);
                    }
                    else if (_stealthWarnCooldown <= 0f)
                    {
                        _stealthWarnCooldown = 2.6f;
                        bool enStealth = LocalizationService.IsEnglish;
                        mode.RaiseStatusMessage(enStealth
                            ? "🤫 Slow down or crouch to slip quietly into the zone!"
                            : "🤫 Yavaşla veya eğilerek sessizce hedef bölgeye gir!");
                    }
                }
            }
            else if (step.stepType == MissionStepType.TailVehicle)
            {
                EvaluateTailStep(step, dist);
            }
            else if (step.stepType == MissionStepType.SwimAtPool)
            {
                if (mode.FootController != null && mode.FootController.IsSwimming)
                {
                    _swimStepTimer += Time.deltaTime;
                    if (_swimStepTimer >= 0.6f)
                    {
                        GameFeelAudio.PlayWaterSplash();
                        GameFeelAudio.PlayCoinChime();
                        CompleteCurrentStep(step);
                    }
                }
            }
            else if (step.stepType == MissionStepType.RideTwoWheeler)
            {
                if (mode.CurrentMode == ControlMode.Cycling)
                {
                    GameFeelAudio.PlayCoinChime();
                    CompleteCurrentStep(step);
                }
            }
        }

        private void HandleSportMatchFinished(string sportId, bool playerWon)
        {
            MissionStepData step = CurrentStep;
            if (step == null || _isFailed || IsDialoguePlaying) return;
            if (step.stepType != MissionStepType.PlaySportMatch) return;
            if (!string.Equals(step.targetAnchorId, sportId, StringComparison.OrdinalIgnoreCase)) return;

            if (!playerWon)
            {
                if (PlayerModeController.Instance != null)
                {
                    PlayerModeController.Instance.RaiseStatusMessage(
                        LocalizationService.Tr("sports.mission.retry_hint", "Rövanş için Tekrar'a dokun ve bu etabı kazan!"));
                }
                return;
            }

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(
                    LocalizationService.Tr("sports.mission.stage_done", "Turnuva etabı kazanıldı! Sıradaki hedef güncellendi."));
            }
            CompleteCurrentStep(step);
        }

        private void EvaluateTailStep(MissionStepData step, float distance)
        {
            float minDist = Mathf.Min(step.tailMinDistance, 6.5f);
            float maxDist = Mathf.Max(step.tailMaxDistance, 115f);
            float graceLimit = Mathf.Max(step.tailGraceSeconds * 2.2f, 15f);

            TailWarningState state = TailWarningState.Safe;
            if (distance < minDist)
            {
                state = TailWarningState.TooClose;
            }
            else if (distance > maxDist)
            {
                state = TailWarningState.TooFar;
            }

            _tailWarningState = state;
            OnTailStatusChanged?.Invoke(state, distance);

            if (state == TailWarningState.Safe)
            {
                _tailGraceTimer = Mathf.Max(0f, _tailGraceTimer - Time.deltaTime * 3.0f);
            }
            else
            {
                _tailGraceTimer += Time.deltaTime;
                if (_tailGraceTimer >= graceLimit)
                {
                    string reason = state == TailWarningState.TooClose ? "ui.fail.spotted" : "ui.fail.lost_target";
                    FailActiveMission(reason);
                }
            }
        }

        public void TryTriggerStepInteraction(InteractableTrigger trigger) => HandleInteracted(trigger);

        /// <summary>True when this interactable is what the current Talk/Inspect step asks the player to use.</summary>
        public bool IsCurrentStepInteractTarget(InteractableTrigger trigger)
        {
            MissionStepData step = CurrentStep;
            if (step == null || _isFailed || trigger == null || string.IsNullOrEmpty(trigger.InteractableId)) return false;
            if (step.stepType != MissionStepType.TalkToNpc && step.stepType != MissionStepType.InspectTarget) return false;
            return string.Equals(trigger.InteractableId, step.targetAnchorId, StringComparison.OrdinalIgnoreCase) ||
                   (!string.IsNullOrEmpty(step.secondaryTargetAnchorId) &&
                    string.Equals(trigger.InteractableId, step.secondaryTargetAnchorId, StringComparison.OrdinalIgnoreCase));
        }

        private void HandleInteracted(InteractableTrigger trigger)
        {
            MissionStepData step = CurrentStep;
            if (step == null || _isFailed || IsDialoguePlaying || _stepInteractionAnimating || trigger == null)
            {
                return;
            }

            bool isPrimaryMatch = string.Equals(trigger.InteractableId, step.targetAnchorId, StringComparison.OrdinalIgnoreCase);
            bool isSecondaryMatch = !string.IsNullOrEmpty(step.secondaryTargetAnchorId) &&
                                    string.Equals(trigger.InteractableId, step.secondaryTargetAnchorId, StringComparison.OrdinalIgnoreCase);

            if (!isPrimaryMatch && !isSecondaryMatch)
            {
                return;
            }

            if (step.stepType == MissionStepType.TalkToNpc || step.stepType == MissionStepType.InspectTarget)
            {
                string choiceToRecord = isSecondaryMatch ? step.secondaryChoiceId : step.primaryChoiceId;
                DialogueData chosenDialogue = (isSecondaryMatch && step.secondaryDialogueAsset != null)
                    ? step.secondaryDialogueAsset
                    : step.dialogueAsset;

                PlayerModeController mode = PlayerModeController.Instance;
                bool canPlayPhysicalAction =
                    step.stepType == MissionStepType.InspectTarget &&
                    mode != null &&
                    mode.CurrentMode == ControlMode.OnFoot &&
                    mode.FootController != null &&
                    mode.FootController.Humanoid != null &&
                    !mode.FootController.IsSwimming;

                if (step.stepType == MissionStepType.TalkToNpc && mode != null && mode.FootController != null)
                {
                    StageFaceToFaceNpcGreeting(mode.FootController, trigger.transform);
                }

                bool hidePackage = trigger.Kind == InteractableKind.PickupPackage ||
                                   string.Equals(trigger.InteractableId, "tail_dropped_package", StringComparison.OrdinalIgnoreCase);

                if (canPlayPhysicalAction)
                {
                    _stepInteractionAnimating = true;
                    string idLow = (trigger.InteractableId ?? string.Empty).ToLowerInvariant();
                    PlayerActionKind actionKind = PlayerActionKind.InspectReach;
                    if (idLow.Contains("repair") || idLow.Contains("stalled") || idLow.Contains("sabote"))
                    {
                        actionKind = PlayerActionKind.GarageMechanicWork;
                    }
                    else if (hidePackage || idLow.Contains("crate") || idLow.Contains("parcel") ||
                             idLow.Contains("bag") || idLow.Contains("box") || idLow.Contains("chest") ||
                             idLow.Contains("tray") || idLow.Contains("part"))
                    {
                        actionKind = PlayerActionKind.LoadHeavyCargo;
                    }

                    PlayerActionAnimator.Play(
                        mode,
                        trigger.transform,
                        actionKind,
                        onClimax: () =>
                        {
                            if (hidePackage && trigger != null)
                            {
                                trigger.gameObject.SetActive(false);
                            }
                        },
                        onFinished: () =>
                        {
                            _stepInteractionAnimating = false;
                            if (_isFailed || _activeMission == null || CurrentStep != step) return;
                            if (SaveManager.Instance != null && !string.IsNullOrEmpty(choiceToRecord))
                            {
                                SaveManager.Instance.Data.lastEndingChoice = choiceToRecord;
                                SaveManager.Instance.Save();
                            }
                            CompleteCurrentStepWithDialogue(step, chosenDialogue);
                        });
                    return;
                }

                if (hidePackage)
                {
                    trigger.gameObject.SetActive(false);
                }

                if (SaveManager.Instance != null && !string.IsNullOrEmpty(choiceToRecord))
                {
                    SaveManager.Instance.Data.lastEndingChoice = choiceToRecord;
                    SaveManager.Instance.Save();
                }

                CompleteCurrentStepWithDialogue(step, chosenDialogue);
            }
        }

        private static void StageFaceToFaceNpcGreeting(PlayerFootController foot, Transform npcTransform)
        {
            if (foot == null || npcTransform == null) return;
            Vector3 toNpc = npcTransform.position - foot.transform.position;
            toNpc.y = 0f;
            if (toNpc.sqrMagnitude > 0.04f)
            {
                foot.transform.rotation = Quaternion.LookRotation(toNpc.normalized, Vector3.up);
                if (!npcTransform.gameObject.isStatic)
                {
                    npcTransform.rotation = Quaternion.LookRotation((-toNpc).normalized, Vector3.up);
                }
            }
            ProceduralHumanoid npcHum = npcTransform.GetComponentInChildren<ProceduralHumanoid>();
            npcHum?.PlayWave();
        }

        public void NotifyTailTargetArrived()
        {
            MissionStepData step = CurrentStep;
            if (step == null || _isFailed || IsDialoguePlaying)
            {
                return;
            }

            if (step.stepType == MissionStepType.TailVehicle)
            {
                _tailWarningState = TailWarningState.None;
                OnTailStatusChanged?.Invoke(TailWarningState.None, 0f);
                CompleteCurrentStep(step);
            }
        }

        private void HandleEnteredVehicle(SedanVehicleController sedan)
        {
            if (_trackedMissionVehicle != sedan)
            {
                if (_trackedMissionVehicle != null) _trackedMissionVehicle.OnCollisionImpulse -= HandleMissionVehicleCollision;
                _trackedMissionVehicle = sedan;
                if (_trackedMissionVehicle != null) _trackedMissionVehicle.OnCollisionImpulse += HandleMissionVehicleCollision;
            }

            MissionStepData step = CurrentStep;
            if (step == null || _isFailed || IsDialoguePlaying)
            {
                return;
            }

            if (step.stepType == MissionStepType.EnterVehicle)
            {
                CompleteCurrentStep(step);
            }
        }

        private void HandleMissionVehicleCollision(SedanVehicleController veh, float impulse)
        {
            if (_activeMission == null || _isInFreeRoam || _isFailed || impulse < 6500f) return;
            _missionHardCollisions++;
            if (_missionHadVehicleDeliveryStep || (CurrentStep != null && CurrentStep.requiresVehicle))
            {
                GameFeelAudio.PlayHeavyCrateThud();
            }
        }

        private void HandleExitedVehicle(SedanVehicleController sedan)
        {
            MissionStepData step = CurrentStep;
            if (step == null || _isFailed || IsDialoguePlaying)
            {
                return;
            }

            if (step.stepType == MissionStepType.ExitVehicle)
            {
                CompleteCurrentStep(step);
            }
        }

        private void CompleteCurrentStep(MissionStepData step)
        {
            CompleteCurrentStepWithDialogue(step, step != null ? step.dialogueAsset : null);
        }

        private void CompleteCurrentStepWithDialogue(MissionStepData step, DialogueData dialogue)
        {
            if (_hasActiveTimer && _currentStepTotalTime > 1f)
            {
                float ratio = Mathf.Clamp01(_remainingTime / _currentStepTotalTime);
                if (ratio < _worstTimedStepRemainingRatio) _worstTimedStepRemainingRatio = ratio;
            }

            if (step != null && step.unlocksVehicleKeys && SaveManager.Instance != null)
            {
                SaveManager.Instance.SetVehicleKeysUnlocked(true);
            }

            if (dialogue != null && dialogue.lines != null && dialogue.lines.Count > 0)
            {
                StartDialogue(dialogue, AdvanceToNextStep);
            }
            else
            {
                AdvanceToNextStep();
            }
        }

        private void CompleteActiveMission()
        {
            MissionData finished = _activeMission;
            _hasActiveTimer = false;
            _tailWarningState = TailWarningState.None;
            PoliceWantedSystem.Instance?.ClearWantedQuietly();

            if (objectiveBeacon != null)
            {
                objectiveBeacon.SetVisible(false);
            }

            int awardedMoney = 0;
            int cleanBonus = 0;
            if (SaveManager.Instance != null)
            {
                bool alreadyCompleted = SaveManager.Instance.IsMissionCompleted(finished.missionId);
                if (finished.rewardMoney > 0)
                {
                    int baseReward = alreadyCompleted
                        ? Mathf.Max(50, Mathf.RoundToInt(finished.rewardMoney * 0.50f))
                        : finished.rewardMoney;
                    if (_missionHadVehicleDeliveryStep && _missionHardCollisions == 0)
                    {
                        cleanBonus = Mathf.Max(25, Mathf.RoundToInt(baseReward * 0.15f));
                    }
                    awardedMoney = baseReward + cleanBonus;
                    SaveManager.Instance.AddMoney(awardedMoney);
                }
                if (finished.missionId == "m14_hamidiye_zaferi" || finished.missionId == "m20_bizim_dunyamiz_mirasi")
                {
                    SaveManager.Instance.Data.chapterThreeCompleted = true;
                }
                if (SaveManager.Instance.Data != null)
                {
                    SaveManager.Instance.Data.savedInFreeRoam = !finished.autoStartNextMission || string.IsNullOrEmpty(finished.nextMissionId);
                    SaveManager.Instance.Data.savedActiveMissionId = string.Empty;
                }
                SaveManager.Instance.MarkMissionCompleted(finished.missionId, finished.nextMissionId);
            }

            if (awardedMoney > 0 && PlayerModeController.Instance != null)
            {
                string cashLabel = cleanBonus > 0
                    ? (LocalizationService.IsEnglish ? $"+{awardedMoney} ₺ (Clean Run!)" : $"+{awardedMoney} ₺ (Hasarsız!)")
                    : $"+{awardedMoney} ₺";
                VisualEffectsManager.SpawnFloatingText(
                    PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 2.0f,
                    cashLabel,
                    new Color(1.0f, 0.86f, 0.24f),
                    scale: 1.25f,
                    duration: 1.55f);
            }

            // Award Neighborhood Reputation XP & celebratory feedback
            bool isGrandFinale = finished.missionId == "m20_bizim_dunyamiz_mirasi" ||
                                 finished.missionId == "sb03_komsuyu_yetistir" ||
                                 finished.missionId == "sb06_esnaf_defteri";
            bool isChapterMilestone = isGrandFinale ||
                                      finished.missionId == "sb01_esnaf_sevkiyat" ||
                                      finished.missionId == "sb02_kayip_emanet" ||
                                      finished.missionId == "sb04_tas_firin_sabahi" ||
                                      finished.missionId == "sb05_yol_yardim_ustasi" ||
                                      finished.missionId == "m14_hamidiye_zaferi" ||
                                      finished.missionId == "m16_buyuk_spor_kupasi" ||
                                      finished.missionId == "m18_sekiz_cadde_rallisi";
            int repReward = isGrandFinale ? 180 : (isChapterMilestone ? 110 : 75);
            NeighborhoodReputation.AddReputation(repReward);
            if (isChapterMilestone)
            {
                GameFeelAudio.PlayMilestoneFanfare();
                if (PlayerModeController.Instance != null)
                {
                    GameFeelAudio.SpawnBurst(
                        PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 1.6f,
                        new Color(1.0f, 0.85f, 0.22f),
                        count: isGrandFinale ? 28 : 18,
                        spread: isGrandFinale ? 1.3f : 1.0f);
                }
            }

            CustomCompletionSubtitle = null;
            OnMissionCompleted?.Invoke(finished);
            string title = LocalizationService.Tr(finished.titleKey, finished.missionId);
            if (!string.IsNullOrEmpty(CustomCompletionSubtitle))
            {
                title = $"{title}\n{CustomCompletionSubtitle}";
            }
            OnMissionCompletedBanner?.Invoke(title);

            StartCoroutine(PostMissionTransitionRoutine(finished));
        }

        private IEnumerator PostMissionTransitionRoutine(MissionData finished)
        {
            yield return new WaitForSeconds(missionCompleteBannerSeconds);

            MissionData next = missionCatalog != null ? missionCatalog.GetById(finished.nextMissionId) : null;
            if (finished.autoStartNextMission && next != null)
            {
                StartMission(next);
            }
            else
            {
                EnterFreeRoam();
            }
        }

        private void FailActiveMission(string reasonKey)
        {
            if (_isFailed)
            {
                return;
            }

            _isFailed = true;
            _hasActiveTimer = false;
            _evadeStepArmed = false;
            ChapterSevenEightStoryExpansion.Instance?.ClearActiveHostiles();
            PoliceWantedSystem.Instance?.ClearWantedQuietly();
            if (objectiveBeacon != null)
            {
                objectiveBeacon.SetVisible(false);
            }

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetDialogueActive(true);
            }

            OnMissionFailed?.Invoke(LocalizationService.Tr(reasonKey));
        }

        // --- Dialogue Playback ---
        public void StartDialogue(DialogueData data, Action onComplete)
        {
            _activeDialogue = data;
            _dialogueLineIndex = 0;
            _onDialogueCompleted = onComplete;
            _dialogueWaitingForChoice = false;

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetDialogueActive(true);
            }

            ShowCurrentDialogueLine();
        }

        /// <summary>
        /// Displays an immediate single-line or multi-line conversation with any street NPC
        /// using the main HUD dialogue panel without affecting active story mission state.
        /// </summary>
        public void ShowQuickNpcDialogue(string speakerName, string bodyText, Action onCompleted = null)
        {
            if (IsDialoguePlaying || _isFailed)
            {
                return;
            }

            DialogueData temp = ScriptableObject.CreateInstance<DialogueData>();
            temp.lines = new List<DialogueLine>
            {
                new DialogueLine { speakerKey = speakerName, textKey = bodyText }
            };
            temp.choices = new List<DialogueChoice>();
            StartDialogue(temp, () =>
            {
                Destroy(temp);
                onCompleted?.Invoke();
            });
        }

        public void AdvanceDialogue()
        {
            if (_activeDialogue == null || _dialogueWaitingForChoice)
            {
                return;
            }

            _dialogueLineIndex++;
            if (_dialogueLineIndex < _activeDialogue.lines.Count)
            {
                ShowCurrentDialogueLine();
            }
            else if (_activeDialogue.choices != null && _activeDialogue.choices.Count > 0)
            {
                _dialogueWaitingForChoice = true;
                OnDialogueChoicesShown?.Invoke(_activeDialogue);
            }
            else
            {
                FinishDialogue();
            }
        }

        /// <summary>
        /// Skips long multi-line exposition in 1 tap while stopping safely on any moral choice prompt!
        /// </summary>
        public void SkipDialogue()
        {
            if (_activeDialogue == null || _dialogueWaitingForChoice)
            {
                return;
            }

            if (_activeDialogue.choices != null && _activeDialogue.choices.Count > 0)
            {
                if (_activeDialogue.lines != null && _activeDialogue.lines.Count > 0)
                {
                    _dialogueLineIndex = _activeDialogue.lines.Count - 1;
                    ShowCurrentDialogueLine();
                }
                _dialogueWaitingForChoice = true;
                OnDialogueChoicesShown?.Invoke(_activeDialogue);
            }
            else
            {
                FinishDialogue();
            }
        }

        public void SelectDialogueChoice(DialogueChoice choice)
        {
            if (_activeDialogue == null || choice == null)
            {
                return;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.Data.lastEndingChoice = choice.choiceId;
                SaveManager.Instance.Save();
            }

            _dialogueWaitingForChoice = false;
            if (choice.followUpDialogue != null && choice.followUpDialogue.lines.Count > 0)
            {
                _activeDialogue = choice.followUpDialogue;
                _dialogueLineIndex = 0;
                ShowCurrentDialogueLine();
            }
            else
            {
                FinishDialogue();
            }
        }

        private void ShowCurrentDialogueLine()
        {
            DialogueLine line = _activeDialogue.lines[_dialogueLineIndex];
            string speaker = string.IsNullOrEmpty(line.speakerKey)
                ? string.Empty
                : LocalizationService.Tr(line.speakerKey, line.speakerKey);
            string text = LocalizationService.Tr(line.textKey, line.textKey);
            VoiceoverManager.PlayDialogue(line.textKey, text);
            OnDialogueLineShown?.Invoke(speaker, text);
        }

        private void FinishDialogue()
        {
            Action callback = _onDialogueCompleted;
            CloseDialogueImmediate();
            callback?.Invoke();
        }

        private void CloseDialogueImmediate()
        {
            VoiceoverManager.StopDialogue();
            _activeDialogue = null;
            _dialogueLineIndex = 0;
            _onDialogueCompleted = null;
            _dialogueWaitingForChoice = false;

            if (PlayerModeController.Instance != null && !_isFailed)
            {
                PlayerModeController.Instance.SetDialogueActive(false);
            }

            OnDialogueClosed?.Invoke();
        }
    }
}
