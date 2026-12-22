using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>Per-combatant K/D/HS and live state tracked across all 8 players in a 4v4 match.</summary>
    public sealed class TacticalCombatantStats
    {
        public string Name;
        public TacticalTeam Team;
        public bool IsPlayer;
        public int Kills;
        public int Deaths;
        public int Headshots;
        public bool Alive;
        public float Health;
        public TacticalWeaponId Weapon;
    }

    /// <summary>
    /// Full CS:GO-style 4 vs 4 Tactical Arena match controller:
    /// - 1st-Person FPS Viewmodel (default) + instant TPS (V) camera toggle
    /// - 6 tactical weapons (USP, Nova, MP7, AK-47, M4A1-S, AWP) + Armor/Helmet + 3 throwable grenades (HE, Smoke, Flash)
    /// - Crouch (C/Ctrl), Jump (Space), Sprint (Shift), Site A elevated ramps, C4 Plant/Defuse
    /// - Kill streaks (Double / Triple / ACE!), directional damage arc, ally radio callouts & Teammate Spectator.
    /// </summary>
    public sealed class TacticalArenaMatch : MonoBehaviour, IPlayableSportArena
    {
        public static TacticalArenaMatch Instance { get; private set; }
        public enum Phase { Idle, Buy, Live, RoundEnd, MatchOver }

        public const int RoundsToWin = 7;
        public const int MaxRounds = 13;
        public const float BuyTime = 10f;
        public const float LiveTime = 115f;
        public const float RoundEndTime = 4f;
        public const float PlantDuration = 2.8f;
        public const float DefuseDuration = 4.5f;
        public const float KitDefuseDuration = 2.5f;
        public const float BombFuseTime = 35f;

        public const int ArmorPrice = 650;
        public const int HelmetPrice = 1000;
        public const int DefuseKitPrice = 400;

        private static readonly string[] AllyNames = { "Mert", "Kaan", "Emre" };
        private static readonly string[] EnemyNames = { "Demir", "Volkan", "Kuzgun", "Yavuz" };

        // ---- State readable by HUD & Bots
        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public float PhaseTimer { get; private set; }
        public float RoundElapsedLive { get; private set; }
        public int RoundNumber { get; private set; }
        public int BlueRounds { get; private set; }
        public int RedRounds { get; private set; }
        public int Money { get; private set; }
        public float Health { get; private set; }
        public bool HasArmor { get; private set; }
        public bool HasHelmet { get; private set; }
        public bool HasDefuseKit { get; private set; }
        public bool IsKnifeEquipped { get; private set; }
        public bool BlueIsAttacking => RoundNumber <= 6;
        public bool IsTeamAttacking(TacticalTeam team) => team == TacticalTeam.Blue ? BlueIsAttacking : !BlueIsAttacking;
        public TacticalWeaponId Weapon { get; private set; }
        public int Ammo => IsKnifeEquipped ? 0 : _mag[(int)Weapon];
        public int MaxAmmo => IsKnifeEquipped ? 0 : TacticalWeaponCatalog.All[(int)Weapon].MagSize;
        public bool IsReloading => !IsKnifeEquipped && _reloadTimer > 0f;
        public bool IsAds => !IsKnifeEquipped && _ads;
        public bool IsFirstPerson { get; private set; } = true;
        public bool IsCrouching => _crouching;
        public bool AutoFireEnabled { get; private set; }
        public int SensPreset { get; private set; } = 1;
        public float TouchSensitivityMultiplier => SensPreset == 0 ? 0.74f : (SensPreset == 2 ? 1.32f : 1.0f);
        public bool IsSniperScoped => !IsKnifeEquipped && _ads && TacticalWeaponCatalog.All[(int)Weapon].UsesScope && CurrentPhase == Phase.Live && !_dead;
        public float CrosshairSpread01 => Mathf.Clamp01(
            (_bloom * 0.14f)
            + (_moveSpeedNow > 0.6f ? (_crouching ? 0.10f : 0.24f) : 0f)
            + (_jumpOffsetY > 0.05f ? 0.45f : 0f)
            - (_ads ? 0.34f : 0f)
            - (_crouching ? 0.14f : 0f));

        public int Kills { get; private set; }
        public int Deaths { get; private set; }
        public int Headshots { get; private set; }
        public int RoundKills => _roundKills;
        public readonly bool[] RoundKillHeadshots = new bool[4];
        public int RoundDamageDealt { get; private set; }
        public int RoundHitsDealt { get; private set; }
        public int LastReward { get; private set; }
        public int LastEarnedCareerXp { get; private set; }
        public int NextWinBonus => 3250;
        public int NextLossBonus => Mathf.Min(1400 + 500 * _lossStreak, 3400);
        public float PlayerFlashAlpha { get; private set; }
        public bool PlayerWonMatch { get; private set; }
        public string Banner { get; private set; }
        public string StreakBanner { get; private set; }
        public float StreakBannerTimer { get; private set; }
        public string RadioBanner { get; private set; }
        public float RadioBannerTimer { get; private set; }
        public string PlayerZoneCallout { get; private set; }
        public bool CanBuy => CurrentPhase == Phase.Buy;
        public bool OwnsWeapon(int i) => i >= 0 && i < _owned.Length && _owned[i];
        public int GetGrenadeCount(TacticalGrenadeType type) => _grenades[(int)type];

        // ---- C4 Bomb State
        public bool BombPlanted { get; private set; }
        public float BombTimer { get; private set; }
        public string BombSiteLabel { get; private set; }
        public Vector3 BombWorldPos { get; private set; }
        public Vector3 BombLocalPos { get; private set; }
        public string PlayerCurrentSite { get; private set; }
        public bool PlayerPlanting => _playerPlanting;
        public float PlayerPlantProgress01 => _playerPlanting ? Mathf.Clamp01(_playerPlantTimer / PlantDuration) : 0f;
        public bool PlayerDefusing => _playerDefusing;
        public float PlayerDefuseDuration => HasDefuseKit ? KitDefuseDuration : DefuseDuration;
        public float PlayerDefuseProgress01 => _playerDefusing ? Mathf.Clamp01(_playerDefuseTimer / PlayerDefuseDuration) : 0f;
        public bool CanPlayerDefuseNow => !BlueIsAttacking && BombPlanted && !_dead && CurrentPhase == Phase.Live
            && _player != null && (_player.transform.position - BombWorldPos).sqrMagnitude <= 2.65f * 2.65f;
        public bool AnyBotDefusing { get; private set; }
        public bool BotDefuserIsBlue { get; private set; }
        public float BotDefuseProgress01 { get; private set; }
        public bool AnyEnemyDefusing { get; private set; }
        public float EnemyDefuseProgress01 { get; private set; }
        public bool HasNearbyDroppedWeapon { get; private set; }
        public TacticalWeaponId NearbyDroppedWeaponId { get; private set; }

        // ---- 4v4 Teams & Spectator
        public IReadOnlyList<TacticalBot> AllBots => _bots;
        public IReadOnlyList<TacticalCombatantStats> Roster => _roster;
        public readonly List<string> KillFeed = new List<string>();
        public TacticalBot SpectatingBot => _spectateBot;
        public bool IsSpectating => _dead && CurrentPhase == Phase.Live && _spectateBot != null && _spectateBot.Alive;
        public bool FastForwardSpectate { get; private set; }
        public Material TracerMaterial => _tracerMat;

        public int BlueAliveCount
        {
            get
            {
                int n = (!_dead && _player != null) ? 1 : 0;
                for (int i = 0; i < _bots.Count; i++) if (_bots[i] != null && _bots[i].Alive && _bots[i].Team == TacticalTeam.Blue) n++;
                return n;
            }
        }

        public int RedAliveCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _bots.Count; i++) if (_bots[i] != null && _bots[i].Alive && _bots[i].Team == TacticalTeam.Red) n++;
                return n;
            }
        }

        // ---- IPlayableSportArena
        public bool IsPlayerActive => _player != null;
        public int HudRevision { get; private set; }
        public bool AcceptsPrimaryAction => _player != null && (!_dead || CurrentPhase == Phase.MatchOver);
        public bool HasSecondaryAction => _player != null && !_dead && CurrentPhase == Phase.Live;
        public Vector3 ReturnPosition => _returnPos;
        public Quaternion ReturnRotation => _returnRot;
        public bool CrosshairOnEnemy { get; private set; }
        public float ReloadProgress01 => _reloadTimer > 0f && _reloadDuration > 0.01f ? Mathf.Clamp01(1f - _reloadTimer / _reloadDuration) : 0f;

        // ---- Internals
        private PlayerFootController _player;
        private ThirdPersonCameraRig _cam;
        private TacticalArenaHud _hud;
        private TacticalArenaInstaller _installer;
        private TacticalFpsViewmodel _fpsViewmodel;
        private readonly Dictionary<Renderer, ShadowCastingMode> _savedPlayerShadows = new Dictionary<Renderer, ShadowCastingMode>(32);
        private bool _playerBodyHiddenForFps;

        private readonly List<TacticalBot> _bots = new List<TacticalBot>(8);
        private readonly List<TacticalCombatantStats> _roster = new List<TacticalCombatantStats>(8);
        private readonly bool[] _owned = new bool[6];
        private readonly int[] _mag = new int[6];
        private readonly int[] _grenades = new int[3];
        private Vector3 _returnPos;
        private Quaternion _returnRot = Quaternion.identity;
        private int _lossStreak;
        private int _roundKills;
        private bool _rewardPaid;

        private GameObject _tpsGun;
        private Transform _tpsMuzzle;
        private GameObject _tpsFlash;
        private float _tpsFlashTimer;
        private float _fireCooldown;
        private float _reloadTimer;
        private float _reloadDuration;
        private float _recoil01;
        private float _bloom;
        private bool _ads;
        private bool _dead;
        private bool _crouching;
        private float _crouchEyeBlend;
        private float _jumpOffsetY;
        private float _jumpVelY;
        private float _moveSpeedNow;
        private Vector3 _moveVel;
        private float _lastStrafeInput;
        private float _weaponRunBlend;
        private bool _wasSprintingVisual;
        private bool _playerHasRetargeter;
        private MixamoPoseRetargeter _playerRetargeter;
        private float _savedNearClip = 0.3f;
        private bool _hasSavedNearClip;
        private bool _playerPlanting;
        private float _playerPlantTimer;
        private bool _playerDefusing;
        private float _playerDefuseTimer;
        private bool _awpReleaseFireArmed;
        private float _autoQuickScopeDelay;
        private float _autoBurstCooldown;
        private float _crosshairEnemyDist = 99f;
        private TacticalBot _spectateBot;
        private float _footstepAccum;

        // CS:GO Spray pattern, smooth recoil recovery, weapon bolt/pump actions, flashbang & pooled FX
        private int _sprayShotCount;
        private float _timeSinceLastShot = 99f;
        private float _pendingRecoilPitch;
        private float _pendingRecoilYaw;
        private int _weaponActionKind; // 0=none, 1=shotgun pump, 2=sniper bolt
        private float _weaponActionTimer;
        private float _weaponActionDuration;
        private bool _pendingActionAudioClick;
        private float _playerFlashTimer;
        private float _playerFlashMaxDur;
        private float _playerFlashPeak;
        private bool _clutchArmed;
        private int _clutchEnemyCount;
        private Vector3 _redContactLocal;
        private float _redContactTimer;
        private Vector3 _blueContactLocal;
        private float _blueContactTimer;
        private float _defuseAlertCooldown;
        private int _lastHudStateHash;

        private Material _bulletHoleMat;
        private readonly List<GameObject> _bulletHoles = new List<GameObject>(32);
        private int _bulletHoleCursor;
        private readonly RaycastHit[] _rayHitsBuffer = new RaycastHit[24];

        private GameObject _bombObj;
        private MeshRenderer _bombLedRenderer;
        private float _bombBeepAccum;
        private Material _tracerMat;
        private Material _tracerBlueMat;
        private Material _bombLedOnMat;
        private Material _bombLedOffMat;
        private readonly LineRenderer[] _tracerPool = new LineRenderer[24];
        private readonly float[] _tracerTimers = new float[24];
        private int _tracerCursor;
        private readonly List<(GameObject go, TacticalWeaponId weaponId, float life)> _droppedWeapons
            = new List<(GameObject, TacticalWeaponId, float)>(8);

        public void SetReturnPoint(Vector3 pos, Quaternion rot, TacticalArenaInstaller installer)
        {
            _returnPos = pos;
            _returnRot = rot;
            _installer = installer;
        }

        private static string L(string tr, string en) => LocalizationService.IsEnglish ? en : tr;
        private Vector3 W(Vector3 local) => transform.TransformPoint(local);
        public Vector3 PlayerLocalPos => _player != null ? transform.InverseTransformPoint(_player.transform.position) : Vector3.zero;
        public float PlayerYawDeg => _cam != null ? _cam.Yaw : (_player != null ? _player.transform.eulerAngles.y : 0f);

        private void Awake() => Instance = this;
        private void OnDisable() => ResetSafetyState();
        private void OnDestroy() { ResetSafetyState(); if (Instance == this) Instance = null; }

        private void ResetSafetyState()
        {
            FastForwardSpectate = false;
            if (!MainMenuController.IsMenuActive && Time.timeScale > 1.05f) Time.timeScale = 1f;
            RestorePlayerBodyRenderers();
        }

        // ================================================================ IPlayableSportArena

        private bool _wasCrosshairOnEnemy;
        private bool _touchFireHeld;
        private const string PrefAutoFireKey = "ow_tactical_autofire";
        private const string PrefSensKey = "ow_tactical_sens";

        public void SetTouchFireHeld(bool held)
        {
            _touchFireHeld = held;
            if (held && CurrentPhase == Phase.Live && !_dead)
            {
                CancelPlayerPlant();
                CancelPlayerDefuse();
                // Mobile CS2 AWP Pro Quick-Scope: holding Fire while unscoped opens 8x scope; releasing fires!
                if (!IsKnifeEquipped && Weapon == TacticalWeaponId.SniperAwp && !_ads
                    && _reloadTimer <= 0f && _weaponActionTimer <= 0f && _fireCooldown <= 0f && _mag[(int)Weapon] > 0)
                {
                    _ads = true;
                    _awpReleaseFireArmed = true;
                    SyncPerspectiveVisuals();
                    ApplyCamera();
                    GameFeelAudio.PlayUiClick();
                    HudRevision++;
                    return;
                }
                TryFire();
            }
            else if (!held && _awpReleaseFireArmed)
            {
                _awpReleaseFireArmed = false;
                if (CurrentPhase == Phase.Live && !_dead && !IsKnifeEquipped && Weapon == TacticalWeaponId.SniperAwp && _ads)
                {
                    TryFire();
                }
            }
        }

        public void CycleSensitivityPreset()
        {
            SensPreset = (SensPreset + 1) % 3;
            PlayerPrefs.SetInt(PrefSensKey, SensPreset);
            PlayerPrefs.Save();
            ApplyCamera();
            GameFeelAudio.PlayUiClick();
            string sLbl = SensPreset == 0 ? L("DÜŞÜK", "LOW") : (SensPreset == 2 ? L("YÜKSEK", "HIGH") : L("ORTA", "MED"));
            Banner = L($"DOKUNMATİK NİŞAN HASSASİYETİ: {sLbl}", $"TOUCH AIM SENSITIVITY: {sLbl}");
            HudRevision++;
        }

        public void ToggleAutoFire()
        {
            AutoFireEnabled = !AutoFireEnabled;
            PlayerPrefs.SetInt(PrefAutoFireKey, AutoFireEnabled ? 1 : 0);
            PlayerPrefs.Save();
            GameFeelAudio.PlayUiClick();
            Banner = AutoFireEnabled
                ? L("OTO ATEŞ: AÇIK (Nişangah düşmana gelince ateş eder)", "AUTO-FIRE: ON (Fires automatically on enemy aim)")
                : L("OTO ATEŞ: KAPALI (Manuel ateş)", "AUTO-FIRE: OFF (Manual fire)");
            HudRevision++;
        }

        public void BeginPlayerMatch(PlayerFootController player)
        {
            _player = player;
            _playerRetargeter = _player.GetComponentInChildren<MixamoPoseRetargeter>(true);
            _playerHasRetargeter = _playerRetargeter != null;
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                if (!_hasSavedNearClip)
                {
                    _savedNearClip = mainCam.nearClipPlane;
                    _hasSavedNearClip = true;
                }
                mainCam.nearClipPlane = 0.03f; // Prevents FPS weapon & tactical hands (z=0.14..0.38m) from being clipped!
            }
            // Default Auto-Fire ON on mobile touchscreens for effortless 2-thumb FPS play; toggleable anytime in top-right HUD!
            int defaultAuto = Application.isMobilePlatform ? 1 : 0;
            AutoFireEnabled = PlayerPrefs.GetInt(PrefAutoFireKey, defaultAuto) != 0;
            SensPreset = Mathf.Clamp(PlayerPrefs.GetInt(PrefSensKey, 1), 0, 2);
            _touchFireHeld = false;
            _awpReleaseFireArmed = false;
            _wasCrosshairOnEnemy = false;
            _moveVel = Vector3.zero;
            _moveSpeedNow = 0f;
            _weaponRunBlend = 0f;
            _wasSprintingVisual = false;
            _crouching = false;
            _crouchEyeBlend = 0f;
            _jumpOffsetY = 0f;
            _jumpVelY = 0f;
            IsFirstPerson = true; // Crisp CS:GO FPS view by default; toggleable to TPS anytime with V!

            _player.SetSeatedState(true);
            _cam = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_hud == null) _hud = new GameObject("OurWorld_TacticalArenaHud").AddComponent<TacticalArenaHud>();
            _hud.Attach(this);
            _hud.SetVisible(true);

            if (_fpsViewmodel == null) _fpsViewmodel = gameObject.AddComponent<TacticalFpsViewmodel>();

            EnsureVfxMaterials();
            StartMatch();
        }

        public void EndPlayerMatch()
        {
            ResetSafetyState();
            ClearBots();
            ClearArenaUtilities();
            DestroyBomb();
            DestroyGuns();
            DestroyTracerPool();
            ClearBulletHoles();
            CrosshairOnEnemy = false;
            _pendingRecoilPitch = 0f;
            _pendingRecoilYaw = 0f;
            _sprayShotCount = 0;
            _weaponActionKind = 0;
            _weaponActionTimer = 0f;
            _playerFlashTimer = 0f;
            PlayerFlashAlpha = 0f;

            if (_hasSavedNearClip)
            {
                Camera mainCam = Camera.main;
                if (mainCam != null) mainCam.nearClipPlane = _savedNearClip;
                _hasSavedNearClip = false;
            }
            if (_cam != null)
            {
                _cam.SetAimSway(0f, 0f);
                if (_player != null) _cam.SetTarget(_player.transform, drivingMode: false, snapBehindTarget: true);
                _cam.SetAimCameraOverride(false, Vector3.zero, 4.6f, 58f);
                _cam.SnapBehindTargetImmediate();
            }
            if (_player != null)
            {
                if (_player.Humanoid != null)
                {
                    _player.Humanoid.ActiveWeaponTransform = null;
                    _player.Humanoid.WeaponRunBlend = 0f;
                    _player.Humanoid.SetCrouch(false);
                    _player.Humanoid.SetWeaponAimPose(false, false, 0f, 0f, 0f);
                }
                _player.SetExternalLocomotionVisual(0f, true, false);
                _player.SetSeatedState(false);
            }
            _hud?.SetVisible(false);
            CurrentPhase = Phase.Idle;
            _spectateBot = null;
            _player = null;
            _installer?.NotifyPlayerExitedArena();
            HudRevision++;
        }

        public void RequestExitArena()
        {
            if (_player == null) return;
            Vector3 retPos = ReturnPosition;
            // Safety: never drop the player underground below the island slab on arena exit!
            if (retPos.y < 0.05f) retPos.y = 0.14f;
            if (Physics.Raycast(new Vector3(retPos.x, retPos.y + 8f, retPos.z), Vector3.down, out RaycastHit hit, 16f, ~0, QueryTriggerInteraction.Ignore)
                && hit.point.y >= -0.2f && hit.point.y <= retPos.y + 1.5f)
            {
                retPos.y = Mathf.Max(0.14f, hit.point.y + 0.08f);
            }
            Quaternion retRot = ReturnRotation;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.CurrentMode == ControlMode.ArenaSport)
            {
                mode.SetOnFootMode(snapCamera: true);
                if (mode.FootController != null) mode.FootController.TeleportTo(retPos, retRot);
            }
            else
            {
                PlayerFootController p = _player;
                EndPlayerMatch();
                if (p != null) p.TeleportTo(retPos, retRot);
            }
            if (_cam != null)
            {
                _cam.SetAimCameraOverride(false, Vector3.zero, 4.6f, 58f);
                _cam.SnapBehindTargetImmediate();
            }
        }

        public void ToggleCameraPerspective()
        {
            if (_player == null || _dead) return;
            IsFirstPerson = !IsFirstPerson;
            SyncPerspectiveVisuals();
            ApplyCamera();
            GameFeelAudio.PlayUiClick();
            Banner = IsFirstPerson
                ? L("1. ŞAHIS (FPS CS GÖRÜNÜMÜ)", "1ST PERSON (CS FPS VIEW)")
                : L("3. ŞAHIS (TPS OMUZ GÖRÜNÜMÜ)", "3RD PERSON (TPS SHOULDER VIEW)");
            HudRevision++;
        }

        public void ToggleCrouch()
        {
            if (_player == null || _dead || CurrentPhase != Phase.Live) return;
            _crouching = !_crouching;
            ApplyCamera();
            GameFeelAudio.PlayUiClick();
            HudRevision++;
        }

        public void TriggerJump()
        {
            if (_player == null || _dead || CurrentPhase != Phase.Live) return;
            if (_jumpOffsetY <= 0.02f)
            {
                _crouching = false;
                _jumpVelY = 6.2f;
                GameFeelAudio.PlaySlideWhoosh();
            }
        }

        private void SyncPerspectiveVisuals()
        {
            bool useFps = IsFirstPerson && !_dead && CurrentPhase != Phase.MatchOver;
            bool scoped = IsSniperScoped;

            if (useFps) HidePlayerBodyForFps();
            else RestorePlayerBodyRenderers();

            if (_fpsViewmodel != null) _fpsViewmodel.SetVisible(useFps && !scoped);
            if (_tpsGun != null) _tpsGun.SetActive(!useFps && !scoped && !_dead);
        }

        private void HidePlayerBodyForFps()
        {
            if (_player == null || _playerBodyHiddenForFps) return;
            _savedPlayerShadows.Clear();
            Transform vis = _player.VisualRoot != null ? _player.VisualRoot : _player.transform;
            Renderer[] rends = vis.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                _savedPlayerShadows[r] = r.shadowCastingMode;
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            _playerBodyHiddenForFps = true;
        }

        private void RestorePlayerBodyRenderers()
        {
            if (!_playerBodyHiddenForFps) return;
            foreach (var kv in _savedPlayerShadows)
            {
                if (kv.Key != null) kv.Key.shadowCastingMode = kv.Value;
            }
            _savedPlayerShadows.Clear();
            _playerBodyHiddenForFps = false;
        }

        public void TriggerPrimaryAction()
        {
            if (_player == null) return;
            if (CurrentPhase == Phase.MatchOver) { StartMatch(); return; }
            if (CurrentPhase == Phase.Buy) { SkipBuyPhase(); return; }
            if (CurrentPhase == Phase.Live)
            {
                if (_dead) { CycleSpectateTarget(); return; }
                CancelPlayerPlant();
                TryFire();
            }
        }

        public void TriggerSecondaryAction()
        {
            if (_player == null || CurrentPhase != Phase.Live || _dead) return;
            if (IsKnifeEquipped)
            {
                CancelPlayerPlant();
                CancelPlayerDefuse();
                TryKnifeAttack(heavyStab: true);
                return;
            }
            if (_weaponActionKind == 2 && _weaponActionTimer > 0f) return; // Cannot scope mid-bolt cycle!
            _awpReleaseFireArmed = false;
            _ads = !_ads;
            SyncPerspectiveVisuals();
            ApplyCamera();
            GameFeelAudio.PlayUiClick();
            HudRevision++;
        }

        public void TriggerPrimaryRelease(float holdSeconds) { }
        public void TriggerSecondaryRelease(float holdSeconds) { }

        public string PrimaryButtonLabel()
        {
            if (CurrentPhase == Phase.MatchOver) return L("TEKRAR", "REMATCH");
            if (CurrentPhase == Phase.Buy) return L("HAZIR", "READY");
            if (_dead) return L("İZLE", "NEXT");
            return L("ATEŞ", "FIRE");
        }

        public string SecondaryButtonLabel() => IsKnifeEquipped
            ? L("AĞIR BIÇAK", "STAB")
            : (TacticalWeaponCatalog.All[(int)Weapon].UsesScope ? L("DÜRBÜN", "SCOPE") : L("NİŞAN", "AIM"));
        public string ControlsHintKey() => "sports.shooting.controls";
        public SportHudMeterState GetHudMeterState() => default;
        public string HudText() => string.Empty;

        private void EnsureVfxMaterials()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (_tracerMat == null)
            {
                _tracerMat = new Material(unlit) { color = new Color(1f, 0.88f, 0.45f) };
                if (_tracerMat.HasProperty("_BaseColor")) _tracerMat.SetColor("_BaseColor", new Color(1f, 0.88f, 0.45f));
            }
            if (_tracerBlueMat == null)
            {
                _tracerBlueMat = new Material(unlit) { color = new Color(0.55f, 0.90f, 1.0f) };
                if (_tracerBlueMat.HasProperty("_BaseColor")) _tracerBlueMat.SetColor("_BaseColor", new Color(0.55f, 0.90f, 1.0f));
            }
            if (_bombLedOnMat == null)
            {
                _bombLedOnMat = TacticalArenaMap.EmissiveMat(new Color(1f, 0.16f, 0.12f), new Color(3.2f, 0.35f, 0.25f));
            }
            if (_bombLedOffMat == null)
            {
                _bombLedOffMat = TacticalArenaMap.Mat(new Color(0.28f, 0.08f, 0.08f), 0.3f);
            }
        }

        // ================================================================ Match & Round Flow

        public void StartMatch()
        {
            ResetSafetyState();
            RoundNumber = 0;
            BlueRounds = 0;
            RedRounds = 0;
            Money = 1200; // Enough on Round 1 for Pistol + Armor or Grenades!
            Kills = Deaths = Headshots = 0;
            _lossStreak = 0;
            _rewardPaid = false;
            LastReward = 0;
            LastEarnedCareerXp = 0;
            HasArmor = HasHelmet = HasDefuseKit = false;
            IsKnifeEquipped = false;
            for (int i = 0; i < _owned.Length; i++) _owned[i] = i == 0;
            // Give starter CS utility kit on Round 1 (1 HE, 1 Smoke, 1 Flash) so tactical play shines immediately!
            _grenades[(int)TacticalGrenadeType.He] = 1;
            _grenades[(int)TacticalGrenadeType.Smoke] = 1;
            _grenades[(int)TacticalGrenadeType.Flash] = 1;
            KillFeed.Clear();

            _roster.Clear();
            _roster.Add(new TacticalCombatantStats
            {
                Name = L("SEN", "YOU"),
                Team = TacticalTeam.Blue,
                IsPlayer = true,
                Alive = true,
                Health = 100f,
                Weapon = TacticalWeaponId.Pistol9mm
            });
            string invitedFriend = SocialContactsAndSquadManager.GetActiveArenaAllyName();
            for (int i = 0; i < 3; i++)
            {
                string allyName = (i == 0 && !string.IsNullOrEmpty(invitedFriend)) ? invitedFriend : AllyNames[i];
                _roster.Add(new TacticalCombatantStats { Name = allyName, Team = TacticalTeam.Blue, Alive = true, Health = 100f });
            }
            for (int i = 0; i < 4; i++)
            {
                _roster.Add(new TacticalCombatantStats { Name = EnemyNames[i], Team = TacticalTeam.Red, Alive = true, Health = 100f });
            }

            StartRound();
        }

        private void StartRound()
        {
            FastForwardSpectate = false;
            if (!MainMenuController.IsMenuActive && Time.timeScale > 1.05f) Time.timeScale = 1f;

            RoundNumber++;
            _roundKills = 0;
            for (int i = 0; i < RoundKillHeadshots.Length; i++) RoundKillHeadshots[i] = false;
            RoundDamageDealt = 0;
            RoundHitsDealt = 0;
            ClearBots();
            ClearArenaUtilities();
            DestroyBomb();

            // Authentic CS2 Halftime Side Swap at Round 7 (MR6): swap Attack/Defense sides & reset pistol economy!
            bool isHalftimeSwap = RoundNumber == 7;
            if (isHalftimeSwap)
            {
                Money = 1200;
                _lossStreak = 0;
                HasArmor = HasHelmet = HasDefuseKit = false;
                for (int i = 0; i < _owned.Length; i++) _owned[i] = i == 0;
                Weapon = TacticalWeaponId.Pistol9mm;
                _grenades[(int)TacticalGrenadeType.He] = 1;
                _grenades[(int)TacticalGrenadeType.Smoke] = 1;
                _grenades[(int)TacticalGrenadeType.Flash] = 1;
            }

            _dead = false;
            IsKnifeEquipped = false;
            _awpReleaseFireArmed = false;
            _autoQuickScopeDelay = 0f;
            _autoBurstCooldown = 0f;
            _spectateBot = null;
            _moveVel = Vector3.zero;
            _moveSpeedNow = 0f;
            _weaponRunBlend = 0f;
            _wasSprintingVisual = false;
            _crouching = false;
            _crouchEyeBlend = 0f;
            _jumpOffsetY = 0f;
            _jumpVelY = 0f;
            Health = 100f;
            _ads = false;
            _reloadTimer = 0f;
            _weaponActionKind = 0;
            _weaponActionTimer = 0f;
            _pendingActionAudioClick = false;
            _playerFlashTimer = 0f;
            PlayerFlashAlpha = 0f;
            _clutchArmed = false;
            _clutchEnemyCount = 0;
            _redContactTimer = 0f;
            _blueContactTimer = 0f;
            _defuseAlertCooldown = 0f;
            _playerPlanting = false;
            _playerPlantTimer = 0f;
            _playerDefusing = false;
            _playerDefuseTimer = 0f;
            HasNearbyDroppedWeapon = false;
            RoundElapsedLive = 0f;
            AnyBotDefusing = false;
            BotDefuseProgress01 = 0f;
            AnyEnemyDefusing = false;
            EnemyDefuseProgress01 = 0f;

            if (!_owned[(int)Weapon]) Weapon = BestOwned();
            for (int i = 0; i < _mag.Length; i++) _mag[i] = TacticalWeaponCatalog.All[i].MagSize;
            EquipGuns(Weapon);

            Vector3[] blueSideSpawns = BlueIsAttacking ? TacticalArenaMap.BlueSpawns : TacticalArenaMap.RedSpawns;
            Vector3[] redSideSpawns = BlueIsAttacking ? TacticalArenaMap.RedSpawns : TacticalArenaMap.BlueSpawns;
            Quaternion blueRot = BlueIsAttacking ? transform.rotation : transform.rotation * Quaternion.Euler(0f, 180f, 0f);
            Quaternion redRot = BlueIsAttacking ? transform.rotation * Quaternion.Euler(0f, 180f, 0f) : transform.rotation;

            _player.TeleportTo(W(blueSideSpawns[0]) + Vector3.up * 0.02f, blueRot);
            _player.Humanoid?.SetLocomotion(0f, true, 0f);
            if (_cam != null)
            {
                _cam.SetTarget(_player.transform, drivingMode: false, snapBehindTarget: true);
                _cam.SetAimAngles(blueRot.eulerAngles.y, 1.0f);
            }
            SyncPerspectiveVisuals();
            ApplyCamera();

            _roster[0].Alive = true;
            _roster[0].Health = 100f;
            _roster[0].Weapon = Weapon;

            int halfRound = RoundNumber <= 6 ? RoundNumber : (RoundNumber - 6);
            bool botsHaveArmor = halfRound >= 2;
            bool botsHaveHelmet = halfRound >= 3;

            TacticalLaneRole[] allyRoles = { TacticalLaneRole.ALane, TacticalLaneRole.Mid, TacticalLaneRole.BLane };
            int carrierSlot = (RoundNumber % 2 == 1) ? 0 : 2; // Alternates Site A / Site B dedicated C4 carrier!
            for (int i = 0; i < 3; i++)
            {
                TacticalWeaponId w = PickBotWeaponForRound(halfRound, i, isSniperSlot: i == 1);
                string allyName = (1 + i < _roster.Count) ? _roster[1 + i].Name : AllyNames[i];
                TacticalBot ally = TacticalBot.Spawn(
                    this, 1 + i, allyName, TacticalTeam.Blue, allyRoles[i],
                    W(blueSideSpawns[1 + i]), blueRot, w, botsHaveArmor, botsHaveHelmet);
                ally.IsBombCarrier = BlueIsAttacking && (i == carrierSlot);
                _bots.Add(ally);
                _roster[1 + i].Alive = true;
                _roster[1 + i].Health = 100f;
                _roster[1 + i].Weapon = w;
            }

            TacticalLaneRole[] enemyRoles = { TacticalLaneRole.ALane, TacticalLaneRole.Mid, TacticalLaneRole.BLane, TacticalLaneRole.Flank };
            for (int i = 0; i < 4; i++)
            {
                TacticalWeaponId w = PickBotWeaponForRound(halfRound, i, isSniperSlot: i == 1);
                TacticalBot enemy = TacticalBot.Spawn(
                    this, 4 + i, EnemyNames[i], TacticalTeam.Red, enemyRoles[i],
                    W(redSideSpawns[i]), redRot, w, botsHaveArmor, botsHaveHelmet);
                enemy.IsBombCarrier = !BlueIsAttacking && (i == carrierSlot);
                _bots.Add(enemy);
                _roster[4 + i].Alive = true;
                _roster[4 + i].Health = 100f;
                _roster[4 + i].Weapon = w;
            }

            SetPhase(Phase.Buy, BuyTime);
            string sideTag = BlueIsAttacking ? L("HÜCUM (T · C4 KUR)", "ATTACK (T · PLANT C4)") : L("SAVUNMA (CT · BÖLGE KORU)", "DEFENSE (CT · DEFEND SITES)");
            if (isHalftimeSwap)
            {
                StreakBanner = L("🔄 DEVRE ARASI · TARAF DEĞİŞİMİ! (CT SAVUNMA)", "🔄 HALFTIME · SIDE SWAP! (CT DEFENSE)");
                StreakBannerTimer = 4.2f;
                Banner = L($"TUR {RoundNumber} · {sideTag} · Tabanca & İmha Kiti Al!", $"ROUND {RoundNumber} · {sideTag} · Pistol & Defuse Kit!");
            }
            else
            {
                Banner = RoundNumber == 1
                    ? L($"TUR 1 · {sideTag} · Cephanelik (B)", $"ROUND 1 · {sideTag} · Buy Menu (B)")
                    : L($"TUR {RoundNumber} · {sideTag} · Cephanelik (B)", $"ROUND {RoundNumber} · {sideTag} · Buy Menu (B)");
            }
            _hud?.SetBuyMenu(true);
            GameFeelAudio.PlayRangeBuzzer();
        }

        private static TacticalWeaponId PickBotWeaponForRound(int round, int slot, bool isSniperSlot)
        {
            if (round <= 1) return TacticalWeaponId.Pistol9mm;
            if (round == 2) return slot == 0 ? TacticalWeaponId.Shotgun12G : (slot == 1 ? TacticalWeaponId.SmgMp7 : TacticalWeaponId.Pistol9mm);
            if (round >= 3 && isSniperSlot && (round % 2 == 1)) return TacticalWeaponId.SniperAwp;
            return slot switch
            {
                0 => TacticalWeaponId.RifleAk,
                2 => TacticalWeaponId.CarbineM4S,
                3 => TacticalWeaponId.Shotgun12G,
                _ => TacticalWeaponId.SmgMp7
            };
        }

        public void SkipBuyPhase()
        {
            if (CurrentPhase != Phase.Buy) return;
            BeginLivePhase();
        }

        private void BeginLivePhase()
        {
            _hud?.SetBuyMenu(false);
            Banner = BlueIsAttacking
                ? L("HÜCUM BAŞLADI! · A veya B Bölgesine C4 Kur! (3: Karambit Bıçak)", "ATTACK LIVE! · Plant C4 at Site A or B! (3: Karambit Knife)")
                : L("SAVUNMA BAŞLADI! · A ve B Bölgelerini Tut, C4 Kurulursa Çöz!", "DEFENSE LIVE! · Hold Sites A & B, Defuse if C4 Planted!");
            SetPhase(Phase.Live, LiveTime);
            GameFeelAudio.PlayRangeBuzzer();
            if (BlueIsAttacking)
                AddRadioCallout(AllyNames[0], "A platformuna çıkıyorum, Mid'i kollayın!", "Pushing Site A platform, watch Mid!");
            else
                AddRadioCallout(AllyNames[0], "A ve B girişlerini tutuyoruz, Mid Kapı dikkat!", "Holding A & B entries, watch Mid Doors!");
        }

        private void SetPhase(Phase p, float time)
        {
            CurrentPhase = p;
            PhaseTimer = time;
            HudRevision++;
        }

        private void EndRound(bool blueWon, string reasonTr, string reasonEn)
        {
            if (CurrentPhase != Phase.Live) return;
            FastForwardSpectate = false;
            if (!MainMenuController.IsMenuActive && Time.timeScale > 1.05f) Time.timeScale = 1f;
            CancelPlayerPlant();
            CancelPlayerDefuse();

            if (blueWon)
            {
                BlueRounds++;
                Money += NextWinBonus;
                _lossStreak = 0;
                if (_clutchArmed && !_dead)
                {
                    Money += 300;
                    StreakBanner = L($"🏆 1v{_clutchEnemyCount} CLUTCH ZAFERİ! (+₺300)", $"🏆 1v{_clutchEnemyCount} CLUTCH! (+₺300)");
                    StreakBannerTimer = 3.6f;
                    GameFeelAudio.PlayMilestoneFanfare();
                }
                else
                {
                    GameFeelAudio.PlayCrowdCheer();
                }
            }
            else
            {
                RedRounds++;
                Money += NextLossBonus;
                _lossStreak++;
            }
            Money = Mathf.Min(Money, 16000);
            string dmgSummary = RoundHitsDealt > 0
                ? L($" · Hasar: {RoundDamageDealt} ({RoundHitsDealt} isabet)", $" · Dmg: {RoundDamageDealt} ({RoundHitsDealt} hits)")
                : string.Empty;
            Banner = (blueWon ? L("MAVİ TİM KAZANDI!", "BLUE TEAM WINS!") : L("KIRMIZI TİM KAZANDI", "RED TEAM WINS"))
                + " · " + L(reasonTr, reasonEn) + dmgSummary;
            _ads = false;
            SyncPerspectiveVisuals();
            ApplyCamera();
            SetPhase(Phase.RoundEnd, RoundEndTime);
            GameFeelAudio.PlayRangeBuzzer();
        }

        private void FinishMatch()
        {
            ResetSafetyState();
            PlayerWonMatch = BlueRounds > RedRounds;
            Banner = PlayerWonMatch ? L("4v4 MAÇI KAZANDIN!", "4v4 MATCH VICTORY!") : L("4v4 MAÇI KAYBETTİN", "4v4 MATCH DEFEAT");
            if (!_rewardPaid)
            {
                _rewardPaid = true;
                LastReward = PlayerWonMatch ? 650 + 50 * Kills : 200 + 25 * Kills;
                LastEarnedCareerXp = (PlayerWonMatch ? 45 : 20) + Kills * 6 + Headshots * 3;
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.AddMoney(LastReward);
                    SaveData sd = SaveManager.Instance.Data;
                    if (sd != null)
                    {
                        sd.sportsCareerXp += LastEarnedCareerXp;
                        sd.sportsTotalMatchesPlayed++;
                        sd.sportsTotalPrizeMoney += LastReward;
                        sd.reputationXp += PlayerWonMatch ? 12 : 5;
                    }
                    SaveManager.Instance.Save();
                }
                if (PlayerWonMatch) GameFeelAudio.PlayMilestoneFanfare();
                else GameFeelAudio.PlayCoinChime();
                SportMatchEvents.NotifyMatchFinished("sport_tactical_arena", PlayerWonMatch);
            }
            _ads = false;
            if (_cam != null && _player != null)
            {
                _cam.SetTarget(_player.transform, drivingMode: false, snapBehindTarget: true);
            }
            SyncPerspectiveVisuals();
            ApplyCamera();
            ClearBots();
            ClearArenaUtilities();
            DestroyBomb();
            SetPhase(Phase.MatchOver, 0f);
        }

        private void ClearBots()
        {
            for (int i = 0; i < _bots.Count; i++) if (_bots[i] != null) Destroy(_bots[i].gameObject);
            _bots.Clear();
        }

        private void ClearArenaUtilities()
        {
            for (int i = TacticalSmokeCloud.ActiveClouds.Count - 1; i >= 0; i--)
            {
                if (TacticalSmokeCloud.ActiveClouds[i] != null) Destroy(TacticalSmokeCloud.ActiveClouds[i].gameObject);
            }
            TacticalSmokeCloud.ActiveClouds.Clear();

            for (int i = 0; i < _droppedWeapons.Count; i++)
            {
                if (_droppedWeapons[i].go != null) Destroy(_droppedWeapons[i].go);
            }
            _droppedWeapons.Clear();
        }

        public void RegisterDroppedWeapon(GameObject gun, Vector3 botWorldPos, Quaternion botWorldRot, TacticalWeaponId weaponId = TacticalWeaponId.Pistol9mm)
        {
            if (gun == null) return;
            gun.transform.SetParent(transform, true);
            Vector3 loc = transform.InverseTransformPoint(botWorldPos);
            float floorY = TacticalArenaMap.SampleFloorLocalY(loc);
            loc.y = floorY + 0.055f;
            gun.transform.position = transform.TransformPoint(loc);
            gun.transform.rotation = Quaternion.Euler(0f, botWorldRot.eulerAngles.y + 34f, 88f);
            _droppedWeapons.Add((gun, weaponId, 55f));
        }

        public void ReportTeamContact(TacticalTeam defenderTeam, Vector3 worldPos)
        {
            Vector3 loc = transform.InverseTransformPoint(worldPos);
            if (defenderTeam == TacticalTeam.Red)
            {
                _redContactLocal = loc;
                _redContactTimer = 6.5f;
            }
            else
            {
                _blueContactLocal = loc;
                _blueContactTimer = 6.5f;
            }
        }

        public void ReportRedContact(Vector3 worldPos) => ReportTeamContact(TacticalTeam.Red, worldPos);

        public bool TryGetRecentTeamContactLocal(TacticalTeam defenderTeam, out Vector3 contactLocal)
        {
            if (defenderTeam == TacticalTeam.Red)
            {
                contactLocal = _redContactLocal;
                return _redContactTimer > 0f;
            }
            contactLocal = _blueContactLocal;
            return _blueContactTimer > 0f;
        }

        public bool TryGetRecentRedContactLocal(out Vector3 contactLocal) => TryGetRecentTeamContactLocal(TacticalTeam.Red, out contactLocal);

        public void NotifyEnemyStartedDefusing(TacticalBot defuser)
        {
            if (_defuseAlertCooldown > 0f || defuser == null || defuser.Team != TacticalTeam.Red) return;
            for (int i = 0; i < _bots.Count; i++)
            {
                TacticalBot b = _bots[i];
                if (b == null || !b.Alive || b.Team != TacticalTeam.Blue) continue;
                if (Vector3.Distance(b.transform.position, BombWorldPos) <= 24f)
                {
                    _defuseAlertCooldown = 6f;
                    AddRadioCallout(b.DisplayName,
                        "Bomba çözülüyor, C4'ü koruyun!",
                        "Enemy defusing C4, protect the bomb!");
                    break;
                }
            }
        }

        public TacticalWeaponId BestPrimaryOwned()
        {
            for (int i = _owned.Length - 1; i >= 1; i--) if (_owned[i]) return (TacticalWeaponId)i;
            return TacticalWeaponId.Pistol9mm;
        }

        public bool HasPrimaryWeapon => BestPrimaryOwned() != TacticalWeaponId.Pistol9mm;

        private TacticalWeaponId BestOwned()
        {
            for (int i = _owned.Length - 1; i >= 0; i--) if (_owned[i]) return (TacticalWeaponId)i;
            return TacticalWeaponId.Pistol9mm;
        }

        public void BuyDefuseKit()
        {
            if (!CanBuy || BlueIsAttacking || HasDefuseKit) return;
            if (Money < DefuseKitPrice) { DenyBuy(); return; }
            Money -= DefuseKitPrice;
            HasDefuseKit = true;
            GameFeelAudio.PlayCoinChime();
            HudRevision++;
        }

        // ================================================================ Buy & Utility Grenades

        public void BuyWeapon(int idx)
        {
            if (!CanBuy || idx < 0 || idx >= TacticalWeaponCatalog.All.Length) return;
            if (_owned[idx]) { SelectWeapon((TacticalWeaponId)idx); return; }
            int price = TacticalWeaponCatalog.All[idx].Price;
            if (Money < price) { DenyBuy(); return; }
            Money -= price;
            _owned[idx] = true;
            _mag[idx] = TacticalWeaponCatalog.All[idx].MagSize;
            SelectWeapon((TacticalWeaponId)idx);
            GameFeelAudio.PlayCoinChime();
            HudRevision++;
        }

        public void BuyArmor(bool withHelmet)
        {
            if (!CanBuy) return;
            bool already = withHelmet ? HasHelmet : HasArmor;
            if (already) return;
            int price = withHelmet ? (HasArmor ? HelmetPrice - ArmorPrice : HelmetPrice) : ArmorPrice;
            if (Money < price) { DenyBuy(); return; }
            Money -= price;
            HasArmor = true;
            if (withHelmet) HasHelmet = true;
            GameFeelAudio.PlayCoinChime();
            HudRevision++;
        }

        public void BuyGrenade(TacticalGrenadeType type)
        {
            if (!CanBuy) return;
            int idx = (int)type;
            if (_grenades[idx] >= 2) return;
            int price = TacticalWeaponCatalog.GrenadePrice[idx];
            if (Money < price) { DenyBuy(); return; }
            Money -= price;
            _grenades[idx]++;
            GameFeelAudio.PlayCoinChime();
            HudRevision++;
        }

        /// <summary>1-click CS:GO Auto-Buy: buys best affordable rifle/SMG, Kevlar+Helmet, and utility grenades!</summary>
        public void AutoBuyBestLoadout()
        {
            if (!CanBuy) return;
            if (!HasHelmet && Money >= HelmetPrice) BuyArmor(true);
            else if (!HasArmor && Money >= ArmorPrice) BuyArmor(false);

            int[] priority = { (int)TacticalWeaponId.CarbineM4S, (int)TacticalWeaponId.RifleAk, (int)TacticalWeaponId.SmgMp7, (int)TacticalWeaponId.Shotgun12G };
            for (int i = 0; i < priority.Length; i++)
            {
                int w = priority[i];
                if (_owned[w]) { SelectWeapon((TacticalWeaponId)w); break; }
                if (Money >= TacticalWeaponCatalog.All[w].Price) { BuyWeapon(w); break; }
            }

            if (_grenades[0] == 0 && Money >= TacticalWeaponCatalog.GrenadePrice[0]) BuyGrenade(TacticalGrenadeType.He);
            if (_grenades[1] == 0 && Money >= TacticalWeaponCatalog.GrenadePrice[1]) BuyGrenade(TacticalGrenadeType.Smoke);
            if (_grenades[2] == 0 && Money >= TacticalWeaponCatalog.GrenadePrice[2]) BuyGrenade(TacticalGrenadeType.Flash);
            if (!BlueIsAttacking && !HasDefuseKit && Money >= DefuseKitPrice) BuyDefuseKit();
        }

        private void DenyBuy()
        {
            Banner = L("Yetersiz para!", "Not enough cash!");
            GameFeelAudio.PlayEmptyClick();
            HudRevision++;
        }

        public void SelectWeapon(TacticalWeaponId id)
        {
            if (!_owned[(int)id] || _dead) return;
            if (!IsKnifeEquipped && Weapon == id && _tpsGun != null) return;
            IsKnifeEquipped = false;
            _awpReleaseFireArmed = false;
            Weapon = id;
            _reloadTimer = 0f;
            _weaponActionKind = 0;
            _weaponActionTimer = 0f;
            _pendingActionAudioClick = false;
            _ads = false;
            if (_roster.Count > 0) _roster[0].Weapon = id;
            EquipGuns(id);
            SyncPerspectiveVisuals();
            ApplyCamera();
            GameFeelAudio.PlayReloadClick(complete: true);
            HudRevision++;
        }

        public void EquipPrimarySlot()
        {
            if (_dead) return;
            TacticalWeaponId p = BestPrimaryOwned();
            if (p != TacticalWeaponId.Pistol9mm) SelectWeapon(p);
        }

        public void EquipPistolSlot()
        {
            if (_dead) return;
            SelectWeapon(TacticalWeaponId.Pistol9mm);
        }

        public void EquipKnifeSlot()
        {
            if (_dead || CurrentPhase == Phase.MatchOver) return;
            if (IsKnifeEquipped) return;
            IsKnifeEquipped = true;
            _awpReleaseFireArmed = false;
            _reloadTimer = 0f;
            _weaponActionKind = 0;
            _weaponActionTimer = 0f;
            _pendingActionAudioClick = false;
            _ads = false;
            EquipKnifeVisuals();
            SyncPerspectiveVisuals();
            ApplyCamera();
            GameFeelAudio.PlaySlideWhoosh();
            HudRevision++;
        }

        public void PickupNearbyWeapon()
        {
            if (_dead || CurrentPhase != Phase.Live || _player == null) return;
            Vector3 pPos = _player.transform.position;
            int bestIdx = -1;
            float bestSq = 2.45f * 2.45f;
            for (int i = 0; i < _droppedWeapons.Count; i++)
            {
                var d = _droppedWeapons[i];
                if (d.go == null || d.weaponId == TacticalWeaponId.Pistol9mm || _owned[(int)d.weaponId]) continue;
                float sq = (d.go.transform.position - pPos).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    bestIdx = i;
                }
            }
            if (bestIdx < 0) return;

            var pick = _droppedWeapons[bestIdx];
            if (pick.go != null) Destroy(pick.go);
            _droppedWeapons.RemoveAt(bestIdx);
            int wi = (int)pick.weaponId;
            _owned[wi] = true;
            _mag[wi] = TacticalWeaponCatalog.All[wi].MagSize;
            SelectWeapon(pick.weaponId);
            string wName = LocalizationService.IsEnglish ? TacticalWeaponCatalog.All[wi].NameEn : TacticalWeaponCatalog.All[wi].NameTr;
            Banner = L($"🔫 YERDEN SİLAH ALINDI: {wName}", $"🔫 PICKED UP: {wName}");
            HudRevision++;
        }

        public void CycleWeapon()
        {
            if (_dead) { CycleSpectateTarget(); return; }
            if (IsKnifeEquipped)
            {
                SelectWeapon(BestOwned());
                return;
            }
            for (int k = 1; k <= _owned.Length; k++)
            {
                int i = ((int)Weapon + k) % _owned.Length;
                if (_owned[i] && (TacticalWeaponId)i != Weapon)
                {
                    SelectWeapon((TacticalWeaponId)i);
                    return;
                }
            }
            EquipKnifeSlot();
        }

        public void ThrowGrenade(TacticalGrenadeType type)
        {
            if (_dead || CurrentPhase != Phase.Live || _cam == null) return;
            int idx = (int)type;
            if (_grenades[idx] <= 0)
            {
                GameFeelAudio.PlayEmptyClick();
                return;
            }
            _grenades[idx]--;
            CancelPlayerPlant();
            CancelPlayerDefuse();
            _fpsViewmodel?.TriggerGrenadeThrow(type);
            Ray aim = _cam.GetAimRay();
            Vector3 origin = _player.transform.position + Vector3.up * (_crouching ? 1.15f : 1.55f) + aim.direction * 0.55f;
            Vector3 velocity = aim.direction * 17.5f + Vector3.up * 4.2f;
            TacticalGrenadeProjectile.Throw(this, type, origin, velocity, _player.transform);
            string gName = type switch
            {
                TacticalGrenadeType.He => L("EL BOMBASI ATTIN!", "FRAG OUT!"),
                TacticalGrenadeType.Smoke => L("SİS BOMBASI ATTIN!", "THROWING SMOKE!"),
                _ => L("FLAŞ ATTIN!", "FLASHBANG OUT!")
            };
            AddRadioCallout(L("SEN", "YOU"), gName, gName);
            HudRevision++;
        }

        public void OnGrenadeDetonated(TacticalGrenadeType type, Vector3 worldPos)
        {
            if (type == TacticalGrenadeType.Smoke)
            {
                TacticalSmokeCloud.Spawn(worldPos, transform);
                return;
            }

            if (type == TacticalGrenadeType.Flash)
            {
                GameFeelAudio.PlayRangeBuzzer();
                GameFeelAudio.SpawnBurst(worldPos + Vector3.up * 0.4f, Color.white, 18, 1.9f);
                int blindedEnemies = 0;
                for (int i = 0; i < _bots.Count; i++)
                {
                    TacticalBot b = _bots[i];
                    if (b == null || !b.Alive) continue;
                    float dist = Vector3.Distance(b.EyeWorld, worldPos);
                    if (dist <= 14.5f && HasClearExplosionLine(worldPos + Vector3.up * 0.25f, b.EyeWorld))
                    {
                        Vector3 toFlash = (worldPos - b.EyeWorld).normalized;
                        float lookDot = Vector3.Dot(b.transform.forward, toFlash);
                        // Looking toward flash = full blind; turned away = brief peripheral flash!
                        float angleScale = Mathf.Lerp(0.24f, 1.0f, Mathf.InverseLerp(-0.55f, 0.35f, lookDot));
                        float distScale = Mathf.Lerp(1.0f, 0.42f, dist / 14.5f);
                        float blindDur = 3.9f * angleScale * distScale;
                        if (b.Team == TacticalTeam.Blue) blindDur *= 0.45f;
                        if (blindDur >= 0.35f)
                        {
                            b.ApplyFlashBlind(blindDur);
                            if (b.Team == TacticalTeam.Red)
                            {
                                b.MarkSpotted(3.5f);
                                blindedEnemies++;
                            }
                        }
                    }
                }

                // Directional Flashbang whiteout & ear-ringing for Player based on camera look angle!
                if (_player != null && !_dead && CurrentPhase == Phase.Live)
                {
                    Vector3 pEye = _player.transform.position + Vector3.up * (_crouching ? 1.12f : 1.56f);
                    float pDist = Vector3.Distance(pEye, worldPos);
                    if (pDist <= 15f && HasClearExplosionLine(worldPos + Vector3.up * 0.25f, pEye))
                    {
                        Vector3 lookDir = _cam != null ? _cam.GetAimRay().direction : _player.transform.forward;
                        float lookDot = Vector3.Dot(lookDir, (worldPos - pEye).normalized);
                        float angleScale = Mathf.Lerp(0.20f, 1.0f, Mathf.InverseLerp(-0.65f, 0.45f, lookDot));
                        float distScale = Mathf.Lerp(1.0f, 0.32f, pDist / 15f);
                        float strength = angleScale * distScale;
                        if (strength > 0.14f)
                        {
                            float dur = Mathf.Lerp(0.65f, 2.85f, strength);
                            _playerFlashTimer = Mathf.Max(_playerFlashTimer, dur);
                            _playerFlashMaxDur = Mathf.Max(0.4f, _playerFlashTimer);
                            _playerFlashPeak = Mathf.Clamp01(Mathf.Max(PlayerFlashAlpha, strength * 1.12f));
                            PlayerFlashAlpha = _playerFlashPeak;
                            // High-frequency CS:GO ear ringing chime
                            GameFeelAudio.PlayBombBeep(2.42f, Mathf.Clamp(0.22f * strength, 0.06f, 0.22f));
                        }
                    }
                }

                if (blindedEnemies > 0)
                {
                    _hud?.ShowHitmarker(false);
                    Banner = L($"⚡ {blindedEnemies} DÜŞMAN FLAŞLA KÖR EDİLDİ!", $"⚡ BLINDED {blindedEnemies} ENEMIES!");
                    HudRevision++;
                }
                return;
            }

            // HE Frag Grenade detonation: wall-LOS blast + CS2 Volumetric Smoke Dispersion + heavy camera trauma!
            GameFeelAudio.PlayBombExplosion();
            GameFeelAudio.SpawnBurst(worldPos + Vector3.up * 0.35f, new Color(1f, 0.52f, 0.12f), 22, 1.9f);
            GameFeelAudio.SpawnBurst(worldPos + Vector3.up * 0.85f, new Color(0.98f, 0.88f, 0.36f), 14, 1.4f);
            GameFeelAudio.SpawnBurst(worldPos + Vector3.up * 0.55f, new Color(0.26f, 0.25f, 0.24f), 12, 1.5f);
            int clearedSmokes = TacticalSmokeCloud.DisperseFromExplosion(worldPos, 6.8f);
            if (clearedSmokes > 0)
            {
                Banner = L("💨 HE PATLAMASI SİS BULUTUNU DAĞITTI!", "💨 HE BLAST DISPERSED THE SMOKE!");
                HudRevision++;
            }
            float pHeDist = _player != null ? Vector3.Distance(_player.transform.position, worldPos) : 99f;
            if (pHeDist < 17f)
            {
                _cam?.AddShake(Mathf.Lerp(0.42f, 0.07f, pHeDist / 17f), 0.30f);
                if (pHeDist < 8.5f && HasClearExplosionLine(worldPos + Vector3.up * 0.25f, PlayerChest))
                {
                    GameFeelAudio.PlayBombBeep(1.92f, Mathf.Lerp(0.16f, 0.04f, pHeDist / 8.5f));
                }
            }

            bool anyHit = false;
            for (int i = 0; i < _bots.Count; i++)
            {
                TacticalBot b = _bots[i];
                if (b == null || !b.Alive || b.Team == TacticalTeam.Blue) continue;
                float dist = Vector3.Distance(b.ChestWorld, worldPos);
                if (dist <= 8.8f && HasClearExplosionLine(worldPos + Vector3.up * 0.25f, b.ChestWorld))
                {
                    float dmg = Mathf.Lerp(98f, 24f, dist / 8.8f);
                    b.TakeDamage(dmg, false, worldPos, null, fromPlayer: true, isExplosive: true);
                    anyHit = true;
                }
            }
            if (anyHit) _hud?.ShowHitmarker(true);
        }

        private static bool HasClearExplosionLine(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.05f) return true;
            if (Physics.Raycast(from, d / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.collider == null || hit.collider.GetComponentInParent<TacticalBot>() != null;
            }
            return true;
        }

        // ================================================================ C4 Bomb System

        public void TogglePlayerPlant()
        {
            if (_dead || CurrentPhase != Phase.Live || !BlueIsAttacking || BombPlanted || string.IsNullOrEmpty(PlayerCurrentSite)) return;
            if (_playerPlanting) { CancelPlayerPlant(); return; }
            CancelPlayerDefuse();
            _playerPlanting = true;
            _playerPlantTimer = 0f;
            _ads = false;
            _awpReleaseFireArmed = false;
            SyncPerspectiveVisuals();
            ApplyCamera();
            GameFeelAudio.PlayBombBeep(0.95f, 0.35f);
            HudRevision++;
        }

        public void TogglePlayerDefuse()
        {
            if (_dead || CurrentPhase != Phase.Live || BlueIsAttacking || !BombPlanted) return;
            if (_playerDefusing) { CancelPlayerDefuse(); return; }
            if (!CanPlayerDefuseNow) return;
            CancelPlayerPlant();
            _playerDefusing = true;
            _playerDefuseTimer = 0f;
            _ads = false;
            _awpReleaseFireArmed = false;
            SyncPerspectiveVisuals();
            ApplyCamera();
            GameFeelAudio.PlayReloadClick(complete: false);
            AddRadioCallout(L("SEN", "YOU"), "C4 çözüyorum, beni koruyun!", "Defusing C4, cover me!");
            HudRevision++;
        }

        private void CancelPlayerPlant()
        {
            if (!_playerPlanting) return;
            _playerPlanting = false;
            _playerPlantTimer = 0f;
            HudRevision++;
        }

        private void CancelPlayerDefuse()
        {
            if (!_playerDefusing) return;
            _playerDefusing = false;
            _playerDefuseTimer = 0f;
            HudRevision++;
        }

        public bool IsAnyTeamDefusing(TacticalTeam team, TacticalBot except = null)
        {
            if (team == TacticalTeam.Blue && _playerDefusing) return true;
            for (int i = 0; i < _bots.Count; i++)
                if (_bots[i] != null && _bots[i] != except && _bots[i].Team == team && _bots[i].IsDefusing) return true;
            return false;
        }

        public bool IsAnyRedBotDefusing(TacticalBot except = null) => IsAnyTeamDefusing(TacticalTeam.Red, except);

        public bool IsAnyTeamPlanting(TacticalTeam team, TacticalBot except = null)
        {
            if (team == TacticalTeam.Blue && _playerPlanting) return true;
            for (int i = 0; i < _bots.Count; i++)
                if (_bots[i] != null && _bots[i] != except && _bots[i].Team == team && _bots[i].IsPlanting) return true;
            return false;
        }

        public bool IsAnyBluePlanting(TacticalBot except = null) => IsAnyTeamPlanting(TacticalTeam.Blue, except);

        public void CompletePlant(string siteLabel, Vector3 worldPos, string planterName, bool byPlayer)
        {
            if (BombPlanted || CurrentPhase != Phase.Live) return;
            BombPlanted = true;
            BombSiteLabel = string.IsNullOrEmpty(siteLabel) ? "A" : siteLabel;
            Vector3 loc = transform.InverseTransformPoint(worldPos);
            float floorY = TacticalArenaMap.SampleFloorLocalY(loc);
            BombLocalPos = new Vector3(loc.x, floorY + 0.08f, loc.z);
            BombWorldPos = transform.TransformPoint(BombLocalPos);
            BombTimer = BombFuseTime;
            _bombBeepAccum = 0f;
            _playerPlanting = false;
            _playerPlantTimer = 0f;

            if (byPlayer)
            {
                Money = Mathf.Min(16000, Money + 300);
                GameFeelAudio.PlayCoinChime();
            }

            SpawnBombVisual(BombWorldPos);
            Banner = L($"C4 {BombSiteLabel} BÖLGESİNE KURULDU! ({planterName}) · {BombFuseTime:0} sn", $"C4 PLANTED AT SITE {BombSiteLabel}! ({planterName}) · {BombFuseTime:0}s");
            AddFeed(L($"[C4] {planterName} → {BombSiteLabel} Bölgesi", $"[C4] {planterName} → Site {BombSiteLabel}"));
            GameFeelAudio.PlayBombBeep(1.15f, 0.55f);
            HudRevision++;
        }

        public void CompleteBotDefuse(TacticalBot defuser)
        {
            if (!BombPlanted || CurrentPhase != Phase.Live || defuser == null) return;
            bool blueDefused = defuser.Team == TacticalTeam.Blue;
            DestroyBomb();
            AddFeed(L($"[C4 🔧] {defuser.DisplayName} bombayı çözdü!", $"[C4 🔧] {defuser.DisplayName} defused C4!"));
            EndRound(blueDefused, $"C4 çözüldü ({defuser.DisplayName})", $"Bomb defused ({defuser.DisplayName})");
        }

        private void CompletePlayerDefuse()
        {
            if (!BombPlanted || CurrentPhase != Phase.Live) return;
            bool clutchTime = BombTimer < 2.2f;
            _playerDefusing = false;
            _playerDefuseTimer = 0f;
            Money = Mathf.Min(16000, Money + 300);
            GameFeelAudio.PlayCoinChime();
            DestroyBomb();
            AddFeed(L($"[C4 🔧] {L("SEN", "YOU")} bombayı çözdün!", $"[C4 🔧] {L("SEN", "YOU")} defused C4!"));
            if (clutchTime)
            {
                StreakBanner = L("⚡ SON SANİYE C4 İMHASI! (+₺300)", "⚡ LAST-SECOND NINJA DEFUSE! (+₺300)");
                StreakBannerTimer = 3.6f;
            }
            EndRound(true, "C4 imha edildi (SEN)!", "Bomb defused (YOU)!");
        }

        private void SpawnBombVisual(Vector3 worldPos)
        {
            DestroyBomb();
            _bombObj = new GameObject("TacticalC4_Charge");
            _bombObj.transform.SetParent(transform, true);
            _bombObj.transform.position = worldPos;
            Material bodyMat = TacticalArenaMap.TexMat("MAT_C4Body", new Color(0.28f, 0.31f, 0.24f), "fabric_linen", new Vector2(1.5f, 1.5f), 0.22f);
            Material keypadMat = TacticalArenaMap.Mat(new Color(0.11f, 0.13f, 0.16f), 0.48f, 0.35f);
            Material strapMat = TacticalArenaMap.Mat(new Color(0.86f, 0.68f, 0.16f), 0.3f, 0.1f);
            TacticalArenaMap.Box("PackL", _bombObj.transform, new Vector3(-0.08f, 0f, 0f), new Vector3(0.15f, 0.13f, 0.26f), bodyMat, collider: false);
            TacticalArenaMap.Box("PackR", _bombObj.transform, new Vector3(0.08f, 0f, 0f), new Vector3(0.15f, 0.13f, 0.26f), bodyMat, collider: false);
            TacticalArenaMap.Box("Strap1", _bombObj.transform, new Vector3(0f, 0.005f, -0.07f), new Vector3(0.33f, 0.14f, 0.03f), strapMat, collider: false);
            TacticalArenaMap.Box("Strap2", _bombObj.transform, new Vector3(0f, 0.005f, 0.07f), new Vector3(0.33f, 0.14f, 0.03f), strapMat, collider: false);
            TacticalArenaMap.Box("Keypad", _bombObj.transform, new Vector3(0f, 0.075f, 0.01f), new Vector3(0.16f, 0.035f, 0.15f), keypadMat, collider: false);
            GameObject led = TacticalArenaMap.Box("Led", _bombObj.transform, new Vector3(0.045f, 0.098f, -0.035f), new Vector3(0.055f, 0.028f, 0.055f), _bombLedOnMat, collider: false);
            _bombLedRenderer = led.GetComponent<MeshRenderer>();
        }

        private void DestroyBomb()
        {
            BombPlanted = false;
            BombTimer = 0f;
            BombSiteLabel = null;
            AnyEnemyDefusing = false;
            EnemyDefuseProgress01 = 0f;
            if (_bombObj != null) Destroy(_bombObj);
            _bombObj = null;
            _bombLedRenderer = null;
        }

        private void UpdateBomb(float dt)
        {
            if (!BombPlanted) return;
            BombTimer -= dt;

            float interval = Mathf.Lerp(0.14f, 0.95f, Mathf.Clamp01(BombTimer / BombFuseTime));
            _bombBeepAccum += dt;
            if (_bombBeepAccum >= interval)
            {
                _bombBeepAccum = 0f;
                float pitch = Mathf.Lerp(1.38f, 0.98f, Mathf.Clamp01(BombTimer / BombFuseTime));
                GameFeelAudio.PlayBombBeep(pitch, 0.42f);
                if (_bombLedRenderer != null) _bombLedRenderer.sharedMaterial = _bombLedOnMat;
            }
            else if (_bombBeepAccum > 0.08f && _bombLedRenderer != null)
            {
                _bombLedRenderer.sharedMaterial = _bombLedOffMat;
            }

            AnyBotDefusing = false;
            BotDefuserIsBlue = false;
            BotDefuseProgress01 = 0f;
            AnyEnemyDefusing = false;
            EnemyDefuseProgress01 = 0f;
            for (int i = 0; i < _bots.Count; i++)
            {
                TacticalBot b = _bots[i];
                if (b != null && b.IsDefusing)
                {
                    AnyBotDefusing = true;
                    BotDefuserIsBlue = b.Team == TacticalTeam.Blue;
                    BotDefuseProgress01 = b.ObjectiveProgress01;
                    if (b.Team == TacticalTeam.Red)
                    {
                        AnyEnemyDefusing = true;
                        EnemyDefuseProgress01 = b.ObjectiveProgress01;
                    }
                    break;
                }
            }

            if (BombTimer <= 0f)
            {
                Vector3 expPos = BombWorldPos;
                DestroyBomb();
                GameFeelAudio.PlayBombExplosion();
                GameFeelAudio.SpawnBurst(expPos + Vector3.up * 0.6f, new Color(1.0f, 0.52f, 0.12f), 28, 2.6f);
                GameFeelAudio.SpawnBurst(expPos + Vector3.up * 1.5f, new Color(0.98f, 0.86f, 0.35f), 18, 2.1f);
                GameFeelAudio.SpawnBurst(expPos + Vector3.up * 1.0f, new Color(0.22f, 0.21f, 0.20f), 16, 2.4f);

                // Lethal distance-based C4 blast damage + knockdown on nearby bots & player!
                const float c4BlastRadius = 22f;
                for (int i = 0; i < _bots.Count; i++)
                {
                    TacticalBot b = _bots[i];
                    if (b == null || !b.Alive) continue;
                    float bDist = Vector3.Distance(b.ChestWorld, expPos);
                    if (bDist <= c4BlastRadius)
                    {
                        float losScale = HasClearExplosionLine(expPos + Vector3.up * 0.5f, b.ChestWorld) ? 1.0f : 0.62f;
                        float bDmg = Mathf.Lerp(250f, 32f, bDist / c4BlastRadius) * losScale;
                        b.TakeDamage(bDmg, false, expPos, null, fromPlayer: false, isExplosive: true);
                    }
                }

                float pDist = _player != null ? Vector3.Distance(_player.transform.position, expPos) : 99f;
                _cam?.AddShake(Mathf.Lerp(0.68f, 0.20f, Mathf.Clamp01(pDist / 30f)), 0.50f);
                if (PlayerAlive && pDist <= 19f)
                {
                    float losScale = HasClearExplosionLine(expPos + Vector3.up * 0.5f, PlayerChest) ? 1.0f : 0.58f;
                    float pDmg = Mathf.Lerp(185f, 22f, pDist / 19f) * losScale;
                    Vector3 blastPush = (_player.transform.position - expPos);
                    blastPush.y = 0f;
                    if (blastPush.sqrMagnitude > 0.01f)
                    {
                        _moveVel += blastPush.normalized * Mathf.Lerp(11f, 3.5f, pDist / 19f);
                    }
                    DamagePlayer(pDmg, false, null, isC4Blast: true);
                    if (!_dead && pDist < 14f)
                    {
                        _player?.Humanoid?.PlayHitReact();
                    }
                }

                if (CurrentPhase == Phase.Live)
                {
                    EndRound(BlueIsAttacking, "C4 patladı!", "C4 detonated!");
                }
            }
        }

        // ================================================================ Spectator Controls

        public void CycleSpectateTarget()
        {
            if (!_dead || CurrentPhase != Phase.Live) return;
            int startIdx = _spectateBot != null ? _bots.IndexOf(_spectateBot) : -1;
            for (int step = 1; step <= _bots.Count; step++)
            {
                int idx = (startIdx + step) % _bots.Count;
                TacticalBot b = _bots[idx];
                if (b != null && b.Alive && b.Team == TacticalTeam.Blue)
                {
                    AttachSpectateCamera(b);
                    return;
                }
            }
        }

        public void ToggleFastForwardSpectate()
        {
            if (!IsSpectating) return;
            FastForwardSpectate = !FastForwardSpectate;
            Time.timeScale = FastForwardSpectate ? 2.2f : 1.0f;
            GameFeelAudio.PlayUiClick();
            HudRevision++;
        }

        private void AttachSpectateCamera(TacticalBot ally)
        {
            _spectateBot = ally;
            RestorePlayerBodyRenderers();
            _fpsViewmodel?.SetVisible(false);
            if (_cam != null && ally != null)
            {
                _cam.SetTarget(ally.transform, drivingMode: false, snapBehindTarget: true);
                _cam.SetAimCameraOverride(true, new Vector3(0.45f, 1.65f, 0f), 3.2f, 64f, 0.7f,
                    minPitch: -35f, maxPitch: 35f, yawCenterDeg: 0f, yawMaxHalfArcDeg: 180f);
            }
            HudRevision++;
        }

        // ================================================================ Update Loop

        private void Update()
        {
            if (_player == null) return;
            if (MainMenuController.IsMenuActive) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            HandleKeys();
            UpdateTracers(dt);
            UpdateDroppedWeapons(dt);
            if (_redContactTimer > 0f) _redContactTimer -= dt;
            if (_blueContactTimer > 0f) _blueContactTimer -= dt;
            if (_defuseAlertCooldown > 0f) _defuseAlertCooldown -= dt;
            if (_autoQuickScopeDelay > 0f) _autoQuickScopeDelay = Mathf.Max(0f, _autoQuickScopeDelay - dt);
            if (_autoBurstCooldown > 0f) _autoBurstCooldown = Mathf.Max(0f, _autoBurstCooldown - dt);
            if (_tpsFlashTimer > 0f) { _tpsFlashTimer -= dt; if (_tpsFlashTimer <= 0f && _tpsFlash != null) _tpsFlash.SetActive(false); }
            if (_fireCooldown > 0f) _fireCooldown -= dt;
            if (_weaponActionTimer > 0f)
            {
                _weaponActionTimer -= dt;
                float actU = _weaponActionDuration > 0.01f ? (1f - (_weaponActionTimer / _weaponActionDuration)) : 1f;
                if (_pendingActionAudioClick && actU >= 0.42f)
                {
                    _pendingActionAudioClick = false;
                    GameFeelAudio.PlayReloadClick(complete: false);
                }
                if (_weaponActionTimer <= 0f)
                {
                    _weaponActionTimer = 0f;
                    _weaponActionKind = 0;
                }
            }
            if (_playerFlashTimer > 0f)
            {
                _playerFlashTimer = Mathf.Max(0f, _playerFlashTimer - dt);
                float u = _playerFlashMaxDur > 0.01f ? (_playerFlashTimer / _playerFlashMaxDur) : 0f;
                // Hold full whiteout briefly (u > 0.68), then smooth fade-out
                PlayerFlashAlpha = _playerFlashPeak * (u > 0.68f ? 1f : Mathf.SmoothStep(0f, 1f, u / 0.68f));
            }
            else
            {
                PlayerFlashAlpha = 0f;
            }
            if (StreakBannerTimer > 0f) StreakBannerTimer -= dt;
            if (RadioBannerTimer > 0f) RadioBannerTimer -= dt;
            _timeSinceLastShot += dt;
            if (_timeSinceLastShot > 0.36f) _sprayShotCount = 0;
            _recoil01 = Mathf.MoveTowards(_recoil01, 0f, dt * 6.5f);
            float bloomDecay = _crouching ? 6.8f : (_moveSpeedNow < 0.4f ? 5.8f : 4.2f);
            _bloom = Mathf.MoveTowards(_bloom, 0f, dt * bloomDecay);

            // Smooth CS:GO camera recoil recovery after burst stops + subtle AWP scope breath sway
            if (_cam != null && !_dead && CurrentPhase == Phase.Live)
            {
                if (_timeSinceLastShot > 0.10f && (Mathf.Abs(_pendingRecoilPitch) > 0.01f || Mathf.Abs(_pendingRecoilYaw) > 0.01f))
                {
                    float recFactor = 1f - Mathf.Exp(-7.5f * dt);
                    float dp = _pendingRecoilPitch * recFactor;
                    float dy = _pendingRecoilYaw * recFactor;
                    _pendingRecoilPitch -= dp;
                    _pendingRecoilYaw -= dy;
                    _cam.AddAimDelta(-dy, dp);
                }

                if (IsSniperScoped)
                {
                    float swayAmp = _crouching ? 0.05f : (_moveSpeedNow > 0.4f ? 0.35f : 0.14f);
                    _cam.SetAimSway(Mathf.Sin(Time.time * 1.9f) * swayAmp, Mathf.Cos(Time.time * 1.4f) * swayAmp * 1.2f);
                }
                else
                {
                    _cam.SetAimSway(0f, 0f);
                }
                UpdateCrosshairEnemyCheck();
            }
            else
            {
                CrosshairOnEnemy = false;
            }

            if (_reloadTimer > 0f)
            {
                _reloadTimer -= dt;
                if (_reloadTimer <= 0f)
                {
                    _mag[(int)Weapon] = MaxAmmo;
                    GameFeelAudio.PlayReloadClick(complete: true);
                }
            }

            switch (CurrentPhase)
            {
                case Phase.Buy:
                    PhaseTimer -= dt;
                    _moveVel = Vector3.zero;
                    _moveSpeedNow = 0f;
                    UpdatePose(0f, Vector3.zero, false, dt);
                    if (PhaseTimer <= 0f) BeginLivePhase();
                    break;

                case Phase.Live:
                    RoundElapsedLive += dt;
                    if (!BombPlanted) PhaseTimer -= dt;

                    if (!_dead)
                    {
                        UpdateMovement(dt);
                        Vector3 loc = PlayerLocalPos;
                        PlayerCurrentSite = TacticalArenaMap.GetBombsiteAtLocal(loc);
                        PlayerZoneCallout = TacticalArenaMap.GetZoneCallout(loc, LocalizationService.IsEnglish);
                        UpdateNearbyDroppedWeaponPrompt();

                        if (_playerPlanting)
                        {
                            if (!BlueIsAttacking || string.IsNullOrEmpty(PlayerCurrentSite) || _moveSpeedNow > 1.3f || BombPlanted)
                            {
                                CancelPlayerPlant();
                            }
                            else
                            {
                                _playerPlantTimer += dt;
                                if (_playerPlantTimer >= PlantDuration)
                                {
                                    CompletePlant(PlayerCurrentSite, _player.transform.position, L("SEN", "YOU"), byPlayer: true);
                                }
                            }
                        }
                        else if (_playerDefusing)
                        {
                            if (BlueIsAttacking || !BombPlanted || _moveSpeedNow > 1.35f
                                || (_player.transform.position - BombWorldPos).sqrMagnitude > 2.85f * 2.85f)
                            {
                                CancelPlayerDefuse();
                            }
                            else
                            {
                                _playerDefuseTimer += dt;
                                if (_playerDefuseTimer >= PlayerDefuseDuration)
                                {
                                    CompletePlayerDefuse();
                                }
                            }
                        }
                        else
                        {
                            bool buyOpen = _hud != null && _hud.BuyMenuOpen;
                            InputHub input = InputHub.Instance;
                            bool heldFire = _touchFireHeld || (input != null && input.AttackHeld);
                            if (!buyOpen && heldFire)
                            {
                                if (!_awpReleaseFireArmed) TryFire();
                            }
                            else if (!buyOpen && AutoFireEnabled && CrosshairOnEnemy)
                            {
                                TrySmartAutoFire();
                            }
                        }
                    }
                    else
                    {
                        PlayerCurrentSite = null;
                        HasNearbyDroppedWeapon = false;
                        if (_spectateBot == null || !_spectateBot.Alive) CycleSpectateTarget();
                    }

                    UpdateBomb(dt);

                    int blueAlive = BlueAliveCount;
                    int redAlive = RedAliveCount;
                    if (!_clutchArmed && !_dead && blueAlive == 1 && redAlive >= 2)
                    {
                        _clutchArmed = true;
                        _clutchEnemyCount = redAlive;
                    }
                    if (redAlive == 0 && (BlueIsAttacking || !BombPlanted))
                    {
                        EndRound(true, "Tüm Kırmızı ekip etkisiz!", "All Red enemies eliminated!");
                    }
                    else if (blueAlive == 0 && (!BlueIsAttacking || !BombPlanted))
                    {
                        EndRound(false, "Mavi ekip etkisiz kaldı", "Blue team eliminated");
                    }
                    else if (!BombPlanted && PhaseTimer <= 0f)
                    {
                        bool blueWinsTime = !BlueIsAttacking;
                        EndRound(blueWinsTime,
                            blueWinsTime ? "Süre doldu · Bölge başarıyla korundu!" : "Süre doldu · C4 kurulamadı",
                            blueWinsTime ? "Time expired · Sites defended!" : "Time expired · C4 not planted");
                    }
                    break;

                case Phase.RoundEnd:
                    PhaseTimer -= dt;
                    _moveVel = Vector3.zero;
                    _moveSpeedNow = 0f;
                    UpdatePose(0f, Vector3.zero, false, dt);
                    if (PhaseTimer <= 0f)
                    {
                        if (BlueRounds >= RoundsToWin || RedRounds >= RoundsToWin || RoundNumber >= MaxRounds) FinishMatch();
                        else StartRound();
                    }
                    break;

                case Phase.MatchOver:
                    _moveVel = Vector3.zero;
                    _moveSpeedNow = 0f;
                    UpdatePose(0f, Vector3.zero, false, dt);
                    break;
            }

            MarkHudDirtyIfChanged();
        }

        private void UpdateNearbyDroppedWeaponPrompt()
        {
            HasNearbyDroppedWeapon = false;
            if (_player == null || _droppedWeapons.Count == 0) return;
            Vector3 pPos = _player.transform.position;
            float bestSq = 2.45f * 2.45f;
            for (int i = 0; i < _droppedWeapons.Count; i++)
            {
                var d = _droppedWeapons[i];
                if (d.go == null || d.weaponId == TacticalWeaponId.Pistol9mm || _owned[(int)d.weaponId]) continue;
                float sq = (d.go.transform.position - pPos).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    HasNearbyDroppedWeapon = true;
                    NearbyDroppedWeaponId = d.weaponId;
                }
            }
        }

        private void TrySmartAutoFire()
        {
            if (_autoBurstCooldown > 0f) return;
            if (IsKnifeEquipped)
            {
                if (_crosshairEnemyDist <= 2.25f) TryFire();
                return;
            }
            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)Weapon];
            if (Weapon == TacticalWeaponId.SniperAwp)
            {
                if (!_ads)
                {
                    if (_weaponActionTimer <= 0f && _reloadTimer <= 0f && _fireCooldown <= 0f && _mag[(int)Weapon] > 0)
                    {
                        _ads = true;
                        _autoQuickScopeDelay = 0.15f;
                        SyncPerspectiveVisuals();
                        ApplyCamera();
                        HudRevision++;
                    }
                    return;
                }
                if (_autoQuickScopeDelay > 0f) return;
                TryFire();
                return;
            }
            if (def.IsFullAuto && _crosshairEnemyDist > 21f && _sprayShotCount >= 4)
            {
                _autoBurstCooldown = 0.18f;
                return;
            }
            TryFire();
        }

        private void UpdateDroppedWeapons(float dt)
        {
            for (int i = _droppedWeapons.Count - 1; i >= 0; i--)
            {
                var d = _droppedWeapons[i];
                d.life -= dt;
                if (d.life <= 0f || d.go == null)
                {
                    if (d.go != null) Destroy(d.go);
                    _droppedWeapons.RemoveAt(i);
                }
                else
                {
                    _droppedWeapons[i] = d;
                }
            }
        }

        private void MarkHudDirtyIfChanged()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + (int)CurrentPhase;
                h = h * 31 + Mathf.CeilToInt(Mathf.Max(0f, PhaseTimer));
                h = h * 31 + (BombPlanted ? 1 : 0);
                h = h * 31 + (BombPlanted ? Mathf.CeilToInt(Mathf.Max(0f, BombTimer) * 4f) : 0);
                h = h * 31 + Mathf.CeilToInt(Mathf.Max(0f, Health));
                h = h * 31 + Money;
                h = h * 31 + (int)Weapon;
                h = h * 31 + (IsKnifeEquipped ? 1 : 0);
                h = h * 31 + (HasDefuseKit ? 1 : 0);
                h = h * 31 + SensPreset;
                h = h * 31 + _roundKills;
                h = h * 31 + Ammo;
                h = h * 31 + (IsReloading ? 1 : 0);
                h = h * 31 + (IsAds ? 1 : 0);
                h = h * 31 + (_crouching ? 1 : 0);
                h = h * 31 + (IsFirstPerson ? 1 : 0);
                h = h * 31 + (AutoFireEnabled ? 1 : 0);
                h = h * 31 + (_dead ? 1 : 0);
                h = h * 31 + BlueRounds;
                h = h * 31 + RedRounds;
                h = h * 31 + BlueAliveCount;
                h = h * 31 + RedAliveCount;
                h = h * 31 + _grenades[0] + (_grenades[1] << 2) + (_grenades[2] << 4);
                h = h * 31 + (_playerPlanting ? Mathf.RoundToInt(PlayerPlantProgress01 * 24f) : -1);
                h = h * 31 + (_playerDefusing ? Mathf.RoundToInt(PlayerDefuseProgress01 * 24f) : -1);
                h = h * 31 + (CanPlayerDefuseNow ? 1 : 0);
                h = h * 31 + (AnyBotDefusing ? Mathf.RoundToInt(BotDefuseProgress01 * 24f) : -1);
                h = h * 31 + (HasNearbyDroppedWeapon ? ((int)NearbyDroppedWeaponId + 1) : 0);
                h = h * 31 + (PlayerCurrentSite != null ? PlayerCurrentSite.GetHashCode() : 0);
                h = h * 31 + (PlayerZoneCallout != null ? PlayerZoneCallout.GetHashCode() : 0);
                h = h * 31 + (Banner != null ? Banner.GetHashCode() : 0);
                if (IsSpectating && _spectateBot != null)
                {
                    h = h * 31 + _spectateBot.RosterIndex;
                    h = h * 31 + Mathf.CeilToInt(_spectateBot.Health);
                }

                if (h != _lastHudStateHash)
                {
                    _lastHudStateHash = h;
                    HudRevision++;
                }
            }
        }

        private void HandleKeys()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.bKey.wasPressedThisFrame && CanBuy) _hud?.SetBuyMenu(!_hud.BuyMenuOpen);
                if (CanBuy && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) SkipBuyPhase();
                else if (CurrentPhase == Phase.Live && kb.spaceKey.wasPressedThisFrame) TriggerJump();

                if (kb.vKey.wasPressedThisFrame) ToggleCameraPerspective();
                if (kb.cKey.wasPressedThisFrame || kb.leftCtrlKey.wasPressedThisFrame) ToggleCrouch();
                if (kb.rKey.wasPressedThisFrame) StartReload();
                if (kb.qKey.wasPressedThisFrame) CycleWeapon();
                if (kb.gKey.wasPressedThisFrame) ThrowGrenade(TacticalGrenadeType.He);
                if (kb.hKey.wasPressedThisFrame) ThrowGrenade(TacticalGrenadeType.Smoke);
                if (kb.tKey.wasPressedThisFrame) ThrowGrenade(TacticalGrenadeType.Flash);
                if (kb.eKey.wasPressedThisFrame && CurrentPhase == Phase.Live && !_dead)
                {
                    if (CanPlayerDefuseNow || _playerDefusing) TogglePlayerDefuse();
                    else if (HasNearbyDroppedWeapon) PickupNearbyWeapon();
                }
                if (kb.fKey.wasPressedThisFrame && CurrentPhase == Phase.Live && !_dead)
                {
                    if (CanPlayerDefuseNow || _playerDefusing) TogglePlayerDefuse();
                    else if (BlueIsAttacking && !BombPlanted && !string.IsNullOrEmpty(PlayerCurrentSite)) TogglePlayerPlant();
                    else TriggerWeaponInspect();
                }
                if (_hud != null) _hud.SetScoreboardHeld(kb.tabKey.isPressed);

                if (kb.digit3Key.wasPressedThisFrame && !(CanBuy && _hud != null && _hud.BuyMenuOpen))
                {
                    EquipKnifeSlot();
                }

                Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
                for (int i = 0; i < digits.Length; i++)
                {
                    if (!kb[digits[i]].wasPressedThisFrame) continue;
                    if (CanBuy && _hud != null && _hud.BuyMenuOpen) BuyWeapon(i);
                    else if (i == 0) EquipPistolSlot();
                    else if (i == 1 && HasPrimaryWeapon) EquipPrimarySlot();
                    else if (i != 2) SelectWeapon((TacticalWeaponId)i);
                }
            }
            if (mouse != null && mouse.rightButton.wasPressedThisFrame) TriggerSecondaryAction();
        }

        private void UpdateMovement(float dt)
        {
            InputHub input = InputHub.Instance;
            Vector2 mv = input != null ? input.MoveInput : Vector2.zero;
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            _lastStrafeInput = mv.x;
            bool hasInput = mv.sqrMagnitude > 0.01f;
            bool autoMobileSprint = mv.y > 0.84f && _timeSinceLastShot > 0.35f && !_ads && !_crouching && !_playerPlanting;
            bool sprintHeld = ((input != null && input.SprintHeld) || autoMobileSprint) && !_ads && !_crouching && !_playerPlanting;
            bool isSprinting = sprintHeld && hasInput && mv.y > -0.15f;

            float wMult = IsKnifeEquipped ? 1.16f : TacticalWeaponCatalog.All[(int)Weapon].MoveSpeedMult;
            float maxSpeed = (_crouching ? 2.4f : (IsAds ? 2.9f : (isSprinting ? 6.8f : 4.9f))) * wMult;

            Vector3 fwd = _cam != null ? _cam.FlatForward : _player.transform.forward;
            Vector3 right = _cam != null ? _cam.FlatRight : _player.transform.right;
            Vector3 desiredDir = fwd * mv.y + right * mv.x;
            Vector3 desiredVel = desiredDir * maxSpeed;

            float accel = hasInput ? 25f : 32f;
            _moveVel = Vector3.MoveTowards(_moveVel, desiredVel, accel * dt);

            Vector3 pos = _player.transform.position;
            Vector3 delta = _moveVel * dt;
            if (delta.sqrMagnitude > 1e-6f) pos = MoveWithCollision(pos, delta);

            // Vertical jump arc & smooth Site A ramp climbing!
            if (_jumpOffsetY > 0f || _jumpVelY > 0f)
            {
                _jumpVelY -= 17.5f * dt;
                _jumpOffsetY += _jumpVelY * dt;
                if (_jumpOffsetY <= 0f)
                {
                    float impact = Mathf.Clamp01(Mathf.Abs(_jumpVelY) / 9f);
                    _jumpOffsetY = 0f;
                    _jumpVelY = 0f;
                    _fpsViewmodel?.TriggerLandingDip(impact);
                }
            }

            Vector3 local = transform.InverseTransformPoint(pos);
            local.x = Mathf.Clamp(local.x, -(TacticalArenaMap.HalfWidth - 1.2f), TacticalArenaMap.HalfWidth - 1.2f);
            local.z = Mathf.Clamp(local.z, -(TacticalArenaMap.HalfDepth - 1.2f), TacticalArenaMap.HalfDepth - 1.2f);
            float floorY = TacticalArenaMap.SampleFloorLocalY(local);
            local.y = floorY + _jumpOffsetY + 0.02f;
            pos = W(local);

            Vector3 actualStep = pos - _player.transform.position;
            actualStep.y = 0f;
            float actualSpeed = dt > 0.0001f ? actualStep.magnitude / dt : 0f;
            _moveSpeedNow = actualSpeed;
            _player.transform.position = pos;

            // Smooth crouch camera height blend
            float prevCrouch = _crouchEyeBlend;
            _crouchEyeBlend = Mathf.MoveTowards(_crouchEyeBlend, _crouching ? 1f : 0f, dt * 7f);
            if (Mathf.Abs(_crouchEyeBlend - prevCrouch) > 0.005f || (isSprinting != _wasSprintingVisual && !_ads))
            {
                _wasSprintingVisual = isSprinting;
                ApplyCamera();
            }

            // Crisp tactical boot footsteps (silent when crouching!)
            if (!_crouching && _jumpOffsetY <= 0.02f && actualSpeed > 1.2f)
            {
                _footstepAccum += actualSpeed * dt;
                float stepDist = isSprinting ? 2.45f : 2.15f;
                if (_footstepAccum >= stepDist)
                {
                    _footstepAccum = 0f;
                    GameFeelAudio.PlayBulletImpactPaper(false);
                }
            }

            Vector3 travelDir = actualStep.sqrMagnitude > 1e-6f ? actualStep.normalized : desiredDir;
            UpdatePose(_moveSpeedNow, travelDir, isSprinting && actualSpeed > 4.6f, dt);
        }

        private static Vector3 MoveWithCollision(Vector3 pos, Vector3 delta)
        {
            const float r = 0.32f;
            for (int iter = 0; iter < 2 && delta.sqrMagnitude > 1e-6f; iter++)
            {
                Vector3 p0 = pos + Vector3.up * (r + 0.15f);
                Vector3 p1 = pos + Vector3.up * 1.6f;
                float dist = delta.magnitude;
                Vector3 dir = delta / dist;
                if (Physics.CapsuleCast(p0, p1, r, dir, out RaycastHit hit, dist + 0.04f, ~0, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<TacticalBot>() == null)
                {
                    float allowed = Mathf.Max(0f, hit.distance - 0.04f);
                    pos += dir * allowed;
                    Vector3 rest = delta - dir * allowed;
                    Vector3 n = hit.normal;
                    n.y = 0f;
                    if (n.sqrMagnitude < 1e-4f) break;
                    n.Normalize();
                    delta = rest - Vector3.Dot(rest, n) * n;
                }
                else
                {
                    pos += delta;
                    break;
                }
            }
            return pos;
        }

        private void UpdatePose(float speed, Vector3 travelDir, bool isSprinting, float dt)
        {
            if (_player == null) return;
            ProceduralHumanoid hum = _player.Humanoid;
            if (_cam != null && !_dead)
            {
                Quaternion bodyRot = Quaternion.Euler(0f, _cam.Yaw, 0f);
                _player.transform.rotation = Quaternion.Slerp(_player.transform.rotation, bodyRot, 1f - Mathf.Exp(-18f * dt));
            }

            _player.SetExternalLocomotionVisual(_dead ? 0f : speed, grounded: _jumpOffsetY <= 0.04f, sprinting: !_dead && isSprinting);

            float reload01 = _reloadTimer > 0f && _reloadDuration > 0.01f ? 1f - _reloadTimer / _reloadDuration : 0f;

            // Update 1st-Person CS:GO Weapon Viewmodel!
            if (_fpsViewmodel != null)
            {
                Vector2 lookDelta = InputHub.Instance != null ? InputHub.Instance.LookDelta : Vector2.zero;
                _fpsViewmodel.UpdateViewmodel(dt, speed, isSprinting, _ads && !IsSniperScoped, reload01, lookDelta,
                    strafeInput: _lastStrafeInput, isCrouching: _crouching, jumpVelY: _jumpVelY);
            }

            if (hum == null || _dead) return;

            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)Weapon];
            float action01 = (_weaponActionTimer > 0f && _weaponActionDuration > 0.01f)
                ? Mathf.Clamp01(1f - (_weaponActionTimer / _weaponActionDuration))
                : 0f;
            int reloadStyle = TacticalWeaponCatalog.GetReloadStyle(Weapon);
            hum.SetCrouch(_crouching);
            hum.SetLocomotion(speed, _jumpOffsetY <= 0.04f, _jumpVelY, travelDir);
            hum.SetWeaponAimPose(CurrentPhase != Phase.MatchOver, def.IsLongGun, _cam != null ? _cam.Pitch : 0f, _recoil01, reload01,
                _weaponActionTimer > 0f ? _weaponActionKind : 0, action01, reloadStyle);

            float targetRunBlend = (isSprinting && !_ads && _reloadTimer <= 0f && _fireCooldown <= 0f && CurrentPhase == Phase.Live) ? 1f : 0f;
            _weaponRunBlend = Mathf.MoveTowards(_weaponRunBlend, targetRunBlend, dt * (targetRunBlend < _weaponRunBlend ? 16f : 7f));
            hum.WeaponRunBlend = _weaponRunBlend;

            bool retargeterActive = _playerRetargeter != null && _playerRetargeter.isActiveAndEnabled;
            bool gunStranded = _tpsGun != null && (_tpsGun.transform.position - _player.transform.position).sqrMagnitude > 6f;
            if (_tpsGun != null && !IsFirstPerson && !IsSniperScoped && (!retargeterActive || gunStranded))
            {
                WeaponSpec baseSpec = LiveShootingRange.Weapons[(int)def.VisualBase];
                Vector3 gp = hum.WeaponGripWorldPos;
                Quaternion gr = hum.WeaponGripWorldRot;
                if (gp.sqrMagnitude < 0.01f || (gp - _player.transform.position).sqrMagnitude > 6f)
                {
                    gp = _player.transform.position + Vector3.up * 1.38f + _player.transform.forward * 0.35f;
                    gr = _player.transform.rotation;
                }
                _tpsGun.transform.position = gp + gr * baseSpec.GripLocalOffset;
                _tpsGun.transform.rotation = gr * Quaternion.Euler(baseSpec.GripLocalEuler);
            }
        }

        private void ApplyCamera()
        {
            if (_cam == null || _dead) return;
            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)Weapon];
            bool ads = IsAds && CurrentPhase == Phase.Live;
            bool sniperScope = ads && !IsKnifeEquipped && def.UsesScope;
            float eyeY = Mathf.Lerp(1.60f, 1.12f, _crouchEyeBlend);
            float userSens = TouchSensitivityMultiplier;

            if (IsFirstPerson || sniperScope)
            {
                float fov = sniperScope ? def.AdsFov : (ads ? def.AdsFov : (_wasSprintingVisual ? 73f : 68f));
                float baseSens = (ads ? def.AdsSensScale : 0.88f) * userSens;
                // Gentle sticky aim slowdown when crosshair rests on an enemy so touch aiming feels locked-in!
                float sens = CrosshairOnEnemy ? baseSens * 0.58f : baseSens;
                _cam.SetAimCameraOverride(true, new Vector3(0f, eyeY, 0f), 0.02f, fov, sens,
                    minPitch: -68f, maxPitch: 68f, yawCenterDeg: 0f, yawMaxHalfArcDeg: 180f);
            }
            else
            {
                float fov = ads ? def.AdsFov + 5f : (_wasSprintingVisual ? 65f : 60f);
                float dist = ads ? 1.15f : 2.35f;
                Vector3 shoulder = new Vector3(ads ? 0.42f : 0.56f, eyeY - 0.04f, 0f);
                float baseSens = (ads ? Mathf.Max(0.26f, def.AdsSensScale + 0.08f) : 0.85f) * userSens;
                float sens = CrosshairOnEnemy ? baseSens * 0.58f : baseSens;
                _cam.SetAimCameraOverride(true, shoulder, dist, fov, sens,
                    minPitch: -45f, maxPitch: 45f, yawCenterDeg: 0f, yawMaxHalfArcDeg: 180f);
            }
        }

        // ================================================================ Weapons & Shooting

        private void EquipGuns(TacticalWeaponId id)
        {
            DestroyGuns();
            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)id];
            WeaponSpec baseSpec = LiveShootingRange.Weapons[(int)def.VisualBase];

            // 1. 3rd-Person Mixamo-anchored gun
            _tpsGun = TacticalWeaponCatalog.InstantiateConfiguredWeapon(id, transform, def.Scale);
            TacticalWeaponCatalog.ApplyEquippedPlayerSkin(_tpsGun);
            _tpsMuzzle = _tpsGun != null ? OurWorldModelLibrary.FindPart(_tpsGun.transform, "Part_Muzzle") : null;
            if (_player != null && _player.Humanoid != null && _tpsGun != null)
            {
                _player.Humanoid.ActiveWeaponTransform = _tpsGun.transform;
                _player.Humanoid.ActiveWeaponGripOffset = baseSpec.GripLocalOffset;
                _player.Humanoid.ActiveWeaponGripEuler = baseSpec.GripLocalEuler;
                _player.Humanoid.WeaponForegripForward = def.ForegripFwd;
            }
            _tpsFlash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(_tpsFlash.GetComponent<Collider>());
            _tpsFlash.name = "TpsMuzzleFlash";
            _tpsFlash.transform.SetParent(transform, false);
            _tpsFlash.transform.localScale = Vector3.one * 0.12f;
            _tpsFlash.GetComponent<MeshRenderer>().sharedMaterial = _tracerMat;
            _tpsFlash.SetActive(false);

            // 2. 1st-Person FPS Viewmodel attached to main camera (with nearClipPlane guard!)
            Camera fpsCam = Camera.main ?? (_cam != null ? _cam.GetComponentInChildren<Camera>(true) : null);
            if (fpsCam != null && fpsCam.nearClipPlane > 0.05f)
            {
                if (!_hasSavedNearClip) { _savedNearClip = fpsCam.nearClipPlane; _hasSavedNearClip = true; }
                fpsCam.nearClipPlane = 0.03f;
            }
            if (_fpsViewmodel != null && fpsCam != null)
            {
                _fpsViewmodel.Equip(id, fpsCam.transform, _tracerMat);
                _fpsViewmodel.UpdateViewmodel(0.016f, 0f, false, false, 0f, Vector2.zero);
            }
            SyncPerspectiveVisuals();
        }

        private void EquipKnifeVisuals()
        {
            DestroyGuns();
            WeaponSpec baseSpec = LiveShootingRange.Weapons[(int)ShootingWeaponId.Pistol9mm];
            _tpsGun = TacticalWeaponCatalog.BuildTacticalKnifeModel(transform, 1.15f);
            if (_player != null && _player.Humanoid != null && _tpsGun != null)
            {
                _player.Humanoid.ActiveWeaponTransform = _tpsGun.transform;
                _player.Humanoid.ActiveWeaponGripOffset = baseSpec.GripLocalOffset;
                _player.Humanoid.ActiveWeaponGripEuler = baseSpec.GripLocalEuler;
                _player.Humanoid.WeaponForegripForward = 0f;
            }
            Camera fpsCam = Camera.main ?? (_cam != null ? _cam.GetComponentInChildren<Camera>(true) : null);
            if (fpsCam != null && fpsCam.nearClipPlane > 0.05f)
            {
                if (!_hasSavedNearClip) { _savedNearClip = fpsCam.nearClipPlane; _hasSavedNearClip = true; }
                fpsCam.nearClipPlane = 0.03f;
            }
            if (_fpsViewmodel != null && fpsCam != null)
            {
                _fpsViewmodel.EquipKnife(fpsCam.transform);
                _fpsViewmodel.UpdateViewmodel(0.016f, 0f, false, false, 0f, Vector2.zero);
            }
            SyncPerspectiveVisuals();
        }

        public void RefreshPlayerWeaponSkinLive()
        {
            if (_player == null || CurrentPhase == Phase.Idle) return;
            if (IsKnifeEquipped) EquipKnifeVisuals();
            else EquipGuns(Weapon);
            HudRevision++;
        }

        public void CycleEquippedWeaponSkin()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (!d.ownsIapTacticalWeaponSkins)
            {
                Banner = L("Özel Silah Skinleri için VIP Mağaza'yı aç!", "Unlock Tactical Weapon Skins in VIP Store!");
                HudRevision++;
                return;
            }
            d.equippedTacticalWeaponSkin = (d.equippedTacticalWeaponSkin + 1) % TacticalWeaponCatalog.SkinNamesTr.Length;
            SaveManager.Instance.TrySave();
            RefreshPlayerWeaponSkinLive();
            string skinNm = LocalizationService.IsEnglish
                ? TacticalWeaponCatalog.SkinNamesEn[d.equippedTacticalWeaponSkin]
                : TacticalWeaponCatalog.SkinNamesTr[d.equippedTacticalWeaponSkin];
            Banner = L($"Silah Skini: {skinNm}", $"Weapon Skin: {skinNm}");
            HudRevision++;
        }

        private void DestroyGuns()
        {
            if (_player != null && _player.Humanoid != null)
            {
                _player.Humanoid.ActiveWeaponTransform = null;
                _player.Humanoid.WeaponRunBlend = 0f;
            }
            if (_tpsGun != null) Destroy(_tpsGun);
            if (_tpsFlash != null) Destroy(_tpsFlash);
            _tpsGun = null;
            _tpsFlash = null;
            _tpsMuzzle = null;
            _fpsViewmodel?.ClearAll();
        }

        public void StartReload()
        {
            if (_dead || IsKnifeEquipped || _reloadTimer > 0f || CurrentPhase == Phase.MatchOver) return;
            if (_mag[(int)Weapon] >= MaxAmmo) return;
            TacticalWeaponDef def = TacticalWeaponCatalog.All[(int)Weapon];
            _reloadDuration = def.ReloadTime;
            _reloadTimer = def.ReloadTime;
            _weaponActionKind = 0;
            _weaponActionTimer = 0f;
            _pendingActionAudioClick = false;
            _ads = false;
            SyncPerspectiveVisuals();
            ApplyCamera();
            GameFeelAudio.PlayReloadClick(complete: false);
            HudRevision++;
        }

        public void TriggerWeaponInspect()
        {
            if (_dead || _reloadTimer > 0f || _ads || CurrentPhase == Phase.MatchOver) return;
            _fpsViewmodel?.TriggerInspect();
        }

        private void UpdateCrosshairEnemyCheck()
        {
            CrosshairOnEnemy = false;
            _crosshairEnemyDist = 99f;
            if (_cam == null || _bots.Count == 0) return;
            Ray aim = _cam.GetAimRay();
            float skip = IsFirstPerson ? 0.15f : 1.5f;
            if (Physics.Raycast(aim.origin + aim.direction * skip, aim.direction, out RaycastHit hit, 75f, ~0, QueryTriggerInteraction.Ignore))
            {
                TacticalBot b = hit.collider != null ? hit.collider.GetComponentInParent<TacticalBot>() : null;
                if (b != null && b.Alive && b.Team == TacticalTeam.Red &&
                    !TacticalSmokeCloud.BlocksLineOfSight(aim.origin, b.ChestWorld))
                {
                    CrosshairOnEnemy = true;
                    _crosshairEnemyDist = hit.distance;
                }
            }
            // Responsive mobile target cone (2.4 deg) + live sticky-aim camera sync
            if (!CrosshairOnEnemy)
            {
                float cosThresh = Mathf.Cos(2.4f * Mathf.Deg2Rad);
                for (int i = 0; i < _bots.Count; i++)
                {
                    TacticalBot b = _bots[i];
                    if (b == null || !b.Alive || b.Team != TacticalTeam.Red) continue;
                    Vector3 toChest = b.ChestWorld - aim.origin;
                    float dist = toChest.magnitude;
                    if (dist < 1f || dist > 65f) continue;
                    if (Vector3.Dot(aim.direction, toChest / dist) >= cosThresh &&
                        !TacticalSmokeCloud.BlocksLineOfSight(aim.origin, b.ChestWorld))
                    {
                        CrosshairOnEnemy = true;
                        _crosshairEnemyDist = dist;
                        break;
                    }
                }
            }

            if (CrosshairOnEnemy != _wasCrosshairOnEnemy)
            {
                _wasCrosshairOnEnemy = CrosshairOnEnemy;
                ApplyCamera();
            }
        }

        private Vector3 ApplySubtleAimAssist(Ray aim, bool ads, bool crouching)
        {
            // Comfortable COD-Mobile style aim magnetism so touch aiming feels crisp and rewarding
            float coneDeg = (ads || crouching) ? 4.2f : 3.2f;
            float bestDot = Mathf.Cos(coneDeg * Mathf.Deg2Rad);
            Vector3 bestTarget = Vector3.zero;
            bool found = false;

            for (int i = 0; i < _bots.Count; i++)
            {
                TacticalBot b = _bots[i];
                if (b == null || !b.Alive || b.Team != TacticalTeam.Red) continue;
                Vector3 headPt = b.transform.position + Vector3.up * (b.IsCrouching ? 1.12f : 1.56f);
                Vector3 chestPt = b.ChestWorld;
                for (int k = 0; k < 2; k++)
                {
                    Vector3 pt = k == 0 ? headPt : chestPt;
                    Vector3 to = pt - aim.origin;
                    float dist = to.magnitude;
                    if (dist < 1.2f || dist > 65f) continue;
                    Vector3 nd = to / dist;
                    float dot = Vector3.Dot(aim.direction, nd);
                    if (dot > bestDot && !TacticalSmokeCloud.BlocksLineOfSight(aim.origin, pt))
                    {
                        bestDot = dot;
                        bestTarget = nd;
                        found = true;
                    }
                }
            }

            if (!found) return aim.direction;
            float pull = (ads || crouching) ? 0.64f : 0.52f;
            return Vector3.Slerp(aim.direction, bestTarget, pull).normalized;
        }

        private void SpawnBulletHole(Vector3 point, Vector3 normal)
        {
            if (_bulletHoleMat == null)
            {
                _bulletHoleMat = TacticalArenaMap.Mat(new Color(0.06f, 0.06f, 0.07f), 0.1f, 0f);
            }
            const int MaxHoles = 28;
            GameObject hole;
            if (_bulletHoles.Count < MaxHoles)
            {
                hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
                hole.name = "BulletHole";
                Destroy(hole.GetComponent<Collider>());
                hole.transform.SetParent(transform, true);
                hole.transform.localScale = Vector3.one * 0.11f;
                Renderer r = hole.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = _bulletHoleMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
                _bulletHoles.Add(hole);
            }
            else
            {
                hole = _bulletHoles[_bulletHoleCursor % MaxHoles];
                _bulletHoleCursor++;
                if (hole == null) return;
                hole.SetActive(true);
            }
            hole.transform.position = point + normal * 0.012f;
            hole.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }

        private void ClearBulletHoles()
        {
            for (int i = 0; i < _bulletHoles.Count; i++)
            {
                if (_bulletHoles[i] != null) Destroy(_bulletHoles[i]);
            }
            _bulletHoles.Clear();
            _bulletHoleCursor = 0;
        }

        private void SpawnSurfaceImpactFx(Collider col, Vector3 point, Vector3 normal)
        {
            string n = col != null ? col.gameObject.name : string.Empty;
            bool isMetal = n.IndexOf("Container", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Barrel", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Van", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Rail", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Col", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Tower", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Strap", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Frame", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("Gate", System.StringComparison.OrdinalIgnoreCase) >= 0;

            bool isWood = !isMetal && (n.IndexOf("Crate", System.StringComparison.OrdinalIgnoreCase) >= 0
                                    || n.IndexOf("Door", System.StringComparison.OrdinalIgnoreCase) >= 0
                                    || n.IndexOf("Pallet", System.StringComparison.OrdinalIgnoreCase) >= 0
                                    || n.IndexOf("Spool", System.StringComparison.OrdinalIgnoreCase) >= 0
                                    || n.IndexOf("Plank", System.StringComparison.OrdinalIgnoreCase) >= 0);

            if (isMetal)
            {
                GameFeelAudio.SpawnBurst(point + normal * 0.03f, new Color(1.0f, 0.78f, 0.24f), 8, 0.28f);
                if (Random.value < 0.45f) GameFeelAudio.PlaySteelPlatePing(1);
            }
            else if (isWood)
            {
                SpawnBulletHole(point, normal);
                GameFeelAudio.SpawnBurst(point + normal * 0.03f, new Color(0.76f, 0.54f, 0.28f), 7, 0.25f);
            }
            else
            {
                SpawnBulletHole(point, normal);
                GameFeelAudio.SpawnBurst(point + normal * 0.03f, new Color(0.88f, 0.80f, 0.64f), 7, 0.28f);
            }
        }

        private void TryKnifeAttack(bool heavyStab)
        {
            if (_dead || _fireCooldown > 0f || _cam == null) return;
            _fireCooldown = heavyStab ? 0.62f : 0.34f;
            _recoil01 = 0.65f;
            _timeSinceLastShot = 0f;
            _fpsViewmodel?.TriggerKnifeSlash(heavyStab);
            GameFeelAudio.PlaySlideWhoosh();

            Ray aim = _cam.GetAimRay();
            TacticalBot bestBot = null;
            float bestDist = 2.45f;
            for (int i = 0; i < _bots.Count; i++)
            {
                TacticalBot b = _bots[i];
                if (b == null || !b.Alive || b.Team == TacticalTeam.Blue) continue;
                Vector3 to = b.ChestWorld - aim.origin;
                float d = to.magnitude;
                if (d > bestDist) continue;
                if (d > 0.7f && Vector3.Dot(aim.direction, to / d) < 0.62f) continue;
                if (!HasClearExplosionLine(aim.origin, b.ChestWorld)) continue;
                bestDist = d;
                bestBot = b;
            }

            if (bestBot != null)
            {
                bool backstab = Vector3.Dot(bestBot.transform.forward, aim.direction) > 0.32f;
                float dmg = heavyStab ? (backstab ? 155f : 76f) : (backstab ? 92f : 52f);
                RoundDamageDealt += Mathf.RoundToInt(dmg);
                RoundHitsDealt++;
                _hud?.ShowHitmarker(backstab);
                if (backstab) GameFeelAudio.PlaySteelPlatePing(3);
                else GameFeelAudio.PlayBulletImpactPaper(false);
                GameFeelAudio.SpawnBurst(bestBot.ChestWorld, new Color(0.92f, 0.16f, 0.14f), 8, 0.28f);
                _cam?.AddShake(heavyStab ? 0.09f : 0.05f, 0.08f);
                bestBot.TakeDamage(dmg, backstab, _player.transform.position, attackerBot: null, fromPlayer: true);
            }
        }

        private void TryFire()
        {
            if (_dead || _fireCooldown > 0f || _reloadTimer > 0f || _weaponActionTimer > 0f || _cam == null) return;
            if (IsKnifeEquipped)
            {
                TryKnifeAttack(heavyStab: false);
                return;
            }
            int wi = (int)Weapon;
            if (_mag[wi] <= 0)
            {
                GameFeelAudio.PlayEmptyClick();
                StartReload();
                return;
            }
            TacticalWeaponDef def = TacticalWeaponCatalog.All[wi];
            bool wasScopedBeforeShot = IsSniperScoped;
            bool wasAdsBeforeShot = _ads;

            _mag[wi]--;
            _fireCooldown = def.FireInterval;
            _recoil01 = 1f;
            _weaponRunBlend = 0f;
            _sprayShotCount++;
            _timeSinceLastShot = 0f;
            if (_player.Humanoid != null) _player.Humanoid.WeaponRunBlend = 0f;

            switch (Weapon)
            {
                case TacticalWeaponId.Pistol9mm: GameFeelAudio.PlayGunshotPistol(def.IsSuppressed); break;
                case TacticalWeaponId.Shotgun12G: GameFeelAudio.PlayGunshotShotgun(); break;
                case TacticalWeaponId.SniperAwp: GameFeelAudio.PlayGunshotSniper(); break;
                case TacticalWeaponId.CarbineM4S: GameFeelAudio.PlayGunshotPistol(suppressed: true); break;
                case TacticalWeaponId.RifleAk: GameFeelAudio.PlayGunshotCarbine(muzzleBrake: true); break;
                default: GameFeelAudio.PlayGunshotCarbine(muzzleBrake: false); break;
            }

            Vector3 muzzle;
            if (IsFirstPerson && !wasScopedBeforeShot && _fpsViewmodel != null && _fpsViewmodel.MuzzleTransform != null)
            {
                _fpsViewmodel.TriggerFireVisual();
                muzzle = _fpsViewmodel.MuzzleTransform.position;
            }
            else if (wasScopedBeforeShot)
            {
                muzzle = _cam.transform.position + _cam.transform.forward * 0.6f - _cam.transform.up * 0.1f;
            }
            else
            {
                muzzle = _tpsMuzzle != null ? _tpsMuzzle.position : _player.transform.position + Vector3.up * 1.45f + _player.transform.forward * 0.65f;
                if (_tpsFlash != null)
                {
                    _tpsFlash.transform.position = muzzle;
                    _tpsFlash.SetActive(true);
                    _tpsFlashTimer = 0.05f;
                }
            }

            // Classic CS:GO first-shot accuracy when stationary/counter-strafed + movement inaccuracy penalty + crouch bonus
            bool stationary = _moveSpeedNow < 0.55f && _jumpOffsetY <= 0.05f;
            float baseSpread = wasAdsBeforeShot ? def.AdsSpreadDeg : def.HipSpreadDeg;
            if (_sprayShotCount == 1 && stationary && !def.UsesScope)
            {
                baseSpread *= 0.30f; // Razor-sharp CS:GO first-bullet tap accuracy!
            }
            float spread = baseSpread + _bloom * 0.22f;
            if (_crouching) spread *= 0.48f;
            if (_moveSpeedNow > 0.6f)
            {
                float moveFactor = Mathf.Clamp01(_moveSpeedNow / 5.5f);
                spread += (_crouching ? 0.45f : (def.Id == TacticalWeaponId.SmgMp7 ? 0.75f : 1.55f)) * moveFactor;
            }
            if (_jumpOffsetY > 0.05f) spread = Mathf.Max(spread * 2.5f, 3.2f);
            if (def.UsesScope && !wasAdsBeforeShot) spread = Mathf.Max(spread, 3.1f);

            Ray aim = _cam.GetAimRay();
            Vector3 assistedDir = def.Pellets == 1 ? ApplySubtleAimAssist(aim, wasAdsBeforeShot, _crouching) : aim.direction;
            int pellets = Mathf.Max(1, def.Pellets);
            bool anyHit = false, anyHead = false;

            for (int p = 0; p < pellets; p++)
            {
                Vector3 dir = assistedDir;
                if (spread > 0.01f)
                {
                    Vector2 disc = Random.insideUnitCircle * spread;
                    dir = Quaternion.AngleAxis(disc.y, _cam.transform.right) *
                          Quaternion.AngleAxis(disc.x, Vector3.up) * dir;
                }

                float skip = IsFirstPerson ? 0.02f : Mathf.Max(0f, Vector3.Dot(_player.transform.position + Vector3.up * 1.4f - aim.origin, dir));
                Vector3 origin = aim.origin + dir * skip;
                Vector3 playerEye = _player.transform.position + Vector3.up * (_crouching ? 1.05f : 1.52f);

                int hitCount = Physics.RaycastNonAlloc(origin, dir, _rayHitsBuffer, 120f, ~0, QueryTriggerInteraction.Ignore);
                for (int a = 1; a < hitCount; a++)
                {
                    RaycastHit key = _rayHitsBuffer[a];
                    int b = a - 1;
                    while (b >= 0 && _rayHitsBuffer[b].distance > key.distance)
                    {
                        _rayHitsBuffer[b + 1] = _rayHitsBuffer[b];
                        b--;
                    }
                    _rayHitsBuffer[b + 1] = key;
                }

                bool hitSomething = false;
                for (int h = 0; h < hitCount; h++)
                {
                    RaycastHit hit = _rayHitsBuffer[h];
                    if (hit.collider == null) continue;
                    if (_player != null && hit.collider.transform.IsChildOf(_player.transform)) continue;

                    TacticalBot bot = hit.collider.GetComponentInParent<TacticalBot>();
                    if (bot != null)
                    {
                        if (!bot.Alive || bot.Team == TacticalTeam.Blue) continue;

                        // Strict anti-wallbang check: verify NO solid wall/cover sits between player's eye and the bot!
                        if (TryFindBlockingWall(playerEye, hit.point, bot.transform, out RaycastHit wallHit))
                        {
                            hitSomething = true;
                            SpawnTracerLine(muzzle, wallHit.point, isBlueTeam: true);
                            SpawnSurfaceImpactFx(wallHit.collider, wallHit.point, wallHit.normal);
                            break;
                        }

                        hitSomething = true;
                        SpawnTracerLine(muzzle, hit.point, isBlueTeam: true);
                        bool head = hit.point.y - bot.transform.position.y > (bot.IsCrouching ? 1.12f : 1.42f);
                        float dmg = def.Damage;
                        float d = hit.distance;
                        if (d > 26f && !def.UsesScope) dmg *= Mathf.Max(0.58f, 1f - (d - 26f) * 0.0055f);
                        anyHit = true;
                        anyHead |= head;
                        RoundDamageDealt += Mathf.RoundToInt(dmg * (head ? 2.2f : 0.75f));
                        RoundHitsDealt++;
                        bot.MarkSpotted(2.5f);
                        bot.TakeDamage(dmg, head, _player.transform.position, attackerBot: null, fromPlayer: true);
                        if (head)
                        {
                            GameFeelAudio.SpawnBurst(hit.point, new Color(1.0f, 0.88f, 0.28f), 10, 0.34f);
                            GameFeelAudio.SpawnBurst(hit.point, new Color(0.90f, 0.16f, 0.14f), 6, 0.24f);
                        }
                        else
                        {
                            GameFeelAudio.SpawnBurst(hit.point, new Color(0.88f, 0.14f, 0.12f), 6, 0.24f);
                        }
                        break;
                    }

                    hitSomething = true;
                    SpawnTracerLine(muzzle, hit.point, isBlueTeam: true);
                    SpawnSurfaceImpactFx(hit.collider, hit.point, hit.normal);
                    break;
                }

                if (!hitSomething) SpawnTracerLine(muzzle, origin + dir * 100f, isBlueTeam: true);
            }

            if (anyHit)
            {
                _hud?.ShowHitmarker(anyHead);
                // Crisp metallic helmet "DINK!" on headshot!
                if (anyHead) GameFeelAudio.PlaySteelPlatePing(3);
                else GameFeelAudio.PlayBulletImpactPaper(false);
            }

            // Trigger post-shot Shotgun Pump or AWP Auto-Unscope + Bolt-Action cycle!
            if (_mag[wi] > 0)
            {
                if (Weapon == TacticalWeaponId.Shotgun12G)
                {
                    _weaponActionKind = 1;
                    _weaponActionDuration = 0.44f;
                    _weaponActionTimer = 0.44f;
                    _pendingActionAudioClick = true;
                    _fpsViewmodel?.TriggerActionCycle(1, 0.44f);
                }
                else if (Weapon == TacticalWeaponId.SniperAwp)
                {
                    if (_ads)
                    {
                        _ads = false;
                        SyncPerspectiveVisuals();
                        ApplyCamera();
                    }
                    _weaponActionKind = 2;
                    _weaponActionDuration = 0.76f;
                    _weaponActionTimer = 0.76f;
                    _pendingActionAudioClick = true;
                    _fpsViewmodel?.TriggerActionCycle(2, 0.76f);
                }
            }

            // Learnable CS:GO per-weapon spray curve (AK-47 heavy T-spray, M4A1-S tight laser, etc.)
            TacticalWeaponCatalog.EvaluateSprayPattern(Weapon, _sprayShotCount - 1, out float patPitch, out float patYaw);
            float mobileRecoilMult = Application.isMobilePlatform ? 0.68f : 0.88f;
            float stanceScale = (wasAdsBeforeShot ? 0.66f : 1f) * (_crouching ? 0.66f : 1f);
            float kickPitch = patPitch * mobileRecoilMult * stanceScale;
            float jitterYaw = Random.Range(-def.RecoilYaw * 0.22f, def.RecoilYaw * 0.22f);
            float kickYaw = (patYaw + jitterYaw) * mobileRecoilMult * stanceScale;
            _cam.ApplyAimKick(kickPitch, kickYaw);
            _pendingRecoilPitch = Mathf.Clamp(_pendingRecoilPitch + kickPitch * 0.72f, 0f, 13f);
            _pendingRecoilYaw = Mathf.Clamp(_pendingRecoilYaw + kickYaw * 0.62f, -6.5f, 6.5f);
            _cam.AddShake(0.017f * def.RecoilPitch, 0.075f);
            _bloom = Mathf.Min(5.5f, _bloom + def.RecoilPitch * 0.42f);
            if (_mag[wi] == 0) StartReload();
        }

        private bool TryFindBlockingWall(Vector3 from, Vector3 to, Transform targetBotRoot, out RaycastHit wallHit)
        {
            wallHit = default;
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 0.08f) return false;
            int count = Physics.RaycastNonAlloc(from, delta / dist, _rayHitsBuffer, dist - 0.05f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider c = _rayHitsBuffer[i].collider;
                if (c == null) continue;
                if (_player != null && c.transform.IsChildOf(_player.transform)) continue;
                if (targetBotRoot != null && c.transform.IsChildOf(targetBotRoot)) continue;
                if (c.GetComponentInParent<TacticalBot>() != null) continue;
                if (_rayHitsBuffer[i].distance < nearest)
                {
                    nearest = _rayHitsBuffer[i].distance;
                    wallHit = _rayHitsBuffer[i];
                    found = true;
                }
            }
            return found;
        }

        public void SpawnTracerLine(Vector3 a, Vector3 b, bool isBlueTeam)
        {
            int idx = _tracerCursor;
            _tracerCursor = (_tracerCursor + 1) % _tracerPool.Length;
            LineRenderer lr = _tracerPool[idx];
            if (lr == null)
            {
                GameObject go = new GameObject("Tracer_Pooled");
                go.transform.SetParent(transform, true);
                lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.022f;
                lr.endWidth = 0.008f;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                _tracerPool[idx] = lr;
            }
            lr.sharedMaterial = isBlueTeam ? _tracerBlueMat : _tracerMat;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.gameObject.SetActive(true);
            _tracerTimers[idx] = 0.072f;
            TacticalSmokeCloud.PunchBulletRay(a, b);
        }

        private void UpdateTracers(float dt)
        {
            for (int i = 0; i < _tracerPool.Length; i++)
            {
                if (_tracerTimers[i] <= 0f) continue;
                _tracerTimers[i] -= dt;
                if (_tracerTimers[i] <= 0f && _tracerPool[i] != null)
                {
                    _tracerPool[i].gameObject.SetActive(false);
                }
            }
        }

        private void DestroyTracerPool()
        {
            for (int i = 0; i < _tracerPool.Length; i++)
            {
                if (_tracerPool[i] != null) Destroy(_tracerPool[i].gameObject);
                _tracerPool[i] = null;
                _tracerTimers[i] = 0f;
            }
        }

        public void AddFeed(string line)
        {
            KillFeed.Add(line);
            while (KillFeed.Count > 5) KillFeed.RemoveAt(0);
            HudRevision++;
        }

        public void AddRadioCallout(string speaker, string msgTr, string msgEn)
        {
            RadioBanner = $"📻 <b>{speaker}:</b> {L(msgTr, msgEn)}";
            RadioBannerTimer = 4.0f;
            HudRevision++;
        }

        // ================================================================ Damage & Kill Callbacks

        public Vector3 PlayerChest => _player != null ? _player.transform.position + Vector3.up * (_crouching ? 0.92f : 1.30f) : Vector3.zero;
        public bool PlayerAlive => _player != null && !_dead && CurrentPhase == Phase.Live;
        public bool PlayerMoving => _moveSpeedNow > 0.6f;
        public Transform PlayerTransform => _player != null ? _player.transform : null;

        public void SyncBotHealth(TacticalBot bot)
        {
            if (bot == null) return;
            int idx = bot.RosterIndex;
            if (idx >= 0 && idx < _roster.Count)
            {
                _roster[idx].Health = Mathf.Max(0f, bot.Health);
                _roster[idx].Alive = bot.Alive;
            }
        }

        public void DamagePlayer(float amount, bool headshot, TacticalBot from, bool isC4Blast = false)
        {
            if (!PlayerAlive) return;
            if (!isC4Blast)
            {
                if (headshot) amount *= HasHelmet ? 1.55f : 2.3f;
                else if (HasArmor) amount *= 0.60f;
            }

            Health -= amount;
            if (_roster.Count > 0) _roster[0].Health = Mathf.Max(0f, Health);

            // Compute directional damage angle relative to camera forward for HUD directional hit arc!
            float relAngle = 0f;
            if (from != null && _cam != null)
            {
                Vector3 toAttacker = from.transform.position - _player.transform.position;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude > 0.01f)
                {
                    relAngle = Vector3.SignedAngle(_cam.FlatForward, toAttacker.normalized, Vector3.up);
                }
            }
            _hud?.FlashDamage(relAngle);
            _cam?.AddShake(isC4Blast ? 0.36f : 0.12f, isC4Blast ? 0.32f : 0.14f);
            if (Health > 0f) return;

            Health = 0f;
            _dead = true;
            _ads = false;
            _crouching = false;
            _weaponActionKind = 0;
            _weaponActionTimer = 0f;
            CancelPlayerPlant();
            Deaths++;
            if (_roster.Count > 0)
            {
                _roster[0].Deaths = Deaths;
                _roster[0].Alive = false;
                _roster[0].Health = 0f;
            }

            if (from != null && from.RosterIndex >= 0 && from.RosterIndex < _roster.Count)
            {
                _roster[from.RosterIndex].Kills++;
                if (headshot) _roster[from.RosterIndex].Headshots++;
            }

            HasArmor = HasHelmet = HasDefuseKit = false;
            IsKnifeEquipped = false;
            _awpReleaseFireArmed = false;
            for (int i = 1; i < _owned.Length; i++) _owned[i] = false;
            Weapon = TacticalWeaponId.Pistol9mm;
            _moveVel = Vector3.zero;
            _moveSpeedNow = 0f;
            _weaponRunBlend = 0f;
            _player.SetExternalLocomotionVisual(0f, true, false);
            RestorePlayerBodyRenderers();
            _fpsViewmodel?.SetVisible(false);
            if (_player.Humanoid != null)
            {
                _player.Humanoid.ActiveWeaponTransform = null;
                _player.Humanoid.WeaponRunBlend = 0f;
                _player.Humanoid.SetWeaponAimPose(false, false, 0f, 0f, 0f);
                _player.Humanoid.PlayKnockdown(4f);
            }
            if (_tpsGun != null) _tpsGun.SetActive(false);

            if (from != null)
            {
                string wTag = TacticalWeaponCatalog.GetShortKillTag(from.Weapon) + (headshot ? " 🎯" : string.Empty);
                AddFeed($"<color=#FF6868>{from.DisplayName}</color> <color=#D6E2F0>[{wTag}]</color> <color=#5CC8FF>{L("SEN", "YOU")}</color>");
            }
            else if (isC4Blast)
            {
                AddFeed($"<color=#FAC247>[C4 💥]</color> <color=#5CC8FF>{L("SEN", "YOU")}</color>");
            }

            if (BlueAliveCount > 0)
            {
                Banner = L("ELENDİN · Takım arkadaşın izleniyor (Q: değiştir)", "ELIMINATED · Spectating ally (Q: switch)");
                CycleSpectateTarget();
            }
            else if (!BombPlanted)
            {
                EndRound(false, "Mavi ekip etkisiz kaldı", "Blue team eliminated");
            }
            else
            {
                Banner = L("ELENDİN · C4 patlamasını bekle!", "ELIMINATED · Hold for C4 detonation!");
            }
            HudRevision++;
        }

        public void OnBotKilled(TacticalBot victim, bool headshot, TacticalBot attackerBot, bool fromPlayer, bool isExplosive = false)
        {
            if (victim == null) return;
            int vIdx = victim.RosterIndex;
            if (vIdx >= 0 && vIdx < _roster.Count)
            {
                _roster[vIdx].Alive = false;
                _roster[vIdx].Health = 0f;
                _roster[vIdx].Deaths++;
            }

            // If the designated C4 carrier falls before planting, hand off C4 duty to a surviving attacker bot!
            if (IsTeamAttacking(victim.Team) && victim.IsBombCarrier && !BombPlanted)
            {
                victim.IsBombCarrier = false;
                for (int i = 0; i < _bots.Count; i++)
                {
                    TacticalBot b = _bots[i];
                    if (b != null && b != victim && b.Alive && b.Team == victim.Team)
                    {
                        b.IsBombCarrier = true;
                        break;
                    }
                }
            }

            // CS2 Trade-Frag awareness: alert nearby surviving teammates of the killer's world position!
            Vector3 killerPos = fromPlayer && _player != null
                ? _player.transform.position
                : (attackerBot != null ? attackerBot.transform.position : victim.transform.position);
            for (int i = 0; i < _bots.Count; i++)
            {
                TacticalBot b = _bots[i];
                if (b != null && b != victim && b.Alive && b.Team == victim.Team)
                {
                    b.OnTeammateKilledNearby(killerPos);
                }
            }

            string vCol = victim.Team == TacticalTeam.Blue ? "#5CC8FF" : "#FF6868";

            if (fromPlayer)
            {
                Kills++;
                if (_roundKills >= 0 && _roundKills < RoundKillHeadshots.Length)
                {
                    RoundKillHeadshots[_roundKills] = headshot;
                }
                _roundKills++;
                bool knifeKill = !isExplosive && IsKnifeEquipped;
                int killCash = knifeKill ? 1500 : (300 + (headshot ? 100 : 0));
                Money = Mathf.Min(16000, Money + killCash);
                if (headshot) Headshots++;
                if (_roster.Count > 0)
                {
                    _roster[0].Kills = Kills;
                    _roster[0].Headshots = Headshots;
                }
                string wTag = isExplosive
                    ? "HE 💥"
                    : (knifeKill ? "KARAMBİT 🔪" : (TacticalWeaponCatalog.GetShortKillTag(Weapon) + (headshot ? " 🎯" : string.Empty)));
                AddFeed($"<color=#5CC8FF>{L("SEN", "YOU")}</color> <color=#D6E2F0>[{wTag}]</color> <color={vCol}>{victim.DisplayName}</color>");

                // CS:GO Kill Streak Callouts!
                if (_roundKills == 2)
                {
                    StreakBanner = L("🔥 İKİLİ ÖLDÜRME! (DOUBLE KILL)", "🔥 DOUBLE KILL!");
                    StreakBannerTimer = 2.6f;
                    GameFeelAudio.PlaySteelPlatePing(3);
                }
                else if (_roundKills == 3)
                {
                    StreakBanner = L("⚡ ÜÇLÜ ÖLDÜRME! (TRIPLE KILL)", "⚡ TRIPLE KILL!");
                    StreakBannerTimer = 3.0f;
                    GameFeelAudio.PlayMilestoneFanfare();
                }
                else if (_roundKills >= 4)
                {
                    StreakBanner = L("👑 4'TE 4 ACE!!", "👑 4K ACE!!");
                    StreakBannerTimer = 3.6f;
                    GameFeelAudio.PlayMilestoneFanfare();
                }
            }
            else if (attackerBot != null)
            {
                int aIdx = attackerBot.RosterIndex;
                if (aIdx >= 0 && aIdx < _roster.Count)
                {
                    _roster[aIdx].Kills++;
                    if (headshot) _roster[aIdx].Headshots++;
                }
                string aCol = attackerBot.Team == TacticalTeam.Blue ? "#5CC8FF" : "#FF6868";
                string bwTag = isExplosive
                    ? "HE 💥"
                    : (TacticalWeaponCatalog.GetShortKillTag(attackerBot.Weapon) + (headshot ? " 🎯" : string.Empty));
                AddFeed($"<color={aCol}>{attackerBot.DisplayName}</color> <color=#D6E2F0>[{bwTag}]</color> <color={vCol}>{victim.DisplayName}</color>");
            }
            else if (isExplosive)
            {
                AddFeed($"<color=#FAC247>[C4 💥]</color> <color={vCol}>{victim.DisplayName}</color>");
            }

            HudRevision++;
        }
    }
}
