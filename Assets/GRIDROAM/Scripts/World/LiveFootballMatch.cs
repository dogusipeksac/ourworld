using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Deep, realistic 3v3 Halı Saha football simulation:
    /// - Positional team shape (GK, Defender, Midfielder, Forward) with 7 Hz tactical AI (no ball swarming)
    /// - Stamina &amp; fatigue model + career stats (Speed/Power/Technique/Stamina) affecting speed, shot power, accuracy &amp; drain
    /// - Distance/pressure/technique/fatigue pass &amp; shot accuracy, power vs accuracy trade-off, Magnus curve &amp; reaction-timed GK
    /// - Full match rules: 90-min clock, Half-Time, Kick-off, Throw-ins, Goal Kicks, Corners, Fouls from behind &amp; Yellow/Red cards
    /// - Final match stats screen (possession %, shots/on-target, pass %, player rating 1-10) &amp; rating-scaled career payout/XP
    /// </summary>
    public sealed class LiveFootballMatch : MonoBehaviour, IPlayableSportArena
    {
        private const float HalfW = 7.6f;
        private const float HalfL = 11.4f;
        private const float GoalHalfW = 2.05f;
        private const float CrossbarY = 2.18f;
        private const float BallRadius = 0.13f;
        private const float AiTickInterval = 0.14f; // ~7.1 Hz tactical AI (mobile 60 fps friendly)

        private ProceduralHumanoid[] _red;
        private ProceduralHumanoid[] _blue;
        private Transform _ball;
        private Transform _ballShadow;
        private TrailRenderer _ballTrail;
        private Material _ballTrailMat;
        private Transform _shotAimMarker;
        private Material _aimMarkerMat;
        private Material _aimMarkerCoreMat;
        private TextMesh _scoreboard;
        private AudioSource _audio;
        private AudioClip _kickClip;

        // Pre-allocated per-player state arrays (zero GC in Update)
        private Vector3[] _redHome;
        private Vector3[] _blueHome;
        private FootballRole[] _redRoles;
        private FootballRole[] _blueRoles;
        private float[] _redStamina;
        private float[] _blueStamina;
        private int[] _redYellowCards;
        private int[] _blueYellowCards;
        private bool[] _redSentOff;
        private bool[] _blueSentOff;
        private Vector3[] _redAiTargets;
        private Vector3[] _blueAiTargets;
        private float[] _redAiSpeeds;
        private float[] _blueAiSpeeds;
        private FootballAiIntent[] _redAiIntents;
        private FootballAiIntent[] _blueAiIntents;
        private float _aiTickTimer;

        // Ball physics & possession state
        private Vector3 _ballPos;
        private Vector3 _ballVel;
        private Vector3 _ballCurveAccel;
        private int _carrierTeam = 0; // 0 = red, 1 = blue, -1 = loose/in flight
        private int _carrierIdx = 1;
        private int _lastTouchTeam = 0;
        private int _lastTouchIdx = 1;
        private int _lastRedPasserIdx = -1;
        private float _lastRedPassTime = -99f;
        private int _activePassTeam = -1;
        private bool _activePassByPlayer;
        private float _actionTimer = 1.2f;
        private float _dribbleStep;

        // Match clock, rules & restart state
        private FootballMatchPhase _phase = FootballMatchPhase.InPlay;
        private float _phaseTimer;
        private int _matchHalf = 1;
        private float _matchClockMinutes;
        private int _lastDisplayedMinute = -1;
        private int _restartTeam;
        private Vector3 _restartSpot;
        private int _redScore;
        private int _blueScore;
        private bool _matchOver;
        private bool _playerWonMatch;
        private bool _lastGoalByRed;
        private bool _careerResultRecorded;

        // Difficulty & full match stats
        private FootballDifficultyProfile _difficulty;
        private FootballMatchStats _stats;
        private readonly FootballMatchSummaryOverlay _summaryOverlay = new FootballMatchSummaryOverlay();

        // Player-controlled match state
        private PlayerFootController _player;
        private ThirdPersonCameraRig _cameraRig;
        private Vector3 _beginPos;
        private Quaternion _beginRot;
        private Vector3 _playerLocalPos;
        private Quaternion _playerLocalRot = Quaternion.identity;
        private float _stealImmunityTimer;
        private float _dashBoostTimer;
        private float _statusBannerTimer;
        private string _statusBannerText;
        private Color _statusBannerColor = new Color(0.24f, 0.92f, 0.78f);
        private int _lastHudStateHash;

        // Player mechanics state
        private float _stamina = 100f;
        private float _playerSinBinTimer;
        private bool _isChargingShot;
        private float _shotCharge;
        private bool _isChargingPass;
        private float _passCharge;
        private bool _wasSprintHeld;
        private float _feintCooldown;
        private float _slideTimer;
        private float _slideRecoveryTimer;
        private float _slideCooldown;
        private Vector3 _slideDir;
        private bool _slideConnected;
        private float _wallPassRunTimer;
        private float _blueStunTimer;
        private float _lastShotKmh;
        private float _playerMoveSpeed;
        private int _activeShotTeam = -1;
        private bool _activeShotByPlayer;
        private bool _activeShotCountedOnTarget;

        // Goalkeeper reaction & dive state
        private bool _blueGkDiving;
        private float _blueGkDiveTimer;
        private float _blueGkDiveTargetX;
        private bool _blueGkPendingDive;
        private float _blueGkReactionTimer;
        private float _blueGkPendingDiveTargetX;

        private bool _redGkDiving;
        private float _redGkDiveTimer;
        private float _redGkDiveTargetX;
        private bool _redGkPendingDive;
        private float _redGkReactionTimer;
        private float _redGkPendingDiveTargetX;

        // Foot-contact synced kick launch
        private bool _pendingKickActive;
        private float _pendingKickTimer;
        private Vector3 _pendingKickVel;
        private Vector3 _pendingKickCurve;
        private float _pendingKickSoundVol;
        private bool _pendingKickAlwaysHear;
        private bool _pendingKickSpawnBurst;
        private Color _pendingKickBurstColor;
        private int _pendingKickBurstCount;
        private float _pendingKickBurstSpread;
        private bool _pendingKickHitstop;
        private bool _pendingKickShake;
        private float _pendingKickShakeAmt;
        private float _pendingKickShakeDur;
        private float _pendingKickActionTimer;

        // Public API (IPlayableSportArena + telemetry/test inspection)
        public bool IsPlayerActive => _player != null;
        public int HudRevision { get; private set; }
        public Vector3 ReturnPosition => _beginPos;
        public Quaternion ReturnRotation => _beginRot;
        public bool HasSecondaryAction => _player != null && !_matchOver && _phase == FootballMatchPhase.InPlay;
        public bool AcceptsPrimaryAction => _player != null && (_matchOver || _phase == FootballMatchPhase.InPlay);

        public bool IsMatchOver => _matchOver;
        public FootballMatchPhase Phase => _phase;
        public int MatchHalf => _matchHalf;
        public float MatchClockMinutes => _matchClockMinutes;
        public float PlayerStamina => _stamina;
        public int RedScore => _redScore;
        public int BlueScore => _blueScore;
        public bool IsPlayerSinBinned => _playerSinBinTimer > 0f;
        public FootballDifficultyProfile CurrentDifficulty => _difficulty;

        /// <summary>Real-time seconds per 45-minute half (default 60s = 2 minutes full match).</summary>
        public float HalfDurationRealSeconds { get; set; } = 60f;

        private bool PlayerHasBall => _player != null && _carrierTeam == 0 && _carrierIdx == 1;

        public FootballMatchStats GetMatchStats()
        {
            FootballMatchStats copy = _stats;
            copy.RedScore = _redScore;
            copy.BlueScore = _blueScore;
            copy.RecomputeOutcomeAndRating();
            return copy;
        }

        public void Configure(
            ProceduralHumanoid[] redTeam,
            ProceduralHumanoid[] blueTeam,
            Transform ball,
            Transform shadow,
            TextMesh scoreboard,
            AudioSource audio,
            AudioClip kickClip)
        {
            _red = redTeam;
            _blue = blueTeam;
            ProceduralHumanoid.SetSportMatchRigs(_red, sportLocomotion: true, fullRatePose: false);
            ProceduralHumanoid.SetSportMatchRigs(_blue, sportLocomotion: true, fullRatePose: false);
            _ball = ball;
            _ballShadow = shadow;
            _scoreboard = scoreboard;
            _audio = audio;
            _kickClip = kickClip;

            int redLen = _red != null ? _red.Length : 3;
            int blueLen = _blue != null ? _blue.Length : 3;

            _redHome = BuildFormationHomes(0, redLen);
            _blueHome = BuildFormationHomes(1, blueLen);

            _redRoles = new FootballRole[redLen];
            _blueRoles = new FootballRole[blueLen];
            _redStamina = new float[redLen];
            _blueStamina = new float[blueLen];
            _redYellowCards = new int[redLen];
            _blueYellowCards = new int[blueLen];
            _redSentOff = new bool[redLen];
            _blueSentOff = new bool[blueLen];
            _redAiTargets = new Vector3[redLen];
            _blueAiTargets = new Vector3[blueLen];
            _redAiSpeeds = new float[redLen];
            _blueAiSpeeds = new float[blueLen];
            _redAiIntents = new FootballAiIntent[redLen];
            _blueAiIntents = new FootballAiIntent[blueLen];

            for (int i = 0; i < redLen; i++)
            {
                _redRoles[i] = FootballTacticalAI.GetDefaultRole(0, i, redLen);
                _redStamina[i] = 100f;
                _redAiTargets[i] = _redHome[i];
                _redAiSpeeds[i] = 3.5f;
            }
            for (int i = 0; i < blueLen; i++)
            {
                _blueRoles[i] = FootballTacticalAI.GetDefaultRole(1, i, blueLen);
                _blueStamina[i] = 100f;
                _blueAiTargets[i] = _blueHome[i];
                _blueAiSpeeds[i] = 3.5f;
            }

            _difficulty = FootballDifficultyProfile.GetProfile(0);
            ResetKickoff(0);
            _phase = FootballMatchPhase.InPlay;
            UpdateScoreboard();
        }

        private static Vector3[] BuildFormationHomes(int teamIdx, int count)
        {
            Vector3[] homes = new Vector3[count];
            float dir = teamIdx == 0 ? 1f : -1f;
            if (count > 0) homes[0] = new Vector3(0f, 0f, -dir * (HalfL - 0.9f));
            if (count > 1) homes[1] = new Vector3(teamIdx == 0 ? -2.4f : -2.6f, 0f, -dir * (teamIdx == 0 ? 2.4f : 3.4f));
            if (count > 2) homes[2] = new Vector3(teamIdx == 0 ? 2.8f : 2.6f, 0f, -dir * (teamIdx == 0 ? 1.4f : 1.6f));
            for (int i = 3; i < count; i++)
            {
                float side = (i % 2 == 0) ? 3.2f : -3.2f;
                homes[i] = new Vector3(side, 0f, -dir * 2.2f);
            }
            return homes;
        }

        private void OnDestroy()
        {
            if (_ballTrailMat != null) Destroy(_ballTrailMat);
            if (_aimMarkerMat != null) Destroy(_aimMarkerMat);
            if (_aimMarkerCoreMat != null) Destroy(_aimMarkerCoreMat);
            _summaryOverlay.Destroy();
        }

        private void EnsureVisualEffects()
        {
            if (_ball != null && _ballTrail == null)
            {
                _ballTrail = _ball.gameObject.GetComponent<TrailRenderer>();
                if (_ballTrail == null) _ballTrail = _ball.gameObject.AddComponent<TrailRenderer>();
                _ballTrail.time = 0.30f;
                _ballTrail.minVertexDistance = 0.08f;
                _ballTrail.startWidth = 0.22f;
                _ballTrail.endWidth = 0.02f;
                _ballTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _ballTrail.receiveShadows = false;
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Lit");
                if (sh != null)
                {
                    _ballTrailMat = new Material(sh);
                    _ballTrail.sharedMaterial = _ballTrailMat;
                }
                SetTrailColor(new Color(0.28f, 0.94f, 0.84f, 0.78f));
                _ballTrail.emitting = false;
            }

            if (_shotAimMarker == null)
            {
                GameObject aimRoot = new GameObject("Football_GoalAimReticle");
                aimRoot.transform.SetParent(transform, false);

                GameObject outerDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                outerDisc.name = "OuterRing";
                Destroy(outerDisc.GetComponent<Collider>());
                outerDisc.transform.SetParent(aimRoot.transform, false);
                outerDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                outerDisc.transform.localScale = new Vector3(1.05f, 0.03f, 1.05f);

                GameObject innerCore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                innerCore.name = "InnerBullseye";
                Destroy(innerCore.GetComponent<Collider>());
                innerCore.transform.SetParent(aimRoot.transform, false);
                innerCore.transform.localPosition = new Vector3(0f, 0f, -0.04f);
                innerCore.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                innerCore.transform.localScale = new Vector3(0.46f, 0.03f, 0.46f);

                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (unlit != null)
                {
                    _aimMarkerMat = new Material(unlit);
                    _aimMarkerMat.color = new Color(1.0f, 0.78f, 0.10f, 1f);
                    if (_aimMarkerMat.HasProperty("_BaseColor")) _aimMarkerMat.SetColor("_BaseColor", new Color(1.0f, 0.78f, 0.10f, 1f));
                    MeshRenderer mrOut = outerDisc.GetComponent<MeshRenderer>();
                    if (mrOut != null) { mrOut.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mrOut.sharedMaterial = _aimMarkerMat; }

                    _aimMarkerCoreMat = new Material(unlit);
                    _aimMarkerCoreMat.color = new Color(1.0f, 0.24f, 0.12f, 1f);
                    if (_aimMarkerCoreMat.HasProperty("_BaseColor")) _aimMarkerCoreMat.SetColor("_BaseColor", new Color(1.0f, 0.24f, 0.12f, 1f));
                    MeshRenderer mrIn = innerCore.GetComponent<MeshRenderer>();
                    if (mrIn != null) { mrIn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mrIn.sharedMaterial = _aimMarkerCoreMat; }
                }

                _shotAimMarker = aimRoot.transform;
                aimRoot.SetActive(false);
            }
        }

        private void SetTrailColor(Color c)
        {
            if (_ballTrail == null) return;
            _ballTrail.startColor = c;
            _ballTrail.endColor = new Color(c.r, c.g, c.b, 0f);
        }

        private string GetLeagueLabel()
        {
            bool isEn = SportLoc.IsEn;
            return isEn ? _difficulty.TierLabelEn : _difficulty.TierLabelTr;
        }

        public void BeginPlayerMatch(PlayerFootController player)
        {
            if (player == null) return;
            _player = player;
            _beginPos = player.transform.position;
            _beginRot = player.transform.rotation;

            int diffTier = SportsCareerSimulation.GetFootballDifficultyTier();
            _difficulty = FootballDifficultyProfile.GetProfile(diffTier);
            StartFreshMatchState();
            EnsureVisualEffects();

            if (_red != null && _red.Length > 1 && _red[1] != null)
            {
                _red[1].gameObject.SetActive(false);
            }

            player.SetSeatedState(true);
            if (player.Humanoid != null) player.Humanoid.SportLocomotion = true;
            ProceduralHumanoid.SetSportMatchRigs(_red, sportLocomotion: true, fullRatePose: true);
            ProceduralHumanoid.SetSportMatchRigs(_blue, sportLocomotion: true, fullRatePose: true);
            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(true, distance: 9.4f, pitch: 29f, fov: 62f, lockYaw: transform.eulerAngles.y);
            }

            ResetKickoff(0);
            _phase = FootballMatchPhase.KickOff;
            _phaseTimer = 0.65f;
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
            string club = SportLoc.IsEn ? _difficulty.ClubNameEn : _difficulty.ClubNameTr;
            SetCallout(SportLoc.L($"{GetLeagueLabel()} · vs {club} · Santra!", $"{GetLeagueLabel()} · vs {club} · Kickoff!"), new Color(0.28f, 0.94f, 0.80f), 1.8f);
            UpdateScoreboard();
            HudRevision++;
        }

        private void StartFreshMatchState()
        {
            _redScore = 0;
            _blueScore = 0;
            _matchHalf = 1;
            _matchClockMinutes = 0f;
            _lastDisplayedMinute = 0;
            _matchOver = false;
            _playerWonMatch = false;
            _careerResultRecorded = false;
            _statusBannerTimer = 0f;
            _statusBannerText = null;
            _stamina = 100f;
            _playerSinBinTimer = 0f;
            _isChargingShot = false;
            _shotCharge = 0f;
            _isChargingPass = false;
            _passCharge = 0f;
            _pendingKickActive = false;
            _pendingKickTimer = 0f;
            _blueStunTimer = 0f;
            _wallPassRunTimer = 0f;
            _dashBoostTimer = 0f;
            _slideCooldown = 0f;
            _feintCooldown = 0f;
            _slideTimer = 0f;
            _slideRecoveryTimer = 0f;
            _lastShotKmh = 0f;
            _activeShotTeam = -1;
            _activeShotByPlayer = false;
            _activeShotCountedOnTarget = false;
            _activePassTeam = -1;
            _activePassByPlayer = false;
            _lastRedPasserIdx = -1;
            _lastRedPassTime = -99f;
            _aiTickTimer = 0f;

            _stats = new FootballMatchStats
            {
                DifficultyTier = _difficulty.Tier
            };

            ResetTeamCardsAndStamina();
            _summaryOverlay.Hide();
        }

        private void ResetTeamCardsAndStamina()
        {
            if (_redStamina != null)
            {
                for (int i = 0; i < _redStamina.Length; i++)
                {
                    _redStamina[i] = 100f;
                    _redYellowCards[i] = 0;
                    _redSentOff[i] = false;
                    if (_red != null && i < _red.Length && _red[i] != null)
                    {
                        bool shouldActive = !(_player != null && i == 1);
                        _red[i].gameObject.SetActive(shouldActive);
                    }
                }
            }
            if (_blueStamina != null)
            {
                for (int i = 0; i < _blueStamina.Length; i++)
                {
                    _blueStamina[i] = 100f;
                    _blueYellowCards[i] = 0;
                    _blueSentOff[i] = false;
                    if (_blue != null && i < _blue.Length && _blue[i] != null)
                    {
                        _blue[i].gameObject.SetActive(true);
                    }
                }
            }
        }

        public void EndPlayerMatch()
        {
            _summaryOverlay.Hide();
            if (_cameraRig != null)
            {
                _cameraRig.SetSportCameraOverride(false);
                _cameraRig = null;
            }
            if (_shotAimMarker != null) _shotAimMarker.gameObject.SetActive(false);
            if (_ballTrail != null) _ballTrail.emitting = false;

            if (_player != null)
            {
                _player.Humanoid?.SetLookAtPoint(false, Vector3.zero);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
                if (_player.Humanoid != null) _player.Humanoid.SportLocomotion = false;
                _player.SetSeatedState(false);
            }
            _player = null;
            ProceduralHumanoid.SetSportMatchRigs(_red, sportLocomotion: true, fullRatePose: false);
            ProceduralHumanoid.SetSportMatchRigs(_blue, sportLocomotion: true, fullRatePose: false);
            _matchOver = false;
            _careerResultRecorded = false;
            _isChargingShot = false;
            _isChargingPass = false;
            _pendingKickActive = false;
            _pendingKickTimer = 0f;
            _blueStunTimer = 0f;
            _wallPassRunTimer = 0f;
            _dashBoostTimer = 0f;
            _slideCooldown = 0f;
            _feintCooldown = 0f;
            _playerSinBinTimer = 0f;

            ResetTeamCardsAndStamina();

            _redScore = 0;
            _blueScore = 0;
            _matchHalf = 1;
            _matchClockMinutes = 0f;
            ResetKickoff(0);
            _phase = FootballMatchPhase.InPlay;
            UpdateScoreboard();
        }

        public string ControlsHintKey() => "sports.football.controls";

        public string PrimaryButtonLabel()
        {
            if (_matchOver) return LocalizationService.Tr("sports.btn.rematch", "Tekrar");
            if (_isChargingShot) return SportLoc.L("BIRAK!", "RELEASE!");
            if (PlayerHasBall) return LocalizationService.Tr("sports.btn.shoot", "Şut (Tut)");
            if (_carrierTeam == 0 && _carrierIdx == 2) return LocalizationService.Tr("sports.btn.call_pass", "Pas İste");
            if (_carrierTeam == -1 && Vector3.Distance(new Vector3(_ballPos.x, 0f, _ballPos.z), _playerLocalPos) <= 2.65f)
                return SportLoc.L("Vole!", "Volley!");
            return LocalizationService.Tr("sports.btn.steal", "Pres");
        }

        public string SecondaryButtonLabel()
        {
            if (_isChargingPass) return SportLoc.L("ARA PASI!", "THROUGH!");
            if (PlayerHasBall) return LocalizationService.Tr("sports.btn.pass", "Pas / Ara");
            if (_carrierTeam == 0 && _carrierIdx == 2) return LocalizationService.Tr("sports.btn.call_pass", "Pas İste");
            return SportLoc.L("Kay!", "Slide!");
        }

        public string HudText()
        {
            string redLbl = LocalizationService.Tr("sports.football.team_you", "Sen");
            string blueLbl = SportLoc.IsEn ? _difficulty.ClubNameEn : _difficulty.ClubNameTr;
            int min = Mathf.Clamp(Mathf.FloorToInt(_matchClockMinutes), 0, 90);
            string halfLbl = _matchHalf == 1 ? SportLoc.L("1Y", "1H") : SportLoc.L("2Y", "2H");
            string clockStr = $"{min:00}' ({halfLbl})";
            string status;

            if (_matchOver)
            {
                string outcomeTxt = _stats.Outcome switch
                {
                    FootballMatchOutcome.Win => SportLoc.L("ZAFER", "VICTORY"),
                    FootballMatchOutcome.Draw => SportLoc.L("BERABERLİK", "DRAW"),
                    _ => SportLoc.L("MAĞLUBİYET", "DEFEAT")
                };
                status = SportLoc.L(
                    $"{outcomeTxt} · Puan {_stats.PlayerRating:0.0}/10 · Top %{_stats.RedPossessionPct} · Şut {_stats.RedShots}({_stats.RedShotsOnTarget}) · Pas %{_stats.RedPassAccuracyPct} · +{_stats.CareerPayoutTl} ₺",
                    $"{outcomeTxt} · Rating {_stats.PlayerRating:0.0}/10 · Poss {_stats.RedPossessionPct}% · Shots {_stats.RedShots}({_stats.RedShotsOnTarget}) · Pass {_stats.RedPassAccuracyPct}% · +{_stats.CareerPayoutTl} ₺");
            }
            else if (_phase == FootballMatchPhase.HalfTime)
            {
                status = SportLoc.L("DEVRE ARASI · Dayanıklılık yenileniyor...", "HALF TIME · Recovering stamina...");
            }
            else if (_phase == FootballMatchPhase.ThrowIn)
            {
                status = _restartTeam == 0 ? SportLoc.L("TAÇ ATIŞI · Kırmızı Takım", "THROW-IN · Red Team") : SportLoc.L("TAÇ ATIŞI · Rakip", "THROW-IN · Rival");
            }
            else if (_phase == FootballMatchPhase.CornerKick)
            {
                status = _restartTeam == 0 ? SportLoc.L("KORNER · Kırmızı Takım!", "CORNER KICK · Red Team!") : SportLoc.L("KORNER · Rakip!", "CORNER KICK · Rival!");
            }
            else if (_phase == FootballMatchPhase.GoalKick)
            {
                status = _restartTeam == 0 ? SportLoc.L("KALE VURUŞU · Kırmızı", "GOAL KICK · Red") : SportLoc.L("KALE VURUŞU · Rakip", "GOAL KICK · Rival");
            }
            else if (_phase == FootballMatchPhase.FreeKick)
            {
                status = _restartTeam == 0 ? SportLoc.L("SERBEST VURUŞ · Kırmızı!", "FREE KICK · Red!") : SportLoc.L("SERBEST VURUŞ · Rakip!", "FREE KICK · Rival!");
            }
            else if (_phase == FootballMatchPhase.GoalCelebration)
            {
                status = _lastGoalByRed
                    ? SportLoc.L($"GOOOL! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"GOAL! ({Mathf.RoundToInt(_lastShotKmh)} km/h)")
                    : SportLoc.L("Rakip Gol Attı! Santra hazırlanıyor...", "Rival Scored! Preparing kickoff...");
            }
            else if (_playerSinBinTimer > 0f)
            {
                status = SportLoc.L($"KIRMIZI KART CEZASI ({Mathf.CeilToInt(_playerSinBinTimer)}sn) · Sprint/Müdahale kapalı!", $"RED CARD PENALTY ({Mathf.CeilToInt(_playerSinBinTimer)}s) · Sprint/Tackle locked!");
            }
            else if (_isChargingShot)
            {
                status = SportLoc.L("Güç doldur · Altın bölgede bırak → 90'a Falsolu Şut!", "Charge power · Release in gold zone → Top-Corner Curler!");
            }
            else if (_isChargingPass)
            {
                status = SportLoc.L("Kısa bırak: Pas · Basılı tut: Defans Arkası Ara Pası!", "Quick tap: Pass · Hold: Lobbed Through Ball!");
            }
            else if (PlayerHasBall)
            {
                status = SportLoc.L("Şut (Tut) · Pas/Ara · Koş dokun: Bilek Çalımı!", "Shoot (Hold) · Pass/Through · Tap Sprint: Feint!");
            }
            else if (_carrierTeam == 0)
            {
                status = SportLoc.L("Boşluğa koş · Pas İste ile verkaç yap!", "Run into space · Call for Pass for a 1-2!");
            }
            else if (_carrierTeam == 1)
            {
                status = SportLoc.L("Pres (Vur) veya Kayarak Müdahale (Arkadan faul riski!)", "Press (Primary) or Slide Tackle (Foul risk from behind!)");
            }
            else
            {
                status = SportLoc.L("Serbest top! Yaklaşınca tek dokunuş vole vurabilirsin!", "Loose ball! Get close for a one-touch volley!");
            }

            return $"[{GetLeagueLabel()}] {clockStr}  ·  {redLbl} {_redScore} - {_blueScore} {blueLbl}\n{status}";
        }

        public SportHudMeterState GetHudMeterState()
        {
            var state = new SportHudMeterState
            {
                ShowStaminaBar = _player != null && !_matchOver,
                StaminaFill01 = Mathf.Clamp01(_stamina / 100f),
                CalloutBadge = _statusBannerTimer > 0f ? _statusBannerText : null,
                CalloutColor = _statusBannerColor
            };

            if (_isChargingShot)
            {
                GetSweetSpotRange(out float sweetMin, out float sweetMax);
                bool inSweet = _shotCharge >= sweetMin && _shotCharge <= sweetMax;
                bool over = _shotCharge > sweetMax + 0.04f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _shotCharge;
                state.PrimaryColor = over
                    ? new Color(0.96f, 0.30f, 0.24f)
                    : (inSweet ? new Color(1.0f, 0.84f, 0.20f) : new Color(0.24f, 0.90f, 0.72f));
                state.PrimaryLabel = over ? SportLoc.L("AŞIRI GÜÇ!", "OVERCHARGED!") : (inSweet ? SportLoc.L("ALTIN FALSO!", "GOLDEN CURVE!") : SportLoc.L("ŞUT GÜCÜ", "SHOT POWER"));
                state.ShowSweetSpot = true;
                state.SweetSpotMin01 = sweetMin;
                state.SweetSpotMax01 = sweetMax;
            }
            else if (_isChargingPass)
            {
                bool through = _passCharge >= 0.45f;
                state.ShowPrimaryBar = true;
                state.PrimaryFill01 = _passCharge;
                state.PrimaryColor = through ? new Color(0.32f, 0.82f, 1.0f) : new Color(0.24f, 0.90f, 0.66f);
                state.PrimaryLabel = through ? SportLoc.L("ARA PASI (LOB)", "THROUGH BALL (LOB)") : SportLoc.L("YERDEN PAS", "GROUND PASS");
                state.ShowSweetSpot = false;
            }

            return state;
        }

        private void GetSweetSpotRange(out float min01, out float max01)
        {
            float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Football);
            min01 = Mathf.Clamp(0.46f - techBonus * 0.30f, 0.34f, 0.46f);
            max01 = Mathf.Clamp(0.86f + techBonus * 0.20f, 0.86f, 0.93f);
        }

        public void TriggerPrimaryAction()
        {
            if (_player == null) return;

            if (_matchOver)
            {
                int diffTier = SportsCareerSimulation.GetFootballDifficultyTier();
                _difficulty = FootballDifficultyProfile.GetProfile(diffTier);
                StartFreshMatchState();
                ResetKickoff(0);
                _phase = FootballMatchPhase.KickOff;
                _phaseTimer = 0.65f;
                UpdateScoreboard();
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                HudRevision++;
                return;
            }

            if (_phase != FootballMatchPhase.InPlay || _slideTimer > 0f || _slideRecoveryTimer > 0f) return;

            if (PlayerHasBall)
            {
                _isChargingShot = true;
                _shotCharge = 0.08f;
                _isChargingPass = false;
                HudRevision++;
                return;
            }

            // Ask Red teammate for an immediate crisp wall-pass!
            if (_carrierTeam == 0 && _carrierIdx == 2 && _red != null && _red.Length > 2 && _red[2] != null && !_redSentOff[2])
            {
                ExecuteAiReturnPassToPlayer();
                return;
            }

            // One-touch volley if loose ball is within reach!
            if (_carrierTeam == -1)
            {
                Vector3 dBall = _ballPos - _playerLocalPos;
                dBall.y = 0f;
                if (dBall.magnitude <= 2.65f)
                {
                    FireChargedShot(charge: 0.74f, isVolley: true);
                    return;
                }
            }

            if (_playerSinBinTimer <= 0f)
            {
                TryPlayerSteal();
            }
        }

        private void ExecuteAiReturnPassToPlayer()
        {
            ProceduralHumanoid mate = _red[2];
            mate.PlaySportAnim(SportAnimKind.SoccerKick, 0.45f);
            PlayKickSound(0.45f, alwaysHear: true);
            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            Vector3 lead = _playerLocalPos + new Vector3(move.x * 1.4f, 0f, Mathf.Max(0.9f, move.y * 2.2f));
            float pressure = FootballTacticalAI.ComputeOpponentPressure01(mate.transform.localPosition, _blue, _blueSentOff, false, Vector3.zero);
            float fatigue = ComputeFatigue01(_redStamina[2]);
            float dist = Vector3.Distance(mate.transform.localPosition, lead);
            float err = FootballTacticalAI.ComputePassErrorMeters(dist, pressure, 0.08f, fatigue, 0.65f);
            lead.x = Mathf.Clamp(lead.x + Random.Range(-err, err), -HalfW + 0.8f, HalfW - 0.8f);
            lead.z = Mathf.Clamp(lead.z + Random.Range(-err * 0.5f, err * 0.5f), -HalfL + 1.2f, HalfL - 1.2f);

            Vector3 delta = lead - _ballPos;
            float t = Mathf.Clamp(delta.magnitude / 11.4f, 0.24f, 0.62f);
            _ballVel = new Vector3(delta.x / t, 1.45f, delta.z / t);
            _ballCurveAccel = Vector3.zero;
            _carrierTeam = -1;
            _lastTouchTeam = 0;
            _lastTouchIdx = 2;
            _lastRedPasserIdx = 2;
            _lastRedPassTime = Time.time;
            _activePassTeam = 0;
            _activePassByPlayer = false;
            _stats.RedPassesAttempted++;
            _actionTimer = 0.14f;
            SetCallout(SportLoc.L("VERKAÇ PASI GELDİ!", "1-2 RETURN PASS!"), new Color(0.28f, 0.92f, 0.80f), 1.1f);
        }

        public void TriggerPrimaryRelease(float holdSeconds)
        {
            if (!_isChargingShot) return;
            float finalCharge = Mathf.Clamp01(Mathf.Max(_shotCharge, holdSeconds / 0.82f));
            _isChargingShot = false;
            _shotCharge = 0f;
            if (PlayerHasBall && !_matchOver && _phase == FootballMatchPhase.InPlay)
            {
                FireChargedShot(finalCharge, isVolley: false);
            }
            HudRevision++;
        }

        public void TriggerSecondaryAction()
        {
            if (_player == null || _matchOver || _phase != FootballMatchPhase.InPlay) return;
            if (_slideTimer > 0f || _slideRecoveryTimer > 0f) return;

            if (PlayerHasBall)
            {
                _isChargingPass = true;
                _passCharge = 0.08f;
                _isChargingShot = false;
                HudRevision++;
                return;
            }

            if (_carrierTeam == 0 && _carrierIdx == 2)
            {
                TriggerPrimaryAction();
                return;
            }

            if (_playerSinBinTimer <= 0f)
            {
                TryPlayerSlideTackle();
            }
        }

        public void TriggerSecondaryRelease(float holdSeconds)
        {
            if (!_isChargingPass) return;
            float charge = Mathf.Clamp01(Mathf.Max(_passCharge, holdSeconds / 0.55f));
            _isChargingPass = false;
            _passCharge = 0f;

            if (PlayerHasBall && !_pendingKickActive && _red != null && _red.Length > 2 && _red[2] != null && !_redSentOff[2] && !_matchOver && _phase == FootballMatchPhase.InPlay)
            {
                bool isThroughBall = charge >= 0.45f;
                _player.Humanoid?.PlaySportAnim(SportAnimKind.SoccerKick, 0.44f);

                Vector3 matePos = _red[2].transform.localPosition + new Vector3(0f, 0f, isThroughBall ? 4.2f : 1.7f);
                float dist = Vector3.Distance(_ballPos, matePos);
                float pressure = FootballTacticalAI.ComputeOpponentPressure01(_playerLocalPos, _blue, _blueSentOff, false, Vector3.zero);
                float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Football);
                float fatigue = ComputeFatigue01(_stamina);
                float passErr = FootballTacticalAI.ComputePassErrorMeters(dist, pressure, techBonus, fatigue, isThroughBall ? 0.95f : 0.62f);

                matePos.x += Random.Range(-passErr, passErr);
                matePos.z += Random.Range(-passErr * 0.55f, passErr * 0.55f);
                // Allow a wildly pressured/fatigued pass to drift near touchline for realistic throw-ins
                matePos.x = Mathf.Clamp(matePos.x, -HalfW - 0.65f, HalfW + 0.65f);
                matePos.z = Mathf.Clamp(matePos.z, -HalfL + 1.0f, HalfL + 0.5f);

                Vector3 delta = matePos - _ballPos;
                float powerMul = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Football);
                float speed = (isThroughBall ? 12.2f : 10.6f) * Mathf.Lerp(1f, powerMul, 0.45f) * (1f - fatigue * 0.12f);
                float t = Mathf.Clamp(delta.magnitude / speed, 0.26f, 0.72f);
                float loft = isThroughBall ? 4.4f : 1.45f;

                _stats.RedPassesAttempted++;
                _stats.PlayerPassesAttempted++;
                _activePassTeam = 0;
                _activePassByPlayer = true;
                _lastRedPasserIdx = 1;
                _lastRedPassTime = Time.time;
                _lastTouchTeam = 0;
                _lastTouchIdx = 1;

                QueueSyncedKick(
                    vel: new Vector3(delta.x / t, loft, delta.z / t),
                    curve: Vector3.zero,
                    delay: 0.08f,
                    actionTimer: 0.16f,
                    soundVol: isThroughBall ? 0.52f : 0.40f,
                    alwaysHear: true);
                _wallPassRunTimer = 2.6f;
                SetTrailColor(new Color(0.32f, 0.88f, 1.0f, 0.75f));
                SetCallout(isThroughBall ? SportLoc.L("DEFANS ARKASI ARA PASI!", "LOBBED THROUGH BALL!") : SportLoc.L("VERKAÇ PASI!", "ONE-TWO PASS!"), new Color(0.30f, 0.88f, 1.0f), 1.15f);
            }
            HudRevision++;
        }

        private void QueueSyncedKick(
            Vector3 vel,
            Vector3 curve,
            float delay,
            float actionTimer,
            float soundVol,
            bool alwaysHear,
            bool spawnBurst = false,
            Color burstColor = default,
            int burstCount = 0,
            float burstSpread = 0.35f,
            bool hitstop = false,
            bool shake = false,
            float shakeAmt = 0f,
            float shakeDur = 0f)
        {
            _pendingKickActive = true;
            _pendingKickTimer = delay;
            _pendingKickVel = vel;
            _pendingKickCurve = curve;
            _pendingKickActionTimer = actionTimer;
            _pendingKickSoundVol = soundVol;
            _pendingKickAlwaysHear = alwaysHear;
            _pendingKickSpawnBurst = spawnBurst;
            _pendingKickBurstColor = burstColor;
            _pendingKickBurstCount = burstCount;
            _pendingKickBurstSpread = burstSpread;
            _pendingKickHitstop = hitstop;
            _pendingKickShake = shake;
            _pendingKickShakeAmt = shakeAmt;
            _pendingKickShakeDur = shakeDur;
        }

        private void ReleasePendingKick()
        {
            _pendingKickActive = false;
            _ballVel = _pendingKickVel;
            _ballCurveAccel = _pendingKickCurve;
            _carrierTeam = -1;
            _actionTimer = _pendingKickActionTimer;
            PlayKickSound(_pendingKickSoundVol, alwaysHear: _pendingKickAlwaysHear);
            if (_pendingKickSpawnBurst)
            {
                GameFeelAudio.SpawnBurst(transform.TransformPoint(_ballPos + Vector3.up * 0.16f), _pendingKickBurstColor, count: _pendingKickBurstCount, spread: _pendingKickBurstSpread);
            }
            if (_pendingKickHitstop)
            {
                GameFeelAudio.TriggerHitstop(0.038f);
            }
            if (_pendingKickShake)
            {
                _cameraRig?.AddShake(_pendingKickShakeAmt, _pendingKickShakeDur);
            }
        }

        private void FireChargedShot(float charge, bool isVolley)
        {
            if (_pendingKickActive) return;
            float aimInput = InputHub.Instance != null ? InputHub.Instance.MoveInput.x : 0f;
            float gkX = (_blue != null && _blue.Length > 0 && _blue[0] != null) ? _blue[0].transform.localPosition.x : 0f;

            GetSweetSpotRange(out float sweetMin, out float sweetMax);
            bool isPlacedLow = !isVolley && charge < 0.28f;
            bool isGoldenCurve = isVolley || (charge >= sweetMin && charge <= sweetMax);
            bool isOvercharged = !isVolley && charge > sweetMax + 0.04f;

            float aimX = Mathf.Abs(aimInput) >= 0.14f
                ? Mathf.Clamp(aimInput, -1f, 1f) * (GoalHalfW - 0.16f)
                : (gkX >= 0f ? -GoalHalfW * 0.78f : GoalHalfW * 0.78f);

            float targetY;
            if (isOvercharged)
            {
                targetY = Random.Range(1.95f, 2.75f);
            }
            else if (isGoldenCurve)
            {
                targetY = Random.Range(1.32f, 1.84f);
            }
            else if (isPlacedLow)
            {
                targetY = 0.34f;
            }
            else
            {
                targetY = Mathf.Lerp(0.55f, 1.35f, charge);
            }

            // Realistic accuracy dispersion from power vs accuracy trade-off, opponent pressure, technique, and fatigue
            float pressure = FootballTacticalAI.ComputeOpponentPressure01(_playerLocalPos, _blue, _blueSentOff, false, Vector3.zero);
            float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Football);
            float fatigue = ComputeFatigue01(_stamina);
            float shotErr = FootballTacticalAI.ComputeShotErrorMeters(charge, isGoldenCurve, isOvercharged, pressure, techBonus, fatigue, baseErrorMeters: 0.48f);

            aimX += Random.Range(-shotErr, shotErr);
            targetY = Mathf.Max(0.24f, targetY + Random.Range(-shotErr * 0.38f, shotErr * 0.45f));

            _player.Humanoid?.PlaySportAnim(SportAnimKind.SoccerKick, 0.52f);

            Vector3 shotTarget = new Vector3(aimX, targetY, HalfL + 0.65f);
            Vector3 delta = shotTarget - _ballPos;
            float powerMul = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Football);
            float fatiguePowerMul = 1f - fatigue * 0.14f;
            float speed = (isGoldenCurve ? (isVolley ? 21.4f : 20.0f)
                : (isOvercharged ? 23.2f : (isPlacedLow ? 14.8f : Mathf.Lerp(15.2f, 18.8f, charge))))
                * powerMul * fatiguePowerMul;
            float flightTime = Mathf.Clamp(delta.magnitude / speed, 0.22f, 0.74f);

            float curveDir = Mathf.Abs(aimInput) >= 0.14f ? Mathf.Sign(aimInput) : (aimX >= 0f ? 1f : -1f);
            float curveStrength = (isGoldenCurve ? 8.6f : (isPlacedLow ? 3.2f : 4.4f)) * (1f + techBonus);
            float curveX = -curveDir * curveStrength;
            Vector3 curveAccel = new Vector3(curveX, 0f, 0f);

            float initVx = (delta.x - 0.5f * curveX * flightTime * flightTime) / flightTime;
            float initVy = (delta.y + 0.5f * 11.8f * flightTime * flightTime) / flightTime;
            float initVz = delta.z / flightTime;

            Vector3 shotVel = new Vector3(initVx, Mathf.Clamp(initVy, 1.2f, 9.8f), initVz);
            _lastShotKmh = Mathf.Clamp(shotVel.magnitude * 4.4f, 48f, 138f);
            if (_lastShotKmh > _stats.PeakShotKmh) _stats.PeakShotKmh = _lastShotKmh;

            bool onTarget = PredictShotOnTarget(_ballPos, shotVel, curveAccel, HalfL);
            _stats.RedShots++;
            _stats.PlayerShots++;
            _activeShotTeam = 0;
            _activeShotByPlayer = true;
            _activeShotCountedOnTarget = onTarget;
            if (onTarget)
            {
                _stats.RedShotsOnTarget++;
                _stats.PlayerShotsOnTarget++;
            }

            _activePassTeam = -1;
            _activePassByPlayer = false;
            _lastTouchTeam = 0;
            _lastTouchIdx = 1;

            float kickDelay = isVolley ? 0.08f : 0.15f;
            if (isGoldenCurve)
            {
                SetTrailColor(new Color(1.0f, 0.84f, 0.22f, 0.92f));
                QueueSyncedKick(shotVel, curveAccel, kickDelay, 0.20f, 0.78f, true,
                    spawnBurst: true, burstColor: new Color(1.0f, 0.84f, 0.22f), burstCount: 12, burstSpread: 0.45f,
                    hitstop: true, shake: true, shakeAmt: 0.14f, shakeDur: 0.18f);
                SetCallout(isVolley ? SportLoc.L($"TEK DOKUNUŞ VOLE! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"ONE-TOUCH VOLLEY! ({Mathf.RoundToInt(_lastShotKmh)} km/h)") : SportLoc.L($"90'A FALSOLU FÜZE! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"TOP-CORNER ROCKET! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(1.0f, 0.86f, 0.24f), 1.35f);
            }
            else if (isPlacedLow)
            {
                SetTrailColor(new Color(0.28f, 0.94f, 0.78f, 0.75f));
                QueueSyncedKick(shotVel, curveAccel, kickDelay, 0.20f, 0.58f, true,
                    spawnBurst: true, burstColor: new Color(0.28f, 0.92f, 0.78f), burstCount: 7, burstSpread: 0.30f);
                SetCallout(SportLoc.L($"YERDEN PLASE ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"LOW FINESSE ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(0.32f, 0.92f, 0.78f), 1.0f);
            }
            else if (isOvercharged)
            {
                SetTrailColor(new Color(1.0f, 0.36f, 0.24f, 0.88f));
                QueueSyncedKick(shotVel, curveAccel, kickDelay, 0.20f, 0.65f, true,
                    shake: true, shakeAmt: 0.12f, shakeDur: 0.16f);
                SetCallout(SportLoc.L($"SERT ŞUT! ({Mathf.RoundToInt(_lastShotKmh)} km/s)", $"POWER SHOT! ({Mathf.RoundToInt(_lastShotKmh)} km/h)"), new Color(1.0f, 0.48f, 0.26f), 1.0f);
            }
            else
            {
                SetTrailColor(new Color(0.35f, 0.90f, 0.85f, 0.75f));
                QueueSyncedKick(shotVel, curveAccel, kickDelay, 0.20f, 0.58f, true,
                    spawnBurst: true, burstColor: new Color(0.35f, 0.90f, 0.85f), burstCount: 8, burstSpread: 0.35f);
            }

            if (isVolley)
            {
                _carrierTeam = 0;
                _carrierIdx = 1;
            }

            HudRevision++;
        }

        private void TryPlayerFeint()
        {
            if (_feintCooldown > 0f || _stamina < 22f || !PlayerHasBall || _playerSinBinTimer > 0f) return;
            _stamina = Mathf.Max(0f, _stamina - 22f * SportsCareerSimulation.GetStaminaDrainMultiplier());
            _feintCooldown = 1.45f;
            _dashBoostTimer = 0.44f;
            _stealImmunityTimer = 0.88f;
            _blueStunTimer = 0.65f;

            float side = (InputHub.Instance != null && Mathf.Abs(InputHub.Instance.MoveInput.x) > 0.12f)
                ? Mathf.Sign(InputHub.Instance.MoveInput.x)
                : (Random.value < 0.5f ? -1f : 1f);
            _player.Humanoid?.PlaySportAnim(SportAnimKind.SoccerFeint, 0.42f, side);
            GameFeelAudio.PlaySlideWhoosh();
            GameFeelAudio.SpawnBurst(transform.TransformPoint(_playerLocalPos + Vector3.up * 0.25f), new Color(0.32f, 0.94f, 0.82f), count: 8, spread: 0.42f);
            SetCallout(SportLoc.L("BİLEK ÇALIMI!", "STEP-OVER FEINT!"), new Color(0.32f, 0.95f, 0.84f), 1.0f);
        }

        private void TryPlayerSteal()
        {
            _player.Humanoid?.PlaySportAnim(SportAnimKind.SoccerSteal, 0.42f);
            _dashBoostTimer = 0.26f;

            if (_carrierTeam == 1 && _blue != null && _carrierIdx < _blue.Length && _blue[_carrierIdx] != null)
            {
                Vector3 carrierPos = _blue[_carrierIdx].transform.localPosition;
                Vector3 d = carrierPos - _playerLocalPos;
                d.y = 0f;
                if (d.magnitude <= 2.75f)
                {
                    AwardPlayerSteal(SportLoc.L("TOPU KAPTIN!", "BALL WON!"));
                }
            }
        }

        private void TryPlayerSlideTackle()
        {
            if (_slideCooldown > 0f || _stamina < 20f)
            {
                TryPlayerSteal();
                return;
            }

            _stamina = Mathf.Max(0f, _stamina - 22f * SportsCareerSimulation.GetStaminaDrainMultiplier());
            _slideCooldown = 1.15f;
            _slideTimer = 0.46f;
            _slideConnected = false;

            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            if (move.sqrMagnitude > 0.08f)
            {
                _slideDir = new Vector3(move.x, 0f, move.y).normalized;
            }
            else
            {
                Vector3 toBall = _ballPos - _playerLocalPos;
                toBall.y = 0f;
                _slideDir = toBall.sqrMagnitude > 0.04f ? toBall.normalized : (_playerLocalRot * Vector3.forward);
            }

            _playerLocalRot = Quaternion.LookRotation(_slideDir, Vector3.up);
            _player.Humanoid?.PlaySportAnim(SportAnimKind.SoccerSlideTackle, 0.54f, _slideDir.x >= 0f ? 1f : -1f);
            GameFeelAudio.PlaySlideWhoosh();
            GameFeelAudio.SpawnBurst(transform.TransformPoint(_playerLocalPos + Vector3.up * 0.12f), new Color(0.28f, 0.68f, 0.26f), count: 10, spread: 0.48f);
        }

        private void AwardPlayerSteal(string callout)
        {
            _carrierTeam = 0;
            _carrierIdx = 1;
            _lastTouchTeam = 0;
            _lastTouchIdx = 1;
            _activePassTeam = -1;
            _activePassByPlayer = false;
            _stealImmunityTimer = 1.05f;
            _stats.PlayerTacklesWon++;
            PlayKickSound(0.48f, alwaysHear: true);
            GameFeelAudio.SpawnBurst(transform.TransformPoint(_ballPos + Vector3.up * 0.25f), new Color(0.98f, 0.82f, 0.24f), count: 10, spread: 0.45f);
            _cameraRig?.AddShake(0.10f, 0.14f);
            SetCallout(callout, new Color(1.0f, 0.84f, 0.24f), 1.15f);
        }

        private void CallFoul(int offendingTeam, int offendingIdx, Vector3 foulSpot)
        {
            _isChargingShot = false;
            _isChargingPass = false;
            _pendingKickActive = false;
            _slideTimer = 0f;
            _activePassTeam = -1;
            _activePassByPlayer = false;

            int fouledTeam = 1 - offendingTeam;
            _stats.FreeKicks++;

            bool isHumanOffender = _player != null && offendingTeam == 0 && offendingIdx == 1;
            int[] yellowArr = offendingTeam == 0 ? _redYellowCards : _blueYellowCards;
            bool[] sentOffArr = offendingTeam == 0 ? _redSentOff : _blueSentOff;

            bool secondYellow = false;
            if (yellowArr != null && offendingIdx >= 0 && offendingIdx < yellowArr.Length)
            {
                yellowArr[offendingIdx]++;
                secondYellow = yellowArr[offendingIdx] >= 2;
            }

            if (isHumanOffender)
            {
                _stats.PlayerFoulsCommitted++;
                if (secondYellow)
                {
                    _stats.PlayerRedCards++;
                    _playerSinBinTimer = 10f;
                    SetCallout(SportLoc.L("🟥 KIRMIZI KART! (2. Sarı · 10sn Ceza & Serbest Vuruş)", "🟥 RED CARD! (2nd Yellow · 10s Penalty & Free Kick)"), new Color(0.96f, 0.22f, 0.20f), 2.2f);
                }
                else
                {
                    _stats.PlayerYellowCards++;
                    SetCallout(SportLoc.L("🟨 SARI KART! Arkadan faul — Serbest Vuruş!", "🟨 YELLOW CARD! Tackle from behind — Free Kick!"), new Color(1.0f, 0.84f, 0.16f), 1.9f);
                }
            }
            else if (offendingTeam == 1)
            {
                _stats.BlueFoulsCommitted++;
                if (secondYellow)
                {
                    _stats.BlueRedCards++;
                    if (sentOffArr != null && offendingIdx < sentOffArr.Length) sentOffArr[offendingIdx] = true;
                    if (_blue != null && offendingIdx < _blue.Length && _blue[offendingIdx] != null)
                    {
                        _blue[offendingIdx].gameObject.SetActive(false);
                    }
                    SetCallout(SportLoc.L("🟥 RAKİBE KIRMIZI KART! Rakip eksik kaldı!", "🟥 RIVAL RED CARD! Opponent sent off!"), new Color(0.96f, 0.30f, 0.24f), 2.1f);
                }
                else
                {
                    _stats.BlueYellowCards++;
                    SetCallout(SportLoc.L("🟨 RAKİBE SARI KART! Serbest Vuruş kazandın!", "🟨 RIVAL YELLOW CARD! Free Kick awarded!"), new Color(1.0f, 0.86f, 0.22f), 1.8f);
                }
            }
            else if (secondYellow && sentOffArr != null && offendingIdx < sentOffArr.Length)
            {
                sentOffArr[offendingIdx] = true;
                if (_red != null && offendingIdx < _red.Length && _red[offendingIdx] != null)
                {
                    _red[offendingIdx].gameObject.SetActive(false);
                }
            }

            if (_player != null)
            {
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: secondYellow);
            }

            BeginRestart(FootballMatchPhase.FreeKick, fouledTeam, foulSpot);
        }

        private void BeginRestart(FootballMatchPhase phase, int takingTeam, Vector3 spot)
        {
            _phase = phase;
            _phaseTimer = 0.95f;
            _restartTeam = takingTeam;
            _restartSpot = new Vector3(
                Mathf.Clamp(spot.x, -HalfW + 0.35f, HalfW - 0.35f),
                BallRadius,
                Mathf.Clamp(spot.z, -HalfL + 0.45f, HalfL - 0.45f));
            _ballPos = _restartSpot;
            _ballVel = Vector3.zero;
            _ballCurveAccel = Vector3.zero;
            _carrierTeam = -1;
            _activePassTeam = -1;
            _activePassByPlayer = false;
            _isChargingShot = false;
            _isChargingPass = false;
            _pendingKickActive = false;
            _blueGkDiving = false;
            _blueGkPendingDive = false;
            _redGkDiving = false;
            _redGkPendingDive = false;
            if (_ballTrail != null) _ballTrail.Clear();
            HudRevision++;
        }

        private void ExecuteRestartKick()
        {
            float attackDir = _restartTeam == 0 ? 1f : -1f;
            _ballPos = _restartSpot;
            _lastTouchTeam = _restartTeam;
            _lastTouchIdx = 1;

            if (_phase == FootballMatchPhase.GoalKick)
            {
                ProceduralHumanoid gk = (_restartTeam == 0 ? _red : _blue)[0];
                if (gk != null)
                {
                    gk.PlaySportAnim(SportAnimKind.SoccerKick, 0.48f);
                }
                Vector3 target = new Vector3(Random.Range(-3.2f, 3.2f), 0f, attackDir * 2.0f);
                Vector3 delta = target - _ballPos;
                float t = Mathf.Clamp(delta.magnitude / 11.2f, 0.45f, 0.85f);
                _ballVel = new Vector3(delta.x / t, 4.2f, delta.z / t);
                _carrierTeam = -1;
                _actionTimer = 0.32f;
                PlayKickSound(0.50f, alwaysHear: _player != null);
            }
            else if (_phase == FootballMatchPhase.CornerKick)
            {
                // Swing a dangerous cross into the penalty area!
                Vector3 boxTarget = new Vector3(Random.Range(-2.2f, 2.2f), 0.9f, attackDir * (HalfL - 2.6f));
                Vector3 delta = boxTarget - _ballPos;
                float t = Mathf.Clamp(delta.magnitude / 10.8f, 0.38f, 0.72f);
                _ballVel = new Vector3(delta.x / t, 4.6f, delta.z / t);
                _ballCurveAccel = new Vector3(-Mathf.Sign(_restartSpot.x) * 3.2f, 0f, 0f);
                _carrierTeam = -1;
                _actionTimer = 0.25f;
                PlayKickSound(0.48f, alwaysHear: _player != null);
            }
            else if (_phase == FootballMatchPhase.ThrowIn)
            {
                // Throw cleanly in-field to teammate or player
                Vector3 target = FindBestRestartTarget(_restartTeam, _restartSpot);
                Vector3 delta = target - _ballPos;
                float t = Mathf.Clamp(delta.magnitude / 8.5f, 0.28f, 0.62f);
                _ballVel = new Vector3(delta.x / t, 2.2f, delta.z / t);
                _carrierTeam = -1;
                _actionTimer = 0.20f;
                PlayKickSound(0.32f, alwaysHear: _player != null);
            }
            else // FreeKick
            {
                // If human team gets a free kick near goal, hand ball to player; otherwise pass cleanly in-play
                if (_restartTeam == 0 && _player != null)
                {
                    _playerLocalPos = new Vector3(
                        Mathf.Clamp(_restartSpot.x, -HalfW + 0.8f, HalfW - 0.8f),
                        0f,
                        Mathf.Clamp(_restartSpot.z - 0.55f, -HalfL + 1.2f, HalfL - 1.2f));
                    _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
                    _carrierTeam = 0;
                    _carrierIdx = 1;
                    _stealImmunityTimer = 1.1f;
                }
                else
                {
                    Vector3 target = FindBestRestartTarget(_restartTeam, _restartSpot);
                    Vector3 delta = target - _ballPos;
                    float t = Mathf.Clamp(delta.magnitude / 10.6f, 0.30f, 0.68f);
                    _ballVel = new Vector3(delta.x / t, 2.6f, delta.z / t);
                    _carrierTeam = -1;
                    _actionTimer = 0.22f;
                    PlayKickSound(0.45f, alwaysHear: _player != null);
                }
            }

            _phase = FootballMatchPhase.InPlay;
            HudRevision++;
        }

        private Vector3 FindBestRestartTarget(int teamIdx, Vector3 origin)
        {
            if (teamIdx == 0 && _player != null)
            {
                return new Vector3(
                    Mathf.Clamp(_playerLocalPos.x * 0.7f, -HalfW + 1.6f, HalfW - 1.6f),
                    0f,
                    Mathf.Clamp(_playerLocalPos.z + 1.2f, -HalfL + 2.0f, HalfL - 2.0f));
            }
            ProceduralHumanoid[] team = teamIdx == 0 ? _red : _blue;
            bool[] sentOff = teamIdx == 0 ? _redSentOff : _blueSentOff;
            for (int i = 1; i < team.Length; i++)
            {
                if (sentOff[i] || team[i] == null || !team[i].gameObject.activeSelf) continue;
                Vector3 p = team[i].transform.localPosition;
                if ((p - origin).sqrMagnitude > 2.25f)
                {
                    return new Vector3(Mathf.Clamp(p.x, -HalfW + 1.4f, HalfW - 1.4f), 0f, Mathf.Clamp(p.z, -HalfL + 2.0f, HalfL - 2.0f));
                }
            }
            return new Vector3(0f, 0f, Mathf.Clamp(origin.z, -HalfL + 2.5f, HalfL - 2.5f));
        }

        private void SetCallout(string text, Color color, float duration)
        {
            _statusBannerText = text;
            _statusBannerColor = color;
            _statusBannerTimer = duration;
            HudRevision++;
        }

        private void ResetKickoff(int team)
        {
            _ballPos = new Vector3(0f, BallRadius, 0f);
            _ballVel = Vector3.zero;
            _ballCurveAccel = Vector3.zero;
            _carrierTeam = team;
            _carrierIdx = PickActiveOutfieldIndex(team, preferred: 1);
            _lastTouchTeam = team;
            _lastTouchIdx = _carrierIdx;
            _activePassTeam = -1;
            _activePassByPlayer = false;
            _actionTimer = 0.85f;
            _stealImmunityTimer = 1.0f;
            _isChargingShot = false;
            _shotCharge = 0f;
            _isChargingPass = false;
            _passCharge = 0f;
            _pendingKickActive = false;
            _pendingKickTimer = 0f;
            _blueStunTimer = 0f;
            _wallPassRunTimer = 0f;
            _dashBoostTimer = 0f;
            _slideCooldown = 0f;
            _feintCooldown = 0f;
            _slideTimer = 0f;
            _slideRecoveryTimer = 0f;
            _blueGkDiving = false;
            _blueGkPendingDive = false;
            _redGkDiving = false;
            _redGkPendingDive = false;
            if (_ballTrail != null) _ballTrail.Clear();

            for (int i = 0; i < _red.Length; i++)
            {
                if (_red[i] != null && !_redSentOff[i])
                {
                    _red[i].transform.localPosition = _redHome[i];
                    _red[i].SportCourtVelocity = Vector3.zero;
                    _red[i].transform.localRotation = Quaternion.identity;
                    _redAiTargets[i] = _redHome[i];
                }
            }
            for (int i = 0; i < _blue.Length; i++)
            {
                if (_blue[i] != null && !_blueSentOff[i])
                {
                    _blue[i].transform.localPosition = _blueHome[i];
                    _blue[i].SportCourtVelocity = Vector3.zero;
                    _blue[i].transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    _blueAiTargets[i] = _blueHome[i];
                }
            }

            if (_player != null)
            {
                _playerLocalPos = new Vector3(0f, 0f, team == 0 ? -0.8f : -3.4f);
                _playerLocalRot = Quaternion.identity;
                _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
            }
        }

        private int PickActiveOutfieldIndex(int team, int preferred)
        {
            if (team == 0 && _player != null && preferred == 1) return 1;
            ProceduralHumanoid[] arr = team == 0 ? _red : _blue;
            bool[] sentOff = team == 0 ? _redSentOff : _blueSentOff;
            if (preferred >= 1 && preferred < arr.Length && !sentOff[preferred] && arr[preferred] != null) return preferred;
            for (int i = 1; i < arr.Length; i++)
            {
                if (!sentOff[i] && arr[i] != null) return i;
            }
            return 0;
        }

        private static float ComputeFatigue01(float stamina)
        {
            return stamina < 35f ? Mathf.Clamp01((35f - stamina) / 35f) : 0f;
        }

        private void Update()
        {
            if (_red == null || _blue == null || _ball == null) return;
            if (_player != null && PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_stealImmunityTimer > 0f) _stealImmunityTimer -= dt;
            if (_dashBoostTimer > 0f) _dashBoostTimer -= dt;
            if (_feintCooldown > 0f) _feintCooldown -= dt;
            if (_slideCooldown > 0f) _slideCooldown -= dt;
            if (_slideRecoveryTimer > 0f) _slideRecoveryTimer -= dt;
            if (_wallPassRunTimer > 0f) _wallPassRunTimer -= dt;
            if (_blueStunTimer > 0f) _blueStunTimer -= dt;
            if (_playerSinBinTimer > 0f) _playerSinBinTimer = Mathf.Max(0f, _playerSinBinTimer - dt);

            UpdateGoalkeeperTimers(dt);

            if (_statusBannerTimer > 0f)
            {
                _statusBannerTimer -= dt;
                if (_statusBannerTimer <= 0f) HudRevision++;
            }

            // Full-time idle state
            if (_matchOver || _phase == FootballMatchPhase.FullTime)
            {
                if (_shotAimMarker != null && _shotAimMarker.gameObject.activeSelf) _shotAimMarker.gameObject.SetActive(false);
                IdleTeam(_red);
                IdleTeam(_blue);
                if (_player != null) _player.Humanoid?.SetLocomotion(0f, true, 0f);
                UpdateBallVisual(dt);
                return;
            }

            // Non-InPlay phase state machine (KickOff, GoalCelebration, HalfTime, ThrowIn, GoalKick, CornerKick, FreeKick)
            if (_phase != FootballMatchPhase.InPlay)
            {
                UpdateStoppagePhase(dt);
                return;
            }

            // Advance match clock (player matches only; ambient background pitch runs endlessly)
            if (_player != null)
            {
                float minsPerSec = 45f / Mathf.Max(10f, HalfDurationRealSeconds);
                _matchClockMinutes += dt * minsPerSec;

                int dispMin = Mathf.FloorToInt(_matchClockMinutes);
                if (dispMin != _lastDisplayedMinute)
                {
                    _lastDisplayedMinute = dispMin;
                    UpdateScoreboard();
                    HudRevision++;
                }

                if (_matchHalf == 1 && _matchClockMinutes >= 45f)
                {
                    TriggerHalfTime();
                    return;
                }
                if (_matchHalf == 2 && _matchClockMinutes >= 90f)
                {
                    _matchClockMinutes = 90f;
                    FinishMatch();
                    return;
                }

                // Track live possession seconds
                if (_carrierTeam == 0) _stats.RedPossessionSeconds += dt;
                else if (_carrierTeam == 1) _stats.BluePossessionSeconds += dt;
                else if (_lastTouchTeam == 0) _stats.RedPossessionSeconds += dt * 0.5f;
                else _stats.BluePossessionSeconds += dt * 0.5f;

                UpdatePlayerCharging(dt);
                UpdatePlayerOnPitch(dt);
                UpdateGoalAimReticle();
            }

            UpdateBallAndCarrier(dt);
            if (_phase != FootballMatchPhase.InPlay)
            {
                UpdateBallVisual(dt);
                return;
            }

            // 7 Hz Tactical AI planner (zero allocations)
            _aiTickTimer -= dt;
            if (_aiTickTimer <= 0f)
            {
                _aiTickTimer = AiTickInterval;
                RunTacticalAiTick();
            }

            UpdateAllPlayers(dt);
            UpdateBallVisual(dt);
            CheckHudStateChanged();
        }

        private void UpdateGoalkeeperTimers(float dt)
        {
            if (_blueGkPendingDive)
            {
                _blueGkReactionTimer -= dt;
                if (_blueGkReactionTimer <= 0f)
                {
                    _blueGkPendingDive = false;
                    _blueGkDiving = true;
                    _blueGkDiveTimer = 0.60f;
                    _blueGkDiveTargetX = _blueGkPendingDiveTargetX;
                    if (_blue[0] != null)
                    {
                        float dir = _blueGkDiveTargetX - _blue[0].transform.localPosition.x;
                        _blue[0].PlaySportAnim(SportAnimKind.GoalkeeperDive, 0.92f, dir >= 0f ? -1f : 1f);
                    }
                }
            }
            if (_blueGkDiveTimer > 0f)
            {
                _blueGkDiveTimer -= dt;
                if (_blueGkDiveTimer <= 0f) _blueGkDiving = false;
            }

            if (_redGkPendingDive)
            {
                _redGkReactionTimer -= dt;
                if (_redGkReactionTimer <= 0f)
                {
                    _redGkPendingDive = false;
                    _redGkDiving = true;
                    _redGkDiveTimer = 0.60f;
                    _redGkDiveTargetX = _redGkPendingDiveTargetX;
                    if (_red[0] != null)
                    {
                        float dir = _redGkDiveTargetX - _red[0].transform.localPosition.x;
                        _red[0].PlaySportAnim(SportAnimKind.GoalkeeperDive, 0.92f, dir >= 0f ? 1f : -1f);
                    }
                }
            }
            if (_redGkDiveTimer > 0f)
            {
                _redGkDiveTimer -= dt;
                if (_redGkDiveTimer <= 0f) _redGkDiving = false;
            }
        }

        private void UpdateStoppagePhase(float dt)
        {
            _phaseTimer -= dt;
            if (_shotAimMarker != null && _shotAimMarker.gameObject.activeSelf) _shotAimMarker.gameObject.SetActive(false);

            // Allow stamina to recover during stoppages
            if (_player != null)
            {
                _stamina = Mathf.Min(100f, _stamina + 20f * SportsCareerSimulation.GetStaminaRegenMultiplier() * dt);
                _player.Humanoid?.SetLocomotion(0f, true, 0f);
            }
            RecoverAiStamina(dt, 18f);
            IdleTeam(_red);
            IdleTeam(_blue);
            UpdateBallVisual(dt);

            if (_phaseTimer > 0f) return;

            if (_phase == FootballMatchPhase.KickOff)
            {
                _phase = FootballMatchPhase.InPlay;
                HudRevision++;
            }
            else if (_phase == FootballMatchPhase.GoalCelebration)
            {
                ResetKickoff(_player != null ? (_lastGoalByRed ? 1 : 0) : (_redScore + _blueScore) % 2);
                _phase = FootballMatchPhase.KickOff;
                _phaseTimer = 0.55f;
                if (_player != null) GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                HudRevision++;
            }
            else if (_phase == FootballMatchPhase.HalfTime)
            {
                _matchHalf = 2;
                _matchClockMinutes = 45f;
                _stamina = Mathf.Min(100f, _stamina + 45f);
                for (int i = 0; i < _redStamina.Length; i++) _redStamina[i] = Mathf.Min(100f, _redStamina[i] + 45f);
                for (int i = 0; i < _blueStamina.Length; i++) _blueStamina[i] = Mathf.Min(100f, _blueStamina[i] + 45f);
                ResetKickoff(1); // Blue kicks off 2nd half
                _phase = FootballMatchPhase.KickOff;
                _phaseTimer = 0.65f;
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                SetCallout(SportLoc.L("2. YARI BAŞLADI!", "2ND HALF KICKOFF!"), new Color(0.28f, 0.94f, 0.80f), 1.5f);
                UpdateScoreboard();
                HudRevision++;
            }
            else if (_phase == FootballMatchPhase.ThrowIn || _phase == FootballMatchPhase.GoalKick ||
                     _phase == FootballMatchPhase.CornerKick || _phase == FootballMatchPhase.FreeKick)
            {
                ExecuteRestartKick();
            }
        }

        private void TriggerHalfTime()
        {
            _phase = FootballMatchPhase.HalfTime;
            _phaseTimer = 2.0f;
            _isChargingShot = false;
            _isChargingPass = false;
            _pendingKickActive = false;
            _ballVel = Vector3.zero;
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
            SetCallout(SportLoc.L($"DEVRE ARASI · {_redScore} - {_blueScore}", $"HALF TIME · {_redScore} - {_blueScore}"), new Color(0.98f, 0.84f, 0.28f), 2.0f);
            UpdateScoreboard();
            HudRevision++;
        }

        private void FinishMatch()
        {
            if (_matchOver) return;
            _matchOver = true;
            _phase = FootballMatchPhase.FullTime;
            _isChargingShot = false;
            _isChargingPass = false;
            _pendingKickActive = false;
            _ballVel = Vector3.zero;
            _stats.RedScore = _redScore;
            _stats.BlueScore = _blueScore;
            _stats.RecomputeOutcomeAndRating();
            _playerWonMatch = _stats.Outcome == FootballMatchOutcome.Win;

            GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
            if (_playerWonMatch)
            {
                GameFeelAudio.PlayMilestoneFanfare();
                NeighborhoodReputation.AddReputation(
                    30 + _difficulty.Tier * 10,
                    SportLoc.L($"Halı Saha [{GetLeagueLabel()}] Zaferi!", $"Football [{GetLeagueLabel()}] Victory!"));
            }

            if (!_careerResultRecorded)
            {
                _careerResultRecorded = true;
                SportsCareerSimulation.RecordFootballMatchResult(ref _stats);
                SportMatchEvents.NotifyMatchFinished("sport_football", _playerWonMatch);
            }

            _summaryOverlay.Show(_stats, _difficulty, SportLoc.IsEn);
            UpdateScoreboard();
            HudRevision++;
        }

        private void UpdateBallAndCarrier(float dt)
        {
            if (_carrierTeam >= 0)
            {
                _ballCurveAccel = Vector3.zero;
                if (PlayerHasBall)
                {
                    float speedRatio = Mathf.Clamp01(_playerMoveSpeed / 2.2f);
                    _dribbleStep += dt * (_playerMoveSpeed * 2.15f);
                    float dribbleDist = 0.54f + Mathf.Abs(Mathf.Sin(_dribbleStep)) * speedRatio * 0.18f;
                    _ballPos = _playerLocalPos + (_playerLocalRot * Vector3.forward) * dribbleDist;
                    _ballPos.y = BallRadius;

                    if (_pendingKickActive)
                    {
                        _pendingKickTimer -= dt;
                        if (_pendingKickTimer <= 0f) ReleasePendingKick();
                    }
                    else if (_stealImmunityTimer <= 0f && _blueStunTimer <= 0f)
                    {
                        float tackleRadius = _difficulty.AiTackleRadius;
                        for (int b = 1; b < _blue.Length; b++)
                        {
                            if (_blueSentOff[b] || _blue[b] == null || !_blue[b].gameObject.activeSelf) continue;
                            Vector3 d = _blue[b].transform.localPosition - _playerLocalPos;
                            d.y = 0f;
                            if (d.magnitude < tackleRadius)
                            {
                                // Check if AI tackled clumsily from behind!
                                Vector3 aiFwd = _blue[b].transform.localRotation * Vector3.forward;
                                Vector3 playerFwd = _playerLocalRot * Vector3.forward;
                                Vector3 fromPlayerToAi = d.normalized;
                                bool fromBehind = Vector3.Dot(fromPlayerToAi, playerFwd) < -0.45f && Vector3.Dot(aiFwd, playerFwd) > 0.35f;
                                if (_player != null && fromBehind && Random.value < 0.22f)
                                {
                                    CallFoul(1, b, _playerLocalPos);
                                    return;
                                }

                                _isChargingShot = false;
                                _isChargingPass = false;
                                _carrierTeam = 1;
                                _carrierIdx = b;
                                _lastTouchTeam = 1;
                                _lastTouchIdx = b;
                                _activePassTeam = -1;
                                _activePassByPlayer = false;
                                _actionTimer = Random.Range(_difficulty.AiDecisionMinSec, _difficulty.AiDecisionMaxSec);
                                _blue[b].PlaySportAnim(SportAnimKind.SoccerSteal, 0.40f);
                                PlayKickSound(0.35f, alwaysHear: true);
                                HudRevision++;
                                break;
                            }
                        }
                    }
                }
                else
                {
                    UpdateAiCarrier(dt);
                }
            }
            else
            {
                // Ball in flight / rolling with gravity + Magnus curve
                _ballVel += _ballCurveAccel * dt;
                _ballCurveAccel *= Mathf.Exp(-1.6f * dt);
                _ballVel.y -= 11.8f * dt;
                _ballPos += _ballVel * dt;

                if (_ballPos.y < BallRadius)
                {
                    _ballPos.y = BallRadius;
                    _ballCurveAccel *= 0.25f;
                    if (Mathf.Abs(_ballVel.y) > 1.4f)
                    {
                        _ballVel.y = -_ballVel.y * 0.50f;
                        PlayKickSound(0.22f);
                        if (_player != null)
                        {
                            SportsArenaAtmosphere.SpawnTurfKickPuff(transform.TransformPoint(_ballPos), heavy: false);
                        }
                    }
                    else
                    {
                        _ballVel.y = 0f;
                    }
                    _ballVel.x *= Mathf.Exp(-1.75f * dt);
                    _ballVel.z *= Mathf.Exp(-1.75f * dt);
                }

                CheckProactiveGoalkeeperDive();

                // Goal line check
                if (Mathf.Abs(_ballPos.z) >= HalfL - 0.52f && Mathf.Abs(_ballPos.z) <= HalfL + 0.85f)
                {
                    bool towardBlue = _ballPos.z > 0f && _ballVel.z > 0.6f;
                    bool towardRed = _ballPos.z < 0f && _ballVel.z < -0.6f;
                    if (towardBlue || towardRed)
                    {
                        if (TryResolveGoalLineEvents(towardBlue)) return;
                    }
                }

                // Out-of-play boundary checks (Throw-in, Goal Kick, Corner Kick in player match; board bounce in ambient mode)
                if (Mathf.Abs(_ballPos.x) > HalfW)
                {
                    if (_player != null)
                    {
                        _stats.ThrowIns++;
                        int takingTeam = 1 - _lastTouchTeam;
                        GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                        SetCallout(takingTeam == 0 ? SportLoc.L("TAÇ ATIŞI · KIRMIZI", "THROW-IN · RED") : SportLoc.L("TAÇ ATIŞI · RAKİP", "THROW-IN · RIVAL"), new Color(0.45f, 0.86f, 1.0f), 1.1f);
                        BeginRestart(FootballMatchPhase.ThrowIn, takingTeam, _ballPos);
                        return;
                    }
                    _ballPos.x = Mathf.Sign(_ballPos.x) * (HalfW - BallRadius);
                    _ballVel.x = -_ballVel.x * 0.65f;
                }

                bool insideGoalMouth = Mathf.Abs(_ballPos.x) <= GoalHalfW && _ballPos.y <= CrossbarY;
                if (Mathf.Abs(_ballPos.z) > HalfL && !insideGoalMouth)
                {
                    if (_player != null)
                    {
                        HandleEndlineOutOfPlay(_ballPos.z > 0f);
                        return;
                    }
                    _ballPos.z = Mathf.Sign(_ballPos.z) * (HalfL - BallRadius);
                    _ballVel.z = -_ballVel.z * 0.62f;
                }

                _actionTimer -= dt;
                if (_actionTimer <= 0f && _ballPos.y < 1.15f)
                {
                    TryClaimBall();
                }
            }
        }

        private void HandleEndlineOutOfPlay(bool blueEnd)
        {
            float goalSign = blueEnd ? 1f : -1f;
            bool attackingTouchedLast = (blueEnd && _lastTouchTeam == 0) || (!blueEnd && _lastTouchTeam == 1);
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);

            if (attackingTouchedLast)
            {
                _stats.GoalKicks++;
                int defTeam = blueEnd ? 1 : 0;
                SetCallout(defTeam == 0 ? SportLoc.L("KALE VURUŞU · KIRMIZI", "GOAL KICK · RED") : SportLoc.L("KALE VURUŞU · RAKİP", "GOAL KICK · RIVAL"), new Color(0.55f, 0.88f, 1.0f), 1.15f);
                BeginRestart(FootballMatchPhase.GoalKick, defTeam, new Vector3(0f, BallRadius, goalSign * (HalfL - 1.4f)));
            }
            else
            {
                _stats.Corners++;
                int atkTeam = blueEnd ? 0 : 1;
                float cornerX = (_ballPos.x >= 0f ? 1f : -1f) * (HalfW - 0.45f);
                SetCallout(atkTeam == 0 ? SportLoc.L("KORNER · KIRMIZI!", "CORNER KICK · RED!") : SportLoc.L("KORNER · RAKİP!", "CORNER KICK · RIVAL!"), new Color(1.0f, 0.84f, 0.26f), 1.25f);
                BeginRestart(FootballMatchPhase.CornerKick, atkTeam, new Vector3(cornerX, BallRadius, goalSign * (HalfL - 0.45f)));
            }
        }

        private void UpdateAiCarrier(float dt)
        {
            ProceduralHumanoid[] team = _carrierTeam == 0 ? _red : _blue;
            ProceduralHumanoid[] opps = _carrierTeam == 0 ? _blue : _red;
            bool[] oppSentOff = _carrierTeam == 0 ? _blueSentOff : _redSentOff;
            float[] teamStamina = _carrierTeam == 0 ? _redStamina : _blueStamina;

            ProceduralHumanoid carrier = team[_carrierIdx];
            if (carrier == null || !carrier.gameObject.activeSelf)
            {
                _carrierTeam = -1;
                return;
            }

            float attackDir = _carrierTeam == 0 ? 1f : -1f;
            Vector3 cPos = carrier.transform.localPosition;
            Vector3 goalTarget = new Vector3(Mathf.Sin(Time.time * 1.1f + _carrierIdx) * 1.8f, 0f, attackDir * (HalfL - 0.6f));
            Vector3 toGoal = goalTarget - cPos;
            toGoal.y = 0f;
            Vector3 runDir = toGoal.sqrMagnitude > 0.01f ? toGoal.normalized : new Vector3(0f, 0f, attackDir);

            float fatigue = ComputeFatigue01(teamStamina[_carrierIdx]);
            float baseSpd = (_carrierTeam == 1 && _player != null) ? _difficulty.AiMoveSpeed : 3.65f;
            float npcSpeed = baseSpd * (1f - fatigue * 0.18f);
            MoveNpc(carrier, cPos + runDir * 2.8f, _pendingKickActive ? npcSpeed * 0.25f : npcSpeed, dt);
            teamStamina[_carrierIdx] = Mathf.Max(0f, teamStamina[_carrierIdx] - 9f * dt);

            _dribbleStep += dt * (_pendingKickActive ? 0f : 7f);
            _ballPos = carrier.transform.localPosition + carrier.transform.localRotation * Vector3.forward * (0.52f + Mathf.Abs(Mathf.Sin(_dribbleStep)) * (_pendingKickActive ? 0f : 0.22f));
            _ballPos.y = BallRadius;

            if (_pendingKickActive)
            {
                _pendingKickTimer -= dt;
                if (_pendingKickTimer <= 0f) ReleasePendingKick();
                return;
            }

            _actionTimer -= dt;
            float distToGoalZ = Mathf.Abs(attackDir * HalfL - carrier.transform.localPosition.z);

            if (_actionTimer <= 0f || distToGoalZ < 5.4f)
            {
                bool shoot = distToGoalZ < 7.6f || Random.value < 0.36f;
                carrier.PlaySportAnim(SportAnimKind.SoccerKick, 0.48f);

                float pressure = FootballTacticalAI.ComputeOpponentPressure01(
                    cPos, opps, oppSentOff,
                    includeHumanAtIndex1: _carrierTeam == 1 && _player != null,
                    humanPos: _playerLocalPos);

                Vector3 kickVel;
                Vector3 kickCurve;
                if (shoot)
                {
                    float baseErr = _carrierTeam == 1 ? _difficulty.AiShotErrorMeters : 0.68f;
                    float shotErr = FootballTacticalAI.ComputeShotErrorMeters(0.68f, false, false, pressure, 0.05f, fatigue, baseErr);
                    float aimX = Random.Range(-GoalHalfW - 0.18f, GoalHalfW + 0.18f) + Random.Range(-shotErr, shotErr);
                    float aimY = Mathf.Clamp(Random.Range(0.45f, 1.95f) + Random.Range(-shotErr * 0.45f, shotErr * 0.65f), 0.26f, 2.75f);

                    Vector3 shotTarget = new Vector3(aimX, aimY, attackDir * (HalfL + 0.65f));
                    Vector3 delta = shotTarget - _ballPos;
                    float shotSpd = (_carrierTeam == 1 ? _difficulty.AiShotSpeed : 13.6f) * (1f - fatigue * 0.12f);
                    float flightTime = Mathf.Clamp(delta.magnitude / shotSpd, 0.34f, 0.82f);
                    kickVel = new Vector3(delta.x / flightTime, (delta.y + 0.5f * 11.8f * flightTime * flightTime) / flightTime, delta.z / flightTime);
                    kickVel.y = Mathf.Clamp(kickVel.y, 1.4f, 8.6f);
                    kickCurve = new Vector3(Random.Range(-2.4f, 2.4f), 0f, 0f);
                    _lastShotKmh = Mathf.Clamp(kickVel.magnitude * 4.2f, 45f, 122f);
                    if (_lastShotKmh > _stats.PeakShotKmh) _stats.PeakShotKmh = _lastShotKmh;

                    bool onTarget = PredictShotOnTarget(_ballPos, kickVel, kickCurve, attackDir * HalfL);
                    _activeShotTeam = _carrierTeam;
                    _activeShotByPlayer = false;
                    _activeShotCountedOnTarget = onTarget;
                    if (_carrierTeam == 0)
                    {
                        _stats.RedShots++;
                        if (onTarget) _stats.RedShotsOnTarget++;
                    }
                    else
                    {
                        _stats.BlueShots++;
                        if (onTarget) _stats.BlueShotsOnTarget++;
                    }
                    _activePassTeam = -1;
                    _activePassByPlayer = false;
                }
                else
                {
                    Vector3 targetMatePos;
                    if (_carrierTeam == 0 && _player != null)
                    {
                        targetMatePos = _playerLocalPos + new Vector3(0f, 0f, 1.6f);
                    }
                    else
                    {
                        int mateIdx = PickActiveOutfieldIndex(_carrierTeam, _carrierIdx == 1 ? 2 : 1);
                        ProceduralHumanoid mate = team[mateIdx];
                        targetMatePos = (mate != null ? mate.transform.localPosition : Vector3.zero) + new Vector3(0f, 0f, attackDir * 2.1f);
                    }

                    float dist = Vector3.Distance(_ballPos, targetMatePos);
                    float baseErr = _carrierTeam == 1 ? _difficulty.AiPassErrorMeters : 0.72f;
                    float passErr = FootballTacticalAI.ComputePassErrorMeters(dist, pressure, 0.05f, fatigue, baseErr);
                    targetMatePos.x = Mathf.Clamp(targetMatePos.x + Random.Range(-passErr, passErr), -HalfW - 0.55f, HalfW + 0.55f);
                    targetMatePos.z = Mathf.Clamp(targetMatePos.z + Random.Range(-passErr * 0.5f, passErr * 0.5f), -HalfL + 1.0f, HalfL - 1.0f);

                    Vector3 delta = targetMatePos - _ballPos;
                    float passTime = Mathf.Clamp(delta.magnitude / 10.2f, 0.30f, 0.80f);
                    kickVel = new Vector3(delta.x / passTime, 1.65f, delta.z / passTime);
                    kickCurve = Vector3.zero;

                    if (_carrierTeam == 0)
                    {
                        _stats.RedPassesAttempted++;
                        _lastRedPasserIdx = _carrierIdx;
                        _lastRedPassTime = Time.time;
                    }
                    else
                    {
                        _stats.BluePassesAttempted++;
                    }
                    _activePassTeam = _carrierTeam;
                    _activePassByPlayer = false;
                }

                _lastTouchTeam = _carrierTeam;
                _lastTouchIdx = _carrierIdx;
                QueueSyncedKick(kickVel, kickCurve, 0.14f, 0.22f, shoot ? 0.55f : 0.36f, alwaysHear: false);
            }
        }

        private void CheckProactiveGoalkeeperDive()
        {
            // Blue GK (+HalfL) with reaction delay
            if (!_blueGkDiving && !_blueGkPendingDive && _ballVel.z > 7.2f && _ballPos.z > 1.8f && _ballPos.z < HalfL - 1.0f)
            {
                float tToGoal = (HalfL - 0.85f - _ballPos.z) / Mathf.Max(1f, _ballVel.z);
                if (tToGoal > 0.06f && tToGoal < 0.62f && _blue[0] != null)
                {
                    float predX = _ballPos.x + _ballVel.x * tToGoal + 0.5f * _ballCurveAccel.x * tToGoal * tToGoal;
                    if (Mathf.Abs(predX) <= GoalHalfW + 0.6f)
                    {
                        float gkX = _blue[0].transform.localPosition.x;
                        float deltaX = predX - gkX;
                        if (Mathf.Abs(deltaX) > 0.48f)
                        {
                            _blueGkPendingDive = true;
                            _blueGkReactionTimer = _difficulty.GkReactionDelaySec;
                            float maxReach = _difficulty.GkDiveReach;
                            _blueGkPendingDiveTargetX = Mathf.Clamp(gkX + Mathf.Clamp(deltaX, -maxReach, maxReach), -GoalHalfW + 0.25f, GoalHalfW - 0.25f);
                        }
                    }
                }
            }

            // Red GK (-HalfL) with reaction delay
            if (!_redGkDiving && !_redGkPendingDive && _ballVel.z < -7.2f && _ballPos.z < -1.8f && _ballPos.z > -HalfL + 1.0f)
            {
                float tToGoal = (-HalfL + 0.85f - _ballPos.z) / Mathf.Min(-1f, _ballVel.z);
                if (tToGoal > 0.06f && tToGoal < 0.62f && _red[0] != null)
                {
                    float predX = _ballPos.x + _ballVel.x * tToGoal;
                    if (Mathf.Abs(predX) <= GoalHalfW + 0.6f)
                    {
                        float gkX = _red[0].transform.localPosition.x;
                        float deltaX = predX - gkX;
                        if (Mathf.Abs(deltaX) > 0.48f)
                        {
                            _redGkPendingDive = true;
                            _redGkReactionTimer = 0.20f;
                            _redGkPendingDiveTargetX = Mathf.Clamp(gkX + Mathf.Clamp(deltaX, -1.55f, 1.55f), -GoalHalfW + 0.25f, GoalHalfW - 0.25f);
                        }
                    }
                }
            }
        }

        private bool TryResolveGoalLineEvents(bool towardBlue)
        {
            float absX = Mathf.Abs(_ballPos.x);
            float goalSign = towardBlue ? 1f : -1f;

            // 1. Goalkeeper diving save / parry rebound
            if (Mathf.Abs(_ballPos.z) < HalfL + 0.06f && absX <= GoalHalfW)
            {
                ProceduralHumanoid gk = towardBlue ? _blue[0] : _red[0];
                if (gk != null && _ballPos.y <= 1.98f)
                {
                    float gkX = gk.transform.localPosition.x;
                    float gkReach = towardBlue ? _difficulty.GkSaveReach : 0.90f;
                    if (Mathf.Abs(_ballPos.x - gkX) <= gkReach)
                    {
                        float shotSpeed = _ballVel.magnitude;
                        if (_activeShotTeam != -1 && !_activeShotCountedOnTarget)
                        {
                            if (_activeShotTeam == 0)
                            {
                                _stats.RedShotsOnTarget++;
                                if (_activeShotByPlayer) _stats.PlayerShotsOnTarget++;
                            }
                            else
                            {
                                _stats.BlueShotsOnTarget++;
                            }
                            _activeShotCountedOnTarget = true;
                        }
                        _activeShotTeam = -1;
                        _lastTouchTeam = towardBlue ? 1 : 0;
                        _lastTouchIdx = 0;
                        _activePassTeam = -1;
                        _activePassByPlayer = false;
                        PlayKickSound(0.55f, alwaysHear: _player != null);

                        if (shotSpeed >= 15.6f)
                        {
                            // Parry rebound (can also deflect past endline for a corner!)
                            float deflectX = Mathf.Sign(_ballPos.x - gkX + 0.01f) * Random.Range(2.4f, 4.6f);
                            _ballPos.z = goalSign * (HalfL - 0.85f);
                            _ballVel = new Vector3(deflectX, Random.Range(2.4f, 3.8f), -goalSign * Random.Range(3.2f, 6.8f));
                            _ballCurveAccel = Vector3.zero;
                            _actionTimer = 0.16f;
                            GameFeelAudio.SpawnBurst(transform.TransformPoint(_ballPos), new Color(1f, 0.92f, 0.52f), count: 9, spread: 0.4f);
                            if (_player != null)
                            {
                                _cameraRig?.AddShake(0.11f, 0.15f);
                                SetCallout(towardBlue ? SportLoc.L("KALECİ ÇELDİ · RİBAUND!", "KEEPER PARRIED · REBOUND!") : SportLoc.L("KALECİN KURTARDI!", "KEEPER SAVE!"), new Color(0.98f, 0.78f, 0.28f), 1.25f);
                            }
                        }
                        else
                        {
                            gk.PlaySportAnim(SportAnimKind.SoccerKick, 0.45f);
                            _ballPos.z = goalSign * (HalfL - 1.0f);
                            _ballVel = new Vector3(Random.Range(-3.0f, 3.0f), 3.6f, -goalSign * 9.2f);
                            _ballCurveAccel = Vector3.zero;
                            _actionTimer = 0.35f;
                            if (_player != null)
                            {
                                SetCallout(towardBlue ? SportLoc.L("KALECİ TUTTU!", "KEEPER CAUGHT IT!") : SportLoc.L("HARİKA KURTARIŞ!", "GREAT SAVE!"), new Color(0.42f, 0.82f, 1.0f), 1.0f);
                            }
                        }
                        return true;
                    }
                }
            }

            bool inGoalFrameForLine = absX <= GoalHalfW - 0.04f && _ballPos.y <= CrossbarY - 0.04f;
            float lineThreshold = inGoalFrameForLine ? (HalfL - BallRadius) : (HalfL + 0.08f);
            if (Mathf.Abs(_ballPos.z) < lineThreshold) return false;

            // 2. Post or Crossbar Clang
            bool hitPost = absX >= GoalHalfW - 0.16f && absX <= GoalHalfW + 0.22f && _ballPos.y <= CrossbarY + 0.22f;
            bool hitCrossbar = absX < GoalHalfW && _ballPos.y >= CrossbarY - 0.16f && _ballPos.y <= CrossbarY + 0.26f;
            if (hitPost || hitCrossbar)
            {
                _activeShotTeam = -1;
                _ballPos.z = goalSign * (HalfL - 0.28f);
                _ballVel = new Vector3(-_ballVel.x * 0.45f + Random.Range(-2.2f, 2.2f), Random.Range(2.4f, 4.2f), -goalSign * Mathf.Clamp(_ballVel.magnitude * 0.42f, 4.5f, 8.2f));
                _ballCurveAccel = Vector3.zero;
                _actionTimer = 0.16f;
                if (_player != null || IsPlayerNear(26f))
                {
                    GameFeelAudio.PlayGoalpostClang();
                    GameFeelAudio.SpawnBurst(transform.TransformPoint(_ballPos), new Color(1f, 0.94f, 0.70f), count: 10, spread: 0.45f);
                }
                if (_player != null)
                {
                    _cameraRig?.AddShake(0.18f, 0.22f);
                    SetCallout(SportLoc.L("DİREKTEN DÖNDÜ!", "OFF THE WOODWORK!"), new Color(1.0f, 0.62f, 0.22f), 1.35f);
                }
                return true;
            }

            // 3. Over the crossbar -> Goal Kick
            if (absX <= GoalHalfW && _ballPos.y > CrossbarY + 0.26f)
            {
                if (_player != null)
                {
                    _stats.GoalKicks++;
                    GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                    SetCallout(SportLoc.L("ÜSTTEN AUT! · Kale Vuruşu", "OVER THE BAR! · Goal Kick"), new Color(0.96f, 0.46f, 0.36f), 1.35f);
                    BeginRestart(FootballMatchPhase.GoalKick, towardBlue ? 1 : 0, new Vector3(0f, BallRadius, goalSign * (HalfL - 1.4f)));
                }
                else
                {
                    _ballPos.z = goalSign * (HalfL - 1.2f);
                    _ballPos.y = BallRadius;
                    _ballVel = new Vector3(Random.Range(-2.5f, 2.5f), 3.4f, -goalSign * 8.5f);
                    _ballCurveAccel = Vector3.zero;
                    _actionTimer = 0.35f;
                }
                return true;
            }

            // 4. Clean GOAL
            if (absX <= GoalHalfW)
            {
                if (_activeShotTeam != -1 && !_activeShotCountedOnTarget)
                {
                    if (_activeShotTeam == 0)
                    {
                        _stats.RedShotsOnTarget++;
                        if (_activeShotByPlayer) _stats.PlayerShotsOnTarget++;
                    }
                    else
                    {
                        _stats.BlueShotsOnTarget++;
                    }
                    _activeShotCountedOnTarget = true;
                }
                _activeShotTeam = -1;
                HandleGoalScored(towardBlue);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Simulates the ballistic + Magnus curve trajectory of a shot to the goal plane (z = targetGoalZ)
        /// and returns true only if the ball would cross strictly inside the goal frame.
        /// </summary>
        private static bool PredictShotOnTarget(Vector3 startPos, Vector3 initialVel, Vector3 curveAccel, float targetGoalZ)
        {
            float dz = targetGoalZ - startPos.z;
            if (Mathf.Abs(initialVel.z) < 0.1f || Mathf.Sign(initialVel.z) != Mathf.Sign(dz))
            {
                return false;
            }

            Vector3 p = startPos;
            Vector3 v = initialVel;
            Vector3 curve = curveAccel;
            const float stepDt = 0.02f;
            float maxTime = Mathf.Clamp(Mathf.Abs(dz) / Mathf.Max(1f, Mathf.Abs(initialVel.z)) * 1.45f, 0.2f, 2.5f);
            float elapsed = 0f;
            float goalSign = Mathf.Sign(targetGoalZ);

            while (elapsed < maxTime)
            {
                Vector3 prevP = p;
                v.y -= 11.8f * stepDt;
                v += curve * stepDt;
                p += v * stepDt;
                if (p.y < BallRadius)
                {
                    p.y = BallRadius;
                    if (v.y < -0.5f) v.y = -v.y * 0.56f;
                    else v.y = 0f;
                    v.x *= 0.94f;
                    v.z *= 0.94f;
                    curve *= 0.5f;
                }
                elapsed += stepDt;

                if ((goalSign > 0f && p.z >= targetGoalZ) || (goalSign < 0f && p.z <= targetGoalZ))
                {
                    float span = p.z - prevP.z;
                    float frac = Mathf.Abs(span) > 1e-5f ? Mathf.Clamp01((targetGoalZ - prevP.z) / span) : 1f;
                    float crossX = Mathf.Lerp(prevP.x, p.x, frac);
                    float crossY = Mathf.Lerp(prevP.y, p.y, frac);
                    return Mathf.Abs(crossX) <= GoalHalfW - 0.06f && crossY >= 0f && crossY <= CrossbarY - 0.06f;
                }
            }
            return false;
        }

        private void UpdatePlayerCharging(float dt)
        {
            if (!PlayerHasBall)
            {
                _isChargingShot = false;
                _isChargingPass = false;
                _shotCharge = 0f;
                _passCharge = 0f;
                return;
            }

            if (_isChargingShot)
            {
                _shotCharge += dt / 0.82f;
                if (_shotCharge >= 1.0f)
                {
                    _shotCharge = 1.0f;
                    TriggerPrimaryRelease(0.85f);
                }
            }
            if (_isChargingPass)
            {
                _passCharge = Mathf.Min(1f, _passCharge + dt / 0.55f);
            }
        }

        private void UpdateGoalAimReticle()
        {
            if (_shotAimMarker == null) return;
            bool show = PlayerHasBall && (_isChargingShot || _playerLocalPos.z > -1.5f);
            if (_shotAimMarker.gameObject.activeSelf != show)
            {
                _shotAimMarker.gameObject.SetActive(show);
            }
            if (!show) return;

            float aimInput = InputHub.Instance != null ? InputHub.Instance.MoveInput.x : 0f;
            float gkX = (_blue != null && _blue.Length > 0 && _blue[0] != null) ? _blue[0].transform.localPosition.x : 0f;
            float aimX = Mathf.Abs(aimInput) >= 0.14f
                ? Mathf.Clamp(aimInput, -1f, 1f) * (GoalHalfW - 0.16f)
                : (gkX >= 0f ? -GoalHalfW * 0.74f : GoalHalfW * 0.74f);
            float aimY = _isChargingShot ? Mathf.Lerp(0.55f, 1.72f, _shotCharge) : 0.72f;
            _shotAimMarker.localPosition = new Vector3(aimX, aimY, HalfL - 0.16f);
            float pulse = _isChargingShot ? Mathf.Lerp(1.12f, 0.76f, _shotCharge) : (0.92f + Mathf.Sin(Time.time * 6f) * 0.08f);
            _shotAimMarker.localScale = Vector3.one * pulse;
        }

        private void HandleGoalScored(bool redScored)
        {
            _lastGoalByRed = redScored;
            if (redScored) _redScore++; else _blueScore++;
            UpdateScoreboard();

            _phase = FootballMatchPhase.GoalCelebration;
            _phaseTimer = 1.75f;
            _ballVel *= 0.18f;
            _ballCurveAccel = Vector3.zero;
            _isChargingShot = false;
            _isChargingPass = false;
            _pendingKickActive = false;
            _pendingKickTimer = 0f;
            _blueStunTimer = 0f;
            _wallPassRunTimer = 0f;
            _dashBoostTimer = 0f;
            _slideCooldown = 0f;
            _feintCooldown = 0f;

            ProceduralHumanoid[] winners = redScored ? _red : _blue;
            for (int i = 0; i < winners.Length; i++)
            {
                if (winners[i] != null && winners[i].gameObject.activeSelf)
                {
                    winners[i].PlaySportAnim(SportAnimKind.VictoryJump, 0.72f);
                }
            }

            if (_player != null)
            {
                GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);
                if (redScored)
                {
                    if (_lastTouchTeam == 0 && _lastTouchIdx == 1)
                    {
                        _stats.PlayerGoals++;
                    }
                    else if (_lastRedPasserIdx == 1 && Time.time - _lastRedPassTime <= 5.5f)
                    {
                        _stats.PlayerAssists++;
                    }

                    _player.Humanoid?.PlaySportAnim(SportAnimKind.VictoryJump, 0.82f);
                    GameFeelAudio.PlayCrowdCheer(bigCheer: true);
                    _cameraRig?.AddShake(0.20f, 0.26f);
                    if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                    {
                        SaveManager.Instance.Data.footballGoalsScored++;
                    }
                    SetCallout(SportLoc.L($"GOOOL! · {Mathf.RoundToInt(_lastShotKmh)} km/s", $"GOAL! · {Mathf.RoundToInt(_lastShotKmh)} km/h"), new Color(1.0f, 0.85f, 0.22f), 1.8f);
                }
                else
                {
                    SetCallout(SportLoc.L("Rakip Gol Attı!", "Rival Scored!"), new Color(0.95f, 0.36f, 0.32f), 1.7f);
                }
                HudRevision++;
            }

            if (_player != null || IsPlayerNear(26f))
            {
                Vector3 goalWorld = transform.TransformPoint(_ballPos + Vector3.up * 0.8f);
                SportsArenaAtmosphere.PulseNearestNet(goalWorld, maxDist: 4.5f);
                SportsArenaAtmosphere.CelebrateEvent(transform.position, "football", redScored, bigPlay: true);
                GameFeelAudio.SpawnBurst(
                    goalWorld,
                    redScored ? new Color(0.95f, 0.25f, 0.20f) : new Color(0.22f, 0.56f, 0.98f),
                    count: 18, spread: 0.80f);
            }
        }

        private void UpdatePlayerOnPitch(float dt)
        {
            Vector2 move = InputHub.Instance != null ? InputHub.Instance.MoveInput : Vector2.zero;
            bool sprintHeld = InputHub.Instance != null && InputHub.Instance.SprintHeld;

            if (sprintHeld && !_wasSprintHeld && PlayerHasBall && !_isChargingShot)
            {
                TryPlayerFeint();
            }
            _wasSprintHeld = sprintHeld;

            // Active Slide Tackle
            if (_slideTimer > 0f)
            {
                _slideTimer -= dt;
                float slideSpd = Mathf.Lerp(2.4f, 8.2f, Mathf.Clamp01(_slideTimer / 0.46f));
                _playerLocalPos += _slideDir * (slideSpd * dt);
                _playerLocalPos.x = Mathf.Clamp(_playerLocalPos.x, -HalfW + 0.65f, HalfW - 0.65f);
                _playerLocalPos.z = Mathf.Clamp(_playerLocalPos.z, -HalfL + 0.95f, HalfL - 0.95f);

                if (!_slideConnected && _carrierTeam == 1 && _blue != null && _carrierIdx < _blue.Length && _blue[_carrierIdx] != null)
                {
                    Vector3 carrierPos = _blue[_carrierIdx].transform.localPosition;
                    Vector3 d = carrierPos - _playerLocalPos;
                    d.y = 0f;
                    if (d.magnitude <= 2.30f)
                    {
                        _slideConnected = true;
                        // Check for clumsy tackle from behind!
                        Vector3 carrierFwd = _blue[_carrierIdx].transform.localRotation * Vector3.forward;
                        bool tackledFromBehind = Vector3.Dot(_slideDir, carrierFwd) > 0.35f && Vector3.Dot((_playerLocalPos - carrierPos).normalized, carrierFwd) < -0.35f;
                        if (tackledFromBehind && Random.value < 0.60f)
                        {
                            CallFoul(0, 1, carrierPos);
                            return;
                        }
                        AwardPlayerSteal(SportLoc.L("TEMİZ KAYARAK MÜDAHALE!", "CLEAN SLIDE TACKLE!"));
                    }
                }
                else if (!_slideConnected && _carrierTeam == -1)
                {
                    Vector3 d = _ballPos - _playerLocalPos;
                    d.y = 0f;
                    if (d.magnitude <= 1.9f && _ballPos.y < 1.1f)
                    {
                        _slideConnected = true;
                        AwardPlayerSteal(SportLoc.L("KAYARAK TOPU ALDIN!", "SLIDING INTERCEPTION!"));
                    }
                }

                if (_slideTimer <= 0f && !_slideConnected)
                {
                    _slideRecoveryTimer = 0.32f;
                }

                _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation * _playerLocalRot);
                _player.Humanoid?.SetLocomotion(0f, true, 0f, transform.TransformDirection(_slideDir), sampleGround: false);
                _player.Humanoid?.SetLookAtPoint(true, _ball.position);
                return;
            }

            bool isMoving = move.sqrMagnitude > 0.08f;
            bool canSprint = sprintHeld && _stamina > 4f && !_isChargingShot && _slideRecoveryTimer <= 0f && _playerSinBinTimer <= 0f;
            if (canSprint && isMoving)
            {
                float drainMul = SportsCareerSimulation.GetStaminaDrainMultiplier();
                _stamina = Mathf.Max(0f, _stamina - 22f * drainMul * dt);
            }
            else
            {
                float regenMul = SportsCareerSimulation.GetStaminaRegenMultiplier();
                _stamina = Mathf.Min(100f, _stamina + (isMoving ? 14f : 28f) * regenMul * dt);
            }

            float fatigue = ComputeFatigue01(_stamina);
            float fatigueSpeedMul = 1f - fatigue * 0.20f;
            float maxSpd = (canSprint ? 6.20f : 4.55f) * SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Football) * fatigueSpeedMul;
            if (_dashBoostTimer > 0f) maxSpd += 2.35f;
            if (_isChargingShot || _isChargingPass) maxSpd *= 0.72f;
            if (_slideRecoveryTimer > 0f) maxSpd *= 0.42f;
            if (_playerSinBinTimer > 0f) maxSpd *= 0.78f;

            Vector3 localDir = new Vector3(move.x, 0f, move.y);
            float mag = Mathf.Clamp01(localDir.magnitude);
            float speed = mag > 0.08f ? mag * maxSpd : 0f;
            _playerMoveSpeed = speed;
            Vector3 worldDir = _player.transform.forward;

            if (speed > 0.05f)
            {
                localDir.Normalize();
                Vector3 prevLocalPos = _playerLocalPos;
                _playerLocalPos += localDir * (speed * dt);
                _playerLocalPos.x = Mathf.Clamp(_playerLocalPos.x, -HalfW + 0.65f, HalfW - 0.65f);
                _playerLocalPos.z = Mathf.Clamp(_playerLocalPos.z, -HalfL + 0.95f, HalfL - 0.95f);
                Vector3 actualMove = _playerLocalPos - prevLocalPos;
                speed = Mathf.Min(speed, actualMove.magnitude / Mathf.Max(0.0001f, dt));
                _playerMoveSpeed = speed;
                float speedKmh = speed * 3.6f;
                if (speedKmh > _stats.PeakSpeedKmh) _stats.PeakSpeedKmh = speedKmh;
                Vector3 moveDir = actualMove.sqrMagnitude > 1e-6f ? actualMove.normalized : localDir;
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                _playerLocalRot = Quaternion.Slerp(_playerLocalRot, targetRot, 1f - Mathf.Exp(-12f * dt));
                worldDir = transform.TransformDirection(moveDir);
            }
            else
            {
                Vector3 toBall = _ballPos - _playerLocalPos;
                toBall.y = 0f;
                if (toBall.sqrMagnitude > 0.05f)
                {
                    Quaternion lookBall = Quaternion.LookRotation(toBall.normalized, Vector3.up);
                    _playerLocalRot = Quaternion.Slerp(_playerLocalRot, lookBall, 1f - Mathf.Exp(-8f * dt));
                }
            }

            _player.TeleportTo(transform.TransformPoint(_playerLocalPos), transform.rotation * _playerLocalRot);
            _player.Humanoid?.SetLocomotion(speed, true, 0f, worldDir, sampleGround: false);
            _player.Humanoid?.SetLookAtPoint(true, _ball.position);
        }

        private void CheckHudStateChanged()
        {
            if (_player == null) return;
            int hash = (_carrierTeam + 2) * 10 + _carrierIdx + ((int)_phase * 100) + (_isChargingShot ? 1000 : 0) + (_isChargingPass ? 2000 : 0) + (_playerSinBinTimer > 0f ? 4000 : 0);
            if (hash != _lastHudStateHash)
            {
                _lastHudStateHash = hash;
                HudRevision++;
            }
        }

        private void TryClaimBall()
        {
            if (_player != null && _slideRecoveryTimer <= 0f)
            {
                Vector3 dp = _playerLocalPos - _ballPos;
                dp.y = 0f;
                if (dp.magnitude < 1.65f)
                {
                    RecordPassCompletionIfValid(0, 1);
                    _carrierTeam = 0;
                    _carrierIdx = 1;
                    _lastTouchTeam = 0;
                    _lastTouchIdx = 1;
                    _stealImmunityTimer = 0.85f;
                    HudRevision++;
                    return;
                }
            }

            float bestDist = 1.15f;
            int bestTeam = -1;
            int bestIdx = -1;

            for (int t = 0; t < 2; t++)
            {
                ProceduralHumanoid[] team = t == 0 ? _red : _blue;
                bool[] sentOff = t == 0 ? _redSentOff : _blueSentOff;
                for (int i = 0; i < team.Length; i++)
                {
                    if (sentOff[i] || team[i] == null || !team[i].gameObject.activeSelf) continue;
                    Vector3 d = team[i].transform.localPosition - _ballPos;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestTeam = t;
                        bestIdx = i;
                    }
                }
            }

            if (bestTeam >= 0)
            {
                RecordPassCompletionIfValid(bestTeam, bestIdx);
                _lastTouchTeam = bestTeam;
                _lastTouchIdx = bestIdx;

                if (bestIdx == 0)
                {
                    ProceduralHumanoid gk = (bestTeam == 0 ? _red : _blue)[0];
                    gk.PlaySportAnim(SportAnimKind.SoccerKick, 0.48f);
                    PlayKickSound(0.45f);
                    float dir = bestTeam == 0 ? 1f : -1f;
                    _ballVel = new Vector3(Random.Range(-3.2f, 3.2f), 3.6f, dir * 8.8f);
                    _ballCurveAccel = Vector3.zero;
                    _actionTimer = 0.42f;
                }
                else
                {
                    _carrierTeam = bestTeam;
                    _carrierIdx = bestIdx;
                    _actionTimer = bestTeam == 1
                        ? Random.Range(_difficulty.AiDecisionMinSec, _difficulty.AiDecisionMaxSec)
                        : Random.Range(0.90f, 1.65f);
                }
            }
        }

        private void RecordPassCompletionIfValid(int claimingTeam, int claimingIdx)
        {
            if (_activePassTeam < 0) return;
            if (claimingTeam == _activePassTeam && claimingIdx != _lastTouchIdx)
            {
                if (claimingTeam == 0)
                {
                    _stats.RedPassesCompleted++;
                    if (_activePassByPlayer) _stats.PlayerPassesCompleted++;
                }
                else
                {
                    _stats.BluePassesCompleted++;
                }
            }
            _activePassTeam = -1;
            _activePassByPlayer = false;
        }

        private void RunTacticalAiTick()
        {
            FootballTacticalAI.PlanOutfieldTeam(
                teamIdx: 0,
                team: _red,
                opponents: _blue,
                roles: _redRoles,
                homes: _redHome,
                staminas: _redStamina,
                sentOff: _redSentOff,
                humanControlsIndex1: _player != null,
                humanPos: _playerLocalPos,
                ballPos: _ballPos,
                carrierTeam: _carrierTeam,
                carrierIdx: _carrierIdx,
                wallPassRunTimer: _wallPassRunTimer,
                halfW: HalfW,
                halfL: HalfL,
                baseMoveSpeed: 3.75f,
                sprintBonus: 0.90f,
                pressAggression: 0.72f,
                outTargets: _redAiTargets,
                outSpeeds: _redAiSpeeds,
                outIntents: _redAiIntents);

            float blueBase = _player != null ? _difficulty.AiMoveSpeed : 3.65f;
            float blueSprint = _player != null ? _difficulty.AiSprintBonus : 0.75f;
            float bluePress = _player != null ? _difficulty.AiPressAggression : 0.65f;

            FootballTacticalAI.PlanOutfieldTeam(
                teamIdx: 1,
                team: _blue,
                opponents: _red,
                roles: _blueRoles,
                homes: _blueHome,
                staminas: _blueStamina,
                sentOff: _blueSentOff,
                humanControlsIndex1: false,
                humanPos: Vector3.zero,
                ballPos: _ballPos,
                carrierTeam: _carrierTeam,
                carrierIdx: _carrierIdx,
                wallPassRunTimer: 0f,
                halfW: HalfW,
                halfL: HalfL,
                baseMoveSpeed: blueBase,
                sprintBonus: blueSprint,
                pressAggression: bluePress,
                outTargets: _blueAiTargets,
                outSpeeds: _blueAiSpeeds,
                outIntents: _blueAiIntents);
        }

        private void UpdateAllPlayers(float dt)
        {
            UpdateGoalkeeper(_red[0], -HalfL + 0.85f, goalSign: -1f, dt, _player != null ? 3.55f : 3.2f, _redGkDiving, _redGkDiveTargetX);
            UpdateGoalkeeper(_blue[0], HalfL - 0.85f, goalSign: 1f, dt, _player != null ? _difficulty.GkMoveSpeed : 3.2f, _blueGkDiving, _blueGkDiveTargetX);

            SteerOutfieldTeam(0, _red, _redSentOff, _redStamina, _redAiTargets, _redAiSpeeds, _redAiIntents, 3.75f, dt);
            SteerOutfieldTeam(1, _blue, _blueSentOff, _blueStamina, _blueAiTargets, _blueAiSpeeds, _blueAiIntents, _player != null ? _difficulty.AiMoveSpeed : 3.65f, dt);
        }

        private void SteerOutfieldTeam(
            int teamIdx,
            ProceduralHumanoid[] team,
            bool[] sentOff,
            float[] staminas,
            Vector3[] targets,
            float[] speeds,
            FootballAiIntent[] intents,
            float baseSpeed,
            float dt)
        {
            for (int i = 1; i < team.Length; i++)
            {
                if (sentOff[i] || team[i] == null || !team[i].gameObject.activeSelf) continue;
                if (_carrierTeam == teamIdx && _carrierIdx == i) continue;

                float maxNpcSpd = speeds[i];
                if (teamIdx == 1 && _blueStunTimer > 0f) maxNpcSpd *= 0.30f;

                MoveNpc(team[i], targets[i], maxNpcSpd, dt);

                bool sprinting = maxNpcSpd > baseSpeed * 1.05f && (targets[i] - team[i].transform.localPosition).sqrMagnitude > 0.64f;
                if (sprinting)
                {
                    staminas[i] = Mathf.Max(0f, staminas[i] - 14f * dt);
                }
                else
                {
                    staminas[i] = Mathf.Min(100f, staminas[i] + 12f * dt);
                }
            }
        }

        private void RecoverAiStamina(float dt, float rate)
        {
            if (_redStamina != null)
            {
                for (int i = 0; i < _redStamina.Length; i++) _redStamina[i] = Mathf.Min(100f, _redStamina[i] + rate * dt);
            }
            if (_blueStamina != null)
            {
                for (int i = 0; i < _blueStamina.Length; i++) _blueStamina[i] = Mathf.Min(100f, _blueStamina[i] + rate * dt);
            }
        }

        private void UpdateGoalkeeper(ProceduralHumanoid gk, float lineZ, float goalSign, float dt, float maxSpeed, bool diving, float diveTargetX)
        {
            if (gk == null) return;
            if (diving)
            {
                Vector3 p = gk.transform.localPosition;
                p.x = Mathf.MoveTowards(p.x, diveTargetX, (maxSpeed + 3.2f) * dt);
                p.z = lineZ;
                gk.transform.localPosition = p;
                gk.SportCourtVelocity = Vector3.zero;
                gk.SetLocomotion(0f, true, 0f, gk.transform.forward, sampleGround: false);
                if (_ball != null) gk.SetLookAtPoint(true, _ball.position);
                return;
            }

            // Angle-narrowing positioning: step slightly off line when ball enters the attacking third
            float distFromGoal = Mathf.Abs(goalSign * HalfL - _ballPos.z);
            float stepOut = distFromGoal < 6.5f ? Mathf.Lerp(0.85f, 0.0f, distFromGoal / 6.5f) : 0f;
            float targetZ = lineZ - goalSign * stepOut;
            float targetX = Mathf.Clamp(_ballPos.x * 0.58f, -GoalHalfW + 0.42f, GoalHalfW - 0.42f);
            MoveNpc(gk, new Vector3(targetX, 0f, targetZ), maxSpeed, dt, facePoint: _ballPos);
        }

        private void MoveNpc(ProceduralHumanoid hum, Vector3 localTarget, float maxSpeed, float dt, Vector3? facePoint = null)
        {
            Vector3 pos = hum.SteerCourtMove(hum.transform.localPosition, localTarget, maxSpeed, 4.5f, dt,
                out float speed, out Vector3 dir);
            Vector3 worldDir = hum.transform.forward;
            if (speed > 0.01f)
            {
                hum.transform.localPosition = pos;
                worldDir = transform.TransformDirection(dir);
            }

            Vector3 look = (facePoint.HasValue && speed < 3.2f) ? facePoint.Value - pos : (speed > 0.01f ? dir : Vector3.zero);
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                hum.transform.localRotation = Quaternion.Slerp(
                    hum.transform.localRotation,
                    Quaternion.LookRotation(look.normalized, Vector3.up),
                    1f - Mathf.Exp(-(facePoint.HasValue ? 8f : 10f) * dt));
            }

            hum.SetLocomotion(speed, true, 0f, worldDir, sampleGround: false);
            if (_ball != null) hum.SetLookAtPoint(true, _ball.position);
        }

        private void IdleTeam(ProceduralHumanoid[] team)
        {
            for (int i = 0; i < team.Length; i++)
            {
                if (team[i] != null && team[i].gameObject.activeSelf)
                {
                    team[i].SportCourtVelocity = Vector3.zero;
                    team[i].SetLocomotion(0f, true, 0f, team[i].transform.forward, sampleGround: false);
                }
            }
        }

        private void UpdateBallVisual(float dt)
        {
            _ball.localPosition = _ballPos;
            _ball.Rotate(new Vector3(_ballVel.z, _ballCurveAccel.x * 0.35f, -_ballVel.x) * (dt * 120f), Space.World);
            if (_ballTrail != null)
            {
                _ballTrail.emitting = _player != null && _carrierTeam == -1 && _ballVel.sqrMagnitude > 64f;
            }
            if (_ballShadow != null)
            {
                _ballShadow.localPosition = new Vector3(_ballPos.x, 0.024f, _ballPos.z);
                float s = Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(_ballPos.y / 3.5f));
                _ballShadow.localScale = Vector3.one * s;
            }
        }

        private void UpdateScoreboard()
        {
            if (_scoreboard != null)
            {
                int min = Mathf.Clamp(Mathf.FloorToInt(_matchClockMinutes), 0, 90);
                string clock = _player != null ? $"  {min:00}'" : string.Empty;
                _scoreboard.text = SportLoc.L(
                    $"HAMİDİYE HALI SAHA{clock}\nKIRMIZI {_redScore} - {_blueScore} MAVİ",
                    $"HAMIDIYE FOOTBALL{clock}\nRED {_redScore} - {_blueScore} BLUE");
            }
        }

        private void PlayKickSound(float vol, bool alwaysHear = false)
        {
            if (_audio == null || _kickClip == null) return;
            if (!alwaysHear && _player == null && !IsPlayerNear(22f)) return;
            _audio.pitch = Random.Range(0.92f, 1.08f);
            _audio.PlayOneShot(_kickClip, vol);
        }

        private bool IsPlayerNear(float range)
        {
            if (PlayerModeController.Instance == null) return false;
            return (PlayerModeController.Instance.ActiveWorldPosition - transform.position).sqrMagnitude <= range * range;
        }
    }
}
