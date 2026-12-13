using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Full physical Sultanbeyli Prison ("Sultanbeyli Cezaevi") & Community Service System.
    /// - Builds a fenced 3D prison compound (cell block with iron bars, locked sliding cell door,
    ///   bunk bed, concrete yard, 4 watchtowers, front steel gate & driveway to Turgut Reis Rd).
    /// - When knocked out & arrested by Police, the player wakes up locked inside the prison cell.
    /// - Escape-proof: player CANNOT leave the prison compound without either:
    ///     1) Paying Bail (Kefalet Öde), OR
    ///     2) Completing physical Community Service chores inside the enclosed courtyard
    ///        (sweeping yard litter, stacking supply crates, scrubbing courtyard wall, repairing bench).
    /// - Persists sentence state across restarts via SaveData.
    /// </summary>
    public sealed class PrisonSystem : MonoBehaviour
    {
        public static PrisonSystem Instance { get; private set; }
        public static bool IsPlayerInPrison => Instance != null && Instance._isInPrison;

        // Clean flat lot in east-southeast Sultanbeyli next to Turgut Reis Road (x = 214)
        public static readonly Vector3 CompoundCenter = new Vector3(166f, 0f, -96f);
        public static readonly Vector3 ReleaseGateWorldPos = new Vector3(183.5f, 0.16f, -96f);
        private static readonly Vector3 CellSpawnLocalPos = new Vector3(-8.2f, 0.18f, 0f);
        private static readonly Vector3 CourtyardSpawnLocalPos = new Vector3(1.5f, 0.18f, 0f);

        private sealed class ChoreStation
        {
            public string Id;
            public string LabelTr;
            public string LabelEn;
            public Vector3 WorldPos;
            public GameObject Root;
            public GameObject VisualProp;
            public GameObject Beacon;
            public bool Completed;
        }

        private readonly List<ChoreStation> _chores = new List<ChoreStation>(5);
        private readonly List<Material> _ownedMats = new List<Material>(14);

        private GameObject _compoundRoot;
        private GameObject _cellDoorObj;
        private Vector3 _cellDoorClosedLocalPos;
        private Vector3 _cellDoorOpenLocalPos;
        private GameObject _wardenObj;

        // Sentence State
        private bool _isInPrison;
        private bool _communityServiceUnlocked;
        private int _bailAmount;
        private int _choresRequired;
        private int _choresCompleted;
        private bool _isWorkingChore;
        private float _choreWorkTimer;
        private float _choreWorkDuration = 2.0f;
        private ChoreStation _activeChore;
        private float _escapeToastCooldown;

        // Mobile Prison HUD
        private GameObject _hudRoot;
        private Text _hudTitle;
        private Text _hudStatus;
        private GameObject _progressBg;
        private Image _progressFill;
        private Button _bailBtn;
        private Text _bailBtnLabel;
        private Button _serviceBtn;
        private Text _serviceBtnLabel;
        private Button _doChoreBtn;
        private Text _doChoreBtnLabel;
        private GameObject _workBarBg;
        private Image _workBarFill;
        private Text _workBarLabel;

        // Materials
        private Material _concreteMat;
        private Material _wallDarkMat;
        private Material _ironBarMat;
        private Material _yardAsphaltMat;
        private Material _accentBlueMat;
        private Material _beaconCyanMat;
        private Material _woodMat;
        private Material _trashMat;
        private Material _mattressMat;
        private Material _redBeaconMat;

        public bool IsInPrison => _isInPrison;
        public bool IsCommunityServiceActive => _isInPrison && _communityServiceUnlocked;
        public int BailAmount => _bailAmount;
        public int ChoresRequired => _choresRequired;
        public int ChoresCompleted => _choresCompleted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_PrisonSystem");
            go.AddComponent<PrisonSystem>();
        }

        public static PrisonSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_PrisonSystem");
            return go.AddComponent<PrisonSystem>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildMaterials();
            BuildPrisonCompound();
        }

        private IEnumerator Start()
        {
            yield return null;
            yield return null;
            OurWorldUiKit.EnsureInitialized();
            BuildPrisonHud();
            if (InputHub.Instance != null) InputHub.Instance.OnInteractPressed += HandleInteractPressed;

            // Restore active prison sentence from save so restarting cannot skip sentence
            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null && sm.Data.isInPrison)
            {
                _isInPrison = true;
                _bailAmount = Mathf.Max(200, sm.Data.prisonBailAmount);
                _choresRequired = Mathf.Clamp(sm.Data.prisonChoresRequired, 3, _chores.Count);
                _choresCompleted = Mathf.Clamp(sm.Data.prisonChoresCompleted, 0, _choresRequired);
                _communityServiceUnlocked = _choresCompleted > 0;
                ApplyCellDoorState(_communityServiceUnlocked);
                ConfigureActiveChores(_choresRequired, _choresCompleted);
                TeleportPlayerIntoPrison(_communityServiceUnlocked);
                RefreshHud();
            }
            else
            {
                SetAllChoresVisible(false);
                RefreshHud();
            }
        }

        private void OnDestroy()
        {
            if (InputHub.Instance != null) InputHub.Instance.OnInteractPressed -= HandleInteractPressed;
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            _ownedMats.Clear();
            if (Instance == this) Instance = null;
        }

        // =====================================================================
        // PUBLIC API — IMPRISON, PAY BAIL, COMMUNITY SERVICE, RELEASE
        // =====================================================================

        public void ImprisonPlayer(int wantedStars, string arrestReason = null)
        {
            int stars = Mathf.Clamp(wantedStars, 1, 3);
            _isInPrison = true;
            _communityServiceUnlocked = false;
            _isWorkingChore = false;
            _activeChore = null;
            _bailAmount = 200 + stars * 150;       // 1★=350₺, 2★=500₺, 3★=650₺
            _choresRequired = Mathf.Clamp(2 + stars, 3, _chores.Count); // 1★=3, 2★=4, 3★=5 chores
            _choresCompleted = 0;

            ApplyCellDoorState(open: false);
            ConfigureActiveChores(_choresRequired, completedCount: 0);

            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                sm.Data.isInPrison = true;
                sm.Data.prisonBailAmount = _bailAmount;
                sm.Data.prisonChoresRequired = _choresRequired;
                sm.Data.prisonChoresCompleted = 0;
                sm.Data.totalTimesImprisoned++;
                sm.Save();
            }

            TeleportPlayerIntoPrison(toCourtyard: false);
            RefreshHud();

            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"🔒 Locked in Sultanbeyli Prison! Pay {_bailAmount} ₺ bail or finish {_choresRequired} community service chores to get out."
                : $"🔒 Sultanbeyli Cezaevi'ne düştün! Çıkmak için {_bailAmount} ₺ kefalet öde ya da {_choresRequired} toplum hizmeti görevini tamamla.");
        }

        public bool TryPayBail()
        {
            if (!_isInPrison) return false;
            bool en = LocalizationService.IsEnglish;
            SaveManager sm = SaveManager.Instance;
            if (sm != null && !sm.TrySpend(_bailAmount))
            {
                GameFeelAudio.PlayUiClick();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"Need {_bailAmount} ₺ for bail! Choose Community Service to earn your release instead."
                    : $"Kefalet için {_bailAmount} ₺ gerekli! Parası yetmeyenler Toplum Hizmeti yaparak çıkabilir.");
                return false;
            }

            GameFeelAudio.PlayCoinChime();
            ReleaseFromPrison(byBail: true);
            return true;
        }

        public void StartCommunityService()
        {
            if (!_isInPrison) return;
            if (_communityServiceUnlocked) return;

            _communityServiceUnlocked = true;
            ApplyCellDoorState(open: true);
            ConfigureActiveChores(_choresRequired, _choresCompleted);
            GameFeelAudio.PlayUiClick();
            RefreshHud();

            bool en = LocalizationService.IsEnglish;
            if (_wardenObj != null)
            {
                NpcSpeechBubbleManager.Say(_wardenObj.transform, en ? "Prison Warden" : "Cezaevi Gardiyanı",
                    en ? "Cell unlocked! Finish all yard chores to earn your release." : "Hücre açıldı! Avludaki tüm toplum hizmeti işlerini bitirmeden çıkış yok.",
                    4.0f, NpcBubbleMood.Alert, 2.08f);
            }
            PlayerModeController.Instance?.RaiseStatusMessage(en
                ? $"🧹 Cell unlocked! Complete {_choresRequired - _choresCompleted} glowing chores in the prison yard to be released."
                : $"🧹 Hücre kapısı açıldı! Tahliye olmak için avludaki {_choresRequired - _choresCompleted} toplum hizmeti görevini tamamla.");
        }

        public bool TryWorkNearestChore()
        {
            if (!_isInPrison || !_communityServiceUnlocked || _isWorkingChore) return false;
            ChoreStation nearest = FindNearestActiveChore(out float dist);
            if (nearest == null || dist > 3.6f) return false;

            _isWorkingChore = true;
            _activeChore = nearest;
            _choreWorkTimer = 0f;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.FootController != null)
            {
                Vector3 lookDir = nearest.WorldPos - mode.FootController.transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    mode.FootController.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                }
                mode.FootController.Humanoid?.PlayDoorReach(nearest.Root.transform, 1.4f, 0.25f);
            }
            GameFeelAudio.PlayUiClick();
            return true;
        }

        private void CompleteActiveChore()
        {
            if (_activeChore == null)
            {
                _isWorkingChore = false;
                return;
            }

            _activeChore.Completed = true;
            if (_activeChore.VisualProp != null) _activeChore.VisualProp.SetActive(false);
            if (_activeChore.Beacon != null) _activeChore.Beacon.SetActive(false);

            GameFeelAudio.SpawnBurst(_activeChore.WorldPos + Vector3.up * 0.65f, new Color(0.28f, 0.94f, 0.72f), count: 12, spread: 0.55f);
            GameFeelAudio.PlayCoinChime();

            _choresCompleted++;
            _isWorkingChore = false;
            _activeChore = null;

            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                sm.Data.prisonChoresCompleted = _choresCompleted;
                sm.Save();
            }

            bool en = LocalizationService.IsEnglish;
            if (_choresCompleted >= _choresRequired)
            {
                ReleaseFromPrison(byBail: false);
            }
            else
            {
                int left = _choresRequired - _choresCompleted;
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"✓ Community service chore done ({_choresCompleted}/{_choresRequired})! {left} remaining."
                    : $"✓ Toplum hizmeti görevi tamamlandı ({_choresCompleted}/{_choresRequired})! Kalan: {left}.");
                RefreshHud();
            }
        }

        private void ReleaseFromPrison(bool byBail)
        {
            int paid = _bailAmount;
            _isInPrison = false;
            _communityServiceUnlocked = false;
            _isWorkingChore = false;
            _activeChore = null;
            _choresCompleted = 0;

            ApplyCellDoorState(open: false);
            SetAllChoresVisible(false);

            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                sm.Data.isInPrison = false;
                sm.Data.prisonBailAmount = 0;
                sm.Data.prisonChoresRequired = 0;
                sm.Data.prisonChoresCompleted = 0;
                sm.Save();
            }

            PoliceWantedSystem.Instance?.ClearWantedQuietly();
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
            PlayerNeedsController.Instance?.RestoreHealth(100f);

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null)
            {
                if (mode.CurrentMode != ControlMode.OnFoot) mode.SetOnFootMode(snapCamera: true);
                mode.FootController?.TeleportTo(ReleaseGateWorldPos, Quaternion.Euler(0f, 90f, 0f));
                GameFeelAudio.PlayMilestoneFanfare();
                bool en = LocalizationService.IsEnglish;
                mode.RaiseStatusMessage(byBail
                    ? (en ? $"🔓 Paid {paid} ₺ bail — Released from Sultanbeyli Prison!" : $"🔓 {paid} ₺ kefalet ödendi — Sultanbeyli Cezaevi'nden tahliye oldun!")
                    : (en ? "🔓 Community service complete — Released from Sultanbeyli Prison!" : "🔓 Toplum hizmetini tamamladın — Sultanbeyli Cezaevi'nden tahliye oldun!"));
            }

            RefreshHud();
        }

        private void TeleportPlayerIntoPrison(bool toCourtyard)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return;
            if (mode.CurrentMode != ControlMode.OnFoot) mode.SetOnFootMode(snapCamera: true);
            Vector3 target = CompoundCenter + (toCourtyard ? CourtyardSpawnLocalPos : CellSpawnLocalPos);
            mode.FootController?.TeleportTo(target, Quaternion.Euler(0f, 90f, 0f));
            PlayerNeedsController.Instance?.RestoreHealth(100f);
        }

        // =====================================================================
        // UPDATE — CONTAINMENT GUARD, CHORE PROGRESS & CONTEXTUAL ACTION BUTTON
        // =====================================================================

        private void Update()
        {
            if (!_isInPrison) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (_escapeToastCooldown > 0f) _escapeToastCooldown -= dt;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || MainMenuController.IsMenuActive) return;

            // Keep HUD hidden in photo mode or main menu
            bool hideHud = (MobileDrivingAndPhotoHud.Instance != null && MobileDrivingAndPhotoHud.Instance.IsPhotoModeActive) || MainMenuController.IsMenuActive;
            if (_hudRoot != null && _hudRoot.activeSelf == hideHud) _hudRoot.SetActive(!hideHud);

            // 1. Strict anti-escape boundary check: player cannot walk/glitch/warp out while sentenced
            Vector3 p = mode.ActiveWorldPosition;
            Vector3 rel = p - CompoundCenter;
            bool outside = mode.CurrentMode != ControlMode.OnFoot ||
                           Mathf.Abs(rel.x) > 13.4f ||
                           Mathf.Abs(rel.z) > 12.4f ||
                           p.y < -1.0f || p.y > 5.2f;
            if (!_communityServiceUnlocked)
            {
                // Locked inside holding cell until player chooses Community Service or Pays Bail
                if (rel.x < -12.2f || rel.x > -5.2f || Mathf.Abs(rel.z) > 3.6f)
                {
                    outside = true;
                }
            }

            if (outside)
            {
                TeleportPlayerIntoPrison(_communityServiceUnlocked);
                if (_escapeToastCooldown <= 0f)
                {
                    _escapeToastCooldown = 2.8f;
                    bool en = LocalizationService.IsEnglish;
                    mode.RaiseStatusMessage(en
                        ? "🔒 You cannot leave prison! Pay bail or finish community service first."
                        : "🔒 Hapisten çıkamazsın! Önce kefalet öde veya toplum hizmetini tamamla.");
                }
                return;
            }

            // 2. Pulse glowing chore beacons in the courtyard
            if (_communityServiceUnlocked)
            {
                float pulse = 0.85f + 0.25f * Mathf.Sin(Time.time * 4.2f);
                for (int i = 0; i < _chores.Count; i++)
                {
                    ChoreStation ch = _chores[i];
                    if (ch.Beacon != null && ch.Beacon.activeSelf)
                    {
                        ch.Beacon.transform.localScale = new Vector3(0.42f * pulse, 1.35f, 0.42f * pulse);
                    }
                }
            }

            // 3. Active chore progress timer
            if (_isWorkingChore)
            {
                _choreWorkTimer += dt;
                float frac = Mathf.Clamp01(_choreWorkTimer / _choreWorkDuration);
                if (_workBarBg != null) _workBarBg.SetActive(true);
                if (_workBarFill != null) _workBarFill.rectTransform.anchorMax = new Vector2(frac, 1f);
                if (_workBarLabel != null && _activeChore != null)
                {
                    bool en = LocalizationService.IsEnglish;
                    string lbl = en ? _activeChore.LabelEn : _activeChore.LabelTr;
                    _workBarLabel.text = $"{lbl}... {Mathf.RoundToInt(frac * 100f)}%";
                }
                if (_doChoreBtn != null && _doChoreBtn.gameObject.activeSelf) _doChoreBtn.gameObject.SetActive(false);

                if (_choreWorkTimer >= _choreWorkDuration)
                {
                    if (_workBarBg != null) _workBarBg.SetActive(false);
                    CompleteActiveChore();
                }
                return;
            }
            else if (_workBarBg != null && _workBarBg.activeSelf)
            {
                _workBarBg.SetActive(false);
            }

            // 4. Contextual "Do Chore" button when standing near an active courtyard chore
            if (_communityServiceUnlocked && _doChoreBtn != null)
            {
                ChoreStation near = FindNearestActiveChore(out float nearDist);
                bool canWork = near != null && nearDist <= 3.4f && !mode.IsModalLocked;
                if (_doChoreBtn.gameObject.activeSelf != canWork) _doChoreBtn.gameObject.SetActive(canWork);
                if (canWork && _doChoreBtnLabel != null)
                {
                    bool en = LocalizationService.IsEnglish;
                    _doChoreBtnLabel.text = en ? $"🧹 {near.LabelEn}" : $"🧹 {near.LabelTr}";
                }
            }
        }

        private void HandleInteractPressed()
        {
            if (_isInPrison && _communityServiceUnlocked && !_isWorkingChore)
            {
                TryWorkNearestChore();
            }
        }

        private ChoreStation FindNearestActiveChore(out float bestDist)
        {
            bestDist = float.MaxValue;
            ChoreStation best = null;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return null;
            Vector3 p = mode.ActiveWorldPosition;

            for (int i = 0; i < _chores.Count; i++)
            {
                ChoreStation ch = _chores[i];
                if (ch.Completed || ch.Root == null || !ch.Root.activeSelf) continue;
                float d = Vector3.Distance(p, ch.WorldPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = ch;
                }
            }
            return best;
        }

        // =====================================================================
        // 3D PRISON COMPOUND BUILDER ("SULTANBEYLİ CEZAEVİ")
        // =====================================================================

        private void BuildPrisonCompound()
        {
            _compoundRoot = new GameObject("Sultanbeyli_Prison_Compound");
            _compoundRoot.transform.SetParent(transform, false);
            _compoundRoot.transform.position = CompoundCenter;
            Transform root = _compoundRoot.transform;

            // 1. Concrete yard floor + driveway connecting east gate (x=+14) to Turgut Reis Road (x=+48 local -> 214 world)
            Box("Prison_YardSlab", root, new Vector3(0f, 0.04f, 0f), new Vector3(28.5f, 0.12f, 26.5f), _yardAsphaltMat, solid: true);
            Box("Prison_Driveway", root, new Vector3(31f, 0.025f, 0f), new Vector3(36f, 0.06f, 7.5f), _yardAsphaltMat, solid: false);

            // 2. High 4.2m Concrete Perimeter Walls + Barbed Rail (strict physical containment!)
            Box("PerimeterWall_N", root, new Vector3(0f, 2.1f,  13.0f), new Vector3(28.4f, 4.2f, 0.55f), _concreteMat, solid: true);
            Box("PerimeterWall_S", root, new Vector3(0f, 2.1f, -13.0f), new Vector3(28.4f, 4.2f, 0.55f), _concreteMat, solid: true);
            Box("PerimeterWall_W", root, new Vector3(-14.0f, 2.1f, 0f), new Vector3(0.55f, 4.2f, 26.4f), _concreteMat, solid: true);
            // East wall with locked heavy steel gate in center
            Box("PerimeterWall_E_N", root, new Vector3(14.0f, 2.1f,  8.5f), new Vector3(0.55f, 4.2f, 9.5f), _concreteMat, solid: true);
            Box("PerimeterWall_E_S", root, new Vector3(14.0f, 2.1f, -8.5f), new Vector3(0.55f, 4.2f, 9.5f), _concreteMat, solid: true);
            Box("FrontGate_Lintel",  root, new Vector3(14.0f, 4.0f, 0f),    new Vector3(0.85f, 1.0f, 8.2f), _wallDarkMat, solid: true);
            Box("FrontGate_Locked",  root, new Vector3(14.0f, 1.75f, 0f),   new Vector3(0.24f, 3.5f, 7.6f), _ironBarMat, solid: true);
            // Red security beacon above gate
            Box("FrontGate_Beacon",  root, new Vector3(14.4f, 4.65f, 0f),   new Vector3(0.32f, 0.32f, 0.32f), _redBeaconMat, solid: false);

            // Razor wire top steel rail along all 4 perimeter walls
            Box("TopRail_N", root, new Vector3(0f, 4.35f,  13.0f), new Vector3(28.4f, 0.14f, 0.18f), _ironBarMat, solid: false);
            Box("TopRail_S", root, new Vector3(0f, 4.35f, -13.0f), new Vector3(28.4f, 0.14f, 0.18f), _ironBarMat, solid: false);
            Box("TopRail_W", root, new Vector3(-14.0f, 4.35f, 0f), new Vector3(0.18f, 0.14f, 26.4f), _ironBarMat, solid: false);

            // 4 Corner Watchtowers
            Vector3[] towers = { new(-13.4f, 0f, 12.4f), new(13.4f, 0f, 12.4f), new(-13.4f, 0f, -12.4f), new(13.4f, 0f, -12.4f) };
            for (int t = 0; t < towers.Length; t++)
            {
                Transform tw = new GameObject($"WatchTower_{t}").transform;
                tw.SetParent(root, false);
                tw.localPosition = towers[t];
                Box("TowerShaft", tw, new Vector3(0f, 3.2f, 0f), new Vector3(2.2f, 6.4f, 2.2f), _wallDarkMat, solid: true);
                Box("TowerCab",   tw, new Vector3(0f, 6.8f, 0f), new Vector3(2.8f, 1.4f, 2.8f), _concreteMat, solid: false);
                Box("TowerRoof",  tw, new Vector3(0f, 7.65f, 0f), new Vector3(3.1f, 0.25f, 3.1f), _accentBlueMat, solid: false);
            }

            // Overhead Sign on Front Gate ("SULTANBEYLİ CEZAEVİ")
            BuildGateSign(root, new Vector3(14.55f, 4.10f, 0f));

            // 3. West Holding Cell Block (x = -12.8 .. -5.0, z = -4.2 .. +4.2)
            Box("CellFloor",    root, new Vector3(-8.9f, 0.09f, 0f),    new Vector3(7.8f, 0.10f, 8.6f), _concreteMat, solid: true);
            Box("CellRoof",     root, new Vector3(-8.9f, 3.55f, 0f),    new Vector3(8.2f, 0.30f, 9.0f), _wallDarkMat, solid: true);
            Box("CellWall_N",   root, new Vector3(-8.9f, 1.80f,  4.2f), new Vector3(7.8f, 3.4f, 0.35f), _concreteMat, solid: true);
            Box("CellWall_S",   root, new Vector3(-8.9f, 1.80f, -4.2f), new Vector3(7.8f, 3.4f, 0.35f), _concreteMat, solid: true);
            Box("CellWall_W",   root, new Vector3(-12.7f, 1.80f, 0f),   new Vector3(0.35f, 3.4f, 8.6f), _concreteMat, solid: true);

            // Front Cell Iron Bars (left & right fixed bar sections + sliding center bar door)
            for (int b = -4; b <= 4; b++)
            {
                float bz = b * 0.88f;
                if (Mathf.Abs(bz) < 1.15f) continue; // center doorway gap
                Box($"CellBar_{b}", root, new Vector3(-5.05f, 1.75f, bz), new Vector3(0.08f, 3.35f, 0.08f), _ironBarMat, solid: false);
            }
            // Invisible solid colliders for left/right bar grilles
            Box("CellBarsCol_N", root, new Vector3(-5.05f, 1.75f,  2.65f), new Vector3(0.22f, 3.4f, 2.9f), _ironBarMat, solid: true, visible: false);
            Box("CellBarsCol_S", root, new Vector3(-5.05f, 1.75f, -2.65f), new Vector3(0.22f, 3.4f, 2.9f), _ironBarMat, solid: true, visible: false);

            // Sliding Iron Bar Cell Door (opens when Community Service starts!)
            _cellDoorObj = new GameObject("PrisonCell_SlidingDoor");
            _cellDoorObj.transform.SetParent(root, false);
            _cellDoorClosedLocalPos = new Vector3(-5.05f, 0f, 0f);
            _cellDoorOpenLocalPos = new Vector3(-5.05f, 0f, 2.45f);
            _cellDoorObj.transform.localPosition = _cellDoorClosedLocalPos;
            Box("DoorFrameTop", _cellDoorObj.transform, new Vector3(0f, 3.20f, 0f), new Vector3(0.14f, 0.14f, 2.30f), _ironBarMat, solid: false);
            Box("DoorFrameMid", _cellDoorObj.transform, new Vector3(0f, 1.55f, 0f), new Vector3(0.14f, 0.12f, 2.30f), _ironBarMat, solid: false);
            for (int db = -2; db <= 2; db++)
            {
                Box($"DoorBar_{db}", _cellDoorObj.transform, new Vector3(0f, 1.65f, db * 0.45f), new Vector3(0.07f, 3.15f, 0.07f), _ironBarMat, solid: false);
            }
            BoxCollider doorCol = _cellDoorObj.AddComponent<BoxCollider>();
            doorCol.center = new Vector3(0f, 1.65f, 0f);
            doorCol.size = new Vector3(0.24f, 3.3f, 2.30f);

            // Cell Interior Furniture: Bunk Bed + Steel Sink/Bench
            Box("BunkFrame",   root, new Vector3(-11.2f, 0.35f,  2.4f), new Vector3(2.1f, 0.14f, 1.05f), _ironBarMat, solid: true);
            Box("BunkMattress",root, new Vector3(-11.2f, 0.50f,  2.4f), new Vector3(1.98f, 0.16f, 0.94f), _mattressMat, solid: false);
            Box("CellBench",   root, new Vector3(-11.2f, 0.36f, -2.4f), new Vector3(1.8f, 0.45f, 0.58f), _woodMat, solid: true);

            // 4. Courtyard Community Service Workstations (5 physical stations inside the fenced yard!)
            AddChoreStation(root, "yard_trash_1", "Avlu Çöpünü Süpür", "Sweep Yard Litter", new Vector3(1.8f, 0.12f, 6.2f), isTrash: true);
            AddChoreStation(root, "yard_trash_2", "Kuzey Köşeyi Temizle", "Clean North Corner", new Vector3(7.6f, 0.12f, 7.5f), isTrash: true);
            AddChoreStation(root, "yard_crates",  "Malzeme Kolilerini İstifle", "Stack Supply Crates", new Vector3(8.5f, 0.12f, -5.8f), isCrate: true);
            AddChoreStation(root, "yard_wall",    "Avlu Duvarını Temizle", "Scrub Yard Wall", new Vector3(1.5f, 0.12f, -11.4f), isWall: true);
            AddChoreStation(root, "yard_bench",   "Avlu Bankını Onar", "Repair Yard Bench", new Vector3(6.2f, 0.12f, 0.4f), isBench: true);

            // 5. Uniformed Prison Warden NPC standing outside cell door
            StartCoroutine(SpawnPrisonWardenDelayed(root));
        }

        private void AddChoreStation(Transform root, string id, string tr, string en, Vector3 localPos,
            bool isTrash = false, bool isCrate = false, bool isWall = false, bool isBench = false)
        {
            GameObject stGo = new GameObject($"PrisonChore_{id}");
            stGo.transform.SetParent(root, false);
            stGo.transform.localPosition = localPos;

            GameObject prop = new GameObject("ChoreVisual");
            prop.transform.SetParent(stGo.transform, false);
            if (isTrash)
            {
                Box("Bag1", prop.transform, new Vector3(-0.25f, 0.22f, 0.1f), new Vector3(0.45f, 0.42f, 0.42f), _trashMat, solid: false);
                Box("Bag2", prop.transform, new Vector3(0.28f, 0.18f, -0.15f), new Vector3(0.38f, 0.34f, 0.38f), _trashMat, solid: false);
                Box("Scrap", prop.transform, new Vector3(0f, 0.06f, 0.35f), new Vector3(0.55f, 0.08f, 0.32f), _woodMat, solid: false);
            }
            else if (isCrate)
            {
                Box("Crate1", prop.transform, new Vector3(-0.35f, 0.32f, 0f), new Vector3(0.68f, 0.64f, 0.68f), _woodMat, solid: true);
                Box("Crate2", prop.transform, new Vector3(0.40f, 0.32f, 0.15f), new Vector3(0.64f, 0.64f, 0.64f), _woodMat, solid: true);
                Box("Crate3", prop.transform, new Vector3(0.05f, 0.94f, 0.05f), new Vector3(0.60f, 0.60f, 0.60f), _woodMat, solid: false);
            }
            else if (isWall)
            {
                Box("DirtPatch", prop.transform, new Vector3(0f, 1.15f, -1.12f), new Vector3(2.2f, 1.35f, 0.06f), _trashMat, solid: false);
                Box("Bucket", prop.transform, new Vector3(0.45f, 0.20f, -0.35f), new Vector3(0.34f, 0.38f, 0.34f), _accentBlueMat, solid: false);
            }
            else if (isBench)
            {
                Box("BenchSeat", prop.transform, new Vector3(0f, 0.44f, 0f), new Vector3(2.0f, 0.12f, 0.56f), _woodMat, solid: true);
                Box("BenchLegL", prop.transform, new Vector3(-0.78f, 0.22f, 0f), new Vector3(0.14f, 0.44f, 0.48f), _ironBarMat, solid: false);
                Box("BenchLegR", prop.transform, new Vector3( 0.78f, 0.22f, 0f), new Vector3(0.14f, 0.44f, 0.48f), _ironBarMat, solid: false);
            }

            // Glowing vertical cyan marker pillar so player spots chores effortlessly
            GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beacon.name = "ChoreBeacon";
            beacon.transform.SetParent(stGo.transform, false);
            beacon.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            beacon.transform.localScale = new Vector3(0.40f, 1.35f, 0.40f);
            Collider bc = beacon.GetComponent<Collider>();
            if (bc != null) Destroy(bc);
            Renderer br = beacon.GetComponent<Renderer>();
            if (br != null) { br.sharedMaterial = _beaconCyanMat; br.shadowCastingMode = ShadowCastingMode.Off; }

            _chores.Add(new ChoreStation
            {
                Id = id,
                LabelTr = tr,
                LabelEn = en,
                WorldPos = CompoundCenter + localPos,
                Root = stGo,
                VisualProp = prop,
                Beacon = beacon,
                Completed = false
            });
        }

        private IEnumerator SpawnPrisonWardenDelayed(Transform root)
        {
            yield return null;
            yield return null;
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) yield break;

            ProceduralHumanoid hum = ProceduralHumanoid.CloneVisible(template, root);
            hum.name = "PrisonWarden_NPC";
            hum.transform.localPosition = new Vector3(-3.2f, 0.12f, 2.2f);
            hum.transform.localRotation = Quaternion.Euler(0f, -110f, 0f);
            hum.transform.localScale = Vector3.one * 1.04f;

            Collider[] oldCols = hum.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < oldCols.Length; c++) Destroy(oldCols[c]);
            CapsuleCollider cap = hum.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = 0.30f;
            cap.height = 1.76f;
            cap.center = new Vector3(0f, 0.88f, 0f);
            WorldPhysicsSolidifier.EnsureKinematicRigidbody(hum.gameObject);

            MixamoNpcSkin.TryAttach(hum, CharacterArchetype.Worker, new Color(0.08f, 0.14f, 0.28f), leatherCoat: false, tintStrength: 0.90f);
            _wardenObj = hum.gameObject;
        }

        private void BuildGateSign(Transform root, Vector3 localPos)
        {
            GameObject signGo = new GameObject("PrisonGateSign");
            signGo.transform.SetParent(root, false);
            signGo.transform.localPosition = localPos;
            signGo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            Box("SignBoard", signGo.transform, Vector3.zero, new Vector3(6.2f, 0.95f, 0.14f), _accentBlueMat, solid: false);
            GameObject txtGo = new GameObject("SignText");
            txtGo.transform.SetParent(signGo.transform, false);
            txtGo.transform.localPosition = new Vector3(0f, 0f, -0.09f);
            TextMesh tm = txtGo.AddComponent<TextMesh>();
            tm.text = "SULTANBEYLİ CEZAEVİ";
            tm.fontSize = 48;
            tm.characterSize = 0.085f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            tm.fontStyle = FontStyle.Bold;
        }

        private void ApplyCellDoorState(bool open)
        {
            if (_cellDoorObj == null) return;
            _cellDoorObj.transform.localPosition = open ? _cellDoorOpenLocalPos : _cellDoorClosedLocalPos;
            BoxCollider col = _cellDoorObj.GetComponent<BoxCollider>();
            if (col != null) col.enabled = !open;
        }

        private void ConfigureActiveChores(int requiredCount, int completedCount)
        {
            for (int i = 0; i < _chores.Count; i++)
            {
                ChoreStation ch = _chores[i];
                bool inSentence = i < requiredCount;
                bool done = i < completedCount;
                ch.Completed = !inSentence || done;
                if (ch.Root != null) ch.Root.SetActive(inSentence);
                if (ch.VisualProp != null) ch.VisualProp.SetActive(inSentence && !done);
                if (ch.Beacon != null) ch.Beacon.SetActive(inSentence && !done && _communityServiceUnlocked);
            }
        }

        private void SetAllChoresVisible(bool visible)
        {
            for (int i = 0; i < _chores.Count; i++)
            {
                if (_chores[i].Root != null) _chores[i].Root.SetActive(visible);
            }
        }

        // =====================================================================
        // MOBILE PRISON HUD (BAIL + COMMUNITY SERVICE + CONTEXTUAL CHORE BUTTON)
        // =====================================================================

        private void BuildPrisonHud()
        {
            GameObject canvasGo = new GameObject("OurWorld_PrisonHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 152;
            OurWorldUiKit.ApplyResponsiveScaler(canvasGo.GetComponent<CanvasScaler>());
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(canvasGo.transform);

            // Top-Center Compact Prison Sentence Card
            _hudRoot = new GameObject("PrisonSentenceCard", typeof(RectTransform), typeof(Image));
            _hudRoot.transform.SetParent(safe, false);
            RectTransform rt = (RectTransform)_hudRoot.transform;
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -14f);
            rt.sizeDelta = new Vector2(460f, 152f);
            OurWorldUiKit.ApplyRounded(_hudRoot.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, new Color(0.06f, 0.08f, 0.13f, 0.94f));
            OurWorldUiKit.AddHairlineBorder(_hudRoot.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(0.95f, 0.34f, 0.28f, 0.62f));

            _hudTitle = MakeLabel("PrisonTitle", _hudRoot.transform, new Vector2(0f, -8f), new Vector2(-20f, 28f), 20, FontStyle.Bold, new Color(1.0f, 0.42f, 0.34f));
            _hudStatus = MakeLabel("PrisonStatus", _hudRoot.transform, new Vector2(0f, -38f), new Vector2(-20f, 34f), 14, FontStyle.Normal, new Color(0.92f, 0.95f, 0.99f));

            // Community Service Progress Bar
            _progressBg = new GameObject("ChoreProgressBg", typeof(RectTransform), typeof(Image));
            _progressBg.transform.SetParent(_hudRoot.transform, false);
            RectTransform pbrt = (RectTransform)_progressBg.transform;
            pbrt.anchorMin = new Vector2(0f, 1f);
            pbrt.anchorMax = new Vector2(1f, 1f);
            pbrt.pivot = new Vector2(0.5f, 1f);
            pbrt.anchoredPosition = new Vector2(0f, -76f);
            pbrt.sizeDelta = new Vector2(-28f, 10f);
            _progressBg.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.16f);

            GameObject pf = new GameObject("ChoreProgressFill", typeof(RectTransform), typeof(Image));
            pf.transform.SetParent(_progressBg.transform, false);
            RectTransform pfrt = (RectTransform)pf.transform;
            pfrt.anchorMin = Vector2.zero;
            pfrt.anchorMax = new Vector2(0f, 1f);
            pfrt.offsetMin = Vector2.zero;
            pfrt.offsetMax = Vector2.zero;
            _progressFill = pf.GetComponent<Image>();
            _progressFill.color = new Color(0.24f, 0.90f, 0.64f, 1f);

            // Two bottom action pills: Pay Bail (left) + Community Service (right)
            _bailBtn = OurWorldUiKit.CreatePillButton("Btn_PayBail", _hudRoot.transform, "Kefalet Öde", 16,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _bailBtnLabel, () => TryPayBail());
            RectTransform brt = (RectTransform)_bailBtn.transform;
            brt.anchorMin = new Vector2(0f, 0f);
            brt.anchorMax = new Vector2(0f, 0f);
            brt.pivot = new Vector2(0f, 0f);
            brt.anchoredPosition = new Vector2(14f, 12f);
            brt.sizeDelta = new Vector2(210f, 46f);

            _serviceBtn = OurWorldUiKit.CreatePillButton("Btn_CommunityService", _hudRoot.transform, "Toplum Hizmeti", 16,
                new Color(0.18f, 0.72f, 0.56f), Color.white, Color.clear, out _serviceBtnLabel, () => StartCommunityService());
            RectTransform srt = (RectTransform)_serviceBtn.transform;
            srt.anchorMin = new Vector2(1f, 0f);
            srt.anchorMax = new Vector2(1f, 0f);
            srt.pivot = new Vector2(1f, 0f);
            srt.anchoredPosition = new Vector2(-14f, 12f);
            srt.sizeDelta = new Vector2(210f, 46f);

            // Contextual Big Action Button when near a courtyard chore
            _doChoreBtn = OurWorldUiKit.CreatePillButton("Btn_DoPrisonChore", safe, "🧹 İşi Yap", 20,
                new Color(0.16f, 0.78f, 0.66f), Color.white, Color.clear, out _doChoreBtnLabel, () => TryWorkNearestChore());
            RectTransform drt = (RectTransform)_doChoreBtn.transform;
            drt.anchorMin = new Vector2(0.5f, 0.24f);
            drt.anchorMax = new Vector2(0.5f, 0.24f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(290f, 56f);
            _doChoreBtn.gameObject.SetActive(false);

            // Working progress bar
            _workBarBg = new GameObject("ChoreWorkBarBg", typeof(RectTransform), typeof(Image));
            _workBarBg.transform.SetParent(safe, false);
            RectTransform wbrt = (RectTransform)_workBarBg.transform;
            wbrt.anchorMin = new Vector2(0.5f, 0.24f);
            wbrt.anchorMax = new Vector2(0.5f, 0.24f);
            wbrt.pivot = new Vector2(0.5f, 0.5f);
            wbrt.sizeDelta = new Vector2(320f, 42f);
            _workBarBg.GetComponent<Image>().color = new Color(0.06f, 0.10f, 0.14f, 0.92f);

            GameObject wf = new GameObject("ChoreWorkFill", typeof(RectTransform), typeof(Image));
            wf.transform.SetParent(_workBarBg.transform, false);
            RectTransform wfrt = (RectTransform)wf.transform;
            wfrt.anchorMin = Vector2.zero;
            wfrt.anchorMax = new Vector2(0f, 1f);
            wfrt.offsetMin = Vector2.zero;
            wfrt.offsetMax = Vector2.zero;
            _workBarFill = wf.GetComponent<Image>();
            _workBarFill.color = new Color(0.20f, 0.86f, 0.62f, 0.92f);

            GameObject wl = new GameObject("ChoreWorkLabel", typeof(RectTransform), typeof(Text));
            wl.transform.SetParent(_workBarBg.transform, false);
            RectTransform wlrt = (RectTransform)wl.transform;
            wlrt.anchorMin = Vector2.zero;
            wlrt.anchorMax = Vector2.one;
            wlrt.offsetMin = Vector2.zero;
            wlrt.offsetMax = Vector2.zero;
            _workBarLabel = wl.GetComponent<Text>();
            _workBarLabel.font = OurWorldUiKit.DefaultFont;
            _workBarLabel.fontSize = 17;
            _workBarLabel.fontStyle = FontStyle.Bold;
            _workBarLabel.alignment = TextAnchor.MiddleCenter;
            _workBarLabel.color = Color.white;
            _workBarBg.SetActive(false);

            _hudRoot.SetActive(false);
        }

        private void RefreshHud()
        {
            if (_hudRoot == null) return;
            _hudRoot.SetActive(_isInPrison);
            if (!_isInPrison)
            {
                if (_doChoreBtn != null) _doChoreBtn.gameObject.SetActive(false);
                if (_workBarBg != null) _workBarBg.SetActive(false);
                return;
            }

            bool en = LocalizationService.IsEnglish;
            if (_hudTitle != null)
            {
                _hudTitle.text = en ? "🔒 SULTANBEYLI PRISON" : "🔒 SULTANBEYLİ CEZAEVİ";
            }
            if (_hudStatus != null)
            {
                if (!_communityServiceUnlocked)
                {
                    _hudStatus.text = en
                        ? $"Locked in cell. Pay {_bailAmount} ₺ bail OR start {_choresRequired} yard chores."
                        : $"Hücredesin. Çıkmak için {_bailAmount} ₺ kefalet öde VEYA {_choresRequired} toplum hizmeti yap.";
                }
                else
                {
                    _hudStatus.text = en
                        ? $"Community Service: {_choresCompleted} / {_choresRequired} completed — follow cyan markers!"
                        : $"Toplum Hizmeti: {_choresCompleted} / {_choresRequired} tamamlandı — mavi işaretlere git!";
                }
            }

            if (_progressFill != null)
            {
                float frac = _choresRequired > 0 ? Mathf.Clamp01((float)_choresCompleted / _choresRequired) : 0f;
                _progressFill.rectTransform.anchorMax = new Vector2(frac, 1f);
            }
            if (_bailBtnLabel != null)
            {
                _bailBtnLabel.text = en ? $"Pay Bail · {_bailAmount} ₺" : $"Kefalet · {_bailAmount} ₺";
            }
            if (_serviceBtn != null && _serviceBtnLabel != null)
            {
                _serviceBtn.interactable = !_communityServiceUnlocked;
                _serviceBtnLabel.text = _communityServiceUnlocked
                    ? (en ? $"Chores {_choresCompleted}/{_choresRequired}" : $"Görev {_choresCompleted}/{_choresRequired}")
                    : (en ? "Community Service" : "Toplum Hizmeti");
            }
        }

        private static Text MakeLabel(string name, Transform parent, Vector2 anchoredPos, Vector2 sizeDelta, int fontSize, FontStyle style, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            Text t = go.GetComponent<Text>();
            t.font = OurWorldUiKit.DefaultFont;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = col;
            return t;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool solid, bool visible = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (!solid && col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.enabled = visible;
                r.sharedMaterial = mat;
                r.shadowCastingMode = visible && scale.y >= 1.2f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return go;
        }

        private Material MakeMat(Shader sh, Color col, float smooth = 0.25f, float metal = 0f, Color? emission = null)
        {
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Color")) m.SetColor("_Color", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (emission.HasValue && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            _ownedMats.Add(m);
            return m;
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            if (lit == null) return;
            _concreteMat = MakeMat(lit, new Color(0.64f, 0.65f, 0.67f), 0.18f);
            _wallDarkMat = MakeMat(lit, new Color(0.28f, 0.30f, 0.34f), 0.22f);
            _ironBarMat = MakeMat(lit, new Color(0.14f, 0.16f, 0.19f), 0.58f, 0.72f);
            _yardAsphaltMat = MakeMat(lit, new Color(0.32f, 0.34f, 0.36f), 0.15f);
            _accentBlueMat = MakeMat(lit, new Color(0.10f, 0.24f, 0.48f), 0.35f);
            _beaconCyanMat = MakeMat(lit, new Color(0.18f, 0.90f, 0.88f, 0.72f), 0.65f, 0f, new Color(0.18f, 0.90f, 0.88f) * 2.2f);
            _woodMat = MakeMat(lit, new Color(0.54f, 0.38f, 0.22f), 0.20f);
            _trashMat = MakeMat(lit, new Color(0.20f, 0.24f, 0.20f), 0.15f);
            _mattressMat = MakeMat(lit, new Color(0.76f, 0.78f, 0.82f), 0.10f);
            _redBeaconMat = MakeMat(lit, new Color(0.98f, 0.18f, 0.16f), 0.75f, 0f, new Color(1.0f, 0.16f, 0.14f) * 3.0f);
        }
    }
}
