using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Turkish Mahalle Street Sports &amp; Pickup Game simulation:
    /// - Time-of-day, day-of-week (weekends busier), and rain-aware neighbour gathering.
    /// - 5 Hz AI &amp; fixed-size pooled ProceduralHumanoid rigs (zero per-frame allocations).
    /// - Authentic street football rules: Kale Kale (5'te Biter), Üç Korner Bir Penaltı, Tek Kale.
    /// - Named neighbour regulars with skills, personalities, friendship/rivalry memory, invites &amp; trash-talk.
    /// - Persistent Mahalle Leaderboard &amp; Weekly Mahalle Tournament with economy-capped payouts (40-200 TL).
    /// - Yard/Window ball consequences linked to NeighborhoodReputation.
    /// </summary>
    public sealed class StreetSportsManager : MonoBehaviour
    {
        public static StreetSportsManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private const float AiTickInterval = 0.20f;           // 5 Hz AI decisions (mobile friendly)
        private const float WorldBoardRefreshInterval = 0.5f; // max 2 Hz world signboard update
        private const float MatchDurationSeconds = 36f;       // crisp pickup match duration
        private const int GoalsToWinKaleKale = 5;

        public event Action OnStateChanged;
        public event Action<StreetMatchSummary> OnMatchFinished;

        // Public read-only state for UI & Bot tests
        public StreetMatchState State { get; private set; } = StreetMatchState.Idle;
        public StreetMatchRuleSet ActiveRuleSet { get; private set; } = StreetMatchRuleSet.KaleKale;
        public int GatheredCount { get; private set; }
        public int PlayerTeamScore { get; private set; }
        public int RivalTeamScore { get; private set; }
        public int PlayerPersonalGoals { get; private set; }
        public int PlayerCorners { get; private set; }
        public int RivalCorners { get; private set; }
        public int PenaltiesAwardedThisMatch { get; private set; }
        public float MatchTimeRemaining { get; private set; }
        public bool IsTournamentMatch { get; private set; }
        public int ActiveTournamentRound { get; private set; } // 0 = casual, 1 = semifinal, 2 = final
        public bool IsBallConfiscated => _ballConfiscationTimer > 0f;
        public float BallConfiscationRemaining => Mathf.Max(0f, _ballConfiscationTimer);
        public string LastEventText { get; private set; } = string.Empty;
        public StreetMatchSummary LastMatchSummary { get; private set; }
        public bool HasCompletedMatch { get; private set; }
        public Vector3 PitchCenter => _pitchCenter;

        // Cached scene references (never searched in Update)
        private Vector3 _pitchCenter = new Vector3(-41.0f, 0.055f, -12.6f);
        private const float AbandonMatchDistance = 45f; // pitch is ~30 m long; well past the cage and the stands
        private StreetFootball _streetBall;
        private TextMesh _worldBoardText;
        private DayNightCycle _dayNight;
        private NeighborhoodWeatherSystem _weather;
        private PlayerModeController _playerMode;

        // Fixed-size pooled neighbour slots (zero GC allocations during gameplay)
        private readonly ProceduralHumanoid[] _pooledRigs = new ProceduralHumanoid[StreetSportsCatalog.MaxPooledNeighbors];
        private readonly Transform[] _pooledTransforms = new Transform[StreetSportsCatalog.MaxPooledNeighbors];
        private readonly InteractableTrigger[] _pooledTriggers = new InteractableTrigger[StreetSportsCatalog.MaxPooledNeighbors];
        private readonly int[] _slotNeighborIndex = new int[StreetSportsCatalog.MaxPooledNeighbors];
        private readonly bool[] _slotActive = new bool[StreetSportsCatalog.MaxPooledNeighbors];
        private readonly bool[] _slotIsPlayerTeam = new bool[StreetSportsCatalog.MaxPooledNeighbors];
        private readonly Vector3[] _slotTargetPos = new Vector3[StreetSportsCatalog.MaxPooledNeighbors];
        private readonly float[] _slotMoveSpeed = new float[StreetSportsCatalog.MaxPooledNeighbors];

        // Pre-allocated leaderboard buffer (player + 8 neighbours = 9 rows)
        private readonly StreetLeaderboardRow[] _leaderboard = new StreetLeaderboardRow[StreetSportsCatalog.Neighbors.Length + 1];
        private int _leaderboardCount;
        private int _boardVersion;
        private int _lastRenderedBoardVersion = -1;

        // Timers & simulation trackers
        private float _aiTimer;
        private float _boardTimer;
        private float _gatherAccum;
        private float _playActionTimer;
        private float _penaltyTimer;
        private bool _penaltyForPlayerTeam;
        private float _ballConfiscationTimer;
        private float _lastIncidentTime = -99f;
        private float _lastInviteTime = -99f;
        private float _lastTrackedHour = -1f;
        private bool _subscribedToInteract;
        private bool _initialized;

        private readonly System.Random _rng = new System.Random(1923);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            for (int i = 0; i < _slotNeighborIndex.Length; i++)
            {
                _slotNeighborIndex[i] = -1;
            }
        }

        private void OnDestroy()
        {
            if (_subscribedToInteract && _playerMode != null)
            {
                _playerMode.OnInteracted -= HandleWorldInteraction;
                _subscribedToInteract = false;
            }
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Configured by NeighborhoodSports during scene build.
        /// Pre-spawns a fixed pool of 6 ProceduralHumanoid neighbours so runtime play never instantiates.
        /// </summary>
        public void Configure(
            ProceduralHumanoid template,
            Shader shader,
            Vector3 pitchCenter,
            TextMesh worldBoardText)
        {
            _pitchCenter = pitchCenter;
            _worldBoardText = worldBoardText;
            _dayNight = DayNightCycle.Instance ?? FindAnyObjectByType<DayNightCycle>();
            _weather = NeighborhoodWeatherSystem.Instance ?? FindAnyObjectByType<NeighborhoodWeatherSystem>();
            _playerMode = PlayerModeController.Instance ?? FindAnyObjectByType<PlayerModeController>();
            _streetBall = FindNearestStreetBall(_pitchCenter);

            if (_playerMode != null && !_subscribedToInteract)
            {
                _playerMode.OnInteracted += HandleWorldInteraction;
                _subscribedToInteract = true;
            }

            EnsureSaveNeighborsInitialized();
            RebuildLeaderboard();

            if (template != null && shader != null && !_initialized)
            {
                BuildNeighborPool(template, shader);
            }

            _initialized = true;
            _boardVersion++;
            RefreshWorldBoardText();
        }

        public void RegisterStreetBall(StreetFootball ball)
        {
            if (ball == null) return;
            if (_streetBall == null)
            {
                _streetBall = ball;
                _pitchCenter = new Vector3(ball.transform.position.x, 0.055f, ball.transform.position.z);
            }
        }

        private static StreetFootball FindNearestStreetBall(Vector3 center)
        {
            StreetFootball[] balls = FindObjectsByType<StreetFootball>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            StreetFootball best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < balls.Length; i++)
            {
                if (balls[i] == null) continue;
                float dSq = (balls[i].transform.position - center).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = balls[i];
                }
            }
            return best;
        }

        private void BuildNeighborPool(ProceduralHumanoid template, Shader shader)
        {
            GameObject poolRoot = new GameObject("Mahalle_StreetSports_NeighborPool");
            poolRoot.transform.SetParent(transform, false);
            poolRoot.transform.position = Vector3.zero;

            for (int i = 0; i < StreetSportsCatalog.MaxPooledNeighbors; i++)
            {
                StreetNeighborProfile prof = StreetSportsCatalog.Neighbors[i % StreetSportsCatalog.Neighbors.Length];
                ProceduralHumanoid rig = ProceduralHumanoid.CloneVisible(template, poolRoot.transform);
                rig.name = $"MahalleOyuncu_Pool_{i}";
                Vector3 homePos = GetGatherPosition(i);
                rig.transform.position = homePos;
                rig.transform.rotation = Quaternion.LookRotation((_pitchCenter - homePos).normalized, Vector3.up);

                CharacterArchetype arch = prof.IsFemale ? CharacterArchetype.CasualFemale : CharacterArchetype.SportyYouth;
                MixamoNpcSkin.TryAttach(rig, arch, prof.JerseyTint, leatherCoat: false, tintStrength: 0.82f);

                InteractableTrigger trig = rig.gameObject.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.TownCitizen, $"street_sport_npc_{i}", "ui.btn.talk", 2.6f);
                trig.SetCustomPrompt($"{prof.DisplayName} ile Konuş (Mahalle Maçı)", $"Talk to {prof.DisplayName} (Street Match)");

                rig.gameObject.SetActive(false);

                _pooledRigs[i] = rig;
                _pooledTransforms[i] = rig.transform;
                _pooledTriggers[i] = trig;
                _slotTargetPos[i] = homePos;
                _slotMoveSpeed[i] = 2.8f;
            }
        }

        // =====================================================================
        // SCHEDULE, WEATHER & TIME-OF-DAY HELPERS
        // =====================================================================

        public float GetCurrentHour()
        {
            if (_dayNight == null) _dayNight = DayNightCycle.Instance;
            if (_dayNight != null) return _dayNight.CurrentHour;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null ? d.timeOfDayHours : 18.0f;
        }

        public bool IsRaining()
        {
            if (_weather == null) _weather = NeighborhoodWeatherSystem.Instance;
            return _weather != null && _weather.CurrentWeather == NeighborhoodWeatherState.SummerShower;
        }

        public int CurrentDayOfWeek
        {
            get
            {
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                return d != null ? ((d.streetSportsDayOfWeek % 7) + 7) % 7 : 0;
            }
        }

        public int CurrentWeekNumber
        {
            get
            {
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                return d != null ? Mathf.Max(1, d.streetSportsWeekNumber) : 1;
            }
        }

        public bool IsWeekend() => StreetSportsCatalog.IsWeekendDay(CurrentDayOfWeek);

        public void SetDayOfWeek(int dayOfWeek)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            d.streetSportsDayOfWeek = ((dayOfWeek % 7) + 7) % 7;
            _boardVersion++;
            OnStateChanged?.Invoke();
        }

        public int GetTargetGatherCount()
        {
            return StreetSportsCatalog.ComputeTargetGatherCount(GetCurrentHour(), CurrentDayOfWeek, IsRaining());
        }

        public bool CanStartPickupGame(out StreetPickupRefusalReason reason, out string reasonText, bool isTournament = false)
        {
            bool en = LocalizationService.IsEnglish;
            if (State == StreetMatchState.Playing || State == StreetMatchState.PenaltyKick)
            {
                reason = StreetPickupRefusalReason.MatchAlreadyActive;
                reasonText = StreetSportsCatalog.GetRefusalMessage(reason, en);
                return false;
            }

            if (IsBallConfiscated)
            {
                reason = StreetPickupRefusalReason.BallConfiscated;
                reasonText = StreetSportsCatalog.GetRefusalMessage(reason, en, _ballConfiscationTimer);
                return false;
            }

            if (IsRaining())
            {
                reason = StreetPickupRefusalReason.Raining;
                reasonText = StreetSportsCatalog.GetRefusalMessage(reason, en);
                return false;
            }

            float hour = GetCurrentHour();
            if (hour >= 22.5f || hour < 8.0f)
            {
                reason = StreetPickupRefusalReason.LateNight;
                reasonText = StreetSportsCatalog.GetRefusalMessage(reason, en);
                return false;
            }

            int target = StreetSportsCatalog.ComputeTargetGatherCount(hour, CurrentDayOfWeek, false);
            if (target < StreetSportsCatalog.MinNeighborsToStart)
            {
                reason = StreetPickupRefusalReason.QuietHours;
                reasonText = StreetSportsCatalog.GetRefusalMessage(reason, en);
                return false;
            }

            if (GatheredCount < StreetSportsCatalog.MinNeighborsToStart)
            {
                reason = StreetPickupRefusalReason.NotEnoughPlayers;
                reasonText = StreetSportsCatalog.GetRefusalMessage(reason, en);
                return false;
            }

            if (isTournament)
            {
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                if (d != null && d.streetSportsLastTournamentWeek == CurrentWeekNumber && ActiveTournamentRound == 0)
                {
                    reason = StreetPickupRefusalReason.TournamentAlreadyWonThisWeek;
                    reasonText = StreetSportsCatalog.GetRefusalMessage(reason, en);
                    return false;
                }
            }

            reason = StreetPickupRefusalReason.None;
            reasonText = string.Empty;
            return true;
        }

        // =====================================================================
        // PUBLIC MATCH & TOURNAMENT CONTROL API
        // =====================================================================

        public void SetSelectedRuleSet(StreetMatchRuleSet ruleSet)
        {
            if (State == StreetMatchState.Playing || State == StreetMatchState.PenaltyKick) return;
            ActiveRuleSet = ruleSet;
            _boardVersion++;
            OnStateChanged?.Invoke();
        }

        /// <summary>Immediately synchronizes gathering count to the current time/weather (useful when time jumps).</summary>
        public void ForceEvaluateGatheringNow()
        {
            TickGatheringAndSchedule(10f);
        }

        public bool TryStartPickupGame(StreetMatchRuleSet ruleSet, out string feedback, bool isTournament = false)
        {
            // Ensure gathering state reflects current time/weather immediately
            if (State != StreetMatchState.Playing && State != StreetMatchState.PenaltyKick)
            {
                TickGatheringAndSchedule(0.2f);
            }

            if (!CanStartPickupGame(out StreetPickupRefusalReason reason, out string refusal, isTournament))
            {
                feedback = refusal;
                RaiseStatus(refusal);
                return false;
            }

            bool en = LocalizationService.IsEnglish;
            ActiveRuleSet = ruleSet;
            IsTournamentMatch = isTournament;
            if (isTournament)
            {
                if (ActiveTournamentRound == 0) ActiveTournamentRound = 1;
            }
            else
            {
                ActiveTournamentRound = 0;
            }

            PlayerTeamScore = 0;
            RivalTeamScore = 0;
            PlayerPersonalGoals = 0;
            PlayerCorners = 0;
            RivalCorners = 0;
            PenaltiesAwardedThisMatch = 0;
            MatchTimeRemaining = MatchDurationSeconds;
            _playActionTimer = 2.0f;
            _penaltyTimer = 0f;
            State = StreetMatchState.Playing;

            // Split gathered neighbours into player's team vs rival team
            int playerTeamCount = 0;
            int targetTeammates = Mathf.Max(1, (GatheredCount - 1) / 2);
            for (int i = 0; i < GatheredCount; i++)
            {
                bool onPlayerTeam = playerTeamCount < targetTeammates;
                _slotIsPlayerTeam[i] = onPlayerTeam;
                if (onPlayerTeam) playerTeamCount++;
                AssignMatchFormationPosition(i);
            }

            ResetBallToCenter();
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: false);

            // Opening neighbour banter (trash talk / encouragement based on memory)
            SpeakOpeningBanter(en);

            string ruleLabel = StreetSportsCatalog.GetRuleName(ActiveRuleSet, en);
            string tourTag = IsTournamentMatch
                ? (ActiveTournamentRound == 2
                    ? (en ? " [WEEKLY FINAL]" : " [HAFTALIK FİNAL]")
                    : (en ? " [WEEKLY SEMIFINAL]" : " [HAFTALIK YARI FİNAL]"))
                : string.Empty;

            feedback = en
                ? $"⚽ Mahalle Pickup Started{tourTag}! Rule: {ruleLabel} ({GatheredCount + 1} players)"
                : $"⚽ Mahalle Maçı Başladı{tourTag}! Kural: {ruleLabel} ({GatheredCount + 1} kişi)";
            LastEventText = feedback;
            RaiseStatus(feedback);

            _boardVersion++;
            OnStateChanged?.Invoke();
            return true;
        }

        public bool TryStartWeeklyTournament(out string feedback)
        {
            return TryStartPickupGame(StreetMatchRuleSet.KaleKale, out feedback, isTournament: true);
        }

        public void CancelActiveMatch(string reasonText)
        {
            if (State != StreetMatchState.Playing && State != StreetMatchState.PenaltyKick) return;
            State = StreetMatchState.Idle;
            IsTournamentMatch = false;
            ActiveTournamentRound = 0;
            LastEventText = reasonText;
            if (!string.IsNullOrEmpty(reasonText)) RaiseStatus(reasonText);
            _boardVersion++;
            OnStateChanged?.Invoke();
        }

        /// <summary>Called by StreetFootball when the player kicks the ball.</summary>
        public void NotifyPlayerKickedBall(StreetFootball ball)
        {
            if (ball != null && _streetBall == null) _streetBall = ball;
            if (State == StreetMatchState.PenaltyKick && _penaltyForPlayerTeam)
            {
                ResolvePenaltyKick(playerAssisted: true);
                return;
            }
            if (State == StreetMatchState.Playing)
            {
                // Player actively kicking speeds up the next attacking chance
                _playActionTimer = Mathf.Min(_playActionTimer, 1.4f);
            }
        }

        /// <summary>Called by StreetFootball when the physical ball enters a FootballGoal trigger.</summary>
        public bool NotifyStreetGoalScored(StreetFootball ball, FootballGoal goal)
        {
            if (State != StreetMatchState.Playing && State != StreetMatchState.PenaltyKick)
            {
                return false; // Let StreetFootball run its normal freeplay goal celebration
            }

            if (State == StreetMatchState.PenaltyKick)
            {
                ScoreGoal(playerTeam: true, scoredByPlayer: true, isPenalty: true);
                State = StreetMatchState.Playing;
                return true;
            }

            ScoreGoal(playerTeam: true, scoredByPlayer: true, isPenalty: false);
            return true;
        }

        // =====================================================================
        // BALL IN YARD / WINDOW CONSEQUENCES (REPUTATION + FINE / CONFISCATION)
        // =====================================================================

        public void HandleBallPropertyHit(bool isWindow, Vector3 hitWorldPos, string surfaceName = null)
        {
            if (Time.time - _lastIncidentTime < 4.0f) return;
            _lastIncidentTime = Time.time;

            bool en = LocalizationService.IsEnglish;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;

            if (isWindow)
            {
                int fine = _rng.Next(StreetSportsCatalog.WindowFineMinTl, StreetSportsCatalog.WindowFineMaxTl + 1);
                bool paid = SaveManager.Instance != null && SaveManager.Instance.TrySpend(fine);
                if (d != null)
                {
                    d.streetSportsWindowIncidents++;
                    if (paid) d.streetSportsTotalFinesTl += fine;
                    SaveManager.Instance?.Save();
                }

                NeighborhoodReputation.DeductReputation(8);
                NeighborhoodConsequenceSystem.EnsureInstance().PlayGlassClink(0.62f);

                string msg = paid
                    ? (en
                        ? $"💥 Ball hit a neighbor's window! Paid {fine} ₺ repair fine (-8 Reputation)."
                        : $"💥 Top komşunun camına vurdu! {fine} ₺ tamir parası ödedin (-8 Saygınlık).")
                    : (en
                        ? "💥 Ball hit a neighbor's window! The neighbor scolded you (-8 Reputation)."
                        : "💥 Top komşunun camına vurdu! Komşu pencereden kızdı (-8 Saygınlık).");
                LastEventText = msg;
                RaiseStatus(msg);
            }
            else
            {
                _ballConfiscationTimer = StreetSportsCatalog.BallConfiscationSeconds;
                if (d != null)
                {
                    d.streetSportsBallConfiscations++;
                    SaveManager.Instance?.Save();
                }

                NeighborhoodReputation.DeductReputation(4);
                SetBallConfiscatedVisual(true);

                string msg = en
                    ? $"🏡 Ball flew into a neighbor's yard! They kept it for {(int)StreetSportsCatalog.BallConfiscationSeconds}s (-4 Reputation)."
                    : $"🏡 Top komşunun bahçesine kaçtı! Teyze topa {(int)StreetSportsCatalog.BallConfiscationSeconds} sn el koydu (-4 Saygınlık).";
                LastEventText = msg;
                RaiseStatus(msg);

                if (State == StreetMatchState.Playing || State == StreetMatchState.PenaltyKick)
                {
                    CancelActiveMatch(en
                        ? "Match paused — neighbor confiscated the ball!"
                        : "Maç yarıda kaldı — komşu topa el koydu!");
                }
            }

            _boardVersion++;
            OnStateChanged?.Invoke();
        }

        public bool TryApologizeForBall(out string feedback)
        {
            bool en = LocalizationService.IsEnglish;
            if (!IsBallConfiscated)
            {
                feedback = en ? "The ball is already on the pitch." : "Top zaten sahada.";
                return false;
            }

            bool paidGesture = SaveManager.Instance != null && SaveManager.Instance.TrySpend(StreetSportsCatalog.BallApologyGestureTl);
            _ballConfiscationTimer = 0f;
            SetBallConfiscatedVisual(false);
            ResetBallToCenter();
            NeighborhoodReputation.AddReputation(2);
            GameFeelAudio.PlayUiClick();

            feedback = paidGesture
                ? (en
                    ? $"🙏 Apologized & brought tea ({StreetSportsCatalog.BallApologyGestureTl} ₺). Neighbor returned the ball! (+2 Rep)"
                    : $"🙏 Özür dileyip gönlünü aldın ({StreetSportsCatalog.BallApologyGestureTl} ₺). Komşu topu geri verdi! (+2 Saygınlık)")
                : (en
                    ? "🙏 You apologized politely and the neighbor returned the ball! (+2 Rep)"
                    : "🙏 Kibar bir şekilde özür diledin, komşu topu geri verdi! (+2 Saygınlık)");
            LastEventText = feedback;
            RaiseStatus(feedback);
            _boardVersion++;
            OnStateChanged?.Invoke();
            return true;
        }

        private void SetBallConfiscatedVisual(bool hidden)
        {
            if (_streetBall == null) return;
            _streetBall.SetConfiscated(hidden);
        }

        // =====================================================================
        // UPDATE LOOP (SMOOTH VISUALS) + 5 HZ AI & SIMULATION TICK
        // =====================================================================

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Ball confiscation countdown
            if (_ballConfiscationTimer > 0f)
            {
                _ballConfiscationTimer -= dt;
                if (_ballConfiscationTimer <= 0f)
                {
                    _ballConfiscationTimer = 0f;
                    SetBallConfiscatedVisual(false);
                    ResetBallToCenter();
                    bool en = LocalizationService.IsEnglish;
                    LastEventText = en
                        ? "⚽ The neighbor tossed the ball back over the fence!"
                        : "⚽ Komşu topu bahçeden geri attı!";
                    RaiseStatus(LastEventText);
                    _boardVersion++;
                    OnStateChanged?.Invoke();
                }
            }

            // Smooth locomotion for active pooled rigs (zero allocations)
            for (int i = 0; i < StreetSportsCatalog.MaxPooledNeighbors; i++)
            {
                if (!_slotActive[i]) continue;
                Transform tr = _pooledTransforms[i];
                ProceduralHumanoid rig = _pooledRigs[i];
                if (tr == null || rig == null) continue;

                Vector3 cur = tr.position;
                Vector3 tgt = _slotTargetPos[i];
                Vector3 delta = tgt - cur;
                delta.y = 0f;
                float distSq = delta.sqrMagnitude;
                if (distSq > 0.04f)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float spd = _slotMoveSpeed[i];
                    float step = Mathf.Min(dist, spd * dt);
                    Vector3 dir = delta / dist;
                    tr.position = new Vector3(cur.x + dir.x * step, _pitchCenter.y, cur.z + dir.z * step);
                    Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                    tr.rotation = Quaternion.Slerp(tr.rotation, look, 1f - Mathf.Exp(-8f * dt));
                    rig.SetLocomotion(spd, true, 0f, dir);
                }
                else
                {
                    Vector3 toCenter = _pitchCenter - cur;
                    toCenter.y = 0f;
                    if (toCenter.sqrMagnitude > 0.05f)
                    {
                        Quaternion look = Quaternion.LookRotation(toCenter.normalized, Vector3.up);
                        tr.rotation = Quaternion.Slerp(tr.rotation, look, 1f - Mathf.Exp(-5f * dt));
                    }
                    rig.SetLocomotion(0f, true, 0f);
                }
            }

            // 5 Hz AI & simulation tick
            _aiTimer += dt;
            if (_aiTimer >= AiTickInterval)
            {
                float stepDt = _aiTimer;
                _aiTimer = 0f;
                TickFiveHz(stepDt);
            }

            // 2 Hz world board text refresh (only when dirty)
            _boardTimer += dt;
            if (_boardTimer >= WorldBoardRefreshInterval)
            {
                _boardTimer = 0f;
                if (_boardVersion != _lastRenderedBoardVersion)
                {
                    RefreshWorldBoardText();
                }
            }
        }

        private void TickFiveHz(float dt)
        {
            TrackDayRollover();

            if (State == StreetMatchState.Playing || State == StreetMatchState.PenaltyKick)
            {
                TickActiveMatch(dt);
                return;
            }

            TickGatheringAndSchedule(dt);
            TryTriggerNeighborInvite();
        }

        private void TrackDayRollover()
        {
            float hour = GetCurrentHour();
            if (_lastTrackedHour >= 22.0f && hour < 3.0f)
            {
                SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                if (d != null)
                {
                    d.streetSportsDayOfWeek = (d.streetSportsDayOfWeek + 1) % 7;
                    if (d.streetSportsDayOfWeek == 0)
                    {
                        d.streetSportsWeekNumber = Mathf.Max(1, d.streetSportsWeekNumber) + 1;
                    }
                    SimulateBackgroundNeighborMatch(d);
                    SaveManager.Instance?.Save();
                    RebuildLeaderboard();
                    _boardVersion++;
                }
            }
            _lastTrackedHour = hour;
        }

        private void TickGatheringAndSchedule(float dt)
        {
            int target = GetTargetGatherCount();
            if (target == 0)
            {
                if (GatheredCount > 0)
                {
                    for (int i = 0; i < StreetSportsCatalog.MaxPooledNeighbors; i++)
                    {
                        SetSlotActive(i, false, -1);
                    }
                    GatheredCount = 0;
                    State = StreetMatchState.Idle;
                    _boardVersion++;
                    OnStateChanged?.Invoke();
                }
                return;
            }

            // Gather one neighbour roughly every 1.2s (faster on weekends) until target reached
            float gatherRate = IsWeekend() ? 1.35f : 0.95f;
            _gatherAccum += dt * gatherRate;
            if (GatheredCount < target && _gatherAccum >= 1.0f)
            {
                _gatherAccum = 0f;
                int slot = GatheredCount;
                int neighborIdx = PickUnassignedNeighborIndex();
                SetSlotActive(slot, true, neighborIdx);
                GatheredCount++;
                _boardVersion++;
                OnStateChanged?.Invoke();
            }
            else if (GatheredCount > target && _gatherAccum >= 1.0f)
            {
                _gatherAccum = 0f;
                GatheredCount--;
                SetSlotActive(GatheredCount, false, -1);
                _boardVersion++;
                OnStateChanged?.Invoke();
            }

            StreetMatchState nextState = GatheredCount >= StreetSportsCatalog.MinNeighborsToStart
                ? StreetMatchState.Ready
                : (GatheredCount > 0 ? StreetMatchState.Gathering : StreetMatchState.Idle);

            if (nextState != State)
            {
                State = nextState;
                _boardVersion++;
                OnStateChanged?.Invoke();
            }
        }

        private void TryTriggerNeighborInvite()
        {
            if (State != StreetMatchState.Ready || GatheredCount < StreetSportsCatalog.MinNeighborsToStart) return;
            if (Time.time - _lastInviteTime < 45f) return;
            if (_playerMode == null) _playerMode = PlayerModeController.Instance;
            if (_playerMode == null) return;

            float distSq = (_playerMode.ActiveWorldPosition - _pitchCenter).sqrMagnitude;
            if (distSq > 26f * 26f) return;

            _lastInviteTime = Time.time;
            int slot = 0;
            int nIdx = _slotNeighborIndex[slot];
            if (nIdx < 0 || nIdx >= StreetSportsCatalog.Neighbors.Length) return;

            StreetNeighborProfile prof = StreetSportsCatalog.Neighbors[nIdx];
            bool en = LocalizationService.IsEnglish;
            string line = en ? prof.InviteEn : prof.InviteTr;

            if (_pooledTransforms[slot] != null)
            {
                NpcSpeechBubbleManager.Say(_pooledTransforms[slot], prof.DisplayName, line, 4.2f, NpcBubbleMood.Friendly, 2.0f);
            }
            RaiseStatus($"⚽ {prof.DisplayName}: \"{line}\"");
        }

        private void TickActiveMatch(float dt)
        {
            // Leaving the pitch (walking/driving away, menu "Bölgeye Işınlan", phone fast travel, simulation teleport)
            // abandons the pickup game; otherwise the match HUD and rules keep running with the player elsewhere.
            PlayerModeController modeForDistance = PlayerModeController.Instance;
            if (modeForDistance != null)
            {
                Vector3 offset = modeForDistance.ActiveWorldPosition - _pitchCenter;
                offset.y = 0f;
                if (offset.sqrMagnitude > AbandonMatchDistance * AbandonMatchDistance)
                {
                    bool enLeft = LocalizationService.IsEnglish;
                    CancelActiveMatch(enLeft
                        ? "⚽ You left the pitch — the neighbourhood match was called off."
                        : "⚽ Sahadan ayrıldın — mahalle maçı iptal edildi.");
                    return;
                }
            }

            // Rain interrupts outdoor street football
            if (IsRaining())
            {
                bool enRain = LocalizationService.IsEnglish;
                CancelActiveMatch(enRain
                    ? "🌧 Rain started! Neighbors ran home — street match called off."
                    : "🌧 Yağmur bastırdı! Komşular eve kaçtı — sokak maçı iptal.");
                return;
            }

            if (State == StreetMatchState.PenaltyKick)
            {
                _penaltyTimer -= dt;
                if (_penaltyTimer <= 0f)
                {
                    ResolvePenaltyKick(playerAssisted: false);
                }
                return;
            }

            MatchTimeRemaining -= dt;
            if (MatchTimeRemaining <= 0f)
            {
                MatchTimeRemaining = 0f;
                FinishMatch();
                return;
            }

            // Update 5 Hz tactical positions for pooled neighbours
            for (int i = 0; i < GatheredCount; i++)
            {
                if (!_slotActive[i]) continue;
                UpdateMatchNpcPosition(i);
            }

            // Drive street match events (goals, saves, corners -> 3-corner penalty)
            _playActionTimer -= dt;
            if (_playActionTimer <= 0f)
            {
                _playActionTimer = 3.2f + (float)_rng.NextDouble() * 2.2f;
                ResolveStreetPlayExchange();
            }
        }

        private void ResolveStreetPlayExchange()
        {
            bool en = LocalizationService.IsEnglish;

            // Compute team strengths using real neighbour skills + player's SportsCareerSimulation speed/power
            float playerBoost = 68f
                + (SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Football) - 1f) * 35f
                + (SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Football) - 1f) * 35f;

            float pSum = playerBoost;
            int pCount = 1;
            float rSum = 0f;
            int rCount = 0;

            for (int i = 0; i < GatheredCount; i++)
            {
                int nIdx = _slotNeighborIndex[i];
                float skill = (nIdx >= 0 && nIdx < StreetSportsCatalog.Neighbors.Length)
                    ? StreetSportsCatalog.Neighbors[nIdx].Skill
                    : 72f;
                if (_slotIsPlayerTeam[i]) { pSum += skill; pCount++; }
                else { rSum += skill; rCount++; }
            }

            float pAvg = pSum / Mathf.Max(1, pCount);
            float rAvg = rCount > 0 ? rSum / rCount : 72f;
            float playerTeamChance = Mathf.Clamp(0.50f + (pAvg - rAvg) * 0.012f, 0.32f, 0.72f);
            bool playerTeamAttacks = _rng.NextDouble() < playerTeamChance;

            // Nudge physical street ball toward attacking direction so pitch looks alive
            if (_streetBall != null && !IsBallConfiscated)
            {
                Vector3 kickDir = new Vector3(
                    ((float)_rng.NextDouble() - 0.5f) * 0.7f,
                    0f,
                    playerTeamAttacks ? 1f : -1f).normalized;
                _streetBall.KickFromNpc(kickDir, 0.65f);
            }

            double outcomeRoll = _rng.NextDouble();

            // Under "Üç Korner Bir Penaltı", corners happen frequently (~38% of plays)
            if (ActiveRuleSet == StreetMatchRuleSet.ThreeCornersPenalty && outcomeRoll < 0.38)
            {
                if (playerTeamAttacks)
                {
                    PlayerCorners++;
                    LastEventText = en
                        ? $"🚩 Corner for your team! ({PlayerCorners}/3 for Penalty)"
                        : $"🚩 Takımına korner! (Penaltıya {PlayerCorners}/3)";
                    if (PlayerCorners >= 3)
                    {
                        PlayerCorners = 0;
                        TriggerThreeCornerPenalty(forPlayerTeam: true);
                        return;
                    }
                }
                else
                {
                    RivalCorners++;
                    LastEventText = en
                        ? $"🚩 Rival corner! ({RivalCorners}/3 for Penalty)"
                        : $"🚩 Rakip korner kazandı! (Penaltıya {RivalCorners}/3)";
                    if (RivalCorners >= 3)
                    {
                        RivalCorners = 0;
                        TriggerThreeCornerPenalty(forPlayerTeam: false);
                        return;
                    }
                }
                _boardVersion++;
                OnStateChanged?.Invoke();
                return;
            }

            // Goal or save
            bool scored = outcomeRoll < (ActiveRuleSet == StreetMatchRuleSet.TekKale ? 0.62 : 0.54);
            if (scored)
            {
                bool byPlayer = playerTeamAttacks && _rng.NextDouble() < 0.55;
                ScoreGoal(playerTeamAttacks, byPlayer, isPenalty: false);
            }
            else
            {
                int keeperSlot = FindSlotForTeam(!playerTeamAttacks);
                string keeperName = GetSlotDisplayName(keeperSlot, en ? "Keeper" : "Kaleci");
                LastEventText = en
                    ? $"🧤 {keeperName} made a flying street save!"
                    : $"🧤 {keeperName} uçarak çıkardı!";
                if (keeperSlot >= 0 && _pooledTransforms[keeperSlot] != null)
                {
                    NpcSpeechBubbleManager.Say(
                        _pooledTransforms[keeperSlot],
                        keeperName,
                        en ? "Not on my watch!" : "Benden gol yemezsin!",
                        2.2f,
                        NpcBubbleMood.Friendly,
                        2.0f);
                }
                _boardVersion++;
                OnStateChanged?.Invoke();
            }
        }

        private void TriggerThreeCornerPenalty(bool forPlayerTeam)
        {
            bool en = LocalizationService.IsEnglish;
            State = StreetMatchState.PenaltyKick;
            _penaltyForPlayerTeam = forPlayerTeam;
            _penaltyTimer = 2.4f;
            PenaltiesAwardedThisMatch++;
            GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);

            LastEventText = forPlayerTeam
                ? (en ? "⚡ 3 CORNERS = PENALTY FOR YOUR TEAM!" : "⚡ ÜÇ KORNER BİR PENALTI! TOP SENİN TAKIMDA!")
                : (en ? "⚡ 3 CORNERS = RIVAL PENALTY KICK!" : "⚡ ÜÇ KORNER BİR PENALTI! RAKİP PENALTI ATIYOR!");
            RaiseStatus(LastEventText);
            _boardVersion++;
            OnStateChanged?.Invoke();
        }

        private void ResolvePenaltyKick(bool playerAssisted)
        {
            bool en = LocalizationService.IsEnglish;
            State = StreetMatchState.Playing;

            float techBonus = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Football);
            double scoreChance = _penaltyForPlayerTeam
                ? (playerAssisted ? 0.90 : 0.76 + techBonus * 0.5)
                : 0.66;

            if (_rng.NextDouble() < scoreChance)
            {
                ScoreGoal(_penaltyForPlayerTeam, scoredByPlayer: _penaltyForPlayerTeam, isPenalty: true);
            }
            else
            {
                LastEventText = en
                    ? "🧤 PENALTY SAVED! What a stop!"
                    : "🧤 PENALTI KURTARILDI! Müthiş refleks!";
                RaiseStatus(LastEventText);
                _boardVersion++;
                OnStateChanged?.Invoke();
            }
        }

        private void ScoreGoal(bool playerTeam, bool scoredByPlayer, bool isPenalty)
        {
            bool en = LocalizationService.IsEnglish;
            if (playerTeam)
            {
                PlayerTeamScore++;
                if (scoredByPlayer) PlayerPersonalGoals++;
            }
            else
            {
                RivalTeamScore++;
            }

            if (isPenalty && playerTeam && SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.streetSportsPenaltiesScored++;
            }

            GameFeelAudio.PlayCrowdCheer(bigCheer: playerTeam);
            SportsArenaAtmosphere.PlayLeatherKick(0.6f);

            string scorerName;
            if (scoredByPlayer)
            {
                scorerName = "Deniz";
            }
            else
            {
                int slot = FindSlotForTeam(playerTeam);
                scorerName = GetSlotDisplayName(slot, playerTeam ? (en ? "Teammate" : "Takım Arkadaşı") : (en ? "Rival" : "Rakip"));
            }

            string penTag = isPenalty ? (en ? " (PENALTY)" : " (PENALTI)") : string.Empty;
            LastEventText = en
                ? $"⚽ GOAL{penTag}! {scorerName} scores! ({PlayerTeamScore} - {RivalTeamScore})"
                : $"⚽ GOOOL{penTag}! {scorerName} attı! ({PlayerTeamScore} - {RivalTeamScore})";

            int goalCap = ActiveRuleSet == StreetMatchRuleSet.TekKale ? 4 : GoalsToWinKaleKale;
            if (PlayerTeamScore >= goalCap || RivalTeamScore >= goalCap)
            {
                FinishMatch();
                return;
            }

            _boardVersion++;
            OnStateChanged?.Invoke();
        }

        private void FinishMatch()
        {
            bool en = LocalizationService.IsEnglish;
            bool won = PlayerTeamScore > RivalTeamScore;
            bool draw = PlayerTeamScore == RivalTeamScore;

            // Economy-capped casual pickup payout (40 - 200 TL)
            int payout = StreetSportsCatalog.ComputePickupPayoutTl(
                won, draw, PlayerPersonalGoals, IsTournamentMatch, ActiveTournamentRound);

            SaveManager.Instance?.AddMoney(payout);

            int repDelta = IsTournamentMatch && won && ActiveTournamentRound >= 2
                ? 25
                : (won ? 12 : (draw ? 7 : 4));
            NeighborhoodReputation.AddReputation(repDelta,
                en ? $"Mahalle Street Match (+{payout} ₺)" : $"Mahalle Maçı (+{payout} ₺)");

            int totalFriendGain = 0;
            int totalRivalGain = 0;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d != null)
            {
                EnsureSaveNeighborsInitialized();
                d.streetSportsMatchesPlayed++;
                if (won) d.streetSportsWins++;
                else if (draw) d.streetSportsDraws++;
                else d.streetSportsLosses++;

                d.streetSportsGoalsScored += PlayerPersonalGoals;
                d.streetSportsTotalEarningsTl += payout;
                d.streetSportsPlayerPoints += (won ? 3 : (draw ? 1 : 0)) + PlayerPersonalGoals;

                // Update friendship/rivalry & standings for participating neighbours
                for (int i = 0; i < GatheredCount; i++)
                {
                    int nIdx = _slotNeighborIndex[i];
                    if (nIdx < 0 || nIdx >= StreetSportsCatalog.Neighbors.Length) continue;
                    StreetSportsNeighborSaveEntry entry = GetOrCreateNeighborSave(d, StreetSportsCatalog.Neighbors[nIdx].Id);
                    entry.gamesPlayed++;

                    if (_slotIsPlayerTeam[i])
                    {
                        int fGain = won ? 12 : (draw ? 8 : 6);
                        entry.friendship = Mathf.Clamp(entry.friendship + fGain, 0, 100);
                        totalFriendGain += fGain;
                        if (won) { entry.wins++; entry.points += 3; }
                        else if (draw) { entry.points += 1; }
                        if (PlayerTeamScore > PlayerPersonalGoals) entry.goals += 1;
                    }
                    else
                    {
                        int rGain = won ? 10 : 6;
                        int fGain = 3; // Street camaraderie even as rivals
                        entry.rivalry = Mathf.Clamp(entry.rivalry + rGain, 0, 100);
                        entry.friendship = Mathf.Clamp(entry.friendship + fGain, 0, 100);
                        totalRivalGain += rGain;
                        totalFriendGain += fGain;
                        if (!won && !draw) { entry.wins++; entry.points += 3; }
                        else if (draw) { entry.points += 1; }
                        if (RivalTeamScore > 0) entry.goals += 1;
                    }
                }

                // Weekly tournament bracket handling
                if (IsTournamentMatch)
                {
                    if (won && ActiveTournamentRound == 1)
                    {
                        ActiveTournamentRound = 2; // Qualified for Final!
                    }
                    else
                    {
                        if (won && ActiveTournamentRound >= 2)
                        {
                            d.streetSportsTournamentsWon++;
                            GameFeelAudio.PlayMilestoneFanfare();
                        }
                        d.streetSportsLastTournamentWeek = CurrentWeekNumber;
                        ActiveTournamentRound = 0;
                    }
                }

                SaveManager.Instance?.Save();
            }

            RebuildLeaderboard();

            StreetMatchSummary summary = new StreetMatchSummary
            {
                RuleSet = ActiveRuleSet,
                IsTournament = IsTournamentMatch,
                TournamentRound = ActiveTournamentRound,
                PlayerTeamScore = PlayerTeamScore,
                RivalTeamScore = RivalTeamScore,
                PlayerGoals = PlayerPersonalGoals,
                PenaltiesAwarded = PenaltiesAwardedThisMatch,
                PayoutTl = payout,
                ReputationDelta = repDelta,
                FriendshipGainedTotal = totalFriendGain,
                RivalryGainedTotal = totalRivalGain,
                Won = won,
                Draw = draw
            };
            LastMatchSummary = summary;
            HasCompletedMatch = true;

            State = GatheredCount >= StreetSportsCatalog.MinNeighborsToStart
                ? StreetMatchState.Ready
                : StreetMatchState.Idle;
            IsTournamentMatch = false;

            GameFeelAudio.PlayRefereeWhistle(doubleBlast: true);
            string outcomeStr = won
                ? (en ? "WIN" : "GALİBİYET")
                : (draw ? (en ? "DRAW" : "BERABERLİK") : (en ? "LOSS" : "MAĞLUBİYET"));
            LastEventText = en
                ? $"🏁 Full Time! {outcomeStr} ({PlayerTeamScore}-{RivalTeamScore}) · +{payout} ₺ · Friendship +{totalFriendGain}"
                : $"🏁 Maç Bitti! {outcomeStr} ({PlayerTeamScore}-{RivalTeamScore}) · +{payout} ₺ · Dostluk +{totalFriendGain}";
            RaiseStatus(LastEventText);

            _boardVersion++;
            OnStateChanged?.Invoke();
            OnMatchFinished?.Invoke(summary);
        }

        // =====================================================================
        // LEADERBOARD & NEIGHBOUR MEMORY QUERIES
        // =====================================================================

        public int GetLeaderboard(StreetLeaderboardRow[] destination)
        {
            if (destination == null) return 0;
            int count = Mathf.Min(_leaderboardCount, destination.Length);
            for (int i = 0; i < count; i++)
            {
                destination[i] = _leaderboard[i];
            }
            return count;
        }

        public int GetPlayerLeaderboardRank()
        {
            for (int i = 0; i < _leaderboardCount; i++)
            {
                if (_leaderboard[i].IsPlayer) return i + 1;
            }
            return _leaderboardCount;
        }

        public StreetSportsNeighborSaveEntry GetNeighborState(string neighborId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return null;
            EnsureSaveNeighborsInitialized();
            return GetOrCreateNeighborSave(d, neighborId);
        }

        public int GetTotalFriendshipSum()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.streetSportsNeighbors == null) return 0;
            int sum = 0;
            for (int i = 0; i < d.streetSportsNeighbors.Count; i++)
            {
                sum += d.streetSportsNeighbors[i].friendship;
            }
            return sum;
        }

        public void RebuildLeaderboard()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            EnsureSaveNeighborsInitialized();

            int idx = 0;
            _leaderboard[idx++] = new StreetLeaderboardRow
            {
                Id = "player",
                Name = "Deniz (Sen)",
                IsPlayer = true,
                Points = d != null ? d.streetSportsPlayerPoints : 0,
                Wins = d != null ? d.streetSportsWins : 0,
                Goals = d != null ? d.streetSportsGoalsScored : 0,
                Matches = d != null ? d.streetSportsMatchesPlayed : 0
            };

            for (int i = 0; i < StreetSportsCatalog.Neighbors.Length; i++)
            {
                StreetNeighborProfile p = StreetSportsCatalog.Neighbors[i];
                StreetSportsNeighborSaveEntry entry = d != null ? GetOrCreateNeighborSave(d, p.Id) : null;
                _leaderboard[idx++] = new StreetLeaderboardRow
                {
                    Id = p.Id,
                    Name = p.DisplayName,
                    IsPlayer = false,
                    Points = entry != null ? entry.points : 0,
                    Wins = entry != null ? entry.wins : 0,
                    Goals = entry != null ? entry.goals : 0,
                    Matches = entry != null ? entry.gamesPlayed : 0
                };
            }
            _leaderboardCount = idx;

            // Zero-alloc in-place insertion sort descending by Points, then Wins, then Goals
            for (int i = 1; i < _leaderboardCount; i++)
            {
                StreetLeaderboardRow key = _leaderboard[i];
                int j = i - 1;
                while (j >= 0 && CompareRows(key, _leaderboard[j]) < 0)
                {
                    _leaderboard[j + 1] = _leaderboard[j];
                    j--;
                }
                _leaderboard[j + 1] = key;
            }
        }

        private static int CompareRows(StreetLeaderboardRow a, StreetLeaderboardRow b)
        {
            if (a.Points != b.Points) return b.Points.CompareTo(a.Points);
            if (a.Wins != b.Wins) return b.Wins.CompareTo(a.Wins);
            if (a.Goals != b.Goals) return b.Goals.CompareTo(a.Goals);
            return a.IsPlayer ? -1 : (b.IsPlayer ? 1 : 0);
        }

        private void EnsureSaveNeighborsInitialized()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null) return;
            if (d.streetSportsNeighbors == null) d.streetSportsNeighbors = new List<StreetSportsNeighborSaveEntry>();

            for (int i = 0; i < StreetSportsCatalog.Neighbors.Length; i++)
            {
                StreetNeighborProfile p = StreetSportsCatalog.Neighbors[i];
                StreetSportsNeighborSaveEntry existing = FindNeighborEntry(d.streetSportsNeighbors, p.Id);
                if (existing == null)
                {
                    // Seed light initial mahalle table so the leaderboard feels lived-in from day 1
                    int seedWins = (p.Skill - 62) / 10;
                    d.streetSportsNeighbors.Add(new StreetSportsNeighborSaveEntry
                    {
                        id = p.Id,
                        friendship = 5,
                        rivalry = 0,
                        gamesPlayed = Mathf.Max(1, seedWins + 1),
                        wins = Mathf.Max(0, seedWins),
                        goals = Mathf.Max(1, seedWins + (i % 2)),
                        points = Mathf.Max(1, seedWins * 3 + 1)
                    });
                }
            }
        }

        private static StreetSportsNeighborSaveEntry FindNeighborEntry(List<StreetSportsNeighborSaveEntry> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].id == id) return list[i];
            }
            return null;
        }

        private static StreetSportsNeighborSaveEntry GetOrCreateNeighborSave(SaveData d, string id)
        {
            if (d.streetSportsNeighbors == null) d.streetSportsNeighbors = new List<StreetSportsNeighborSaveEntry>();
            StreetSportsNeighborSaveEntry entry = FindNeighborEntry(d.streetSportsNeighbors, id);
            if (entry == null)
            {
                entry = new StreetSportsNeighborSaveEntry { id = id };
                d.streetSportsNeighbors.Add(entry);
            }
            return entry;
        }

        private void SimulateBackgroundNeighborMatch(SaveData d)
        {
            if (d == null || d.streetSportsNeighbors == null || d.streetSportsNeighbors.Count < 2) return;
            int a = _rng.Next(0, d.streetSportsNeighbors.Count);
            int b = (a + 1 + _rng.Next(0, d.streetSportsNeighbors.Count - 1)) % d.streetSportsNeighbors.Count;
            d.streetSportsNeighbors[a].gamesPlayed++;
            d.streetSportsNeighbors[a].wins++;
            d.streetSportsNeighbors[a].goals += _rng.Next(1, 3);
            d.streetSportsNeighbors[a].points += 3;
            d.streetSportsNeighbors[b].gamesPlayed++;
        }

        // =====================================================================
        // INTERACTION & VISUAL HELPERS
        // =====================================================================

        private void HandleWorldInteraction(InteractableTrigger trigger)
        {
            if (trigger == null) return;
            string id = trigger.InteractableId;
            if (string.IsNullOrEmpty(id)) return;

            if (id == "mahalle_street_sports_board")
            {
                StreetSportsPanel.EnsureInstance().Open();
                return;
            }

            if (id.StartsWith("street_sport_npc_", StringComparison.Ordinal))
            {
                int slot = -1;
                if (id.Length > 17 && int.TryParse(id.Substring(17), out int parsed)) slot = parsed;
                if (slot >= 0 && slot < StreetSportsCatalog.MaxPooledNeighbors && _slotActive[slot])
                {
                    InteractWithNeighborSlot(slot);
                }
            }
        }

        private void InteractWithNeighborSlot(int slot)
        {
            int nIdx = _slotNeighborIndex[slot];
            if (nIdx < 0 || nIdx >= StreetSportsCatalog.Neighbors.Length) return;

            StreetNeighborProfile prof = StreetSportsCatalog.Neighbors[nIdx];
            StreetSportsNeighborSaveEntry st = GetNeighborState(prof.Id);
            bool en = LocalizationService.IsEnglish;

            string line;
            NpcBubbleMood mood = NpcBubbleMood.Friendly;
            if (st != null && st.rivalry >= 25 && st.rivalry > st.friendship)
            {
                line = en ? prof.HighRivalEn : prof.HighRivalTr;
                mood = NpcBubbleMood.Alert;
            }
            else if (st != null && st.friendship >= 25)
            {
                line = en ? prof.HighFriendEn : prof.HighFriendTr;
            }
            else
            {
                line = en ? prof.InviteEn : prof.InviteTr;
            }

            if (_pooledTransforms[slot] != null)
            {
                NpcSpeechBubbleManager.Say(_pooledTransforms[slot], prof.DisplayName, line, 4.0f, mood, 2.0f);
            }

            int fr = st != null ? st.friendship : 0;
            int rv = st != null ? st.rivalry : 0;
            RaiseStatus($"⚽ {prof.DisplayName} ({(en ? prof.NicknameEn : prof.NicknameTr)}) · {(en ? "Friend" : "Dostluk")} {fr} · {(en ? "Rival" : "Rekabet")} {rv}");
            StreetSportsPanel.EnsureInstance().Open();
        }

        private void SpeakOpeningBanter(bool en)
        {
            int rivalSlot = FindSlotForTeam(false);
            if (rivalSlot >= 0 && _pooledTransforms[rivalSlot] != null)
            {
                int nIdx = _slotNeighborIndex[rivalSlot];
                if (nIdx >= 0 && nIdx < StreetSportsCatalog.Neighbors.Length)
                {
                    StreetNeighborProfile prof = StreetSportsCatalog.Neighbors[nIdx];
                    StreetSportsNeighborSaveEntry st = GetNeighborState(prof.Id);
                    string line = (st != null && st.rivalry >= 20)
                        ? (en ? prof.HighRivalEn : prof.HighRivalTr)
                        : (en ? prof.TrashTalkEn : prof.TrashTalkTr);
                    NpcSpeechBubbleManager.Say(_pooledTransforms[rivalSlot], prof.DisplayName, line, 3.6f, NpcBubbleMood.Alert, 2.0f);
                }
            }
        }

        private void SetSlotActive(int slot, bool active, int neighborIdx)
        {
            if (slot < 0 || slot >= StreetSportsCatalog.MaxPooledNeighbors) return;
            _slotActive[slot] = active;
            _slotNeighborIndex[slot] = active ? neighborIdx : -1;

            if (_pooledRigs[slot] != null)
            {
                _pooledRigs[slot].gameObject.SetActive(active);
                if (active && neighborIdx >= 0 && neighborIdx < StreetSportsCatalog.Neighbors.Length)
                {
                    StreetNeighborProfile prof = StreetSportsCatalog.Neighbors[neighborIdx];
                    Vector3 pos = GetGatherPosition(slot);
                    _pooledTransforms[slot].position = pos;
                    _slotTargetPos[slot] = pos;
                    if (_pooledTriggers[slot] != null)
                    {
                        _pooledTriggers[slot].SetCustomPrompt(
                            $"{prof.DisplayName} ({prof.NicknameTr})",
                            $"{prof.DisplayName} ({prof.NicknameEn})");
                    }
                }
            }
        }

        private int PickUnassignedNeighborIndex()
        {
            int start = _rng.Next(0, StreetSportsCatalog.Neighbors.Length);
            for (int offset = 0; offset < StreetSportsCatalog.Neighbors.Length; offset++)
            {
                int candidate = (start + offset) % StreetSportsCatalog.Neighbors.Length;
                bool used = false;
                for (int s = 0; s < StreetSportsCatalog.MaxPooledNeighbors; s++)
                {
                    if (_slotActive[s] && _slotNeighborIndex[s] == candidate)
                    {
                        used = true;
                        break;
                    }
                }
                if (!used) return candidate;
            }
            return start;
        }

        private Vector3 GetGatherPosition(int slot)
        {
            float angle = (slot / (float)StreetSportsCatalog.MaxPooledNeighbors) * Mathf.PI * 2f + 0.4f;
            float radius = 3.2f + (slot % 2) * 0.9f;
            return new Vector3(
                _pitchCenter.x + Mathf.Cos(angle) * radius,
                _pitchCenter.y,
                _pitchCenter.z + Mathf.Sin(angle) * radius);
        }

        private void AssignMatchFormationPosition(int slot)
        {
            bool playerTeam = _slotIsPlayerTeam[slot];
            float zDir = playerTeam ? -2.4f : 2.6f;
            float xOff = ((slot % 3) - 1) * 2.4f;
            _slotTargetPos[slot] = new Vector3(_pitchCenter.x + xOff, _pitchCenter.y, _pitchCenter.z + zDir);
            _slotMoveSpeed[slot] = 3.4f;
        }

        private void UpdateMatchNpcPosition(int slot)
        {
            Vector3 anchor = _streetBall != null && !IsBallConfiscated ? _streetBall.transform.position : _pitchCenter;
            float clampedX = Mathf.Clamp(anchor.x, _pitchCenter.x - 5.5f, _pitchCenter.x + 5.5f);
            float clampedZ = Mathf.Clamp(anchor.z, _pitchCenter.z - 6.0f, _pitchCenter.z + 6.0f);

            bool playerTeam = _slotIsPlayerTeam[slot];
            float jitterX = ((float)_rng.NextDouble() - 0.5f) * 3.8f;
            float roleZ = playerTeam ? -1.8f : 1.8f;
            float jitterZ = ((float)_rng.NextDouble() - 0.5f) * 2.4f;

            _slotTargetPos[slot] = new Vector3(
                Mathf.Clamp(clampedX + jitterX, _pitchCenter.x - 6.2f, _pitchCenter.x + 6.2f),
                _pitchCenter.y,
                Mathf.Clamp(clampedZ + roleZ + jitterZ, _pitchCenter.z - 6.5f, _pitchCenter.z + 6.5f));
            _slotMoveSpeed[slot] = 3.6f;
        }

        private int FindSlotForTeam(bool playerTeam)
        {
            for (int i = 0; i < GatheredCount; i++)
            {
                if (_slotActive[i] && _slotIsPlayerTeam[i] == playerTeam) return i;
            }
            return -1;
        }

        private string GetSlotDisplayName(int slot, string fallback)
        {
            if (slot >= 0 && slot < StreetSportsCatalog.MaxPooledNeighbors)
            {
                int nIdx = _slotNeighborIndex[slot];
                if (nIdx >= 0 && nIdx < StreetSportsCatalog.Neighbors.Length)
                {
                    return StreetSportsCatalog.Neighbors[nIdx].DisplayName;
                }
            }
            return fallback;
        }

        private void ResetBallToCenter()
        {
            if (_streetBall == null) return;
            _streetBall.ResetToSpawn();
        }

        private void RefreshWorldBoardText()
        {
            _lastRenderedBoardVersion = _boardVersion;
            if (_worldBoardText == null) return;

            string leaderName = _leaderboardCount > 0 ? _leaderboard[0].Name : "Deniz";
            int leaderPts = _leaderboardCount > 0 ? _leaderboard[0].Points : 0;

            if (State == StreetMatchState.Playing || State == StreetMatchState.PenaltyKick)
            {
                _worldBoardText.text = $"MAHALLE MAÇI\nSEN {PlayerTeamScore} - {RivalTeamScore} RAKİP";
            }
            else if (IsBallConfiscated)
            {
                _worldBoardText.text = $"MAHALLE SAHASI\nTOP KOMŞUDA ({Mathf.CeilToInt(_ballConfiscationTimer)}sn)";
            }
            else if (IsRaining())
            {
                _worldBoardText.text = "MAHALLE SAHASI\nYAĞMUR · MAÇ YOK";
            }
            else
            {
                _worldBoardText.text = $"MAHALLE LİDERİ: {leaderName} ({leaderPts}p)\nTOPLANAN: {GatheredCount} KOMŞU";
            }
        }

        private static void RaiseStatus(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            PlayerModeController.Instance?.RaiseStatusMessage(message);
        }
    }
}
