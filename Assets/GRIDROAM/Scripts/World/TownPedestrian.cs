using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>Hand pose used while a citizen performs a job micro-action.</summary>
    public enum CitizenWorkPose
    {
        None = 0,
        Phone = 1,
        Sweep = 2,
        Hammer = 3,
        Carry = 4,
        Arrange = 5
    }

    public enum CitizenBrainState
    {
        Patrol = 0,
        BenchBreak = 1,
        ChattingWithNeighbor = 2,
        WatchingInterest = 3,
        RainHurry = 4,
        ConfrontPlayer = 5,
        Fleeing = 6,
        KnockedDown = 7,
        FollowingPlayer = 8,
        SeekingRainShelter = 9,
        DailyActivity = 10,
        HelpingVictim = 11
    }

    /// <summary>
    /// Intelligent, socially aware Hamidiye Mahallesi citizen:
    /// - Personal-space & obstacle local avoidance (walks smoothly around the player and neighbors)
    /// - Autonomous 2-turn neighbor-to-neighbor sidewalk conversations with overhead speech bubbles
    /// - Weather & time-of-day reactions (rain jog with head-shielding IK, brisk night walk)
    /// - Curiosity micro-behaviors (cooing at street cats, cheering at nearby sports courts)
    /// - Crowd Witness AI (timid citizens flee fights, brave citizens confront & fight back, horn sidestep)
    /// - Personal memory (grudges after attacks, friendly rapport, reputation-aware contextual TR/EN dialogue)
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public class TownPedestrian : MonoBehaviour
    {
        public static readonly List<TownPedestrian> ActiveCitizens = new List<TownPedestrian>(48);
        private static int _budgetFrame = -1;
        private static int _budgetActiveCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveCitizens.Clear();
            _budgetFrame = -1;
            _budgetActiveCount = 0;
        }

        [SerializeField] private Vector3[] waypoints;
        [SerializeField] private SeatInteractable[] candidateSeats;
        [SerializeField] private float walkSpeed = 1.3f;
        [SerializeField] private float turnSpeed = 6.5f;
        [SerializeField] private ProceduralHumanoid humanoid;

        [Header("Citizen Identity & Social Interaction")]
        [SerializeField] private string citizenName = "Mahalleli";
        [SerializeField] private string citizenRole = "Selman Sokağı Sakini";
        [SerializeField] private string vendorShopId = string.Empty;
        [SerializeField] private bool isBrave;
        [SerializeField] private string[] chatLines;

        private static readonly string[] DefaultChatLinesTr =
        {
            "Hoş geldin komşu! Çınarlı Mahallesi Selman Sokağı bugün pek huzurlu.",
            "Aydos girişindeki Oto Servis'e uğra, aracında hasar varsa hemen hallediyorlar.",
            "58 numaradaki Selman Bakkal'da sabah ekmeği ve sıcak tost bulabilirsin.",
            "Gürsu Sokağı'ndaki tenis, halı saha, basketbol ve voleybol sahaları bugün çok hareketli!",
            "Hafta sonu Kuzeyyaka Gölet'e ya da Çamtepe Ormanı'na yürüyüşe çıkıyoruz.",
            "Ada Bulvarı'ndaki Saat Kulesi akşam ışıklarıyla harika görünüyor!"
        };

        private static readonly string[] DefaultChatLinesEn =
        {
            "Welcome neighbor! Selman Street in Çınarlı is peaceful today.",
            "Stop by the Auto Service at the Aydos entrance if your sedan ever needs a tune-up.",
            "Selman Market at No:58 always has fresh morning bread and warm toast.",
            "The tennis, football, basketball, and volleyball courts are lively today!",
            "On weekends everyone walks over toward Çamtepe pine trails.",
            "Clock Tower Plaza on Fatih Boulevard looks stunning under evening lights!"
        };

        private static readonly string[] HitReactionsTr =
        {
            "{0}: Hey! Ne yapıyorsun sen?!",
            "{0}: Delirdin mi, çekil başımdan!",
            "{0}: İmdat! Biri yardım etsin!",
            "{0}: Ne derdin var senin?! Polis çağıracağım!",
            "{0}: Dokunma bana! Uzak dur!"
        };

        private static readonly string[] HitReactionsEn =
        {
            "{0}: Hey! What are you doing?!",
            "{0}: Back off! Leave me alone!",
            "{0}: Help! Somebody stop them!",
            "{0}: Watch yourself! I'm calling for help!"
        };

        private static readonly (string aTr, string bTr, string aEn, string bEn)[] NeighborConversations =
        {
            ("Selam komşu, bakkaldan mı geliyorsun?", "Aynen, sıcak ekmek yeni çıktı!", "Hey neighbor, back from the market?", "Yep, warm bread just came out!"),
            ("Halı sahada bugün kıran kırana maç var!", "Akşam biz de tenis kortuna inelim mi?", "Intense football match on the pitch today!", "Want to hit the tennis court later?"),
            ("Hava bugün yürüyüş için harika değil mi?", "Valla öyle, bir de çay bahçesine uğrayalım.", "Great weather for a stroll, right?", "Totally, let's grab tea at the park!"),
            ("Saat Kulesi tarafı bugün bayağı kalabalık.", "Esnafın yüzü gülüyor, mahalle canlandı!", "Clock Tower Plaza is bustling today.", "The whole neighborhood feels alive!"),
            ("No:48'deki Deniz mahalleye çok sahip çıktı.", "Allah razı olsun, herkes ondan bahsediyor!", "Deniz from No:48 really stepped up for us.", "Everyone on the street is talking about it!"),
            ("Akşam yemeğine ne pişirsek acaba?", "Bakkaldan taze sebze al, mis gibi olur.", "What should we cook for dinner tonight?", "Fresh veggies from Selman Market never fail."),
            ("Havadis Sokağı'ndaki yeni taş fırını gördün mü?", "Evet, sıcak börek kokusu Ada Bulvarı'na kadar geliyor!", "Seen the new stone bakery on Havadis Street?", "Yes, fresh pastry aroma reaches all the way to Island Blvd!"),
            ("Kadife Sokağı'ndaki kıraathane çok güzel olmuş.", "Akşam Sadık Abi'nin çayına gidelim mutlaka!", "The tea house on Kadife Street looks so cozy.", "Let's grab tea at Sadık's place tonight!")
        };

        private static readonly Vector3[] SportArenaCenters =
        {
            new Vector3(-41f, 0f, -42.2f), // Tennis
            new Vector3(-14f, 0f, -44.0f), // Football
            new Vector3( 41f, 0f, -44.0f), // Basketball
            new Vector3( 59f, 0f, -44.0f)  // Volleyball
        };

        private int _waypointIndex;
        private int _waypointStep = 1;
        private float _idleTimer;
        private float _midWalkIdleCooldown = 12f;
        private float _currentSpeed;

        private enum SeatPhase
        {
            None = 0,
            Approaching = 1,
            Turning = 2,
            SittingDown = 3,
            Seated = 4,
            StandingUp = 5
        }

        // Bench sitting state
        private SeatInteractable _occupiedSeat;
        private SeatPhase _seatPhase;
        private float _seatPhaseTimer;
        private float _seatStandUpDuration = 0.85f;
        private Vector3 _seatApproachPoint;
        private Vector3 _seatStandPoint;
        private float _seatFloorY;
        private Vector3 _seatMoveFrom;
        private Quaternion _seatRotFrom = Quaternion.identity;
        private Vector3 _preSitPosition;
        private Quaternion _preSitRotation = Quaternion.identity;
        private float _sitTimer;

        // Smooth stationary turn state (greetings, conversations, watching, confrontation)
        private Quaternion _faceTarget = Quaternion.identity;
        private float _faceTurnTimer;

        // Smart Brain State & Social Memory
        private CitizenBrainState _brainState = CitizenBrainState.Patrol;
        private float _brainThinkTimer;
        private float _playerGreetCooldown;
        private float _socialChatCooldown;
        private float _curiosityCooldown;
        private float _rainSpeechCooldown;
        private float _grudgeTimer;
        private int _timesTalked;
        private int _friendshipPoints;
        private bool _giftedPlayer;

        // Smart Companion Follow state ("Beraber Yürüyelim")
        private float _followPlayerTimer;
        private float _followCommentCooldown;
        private string _lastFollowStreet = string.Empty;
        private StreetNameTracker _cachedStreetTracker;

        // Neighbor-to-neighbor conversation state
        private TownPedestrian _chatPartner;
        private float _chatTimer;
        private float _chatReplyDelay;
        private string _pendingChatReply;

        // Curiosity watching state (cat or sport)
        private Vector3 _watchTargetPos;
        private float _watchTimer;
        private bool _watchingCat;

        // Brave confrontation, vehicle yield & horn sidestep state
        private float _confrontTimer;
        private float _confrontPunchCooldown;
        private float _pendingPunchTimer;
        private bool _pendingPunchHeavy;
        private int _confrontComboStep;
        private Vector3 _sidestepDir = Vector3.right;
        private float _sidestepPeakSpeed;
        private float _sidestepDuration = 0.85f;
        private float _sidestepTimer;
        private float _carSidestepCooldown;

        // Rain head-shield smooth blend state
        private float _rainShieldWeight;
        private bool _rainShieldActive;

        // Smart shelter, daily micro-activities, victim aid & stuck recovery
        private Rigidbody _rb;
        private Vector3 _rainShelterTarget;
        private bool _hasRainShelter;
        private bool _atRainShelter;
        private float _activityTimer;
        private float _activityCooldown;
        private Vector3 _activityLookTarget;
        private bool _activityCheckingPhone;
        private CitizenWorkPose _activityWorkPose;
        private TownPedestrian _helpingVictim;
        private float _helpTimer;
        private float _eventReactCooldown;

        // Startled / combat / knockout / vehicle-impact ballistic state
        private float _startledCooldown;
        private float _hitCooldown;
        private float _vehicleHitCooldown;
        private float _knockdownTimer;
        private float _health = -1f;
        private bool _isKnockedOut;
        private int _hitCount;
        private float _fleeTimer;
        private Vector3 _fleeDirection = Vector3.forward;
        private Vector3 _stumbleVelocity;
        private Vector3 _airVelocity;
        private bool _isAirborne;
        private bool _droppedPocketMoney;

        private float MaxCitizenHealth => isBrave ? 120f : 100f;
        public bool IsKnockedOut => _isKnockedOut && _knockdownTimer > 0f;

        public CitizenBrainState CurrentBrainState => _brainState;
        public string CitizenName => citizenName;
        public string CitizenRole => citizenRole;

        /// <summary>Occupation label assigned by <see cref="CitizenLifeManager"/> (empty until assigned).</summary>
        public string Occupation { get; set; } = string.Empty;

        /// <summary>True while the citizen is just walking its route and can be given a job micro-action.</summary>
        public bool CanBeginWorkActivity =>
            isActiveAndEnabled && _activityTimer <= 0f && _occupiedSeat == null && !_isAirborne && _helpTimer <= 0f &&
            (_brainState == CitizenBrainState.Patrol || _brainState == CitizenBrainState.DailyActivity);

        /// <summary>
        /// Stops on the route for a short job action (sweeping, hammering, carrying, arranging goods, phone call)
        /// facing <paramref name="lookTarget"/>, optionally saying a line. Driven by <see cref="CitizenLifeManager"/>.
        /// </summary>
        public bool BeginWorkActivity(Vector3 lookTarget, float duration, CitizenWorkPose pose, string line)
        {
            if (!CanBeginWorkActivity || IsRaining()) return false;
            // Never stop to sweep, hammer, or make phone calls while standing in a vehicle lane!
            if (NpcSmartNavigation.IsOnVehicleRoadway(transform.position, out _, out _, extraMargin: 0.65f)) return false;
            PrepareWork(ref pose, ref lookTarget);
            _activityCheckingPhone = pose == CitizenWorkPose.Phone;
            _activityWorkPose = pose;
            _activityLookTarget = lookTarget;
            _activityTimer = Mathf.Max(1.5f, duration);
            _activityCooldown = Mathf.Max(_activityCooldown, duration + 12f);
            _brainState = CitizenBrainState.DailyActivity;
            if (!string.IsNullOrEmpty(line) && !NpcDialogueBrain.WasRecentlySaidBy(transform, line))
            {
                NpcSpeechBubbleManager.Say(transform, citizenName, line, Mathf.Min(3.4f, duration), NpcBubbleMood.Friendly);
            }
            return true;
        }
        public string VendorShopId => vendorShopId;
        public bool HasGrudge => _grudgeTimer > 0f;
        public bool IsFollowingPlayer => _followPlayerTimer > 0f;
        public bool CanWalkWithPlayer => waypoints != null && waypoints.Length >= 2;
        public int FriendshipPoints => _friendshipPoints;

        private NpcSpeakerRole _dialogueRole;
        private bool _dialogueRoleResolved;
        public NpcSpeakerRole DialogueRole
        {
            get
            {
                if (!_dialogueRoleResolved)
                {
                    _dialogueRoleResolved = true;
                    _dialogueRole = NpcDialogueBrain.RoleFromLabel(citizenRole, !string.IsNullOrEmpty(vendorShopId));
                    if (_dialogueRole == NpcSpeakerRole.Generic) _dialogueRole = NpcDialogueBrain.RoleFromLabel(citizenName);
                }
                return _dialogueRole;
            }
        }

        private string[] PersonalLinesTr => (chatLines != null && chatLines.Length > 0) ? chatLines : DefaultChatLinesTr;
        public int FriendshipTier => _friendshipPoints >= 60 ? 3 : (_friendshipPoints >= 30 ? 2 : (_friendshipPoints >= 10 ? 1 : 0));
        public bool IsBusyOrPanicking =>
            _occupiedSeat != null || _knockdownTimer > 0f || _isAirborne || _fleeTimer > 0f ||
            _followPlayerTimer > 0f || _helpTimer > 0f || _activityTimer > 0f ||
            _brainState == CitizenBrainState.ChattingWithNeighbor || _brainState == CitizenBrainState.ConfrontPlayer;

        public void AddFriendship(int delta)
        {
            _friendshipPoints = Mathf.Clamp(_friendshipPoints + delta, 0, 100);
        }

        public static void CalmAllAngryCitizens()
        {
            for (int i = 0; i < ActiveCitizens.Count; i++)
            {
                TownPedestrian p = ActiveCitizens[i];
                if (p == null) continue;
                p._confrontTimer = 0f;
                p._pendingPunchTimer = 0f;
                p._fleeTimer = 0f;
                if (p._brainState == CitizenBrainState.ConfrontPlayer || p._brainState == CitizenBrainState.Fleeing)
                {
                    p._brainState = CitizenBrainState.Patrol;
                }
            }
        }

        public void ClearGrudgeAndMakePeace()
        {
            _grudgeTimer = 0f;
            _confrontTimer = 0f;
            _fleeTimer = 0f;
            _hitCount = 0;
            _friendshipPoints = Mathf.Max(_friendshipPoints, 10);
            if (_brainState == CitizenBrainState.ConfrontPlayer || _brainState == CitizenBrainState.Fleeing)
            {
                _brainState = CitizenBrainState.Patrol;
            }
            if (humanoid != null) humanoid.PlayWave();
        }

        public void StartFollowingPlayer(float duration = 45f)
        {
            if (!CanWalkWithPlayer) return;
            EndNeighborChat();
            ReleaseBenchIfSeated();
            _watchTimer = 0f;
            _confrontTimer = 0f;
            _fleeTimer = 0f;
            _idleTimer = 0f;
            _followPlayerTimer = Mathf.Max(15f, duration);
            _followCommentCooldown = 4.0f;
            _brainState = CitizenBrainState.FollowingPlayer;
            if (_cachedStreetTracker == null) _cachedStreetTracker = FindAnyObjectByType<StreetNameTracker>();
            _lastFollowStreet = _cachedStreetTracker != null ? _cachedStreetTracker.CurrentStreetName : string.Empty;

            if (humanoid != null) humanoid.PlayWave();
            if (NpcDialogueBrain.TryPickAmbient(transform, NpcAmbientKind.WalkStart, IsEnglish, out string msg))
            {
                NpcSpeechBubbleManager.Say(transform, citizenName, msg, 3.4f, NpcBubbleMood.Friendly);
            }
        }

        public void StopFollowingPlayer(bool sayGoodbye = true)
        {
            if (_followPlayerTimer <= 0f) return;
            _followPlayerTimer = 0f;
            _brainState = CitizenBrainState.Patrol;
            if (sayGoodbye)
            {
                if (humanoid != null) humanoid.PlayWave();
                if (NpcDialogueBrain.TryPickAmbient(transform, NpcAmbientKind.WalkEnd, IsEnglish, out string msg))
                {
                    NpcSpeechBubbleManager.Say(transform, citizenName, msg, 3.2f, NpcBubbleMood.Friendly);
                }
            }
        }

        public void TriggerFriendlyEmote(bool celebrate = false)
        {
            if (humanoid == null) return;
            humanoid.SetTalking(true, 3.2f);
            if (celebrate) humanoid.PlaySportAnim(SportAnimKind.VictoryJump, 0.65f);
            else humanoid.PlayWave();
        }

        public string GetSmartGreetingLine(bool isEn)
        {
            string story = TryBuildStoryContextLine(isEn);
            if (story != null)
            {
                NpcDialogueBrain.NoteChat(transform);
                NpcDialogueBrain.Remember(transform, story);
                return story;
            }
            return NpcDialogueBrain.PickOpening(transform, DialogueRole, isEn, PersonalLinesTr, DefaultChatLinesEn, FriendshipTier, HasGrudge);
        }

        public string GetNextPersonalChatLine(bool isEn)
        {
            _timesTalked++;
            return NpcDialogueBrain.PickChatLine(transform, DialogueRole, isEn, PersonalLinesTr, DefaultChatLinesEn);
        }

        private static bool IsEnglish =>
            LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";

        public void ConfigureCitizen(string displayName, string role, string[] lines, bool brave = false, string shopId = "")
        {
            citizenName = string.IsNullOrEmpty(displayName) ? "Mahalleli" : displayName;
            citizenRole = string.IsNullOrEmpty(role) ? "Çınarlı Sakini" : role;
            chatLines = lines;
            isBrave = brave;
            vendorShopId = shopId ?? string.Empty;
            _dialogueRoleResolved = false;
        }

        public void TalkToPlayer(Vector3 playerWorldPos)
        {
            if (IsKnockedOut)
            {
                PlayerModeController.Instance?.RaiseStatusMessage(IsEnglish
                    ? $"😵 {citizenName} is knocked out right now..."
                    : $"😵 {citizenName} şu an baygın yatıyor...");
                return;
            }

            EndNeighborChat();
            _watchTimer = 0f;
            _confrontTimer = 0f;
            _fleeTimer = 0f;
            _idleTimer = Mathf.Max(_idleTimer, 3.6f);

            Vector3 toPlayer = playerWorldPos - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f && _occupiedSeat == null)
            {
                BeginSmoothFace(toPlayer);
            }

            // Keep immediate shopping-cart checkout fast-path for vendors!
            if (!string.IsNullOrEmpty(vendorShopId) &&
                PlayerShoppingCart.HasActiveItems &&
                PlayerModeController.Instance != null)
            {
                PlayerShoppingCart cart = PlayerShoppingCart.GetOrCreate(PlayerModeController.Instance);
                if (cart != null)
                {
                    cart.Checkout(PlayerModeController.Instance, transform);
                    return;
                }
            }

            if (humanoid != null)
            {
                humanoid.SetTalking(true, 3.8f);
                humanoid.SetLookAtPoint(true, playerWorldPos + Vector3.up * 1.55f);
            }

            // Open the full interactive smart-choice panel when story dialogue isn't occupying the HUD!
            if (MissionManager.Instance == null || !MissionManager.Instance.IsDialoguePlaying)
            {
                AddFriendship(_grudgeTimer > 0f ? 0 : 8);
                SmartNpcInteractionPanel.EnsureInstance().OpenForTownPedestrian(this, playerWorldPos);
                return;
            }

            // Fallback during active story dialogue: quick overhead bubble + status toast
            bool isEn = IsEnglish;
            if (_grudgeTimer > 0f)
            {
                if (humanoid != null) humanoid.PlayStartled(0.8f);
                string grudgeLine = isEn
                    ? "Stay away from me! I haven't forgotten what you just did."
                    : "Benden uzak dur! Az önce yaptığını unutmadım.";
                NpcSpeechBubbleManager.Say(transform, citizenName, grudgeLine, 3.6f, NpcBubbleMood.Alert);
                PlayerModeController.Instance?.RaiseStatusMessage($"{citizenName}: {grudgeLine}");
                return;
            }

            _timesTalked++;
            string line = BuildSmartContextualDialogue(isEn);
            NpcSpeechBubbleManager.Say(transform, citizenName, line, 4.0f, NpcBubbleMood.Friendly);
            PlayerModeController.Instance?.RaiseStatusMessage($"{citizenName}: {line}");
        }

        private string BuildSmartContextualDialogue(bool isEn)
        {
            string story = TryBuildStoryContextLine(isEn);
            if (story != null)
            {
                NpcDialogueBrain.Remember(transform, story);
                return story;
            }
            // Weather, time, player state, role, place, acquaintance and personal lines — all memory-aware.
            return NpcDialogueBrain.PickOpening(transform, DialogueRole, isEn, PersonalLinesTr, DefaultChatLinesEn, FriendshipTier, HasGrudge);
        }

        /// <summary>
        /// Story / legacy-choice / active-mission / reputation callouts. Returns null when none applies
        /// or when this citizen already said it recently (so it doesn't loop on every greeting).
        /// </summary>
        private string TryBuildStoryContextLine(bool isEn)
        {
            string line = BuildStoryContextCandidate(isEn);
            if (line == null || NpcDialogueBrain.WasRecentlySaidBy(transform, line)) return null;
            return line;
        }

        private string BuildStoryContextCandidate(bool isEn)
        {
            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (_timesTalked >= 2 || Random.value < 0.45f)
            {
                if (save != null && save.lastEndingChoice == "legacy_youth_academy")
                {
                    return isEn
                        ? "The new Youth Sports Academy you founded is packed with smiling kids!"
                        : "Kurduğun Çınarlı Gençlik & Spor Akademisi çocuklarla dolup taşıyor, sağ olasın Deniz!";
                }
                if (save != null && save.lastEndingChoice == "legacy_green_park")
                {
                    return isEn
                        ? "Everyone loves the new Culture House & Pine Park you chose for Selman Street!"
                        : "Selman Sokağı Kültür Evi ve Çam Parkı mahallemize nefes aldırdı, eline sağlık Deniz!";
                }

                MissionData activeMission = MissionManager.Instance != null ? MissionManager.Instance.ActiveMission : null;
                if (activeMission != null && Random.value < 0.55f)
                {
                    string mId = activeMission.missionId;
                    if (mId.StartsWith("m16"))
                    {
                        return isEn
                            ? "Rooting for you in the Great Çınarlı Sports Cup! Crush it on the courts!"
                            : "Büyük Çınarlı Spor Kupası'nda seni tutuyoruz Deniz! Sahalarda başarılar!";
                    }
                    if (mId.StartsWith("m17"))
                    {
                        return isEn
                            ? "The lights flickered on Mürşit Ave — hope you and Master Hasan fix the transformer!"
                            : "Mürşit Caddesi'nde ışıklar gidip geldi, Usta Hasan'la trafoyu kurtaracağınıza eminiz!";
                    }
                    if (mId.StartsWith("m18"))
                    {
                        return isEn
                            ? "Heard the Sunset Rally is kicking off across all 8 avenues! Drive fast and clean!"
                            : "Sekiz Cadde Büyük Rallisi başlamış! Dedenin sedanının tozunu attır Deniz!";
                    }
                    if (mId.StartsWith("m19"))
                    {
                        return isEn
                            ? "Journalist Defne was asking around about Kaya Holding's shady nighttime drops..."
                            : "Gazeteci Defne bu gece Kaya Holding'in gizli hamlesini araştırıyormuş, dikkatli ol!";
                    }
                }

                // Reputation rank praise!
                int rank = NeighborhoodReputation.CurrentRankIndex;
                if (rank >= 3)
                {
                    string rankTitle = NeighborhoodReputation.GetRankTitle(rank);
                    return isEn
                        ? $"Wait — it's {rankTitle}! Everyone in Çınarlı knows your name, Deniz!"
                        : $"Vay, {rankTitle} Deniz gelmiş! Bütün Çınarlı seninle gurur duyuyor!";
                }

            }
            return null;
        }

        private float _bumpCooldown;

        /// <summary>
        /// Real-world physical reaction when the player sprints straight into a pedestrian:
        /// citizen stumbles aside slightly, glances back startled, and gives a natural street remark.
        /// </summary>
        public void OnBumpedByPlayer(Vector3 playerPos, Vector3 playerVelocity)
        {
            if (_bumpCooldown > 0f || _knockdownTimer > 0f || _isAirborne || _occupiedSeat != null) return;
            _bumpCooldown = 2.6f;

            Vector3 away = transform.position - playerPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = playerVelocity;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : transform.right;

            _stumbleVelocity = away * 2.4f;
            _idleTimer = Mathf.Max(_idleTimer, 1.35f);
            BeginSmoothFace(-away);
            humanoid?.PlayStartled(0.68f, playerPos);

            NpcDialogueBrain.NoteHostility(transform);
            if (NpcDialogueBrain.TryPickAmbient(transform, NpcAmbientKind.BumpedByPlayer, IsEnglish, out string line))
            {
                NpcSpeechBubbleManager.Say(transform, citizenName, line, 2.5f, NpcBubbleMood.Alert, 2.2f);
            }
        }

        public void OnPunchedByPlayer(Vector3 attackerPos, Vector3 punchDir, int comboStep = 1)
        {
            if (_hitCooldown > 0f || _knockdownTimer > 0f) return;

            EndNeighborChat();
            ReleaseBenchIfSeated();
            ClearDualHandPose();
            _watchTimer = 0f;
            _grudgeTimer = 60f;
            NpcDialogueBrain.NoteHostility(transform);

            Vector3 knockDir = punchDir;
            knockDir.y = 0f;
            if (knockDir.sqrMagnitude < 0.01f)
            {
                knockDir = transform.position - attackerPos;
                knockDir.y = 0f;
            }
            knockDir = knockDir.sqrMagnitude > 0.001f ? knockDir.normalized : Vector3.forward;

            if (_health < 0f) _health = MaxCitizenHealth;
            _hitCount++;
            _idleTimer = 0f;

            float dmg = comboStep >= 2 ? 50f : (comboStep == 1 ? 35f : 30f);
            _health = Mathf.Max(0f, _health - dmg);
            bool knockedOut = _health <= 0f;
            bool triggerKnockdown = knockedOut || comboStep >= 2 || _hitCount >= 3;
            bool isEn = IsEnglish;
            string react;
            string bubbleText;

            if (knockedOut)
            {
                const float koDuration = 20.0f;
                _isKnockedOut = true;
                _hitCooldown = 1.2f;
                _knockdownTimer = koDuration;
                _confrontTimer = 0f;
                _pendingPunchTimer = 0f;
                _fleeTimer = 0f;
                _hitCount = 0;
                _stumbleVelocity = knockDir * 7.8f;
                transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);

                if (humanoid != null) humanoid.PlayKnockdown(koDuration);

                VisualEffectsManager.SpawnFloatingText(
                    transform.position + Vector3.up * 1.65f,
                    isEn ? "💫 KNOCKED OUT!" : "💫 BAYILDI!",
                    new Color(1.0f, 0.86f, 0.22f),
                    scale: 1.18f,
                    duration: 1.45f);
                GameFeelAudio.SpawnBurst(transform.position + Vector3.up * 1.25f, new Color(1.0f, 0.88f, 0.26f), count: 14, spread: 0.65f);
                GameFeelAudio.TriggerHitstop(0.068f, slowScale: 0.18f);

                bubbleText = isEn ? "😵 Ugh... lights out..." : "😵 Off... gözlerim karardı...";
                react = isEn ? $"💫 {citizenName} was knocked out!" : $"💫 {citizenName} bayıldı!";
                _brainState = CitizenBrainState.KnockedDown;
            }
            else if (triggerKnockdown)
            {
                _hitCooldown = 0.85f;
                _knockdownTimer = 2.4f;
                _hitCount = 0;
                _stumbleVelocity = knockDir * 6.8f;
                transform.rotation = Quaternion.LookRotation(-knockDir, Vector3.up);

                if (humanoid != null) humanoid.PlayKnockdown(2.4f);

                bubbleText = isEn ? "Oof! I'm down!" : "Ah! Yere serildim!";
                react = isEn ? $"{citizenName}: Knocked down!" : $"{citizenName}: Ah! Yere serildi!";
            }
            else
            {
                _hitCooldown = 0.22f;
                _stumbleVelocity = knockDir * (comboStep == 0 ? 3.8f : 5.6f);

                if (humanoid != null) humanoid.PlayHitReact();

                VisualEffectsManager.SpawnFloatingText(
                    transform.position + Vector3.up * 1.55f,
                    $"-{Mathf.RoundToInt(dmg)}",
                    new Color(1.0f, 0.68f, 0.28f),
                    scale: 0.88f,
                    duration: 0.65f);

                string[] pool = isEn ? HitReactionsEn : HitReactionsTr;
                react = string.Format(pool[Random.Range(0, pool.Length)], citizenName);
                int colon = react.IndexOf(':');
                bubbleText = colon >= 0 && colon + 1 < react.Length ? react.Substring(colon + 1).Trim() : react;
            }

            if (!_droppedPocketMoney && string.IsNullOrEmpty(vendorShopId) && (knockedOut || Random.value < 0.45f) && SaveManager.Instance != null)
            {
                _droppedPocketMoney = true;
                int coins = Random.Range(10, 21);
                SaveManager.Instance.AddMoney(coins);
                react += isEn ? $" (+{coins} ₺ dropped)" : $" (+{coins} ₺ düştü)";
            }

            if (!knockedOut)
            {
                bool willFightBack = isBrave || (string.IsNullOrEmpty(vendorShopId) && _hitCount >= 2 && Random.value < 0.65f);
                if (willFightBack && !isBrave)
                {
                    isBrave = true;
                }

                if (willFightBack)
                {
                    // Brave / provoked citizen squares up, chases & throws real punches that drain player Health!
                    BeginSmoothFace(-knockDir);
                    _confrontTimer = 11.5f;
                    _confrontPunchCooldown = triggerKnockdown ? 0.45f : 0.55f;
                    _pendingPunchTimer = 0f;
                    _fleeTimer = 0f;
                    if (!triggerKnockdown)
                    {
                        _brainState = CitizenBrainState.ConfrontPlayer;
                        string[] fightTr = { "Bana mı vurdun?! Al sana!", "Kiminle uğraştığını bilmiyorsun!", "Öyle kolay kaçamazsın, gel buraya!" };
                        string[] fightEn = { "You hit me?! Take that!", "You picked the wrong neighbor!", "Oh, you want a fight? Bring it!" };
                        bubbleText = isEn ? fightEn[Random.Range(0, fightEn.Length)] : fightTr[Random.Range(0, fightTr.Length)];
                        react = $"{citizenName}: {bubbleText}";
                    }
                    else
                    {
                        _brainState = CitizenBrainState.KnockedDown;
                    }
                }
                else
                {
                    _fleeTimer = 6.5f;
                    _fleeDirection = knockDir;
                    _brainState = triggerKnockdown ? CitizenBrainState.KnockedDown : CitizenBrainState.Fleeing;
                }
            }

            NpcSpeechBubbleManager.Say(transform, citizenName, bubbleText, 3.2f, NpcBubbleMood.Alert);
            NpcWorldAwareness.NotifyViolence(transform.position, attackerPos, this);
            NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                string.IsNullOrEmpty(vendorShopId) ? NeighborhoodOffenseKind.AssaultCitizen : NeighborhoodOffenseKind.AssaultStaffOrAuthority,
                transform.position,
                citizenName,
                repPenalty: string.IsNullOrEmpty(vendorShopId) ? 12 : 16,
                immediateFineTl: 0,
                heatDelta: 1.15f);

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(react);
            }
        }

        public bool OnHitByVehicle(Vector3 carPos, Vector3 carVelocity, float carSpeedKmh)
        {
            if (_vehicleHitCooldown > 0f || (TryGetComponent(out OurWorld.Vehicle.StruckPerson struck) && struck.Busy)) return false;
            _vehicleHitCooldown = 0.70f;
            _hitCooldown = 1.0f;

            EndNeighborChat();
            ReleaseBenchIfSeated();
            ClearDualHandPose();
            _watchTimer = 0f;
            _confrontTimer = 0f;
            _grudgeTimer = 75f;
            NpcDialogueBrain.NoteHostility(transform);

            Vector3 impactDir = carVelocity;
            impactDir.y = 0f;
            Vector3 awayFromCar = transform.position - carPos;
            awayFromCar.y = 0f;
            if (impactDir.sqrMagnitude < 0.04f)
            {
                impactDir = awayFromCar;
            }
            else if (awayFromCar.sqrMagnitude > 0.01f)
            {
                impactDir = (impactDir.normalized * 0.72f + awayFromCar.normalized * 0.28f);
            }
            impactDir = impactDir.sqrMagnitude > 0.001f ? impactDir.normalized : Vector3.forward;

            float downDuration = OurWorld.Vehicle.StruckPerson.Throw(transform, humanoid, carPos, carVelocity, carSpeedKmh);
            if (downDuration <= 0f) return false;
            _isAirborne = false;
            _stumbleVelocity = Vector3.zero;
            _idleTimer = 0f;

            if (carSpeedKmh >= 8f)
            {
                NeighborhoodConsequenceSystem.EnsureInstance().ReportOffense(
                    NeighborhoodOffenseKind.HitPedestrianWithCar,
                    transform.position,
                    citizenName,
                    repPenalty: 18,
                    immediateFineTl: 75,
                    heatDelta: 1.8f);
            }
            _knockdownTimer = downDuration;
            _fleeTimer = 7.5f;
            _fleeDirection = impactDir;
            _brainState = CitizenBrainState.KnockedDown;

            bool isEn = IsEnglish;
            string bubbleText = isEn ? "Watch the road!!" : "Önüne baksana!!";
            NpcSpeechBubbleManager.Say(transform, citizenName, bubbleText, 3.4f, NpcBubbleMood.Alert);
            NpcWorldAwareness.NotifyViolence(transform.position, carPos, this);

            string msg = isEn
                ? $"{citizenName} was knocked down by the car!"
                : (carSpeedKmh >= 38f
                    ? $"{citizenName} şiddetli çarpışmayla havaya savruldu!"
                    : $"{citizenName} araba çarpmasıyla yere serildi!");

            if (!_droppedPocketMoney && string.IsNullOrEmpty(vendorShopId) && Random.value < 0.50f && SaveManager.Instance != null)
            {
                _droppedPocketMoney = true;
                int coins = Random.Range(15, 31);
                SaveManager.Instance.AddMoney(coins);
                msg += isEn ? $" (+{coins} ₺ dropped)" : $" (+{coins} ₺ düştü)";
            }

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(msg);
            }
            return true;
        }

        public void Configure(Vector3 a, Vector3 b, ProceduralHumanoid hum, float speed = 1.3f, bool startHeadingToB = true)
        {
            waypoints = new[] { a, b };
            humanoid = hum;
            walkSpeed = speed;
            _waypointIndex = startHeadingToB ? 1 : 0;
            _waypointStep = startHeadingToB ? 1 : -1;
        }

        public void ConfigureSchedule(
            Vector3[] routePoints,
            SeatInteractable[] nearbySeats,
            ProceduralHumanoid hum,
            float speed = 1.3f,
            int startIndex = 0)
        {
            waypoints = routePoints;
            candidateSeats = nearbySeats;
            humanoid = hum;
            walkSpeed = speed;
            if (waypoints != null && waypoints.Length > 0)
            {
                _waypointIndex = Mathf.Clamp(startIndex, 0, waypoints.Length - 1);
            }
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (_rb != null)
            {
                _rb.isKinematic = true;
                _rb.useGravity = false;
                _rb.interpolation = RigidbodyInterpolation.None;
                _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            CapsuleCollider cap = GetComponent<CapsuleCollider>();
            if (cap != null)
            {
                cap.isTrigger = false;
                if (cap.radius < 0.25f) cap.radius = 0.32f;
                if (cap.height < 1.5f) cap.height = 1.78f;
            }

            if (humanoid == null)
            {
                humanoid = GetComponentInChildren<ProceduralHumanoid>();
            }

            _midWalkIdleCooldown = Random.Range(9f, 20f);
            _brainThinkTimer = Random.Range(0.15f, 0.55f);
            _playerGreetCooldown = Random.Range(4f, 12f);
            _socialChatCooldown = Random.Range(6f, 18f);
            _curiosityCooldown = Random.Range(8f, 20f);
            _activityCooldown = Random.Range(10f, 24f);

            // Realistic neighborhood variety: ~45% of non-vendor citizens will stand up and fight back if assaulted!
            if (!isBrave && string.IsNullOrEmpty(vendorShopId))
            {
                int seedHash = (citizenName ?? gameObject.name).GetHashCode() ^ Mathf.RoundToInt(transform.position.x * 13f + transform.position.z * 7f);
                isBrave = (Mathf.Abs(seedHash) % 100) < 45;
            }
        }

        private void Start()
        {
            if (waypoints != null && waypoints.Length > 0 && string.IsNullOrEmpty(vendorShopId))
            {
                NpcSmartNavigation.SanitizePedestrianRouteToSidewalks(waypoints);
                if (NpcSmartNavigation.IsOnVehicleRoadway(transform.position, out _, out _, 0.35f))
                {
                    Vector3 safeStart = NpcSmartNavigation.SnapPointOffRoadwayToSidewalk(transform.position, 1.60f);
                    safeStart.y = transform.position.y;
                    transform.position = safeStart;
                }
            }

            if (humanoid == null) return;

            // Scene-baked adult citizens (Selman Sokağı, Meydan, Bulvar, Esnaf) automatically receive Mixamo skins too!
            if (humanoid.GetComponent<MixamoNpcSkin>() == null && humanoid.transform.lossyScale.y >= 0.86f)
            {
                string nm = (citizenName ?? gameObject.name).ToLowerInvariant();
                bool isFemale = nm.Contains("ayşe") || nm.Contains("fatma") || nm.Contains("zeynep") || nm.Contains("elif") ||
                                nm.Contains("hatice") || nm.Contains("emine") || nm.Contains("merve") || nm.Contains("selin") ||
                                nm.Contains("teyze") || nm.Contains("abla") || nm.Contains("hanım") || nm.Contains("nene") ||
                                nm.Contains("defne") || nm.Contains("büşra") || nm.Contains("esra") || nm.Contains("sevgi");
                bool isElder = nm.Contains("amca") || nm.Contains("teyze") || nm.Contains("dede") || nm.Contains("nene") || nm.Contains("hacı");
                bool isVendor = !string.IsNullOrEmpty(vendorShopId) || nm.Contains("usta") || nm.Contains("esnaf") || nm.Contains("bakkal");

                CharacterArchetype arch = isFemale
                    ? (isElder ? CharacterArchetype.ElderFemale : CharacterArchetype.CasualFemale)
                    : (isElder ? CharacterArchetype.ElderMale : (isVendor ? CharacterArchetype.Shopkeeper : CharacterArchetype.CasualMale));

                MixamoNpcSkin.TryAttach(humanoid, arch, Color.white, leatherCoat: false, tintStrength: 0f);
            }

            // Guarantee non-Mixamo fallback / child humanoids never stay invisible!
            if (humanoid.GetComponent<MixamoNpcSkin>() == null)
            {
                Renderer[] rends = humanoid.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i] != null) rends[i].enabled = true;
                }
            }
        }

        private void OnEnable()
        {
            if (!ActiveCitizens.Contains(this)) ActiveCitizens.Add(this);
            NpcWorldAwareness.OnViolenceOccurred += HandleViolenceWitnessed;
            NpcWorldAwareness.OnHornHeard += HandleHornHeard;
            NpcWorldAwareness.OnSportHighlight += HandleSportHighlight;
            NpcWorldAwareness.OnCarAlarmSounded += HandleCarAlarmHeard;
            NpcWorldAwareness.OnPropImpactOccurred += HandlePropImpactHeard;
            NpcWorldAwareness.OnRecklessDriving += HandleRecklessDrivingWitnessed;
            NpcWorldAwareness.OnGoodDeedWitnessed += HandleGoodDeedWitnessed;
        }

        private void OnDisable()
        {
            HideJobProp();
            ActiveCitizens.Remove(this);
            NpcWorldAwareness.OnViolenceOccurred -= HandleViolenceWitnessed;
            NpcWorldAwareness.OnHornHeard -= HandleHornHeard;
            NpcWorldAwareness.OnSportHighlight -= HandleSportHighlight;
            NpcWorldAwareness.OnCarAlarmSounded -= HandleCarAlarmHeard;
            NpcWorldAwareness.OnPropImpactOccurred -= HandlePropImpactHeard;
            NpcWorldAwareness.OnRecklessDriving -= HandleRecklessDrivingWitnessed;
            NpcWorldAwareness.OnGoodDeedWitnessed -= HandleGoodDeedWitnessed;
            EndNeighborChat();
            ReleaseBenchIfSeated();
        }

        private void HandleViolenceWitnessed(Vector3 incidentPos, Vector3 attackerPos, TownPedestrian victim)
        {
            if (victim == this || _knockdownTimer > 0f || _isAirborne) return;
            Vector3 delta = transform.position - incidentPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist > 16f || !NpcPathPlanner.LineFree(transform, transform.position, incidentPos, out _)) return;

            EndNeighborChat();
            ReleaseBenchIfSeated();
            ClearDualHandPose();
            _watchTimer = 0f;

            bool isEn = IsEnglish;
            if (isBrave && dist <= 13f)
            {
                _confrontTimer = 6.5f;
                _confrontPunchCooldown = 1.1f;
                _brainState = CitizenBrainState.ConfrontPlayer;
                string shout = isEn ? "Hey! Don't cause trouble in our neighborhood!" : "Hey! Mahallede olay çıkarma, dur bakalım!";
                NpcSpeechBubbleManager.Say(transform, citizenName, shout, 3.4f, NpcBubbleMood.Alert);
            }
            else if (victim != null && victim._knockdownTimer > 1.2f && dist <= 13.5f && Random.value < 0.42f)
            {
                // Compassionate neighbor rushes over to check on the fallen victim!
                _helpingVictim = victim;
                _helpTimer = 5.5f;
                _brainState = CitizenBrainState.HelpingVictim;
                string helpShout = isEn ? "Neighbor, are you okay?! Hang on!" : "Komşu iyi misin?! Hemen geliyorum!";
                NpcSpeechBubbleManager.Say(transform, citizenName, helpShout, 3.2f, NpcBubbleMood.Alert);
            }
            else
            {
                Vector3 away = transform.position - attackerPos;
                away.y = 0f;
                _fleeDirection = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
                _fleeTimer = Random.Range(4.8f, 7.2f);
                _brainState = CitizenBrainState.Fleeing;
                if (humanoid != null) humanoid.PlayStartled(0.85f);
                string panic = isEn ? "Whoa! A fight — get back!" : "Ayy! Kavga var, uzaklaşın!";
                NpcSpeechBubbleManager.Say(transform, citizenName, panic, 3.0f, NpcBubbleMood.Alert);
            }
        }

        private void HandleCarAlarmHeard(Vector3 alarmPos)
        {
            if (IsBusyOrPanicking || _eventReactCooldown > 0f) return;
            Vector3 d = alarmPos - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 22f * 22f) return;

            _eventReactCooldown = 11f;
            _watchTargetPos = alarmPos;
            _watchTimer = 2.8f;
            _watchingCat = false;
            _brainState = CitizenBrainState.WatchingInterest;
            BeginSmoothFace(d, 0.3f);
            humanoid?.PlayStartled(0.62f, alarmPos);
            if (d.sqrMagnitude <= 15f * 15f && Random.value < 0.55f)
            {
                string line = IsEnglish ? "Hey! Whose car alarm is going off?!" : "Kimin arabasının alarmı ötüyor öyle?!";
                NpcSpeechBubbleManager.Say(transform, citizenName, line, 2.8f, NpcBubbleMood.Alert);
            }
        }

        private void HandlePropImpactHeard(Vector3 impactPos, Vector3 throwerPos, string propLabel)
        {
            if (IsBusyOrPanicking || _eventReactCooldown > 0f) return;
            Vector3 d = impactPos - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 12f * 12f) return;

            _eventReactCooldown = 8f;
            BeginSmoothFace(d, 0.25f);
            _idleTimer = Mathf.Max(_idleTimer, 1.8f);
            humanoid?.PlayStartled(0.75f, impactPos);
            if (d.sqrMagnitude <= 9.5f * 9.5f)
            {
                string line = IsEnglish ? "Whoa! Watch what you're throwing!" : "Hop! Dikkat etsene, kafamıza gelecekti!";
                NpcSpeechBubbleManager.Say(transform, citizenName, line, 2.8f, NpcBubbleMood.Alert);
            }
        }

        private void HandleRecklessDrivingWitnessed(Vector3 carPos, Vector3 carForward, float speedKmh)
        {
            if (IsBusyOrPanicking || _eventReactCooldown > 0f) return;
            Vector3 toMe = transform.position - carPos;
            toMe.y = 0f;
            if (toMe.sqrMagnitude > 14f * 14f) return;

            _eventReactCooldown = 9f;
            BeginSmoothFace(-toMe, 0.25f);
            humanoid?.PlayStartled(0.72f, carPos);
            if (Random.value < 0.50f)
            {
                string line = IsEnglish
                    ? "Slow down! This is a residential street!"
                    : "Yavaş ol kardeşim, mahalle arası burası!";
                NpcSpeechBubbleManager.Say(transform, citizenName, line, 2.8f, NpcBubbleMood.Alert);
            }
        }

        private void HandleGoodDeedWitnessed(Vector3 deedPos, string deedTag)
        {
            if (IsBusyOrPanicking || _eventReactCooldown > 0f || _grudgeTimer > 0f) return;
            Vector3 d = deedPos - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 16f * 16f) return;

            if (!NpcPathPlanner.LineFree(transform, transform.position, deedPos, out _)) return;
            _eventReactCooldown = 14f;
            BeginSmoothFace(d, 0.3f);
            humanoid?.PlayWave();
            if (Random.value < 0.65f)
            {
                string line = IsEnglish
                    ? "Way to go, Deniz! Best neighbor in Çınarlı!"
                    : "Helal olsun Deniz! Mahallemizin gururusun!";
                NpcSpeechBubbleManager.Say(transform, citizenName, line, 3.0f, NpcBubbleMood.Friendly);
            }
        }

        private void HandleHornHeard(Vector3 carPos, Vector3 carForward)
        {
            if (_knockdownTimer > 0f || _isAirborne || _fleeTimer > 0f || _occupiedSeat != null) return;
            Vector3 toMe = transform.position - carPos;
            toMe.y = 0f;
            float dist = toMe.magnitude;
            if (dist > 13.5f || _carSidestepCooldown > 0f) return;
            if (!NpcWorldAwareness.InHornPath(toMe, carForward))
            {
                if (dist < 6f && !IsBusyOrPanicking && _eventReactCooldown <= 0f)
                {
                    BeginSmoothFace(-toMe, .25f);
                    _eventReactCooldown = 4f;
                }
                return;
            }

            EndNeighborChat();
            if (humanoid != null && _startledCooldown <= 0f)
            {
                humanoid.PlayStartled(0.9f);
                _startledCooldown = 2.5f;
            }

            // Smartly sidestep perpendicular away from the honking car's lane!
            Vector3 rightOfCar = Vector3.Cross(Vector3.up, carForward).normalized;
            float sideSign = Vector3.Dot(toMe, rightOfCar) >= 0f ? 1f : -1f;
            _sidestepDir = NpcSmartNavigation.IsOnVehicleRoadway(transform.position, out Vector3 curb, out _) ? curb : rightOfCar * sideSign;
            _sidestepPeakSpeed = 3.2f;
            _sidestepDuration = 0.85f;
            _sidestepTimer = 0.85f;
            _carSidestepCooldown = 1.2f;
            _idleTimer = Mathf.Max(_idleTimer, 1.4f);

            if (toMe.sqrMagnitude > 0.04f)
            {
                BeginSmoothFace(-toMe);
            }

            if (dist <= 11.5f)
            {
                bool isEn = IsEnglish;
                string[] hornTr = { "Tamam tamam, geçiyoruz!", "Hey yavaş ol şoför!", "Korna çalma komşu, duyduk!" };
                string[] hornEn = { "Alright, alright, moving!", "Easy on the horn, driver!", "Whoa, watch where you're going!" };
                string text = isEn ? hornEn[Random.Range(0, hornEn.Length)] : hornTr[Random.Range(0, hornTr.Length)];
                NpcSpeechBubbleManager.Say(transform, citizenName, text, 2.8f, NpcBubbleMood.Alert);
            }
        }

        private void HandleSportHighlight(Vector3 arenaPos)
        {
            if (IsBusyOrPanicking) return;
            Vector3 delta = arenaPos - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > 26f * 26f) return;

            _watchTargetPos = arenaPos;
            _watchTimer = 3.2f;
            _watchingCat = false;
            _brainState = CitizenBrainState.WatchingInterest;
            BeginSmoothFace(arenaPos - transform.position);
            if (humanoid != null) humanoid.PlaySportAnim(SportAnimKind.VictoryJump, 0.62f);

            bool isEn = IsEnglish;
            string cheer = isEn ? "What a victory! Go Deniz!" : "Helal olsun Deniz! Müthiş maç!";
            NpcSpeechBubbleManager.Say(transform, citizenName, cheer, 3.2f, NpcBubbleMood.Weather);
        }

        private static Vector3 FlatForward(Transform t)
        {
            Vector3 f = t != null ? t.forward : Vector3.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
        }

        private static float ComputeSeatFloor(Transform sitPoint, float fallbackY)
        {
            if (sitPoint == null) return fallbackY;
            Vector3 origin = sitPoint.position + sitPoint.forward * 0.47f + Vector3.up * 0.2f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 1.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.point.y < sitPoint.position.y - 0.15f)
            {
                return hit.point.y;
            }
            return fallbackY;
        }

        private void BeginSmoothFace(Vector3 worldDir, float duration = 0.35f)
        {
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude <= 0.001f) return;
            _faceTarget = Quaternion.LookRotation(worldDir.normalized, Vector3.up);
            _faceTurnTimer = Mathf.Max(_faceTurnTimer, duration);
        }

        private bool UpdateSmoothFace(float dt)
        {
            if (_faceTurnTimer <= 0f) return false;
            _faceTurnTimer = Mathf.Max(0f, _faceTurnTimer - dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, _faceTarget, 1f - Mathf.Exp(-12f * dt));
            return Quaternion.Angle(transform.rotation, _faceTarget) > 4f;
        }

        private void ReleaseBenchIfSeated()
        {
            if (_occupiedSeat != null)
            {
                if ((_seatPhase == SeatPhase.Seated || _seatPhase == SeatPhase.SittingDown || _seatPhase == SeatPhase.StandingUp) &&
                    _occupiedSeat.SitPoint != null)
                {
                    Vector3 standPos = _occupiedSeat.SitPoint.position + FlatForward(_occupiedSeat.SitPoint) * 0.6f;
                    standPos.y = _preSitPosition.y;
                    transform.position = standPos;
                }
                _occupiedSeat.SetOccupied(false);
                _occupiedSeat = null;
            }
            _seatPhase = SeatPhase.None;
            _seatPhaseTimer = 0f;
            if (humanoid != null && humanoid.IsSitting)
            {
                humanoid.SetSitting(false, driving: false);
            }
        }

        private void ClearDualHandPose()
        {
            HideJobProp();
            _rainShieldWeight = 0f;
            _rainShieldActive = false;
            if (humanoid != null)
            {
                humanoid.SetDualHandAction(false, Vector3.zero, Vector3.zero, 0f, 0f, 0f, 0f, 0f);
            }
        }

        private void UpdateRainShieldPose(float dt, bool wantShield)
        {
            if (humanoid == null) return;
            float rate = wantShield ? 3.0f : 3.6f;
            _rainShieldWeight = Mathf.MoveTowards(_rainShieldWeight, wantShield ? 1f : 0f, rate * dt);
            if (_rainShieldWeight > 0.001f)
            {
                float scaleY = humanoid.transform.lossyScale.y;
                Vector3 headBase = humanoid.HeadTransform != null
                    ? humanoid.HeadTransform.position
                    : transform.position + Vector3.up * (1.56f * scaleY);
                Vector3 shieldHand = headBase
                    + transform.up * (0.21f * scaleY)
                    + transform.forward * (0.14f * scaleY)
                    + transform.right * (0.05f * scaleY);
                float w = Mathf.SmoothStep(0f, 1f, _rainShieldWeight);
                humanoid.SetDualHandAction(true, Vector3.zero, shieldHand, 0f, w * 0.84f, w * 11f, w * 9f, w * 0.015f);
                _rainShieldActive = true;
            }
            else if (_rainShieldActive)
            {
                ClearDualHandPose();
            }
        }

        private void UpdateVehicleSidestep(float dt)
        {
            if (_rainShieldActive) UpdateRainShieldPose(dt, false);
            _sidestepTimer = Mathf.Max(0f, _sidestepTimer - dt);
            float u = 1f - Mathf.Clamp01(_sidestepTimer / Mathf.Max(0.1f, _sidestepDuration));
            float env = Mathf.Sin(u * Mathf.PI);
            float stepSpd = _sidestepPeakSpeed * env;
            bool turning = UpdateSmoothFace(dt);

            Vector3 dir = _sidestepDir.sqrMagnitude > 0.001f ? _sidestepDir : transform.right;
            bool moved = false;
            if (stepSpd > 0.01f)
            {
                Vector3 moveRef = dir;
                moved = MoveSafely(dir * (stepSpd * dt), ref moveRef, false, urgent: true);
            }
            if (!moved) NpcPathPlanner.ResetMotion(transform);
            _currentSpeed = moved ? stepSpd : 0f;
            if (humanoid != null)
            {
                float shown = moved ? NpcPathPlanner.ShownSpeed(transform, stepSpd, dt) : 0f;
                float locoSpeed = turning && shown < 0.45f ? 0.5f : shown;
                humanoid.SetLocomotion(locoSpeed, grounded: true, verticalVelocity: 0f, dir);
            }
        }

        private void EndNeighborChat()
        {
            if (_chatPartner != null)
            {
                TownPedestrian other = _chatPartner;
                _chatPartner = null;
                if (other._chatPartner == this)
                {
                    other._chatPartner = null;
                    other._chatTimer = 0f;
                    other._pendingChatReply = null;
                    if (other._brainState == CitizenBrainState.ChattingWithNeighbor)
                    {
                        other._brainState = CitizenBrainState.Patrol;
                    }
                    if (other.humanoid != null) other.humanoid.SetTalking(false);
                }
            }
            _chatTimer = 0f;
            _pendingChatReply = null;
            if (humanoid != null) humanoid.SetTalking(false);
            if (_brainState == CitizenBrainState.ChattingWithNeighbor)
            {
                _brainState = CitizenBrainState.Patrol;
            }
        }

        private Renderer[] _cullRends;
        private MixamoNpcSkin _cachedMixamoSkin;
        private bool _mixamoSkinCached;
        private bool _isFarCulled;
        private int _lodPhase = -1;

        private void SetFarCulledVisuals(bool culled)
        {
            if (_isFarCulled == culled) return;
            _isFarCulled = culled;
            if (culled) HideJobProp();

            if (humanoid != null) humanoid.enabled = !culled;

            if (!_mixamoSkinCached)
            {
                _mixamoSkinCached = true;
                _cachedMixamoSkin = GetComponentInChildren<MixamoNpcSkin>(true);
            }

            if (_cachedMixamoSkin != null)
            {
                _cachedMixamoSkin.SetFarDormant(culled);
                return;
            }

            if (_cullRends == null) _cullRends = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < _cullRends.Length; i++)
            {
                if (_cullRends[i] != null) _cullRends[i].enabled = !culled;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.00001f) return;

            if (_jobProp != null && (_brainState != CitizenBrainState.DailyActivity || _activityTimer <= 0f))
                HideJobProp();
            int frame = Time.frameCount;
            if (_budgetFrame != frame)
            {
                _budgetFrame = frame;
                _budgetActiveCount = 0;
            }

            // Unified CPU & GPU Skinning LOD: sleep distant pedestrians (0 ms LateUpdate + 0 skinning) across all platforms!
            if (_lodPhase < 0) _lodPhase = (GetHashCode() & 0x7fffffff) % 3;
            bool urgentState = _isAirborne || _knockdownTimer > 0f || _fleeTimer > 0f || _confrontTimer > 0f || _followPlayerTimer > 0f || _stumbleVelocity.sqrMagnitude > 0.01f;
            PlayerModeController pmc = PlayerModeController.Instance;
            if (!urgentState && pmc != null)
            {
                Vector3 pp = pmc.ViewFocus;
                Vector3 mp = transform.position;
                float dx = mp.x - pp.x;
                float dz = mp.z - pp.z;
                float distSq = dx * dx + dz * dz;
                bool isLow = GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == GraphicsTier.Low;
                float cullR = isLow ? 48f : 62f;
                int maxActivePeds = isLow ? 10 : 16;
                bool isShopVendor = !string.IsNullOrEmpty(vendorShopId);
                if (distSq > cullR * cullR || (_budgetActiveCount >= maxActivePeds && !isShopVendor && distSq > 22f * 22f))
                {
                    if (!_isFarCulled) SetFarCulledVisuals(true);
                    return;
                }
                if (_isFarCulled)
                {
                    SetFarCulledVisuals(false);
                }
                _budgetActiveCount++;

                if (distSq > 24f * 24f)
                {
                    if (((frame + _lodPhase) % 3) != 0) return;
                    dt = Mathf.Min(dt * 3f, 0.12f);
                }
            }
            else if (_isFarCulled)
            {
                SetFarCulledVisuals(false);
            }

            if (_startledCooldown > 0f) _startledCooldown -= dt;
            if (_hitCooldown > 0f) _hitCooldown -= dt;
            if (_bumpCooldown > 0f) _bumpCooldown -= dt;
            if (_vehicleHitCooldown > 0f) _vehicleHitCooldown -= dt;
            if (_carSidestepCooldown > 0f) _carSidestepCooldown -= dt;
            if (_playerGreetCooldown > 0f) _playerGreetCooldown -= dt;
            if (_socialChatCooldown > 0f) _socialChatCooldown -= dt;
            if (_curiosityCooldown > 0f) _curiosityCooldown -= dt;
            if (_rainSpeechCooldown > 0f) _rainSpeechCooldown -= dt;
            if (_grudgeTimer > 0f) _grudgeTimer -= dt;
            if (_activityCooldown > 0f) _activityCooldown -= dt;
            if (_eventReactCooldown > 0f) _eventReactCooldown -= dt;

            // 1. Seated bench state machine (walk to bench -> turn -> sit -> seated -> stand up smoothly)
            if (_occupiedSeat != null)
            {
                if (_rainShieldActive) UpdateRainShieldPose(dt, false);
                UpdateBenchSeatStateMachine(dt);
                return;
            }

            // 2. Ballistic air-launch after vehicle strike
            if (_isAirborne)
            {
                _brainState = CitizenBrainState.KnockedDown;
                _airVelocity.y -= 21.0f * dt;
                Vector3 nextAir = transform.position + _airVelocity * dt;
                nextAir.x = Mathf.Clamp(nextAir.x, -245f, 245f);
                nextAir.z = Mathf.Clamp(nextAir.z, -245f, 245f);

                if (nextAir.y <= 0.02f)
                {
                    nextAir.y = 0.02f;
                    if (_airVelocity.y < -3.6f)
                    {
                        _airVelocity.y = -_airVelocity.y * 0.28f;
                        _airVelocity.x *= 0.62f;
                        _airVelocity.z *= 0.62f;
                    }
                    else
                    {
                        _isAirborne = false;
                        _stumbleVelocity = new Vector3(_airVelocity.x * 0.55f, 0f, _airVelocity.z * 0.55f);
                        _airVelocity = Vector3.zero;
                    }
                }

                transform.position = nextAir;
                if (_knockdownTimer > 0f) _knockdownTimer -= dt;
                if (humanoid != null) humanoid.SetLocomotion(0f, grounded: false, verticalVelocity: _airVelocity.y);
                return;
            }

            // 3. Stumble / knockback slide
            if (_stumbleVelocity.sqrMagnitude > 0.01f)
            {
                Vector3 dummyDir = _stumbleVelocity.normalized;
                MoveSafely(_stumbleVelocity * dt, ref dummyDir, false, urgent: true);
                _stumbleVelocity = Vector3.MoveTowards(_stumbleVelocity, Vector3.zero, (_knockdownTimer > 0f ? 9.5f : 11f) * dt);
            }

            // 4. Knocked down / unconscious recovery
            if (_knockdownTimer > 0f)
            {
                _brainState = CitizenBrainState.KnockedDown;
                _knockdownTimer -= dt;
                if (humanoid != null) humanoid.SetLocomotion(0f, grounded: true, verticalVelocity: 0f);
                if (_knockdownTimer <= 0f && _isKnockedOut)
                {
                    _isKnockedOut = false;
                    _health = MaxCitizenHealth;
                    _confrontTimer = 0f;
                    _pendingPunchTimer = 0f;
                    _brainState = CitizenBrainState.Patrol;
                    NpcSpeechBubbleManager.Say(transform, citizenName,
                        IsEnglish ? "😵 Ugh... my head is spinning..." : "😵 Ah başım... gözlerim yeni açıldı...",
                        2.8f, NpcBubbleMood.Alert);
                }
                return;
            }

            // 5. Panic flee sprint (wall-aware steering so fleeing citizens slide around buildings!)
            if (_fleeTimer > 0f)
            {
                _brainState = CitizenBrainState.Fleeing;
                _fleeTimer -= dt;
                ClearDualHandPose();
                bool fleeMoved = false;
                if (_fleeDirection.sqrMagnitude > 0.01f)
                {
                    Quaternion fleeRot = Quaternion.LookRotation(_fleeDirection, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, fleeRot, 1f - Mathf.Exp(-10f * dt));
                    fleeMoved = MoveSafely(transform.forward * (4.6f * dt), ref _fleeDirection, true, urgent: true);
                }
                if (!fleeMoved) NpcPathPlanner.ResetMotion(transform);
                if (humanoid != null) humanoid.SetLocomotion(fleeMoved ? NpcPathPlanner.ShownSpeed(transform, 4.6f, dt) : 0f, grounded: true, verticalVelocity: 0f);
                if (_fleeTimer <= 0f) _brainState = CitizenBrainState.Patrol;
                return;
            }

            // 6. Vehicle yield / horn sidestep dodge (smooth eased turn + wall-safe side-step)
            if (_sidestepTimer > 0f)
            {
                UpdateVehicleSidestep(dt);
                return;
            }

            // 7. Brave Citizen Confrontation!
            if (_confrontTimer > 0f)
            {
                if (_rainShieldActive) UpdateRainShieldPose(dt, false);
                UpdateBraveConfrontation(dt);
                return;
            }

            bool onRoadway = NpcSmartNavigation.IsOnVehicleRoadway(transform.position, out Vector3 roadToCurbDir, out _);
            if (onRoadway)
            {
                // Never stop to chat, watch, or check smartphone in the middle of an asphalt roadway!
                if (_brainState == CitizenBrainState.ChattingWithNeighbor) EndNeighborChat();
                _watchTimer = 0f;
                if (_activityTimer > 0f) ClearDualHandPose();
                _activityWorkPose = CitizenWorkPose.None;
                _activityTimer = 0f;
                _idleTimer = 0f;
            }

            // 8. Autonomous Neighbor-to-Neighbor Sidewalk Conversation!
            if (_brainState == CitizenBrainState.ChattingWithNeighbor)
            {
                if (_rainShieldActive) UpdateRainShieldPose(dt, false);
                UpdateNeighborChat(dt);
                return;
            }

            // 9. Curious World Watching (Cat petting / Sports cheering!)
            if (_watchTimer > 0f)
            {
                if (_rainShieldActive && !_watchingCat) UpdateRainShieldPose(dt, false);
                UpdateWatchingInterest(dt);
                return;
            }

            // 9b. Smart Companion Walk-Along ("Beraber Yürüyelim")!
            if (_followPlayerTimer > 0f)
            {
                UpdateFollowingPlayer(dt);
                return;
            }

            // 9c. Compassionate Neighbor Helping a Fallen Victim!
            if (_helpTimer > 0f)
            {
                UpdateHelpingVictim(dt);
                return;
            }

            // 9d. Realistic Daily Micro-Activity (Checking smartphone / Window-shopping / Fountain stop)!
            if (_activityTimer > 0f)
            {
                UpdateDailyActivity(dt);
                return;
            }

            // Periodic Smart Brain Evaluation (staggered, distance-culled within 48 m)
            _brainThinkTimer -= dt;
            if (_brainThinkTimer <= 0f)
            {
                _brainThinkTimer = Random.Range(0.28f, 0.44f);
                EvaluateSmartBrain();
            }

            // Check approaching player/traffic/bicycle vehicle for yield / smooth side-step / startled pose
            bool yieldingToCar = EvaluateApproachingCar();
            if (_sidestepTimer > 0f)
            {
                UpdateVehicleSidestep(dt);
                return;
            }

            bool isRaining = IsRaining();
            bool isNight = IsNightTime();

            // Intelligent Rain Shelter Seeking: jog to nearest awning/gazebo/portico and wait out the shower!
            if (isRaining && waypoints != null && waypoints.Length >= 2)
            {
                if (!_hasRainShelter && NpcSmartNavigation.TryFindNearestRainShelter(transform.position, 22f, out Vector3 shelter))
                {
                    _rainShelterTarget = shelter;
                    _hasRainShelter = true;
                    _atRainShelter = false;
                }
                if (_hasRainShelter)
                {
                    UpdateRainShelterBehavior(dt, yieldingToCar);
                    return;
                }
            }
            else if (_hasRainShelter)
            {
                _hasRainShelter = false;
                _atRainShelter = false;
            }

            _brainState = isRaining ? CitizenBrainState.RainHurry : CitizenBrainState.Patrol;

            UpdateHeadEyeContact();

            if (waypoints == null || waypoints.Length < 2)
            {
                UpdateRainShieldPose(dt, false);
                bool turningIdle = UpdateSmoothFace(dt);
                if (humanoid != null) humanoid.SetLocomotion(turningIdle ? 0.5f : 0f, grounded: true, verticalVelocity: 0f);
                return;
            }

            float desiredSpeed = 0f;
            float effectiveWalkSpeed = isRaining ? Mathf.Max(walkSpeed * 1.9f, 2.55f) : (isNight ? walkSpeed * 1.25f : walkSpeed);
            if (onRoadway) effectiveWalkSpeed = Mathf.Max(effectiveWalkSpeed * 1.38f, 2.35f);
            bool turningInPlace = false;
            float shownSpeed = -1f;

            if (yieldingToCar)
            {
                if (onRoadway)
                {
                    // On asphalt: NEVER freeze motionless in front of an oncoming car — dash onto the nearest sidewalk!
                    _sidestepDir = roadToCurbDir;
                    _sidestepDuration = 0.85f;
                    _sidestepPeakSpeed = 3.85f;
                    _sidestepTimer = 0.85f;
                    UpdateVehicleSidestep(dt);
                    return;
                }
                desiredSpeed = 0f;
                turningInPlace = UpdateSmoothFace(dt);
            }
            else if (_idleTimer > 0f && !isRaining && !onRoadway)
            {
                _idleTimer -= dt;
                desiredSpeed = 0f;
                turningInPlace = UpdateSmoothFace(dt);
            }
            else
            {
                if (!isRaining && !isNight && !onRoadway)
                {
                    _midWalkIdleCooldown -= dt;
                    if (_midWalkIdleCooldown <= 0f)
                    {
                        _midWalkIdleCooldown = Random.Range(14f, 28f);
                        _idleTimer = Random.Range(2.5f, 5.0f);
                    }
                }

                if (_idleTimer <= 0f || isRaining)
                {
                    _faceTurnTimer = 0f;
                    Vector3 target = waypoints[_waypointIndex];
                    Vector3 toTarget = target - transform.position;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;

                    if (dist < 0.48f)
                    {
                        AdvanceScheduleWaypoint(isRaining, isNight);
                    }
                    else
                    {
                        NpcWay way = NpcPathPlanner.Steer(transform, target, out Vector3 smartDir);
                        if (way == NpcWay.Blocked) { AdvanceScheduleWaypoint(isRaining, isNight); _idleTimer = Mathf.Max(_idleTimer, .4f); }
                        Quaternion targetRot = Quaternion.LookRotation(smartDir, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-turnSpeed * dt));

                        float facingDot = Mathf.Clamp01(Vector3.Dot(transform.forward, smartDir));
                        desiredSpeed = way == NpcWay.Go ? effectiveWalkSpeed * Mathf.Lerp(0.35f, 1f, facingDot) : 0f;
                        Vector3 moveDir = transform.forward;
                        if (desiredSpeed > 0.01f)
                        {
                            float stepSpeed = Mathf.MoveTowards(_currentSpeed, desiredSpeed, 4.8f * dt);
                            if (MoveSafely(moveDir * (stepSpeed * dt), ref moveDir, false))
                            {
                                NpcPathPlanner.SettleOnGround(transform, dt);
                                shownSpeed = NpcPathPlanner.ShownSpeed(transform, stepSpeed, dt);
                            }
                            else
                            {
                                desiredSpeed = 0f;
                                _currentSpeed = 0f;
                                NpcPathPlanner.ResetMotion(transform);
                                shownSpeed = 0f;
                            }
                        }
                        else
                        {
                            NpcPathPlanner.ResetMotion(transform);
                            shownSpeed = 0f;
                        }
                    }
                }
            }

            _currentSpeed = Mathf.MoveTowards(_currentSpeed, desiredSpeed, 4.8f * dt);

            // Smoothly blend single-hand overhead rain shield in while hurrying in rain, and release smoothly when stopping or rain ends!
            bool wantRainShield = isRaining && !yieldingToCar && _occupiedSeat == null && _currentSpeed > 0.35f;
            UpdateRainShieldPose(dt, wantRainShield);

            if (humanoid != null)
            {
                humanoid.SetLocomotion(turningInPlace ? Mathf.Max(_currentSpeed, 0.5f) : shownSpeed >= 0f ? Mathf.Min(shownSpeed, _currentSpeed) : _currentSpeed, grounded: true, verticalVelocity: 0f);
            }
        }

        private void UpdateBenchSeatStateMachine(float dt)
        {
            if (_occupiedSeat == null || _occupiedSeat.SitPoint == null)
            {
                ReleaseBenchIfSeated();
                return;
            }

            _brainState = CitizenBrainState.BenchBreak;
            bool raining = IsRaining();
            Transform sitPoint = _occupiedSeat.SitPoint;

            // Fallback to instant behaviour if humanoid rig is absent
            if (humanoid == null)
            {
                _sitTimer -= dt;
                if (_sitTimer <= 0f || raining)
                {
                    _occupiedSeat.SetOccupied(false);
                    _occupiedSeat = null;
                    _seatPhase = SeatPhase.None;
                    transform.SetPositionAndRotation(_preSitPosition, _preSitRotation);
                    _idleTimer = raining ? 0f : 0.6f;
                    _brainState = raining ? CitizenBrainState.RainHurry : CitizenBrainState.Patrol;
                }
                return;
            }

            Vector3 seatFwd = FlatForward(sitPoint);

            switch (_seatPhase)
            {
                case SeatPhase.Approaching:
                {
                    if (raining)
                    {
                        _occupiedSeat.SetOccupied(false);
                        _occupiedSeat = null;
                        _seatPhase = SeatPhase.None;
                        _seatPhaseTimer = 0f;
                        _idleTimer = 0f;
                        _brainState = CitizenBrainState.RainHurry;
                        return;
                    }

                    _seatPhaseTimer += dt;
                    Vector3 toApproach = _seatApproachPoint - transform.position;
                    toApproach.y = 0f;
                    float dist = toApproach.magnitude;

                    if (dist < 0.12f || _seatPhaseTimer >= 14f)
                    {
                        if (_seatPhaseTimer >= 14f && dist >= 0.12f)
                        {
                            transform.position = _seatApproachPoint;
                        }
                        _seatPhase = SeatPhase.Turning;
                        _seatPhaseTimer = 0f;
                        _seatRotFrom = transform.rotation;
                        _currentSpeed = 0f;
                        humanoid.SetLocomotion(0.6f, true, 0f);
                    }
                    else
                    {
                        Vector3 dir = toApproach / dist;
                        NpcWay way = dist > .8f ? NpcPathPlanner.Steer(transform, _seatApproachPoint, out dir) : NpcWay.Go;
                        if (way == NpcWay.Blocked)
                        {
                            // no way to that bench: leave it to somebody else
                            _occupiedSeat.SetOccupied(false);
                            _occupiedSeat = null;
                            _seatPhase = SeatPhase.None;
                            _seatPhaseTimer = 0f;
                            _idleTimer = .6f;
                            _brainState = CitizenBrainState.Patrol;
                            return;
                        }
                        Quaternion walkRot = Quaternion.LookRotation(dir, Vector3.up);
                        transform.rotation = Quaternion.Slerp(transform.rotation, walkRot, 1f - Mathf.Exp(-turnSpeed * dt));
                        float facingDot = Mathf.Clamp01(Vector3.Dot(transform.forward, dir));
                        float desiredWalk = way == NpcWay.Go ? walkSpeed * Mathf.Lerp(0.45f, 1f, facingDot) : 0f;
                        _currentSpeed = Mathf.MoveTowards(_currentSpeed, desiredWalk, 5.2f * dt);
                        float stepDist = Mathf.Min(dist, _currentSpeed * dt);
                        Vector3 moveDir = dir;
                        bool seatMoved = stepDist > 0.0001f && MoveSafely(dir * stepDist, ref moveDir, false);
                        if (!seatMoved)
                        {
                            _currentSpeed = 0f;
                            NpcPathPlanner.ResetMotion(transform);
                        }
                        humanoid.SetLocomotion(seatMoved ? NpcPathPlanner.ShownSpeed(transform, _currentSpeed, dt) : 0f, true, 0f, dir);
                    }

                    UpdateHeadEyeContact();
                    break;
                }

                case SeatPhase.Turning:
                {
                    if (raining)
                    {
                        _occupiedSeat.SetOccupied(false);
                        _occupiedSeat = null;
                        _seatPhase = SeatPhase.None;
                        _seatPhaseTimer = 0f;
                        _idleTimer = 0f;
                        _brainState = CitizenBrainState.RainHurry;
                        return;
                    }

                    _seatPhaseTimer += dt;
                    float t = Mathf.Clamp01(_seatPhaseTimer / 0.4f);
                    Quaternion targetRot = Quaternion.LookRotation(seatFwd, Vector3.up);
                    transform.rotation = Quaternion.Slerp(_seatRotFrom, targetRot, Mathf.SmoothStep(0f, 1f, t));
                    humanoid.SetLocomotion(0.6f * (1f - t), true, 0f);

                    if (t >= 1f)
                    {
                        transform.rotation = targetRot;
                        _seatMoveFrom = transform.position;
                        _seatRotFrom = transform.rotation;
                        _seatPhase = SeatPhase.SittingDown;
                        _seatPhaseTimer = 0f;
                        humanoid.BeginSeatTransition(_seatFloorY, true, 0.9f);
                    }
                    break;
                }

                case SeatPhase.SittingDown:
                {
                    _seatPhaseTimer += dt;
                    float posT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_seatPhaseTimer / 0.9f));
                    float rotT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_seatPhaseTimer / (0.9f * 0.66f)));
                    transform.SetPositionAndRotation(
                        Vector3.Lerp(_seatMoveFrom, sitPoint.position, posT),
                        Quaternion.Slerp(_seatRotFrom, sitPoint.rotation, rotT));
                    humanoid.SetLocomotion(0f, true, 0f);

                    if (_seatPhaseTimer >= 0.9f)
                    {
                        transform.SetPositionAndRotation(sitPoint.position, sitPoint.rotation);
                        _seatPhase = SeatPhase.Seated;
                        _seatPhaseTimer = 0f;
                    }
                    break;
                }

                case SeatPhase.Seated:
                {
                    _sitTimer -= dt;
                    if (_sitTimer <= 0f || raining)
                    {
                        _seatStandPoint = sitPoint.position + seatFwd * 0.6f;
                        _seatStandPoint.y = _preSitPosition.y;
                        _seatMoveFrom = transform.position;
                        _seatStandUpDuration = raining ? 0.6f : 0.85f;
                        _seatPhase = SeatPhase.StandingUp;
                        _seatPhaseTimer = 0f;
                        humanoid.BeginSeatTransition(_seatFloorY, false, _seatStandUpDuration);
                    }
                    else
                    {
                        UpdateHeadEyeContact();
                    }
                    break;
                }

                case SeatPhase.StandingUp:
                {
                    _seatPhaseTimer += dt;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_seatPhaseTimer / Mathf.Max(0.1f, _seatStandUpDuration)));
                    transform.position = Vector3.Lerp(_seatMoveFrom, _seatStandPoint, t);
                    humanoid.SetLocomotion(0f, true, 0f);

                    if (_seatPhaseTimer >= _seatStandUpDuration &&
                        (!humanoid.IsSeatTransitionActive || _seatPhaseTimer >= _seatStandUpDuration + 0.5f))
                    {
                        transform.position = _seatStandPoint;
                        _occupiedSeat.SetOccupied(false);
                        _occupiedSeat = null;
                        _seatPhase = SeatPhase.None;
                        _seatPhaseTimer = 0f;
                        if (humanoid.IsSitting) humanoid.SetSitting(false, driving: false);
                        _idleTimer = raining ? 0f : 0.6f;
                        _brainState = raining ? CitizenBrainState.RainHurry : CitizenBrainState.Patrol;
                    }
                    break;
                }

                default:
                    ReleaseBenchIfSeated();
                    break;
            }
        }

        private bool MoveSafely(Vector3 displacement, ref Vector3 persistentDir, bool steerPersistentDir, bool urgent = false)
        {
            return NpcSmartNavigation.MoveActorSafely(
                transform,
                _rb,
                displacement,
                ref persistentDir,
                steerPersistentDir,
                bodyRadius: 0.32f,
                lowHeight: 0.44f,
                highHeight: 1.08f,
                clampWorldBounds: true,
                urgent: urgent);
        }

        private void UpdateRainShelterBehavior(float dt, bool yieldingToCar)
        {
            _brainState = CitizenBrainState.SeekingRainShelter;
            Vector3 toShelter = _rainShelterTarget - transform.position;
            toShelter.y = 0f;
            float dist = toShelter.magnitude;

            if (dist <= 1.25f || _atRainShelter)
            {
                _atRainShelter = true;
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, 6.0f * dt);
                UpdateRainShieldPose(dt, false); // Sheltered dry under roof/awning!
                UpdateHeadEyeContact();
                bool turning = UpdateSmoothFace(dt);
                if (humanoid != null) humanoid.SetLocomotion(turning ? 0.45f : 0f, true, 0f);
                return;
            }

            if (yieldingToCar)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, 6.0f * dt);
                UpdateRainShieldPose(dt, true);
                if (humanoid != null) humanoid.SetLocomotion(0f, true, 0f);
                return;
            }

            NpcWay way = NpcPathPlanner.Steer(transform, _rainShelterTarget, out Vector3 smartDir);
            if (way == NpcWay.Blocked) { _rainShelterTarget = transform.position; return; }      // nowhere to run to: wait here under the arm
            Quaternion targetRot = Quaternion.LookRotation(smartDir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-8.5f * dt));
            float runSpd = Mathf.Max(walkSpeed * 1.95f, 2.75f);
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, way == NpcWay.Go ? runSpd : 0f, 5.5f * dt);
            Vector3 moveDir = transform.forward;
            bool moved = MoveSafely(moveDir * (_currentSpeed * dt), ref moveDir, false);
            if (!moved) { _currentSpeed = 0f; NpcPathPlanner.ResetMotion(transform); }
            else NpcPathPlanner.SettleOnGround(transform, dt);
            UpdateRainShieldPose(dt, true);
            if (humanoid != null) humanoid.SetLocomotion(moved ? NpcPathPlanner.ShownSpeed(transform, _currentSpeed, dt) : 0f, true, 0f, moveDir);
        }

        private void UpdateDailyActivity(float dt)
        {
            _brainState = CitizenBrainState.DailyActivity;
            _activityTimer -= dt;
            if (IsRaining() || _activityTimer <= 0f)
            {
                _activityTimer = 0f;
                _activityWorkPose = CitizenWorkPose.None;
                ClearDualHandPose();
                _brainState = CitizenBrainState.Patrol;
                return;
            }

            if (_workWalk > 0f && StepUpToWork(dt)) return;

            Vector3 toTarget = _activityLookTarget - transform.position;
            toTarget.y = 0f;
            bool turning = false;
            if (toTarget.sqrMagnitude > 0.04f)
            {
                BeginSmoothFace(toTarget, 0.25f);
                turning = UpdateSmoothFace(dt);
            }

            _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, 6f * dt);
            if (humanoid != null)
            {
                humanoid.SetLocomotion(turning ? 0.45f : 0f, true, 0f);
                if (_activityWorkPose != CitizenWorkPose.None && _activityWorkPose != CitizenWorkPose.Phone)
                {
                    ApplyWorkPose();
                }
                else if (_activityCheckingPhone)
                {
                    // Realistic smartphone-checking posture: right hand raised in front of chest, head glancing down!
                    Vector3 phonePos = transform.position + transform.forward * 0.34f + transform.right * 0.08f + Vector3.up * 1.18f;
                    ShowJobProp(CitizenWorkPose.Phone).SetPositionAndRotation(phonePos, transform.rotation * Quaternion.Euler(32f, 0f, 0f));
                    humanoid.SetDualHandAction(true, Vector3.zero, phonePos, 0f, 1f, 12f, 0f, 0f);
                    humanoid.Grip?.Hold(false, HandHold.Rod(_jobProp, Vector3.down * 0.02f, Vector3.up, 0.028f, 0.01f, 1));
                    humanoid.SetLookAtPoint(true, phonePos);
                }
                else
                {
                    humanoid.SetLookAtPoint(true, _activityLookTarget);
                }
            }
        }

        // A citizen reuses the same lightweight props across shifts. No colliders or gameplay items.
        private Transform _jobProp, _stowedBroom;
        private Transform[] _jobProps;

        private void HideJobProp()
        {
            if (_jobProp != null) _jobProp.gameObject.SetActive(false);
            _jobProp = null;
            if (_stowedBroom != null) _stowedBroom.gameObject.SetActive(true);
            _stowedBroom = null;
        }

        private Transform ShowJobProp(CitizenWorkPose pose)
        {
            _jobProps ??= new Transform[(int)CitizenWorkPose.Arrange + 1];
            Transform prop = _jobProps[(int)pose];
            if (prop != null && prop == _jobProp) return prop;
            HideJobProp();
            if (prop == null)
            {
                prop = new GameObject("Work_" + pose).transform;
                prop.SetParent(transform, false);
                _jobProps[(int)pose] = prop;
                var wood = new Color(0.56f, 0.32f, 0.15f);
                var dark = new Color(0.12f, 0.16f, 0.21f);
                void Box(string label, Vector3 position, Vector3 dimensions, Color tint)
                {
                    ShopPropFactory.WorkPart(prop, label, position, dimensions, tint);
                }
                switch (pose)
                {
                    case CitizenWorkPose.Sweep:
                        Box("Handle", Vector3.up * 0.69f, new Vector3(0.029f, 1.38f, 0.029f), wood);
                        Box("Brush", Vector3.zero, new Vector3(0.31f, 0.095f, 0.075f), new Color(0.82f, 0.60f, 0.24f));
                        break;
                    case CitizenWorkPose.Carry:
                        Box("Parcel", Vector3.zero, new Vector3(0.36f, 0.22f, 0.26f), new Color(0.74f, 0.54f, 0.34f));
                        Box("Tape", Vector3.zero, new Vector3(0.045f, 0.222f, 0.262f), wood);
                        break;
                    case CitizenWorkPose.Phone:
                        Box("Phone", Vector3.zero, new Vector3(0.075f, 0.15f, 0.014f), dark);
                        Box("Screen", Vector3.back * 0.008f, new Vector3(0.066f, 0.128f, 0.003f), new Color(0.40f, 0.74f, 0.85f));
                        break;
                    case CitizenWorkPose.Hammer:
                        Box("Handle", Vector3.up * 0.065f, new Vector3(0.032f, 0.30f, 0.032f), wood);
                        Box("Head", Vector3.up * 0.21f, new Vector3(0.036f, 0.042f, HammerFace * 2f), dark);
                        break;
                    case CitizenWorkPose.Arrange:
                        Box("Cloth", Vector3.zero, new Vector3(0.17f, 0.012f, 0.14f), new Color(0.86f, 0.88f, 0.82f));
                        break;
                }
            }
            if (pose == CitizenWorkPose.Sweep)
            {
                foreach (Transform part in humanoid.GetComponentsInChildren<Transform>(true))
                    if (part.name == "Acc_StreetBroom" && part.gameObject.activeSelf)
                    {
                        _stowedBroom = part;
                        part.gameObject.SetActive(false);
                        break;
                    }
            }
            _jobProp = prop;
            prop.gameObject.SetActive(true);
            return prop;
        }

        // --- Street work on real surfaces -----------------------------------------------------------------------------

        private const float HammerFace = 0.062f, ChiselLength = 0.21f;
        private static readonly RaycastHit[] WorkHits = new RaycastHit[8];
        private Transform _chisel;
        private Vector3 _workPoint, _workNormal, _workRest, _groundMid;
        private float _groundLeft, _groundRight, _workWalk, _workClock;
        private bool _workOnTop;

        private float BodyScale => humanoid != null ? Mathf.Max(0.3f, humanoid.transform.lossyScale.y) : 1f;

        /// <summary>
        /// Chooses the real spot this job touches. Hammering and tidying need a wall, shelf or counter within a few steps;
        /// without one the citizen carries a parcel or checks the phone instead of working on empty air.
        /// </summary>
        private void PrepareWork(ref CitizenWorkPose pose, ref Vector3 look)
        {
            _workWalk = 0f;
            _workClock = 0f;
            float s = BodyScale;
            if (pose == CitizenWorkPose.Sweep)
            {
                Vector3 f = look - transform.position;
                f.y = 0f;
                f = f.sqrMagnitude > 0.04f ? f.normalized : transform.forward;
                Vector3 r = Vector3.Cross(Vector3.up, f), mid = transform.position + f * (0.58f * s);
                _groundMid = mid;
                _groundMid.y = GroundUnder(mid);
                _groundLeft = GroundUnder(mid - r * (0.24f * s));
                _groundRight = GroundUnder(mid + r * (0.40f * s));
            }
            else if (pose == CitizenWorkPose.Hammer || pose == CitizenWorkPose.Arrange)
            {
                Vector3 dir = look - transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
                if (FindWorkFace(transform.position, dir.normalized, pose, 2.4f))
                {
                    look = _workPoint;
                    _workWalk = 3f;
                }
                else pose = pose == CitizenWorkPose.Hammer ? CitizenWorkPose.Carry : CitizenWorkPose.Phone;
            }
        }

        private float GroundUnder(Vector3 p)
        {
            float best = float.MaxValue, y = transform.position.y;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.45f, Vector3.down, WorkHits, 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (WorkHits[i].distance >= best || WorkHits[i].normal.y < 0.6f || WorkHits[i].transform.IsChildOf(transform)) continue;
                best = WorkHits[i].distance;
                y = WorkHits[i].point.y;
            }
            return y;
        }

        private bool FindWorkFace(Vector3 from, Vector3 dir, CitizenWorkPose pose, float range)
        {
            float s = BodyScale;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            float height = pose == CitizenWorkPose.Hammer ? 1.24f : 1.20f, aside = pose == CitizenWorkPose.Hammer ? 0.03f : 0.16f;
            // A counter or shelf top at hand height is where goods get tidied; otherwise the wall or window gets wiped.
            if (pose == CitizenWorkPose.Arrange && FindShelfTop(from, dir, right, range)) return true;
            if (!WorkRay(from + Vector3.up * (height * s) + right * (aside * s), dir, range, out RaycastHit hit) || Mathf.Abs(hit.normal.y) > 0.35f) return false;
            _workOnTop = false;
            _workPoint = hit.point;
            _workNormal = hit.normal;
            _workRest = hit.point - right * (0.34f * s);
            return true;
        }

        /// <summary>First flat top between hip and chest height straight ahead, before any wall. Runs only when a job starts.</summary>
        private bool FindShelfTop(Vector3 from, Vector3 dir, Vector3 right, float range)
        {
            float s = BodyScale;
            Vector3 eye = from + Vector3.up * (1.38f * s) + right * (0.16f * s);
            if (WorkRay(eye, dir, range, out RaycastHit wall)) range = wall.distance - 0.02f;
            for (float d = 0.25f; d < range; d += 0.08f)
            {
                if (!WorkRay(eye + dir * d, Vector3.down, 0.66f * s, out RaycastHit top) || top.normal.y < 0.8f) continue;
                _workOnTop = true;
                _workPoint = top.point + dir * Mathf.Min(0.09f, Mathf.Max(0f, range - d - 0.04f));
                _workNormal = top.normal;
                _workRest = _workPoint - right * (0.34f * s);
                return true;
            }
            return false;
        }

        private bool WorkRay(Vector3 from, Vector3 dir, float range, out RaycastHit best)
        {
            best = default;
            float d = float.MaxValue;
            int n = Physics.RaycastNonAlloc(from, dir, WorkHits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = WorkHits[i];
                if (h.distance <= 0f || h.distance >= d || h.transform.IsChildOf(transform)) continue;
                d = h.distance;
                best = h;
            }
            // People and vehicles are not workpieces.
            return d < float.MaxValue && best.rigidbody == null && !(best.collider is CharacterController);
        }

        /// <summary>Walks the last steps to the wall, then measures the contact again from where the feet really are.</summary>
        private bool StepUpToWork(float dt)
        {
            _workWalk -= dt;
            _activityTimer += dt;
            float s = BodyScale, stand = (_activityWorkPose == CitizenWorkPose.Hammer ? 0.55f : 0.50f) * s;
            Vector3 to = _activityLookTarget - transform.position;
            to.y = 0f;
            float gap = to.magnitude;
            Vector3 dir = gap > 0.01f ? to / gap : transform.forward;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-9f * dt));
            bool facing = Vector3.Dot(transform.forward, dir) > 0.985f;
            float left = gap - stand;
            if (left > 0.03f && _workWalk > 0f)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, Mathf.Clamp(left * 4f, 0.6f, 1.2f), 6f * dt);
                Vector3 before = transform.position;
                // Narrower probe than on the street: at this distance the wall itself must not push the worker aside.
                bool workMoved = NpcSmartNavigation.MoveActorSafely(transform, _rb, dir * Mathf.Min(left, _currentSpeed * dt), ref dir, false, 0.20f * s);
                Vector3 moved = transform.position - before;
                moved.y = 0f;
                // Something is in the way: stop marching on the spot and see what is within reach from here.
                if (!workMoved || Vector3.Dot(moved, dir) < 0.25f * Mathf.Min(left, _currentSpeed * dt))
                {
                    _workWalk -= dt * 9f;
                    if (!workMoved) NpcPathPlanner.ResetMotion(transform);
                }
                if (humanoid != null)
                {
                    float workSpd = workMoved ? NpcPathPlanner.ShownSpeed(transform, _currentSpeed, dt) : 0f;
                    humanoid.SetLocomotion(workSpd, true, 0f, dir);
                    humanoid.SetLookAtPoint(true, _workPoint);
                }
                return true;
            }
            _currentSpeed = 0f;
            if (humanoid != null) humanoid.SetLocomotion(0f, true, 0f);
            if (!facing && _workWalk > 0f) return true;
            _workWalk = 0f;
            if (FindWorkFace(transform.position, dir, _activityWorkPose, stand + 0.14f * s)) return false;
            // Blocked on the way or the surface is out of reach: do something that needs no wall.
            _activityWorkPose = _activityWorkPose == CitizenWorkPose.Hammer ? CitizenWorkPose.Carry : CitizenWorkPose.Phone;
            _activityCheckingPhone = _activityWorkPose == CitizenWorkPose.Phone;
            return false;
        }

        private void ApplyWorkPose()
        {
            Vector3 fwd = transform.forward;
            Vector3 right = transform.right;
            Vector3 root = transform.position;
            float s = BodyScale;
            _workClock += Time.deltaTime;
            // Hands travel to the tool and the tool to the work instead of appearing there.
            float ready = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_workClock / 0.4f)) *
                          Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_activityTimer / 0.3f));
            HandGripLayer grip = humanoid.Grip;
            switch (_activityWorkPose)
            {
                case CitizenWorkPose.Sweep:
                {
                    // Pivot about the brush. Both grip points stay on the same rigid shaft and the brush follows the ground.
                    float wave = Mathf.Sin(_workClock * 3.4f), sw = wave * 0.29f * s;
                    Vector3 brush = _groundMid + right * (sw + 0.08f * s);
                    brush.y = Mathf.Lerp(_groundLeft, _groundRight, (sw / s + 0.32f) / 0.64f) + 0.048f + Mathf.Max(0f, -Mathf.Cos(_workClock * 3.4f)) * 0.022f;
                    Vector3 slope = (right * (0.64f * s) + Vector3.up * (_groundRight - _groundLeft)).normalized;
                    Vector3 shaft = (Vector3.up - fwd * 0.26f - right * (wave * 0.20f + 0.04f)).normalized;
                    Transform broom = ShowJobProp(CitizenWorkPose.Sweep);
                    broom.SetPositionAndRotation(brush, Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, shaft), shaft));
                    broom.GetChild(1).rotation = Quaternion.LookRotation(Vector3.Cross(slope, Vector3.up), Vector3.Cross(fwd, slope));
                    // Broom length follows the body; the upper fist stays at breastbone height, clear of the chin.
                    float size = Mathf.Clamp(s, 0.7f, 1.08f) * 0.95f;
                    broom.localScale = Vector3.one * (size / Mathf.Max(0.01f, broom.parent != null ? broom.parent.lossyScale.y : 1f));
                    Vector3 high = Vector3.up * 1.24f, low = Vector3.up * 0.90f;
                    humanoid.SetDualHandAction(true, broom.TransformPoint(high), broom.TransformPoint(low), ready, ready, 13f, 16f, 0.035f);
                    grip?.Hold(true, HandHold.Rod(broom, high, Vector3.up, 0.0145f));
                    grip?.Hold(false, HandHold.Rod(broom, low, Vector3.up, 0.0145f, 0.14f));
                    humanoid.SetLookAtPoint(true, brush);
                    break;
                }
                case CitizenWorkPose.Hammer:
                {
                    // Raise, short pause at the top, fast strike that ends exactly on the chisel, small rebound.
                    float phase = Mathf.Repeat(_workClock * 1.15f, 1f), lift;
                    if (phase < 0.56f) lift = Mathf.SmoothStep(0.14f, 1f, phase / 0.56f);
                    else if (phase < 0.63f) lift = 1f;
                    else if (phase < 0.76f) { float k = (phase - 0.63f) / 0.13f; lift = 1f - k * k; }
                    else if (phase < 0.80f) lift = 0f;
                    else lift = 0.14f * Mathf.SmoothStep(0f, 1f, (phase - 0.80f) / 0.20f);
                    float jolt = phase >= 0.76f && phase < 0.86f ? 0.004f * (1f - (phase - 0.76f) / 0.10f) : 0f;

                    Vector3 outward = Vector3.ProjectOnPlane(_workNormal, Vector3.up).normalized;
                    Transform hammer = ShowJobProp(CitizenWorkPose.Hammer);
                    if (_chisel == null)
                    {
                        _chisel = new GameObject("Chisel").transform;
                        _chisel.SetParent(hammer, false);
                        ShopPropFactory.WorkPart(_chisel, "Steel", Vector3.forward * (ChiselLength * 0.5f), new Vector3(0.019f, 0.019f, ChiselLength), new Color(0.42f, 0.45f, 0.49f));
                    }
                    Quaternion aim = Quaternion.LookRotation(-outward, Vector3.up);
                    Vector3 struck = _workPoint + outward * (ChiselLength - jolt);
                    // The hammer swings in an arc about the wrist and forearm; at lift 0 its face sits on the chisel head.
                    Quaternion swing = aim * Quaternion.Euler(-74f * lift, 0f, -14f);
                    Vector3 handAtHit = struck - aim * Quaternion.Euler(0f, 0f, -14f) * new Vector3(0f, 0.21f, HammerFace);
                    Vector3 hand = handAtHit + outward * (0.10f * lift * s) + Vector3.up * (0.17f * lift * s) + right * (0.05f * lift * s);
                    Vector3 waiting = root + fwd * (0.26f * s) + right * (0.24f * s) + Vector3.up * (1.02f * s);
                    hand = Vector3.Lerp(waiting, hand, ready);
                    hammer.SetPositionAndRotation(hand, swing);
                    _chisel.SetPositionAndRotation(struck, aim);
                    Vector3 left = struck - outward * (ChiselLength * 0.52f);
                    humanoid.SetDualHandAction(true, left, hand, ready, ready, 9f - 3f * lift, 6f, 0f);
                    grip?.Hold(true, HandHold.Rod(_chisel, Vector3.forward * (ChiselLength * 0.52f), Vector3.forward, 0.010f));
                    grip?.Hold(false, HandHold.Rod(hammer, Vector3.zero, Vector3.up, 0.016f, 0.04f, 1));
                    humanoid.SetLookAtPoint(true, struck);
                    break;
                }
                case CitizenWorkPose.Carry:
                {
                    Transform box = ShowJobProp(CitizenWorkPose.Carry);
                    float breathe = Mathf.Sin(_workClock * 1.7f) * 0.006f;
                    box.SetPositionAndRotation(root + fwd * (0.33f * s) + Vector3.up * ((1.06f + breathe) * s), transform.rotation * Quaternion.Euler(-5f, 0f, 0f));
                    Vector3 l = new Vector3(-0.18f, -0.045f, 0.01f), r = new Vector3(0.18f, -0.045f, 0.01f);
                    humanoid.SetDualHandAction(true, box.TransformPoint(l), box.TransformPoint(r), ready, ready, -4f, 0f, 0f);
                    grip?.Hold(true, HandHold.Face(box, l, Vector3.left));
                    grip?.Hold(false, HandHold.Face(box, r, Vector3.right));
                    humanoid.SetLookAtPoint(true, _activityLookTarget);
                    break;
                }
                case CitizenWorkPose.Arrange:
                {
                    // Cloth in the right hand on the real surface, left hand resting on it.
                    float k = _workClock * 3.1f;
                    Vector3 along = Vector3.Cross(Vector3.up, -Vector3.ProjectOnPlane(_workOnTop ? -fwd : _workNormal, Vector3.up).normalized).normalized;
                    Vector3 across = _workOnTop ? Vector3.Cross(along, _workNormal) : Vector3.Cross(_workNormal, along);
                    Vector3 wipe = _workPoint + along * (Mathf.Sin(k) * 0.085f * s) + across * (Mathf.Cos(k) * (_workOnTop ? 0.022f : 0.06f) * s);
                    Transform cloth = ShowJobProp(CitizenWorkPose.Arrange);
                    Vector3 up = Vector3.ProjectOnPlane(_workOnTop ? fwd : Vector3.up, _workNormal);
                    Vector3 palm = Vector3.Lerp(root + fwd * (0.3f * s) + right * (0.2f * s) + Vector3.up * (1.1f * s), wipe + _workNormal * 0.013f, ready);
                    cloth.SetPositionAndRotation(palm - _workNormal * 0.006f, Quaternion.LookRotation(up, _workNormal));
                    humanoid.SetDualHandAction(true, _workRest, palm, ready, ready, 9f, 6f, 0f);
                    grip?.Hold(true, HandHold.Face(null, _workRest, _workNormal));
                    grip?.Hold(false, HandHold.Face(null, palm, _workNormal));
                    humanoid.SetLookAtPoint(true, wipe);
                    break;
                }
            }
        }

        private void UpdateHelpingVictim(float dt)
        {
            _brainState = CitizenBrainState.HelpingVictim;
            _helpTimer -= dt;
            if (_helpingVictim == null || _helpTimer <= 0f || !_helpingVictim.gameObject.activeInHierarchy)
            {
                _helpingVictim = null;
                _helpTimer = 0f;
                ClearDualHandPose();
                _brainState = CitizenBrainState.Patrol;
                return;
            }

            Vector3 toVictim = _helpingVictim.transform.position - transform.position;
            toVictim.y = 0f;
            float dist = toVictim.magnitude;
            if (dist > 1.55f)
            {
                NpcWay way = NpcPathPlanner.Steer(transform, _helpingVictim.transform.position, out Vector3 dir);
                if (way == NpcWay.Blocked) { _helpTimer = 0f; return; }
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-9f * dt));
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, way == NpcWay.Go ? 3.4f : 0f, 6.5f * dt);
                Vector3 moveDir = transform.forward;
                bool moved = MoveSafely(moveDir * (_currentSpeed * dt), ref moveDir, false);
                if (!moved) { _currentSpeed = 0f; NpcPathPlanner.ResetMotion(transform); }
                else NpcPathPlanner.SettleOnGround(transform, dt);
                if (humanoid != null) humanoid.SetLocomotion(moved ? NpcPathPlanner.ShownSpeed(transform, _currentSpeed, dt) : 0f, true, 0f, moveDir);
            }
            else
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, 7f * dt);
                if (toVictim.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toVictim.normalized, Vector3.up), 1f - Mathf.Exp(-8f * dt));
                }
                if (humanoid != null)
                {
                    humanoid.SetLocomotion(0f, true, 0f);
                    humanoid.SetLookAtPoint(true, _helpingVictim.transform.position + Vector3.up * 0.55f);
                    Vector3 reach = _helpingVictim.transform.position + Vector3.up * 0.65f;
                    humanoid.SetDualHandAction(true, Vector3.zero, reach, 0f, 0.72f, 18f, 12f, 0.06f);
                }
            }
        }

        private void UpdateHeadEyeContact()
        {
            if (humanoid == null) return;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null)
            {
                humanoid.SetLookAtPoint(false, Vector3.zero);
                return;
            }

            Vector3 pPos = mode.ActiveWorldPosition;
            Vector3 toP = pPos - transform.position;
            toP.y = 0f;
            if (toP.sqrMagnitude <= 8.5f * 8.5f)
            {
                humanoid.SetLookAtPoint(true, pPos + Vector3.up * 1.55f);
            }
            else
            {
                humanoid.SetLookAtPoint(false, Vector3.zero);
            }
        }

        private void EvaluateSmartBrain()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsModalLocked) return;

            Vector3 pPos = mode.ActiveWorldPosition;
            Vector3 toPlayer = pPos - transform.position;
            toPlayer.y = 0f;
            float playerDistSq = toPlayer.sqrMagnitude;
            if (playerDistSq > 48f * 48f) return; // Distance-cull heavy social brain beyond 48 m

            bool isEn = IsEnglish;

            // 1. Spontaneous Rain Reaction Bubble!
            if (IsRaining() && _rainSpeechCooldown <= 0f && playerDistSq <= 18f * 18f && Random.value < 0.16f)
            {
                _rainSpeechCooldown = Random.Range(28f, 45f);
                if (NpcDialogueBrain.TryPickAmbient(transform, NpcAmbientKind.RainReaction, isEn, out string rainLine))
                {
                    NpcSpeechBubbleManager.Say(transform, citizenName, rainLine, 3.0f, NpcBubbleMood.Weather);
                    return;
                }
            }

            // 2. Spontaneous Reputation / Player-Context / Time Greeting to Player passing close by!
            if (_playerGreetCooldown <= 0f && _grudgeTimer <= 0f && playerDistSq <= 6.8f * 6.8f)
            {
                _playerGreetCooldown = Random.Range(22f, 38f);
                // Familiar faces greet more often than strangers.
                float greetChance = 0.45f + 0.12f * Mathf.Max(FriendshipTier, NpcDialogueBrain.GetFamiliarityTier(transform));
                if (Random.value < greetChance)
                {
                    if (NpcDialogueBrain.TryPickGreeting(transform, DialogueRole, isEn, PersonalLinesTr, DefaultChatLinesEn,
                            FriendshipTier, out string greet, out NpcBubbleMood greetMood))
                    {
                        if (humanoid != null && greetMood != NpcBubbleMood.Alert) humanoid.PlayWave();
                        NpcSpeechBubbleManager.Say(transform, citizenName, greet, 3.3f, greetMood);
                        return;
                    }
                    // A neighbour is talking right now — try again shortly instead of talking over them.
                    _playerGreetCooldown = Random.Range(2.5f, 4.5f);
                }
            }

            // 3. Autonomous Neighbor-to-Neighbor Conversation (never stop to chat inside a sports pitch/court or roadway!)
            if (_socialChatCooldown <= 0f && !IsRaining() && !IsNightTime() && playerDistSq <= 30f * 30f && Random.value < 0.22f &&
                !NpcSmartNavigation.IsInsideSportsCourt(transform.position, 0.45f) &&
                !NpcSmartNavigation.IsOnVehicleRoadway(transform.position, out _, out _, 0.4f))
            {
                for (int i = 0; i < ActiveCitizens.Count; i++)
                {
                    TownPedestrian other = ActiveCitizens[i];
                    if (other == null || other == this || other.IsBusyOrPanicking || other._socialChatCooldown > 0f) continue;
                    if (NpcSmartNavigation.IsInsideSportsCourt(other.transform.position, 0.45f)) continue;
                    Vector3 d = other.transform.position - transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude >= 1.1f * 1.1f && d.sqrMagnitude <= 3.3f * 3.3f)
                    {
                        StartNeighborConversation(other);
                        return;
                    }
                }
            }

            // 4. Curious World Micro-Behaviors (Petting street cats / Watching nearby sports!)
            if (_curiosityCooldown <= 0f && !IsRaining() && !IsNightTime() && playerDistSq <= 26f * 26f && Random.value < 0.20f)
            {
                // Check nearby sports arenas
                for (int i = 0; i < SportArenaCenters.Length; i++)
                {
                    Vector3 d = SportArenaCenters[i] - transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude <= 17f * 17f)
                    {
                        _curiosityCooldown = Random.Range(28f, 45f);
                        _watchTargetPos = SportArenaCenters[i];
                        _watchTimer = Random.Range(4.0f, 6.2f);
                        _watchingCat = false;
                        _brainState = CitizenBrainState.WatchingInterest;
                        if (humanoid != null) humanoid.PlayWave();
                        if (NpcDialogueBrain.TryPickAmbient(transform, NpcAmbientKind.WatchSport, isEn, out string watchMsg))
                        {
                            NpcSpeechBubbleManager.Say(transform, citizenName, watchMsg, 3.2f, NpcBubbleMood.Weather);
                        }
                        return;
                    }
                }

                // Check nearby street cats
                StreetCatController cat = FindNearestStreetCat(4.8f);
                if (cat != null)
                {
                    _curiosityCooldown = Random.Range(30f, 48f);
                    _watchTargetPos = cat.transform.position;
                    _watchTimer = Random.Range(3.6f, 5.2f);
                    _watchingCat = true;
                    _brainState = CitizenBrainState.WatchingInterest;
                    if (NpcDialogueBrain.TryPickAmbient(transform, NpcAmbientKind.PetCat, isEn, out string catMsg))
                    {
                        NpcSpeechBubbleManager.Say(transform, citizenName, catMsg, 3.2f, NpcBubbleMood.Weather);
                    }
                    return;
                }
            }

            // 5. Realistic Daily Urban Micro-Activity (Window-shopping / bakery stop / checking smartphone!)
            if (_activityCooldown <= 0f && !IsRaining() && waypoints != null && waypoints.Length >= 2 && playerDistSq <= 26f * 26f && Random.value < 0.16f)
            {
                _activityCooldown = Random.Range(28f, 50f);
                if (NpcSmartNavigation.TryFindNearbyInterestSpot(transform.position, 6.5f, out Vector3 facePt, out string trLine, out string enLine))
                {
                    _activityCheckingPhone = false;
                    _activityLookTarget = facePt;
                    _activityTimer = Random.Range(3.4f, 5.2f);
                    _brainState = CitizenBrainState.DailyActivity;
                    string spotLine = isEn ? enLine : trLine;
                    if (!NpcDialogueBrain.WasRecentlySaidBy(transform, spotLine))
                    {
                        NpcSpeechBubbleManager.Say(transform, citizenName, spotLine, 3.0f, NpcBubbleMood.Friendly);
                    }
                }
                else
                {
                    _activityCheckingPhone = true;
                    _activityLookTarget = transform.position + transform.forward * 2f;
                    _activityTimer = Random.Range(3.0f, 4.6f);
                    _brainState = CitizenBrainState.DailyActivity;
                    if (Random.value < 0.55f &&
                        NpcDialogueBrain.TryPickAmbient(transform, NpcAmbientKind.PhoneCheck, isEn, out string pLine))
                    {
                        NpcSpeechBubbleManager.Say(transform, citizenName, pLine, 2.8f, NpcBubbleMood.Friendly);
                    }
                }
            }
        }

        private void StartNeighborConversation(TownPedestrian other)
        {
            float duration = Random.Range(5.4f, 7.2f);
            _chatPartner = other;
            other._chatPartner = this;
            _brainState = CitizenBrainState.ChattingWithNeighbor;
            other._brainState = CitizenBrainState.ChattingWithNeighbor;
            _chatTimer = duration;
            other._chatTimer = duration;
            _socialChatCooldown = Random.Range(32f, 52f);
            other._socialChatCooldown = Random.Range(32f, 52f);
            _currentSpeed = 0f;
            other._currentSpeed = 0f;

            bool isEn = IsEnglish;
            if (!NpcDialogueBrain.TryPickConversation(transform, isEn, NeighborConversations, out string lineA, out string lineB))
            {
                var conv = NeighborConversations[Random.Range(0, NeighborConversations.Length)];
                lineA = isEn ? conv.aEn : conv.aTr;
                lineB = isEn ? conv.bEn : conv.bTr;
            }

            if (humanoid != null) humanoid.SetTalking(true, 3.0f);
            NpcSpeechBubbleManager.Say(transform, citizenName, lineA, 3.0f, NpcBubbleMood.Friendly);

            other._pendingChatReply = lineB;
            other._chatReplyDelay = 2.1f;
        }

        private void UpdateNeighborChat(float dt)
        {
            _chatTimer -= dt;
            if (_chatPartner == null || _chatTimer <= 0f || IsRaining())
            {
                EndNeighborChat();
                return;
            }

            Vector3 toPartner = _chatPartner.transform.position - transform.position;
            toPartner.y = 0f;
            bool turning = false;
            if (toPartner.sqrMagnitude > 0.01f)
            {
                BeginSmoothFace(toPartner, 0.25f);
                turning = UpdateSmoothFace(dt);
            }

            if (humanoid != null)
            {
                humanoid.SetLocomotion(turning ? 0.5f : 0f, true, 0f);
                humanoid.SetLookAtPoint(true, _chatPartner.transform.position + Vector3.up * 1.55f);
            }

            if (!string.IsNullOrEmpty(_pendingChatReply))
            {
                _chatReplyDelay -= dt;
                if (_chatReplyDelay <= 0f)
                {
                    if (humanoid != null) humanoid.SetTalking(true, 3.2f);
                    NpcSpeechBubbleManager.Say(transform, citizenName, _pendingChatReply, 3.2f, NpcBubbleMood.Friendly);
                    _pendingChatReply = null;
                }
            }
        }

        private void UpdateWatchingInterest(float dt)
        {
            _watchTimer -= dt;
            Vector3 toTarget = _watchTargetPos - transform.position;
            toTarget.y = 0f;
            bool turning = false;
            if (toTarget.sqrMagnitude > 0.01f)
            {
                BeginSmoothFace(toTarget, 0.25f);
                turning = UpdateSmoothFace(dt);
            }

            if (humanoid != null)
            {
                humanoid.SetLocomotion(turning ? 0.5f : 0f, true, 0f);
                humanoid.SetLookAtPoint(true, _watchTargetPos + Vector3.up * (_watchingCat ? 0.35f : 1.5f));
                if (_watchingCat)
                {
                    Vector3 reach = transform.position + transform.forward * 0.45f + Vector3.up * 0.55f;
                    humanoid.SetDualHandAction(true, Vector3.zero, reach, 0f, 0.85f, 24f, 26f, 0.14f);
                }
            }

            if (_watchTimer <= 0f)
            {
                ClearDualHandPose();
                _brainState = CitizenBrainState.Patrol;
            }
        }

        private void UpdateFollowingPlayer(float dt)
        {
            _brainState = CitizenBrainState.FollowingPlayer;
            _followPlayerTimer -= dt;
            if (_followCommentCooldown > 0f) _followCommentCooldown -= dt;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null || mode.IsDriving || _followPlayerTimer <= 0f || _grudgeTimer > 0f)
            {
                StopFollowingPlayer(sayGoodbye: _grudgeTimer <= 0f);
                return;
            }

            bool isRaining = IsRaining();
            UpdateRainShieldPose(dt, isRaining);

            Vector3 pPos = mode.ActiveWorldPosition;
            Transform pTf = mode.FootController != null ? mode.FootController.transform : null;
            Vector3 offset = pTf != null
                ? (-pTf.forward * 1.45f + pTf.right * 1.35f)
                : new Vector3(1.5f, 0f, -1.2f);
            Vector3 desiredPos = pPos + offset;
            desiredPos.y = transform.position.y;

            Vector3 toGoal = desiredPos - transform.position;
            toGoal.y = 0f;
            float dist = toGoal.magnitude;

            if (dist > 36f)
            {
                // Too far away — gracefully end companion walk
                StopFollowingPlayer(sayGoodbye: false);
                return;
            }

            float targetSpd = 0f;
            Vector3 moveDir = transform.forward;
            if (dist > 1.35f)
            {
                NpcWay way = NpcPathPlanner.Steer(transform, desiredPos, out Vector3 smartDir);
                Quaternion targetRot = Quaternion.LookRotation(smartDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-8.5f * dt));

                targetSpd = dist > 5.0f ? 3.9f : Mathf.Lerp(1.45f, 3.1f, Mathf.InverseLerp(1.35f, 5.0f, dist));
                if (way != NpcWay.Go) targetSpd = 0f;
                moveDir = transform.forward;
                bool moved = targetSpd > 0.01f && MoveSafely(moveDir * (targetSpd * dt), ref moveDir, false);
                if (moved)
                {
                    NpcPathPlanner.SettleOnGround(transform, dt);
                    targetSpd = NpcPathPlanner.ShownSpeed(transform, targetSpd, dt);
                }
                else
                {
                    NpcPathPlanner.ResetMotion(transform);
                    targetSpd = 0f;
                }
            }
            else
            {
                // Face player politely when Deniz pauses
                Vector3 toP = pPos - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.04f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(toP.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, 1f - Mathf.Exp(-6.0f * dt));
                }
            }

            _currentSpeed = Mathf.Lerp(_currentSpeed, targetSpd, 1f - Mathf.Exp(-10f * dt));
            if (humanoid != null)
            {
                humanoid.SetLocomotion(_currentSpeed, grounded: true, verticalVelocity: 0f, moveDir);
                humanoid.SetLookAtPoint(true, pPos + Vector3.up * 1.55f);
            }

            // Smart street-change commentary while walking together!
            if (_followCommentCooldown <= 0f && _cachedStreetTracker != null)
            {
                string curStreet = _cachedStreetTracker.CurrentStreetName;
                if (!string.IsNullOrEmpty(curStreet) &&
                    !string.Equals(curStreet, _lastFollowStreet, System.StringComparison.Ordinal))
                {
                    _lastFollowStreet = curStreet;
                    _followCommentCooldown = 9.0f;
                    string comment = IsEnglish
                        ? $"Nice! We just reached {curStreet}!"
                        : $"Harika! {curStreet} tarafına geldik, burası çok canlı!";
                    NpcSpeechBubbleManager.Say(transform, citizenName, comment, 3.4f, NpcBubbleMood.Friendly);
                }
            }
        }

        private void UpdateBraveConfrontation(float dt)
        {
            _confrontTimer -= dt;
            if (_confrontPunchCooldown > 0f) _confrontPunchCooldown -= dt;

            PlayerModeController mode = PlayerModeController.Instance;
            bool playerKo = PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.IsKnockedOut;
            if (mode == null || _confrontTimer <= 0f || playerKo || mode.IsModalLocked)
            {
                _confrontTimer = 0f;
                _pendingPunchTimer = 0f;
                _brainState = CitizenBrainState.Patrol;
                return;
            }

            Vector3 toPlayer = mode.ActiveWorldPosition - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            if (dist > 19f || mode.IsDriving)
            {
                _confrontTimer = 0f;
                _pendingPunchTimer = 0f;
                _brainState = CitizenBrainState.Patrol;
                return;
            }

            bool turning = false;
            if (toPlayer.sqrMagnitude > 0.01f)
            {
                BeginSmoothFace(toPlayer, 0.25f);
                turning = UpdateSmoothFace(dt);
            }

            // Resolve telegraphed punch impact after realistic 0.16s swing wind-up (allows fair dodging!)
            if (_pendingPunchTimer > 0f)
            {
                _pendingPunchTimer -= dt;
                if (_pendingPunchTimer <= 0f && dist <= 2.30f && mode.CurrentMode == ControlMode.OnFoot)
                {
                    float dmg = _pendingPunchHeavy ? Random.Range(19f, 23f) : Random.Range(12f, 16f);
                    PlayerNeedsController.Instance?.TakeDamage(dmg, transform.position, citizenName, _pendingPunchHeavy);
                }
            }

            float spd = 0f;
            if (dist > 1.72f)
            {
                Vector3 chaseDir = transform.forward;
                bool chaseMoved = MoveSafely(chaseDir * (3.75f * dt), ref chaseDir, false, urgent: true);
                if (chaseMoved)
                    spd = NpcPathPlanner.ShownSpeed(transform, 3.75f, dt);
                else
                    NpcPathPlanner.ResetMotion(transform);
            }
            else if (_confrontPunchCooldown <= 0f && _pendingPunchTimer <= 0f)
            {
                int combo = _confrontComboStep % 3;
                _confrontComboStep++;
                bool heavy = combo == 2;
                _confrontPunchCooldown = heavy ? Random.Range(1.35f, 1.70f) : Random.Range(0.95f, 1.30f);
                _pendingPunchTimer = heavy ? 0.19f : 0.15f;
                _pendingPunchHeavy = heavy;
                if (humanoid != null) humanoid.PlayCombatMove(combo);
                if (Random.value < 0.55f)
                {
                    string[] trWarns = { "Al bakalım!", "Geri çekil dedim sana!", "Bir daha vurmaya kalkışma!" };
                    string[] enWarns = { "Take that!", "Back off right now!", "You asked for this!" };
                    string warn = IsEnglish ? enWarns[Random.Range(0, enWarns.Length)] : trWarns[Random.Range(0, trWarns.Length)];
                    NpcSpeechBubbleManager.Say(transform, citizenName, warn, 2.3f, NpcBubbleMood.Alert);
                }
            }

            if (humanoid != null)
            {
                humanoid.SetLocomotion(spd > 0f ? spd : (turning ? 0.5f : 0f), true, 0f);
                humanoid.SetLookAtPoint(true, mode.ActiveWorldPosition + Vector3.up * 1.55f);
            }
        }

        private StreetCatController FindNearestStreetCat(float maxRange)
        {
            StreetCatController[] cats = FindObjectsByType<StreetCatController>(FindObjectsInactive.Exclude);
            float maxSq = maxRange * maxRange;
            for (int i = 0; i < cats.Length; i++)
            {
                if (cats[i] == null) continue;
                Vector3 d = cats[i].transform.position - transform.position;
                d.y = 0f;
                if (d.sqrMagnitude <= maxSq) return cats[i];
            }
            return null;
        }

        private static bool IsRaining()
        {
            return NeighborhoodWeatherSystem.Instance != null &&
                   NeighborhoodWeatherSystem.Instance.CurrentWeather == NeighborhoodWeatherState.SummerShower;
        }

        private static bool IsNightTime()
        {
            if (DayNightCycle.Instance == null) return false;
            float h = DayNightCycle.Instance.CurrentHour;
            return h >= 20.5f || h < 5.5f;
        }

        private void AdvanceScheduleWaypoint(bool isRaining, bool isNight)
        {
            // Sit on a nearby unoccupied bench only during pleasant daytime weather
            if (!isRaining && !isNight && candidateSeats != null && candidateSeats.Length > 0 && Random.value < 0.35f)
            {
                for (int i = 0; i < candidateSeats.Length; i++)
                {
                    SeatInteractable seat = candidateSeats[i];
                    if (seat == null || seat.IsOccupied || seat.SitPoint == null) continue;

                    float distSq = (seat.SitPoint.position - transform.position).sqrMagnitude;
                    if (distSq <= 42f)
                    {
                        _preSitPosition = transform.position;
                        _preSitRotation = transform.rotation;
                        _occupiedSeat = seat;
                        _occupiedSeat.SetOccupied(true);
                        _sitTimer = Random.Range(10f, 16f);
                        _faceTurnTimer = 0f;

                        if (humanoid == null)
                        {
                            _currentSpeed = 0f;
                            _seatPhase = SeatPhase.Seated;
                            transform.SetPositionAndRotation(seat.SitPoint.position, seat.SitPoint.rotation);
                        }
                        else
                        {
                            _seatApproachPoint = seat.SitPoint.position + FlatForward(seat.SitPoint) * 0.55f;
                            _seatApproachPoint.y = transform.position.y;
                            _seatFloorY = ComputeSeatFloor(seat.SitPoint, transform.position.y);
                            _seatPhase = SeatPhase.Approaching;
                            _seatPhaseTimer = 0f;
                        }
                        return;
                    }
                }
            }

            _idleTimer = isRaining ? 0.1f : (isNight ? 0.5f : (Random.value < 0.65f ? Random.Range(2.5f, 5.2f) : Random.Range(0.7f, 1.5f)));

            if (waypoints.Length == 2)
            {
                _waypointIndex = 1 - _waypointIndex;
            }
            else
            {
                int next = _waypointIndex + _waypointStep;
                if (next >= waypoints.Length)
                {
                    _waypointStep = -1;
                    next = waypoints.Length - 2;
                }
                else if (next < 0)
                {
                    _waypointStep = 1;
                    next = 1;
                }
                _waypointIndex = Mathf.Clamp(next, 0, waypoints.Length - 1);
            }
        }

        private bool EvaluateApproachingCar()
        {
            ApproachingVehicleInfo threat = NpcSmartNavigation.DetectApproachingVehicle(transform.position, transform.forward);
            if (!threat.Detected) return false;

            Vector3 toPed = transform.position - threat.VehiclePos;
            toPed.y = 0f;
            float absLateral = Mathf.Abs(threat.LateralOffset);

            // Smoothly turn and watch the approaching player car, bicycle, or AI traffic vehicle!
            BeginSmoothFace(-toPed, 0.35f);
            if (humanoid != null)
            {
                humanoid.SetLookAtPoint(true, threat.VehiclePos + Vector3.up * 1.25f);
            }

            if (threat.SpeedKmh > 2.2f)
            {
                if (threat.Urgent && humanoid != null && _startledCooldown <= 0f)
                {
                    humanoid.PlayStartled(0.85f);
                    _startledCooldown = 3.0f;
                }

                // Smoothly side-step perpendicular out of the oncoming vehicle's lane
                // (stationary stall vendors stay behind their counters unless physically on a roadway).
                bool isStationaryVendor = !string.IsNullOrEmpty(vendorShopId) && (waypoints == null || waypoints.Length < 2);
                bool onRoadway = isStationaryVendor && NpcSmartNavigation.IsOnVehicleRoadway(transform.position, out _, out _);
                if ((!isStationaryVendor || onRoadway) && absLateral < 2.40f && _carSidestepCooldown <= 0f)
                {
                    float sideSign = absLateral > 0.12f
                        ? (threat.LateralOffset >= 0f ? 1f : -1f)
                        : (Vector3.Dot(transform.right, threat.VehicleRight) >= 0f ? 1f : -1f);
                    _sidestepDir = threat.VehicleRight * sideSign;
                    _sidestepDuration = threat.Urgent ? 0.65f : 0.80f;
                    _sidestepPeakSpeed = threat.Urgent ? 3.25f : 1.90f;
                    _sidestepTimer = _sidestepDuration;
                    _carSidestepCooldown = 1.4f;
                }
            }

            return true;
        }
    }
}
