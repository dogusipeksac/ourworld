using System.Text;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Deep, realistic 2v2 Basketball simulation:
    /// - 4 Quarters (45s each) + Overtime on ties, with 24-second shot clock (14s offensive rebound reset)
    /// - Shot probability driven by distance (2PT/3PT/dunk), defender contest, release timing, fatigue &amp; career stats
    /// - Shooting fouls (2/3 FTs &amp; And-1) and reach-in fouls with Team Bonus free throws
    /// - Positioning-based offensive &amp; defensive rebounds
    /// - 7.1 Hz zero-allocation tactical AI: offensive spacing, open-man passing, man-to-man defense with screen switches
    /// - Full final Box Score (PTS, FG%, 3P%, FT%, REB, AST, STL, PF, EFF) &amp; scaled career payout/XP
    /// </summary>
    public sealed class LiveBasketballMatch : MonoBehaviour, IPlayableSportArena
    {
        private const float HalfW = 5.6f;
        private const float HalfL = 9.2f;
        private const float RimZ = 8.95f;
        private const float RimY = 3.05f;
        private const float BallRadius = 0.135f;
        private const float ThreePtRadius = 4.75f;
        private const float QuarterDurationSec = 45f;
        private const float OvertimeDurationSec = 25f;
        private const float ShotClockFull = 24f;
        private const float ShotClockOffReb = 14f;
        private const int TeamBonusFoulThreshold = 4;
        private const float AiTickInterval = 0.14f; // ~7.1 Hz tactical AI

        private ProceduralHumanoid[] _gold;
        private ProceduralHumanoid[] _navy;
        private Transform _ball;
        private Transform _ballShadow;
        private TrailRenderer _ballTrail;
        private Material _ballTrailMat;
        private TextMesh _scoreboard;
        private AudioSource _audio;
        private AudioClip _bounceClip;

        // Pre-allocated zero-GC AI & stamina buffers
        private readonly float[] _goldStamina = { 100f, 100f };
        private readonly float[] _navyStamina = { 100f, 100f };
        private readonly int[] _defMatchups = { 0, 1 };
        private readonly Vector3[] _offAiTargets = new Vector3[2];
        private readonly BasketballAiIntent[] _offAiIntents = new BasketballAiIntent[2];
        private readonly Vector3[] _defAiTargets = new Vector3[2];
        private readonly BasketballAiIntent[] _defAiIntents = new BasketballAiIntent[2];
        private float _aiTickTimer;
        private float _aiScreenTimer;
        private bool _aiScreenActive;
        private float _aiStealCheckCooldown;

        // Match & clock state
        private BasketballMatchPhase _phase = BasketballMatchPhase.InPlay;
        private int _offenseTeam; // 0 = Gold (attacks +Z), 1 = Navy (attacks -Z)
        private int _handlerIdx;
        private int _quarter = 1;
        private float _quarterClock = QuarterDurationSec;
        private float _shotClock = ShotClockFull;
        private int _possessionArrowTeam = 1;
        private int _goldQuarterFouls;
        private int _navyQuarterFouls;
        private float _phaseTimer = 1.8f;
        private float _aiDecisionTimer = 1.6f;

        // Ball flight & release state
        private float _flightDuration = 0.8f;
        private float _flightElapsed;
        private float _releaseDelayTimer;
        private float _releaseDelayDuration;
        private Vector3 _releaseGatherStart;
        private Vector3 _flightStart;
        private Vector3 _flightEnd;
        private float _flightArcHeight = 1.8f;
        private float _dribbleCycle;
        private int _lastBounceTick;
        private Vector3 _ballPos;

        // Shot / Foul / Free Throw / Rebound state
        private bool _shotWillScore;
        private int _pendingShotPoints = 2;
        private bool _pendingShootingFoul;
        private int _pendingFoulDefIdx;
        private int _pendingShotTeam;
        private int _pendingShotShooterIdx;
        private bool _lastShotGreenRelease;
        private float _lastShotContest01;

        private int _ftTeam;
        private int _ftShooterIdx;
        private int _ftShotsRemaining;
        private bool _ftBallInFlight;
        private float _ftAutoTimer;
        private bool _ftShotWillScore;

        private Vector3 _reboundSpot;
        private bool _playerReboundJumpPressed;

        // Assist tracking
        private int _lastPasserTeam = -1;
        private int _lastPasserIdx = -1;
        private float _lastPassTime = -99f;

        // Score & Box Score
        private int _goldScore;
        private int _navyScore;
        private BasketballBoxScore _box;
        private BasketballDifficultyProfile _difficulty;
        private bool _matchResultRecorded;
        private readonly BasketballBoxScoreOverlay _boxOverlay = new BasketballBoxScoreOverlay();

        // Player state
        private PlayerFootController _player;
        private ThirdPersonCameraRig _cameraRig;
        private Vector3 _beginPos;
        private Quaternion _beginRot;
        private Vector3 _playerLocalPos;
        private Quaternion _playerLocalRot = Quaternion.identity;
        private bool _matchOver;
        private bool _playerWonMatch;
        private float _statusBannerTimer;
        private string _statusBannerText;
        private string _calloutText;
        private Color _calloutColor = new Color(1.0f, 0.84f, 0.22f);
        private float _calloutTimer;
        private bool _isChargingShot;
        private float _shotCharge;
        private float _stealCooldown;
        private float _stealRecoveryTimer;
        private float _cachedSweetMin = 0.60f;
        private float _cachedSweetMax = 0.84f;
        private int _lastHudHash;
        private int _lastScoreboardHash;

        // Public API / inspection properties
        public bool IsPlayerActive => _player != null;
        public bool IsMatchOver => _matchOver;
        public BasketballMatchPhase Phase => _phase;
        public int CurrentQuarter => _quarter;
        public float QuarterClockSeconds => _quarterClock;
        public float ShotClockSeconds => _shotClock;
        public float PlayerStamina => _goldStamina[0];
        public int GoldScore => _goldScore;
        public int NavyScore => _navyScore;
        public BasketballDifficultyProfile CurrentDifficulty => _difficulty;
        public int HudRevision { get; private set; }
        public Vector3 ReturnPosition => _beginPos;
        public Quaternion ReturnRotation => _beginRot;
        public bool HasSecondaryAction => _player != null && !_matchOver && (PlayerHasBall || _phase == BasketballMatchPhase.InPlay);
        public bool AcceptsPrimaryAction => _player != null;

        private bool PlayerHasBall => _player != null && _offenseTeam == 0 && _handlerIdx == 0 && _phase == BasketballMatchPhase.InPlay;
        private bool PlayerShootingFreeThrow => _player != null && _phase == BasketballMatchPhase.FreeThrow && _ftTeam == 0 && _ftShooterIdx == 0 && !_ftBallInFlight;

        private bool PlayerInThreePointZone
        {
            get
            {
                float dx = _playerLocalPos.x;
                float dz = _playerLocalPos.z - RimZ;
                return (dx * dx + dz * dz) > (ThreePtRadius * ThreePtRadius);
            }
        }

        public BasketballBoxScore GetBoxScore()
        {
            _box.GoldScore = _box.GoldBoxPoints;
            _box.NavyScore = _box.NavyBoxPoints;
            return _box;
        }

        public void Configure(
            ProceduralHumanoid[] goldTeam,
            ProceduralHumanoid[] navyTeam,
            Transform ball,
            Transform shadow,
            TextMesh scoreboard,
            AudioSource audio,
            AudioClip bounceClip)
        {
            _gold = goldTeam;
            _navy = navyTeam;
            ProceduralHumanoid.SetSportMatchRigs(_gold, sportLocomotion: true, fullRatePose: false);
            ProceduralHumanoid.SetSportMatchRigs(_navy, sportLocomotion: true, fullRatePose: false);
            _ball = ball;
            _ballShadow = shadow;
            _scoreboard = scoreboard;
            _audio = audio;
            _bounceClip = bounceClip;
            _difficulty = BasketballDifficultyProfile.GetProfile(0);

            ResetCourtPositions(offenseTeam: 0);
            UpdateScoreboard(force: true);
            EnsureBallTrail();
        }

        private void OnDestroy()
        {
            if (_ballTrailMat != null) Destroy(_ballTrailMat);
            _boxOverlay.Destroy();
        }

        private void EnsureBallTrail()
        {
            if (_ball == null || _ballTrail != null) return;
            _ballTrail = _ball.gameObject.GetComponent<TrailRenderer>();
            if (_ballTrail == null) _ballTrail = _ball.gameObject.AddComponent<TrailRenderer>();
            _ballTrail.time = 0.30f;
            _ballTrail.minVertexDistance = 0.08f;
            _ballTrail.startWidth = 0.22f;
            _ballTrail.endWidth = 0.02f;
            _ballTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ballTrail.receiveShadows = false;
            Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null)
            {
                _ballTrailMat = new Material(sh);
                _ballTrail.sharedMaterial = _ballTrailMat;
            }
            SetTrailColor(new Color(1.0f, 0.56f, 0.16f, 0.82f));
            _ballTrail.emitting = false;
        }

        private void SetTrailColor(Color c)
        {
            if (_ballTrail == null) return;
            _ballTrail.startColor = c;
            _ballTrail.endColor = new Color(c.r, c.g, c.b, 0f);
        }

        private void SetCallout(string text, Color color, float duration = 1.55f)
        {
            _calloutText = text;
            _calloutColor = color;
            _calloutTimer = duration;
            HudRevision++;
        }

        private void SetTempStatusText(string text, float duration)
        {
            _statusBannerText = text;
            _statusBannerTimer = duration;
            HudRevision++;
        }

        private void ResetMatchState()
        {
            int tier = SportsCareerSimulation.GetBasketballDifficultyTier();
            _difficulty = BasketballDifficultyProfile.GetProfile(tier);

            _goldScore = 0;
            _navyScore = 0;
            _quarter = 1;
            _quarterClock = QuarterDurationSec;
            _shotClock = ShotClockFull;
            _possessionArrowTeam = 1;
            _goldQuarterFouls = 0;
            _navyQuarterFouls = 0;
            _matchOver = false;
            _playerWonMatch = false;
            _matchResultRecorded = false;
            _statusBannerTimer = 0f;
            _statusBannerText = null;
            _calloutTimer = 0f;
            _isChargingShot = false;
            _shotCharge = 0f;
            _stealCooldown = 0f;
            _stealRecoveryTimer = 0f;
            _lastShotGreenRelease = false;
            _lastPasserTeam = -1;
            _lastPasserIdx = -1;
            _lastPassTime = -99f;
            _aiTickTimer = 0f;
            _aiScreenTimer = 4.5f;
            _aiScreenActive = false;
            _aiStealCheckCooldown = 1.0f;

            _goldStamina[0] = 100f;
            _goldStamina[1] = 100f;
            _navyStamina[0] = 100f;
            _navyStamina[1] = 100f;
            _defMatchups[0] = 0;
            _defMatchups[1] = 1;

            _box = new BasketballBoxScore
            {
                DifficultyTier = tier,
                QuartersPlayed = 4
            };
            _boxOverlay.Hide();

            ResetCourtPositions(offenseTeam: 0);
            UpdateScoreboard(force: true);
        }

        private void ResetCourtPositions(int offenseTeam)
        {
            float dirZ = offenseTeam == 0 ? 1f : -1f;

            if (_gold != null && _gold.Length >= 2)
            {
                _gold[0].transform.localPosition = new Vector3(-1.4f, 0f, -dirZ * 1.4f);
                _gold[0].SportCourtVelocity = Vector3.zero;
                _gold[1].transform.localPosition = new Vector3(3.1f, 0f, dirZ * 3.2f);
                _gold[1].SportCourtVelocity = Vector3.zero;
            }
            if (_navy != null && _navy.Length >= 2)
            {
                _navy[0].transform.localPosition = new Vector3(-1.2f, 0f, dirZ * 2.4f);
                _navy[0].SportCourtVelocity = Vector3.zero;
                _navy[1].transform.localPosition = new Vector3(2.4f, 0f, dirZ * 4.5f);
                _navy[1].SportCourtVelocity = Vector3.zero;
            }

            _offenseTeam = offenseTeam;
            _handlerIdx = 0;
            _phase = BasketballMatchPhase.InPlay;
            _phaseTimer = 1.6f;
            _aiDecisionTimer = Random.Range(_difficulty.AiDecisionMinSec, _difficulty.AiDecisionMaxSec);
            _releaseDelayTimer = 0f;
            _releaseDelayDuration = 0f;
            _defMatchups[0] = 0;
            _defMatchups[1] = 1;

            if (_player != null)
            {
                _playerLocalPos = offenseTeam == 0
                    ? new Vector3(0f, 0f, -0.8f)
                    : new Vector3(-0.6f, 0f, -3.2f);
                _playerLocalRot = Quaternion.LookRotation(new Vector3(0f, 0f, offenseTeam == 0 ? 1f : -1f), Vector3.up);
                _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation * _playerLocalRot);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
            }
        }

        public void BeginPlayerMatch(PlayerFootController player)
        {
            if (player == null) return;
            _player = player;
            _beginPos = player.transform.position;
            _beginRot = player.transform.rotation;

            EnsureBallTrail();
            ResetMatchState();
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);

            if (_gold != null && _gold.Length > 0 && _gold[0] != null)
            {
                _gold[0].gameObject.SetActive(false);
            }

            player.SetSeatedState(true);
            if (player.Humanoid != null) player.Humanoid.SportLocomotion = true;
            ProceduralHumanoid.SetSportMatchRigs(_gold, sportLocomotion: true, fullRatePose: true);
            ProceduralHumanoid.SetSportMatchRigs(_navy, sportLocomotion: true, fullRatePose: true);
            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(true, distance: 8.8f, pitch: 27f, fov: 62f, lockYaw: transform.eulerAngles.y);
            }

            ResetCourtPositions(offenseTeam: 0);
            SetCallout(SportLoc.L($"🏀 Q1 BAŞLADI · vs {_difficulty.ClubNameTr}", $"🏀 Q1 TIP-OFF · vs {_difficulty.ClubNameEn}"), new Color(1.0f, 0.84f, 0.24f), 2.0f);
            HudRevision++;
        }

        public void EndPlayerMatch()
        {
            _boxOverlay.Hide();
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(false);
                _cameraRig = null;
            }

            if (_player != null)
            {
                _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
                _player.Humanoid?.SetLookAtPoint(false, Vector3.zero);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
                if (_player.Humanoid != null) _player.Humanoid.SportLocomotion = false;
                _player.SetSeatedState(false);
            }
            _player = null;
            ProceduralHumanoid.SetSportMatchRigs(_gold, sportLocomotion: true, fullRatePose: false);
            ProceduralHumanoid.SetSportMatchRigs(_navy, sportLocomotion: true, fullRatePose: false);
            _matchOver = false;
            _isChargingShot = false;
            _shotCharge = 0f;
            if (_ballTrail != null) _ballTrail.emitting = false;

            if (_gold != null && _gold.Length > 0 && _gold[0] != null)
            {
                _gold[0].gameObject.SetActive(true);
            }

            _goldScore = 0;
            _navyScore = 0;
            _quarter = 1;
            _quarterClock = QuarterDurationSec;
            _shotClock = ShotClockFull;
            ResetCourtPositions(offenseTeam: 0);
            UpdateScoreboard(force: true);
        }

        public string ControlsHintKey() => "sports.basketball.controls";

        public string PrimaryButtonLabel()
        {
            if (_matchOver) return LocalizationService.Tr("sports.btn.rematch", "Tekrar");
            if (_isChargingShot) return SportLoc.L("BIRAK!", "RELEASE!");
            if (PlayerShootingFreeThrow) return SportLoc.L("SERBEST ATIŞ", "FREE THROW");
            if (_phase == BasketballMatchPhase.Rebound) return SportLoc.L("RİBAUND!", "REBOUND!");
            if (PlayerHasBall)
            {
                return PlayerInThreePointZone
                    ? LocalizationService.Tr("sports.btn.shoot_3pt", "3'lük!")
                    : LocalizationService.Tr("sports.btn.shoot_2pt", "Şut At");
            }
            if (_offenseTeam == 0 && _handlerIdx == 1) return LocalizationService.Tr("sports.btn.call_pass", "Pas İste");
            return LocalizationService.Tr("sports.btn.steal", "Top Kap");
        }

        public string SecondaryButtonLabel()
        {
            if (PlayerHasBall) return LocalizationService.Tr("sports.btn.pass", "Pas Ver");
            if (_offenseTeam == 0 && _handlerIdx == 1) return LocalizationService.Tr("sports.btn.call_pass", "Pas İste");
            return LocalizationService.Tr("sports.btn.steal", "Top Kap");
        }

        public string HudText()
        {
            string qLbl = _quarter <= 4 ? $"Q{_quarter}" : $"OT{_quarter - 4}";
            int sec = Mathf.CeilToInt(Mathf.Max(0f, _quarterClock));
            int mm = sec / 60;
            int ss = sec % 60;
            int sc = Mathf.CeilToInt(Mathf.Max(0f, _shotClock));

            string you = SportLoc.L("Sarı", "Gold");
            string rival = SportLoc.L("Lacivert", "Navy");
            string status;

            if (_matchOver)
            {
                status = _playerWonMatch
                    ? SportLoc.L($"MAÇ BİTTİ · GALİBİYET! · EFF {_box.PlayerEfficiency:0.0} · +{_box.CareerPayoutTl} ₺", $"FINAL · VICTORY! · EFF {_box.PlayerEfficiency:0.0} · +{_box.CareerPayoutTl} ₺")
                    : SportLoc.L($"MAÇ BİTTİ · MAĞLUBİYET · EFF {_box.PlayerEfficiency:0.0} · +{_box.CareerPayoutTl} ₺", $"FINAL · DEFEAT · EFF {_box.PlayerEfficiency:0.0} · +{_box.CareerPayoutTl} ₺");
            }
            else if (_statusBannerTimer > 0f && !string.IsNullOrEmpty(_statusBannerText))
            {
                status = _statusBannerText;
            }
            else if (_phase == BasketballMatchPhase.FreeThrow)
            {
                status = SportLoc.L($"Serbest Atış ({_ftShotsRemaining} kaldı)", $"Free Throw ({_ftShotsRemaining} left)");
            }
            else if (_phase == BasketballMatchPhase.Rebound)
            {
                status = SportLoc.L("Ribaund Mücadelesi!", "Battle for the Rebound!");
            }
            else if (_phase == BasketballMatchPhase.QuarterBreak)
            {
                status = SportLoc.L("Çeyrek Arası · Enerji Yenileniyor", "Quarter Break · Recovering Stamina");
            }
            else if (PlayerHasBall)
            {
                status = PlayerInThreePointZone
                    ? SportLoc.L("3 Sayı Bölgesi · Şut için basılı tut!", "3-Point Zone · Hold to shoot!")
                    : SportLoc.L("2 Sayı Bölgesi · Şut veya Pas", "2-Point Zone · Shoot or Pass");
            }
            else if (_offenseTeam == 0)
            {
                status = SportLoc.L("Boşa kaç veya Pas İste!", "Get open or Call for Pass!");
            }
            else
            {
                status = SportLoc.L($"Savunma · Faul {_goldQuarterFouls}/{TeamBonusFoulThreshold}", $"Defend · Fouls {_goldQuarterFouls}/{TeamBonusFoulThreshold}");
            }

            return $"🏀 {qLbl} {mm}:{ss:00}  ·  24s:{sc:00}  |  {you} {_goldScore} - {_navyScore} {rival}\n{status}";
        }

        public void TriggerPrimaryAction()
        {
            if (_player == null) return;

            if (_matchOver)
            {
                ResetMatchState();
                GameFeelAudio.PlayUiClick();
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                HudRevision++;
                return;
            }

            if (_phase == BasketballMatchPhase.Rebound)
            {
                _playerReboundJumpPressed = true;
                _player.Humanoid?.PlaySportAnim(SportAnimKind.BasketballJumpShot, 0.45f);
                return;
            }

            if (PlayerShootingFreeThrow)
            {
                if (!_isChargingShot)
                {
                    _isChargingShot = true;
                    _shotCharge = 0f;
                    RefreshPlayerSweetSpot(contest01: 0f);
                    HudRevision++;
                }
                return;
            }

            if (PlayerHasBall)
            {
                if (!_isChargingShot)
                {
                    _isChargingShot = true;
                    _shotCharge = 0f;
                    float contest = ComputeCurrentPlayerContest();
                    RefreshPlayerSweetSpot(contest);
                    HudRevision++;
                }
                return;
            }

            // Ask Gold teammate for an instant chest pass!
            if (_offenseTeam == 0 && _handlerIdx == 1 && _phase == BasketballMatchPhase.InPlay && _gold != null && _gold.Length > 1)
            {
                StartPass(team: 0, fromIdx: 1, toIdx: 0);
                return;
            }

            // Defend / attempt steal from Navy (with reach-in foul risk!)
            if (_offenseTeam == 1 && _phase == BasketballMatchPhase.InPlay && _stealCooldown <= 0f)
            {
                TryPlayerSteal();
            }
        }

        public void TriggerSecondaryAction()
        {
            if (_player == null || _matchOver) return;

            if (PlayerHasBall && _gold != null && _gold.Length > 1 && _gold[1] != null)
            {
                _isChargingShot = false;
                _shotCharge = 0f;
                StartPass(team: 0, fromIdx: 0, toIdx: 1);
                return;
            }

            TriggerPrimaryAction();
        }

        public void TriggerPrimaryRelease(float holdSeconds)
        {
            if (_player == null || !_isChargingShot) return;
            _isChargingShot = false;

            if (PlayerShootingFreeThrow)
            {
                LaunchPlayerFreeThrow(_shotCharge, isTap: holdSeconds < 0.14f);
                return;
            }

            if (!PlayerHasBall)
            {
                HudRevision++;
                return;
            }
            LaunchPlayerJumpShot(_shotCharge, isTap: holdSeconds < 0.14f);
        }

        public void TriggerSecondaryRelease(float holdSeconds) { }

        public SportHudMeterState GetHudMeterState()
        {
            var state = new SportHudMeterState
            {
                CalloutBadge = _calloutTimer > 0f ? _calloutText : null,
                CalloutColor = _calloutColor,
                ShowStaminaBar = _player != null && !_matchOver,
                StaminaFill01 = Mathf.Clamp01(_goldStamina[0] / 100f)
            };

            if (_player != null && !_matchOver && _isChargingShot)
            {
                bool inGreen = _shotCharge >= _cachedSweetMin && _shotCharge <= _cachedSweetMax;
                bool over = _shotCharge > 0.95f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = Mathf.Clamp01(_shotCharge);
                state.PrimaryColor = over
                    ? new Color(0.96f, 0.28f, 0.22f)
                    : (inGreen ? new Color(0.24f, 0.96f, 0.48f) : new Color(1.0f, 0.72f, 0.20f));
                if (_phase == BasketballMatchPhase.FreeThrow)
                {
                    state.PrimaryLabel = SportLoc.L("SERBEST ATIŞ", "FREE THROW");
                }
                else
                {
                    state.PrimaryLabel = PlayerInThreePointZone
                        ? SportLoc.L("3'LÜK ZAMANLAMA", "3PT RELEASE")
                        : SportLoc.L("ŞUT ZAMANLAMA", "SHOT METER");
                }
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = _cachedSweetMin;
                state.SweetSpotMax01 = _cachedSweetMax;
            }
            return state;
        }

        private float ComputeCurrentPlayerContest()
        {
            Vector3 d0 = _navy != null && _navy.Length > 0 && _navy[0] != null ? _navy[0].transform.localPosition : new Vector3(99f, 0f, 99f);
            Vector3 d1 = _navy != null && _navy.Length > 1 && _navy[1] != null ? _navy[1].transform.localPosition : new Vector3(99f, 0f, 99f);
            return BasketballTacticalAI.ComputeDefenderContest01(
                _playerLocalPos, new Vector3(0f, 0f, RimZ), d0, d1, out _, out _);
        }

        private void RefreshPlayerSweetSpot(float contest01)
        {
            float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Basketball);
            float fatigue = BasketballTacticalAI.ComputeFatigue01(_goldStamina[0]);
            BasketballTacticalAI.ClassifyRelease(0.72f, false, false, techBonus, contest01, fatigue, out _cachedSweetMin, out _cachedSweetMax);
        }

        private void StartPass(int team, int fromIdx, int toIdx)
        {
            bool fromHuman = _player != null && team == 0 && fromIdx == 0;
            bool toHuman = _player != null && team == 0 && toIdx == 0;
            ProceduralHumanoid[] squad = team == 0 ? _gold : _navy;

            Vector3 fromPos = fromHuman ? _playerLocalPos : squad[fromIdx].transform.localPosition;
            Quaternion fromRot = fromHuman ? _playerLocalRot : squad[fromIdx].transform.localRotation;
            Vector3 toPos = toHuman ? _playerLocalPos : squad[toIdx].transform.localPosition;

            ProceduralHumanoid passerHum = fromHuman ? _player.Humanoid : squad[fromIdx];
            passerHum?.PlaySportAnim(SportAnimKind.BasketballPass, 0.42f);

            _lastPasserTeam = team;
            _lastPasserIdx = fromIdx;
            _lastPassTime = Time.time;

            _phase = BasketballMatchPhase.PassFlight;
            _releaseGatherStart = _ballPos;
            _flightStart = fromPos + fromRot * new Vector3(0f, 1.22f, 0.44f);
            _flightEnd = toPos + Vector3.up * 1.15f;
            float dist = Vector3.Distance(fromPos, toPos);
            _flightDuration = Mathf.Clamp(0.28f + dist * 0.032f, 0.30f, 0.52f);
            _flightElapsed = 0f;
            _releaseDelayDuration = 0.08f;
            _releaseDelayTimer = 0.08f;
            _flightArcHeight = 0.36f;
            HudRevision++;
        }

        private void TryPlayerSteal()
        {
            if (_navy == null || _handlerIdx >= _navy.Length || _navy[_handlerIdx] == null) return;

            _stealCooldown = 0.65f;
            float drainMul = SportsCareerSimulation.GetStaminaDrainMultiplier();
            _goldStamina[0] = Mathf.Max(0f, _goldStamina[0] - 7.5f * drainMul);
            _player.Humanoid?.PlaySportAnim(SportAnimKind.SoccerSteal, 0.42f);

            ProceduralHumanoid carrier = _navy[_handlerIdx];
            Vector3 carrierPos = carrier.transform.localPosition;
            Vector3 d = carrierPos - _playerLocalPos;
            d.y = 0f;
            if (d.magnitude > 2.30f) return;

            float speedMul = SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Basketball);
            float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Basketball);
            float fatigue = BasketballTacticalAI.ComputeFatigue01(_goldStamina[0]);
            float tierNorm = _difficulty.Tier / 4f;

            BasketballTacticalAI.EvaluateStealAttempt(
                _playerLocalPos, carrierPos, carrier.transform.localRotation * Vector3.forward,
                speedMul, techBonus, fatigue, tierNorm,
                out float stealChance, out float foulChance);

            float roll = Random.value;
            if (roll < stealChance)
            {
                _box.PlayerLine.Steals++;
                AddTurnover(team: 1, idx: _handlerIdx);
                _offenseTeam = 0;
                _handlerIdx = 0;
                _phase = BasketballMatchPhase.InPlay;
                ResetShotClock(ShotClockFull);
                _lastPasserTeam = -1;
                PlayBounce(0.45f, alwaysHear: true);
                GameFeelAudio.SpawnBurst(transform.TransformPoint(_ballPos), new Color(1.0f, 0.84f, 0.24f), count: 8, spread: 0.4f);
                SetCallout(SportLoc.L("TOP ÇALDI!", "CLEAN STEAL!"), new Color(0.28f, 0.96f, 0.56f), 1.35f);
                SetTempStatusText(SportLoc.L("Top çaldın! Hücum sende!", "Stolen! Your possession!"), 1.3f);
            }
            else if (roll < stealChance + foulChance)
            {
                CallReachInFoul(foulTeam: 0, foulPlayerIdx: 0);
            }
            else
            {
                _stealRecoveryTimer = 0.30f;
                SetTempStatusText(SportLoc.L("Top çalma ıskalandı", "Steal missed"), 0.8f);
            }
            HudRevision++;
        }

        private void CallReachInFoul(int foulTeam, int foulPlayerIdx)
        {
            _box.ReachInFoulsCalled++;
            AddFoul(foulTeam, foulPlayerIdx);
            int teamFouls = foulTeam == 0 ? ++_goldQuarterFouls : ++_navyQuarterFouls;
            int fouledTeam = 1 - foulTeam;
            int fouledIdx = _handlerIdx;

            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);

            if (teamFouls >= TeamBonusFoulThreshold)
            {
                SetCallout(SportLoc.L("FAUL · BONUS 2 SERBEST ATIŞ!", "REACH-IN FOUL · BONUS 2 FTs!"), new Color(0.98f, 0.52f, 0.22f), 1.75f);
                BeginFreeThrows(fouledTeam, fouledIdx, shots: 2);
            }
            else
            {
                if (_shotClock < ShotClockOffReb) ResetShotClock(ShotClockOffReb);
                SetCallout(SportLoc.L($"FAUL ({teamFouls}/{TeamBonusFoulThreshold})", $"REACH-IN FOUL ({teamFouls}/{TeamBonusFoulThreshold})"), new Color(0.98f, 0.62f, 0.24f), 1.45f);
                BeginInbound(fouledTeam, fouledIdx, resetClock: false);
            }
        }

        private void LaunchPlayerJumpShot(float charge01, bool isTap)
        {
            Vector3 hoopPos = new Vector3(0f, RimY, RimZ);
            Vector3 flatPlayer = new Vector3(_playerLocalPos.x, 0f, _playerLocalPos.z);
            float distToRim = Vector3.Distance(flatPlayer, new Vector3(0f, 0f, RimZ));

            Vector3 toHoop = new Vector3(0f, 0f, RimZ) - flatPlayer;
            if (toHoop.sqrMagnitude > 0.01f)
            {
                _playerLocalRot = Quaternion.LookRotation(toHoop.normalized, Vector3.up);
                _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation * _playerLocalRot);
            }

            bool isThreePt = distToRim > ThreePtRadius;
            bool isDunk = distToRim <= BasketballTacticalAI.DunkLayupRadius;
            _pendingShotPoints = isThreePt ? 3 : 2;
            _pendingShotTeam = 0;
            _pendingShotShooterIdx = 0;

            Vector3 d0 = _navy != null && _navy.Length > 0 && _navy[0] != null ? _navy[0].transform.localPosition : new Vector3(99f, 0f, 99f);
            Vector3 d1 = _navy != null && _navy.Length > 1 && _navy[1] != null ? _navy[1].transform.localPosition : new Vector3(99f, 0f, 99f);
            float contest01 = BasketballTacticalAI.ComputeDefenderContest01(_playerLocalPos, new Vector3(0f, 0f, RimZ), d0, d1, out int closestDefIdx, out _);
            _lastShotContest01 = contest01;

            float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Basketball);
            float powerMul = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Basketball);
            float fatigue = BasketballTacticalAI.ComputeFatigue01(_goldStamina[0]);
            float drainMul = SportsCareerSimulation.GetStaminaDrainMultiplier();
            _goldStamina[0] = Mathf.Max(0f, _goldStamina[0] - (isDunk ? 9f : 6f) * drainMul);

            BasketballReleaseQuality release = BasketballTacticalAI.ClassifyRelease(
                charge01, isTap, isDunk, techBonus, contest01, fatigue, out _cachedSweetMin, out _cachedSweetMax);
            _lastShotGreenRelease = release == BasketballReleaseQuality.Green;
            if (_lastShotGreenRelease && !isDunk) _box.GreenReleases++;

            float makeChance = BasketballTacticalAI.EvaluatePlayerShotChance(
                distToRim, isThreePt, isDunk, contest01, release, fatigue, powerMul, techBonus);
            _shotWillScore = Random.value < makeChance;

            // Check for shooting foul on contested shot / drive
            float defFatigue = BasketballTacticalAI.ComputeFatigue01(_navyStamina[closestDefIdx]);
            float foulChance = BasketballTacticalAI.EvaluateShootingFoulChance(isDunk, contest01, defFatigue, _difficulty.AiStealAggression);
            _pendingShootingFoul = Random.value < foulChance;
            _pendingFoulDefIdx = closestDefIdx;

            _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
            _player.Humanoid?.PlaySportAnim(SportAnimKind.BasketballJumpShot, 0.74f);

            string contestTag = contest01 >= 0.65f
                ? SportLoc.L("AĞIR BASKI", "HEAVY CONTEST")
                : (contest01 >= 0.35f ? SportLoc.L("BASKILI", "CONTESTED") : SportLoc.L("BOŞ", "OPEN"));

            if (isDunk)
            {
                SetTrailColor(new Color(1.0f, 0.52f, 0.14f, 0.95f));
                _cameraRig?.AddShake(0.14f, 0.18f);
                SetCallout(SportLoc.L($"🔥 SMAÇ / TURNİKE ({contestTag})", $"🔥 DRIVE FINISH ({contestTag})"), new Color(1.0f, 0.78f, 0.18f), 1.3f);
            }
            else if (release == BasketballReleaseQuality.Green)
            {
                SetTrailColor(new Color(1.0f, 0.86f, 0.22f, 0.95f));
                SetCallout(SportLoc.L($"YEŞİL ZAMANLAMA! ({contestTag})", $"GREEN RELEASE! ({contestTag})"), new Color(0.26f, 0.96f, 0.50f), 1.25f);
            }
            else if (release == BasketballReleaseQuality.Overcharged)
            {
                SetTrailColor(new Color(0.96f, 0.32f, 0.22f, 0.85f));
                SetCallout(SportLoc.L("FAZLA SERT!", "OVERCHARGED!"), new Color(0.96f, 0.38f, 0.26f), 1.1f);
            }
            else
            {
                SetTrailColor(new Color(1.0f, 0.54f, 0.16f, 0.80f));
            }

            _phase = BasketballMatchPhase.ShotFlight;
            _releaseGatherStart = _playerLocalPos + _playerLocalRot * new Vector3(0.08f, 1.22f, 0.28f);
            _flightStart = _playerLocalPos + _playerLocalRot * new Vector3(0.06f, 2.18f, 0.20f);
            _flightEnd = _shotWillScore
                ? hoopPos
                : hoopPos + new Vector3(Random.Range(-0.38f, 0.38f), 0.12f, -0.28f);
            _flightDuration = Mathf.Clamp(0.66f + distToRim * 0.052f, 0.70f, 1.10f);
            _flightElapsed = 0f;
            _releaseDelayDuration = 0.22f;
            _releaseDelayTimer = 0.22f;
            _flightArcHeight = Mathf.Clamp(1.36f + distToRim * 0.13f + (_lastShotGreenRelease ? 0.20f : 0f), 1.46f, 2.55f);
            HudRevision++;
        }

        private void LaunchAiJumpShot(int team, int shooterIdx, ProceduralHumanoid shooter, Vector3 hoopPos, float dirZ)
        {
            Vector3 shooterPos = shooter.transform.localPosition;
            Vector3 toHoop = new Vector3(0f, 0f, dirZ * RimZ) - new Vector3(shooterPos.x, 0f, shooterPos.z);
            float distToRim = toHoop.magnitude;
            if (distToRim > 0.01f)
            {
                shooter.transform.localRotation = Quaternion.LookRotation(toHoop / distToRim, Vector3.up);
            }

            bool isThreePt = distToRim > ThreePtRadius;
            bool isDrive = distToRim <= BasketballTacticalAI.DunkLayupRadius;
            _pendingShotPoints = isThreePt ? 3 : 2;
            _pendingShotTeam = team;
            _pendingShotShooterIdx = shooterIdx;
            _lastShotGreenRelease = false;

            GetTeamPositions(1 - team, out Vector3 def0Pos, out Vector3 def1Pos);
            float contest01 = BasketballTacticalAI.ComputeDefenderContest01(shooterPos, new Vector3(0f, 0f, dirZ * RimZ), def0Pos, def1Pos, out int closestDefIdx, out _);
            _lastShotContest01 = contest01;

            float[] offStam = team == 0 ? _goldStamina : _navyStamina;
            float[] defStam = team == 0 ? _navyStamina : _goldStamina;
            float fatigue = BasketballTacticalAI.ComputeFatigue01(offStam[shooterIdx]);
            offStam[shooterIdx] = Mathf.Max(0f, offStam[shooterIdx] - 6f);

            float twoSkill = team == 1 ? _difficulty.AiTwoPtSkill : 0.56f;
            float threeSkill = team == 1 ? _difficulty.AiThreePtSkill : 0.38f;
            float makeChance = BasketballTacticalAI.EvaluateAiShotChance(distToRim, isThreePt, contest01, fatigue, twoSkill, threeSkill);
            _shotWillScore = Random.value < makeChance;

            float defFatigue = BasketballTacticalAI.ComputeFatigue01(defStam[closestDefIdx]);
            float defAgg = team == 0 ? _difficulty.AiStealAggression : 0.24f;
            float foulChance = _player != null
                ? BasketballTacticalAI.EvaluateShootingFoulChance(isDrive, contest01, defFatigue, defAgg)
                : 0f;
            _pendingShootingFoul = Random.value < foulChance;
            _pendingFoulDefIdx = closestDefIdx;

            shooter.PlaySportAnim(SportAnimKind.BasketballJumpShot, 0.72f);
            _phase = BasketballMatchPhase.ShotFlight;
            Quaternion sRot = shooter.transform.localRotation;
            _releaseGatherStart = shooterPos + sRot * new Vector3(0.08f, 1.20f, 0.26f);
            _flightStart = shooterPos + sRot * new Vector3(0.06f, 2.12f, 0.18f);
            _flightEnd = _shotWillScore
                ? hoopPos
                : hoopPos + new Vector3(Random.Range(-0.42f, 0.42f), 0.12f, -dirZ * 0.30f);
            _flightDuration = Mathf.Clamp(0.72f + distToRim * 0.048f, 0.74f, 1.08f);
            _flightElapsed = 0f;
            _releaseDelayDuration = 0.22f;
            _releaseDelayTimer = 0.22f;
            _flightArcHeight = Mathf.Clamp(1.45f + distToRim * 0.11f, 1.50f, 2.40f);
            HudRevision++;
        }

        private void BeginFreeThrows(int team, int shooterIdx, int shots)
        {
            _ftTeam = team;
            _ftShooterIdx = shooterIdx;
            _ftShotsRemaining = Mathf.Max(1, shots);
            _ftBallInFlight = false;
            _ftAutoTimer = (team == 0 && shooterIdx == 0 && _player != null) ? 4.0f : 0.75f;
            _isChargingShot = false;
            _shotCharge = 0f;
            _offenseTeam = team;
            _handlerIdx = shooterIdx;
            _phase = BasketballMatchPhase.FreeThrow;

            PositionForFreeThrow();
            HudRevision++;
        }

        private void PositionForFreeThrow()
        {
            float dirZ = _ftTeam == 0 ? 1f : -1f;
            Vector3 ftSpot = new Vector3(0f, 0f, dirZ * (RimZ - 4.10f));
            Quaternion faceRim = Quaternion.LookRotation(new Vector3(0f, 0f, dirZ), Vector3.up);

            // Place shooter at free-throw line, others along the key for potential rebound
            int mateIdx = 1 - _ftShooterIdx;
            Vector3 mateLane = new Vector3(-1.85f, 0f, dirZ * (RimZ - 2.95f));
            Vector3 defLane0 = new Vector3(1.75f, 0f, dirZ * (RimZ - 2.05f));
            Vector3 defLane1 = new Vector3(-1.75f, 0f, dirZ * (RimZ - 2.05f));

            SetPlayerCourtPos(_ftTeam, _ftShooterIdx, ftSpot, faceRim);
            SetPlayerCourtPos(_ftTeam, mateIdx, mateLane, faceRim);
            SetPlayerCourtPos(1 - _ftTeam, 0, defLane0, faceRim);
            SetPlayerCourtPos(1 - _ftTeam, 1, defLane1, faceRim);

            _ballPos = ftSpot + faceRim * new Vector3(0.18f, 1.12f, 0.34f);
        }

        private void LaunchPlayerFreeThrow(float charge01, bool isTap)
        {
            float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Basketball);
            float fatigue = BasketballTacticalAI.ComputeFatigue01(_goldStamina[0]);
            BasketballReleaseQuality rel = BasketballTacticalAI.ClassifyRelease(charge01, isTap, false, techBonus, 0f, fatigue, out _cachedSweetMin, out _cachedSweetMax);
            float chance = BasketballTacticalAI.EvaluatePlayerFreeThrowChance(rel, techBonus, fatigue);
            _ftShotWillScore = Random.value < chance;
            _lastShotGreenRelease = rel == BasketballReleaseQuality.Green;
            FireFreeThrowBall(_playerLocalPos, _playerLocalRot, 1f);
            _player.Humanoid?.PlaySportAnim(SportAnimKind.BasketballJumpShot, 0.62f);
        }

        private void LaunchAiFreeThrow()
        {
            float dirZ = _ftTeam == 0 ? 1f : -1f;
            ProceduralHumanoid[] squad = _ftTeam == 0 ? _gold : _navy;
            ProceduralHumanoid shooter = squad[_ftShooterIdx];
            float ftPct = _ftTeam == 1 ? _difficulty.AiFreeThrowPct : 0.76f;
            _ftShotWillScore = Random.value < ftPct;
            _lastShotGreenRelease = false;
            shooter?.PlaySportAnim(SportAnimKind.BasketballJumpShot, 0.62f);
            FireFreeThrowBall(shooter.transform.localPosition, shooter.transform.localRotation, dirZ);
        }

        private void FireFreeThrowBall(Vector3 shooterPos, Quaternion shooterRot, float dirZ)
        {
            Vector3 hoopPos = new Vector3(0f, RimY, dirZ * RimZ);
            _ftBallInFlight = true;
            _releaseGatherStart = shooterPos + shooterRot * new Vector3(0.08f, 1.24f, 0.24f);
            _flightStart = shooterPos + shooterRot * new Vector3(0.06f, 2.05f, 0.18f);
            _flightEnd = _ftShotWillScore
                ? hoopPos
                : hoopPos + new Vector3(Random.Range(-0.32f, 0.32f), 0.10f, -dirZ * 0.25f);
            _flightDuration = 0.80f;
            _flightElapsed = 0f;
            _releaseDelayDuration = 0.18f;
            _releaseDelayTimer = 0.18f;
            _flightArcHeight = 1.48f;
            SetTrailColor(new Color(0.95f, 0.84f, 0.26f, 0.85f));
        }

        private void BeginRebound(Vector3 rimPos, float dirZ, bool isLongMiss)
        {
            _phase = BasketballMatchPhase.Rebound;
            _playerReboundJumpPressed = false;

            float bounceDepth = isLongMiss ? Random.Range(2.1f, 3.8f) : Random.Range(1.0f, 2.4f);
            float bounceSide = Random.Range(-2.6f, 2.6f);
            _reboundSpot = new Vector3(
                Mathf.Clamp(bounceSide, -HalfW + 1.0f, HalfW - 1.0f),
                0f,
                Mathf.Clamp(dirZ * (RimZ - bounceDepth), -HalfL + 1.1f, HalfL - 1.1f));

            _flightStart = rimPos;
            _flightEnd = _reboundSpot + Vector3.up * 1.15f;
            _flightArcHeight = isLongMiss ? 1.45f : 1.05f;
            _flightDuration = isLongMiss ? 0.90f : 0.74f;
            _flightElapsed = 0f;
            HudRevision++;
        }

        private void ResolveReboundWinner(float dirZ)
        {
            Vector3 hoopPos = new Vector3(0f, 0f, dirZ * RimZ);
            GetTeamPositions(0, out Vector3 g0, out Vector3 g1);
            GetTeamPositions(1, out Vector3 n0, out Vector3 n1);

            float playerPower = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Basketball);
            bool goldIsDef = _offenseTeam == 1;
            bool navyIsDef = _offenseTeam == 0;

            float sG0 = BasketballTacticalAI.ComputeReboundScore(g0, _reboundSpot, hoopPos, goldIsDef, playerPower, _goldStamina[0] / 100f, _playerReboundJumpPressed ? 0.85f : 0.35f) + Random.Range(-0.45f, 0.45f);
            float sG1 = BasketballTacticalAI.ComputeReboundScore(g1, _reboundSpot, hoopPos, goldIsDef, 1.05f, _goldStamina[1] / 100f, 0.48f) + Random.Range(-0.45f, 0.45f);
            float sN0 = BasketballTacticalAI.ComputeReboundScore(n0, _reboundSpot, hoopPos, navyIsDef, 1.04f, _navyStamina[0] / 100f, _difficulty.AiReboundSkill) + Random.Range(-0.45f, 0.45f);
            float sN1 = BasketballTacticalAI.ComputeReboundScore(n1, _reboundSpot, hoopPos, navyIsDef, 1.04f, _navyStamina[1] / 100f, _difficulty.AiReboundSkill) + Random.Range(-0.45f, 0.45f);

            int winTeam = 0;
            int winIdx = 0;
            float best = sG0;
            if (sG1 > best) { best = sG1; winTeam = 0; winIdx = 1; }
            if (sN0 > best) { best = sN0; winTeam = 1; winIdx = 0; }
            if (sN1 > best) { winTeam = 1; winIdx = 1; }

            bool offensiveReb = winTeam == _offenseTeam;
            AddRebound(winTeam, winIdx, offensiveReb);

            _offenseTeam = winTeam;
            _handlerIdx = winIdx;
            _phase = BasketballMatchPhase.InPlay;
            _lastPasserTeam = -1;
            _aiDecisionTimer = Random.Range(_difficulty.AiDecisionMinSec, _difficulty.AiDecisionMaxSec);

            if (offensiveReb)
            {
                ResetShotClock(ShotClockOffReb);
                if (_player != null)
                {
                    string lbl = winTeam == 0
                        ? SportLoc.L("HÜCUM RİBAUNDU! (14sn)", "OFFENSIVE REBOUND! (14s)")
                        : SportLoc.L("RAKİP HÜCUM RİBAUNDU! (14sn)", "RIVAL OFF. REBOUND! (14s)");
                    SetCallout(lbl, winTeam == 0 ? new Color(0.32f, 0.96f, 0.64f) : new Color(0.96f, 0.56f, 0.28f), 1.35f);
                }
            }
            else
            {
                ResetShotClock(ShotClockFull);
                if (_player != null)
                {
                    string lbl = winTeam == 0
                        ? SportLoc.L("SAVUNMA RİBAUNDU!", "DEFENSIVE REBOUND!")
                        : SportLoc.L("RAKİP RİBAUNDU ALDI", "NAVY REBOUND");
                    SetCallout(lbl, winTeam == 0 ? new Color(0.38f, 0.88f, 1.0f) : new Color(0.82f, 0.68f, 0.44f), 1.20f);
                }
            }

            PlayBounce(0.38f, alwaysHear: _player != null);
            HudRevision++;
        }

        private void BeginInbound(int newOffenseTeam, int handlerIdx, bool resetClock)
        {
            _offenseTeam = newOffenseTeam;
            _handlerIdx = handlerIdx;
            _phase = BasketballMatchPhase.Inbound;
            _phaseTimer = 0.85f;
            _lastPasserTeam = -1;
            if (resetClock) ResetShotClock(ShotClockFull);

            _flightStart = _ballPos;
            Vector3 target = GetPlayerPos(newOffenseTeam, handlerIdx);
            _flightEnd = target + Vector3.up * 1.10f;
            _flightArcHeight = 0.55f;
            _flightDuration = 0.60f;
            _flightElapsed = 0f;
            HudRevision++;
        }

        private void ResetShotClock(float value)
        {
            _shotClock = value;
            if (_player != null) _box.ShotClockResets++;
        }

        private void HandleShotClockViolation()
        {
            if (_player != null)
            {
                if (_offenseTeam == 0) _box.GoldShotClockViolations++;
                else _box.NavyShotClockViolations++;
                AddTurnover(_offenseTeam, _handlerIdx);
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                SetCallout(SportLoc.L("⏱ 24 SANİYE İHLALİ!", "⏱ 24s SHOT CLOCK VIOLATION!"), new Color(0.98f, 0.36f, 0.28f), 1.75f);
                SetTempStatusText(SportLoc.L("24 saniye doldu · Top el değiştirdi!", "24s violation · Turnover!"), 1.6f);
            }

            _isChargingShot = false;
            _shotCharge = 0f;
            int nextOff = 1 - _offenseTeam;
            int nextHandler = (_player != null && nextOff == 0) ? 0 : 0;
            BeginInbound(nextOff, nextHandler, resetClock: true);
        }

        private void HandleQuarterExpired()
        {
            _isChargingShot = false;
            _shotCharge = 0f;

            // End of regulation (Q4) or Overtime (Q5+)
            if (_quarter >= 4 && _goldScore != _navyScore)
            {
                FinishMatch();
                return;
            }

            // Advance to next quarter or Overtime
            _quarter++;
            _box.QuartersPlayed = _quarter;
            _quarterClock = _quarter <= 4 ? QuarterDurationSec : OvertimeDurationSec;
            _shotClock = ShotClockFull;
            _goldQuarterFouls = 0;
            _navyQuarterFouls = 0;

            // Halftime (Q2->Q3) restores more stamina
            float stamGain = _quarter == 3 ? 55f : 28f;
            for (int i = 0; i < 2; i++)
            {
                _goldStamina[i] = Mathf.Min(100f, _goldStamina[i] + stamGain);
                _navyStamina[i] = Mathf.Min(100f, _navyStamina[i] + stamGain);
            }

            _phase = BasketballMatchPhase.QuarterBreak;
            _phaseTimer = 1.65f;
            if (_player != null)
            {
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                string banner = _quarter == 3
                    ? SportLoc.L("DEVRE ARASI · Q3 BAŞLIYOR!", "HALFTIME · Q3 STARTING!")
                    : (_quarter > 4
                        ? SportLoc.L("UZATMA (OT)!", "OVERTIME (OT)!")
                        : SportLoc.L($"Q{_quarter} BAŞLIYOR!", $"Q{_quarter} STARTING!"));
                SetCallout(banner, new Color(1.0f, 0.84f, 0.24f), 1.8f);
            }
            UpdateScoreboard(force: true);
            HudRevision++;
        }

        private void FinishMatch()
        {
            _matchOver = true;
            _phase = BasketballMatchPhase.FullTime;
            _quarterClock = 0f;
            _isChargingShot = false;
            _shotCharge = 0f;
            if (_ballTrail != null) _ballTrail.emitting = false;

            _box.QuartersPlayed = _quarter;
            _box.RecomputeOutcomeAndEfficiency();
            _goldScore = _box.GoldScore;
            _navyScore = _box.NavyScore;
            _playerWonMatch = _box.PlayerWon;

            UpdateScoreboard(force: true);

            if (_player != null && !_matchResultRecorded)
            {
                _matchResultRecorded = true;
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
                if (_playerWonMatch)
                {
                    GameFeelAudio.PlayMilestoneFanfare();
                    NeighborhoodReputation.AddReputation(25, LocalizationService.Tr("sports.basketball.win_toast", "Basketbol Maçı Kazanıldı!"));
                }

                SportsCareerSimulation.RecordBasketballMatchResult(ref _box);
                SportMatchEvents.NotifyMatchFinished("sport_basketball", _playerWonMatch);
                _boxOverlay.Show(_box, _difficulty, LocalizationService.IsEnglish);
            }
            HudRevision++;
        }

        private void Update()
        {
            if (_gold == null || _navy == null || _ball == null) return;
            if (_player != null && PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (_statusBannerTimer > 0f)
            {
                _statusBannerTimer -= dt;
                if (_statusBannerTimer <= 0f) HudRevision++;
            }
            if (_calloutTimer > 0f)
            {
                _calloutTimer -= dt;
                if (_calloutTimer <= 0f) HudRevision++;
            }
            if (_stealCooldown > 0f) _stealCooldown = Mathf.Max(0f, _stealCooldown - dt);
            if (_stealRecoveryTimer > 0f) _stealRecoveryTimer = Mathf.Max(0f, _stealRecoveryTimer - dt);

            UpdateShotCharge(dt);

            ClearHandPoses(_gold);
            ClearHandPoses(_navy);
            if (_player != null)
            {
                _player.Humanoid?.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
            }

            if (_matchOver)
            {
                IdleAll();
                if (_player != null) _player.Humanoid?.SetLocomotion(0f, true, 0f);
                UpdateBallTransform(dt);
                return;
            }

            // Live game clock ticks during player matches (unattended background NPCs loop endlessly)
            if (_player != null && _phase != BasketballMatchPhase.QuarterBreak && _phase != BasketballMatchPhase.FreeThrow && _phase != BasketballMatchPhase.FullTime)
            {
                _quarterClock -= dt;
                if (_quarterClock <= 0f && _phase != BasketballMatchPhase.ShotFlight)
                {
                    HandleQuarterExpired();
                    UpdateBallTransform(dt);
                    CheckHudStateChanged();
                    return;
                }
            }

            // Update player locomotion during live play & rebounds
            if (_player != null)
            {
                if (_phase == BasketballMatchPhase.InPlay || _phase == BasketballMatchPhase.PassFlight || _phase == BasketballMatchPhase.Rebound)
                {
                    UpdatePlayerOnCourt(dt);
                }
                else
                {
                    _player.Humanoid?.SetLocomotion(0f, true, 0f);
                    // Gentle stamina recovery during dead balls
                    float regenMul = SportsCareerSimulation.GetStaminaRegenMultiplier();
                    _goldStamina[0] = Mathf.Min(100f, _goldStamina[0] + 14f * regenMul * dt);
                }
            }

            // Recover NPC stamina gently when not sprinting
            RegenNpcStamina(dt);

            float dirZ = _offenseTeam == 0 ? 1f : -1f;
            Vector3 hoopPos = new Vector3(0f, RimY, dirZ * RimZ);

            switch (_phase)
            {
                case BasketballMatchPhase.InPlay:
                    UpdateInPlay(dt, dirZ, hoopPos);
                    break;
                case BasketballMatchPhase.PassFlight:
                    UpdatePassFlight(dt);
                    break;
                case BasketballMatchPhase.ShotFlight:
                    UpdateShotFlight(dt, dirZ, hoopPos);
                    break;
                case BasketballMatchPhase.Rebound:
                    UpdateRebound(dt, dirZ);
                    break;
                case BasketballMatchPhase.FreeThrow:
                    UpdateFreeThrow(dt);
                    break;
                case BasketballMatchPhase.Inbound:
                    UpdateInbound(dt);
                    break;
                case BasketballMatchPhase.QuarterBreak:
                    UpdateQuarterBreak(dt);
                    break;
            }

            UpdateBallTransform(dt);
            UpdateScoreboard(force: false);
            CheckHudStateChanged();
        }

        private void UpdateShotCharge(float dt)
        {
            if (!_isChargingShot) return;

            bool valid = PlayerHasBall || PlayerShootingFreeThrow;
            if (!valid || _matchOver)
            {
                _isChargingShot = false;
                HudRevision++;
                return;
            }

            _shotCharge += dt * 0.96f;
            if (_shotCharge >= 1.0f)
            {
                _shotCharge = 1.0f;
                _isChargingShot = false;
                if (PlayerShootingFreeThrow) LaunchPlayerFreeThrow(_shotCharge, isTap: false);
                else LaunchPlayerJumpShot(_shotCharge, isTap: false);
            }
        }

        private void UpdateInPlay(float dt, float dirZ, Vector3 hoopPos)
        {
            if (_ballTrail != null && _ballTrail.emitting) _ballTrail.emitting = false;

            // 24-second shot clock countdown
            _shotClock -= dt;
            if (_shotClock <= 0f)
            {
                HandleShotClockViolation();
                return;
            }

            // 7.1 Hz tactical AI decision tick
            _aiTickTimer -= dt;
            _aiScreenTimer -= dt;
            if (_aiScreenTimer <= 0f)
            {
                _aiScreenActive = !_aiScreenActive && Random.value < 0.45f;
                _aiScreenTimer = _aiScreenActive ? 2.4f : Random.Range(3.5f, 6.0f);
            }

            if (_aiTickTimer <= 0f)
            {
                _aiTickTimer = AiTickInterval;
                GetTeamPositions(_offenseTeam, out Vector3 o0, out Vector3 o1);
                GetTeamPositions(1 - _offenseTeam, out Vector3 d0, out Vector3 d1);
                float defTight = (_offenseTeam == 0 && _player != null) ? _difficulty.AiDefenseTightness : 0.62f;

                BasketballTacticalAI.UpdateTactics(
                    HalfW, HalfL, RimZ, dirZ, _handlerIdx,
                    o0, o1, d0, d1, defTight, _shotClock, _aiScreenActive,
                    _defMatchups, _offAiTargets, _offAiIntents, _defAiTargets, _defAiIntents,
                    ref _box.ScreenSwitches);
            }

            ProceduralHumanoid[] off = _offenseTeam == 0 ? _gold : _navy;
            ProceduralHumanoid[] def = _offenseTeam == 0 ? _navy : _gold;
            float[] offStam = _offenseTeam == 0 ? _goldStamina : _navyStamina;
            float[] defStam = _offenseTeam == 0 ? _navyStamina : _goldStamina;
            bool handlerIsPlayer = _player != null && _offenseTeam == 0 && _handlerIdx == 0;
            bool mateIsPlayer = _player != null && _offenseTeam == 0 && _handlerIdx == 1;
            int mateIdx = 1 - _handlerIdx;

            float aiOffSpd = (_offenseTeam == 1 && _player != null) ? _difficulty.AiMoveSpeed : 3.45f;
            float aiDefSpd = (_offenseTeam == 0 && _player != null) ? _difficulty.AiMoveSpeed : 3.35f;

            // Move offensive AI players
            if (!handlerIsPlayer && off[_handlerIdx] != null && off[_handlerIdx].gameObject.activeSelf)
            {
                float fMul = 1f - BasketballTacticalAI.ComputeFatigue01(offStam[_handlerIdx]) * 0.16f;
                MoveCourtPlayer(off[_handlerIdx], _offAiTargets[_handlerIdx], aiOffSpd * fMul, dt, hoopPos);
                offStam[_handlerIdx] = Mathf.Max(0f, offStam[_handlerIdx] - 5.5f * dt);
            }
            if (!mateIsPlayer && off[mateIdx] != null && off[mateIdx].gameObject.activeSelf)
            {
                float fMul = 1f - BasketballTacticalAI.ComputeFatigue01(offStam[mateIdx]) * 0.16f;
                Vector3 lookTarget = GetPlayerPos(_offenseTeam, _handlerIdx);
                MoveCourtPlayer(off[mateIdx], _offAiTargets[mateIdx], (aiOffSpd + 0.25f) * fMul, dt, lookTarget);
                offStam[mateIdx] = Mathf.Max(0f, offStam[mateIdx] - 4.0f * dt);
            }

            // Move defensive AI players (man-to-man with screen switch matchups)
            for (int d = 0; d < 2; d++)
            {
                bool defIsHuman = _player != null && _offenseTeam == 1 && d == 0;
                if (defIsHuman || def[d] == null || !def[d].gameObject.activeSelf) continue;
                int assignedOff = _defMatchups[d];
                Vector3 manPos = GetPlayerPos(_offenseTeam, assignedOff);
                float fMul = 1f - BasketballTacticalAI.ComputeFatigue01(defStam[d]) * 0.16f;
                MoveCourtPlayer(def[d], _defAiTargets[d], aiDefSpd * fMul, dt, manPos);
                defStam[d] = Mathf.Max(0f, defStam[d] - 4.5f * dt);
            }

            // Dribble bounce + right-hand IK
            Vector3 handlerPos = GetPlayerPos(_offenseTeam, _handlerIdx);
            Quaternion handlerRot = handlerIsPlayer ? _playerLocalRot : off[_handlerIdx].transform.localRotation;

            _dribbleCycle += dt * 4.2f;
            float bounceSin = Mathf.Abs(Mathf.Sin(_dribbleCycle * Mathf.PI));
            int tick = Mathf.FloorToInt(_dribbleCycle);
            if (tick != _lastBounceTick)
            {
                _lastBounceTick = tick;
                PlayBounce(0.28f, alwaysHear: _player != null);
            }

            Vector3 dribbleBase = handlerPos + handlerRot * new Vector3(0.32f, 0f, 0.36f);
            _ballPos = new Vector3(dribbleBase.x, BallRadius + bounceSin * 0.88f, dribbleBase.z);
            float palmY = Mathf.Max(0.84f, _ballPos.y + BallRadius + 0.015f);
            Vector3 handWorld = transform.TransformPoint(new Vector3(dribbleBase.x, palmY, dribbleBase.z));
            ProceduralHumanoid activeHum = handlerIsPlayer ? _player.Humanoid : off[_handlerIdx];
            activeHum?.SetDualHandAction(true, Vector3.zero, handWorld, 0f, 0.92f, 6f, 8f, 0f);

            // AI defender occasional steal attempt (with reach-in foul risk!)
            _aiStealCheckCooldown -= dt;
            if (_player != null && _aiStealCheckCooldown <= 0f)
            {
                _aiStealCheckCooldown = 1.15f;
                TryAiDefStealCheck(handlerPos, handlerRot);
                if (_phase != BasketballMatchPhase.InPlay) return;
            }

            // AI ball-handler decision: pass to open man vs shoot (2pt/3pt)
            if (!handlerIsPlayer)
            {
                _aiDecisionTimer -= dt;
                if (_aiDecisionTimer <= 0f || _shotClock <= 2.4f)
                {
                    GetTeamPositions(1 - _offenseTeam, out Vector3 d0, out Vector3 d1);
                    float handlerContest = BasketballTacticalAI.ComputeDefenderContest01(handlerPos, new Vector3(0f, 0f, dirZ * RimZ), d0, d1, out _, out _);
                    Vector3 matePos = GetPlayerPos(_offenseTeam, mateIdx);
                    float mateContest = BasketballTacticalAI.ComputeDefenderContest01(matePos, new Vector3(0f, 0f, dirZ * RimZ), d0, d1, out _, out _);
                    float mateDist = Vector2.Distance(new Vector2(matePos.x, matePos.z), new Vector2(0f, dirZ * RimZ));

                    bool passToMate = BasketballTacticalAI.ShouldAiPassToOpenMate(handlerContest, mateContest, mateDist, mateIsPlayer, _shotClock);
                    if (passToMate)
                    {
                        StartPass(_offenseTeam, _handlerIdx, mateIdx);
                    }
                    else
                    {
                        LaunchAiJumpShot(_offenseTeam, _handlerIdx, off[_handlerIdx], hoopPos, dirZ);
                    }
                }
            }
        }

        private void TryAiDefStealCheck(Vector3 handlerPos, Quaternion handlerRot)
        {
            int defTeam = 1 - _offenseTeam;
            ProceduralHumanoid[] defs = defTeam == 0 ? _gold : _navy;
            float[] defStam = defTeam == 0 ? _goldStamina : _navyStamina;

            for (int d = 0; d < 2; d++)
            {
                if (_player != null && defTeam == 0 && d == 0) continue; // Human controls own steals
                if (defs[d] == null || !defs[d].gameObject.activeSelf) continue;

                Vector3 dPos = defs[d].transform.localPosition;
                float dist = Vector2.Distance(new Vector2(dPos.x, dPos.z), new Vector2(handlerPos.x, handlerPos.z));
                if (dist > 1.55f) continue;

                float agg = defTeam == 1 ? _difficulty.AiStealAggression : 0.16f;
                if (Random.value > agg * 0.45f) continue;

                defs[d].PlaySportAnim(SportAnimKind.SoccerSteal, 0.38f);
                float fatigue = BasketballTacticalAI.ComputeFatigue01(defStam[d]);
                BasketballTacticalAI.EvaluateStealAttempt(
                    dPos, handlerPos, handlerRot * Vector3.forward,
                    1.05f, 0.06f, fatigue, 0.4f,
                    out float stealChance, out float foulChance);

                float roll = Random.value;
                if (roll < stealChance * 0.65f)
                {
                    AddSteal(defTeam, d);
                    AddTurnover(_offenseTeam, _handlerIdx);
                    _offenseTeam = defTeam;
                    _handlerIdx = d;
                    _lastPasserTeam = -1;
                    ResetShotClock(ShotClockFull);
                    PlayBounce(0.42f, alwaysHear: true);
                    SetCallout(defTeam == 0 ? SportLoc.L("TAKIM ARKADAŞIN TOP ÇALDI!", "TEAMMATE STEAL!") : SportLoc.L("TOP ÇALINDI!", "STOLEN BY NAVY!"),
                        defTeam == 0 ? new Color(0.28f, 0.96f, 0.56f) : new Color(0.96f, 0.42f, 0.32f), 1.3f);
                    return;
                }
                else if (roll < stealChance * 0.65f + foulChance * 0.70f)
                {
                    CallReachInFoul(defTeam, d);
                    return;
                }
            }
        }

        private void UpdatePassFlight(float dt)
        {
            _shotClock -= dt;
            if (_shotClock <= 0f)
            {
                HandleShotClockViolation();
                return;
            }

            IdleAllNpcs();
            if (_releaseDelayTimer > 0f)
            {
                _releaseDelayTimer -= dt;
                float gT = _releaseDelayDuration > 0.001f ? 1f - Mathf.Clamp01(_releaseDelayTimer / _releaseDelayDuration) : 1f;
                _ballPos = Vector3.Lerp(_releaseGatherStart, _flightStart, Mathf.SmoothStep(0f, 1f, gT));
                if (_releaseDelayTimer <= 0f) PlayBounce(0.34f, alwaysHear: _player != null);
            }
            else
            {
                _flightElapsed += dt;
                float u = Mathf.Clamp01(_flightElapsed / _flightDuration);
                _ballPos = ParabolicLerp(_flightStart, _flightEnd, u, _flightArcHeight);
                if (u >= 1f)
                {
                    _handlerIdx = 1 - _handlerIdx;
                    _phase = BasketballMatchPhase.InPlay;
                    _aiDecisionTimer = Random.Range(_difficulty.AiDecisionMinSec * 0.8f, _difficulty.AiDecisionMaxSec * 0.9f);
                    HudRevision++;
                }
            }
        }

        private void UpdateShotFlight(float dt, float dirZ, Vector3 hoopPos)
        {
            IdleAllNpcs();
            if (_releaseDelayTimer > 0f)
            {
                _releaseDelayTimer -= dt;
                float gT = _releaseDelayDuration > 0.001f ? 1f - Mathf.Clamp01(_releaseDelayTimer / _releaseDelayDuration) : 1f;
                _ballPos = Vector3.Lerp(_releaseGatherStart, _flightStart, Mathf.SmoothStep(0f, 1f, gT));
                if (_releaseDelayTimer <= 0f)
                {
                    PlayBounce(0.40f, alwaysHear: _player != null);
                    if (_ballTrail != null) _ballTrail.emitting = true;
                }
                return;
            }

            _flightElapsed += dt;
            float u = Mathf.Clamp01(_flightElapsed / _flightDuration);
            _ballPos = ParabolicLerp(_flightStart, _flightEnd, u, _flightArcHeight);
            if (u < 1f) return;

            if (_ballTrail != null) _ballTrail.emitting = false;
            Vector3 hoopWorld = transform.TransformPoint(hoopPos);
            bool shooterIsHuman = _player != null && _pendingShotTeam == 0 && _pendingShotShooterIdx == 0;

            if (_shotWillScore)
            {
                int pts = _pendingShotPoints;
                RecordFieldGoal(_pendingShotTeam, _pendingShotShooterIdx, isThreePt: pts == 3, made: true);

                // Credit assist if shooter caught a pass from teammate within 4.2s
                if (_lastPasserTeam == _pendingShotTeam && _lastPasserIdx != _pendingShotShooterIdx && (Time.time - _lastPassTime) <= 4.2f)
                {
                    AddAssist(_lastPasserTeam, _lastPasserIdx);
                }
                _lastPasserTeam = -1;

                ProceduralHumanoid shooterHum = shooterIsHuman ? _player.Humanoid : (_pendingShotTeam == 0 ? _gold : _navy)[_pendingShotShooterIdx];
                shooterHum?.PlaySportAnim(SportAnimKind.VictoryJump, 0.60f);

                if (_player != null || IsPlayerNear(26f))
                {
                    SportsArenaAtmosphere.PlayBasketballSwish(pts == 3 ? 0.66f : 0.54f);
                    SportsArenaAtmosphere.PulseNearestNet(hoopWorld, maxDist: 3.5f);
                    SportsArenaAtmosphere.CelebrateEvent(transform.position, "basketball", _pendingShotTeam == 0, bigPlay: pts == 3 || _lastShotGreenRelease);
                    GameFeelAudio.SpawnBurst(
                        hoopWorld,
                        _pendingShotTeam == 0 ? new Color(1.0f, 0.80f, 0.20f) : new Color(0.28f, 0.56f, 0.96f),
                        count: pts == 3 ? 16 : 10, spread: 0.54f);
                }

                if (_player != null && _pendingShotTeam == 0)
                {
                    GameFeelAudio.PlayCrowdCheer(bigCheer: pts == 3 || _lastShotGreenRelease);
                    _cameraRig?.AddShake(pts == 3 ? 0.14f : 0.08f, 0.16f);
                    string swishTag = _pendingShootingFoul
                        ? SportLoc.L($"AND-1! +{pts} + FAUL!", $"AND-1! +{pts} + FOUL!")
                        : (_lastShotGreenRelease
                            ? SportLoc.L($"DELİKSİZ! +{pts}", $"SWISH! +{pts}")
                            : (pts == 3 ? SportLoc.L("ÜÇLÜK! +3", "3-POINTER! +3") : SportLoc.L("BASKET! +2", "BUCKET! +2")));
                    SetCallout(swishTag, new Color(1.0f, 0.86f, 0.22f), 1.55f);
                    VisualEffectsManager.SpawnFloatingText(hoopWorld + Vector3.up * 0.45f, swishTag, new Color(1.0f, 0.88f, 0.22f), scale: 1.05f, duration: 1.0f);
                }

                // Check quarter expiration on buzzer-beater
                if (_player != null && _quarterClock <= 0f)
                {
                    HandleQuarterExpired();
                    return;
                }

                if (_pendingShootingFoul && _player != null)
                {
                    _box.ShootingFoulsCalled++;
                    int defTeam = 1 - _pendingShotTeam;
                    AddFoul(defTeam, _pendingFoulDefIdx);
                    if (defTeam == 0) _goldQuarterFouls++; else _navyQuarterFouls++;
                    GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                    BeginFreeThrows(_pendingShotTeam, _pendingShotShooterIdx, shots: 1);
                }
                else
                {
                    int nextOff = 1 - _pendingShotTeam;
                    BeginInbound(nextOff, handlerIdx: 0, resetClock: true);
                }
            }
            else
            {
                if (_player != null || IsPlayerNear(26f))
                {
                    SportsArenaAtmosphere.PlayBasketballRimClank(0.56f);
                    GameFeelAudio.SpawnBurst(hoopWorld, new Color(1.0f, 0.56f, 0.20f), count: 6, spread: 0.30f);
                }

                if (_pendingShootingFoul && _player != null)
                {
                    // Real FIBA/NBA rule: missed shot on a shooting foul does NOT count as a FGA
                    _box.ShootingFoulsCalled++;
                    int defTeam = 1 - _pendingShotTeam;
                    AddFoul(defTeam, _pendingFoulDefIdx);
                    if (defTeam == 0) _goldQuarterFouls++; else _navyQuarterFouls++;
                    GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                    SetCallout(
                        SportLoc.L($"ŞUT FAULÜ! {_pendingShotPoints} SERBEST ATIŞ", $"SHOOTING FOUL! {_pendingShotPoints} FREE THROWS"),
                        new Color(0.98f, 0.72f, 0.22f), 1.65f);
                    BeginFreeThrows(_pendingShotTeam, _pendingShotShooterIdx, shots: _pendingShotPoints);
                }
                else
                {
                    RecordFieldGoal(_pendingShotTeam, _pendingShotShooterIdx, isThreePt: _pendingShotPoints == 3, made: false);
                    if (_player != null && _pendingShotTeam == 0)
                    {
                        SetCallout(SportLoc.L("ÇEMBERDEN DÖNDÜ · RİBAUND!", "OFF THE RIM · REBOUND!"), new Color(0.96f, 0.48f, 0.28f), 1.2f);
                    }
                    if (_player != null && _quarterClock <= 0f)
                    {
                        HandleQuarterExpired();
                        return;
                    }
                    BeginRebound(hoopPos, dirZ, isLongMiss: _pendingShotPoints == 3);
                }
            }
        }

        private void UpdateRebound(float dt, float dirZ)
        {
            _flightElapsed += dt;
            float u = Mathf.Clamp01(_flightElapsed / _flightDuration);
            _ballPos = ParabolicLerp(_flightStart, _flightEnd, u, _flightArcHeight);

            // All AI players crash the boards toward _reboundSpot!
            for (int i = 0; i < 2; i++)
            {
                if (!(_player != null && i == 0) && _gold[i] != null && _gold[i].gameObject.activeSelf)
                {
                    MoveCourtPlayer(_gold[i], _reboundSpot, 3.75f, dt, _reboundSpot);
                }
                if (_navy[i] != null && _navy[i].gameObject.activeSelf)
                {
                    MoveCourtPlayer(_navy[i], _reboundSpot, _difficulty.AiMoveSpeed + 0.35f, dt, _reboundSpot);
                }
            }

            if (u >= 1f)
            {
                ResolveReboundWinner(dirZ);
            }
        }

        private void UpdateFreeThrow(float dt)
        {
            IdleAllNpcs();
            float dirZ = _ftTeam == 0 ? 1f : -1f;
            Vector3 hoopPos = new Vector3(0f, RimY, dirZ * RimZ);

            if (!_ftBallInFlight)
            {
                _ftAutoTimer -= dt;
                if (_ftAutoTimer <= 0f)
                {
                    if (PlayerShootingFreeThrow)
                    {
                        _isChargingShot = false;
                        LaunchPlayerFreeThrow(0.72f, isTap: true);
                    }
                    else
                    {
                        LaunchAiFreeThrow();
                    }
                }
                return;
            }

            if (_releaseDelayTimer > 0f)
            {
                _releaseDelayTimer -= dt;
                float gT = _releaseDelayDuration > 0.001f ? 1f - Mathf.Clamp01(_releaseDelayTimer / _releaseDelayDuration) : 1f;
                _ballPos = Vector3.Lerp(_releaseGatherStart, _flightStart, Mathf.SmoothStep(0f, 1f, gT));
                if (_releaseDelayTimer <= 0f)
                {
                    PlayBounce(0.36f, alwaysHear: _player != null);
                    if (_ballTrail != null) _ballTrail.emitting = true;
                }
                return;
            }

            _flightElapsed += dt;
            float u = Mathf.Clamp01(_flightElapsed / _flightDuration);
            _ballPos = ParabolicLerp(_flightStart, _flightEnd, u, _flightArcHeight);
            if (u < 1f) return;

            if (_ballTrail != null) _ballTrail.emitting = false;
            Vector3 hoopWorld = transform.TransformPoint(hoopPos);
            RecordFreeThrow(_ftTeam, _ftShooterIdx, _ftShotWillScore);
            _ftShotsRemaining--;
            _ftBallInFlight = false;

            if (_ftShotWillScore)
            {
                SportsArenaAtmosphere.PlayBasketballSwish(0.56f);
                SportsArenaAtmosphere.PulseNearestNet(hoopWorld, maxDist: 3.5f);
                if (_player != null)
                {
                    SetCallout(SportLoc.L("SERBEST ATIŞ İSABETLİ! +1", "FREE THROW GOOD! +1"), new Color(0.32f, 0.94f, 0.56f), 1.15f);
                }
            }
            else
            {
                SportsArenaAtmosphere.PlayBasketballRimClank(0.54f);
                if (_player != null)
                {
                    SetCallout(SportLoc.L("SERBEST ATIŞ KAÇTI!", "FREE THROW MISSED!"), new Color(0.96f, 0.44f, 0.30f), 1.1f);
                }
            }

            if (_ftShotsRemaining > 0)
            {
                _ftAutoTimer = (_ftTeam == 0 && _ftShooterIdx == 0 && _player != null) ? 4.0f : 0.72f;
                PositionForFreeThrow();
                HudRevision++;
            }
            else if (_ftShotWillScore)
            {
                BeginInbound(1 - _ftTeam, handlerIdx: 0, resetClock: true);
            }
            else
            {
                // Missed final free throw is live for rebound!
                BeginRebound(hoopPos, dirZ, isLongMiss: false);
            }
        }

        private void UpdateInbound(float dt)
        {
            _flightElapsed += dt;
            float u = Mathf.Clamp01(_flightElapsed / Mathf.Max(0.05f, _flightDuration));
            _ballPos = ParabolicLerp(_flightStart, _flightEnd, u, _flightArcHeight);
            IdleAllNpcs();
            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                _phase = BasketballMatchPhase.InPlay;
                _aiDecisionTimer = Random.Range(_difficulty.AiDecisionMinSec, _difficulty.AiDecisionMaxSec);
                HudRevision++;
            }
        }

        private void UpdateQuarterBreak(float dt)
        {
            IdleAllNpcs();
            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                int nextOff = _possessionArrowTeam;
                _possessionArrowTeam = 1 - _possessionArrowTeam;
                ResetCourtPositions(nextOff);
                ResetShotClock(ShotClockFull);
                HudRevision++;
            }
        }

        private void UpdatePlayerOnCourt(float dt)
        {
            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            bool sprinting = InputHub.Instance != null && InputHub.Instance.SprintHeld;
            bool isMoving = move.sqrMagnitude > 0.08f;

            bool canSprint = sprinting && _goldStamina[0] > 4f && !_isChargingShot && _stealRecoveryTimer <= 0f;
            if (canSprint && isMoving)
            {
                float drainMul = SportsCareerSimulation.GetStaminaDrainMultiplier();
                _goldStamina[0] = Mathf.Max(0f, _goldStamina[0] - 20f * drainMul * dt);
            }
            else
            {
                float regenMul = SportsCareerSimulation.GetStaminaRegenMultiplier();
                _goldStamina[0] = Mathf.Min(100f, _goldStamina[0] + (isMoving ? 10f : 22f) * regenMul * dt);
            }

            float fatigue = BasketballTacticalAI.ComputeFatigue01(_goldStamina[0]);
            float speedMul = SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Basketball);
            float maxSpd = (canSprint ? 5.65f : 4.35f) * speedMul * (1f - fatigue * 0.18f);
            if (_isChargingShot) maxSpd *= 0.55f;
            if (_stealRecoveryTimer > 0f) maxSpd *= 0.45f;

            Vector3 localDir = new Vector3(move.x, 0f, move.y);
            float mag = Mathf.Clamp01(localDir.magnitude);
            float speed = mag > 0.08f ? mag * maxSpd : 0f;
            Vector3 worldDir = _player.transform.forward;

            if (speed > 0.05f)
            {
                localDir.Normalize();
                Vector3 prevLocalPos = _playerLocalPos;
                _playerLocalPos += localDir * (speed * dt);
                _playerLocalPos.x = Mathf.Clamp(_playerLocalPos.x, -HalfW + 0.65f, HalfW - 0.65f);
                _playerLocalPos.z = Mathf.Clamp(_playerLocalPos.z, -HalfL + 0.85f, HalfL - 0.85f);
                Vector3 actualMove = _playerLocalPos - prevLocalPos;
                speed = Mathf.Min(speed, actualMove.magnitude / Mathf.Max(0.0001f, dt));
                worldDir = actualMove.sqrMagnitude > 1e-6f ? transform.TransformDirection(actualMove.normalized) : transform.TransformDirection(localDir);
            }

            Vector3 rimLocal = new Vector3(0f, 0f, RimZ);
            Vector3 toRim = rimLocal - _playerLocalPos;
            toRim.y = 0f;
            bool runningAwayFromRim = speed > 2.4f && toRim.sqrMagnitude > 0.01f && Vector3.Dot(localDir, toRim.normalized) < -0.3f;
            Vector3 facePoint = PlayerHasBall && !runningAwayFromRim
                ? rimLocal
                : (speed > 0.2f ? _playerLocalPos + localDir * 2f : _ballPos);
            Vector3 look = facePoint - _playerLocalPos;
            look.y = 0f;
            if (look.sqrMagnitude > 0.02f)
            {
                _playerLocalRot = Quaternion.Slerp(_playerLocalRot, Quaternion.LookRotation(look.normalized, Vector3.up), 1f - Mathf.Exp(-10f * dt));
            }

            _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation * _playerLocalRot);
            _player.Humanoid?.SetLocomotion(speed, true, 0f, worldDir, sampleGround: false);
            _player.Humanoid?.SetLookAtPoint(true, _ball.position);
        }

        private void RegenNpcStamina(float dt)
        {
            if (_phase != BasketballMatchPhase.InPlay)
            {
                _goldStamina[1] = Mathf.Min(100f, _goldStamina[1] + 12f * dt);
                _navyStamina[0] = Mathf.Min(100f, _navyStamina[0] + 12f * dt);
                _navyStamina[1] = Mathf.Min(100f, _navyStamina[1] + 12f * dt);
            }
            else
            {
                _goldStamina[1] = Mathf.Min(100f, _goldStamina[1] + 2.5f * dt);
                _navyStamina[0] = Mathf.Min(100f, _navyStamina[0] + 2.5f * dt);
                _navyStamina[1] = Mathf.Min(100f, _navyStamina[1] + 2.5f * dt);
            }
        }

        // =====================================================================
        // BOX SCORE ATTRIBUTION HELPERS (Guarantees Box Score Sums == Score)
        // =====================================================================
        private ref BasketballPlayerLine GetLineRef(int team, int idx)
        {
            if (team == 0)
            {
                if (idx == 0) return ref _box.PlayerLine;
                return ref _box.GoldMateLine;
            }
            if (idx == 0) return ref _box.Navy0Line;
            return ref _box.Navy1Line;
        }

        private void RecordFieldGoal(int team, int idx, bool isThreePt, bool made)
        {
            ref BasketballPlayerLine line = ref GetLineRef(team, idx);
            if (isThreePt)
            {
                line.ThreePa++;
                if (made) line.ThreePm++;
            }
            else
            {
                line.TwoPa++;
                if (made) line.TwoPm++;
            }
            SyncScoresFromBox();
        }

        private void RecordFreeThrow(int team, int idx, bool made)
        {
            ref BasketballPlayerLine line = ref GetLineRef(team, idx);
            line.Fta++;
            if (made) line.Ftm++;
            SyncScoresFromBox();
        }

        private void AddRebound(int team, int idx, bool offensive)
        {
            ref BasketballPlayerLine line = ref GetLineRef(team, idx);
            if (offensive) line.OffRebounds++;
            else line.DefRebounds++;
        }

        private void AddAssist(int team, int idx) => GetLineRef(team, idx).Assists++;
        private void AddSteal(int team, int idx) => GetLineRef(team, idx).Steals++;
        private void AddFoul(int team, int idx) => GetLineRef(team, idx).Fouls++;
        private void AddTurnover(int team, int idx) => GetLineRef(team, idx).Turnovers++;

        private void SyncScoresFromBox()
        {
            _goldScore = _box.GoldBoxPoints;
            _navyScore = _box.NavyBoxPoints;
            _box.GoldScore = _goldScore;
            _box.NavyScore = _navyScore;
            UpdateScoreboard(force: true);
        }

        // =====================================================================
        // COURT POSITION & VISUAL HELPERS
        // =====================================================================
        private Vector3 GetPlayerPos(int team, int idx)
        {
            if (_player != null && team == 0 && idx == 0) return _playerLocalPos;
            ProceduralHumanoid[] squad = team == 0 ? _gold : _navy;
            return squad != null && idx < squad.Length && squad[idx] != null ? squad[idx].transform.localPosition : Vector3.zero;
        }

        private void GetTeamPositions(int team, out Vector3 p0, out Vector3 p1)
        {
            p0 = GetPlayerPos(team, 0);
            p1 = GetPlayerPos(team, 1);
        }

        private void SetPlayerCourtPos(int team, int idx, Vector3 localPos, Quaternion localRot)
        {
            if (_player != null && team == 0 && idx == 0)
            {
                _playerLocalPos = localPos;
                _playerLocalRot = localRot;
                _player.TeleportTo(transform.TransformPoint(localPos), transform.rotation * localRot);
                return;
            }
            ProceduralHumanoid[] squad = team == 0 ? _gold : _navy;
            if (squad != null && idx < squad.Length && squad[idx] != null)
            {
                squad[idx].transform.localPosition = localPos;
                squad[idx].transform.localRotation = localRot;
                squad[idx].SportCourtVelocity = Vector3.zero;
            }
        }

        private void CheckHudStateChanged()
        {
            if (_player == null) return;
            // Refresh HUD at most 4 Hz for clocks, or immediately on phase/possession/zone change
            int clockBucket = Mathf.FloorToInt(_quarterClock * 4f);
            int scBucket = Mathf.CeilToInt(_shotClock);
            int hash = _offenseTeam * 100000 + _handlerIdx * 10000 + ((int)_phase) * 1000
                + (PlayerInThreePointZone ? 500 : 0) + _goldScore * 7 + _navyScore * 13
                + clockBucket * 31 + scBucket * 3 + _quarter * 97;
            if (hash != _lastHudHash)
            {
                _lastHudHash = hash;
                HudRevision++;
            }
        }

        private void UpdateBallTransform(float dt)
        {
            _ball.localPosition = _ballPos;
            if (_phase == BasketballMatchPhase.ShotFlight || (_phase == BasketballMatchPhase.FreeThrow && _ftBallInFlight))
            {
                Vector3 spinAxis = _offenseTeam == 0 ? Vector3.left : Vector3.right;
                _ball.Rotate(spinAxis * (dt * 320f), Space.World);
            }
            else if (_phase == BasketballMatchPhase.PassFlight || _phase == BasketballMatchPhase.Rebound)
            {
                _ball.Rotate(Vector3.right * (dt * 180f), Space.World);
            }
            if (_ballShadow != null)
            {
                _ballShadow.localPosition = new Vector3(_ballPos.x, 0.024f, _ballPos.z);
                float s = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(_ballPos.y / 4.2f));
                _ballShadow.localScale = Vector3.one * s;
            }
        }

        private void ClearHandPoses(ProceduralHumanoid[] team)
        {
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] != null && team[i].gameObject.activeSelf)
                {
                    team[i].SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
                }
            }
        }

        private void IdleAll()
        {
            IdleAllNpcs();
        }

        private void IdleAllNpcs()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_gold[i] != null && _gold[i].gameObject.activeSelf)
                {
                    _gold[i].SportCourtVelocity = Vector3.zero;
                    _gold[i].SetLocomotion(0f, true, 0f, _gold[i].transform.forward, sampleGround: false);
                }
                if (_navy[i] != null && _navy[i].gameObject.activeSelf)
                {
                    _navy[i].SportCourtVelocity = Vector3.zero;
                    _navy[i].SetLocomotion(0f, true, 0f, _navy[i].transform.forward, sampleGround: false);
                }
            }
        }

        private void MoveCourtPlayer(ProceduralHumanoid hum, Vector3 localTarget, float maxSpeed, float dt, Vector3 faceTarget)
        {
            localTarget.x = Mathf.Clamp(localTarget.x, -HalfW + 0.8f, HalfW - 0.8f);
            localTarget.z = Mathf.Clamp(localTarget.z, -HalfL + 0.9f, HalfL - 0.9f);
            Vector3 pos = hum.SteerCourtMove(hum.transform.localPosition, localTarget, maxSpeed, 4.2f, dt,
                out float spd, out Vector3 moveDir);
            Vector3 wDir = hum.transform.forward;
            if (spd > 0.01f)
            {
                hum.transform.localPosition = pos;
                wDir = transform.TransformDirection(moveDir);
            }

            Vector3 look = faceTarget - pos;
            look.y = 0f;
            if (spd > 2.2f && look.sqrMagnitude > 0.01f && Vector3.Dot(moveDir, look.normalized) < -0.35f)
            {
                look = moveDir;
            }
            if (look.sqrMagnitude > 0.01f)
            {
                hum.transform.localRotation = Quaternion.Slerp(
                    hum.transform.localRotation,
                    Quaternion.LookRotation(look.normalized, Vector3.up),
                    1f - Mathf.Exp(-10f * dt));
            }
            hum.SetLocomotion(spd, true, 0f, wDir, sampleGround: false);
            if (_ball != null) hum.SetLookAtPoint(true, _ball.position);
        }

        private static Vector3 ParabolicLerp(Vector3 a, Vector3 b, float u, float extraArc)
        {
            Vector3 p = Vector3.Lerp(a, b, u);
            p.y += 4f * extraArc * u * (1f - u);
            return p;
        }

        private static readonly string[] QuarterLabels = { "Q1", "Q2", "Q3", "Q4", "OT1", "OT2", "OT3", "OT4" };
        private readonly StringBuilder _scoreboardSb = new StringBuilder(96);
        private bool _scoreboardDeferred;

        private void UpdateScoreboard(bool force)
        {
            if (_scoreboard == null) return;
            // Skip 3D TextMesh string formatting while the player is away from the ambient court;
            // flush immediately once the player walks within viewing range or joins the match.
            if (_player == null && !IsPlayerNear(45f))
            {
                _scoreboardDeferred = true;
                return;
            }
            if (_scoreboardDeferred)
            {
                force = true;
                _scoreboardDeferred = false;
            }

            bool isEn = LocalizationService.IsEnglish;
            int sec = Mathf.CeilToInt(Mathf.Max(0f, _quarterClock));
            int sc = Mathf.CeilToInt(Mathf.Max(0f, _shotClock));
            int hash = ((_goldScore * 10000 + _navyScore * 100 + _quarter * 10 + sec * 3 + sc) << 1) | (isEn ? 1 : 0);
            if (!force && hash == _lastScoreboardHash) return;
            _lastScoreboardHash = hash;

            int mm = sec / 60;
            int ss = sec % 60;
            _scoreboardSb.Length = 0;
            _scoreboardSb.Append(isEn ? "HAMIDIYE BASKETBALL · " : "HAMİDİYE BASKETBOL · ");
            if (_quarter >= 1 && _quarter <= QuarterLabels.Length)
            {
                _scoreboardSb.Append(QuarterLabels[_quarter - 1]);
            }
            else if (_quarter <= 4)
            {
                _scoreboardSb.Append('Q');
                AppendIntNoAlloc(_scoreboardSb, _quarter);
            }
            else
            {
                _scoreboardSb.Append("OT");
                AppendIntNoAlloc(_scoreboardSb, _quarter - 4);
            }
            _scoreboardSb.Append(' ');
            AppendIntNoAlloc(_scoreboardSb, mm);
            _scoreboardSb.Append(':');
            AppendTwoDigitsNoAlloc(_scoreboardSb, ss);
            _scoreboardSb.Append(" · 24s:");
            AppendTwoDigitsNoAlloc(_scoreboardSb, sc);
            _scoreboardSb.Append(isEn ? "\nGOLD " : "\nSARI ");
            AppendIntNoAlloc(_scoreboardSb, _goldScore);
            _scoreboardSb.Append(" - ");
            AppendIntNoAlloc(_scoreboardSb, _navyScore);
            _scoreboardSb.Append(isEn ? " NAVY" : " LACİVERT");
            _scoreboard.text = _scoreboardSb.ToString();
        }

        private static void AppendTwoDigitsNoAlloc(StringBuilder sb, int value)
        {
            if (value < 0) value = 0;
            if (value < 10) sb.Append('0');
            AppendIntNoAlloc(sb, value);
        }

        private static void AppendIntNoAlloc(StringBuilder sb, int value)
        {
            if (value == 0)
            {
                sb.Append('0');
                return;
            }
            if (value < 0)
            {
                sb.Append('-');
                value = -value;
            }
            int start = sb.Length;
            while (value > 0)
            {
                sb.Append((char)('0' + (value % 10)));
                value /= 10;
            }
            int end = sb.Length - 1;
            while (start < end)
            {
                char tmp = sb[start];
                sb[start] = sb[end];
                sb[end] = tmp;
                start++;
                end--;
            }
        }

        private void PlayBounce(float vol, bool alwaysHear = false)
        {
            if (_audio == null || _bounceClip == null) return;
            if (!alwaysHear && _player == null && !IsPlayerNear(22f)) return;
            _audio.pitch = Random.Range(0.92f, 1.08f);
            _audio.PlayOneShot(_bounceClip, vol);
        }

        private bool IsPlayerNear(float range)
        {
            if (PlayerModeController.Instance == null) return false;
            return (PlayerModeController.Instance.ActiveWorldPosition - transform.position).sqrMagnitude <= range * range;
        }
    }
}
