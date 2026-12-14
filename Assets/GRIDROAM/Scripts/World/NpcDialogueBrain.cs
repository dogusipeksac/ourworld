using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>Who is speaking — drives which role-flavoured line pools are eligible.</summary>
    public enum NpcSpeakerRole : byte
    {
        Generic = 0,
        Elder = 1,
        Child = 2,
        Student = 3,
        Parent = 4,
        Worker = 5,
        Courier = 6,
        Vendor = 7,
        Authority = 8,
        Sweeper = 9,
        Jogger = 10,
        Spectator = 11,
        TeaGuest = 12
    }

    /// <summary>Coarse neighbourhood zone the speaker is standing in.</summary>
    public enum NpcPlace : byte
    {
        Street = 0,
        Market = 1,
        Bakery = 2,
        TeaHouse = 3,
        Mall = 4,
        Plaza = 5,
        Lake = 6,
        Sports = 7,
        Farm = 8,
        Garage = 9,
        Park = 10
    }

    /// <summary>Undirected, situational one-liners (not addressed to the player).</summary>
    public enum NpcAmbientKind : byte
    {
        RainReaction = 0,
        PhoneCheck = 1,
        BumpedByPlayer = 2,
        HitByProp = 3,
        PetCat = 4,
        WatchSport = 5,
        MissionBeckon = 6,
        WalkStart = 7,
        WalkEnd = 8
    }

    /// <summary>
    /// Central, allocation-free NPC dialogue brain shared by every ambient speaker
    /// (TownPedestrian, living neighbours, diverse citizens, story NPCs, interaction panel).
    ///
    /// - Per-speaker memory: last spoken line hashes + topics, so one NPC never loops the same line.
    /// - Global memory ring: nearby NPCs never echo the same line / topic, and two adjacent NPCs
    ///   don't start talking in the same instant (anti-chorus).
    /// - Context-aware weighted topic selection: hour of day, Friday, weather, player state
    ///   (money, driving / cycling / sprinting, wanted level, injuries, rain-soaked, street heat),
    ///   speaker role / age and the zone they stand in.
    /// - Acquaintance: NPCs remember how often they met Deniz, chats, rudeness, kindness and
    ///   what Deniz was doing last time (on foot vs driving) — and react to it.
    ///
    /// All pools are static string literals; selection uses pre-allocated scratch buffers,
    /// so steady-state calls produce zero GC. Speaker memory objects are allocated once per NPC.
    /// </summary>
    public static class NpcDialogueBrain
    {
        // ─────────────────────────────── tuning ───────────────────────────────
        private const int RecentPerSpeaker = 10;
        private const int GlobalRingSize = 64;
        private const int MaxSpeakers = 384;
        private const float SpeakerRepeatSuppressWindow = 20f;
        private const float GlobalEchoWindow = 90f;
        private const float GlobalEchoRadiusSq = 32f * 32f;
        private const float ChorusSuppressWindow = 6f;
        private const float ChorusSuppressRadiusSq = 18f * 18f;
        private const float SimultaneousWindow = 2.4f;
        private const float SimultaneousRadiusSq = 7f * 7f;
        private const float EncounterGap = 60f;

        private enum Topic : byte
        {
            None = 0,
            GreetMorning, GreetNoon, GreetAfternoon, GreetEvening, GreetNight, GreetLateNight,
            Friday,
            WeatherRain, WeatherOvercast, WeatherSunny,
            PlayerSoaked, PlayerHurt, PlayerHeat, PlayerWanted, PlayerWantedHigh, AuthorityWanted,
            PlayerDriving, PlayerCycling, PlayerMotorcycle, PlayerSprinting, PlayerRich, PlayerBroke,
            FirstMeet, Recognized, Regular, CloseFriend, SeenAgainSoon, LongTimeNoSee,
            RecallHostility, RecallForgiven, RecallKindness, RecallWasDriving, RecallNowDriving,
            Legend, KnownLocal, LateNightConcern, SmallTalk, Grudge,
            RoleElder, RoleElderNight, RoleChild, RoleChildNight, RoleStudent, RoleParent, RoleWorker,
            RoleCourier, RoleVendor, RoleAuthority, RoleSweeper, RoleJogger, RoleSpectator, RoleTeaGuest,
            PlaceMarket, PlaceBakery, PlaceTeaHouse, PlaceMall, PlacePlaza, PlaceLake, PlaceSports,
            PlaceFarm, PlaceGarage, PlacePark,
            ChatGossip, ChatAdvice, ChatFriend,
            Farewell, FarewellFriend, FarewellNight, FarewellRain,
            AmbRain, AmbPhone, AmbBumped, AmbHitByProp, AmbPetCat, AmbWatchSport, AmbMissionBeckon,
            AmbWalkStart, AmbWalkEnd,
            // Special non-pool topics
            Personal, LegacyRemark,
            Count
        }

        private sealed class SpeakerMemory
        {
            public int Id;
            public readonly int[] RecentHashes = new int[RecentPerSpeaker];
            public readonly float[] RecentTimes = new float[RecentPerSpeaker];
            public int RecentCursor;
            public Topic LastTopic;
            public Topic PrevTopic;
            public float LastUsedTime;
            public int Encounters;
            public float LastEncounterTime;
            public int Chats;
            public int Hostility;
            public float LastHostilityTime;
            public int Kindness;
            public bool LastSeenDriving;

            public void Reset(int id)
            {
                Id = id;
                for (int i = 0; i < RecentPerSpeaker; i++)
                {
                    RecentHashes[i] = 0;
                    RecentTimes[i] = -9999f;
                }
                RecentCursor = 0;
                LastTopic = Topic.None;
                PrevTopic = Topic.None;
                LastUsedTime = Time.time;
                Encounters = 0;
                LastEncounterTime = -9999f;
                Chats = 0;
                Hostility = 0;
                LastHostilityTime = -9999f;
                Kindness = 0;
                LastSeenDriving = false;
            }
        }

        private struct GlobalEntry
        {
            public int Hash;
            public int SpeakerId;
            public float Time;
            public Vector3 Pos;
            public Topic Topic;
        }

        private struct Ctx
        {
            public int Frame;
            public float Hour;
            public NeighborhoodWeatherState Weather;
            public bool Driving;
            public bool Cycling;
            public bool Motorcycle;
            public bool Sprinting;
            public bool Soaked;
            public bool Hurt;
            public int Wanted;
            public int Money;
            public float Heat;
            public int Rank;
        }

        private static readonly Dictionary<int, SpeakerMemory> Speakers = new Dictionary<int, SpeakerMemory>(MaxSpeakers);
        private static readonly GlobalEntry[] Global = new GlobalEntry[GlobalRingSize];
        private static int _globalCursor;

        private const float VoicedPreference = 0.8f;
        private static readonly int[] CandBuf = new int[64];
        private static readonly bool[] CandVoiced = new bool[64];
        private static readonly Topic[] TopicBuf = new Topic[40];
        private static readonly float[] WeightBuf = new float[40];
        private static int _topicCount;

        private static Ctx _ctx;
        private static bool _isFriday;
        private static float _nextWeekdayCheck = -1f;

        private static int _pendingHash;
        private static int _pendingSpeaker;
        private static Topic _pendingTopic;

        private static string[] _personalTr;
        private static string[] _personalEn;
        private static string _legacyRemark;
        private static NpcBubbleMood _legacyMood;

        private static readonly (string tr, string en)[][] Pools = new (string, string)[(int)Topic.Count][];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Speakers.Clear();
            for (int i = 0; i < GlobalRingSize; i++) Global[i] = new GlobalEntry { Time = -9999f };
            _globalCursor = 0;
            _ctx.Frame = -1;
            _nextWeekdayCheck = -1f;
            _pendingHash = 0;
            _pendingSpeaker = 0;
            _pendingTopic = Topic.None;
        }

        // ═══════════════════════════════ PUBLIC API ═══════════════════════════════

        /// <summary>Maps a free-form TR/EN role label (e.g. "Simitçi Ahmet", "Emekli Öğretmen") to a speaker role.</summary>
        public static NpcSpeakerRole RoleFromLabel(string label, bool isVendor = false)
        {
            if (isVendor) return NpcSpeakerRole.Vendor;
            if (string.IsNullOrEmpty(label)) return NpcSpeakerRole.Generic;
            if (Has(label, "Zabıta") || Has(label, "Polis") || Has(label, "Bekçi") || Has(label, "Officer")) return NpcSpeakerRole.Authority;
            if (Has(label, "Kurye") || Has(label, "Courier")) return NpcSpeakerRole.Courier;
            if (Has(label, "Temizlik") || Has(label, "Çöp") || Has(label, "Sweeper")) return NpcSpeakerRole.Sweeper;
            if (Has(label, "Esnaf") || Has(label, "Bakkal") || Has(label, "Satıcı") || Has(label, "Simit") ||
                Has(label, "Fırın") || Has(label, "Manav") || Has(label, "Kasap") || Has(label, "Pazarcı") ||
                Has(label, "Berber") || Has(label, "Vendor") || Has(label, "Market")) return NpcSpeakerRole.Vendor;
            if (Has(label, "Dede") || Has(label, "Nine") || Has(label, "Emekli") || Has(label, "Amca") ||
                Has(label, "Teyze") || Has(label, "Elder") || Has(label, "Hacı")) return NpcSpeakerRole.Elder;
            if (Has(label, "Öğrenci") || Has(label, "Genç") || Has(label, "Student")) return NpcSpeakerRole.Student;
            if (Has(label, "Çocuk") || Has(label, "Child") || Has(label, "Kid")) return NpcSpeakerRole.Child;
            if (Has(label, "Anne") || Has(label, "Baba") || Has(label, "Mother") || Has(label, "Father")) return NpcSpeakerRole.Parent;
            if (Has(label, "Usta") || Has(label, "İşçi") || Has(label, "Tamir") || Has(label, "Worker") || Has(label, "Mechanic")) return NpcSpeakerRole.Worker;
            if (Has(label, "Koşucu") || Has(label, "Sporcu") || Has(label, "Jogger")) return NpcSpeakerRole.Jogger;
            return NpcSpeakerRole.Generic;
        }

        /// <summary>Resolves the neighbourhood zone for a world position (cheap fixed table, no physics).</summary>
        public static NpcPlace ResolvePlace(Vector3 p)
        {
            for (int i = 0; i < PlaceZones.Length; i++)
            {
                var z = PlaceZones[i];
                float dx = p.x - z.x;
                float dz = p.z - z.z;
                if (dx * dx + dz * dz <= z.r * z.r) return z.place;
            }
            return NpcPlace.Street;
        }

        /// <summary>Familiarity tier 0..3 this NPC has with Deniz (session memory).</summary>
        public static int GetFamiliarityTier(Transform speaker)
        {
            if (speaker == null) return 0;
            return Speakers.TryGetValue(speaker.GetInstanceID(), out SpeakerMemory m) ? FamiliarityOf(m) : 0;
        }

        public static void NoteHostility(Transform speaker)
        {
            if (speaker == null) return;
            SpeakerMemory m = GetOrCreate(speaker.GetInstanceID());
            m.Hostility++;
            m.LastHostilityTime = Time.time;
        }

        public static void NoteKindness(Transform speaker)
        {
            if (speaker == null) return;
            GetOrCreate(speaker.GetInstanceID()).Kindness++;
        }

        /// <summary>Counts a real conversation (interaction panel opened / chat choice).</summary>
        public static void NoteChat(Transform speaker)
        {
            if (speaker == null) return;
            SpeakerMemory m = GetOrCreate(speaker.GetInstanceID());
            m.Chats++;
            MarkEncounter(m);
        }

        /// <summary>Stores a line in memory when it was shown without a speech bubble (e.g. panel body text).</summary>
        public static void Remember(Transform speaker, string text)
        {
            if (speaker == null || string.IsNullOrEmpty(text)) return;
            PushMemory(speaker.GetInstanceID(), speaker.position, Hash(text), Topic.None);
        }

        public static bool WasRecentlySaidBy(Transform speaker, string text)
        {
            if (speaker == null || string.IsNullOrEmpty(text)) return false;
            if (!Speakers.TryGetValue(speaker.GetInstanceID(), out SpeakerMemory m)) return false;
            return SpeakerHas(m, Hash(text));
        }

        /// <summary>
        /// Passing-by greeting addressed to Deniz. Returns false when the line would collide with
        /// a neighbour speaking right now (caller should simply retry a bit later).
        /// </summary>
        public static bool TryPickGreeting(
            Transform speaker, NpcSpeakerRole role, bool isEn,
            string[] personalTr, string[] personalEn, int externalTier,
            out string line, out NpcBubbleMood mood)
        {
            line = string.Empty;
            mood = NpcBubbleMood.Friendly;
            if (speaker == null) return false;
            int id = speaker.GetInstanceID();
            Vector3 pos = speaker.position;
            if (IsSimultaneousBlocked(id, pos)) return false;
            return PickDirected(speaker, id, pos, role, isEn, personalTr, personalEn, externalTier, false, out line, out mood);
        }

        /// <summary>Opening line for the interaction panel. Never fails.</summary>
        public static string PickOpening(
            Transform speaker, NpcSpeakerRole role, bool isEn,
            string[] personalTr, string[] personalEn, int externalTier, bool hasGrudge)
        {
            if (speaker == null) return isEn ? "Hello neighbor!" : "Merhaba komşu!";
            int id = speaker.GetInstanceID();
            Vector3 pos = speaker.position;
            SpeakerMemory m = GetOrCreate(id);
            string line;
            if (hasGrudge)
            {
                MarkEncounter(m);
                if (!TryPickFromTopic(Topic.Grudge, isEn, m, pos, out line))
                    line = isEn ? "I haven't forgotten what you did..." : "Yaptığını unutmadım...";
            }
            else if (!PickDirected(speaker, id, pos, role, isEn, personalTr, personalEn, externalTier, true, out line, out _))
            {
                line = isEn ? "Hey Deniz, how's it going?" : "Selam Deniz, nasıl gidiyor?";
            }
            m.Chats++;
            PushMemory(id, pos, Hash(line), m.LastTopic);
            return line;
        }

        /// <summary>Panel "chat" reply: personal lines, gossip, advice, role & place colour. Never fails.</summary>
        public static string PickChatLine(
            Transform speaker, NpcSpeakerRole role, bool isEn, string[] personalTr, string[] personalEn)
        {
            if (speaker == null) return isEn ? "Nice chatting with you!" : "Seninle sohbet etmek güzel!";
            int id = speaker.GetInstanceID();
            Vector3 pos = speaker.position;
            SpeakerMemory m = GetOrCreate(id);
            RefreshCtx();
            _personalTr = personalTr;
            _personalEn = personalEn;
            _legacyRemark = null;

            _topicCount = 0;
            bool hasPersonal = PersonalPool(isEn) != null;
            AddTopic(Topic.Personal, hasPersonal ? 2.6f : 0f, m, pos);
            AddTopic(Topic.SmallTalk, 1.8f, m, pos);
            AddTopic(Topic.ChatGossip, role == NpcSpeakerRole.Child ? 0f : 1.7f, m, pos);
            AddTopic(Topic.ChatAdvice, 1.3f, m, pos);
            AddTopic(RoleTopic(role), 2.0f, m, pos);
            AddTopic(PlaceTopic(ResolvePlace(pos)), 1.4f, m, pos);
            if (FamiliarityOf(m) >= 2) AddTopic(Topic.ChatFriend, 1.6f, m, pos);
            if (_ctx.Weather == NeighborhoodWeatherState.SummerShower) AddTopic(Topic.WeatherRain, 0.8f, m, pos);

            m.Chats++;
            string line;
            if (!PickWeightedLine(isEn, m, pos, out line, out Topic used))
            {
                line = isEn ? "Çınarlı is a good place to live, isn't it?" : "Çınarlı yaşamak için güzel yer, değil mi?";
                used = Topic.None;
            }
            CommitTopic(m, used, id, line);
            return line;
        }

        /// <summary>Goodbye line respecting familiarity, night and rain. Never fails.</summary>
        public static string PickFarewell(Transform speaker, bool isEn, int externalTier)
        {
            if (speaker == null) return isEn ? "See you around!" : "Görüşürüz!";
            int id = speaker.GetInstanceID();
            Vector3 pos = speaker.position;
            SpeakerMemory m = GetOrCreate(id);
            RefreshCtx();
            _topicCount = 0;
            int tier = Mathf.Max(externalTier, FamiliarityOf(m));
            AddTopic(Topic.Farewell, 2f, m, pos);
            if (tier >= 2) AddTopic(Topic.FarewellFriend, 2.4f, m, pos);
            if (_ctx.Hour >= 20.5f || _ctx.Hour < 5f) AddTopic(Topic.FarewellNight, 2.2f, m, pos);
            if (_ctx.Weather == NeighborhoodWeatherState.SummerShower) AddTopic(Topic.FarewellRain, 2.4f, m, pos);
            string line;
            if (!PickWeightedLine(isEn, m, pos, out line, out Topic used))
            {
                line = isEn ? "See you around, Deniz!" : "Görüşürüz Deniz, kendine iyi bak!";
                used = Topic.None;
            }
            CommitTopic(m, used, id, line);
            return line;
        }

        /// <summary>Undirected situational line (rain, phone, bump, cat, sport…). False when nothing fresh / chorus-blocked.</summary>
        public static bool TryPickAmbient(Transform speaker, NpcAmbientKind kind, bool isEn, out string line)
        {
            line = string.Empty;
            if (speaker == null) return false;
            int id = speaker.GetInstanceID();
            Vector3 pos = speaker.position;
            // Reactions to the player's own actions must always answer; idle chatter yields to neighbours.
            bool reactive = kind == NpcAmbientKind.BumpedByPlayer || kind == NpcAmbientKind.HitByProp ||
                            kind == NpcAmbientKind.MissionBeckon || kind == NpcAmbientKind.WalkStart ||
                            kind == NpcAmbientKind.WalkEnd;
            if (!reactive && IsSimultaneousBlocked(id, pos)) return false;

            SpeakerMemory m = GetOrCreate(id);
            Topic t = AmbientTopic(kind);
            if (!TryPickFromTopic(t, isEn, m, pos, out line))
            {
                if (!reactive) return false;
                // Reactive fallback: accept a globally-used line, just never this speaker's last one.
                (string tr, string en)[] pool = Pools[(int)t];
                if (pool == null || pool.Length == 0) return false;
                int idx = Random.Range(0, pool.Length);
                line = isEn ? pool[idx].en : pool[idx].tr;
                if (pool.Length > 1 && SpeakerHas(m, Hash(line)))
                {
                    idx = (idx + 1) % pool.Length;
                    line = isEn ? pool[idx].en : pool[idx].tr;
                }
            }
            CommitTopic(m, t, id, line);
            return true;
        }

        /// <summary>
        /// Two-line neighbour-to-neighbour exchange chosen for the current hour / weather / weekday,
        /// never repeating a conversation either NPC recently had (or one heard nearby).
        /// </summary>
        public static bool TryPickConversation(
            Transform speaker,
            bool isEn,
            (string aTr, string bTr, string aEn, string bEn)[] extra,
            out string lineA,
            out string lineB)
        {
            lineA = string.Empty;
            lineB = string.Empty;
            if (speaker == null) return false;
            int id = speaker.GetInstanceID();
            Vector3 pos = speaker.position;
            if (IsSimultaneousBlocked(id, pos)) return false;
            RefreshCtx();
            SpeakerMemory m = GetOrCreate(id);

            float h = _ctx.Hour;
            bool morning = h >= 6f && h < 11.5f;
            bool evening = h >= 17.5f && h < 22f;
            bool hot = _ctx.Weather == NeighborhoodWeatherState.Clear && h >= 12f && h < 17.5f;
            bool overcast = _ctx.Weather == NeighborhoodWeatherState.BreezyOvercast;

            int extraLen = extra != null ? extra.Length : 0;
            int total = Conversations.Length + extraLen;
            if (total == 0) return false;
            int start = Random.Range(0, total);
            string fbA = null, fbB = null;
            string freshA = null, freshB = null;
            bool preferVoiced = Random.value < VoicedPreference;
            for (int k = 0; k < total; k++)
            {
                int i = (start + k) % total;
                string a, b;
                byte cond;
                if (i < Conversations.Length)
                {
                    var c = Conversations[i];
                    cond = c.cond;
                    a = isEn ? c.aEn : c.aTr;
                    b = isEn ? c.bEn : c.bTr;
                }
                else
                {
                    var c = extra[i - Conversations.Length];
                    cond = ConvAny;
                    a = isEn ? c.aEn : c.aTr;
                    b = isEn ? c.bEn : c.bTr;
                }
                if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) continue;
                if (cond == ConvMorning && !morning) continue;
                if (cond == ConvEvening && !evening) continue;
                if (cond == ConvHot && !hot) continue;
                if (cond == ConvFriday && !_isFriday) continue;
                if (cond == ConvOvercast && !overcast) continue;
                int ha = Hash(a);
                if (SpeakerHas(m, ha)) continue;
                if (GlobalHas(ha, pos, GlobalEchoWindow, GlobalEchoRadiusSq))
                {
                    if (fbA == null) { fbA = a; fbB = b; }
                    continue;
                }
                if (preferVoiced && !VoiceoverManager.HasAmbientVoice(a))
                {
                    if (freshA == null) { freshA = a; freshB = b; }
                    continue; // keep looking for a voiced exchange
                }
                lineA = a;
                lineB = b;
                SetPending(id, ha, Topic.SmallTalk);
                return true;
            }
            if (freshA != null)
            {
                lineA = freshA;
                lineB = freshB;
                SetPending(id, Hash(freshA), Topic.SmallTalk);
                return true;
            }
            if (fbA == null) return false;
            lineA = fbA;
            lineB = fbB;
            SetPending(id, Hash(fbA), Topic.SmallTalk);
            return true;
        }

        // ══════════════════════ hooks used by NpcSpeechBubbleManager ══════════════════════

        /// <summary>
        /// Final safety net for every bubble in the game: drops an exact repeat by the same NPC within
        /// a short window, and identical lines echoed by a nearby NPC (crowd chorus). Mission lines pass.
        /// </summary>
        internal static bool ShouldSuppress(Transform speaker, string text, NpcBubbleMood mood)
        {
            if (mood == NpcBubbleMood.Mission) return false;
            int id = speaker.GetInstanceID();
            int h = Hash(text);
            float now = Time.time;
            Vector3 pos = speaker.position;

            if ((mood == NpcBubbleMood.Friendly || mood == NpcBubbleMood.Weather) &&
                Speakers.TryGetValue(id, out SpeakerMemory m))
            {
                for (int i = 0; i < RecentPerSpeaker; i++)
                {
                    if (m.RecentHashes[i] == h && now - m.RecentTimes[i] < SpeakerRepeatSuppressWindow)
                    {
                        // Just committed by a picker in this frame → it's the intended line, not a repeat.
                        if (_pendingSpeaker == id && _pendingHash == h) return false;
                        return true;
                    }
                }
            }

            for (int i = 0; i < GlobalRingSize; i++)
            {
                ref GlobalEntry e = ref Global[i];
                if (e.Hash != h || e.SpeakerId == id) continue;
                if (now - e.Time > ChorusSuppressWindow) continue;
                if ((e.Pos - pos).sqrMagnitude <= ChorusSuppressRadiusSq) return true;
            }
            return false;
        }

        internal static void RecordSpoken(Transform speaker, string text)
        {
            int id = speaker.GetInstanceID();
            int h = Hash(text);
            Topic t = Topic.None;
            if (_pendingSpeaker == id && _pendingHash == h)
            {
                t = _pendingTopic;
                _pendingSpeaker = 0;
                _pendingHash = 0;
                _pendingTopic = Topic.None;
                // PushSpeaker de-duplicates when the picker already stored it as the newest entry.
                PushSpeaker(GetOrCreate(id), h);
                PushGlobal(id, speaker.position, h, t);
                return;
            }
            PushMemory(id, speaker.position, h, t);
        }

        // ═══════════════════════════════ core selection ═══════════════════════════════

        private static bool PickDirected(
            Transform speaker, int id, Vector3 pos, NpcSpeakerRole role, bool isEn,
            string[] personalTr, string[] personalEn, int externalTier, bool panelOpening,
            out string line, out NpcBubbleMood mood)
        {
            line = string.Empty;
            mood = NpcBubbleMood.Friendly;
            RefreshCtx();
            SpeakerMemory m = GetOrCreate(id);
            _personalTr = personalTr;
            _personalEn = personalEn;
            _legacyRemark = null;

            float now = Time.time;
            float sinceLast = now - m.LastEncounterTime;
            bool newEncounter = sinceLast > EncounterGap;
            int prevEncounters = m.Encounters;
            int tier = Mathf.Max(externalTier, FamiliarityOf(m));
            bool child = role == NpcSpeakerRole.Child;
            bool authority = role == NpcSpeakerRole.Authority;
            float h = _ctx.Hour;
            bool lateNight = h >= 23f || h < 5f;

            _topicCount = 0;

            // ── Player state (urgent first) ──
            if (_ctx.Wanted > 0)
            {
                if (authority) AddTopic(Topic.AuthorityWanted, 9f, m, pos);
                else AddTopic(_ctx.Wanted >= 3 ? Topic.PlayerWantedHigh : Topic.PlayerWanted, _ctx.Wanted >= 3 ? 7f : 5f, m, pos);
            }
            if (_ctx.Hurt) AddTopic(Topic.PlayerHurt, 5f, m, pos);
            if (_ctx.Heat >= 2.2f && !child) AddTopic(Topic.PlayerHeat, 2.4f, m, pos);
            if (_ctx.Soaked) AddTopic(Topic.PlayerSoaked, 3f, m, pos);
            if (_ctx.Driving) AddTopic(Topic.PlayerDriving, 2.6f, m, pos);
            else if (_ctx.Cycling) AddTopic(_ctx.Motorcycle ? Topic.PlayerMotorcycle : Topic.PlayerCycling, 2.4f, m, pos);
            else if (_ctx.Sprinting && !panelOpening) AddTopic(Topic.PlayerSprinting, 2.8f, m, pos);
            if (!child)
            {
                if (_ctx.Money >= 4000) AddTopic(Topic.PlayerRich, 1.1f, m, pos);
                else if (_ctx.Money < 40) AddTopic(Topic.PlayerBroke, 1.1f, m, pos);
            }

            // ── Acquaintance memory ──
            if (m.Hostility > 0)
            {
                if (now - m.LastHostilityTime < 600f) AddTopic(Topic.RecallHostility, 4f, m, pos);
                else AddTopic(Topic.RecallForgiven, 1.4f, m, pos);
            }
            if (m.Kindness > 0) AddTopic(Topic.RecallKindness, 1.8f, m, pos);
            if (prevEncounters >= 1 && newEncounter)
            {
                if (sinceLast < 240f) AddTopic(Topic.SeenAgainSoon, 3f, m, pos);
                else if (sinceLast > 900f) AddTopic(Topic.LongTimeNoSee, 2.6f, m, pos);
                if (m.LastSeenDriving && !_ctx.Driving && !_ctx.Cycling) AddTopic(Topic.RecallWasDriving, 2.2f, m, pos);
                else if (!m.LastSeenDriving && _ctx.Driving) AddTopic(Topic.RecallNowDriving, 2f, m, pos);
            }
            if (prevEncounters == 0 && tier == 0) AddTopic(Topic.FirstMeet, panelOpening ? 2.2f : 1.2f, m, pos);
            else if (tier >= 3) AddTopic(Topic.CloseFriend, 2.8f, m, pos);
            else if (tier == 2) AddTopic(Topic.Regular, 2.4f, m, pos);
            else if (tier == 1 || prevEncounters >= 1) AddTopic(Topic.Recognized, 2.2f, m, pos);

            // ── World context ──
            switch (_ctx.Weather)
            {
                case NeighborhoodWeatherState.SummerShower: AddTopic(Topic.WeatherRain, 2.6f, m, pos); break;
                case NeighborhoodWeatherState.BreezyOvercast: AddTopic(Topic.WeatherOvercast, 1.2f, m, pos); break;
                default:
                    if (h >= 12f && h < 17f) AddTopic(Topic.WeatherSunny, 0.9f, m, pos);
                    break;
            }
            AddTopic(TimeGreetingTopic(h), 2f, m, pos);
            if (_isFriday && h >= 8f && h < 16f && !child) AddTopic(Topic.Friday, 1.4f, m, pos);
            if (lateNight) AddTopic(Topic.LateNightConcern, role == NpcSpeakerRole.Elder ? 3f : 1.4f, m, pos);

            // ── Who & where ──
            bool night = h >= 20.5f || h < 5.5f;
            Topic rt = RoleTopic(role, night);
            AddTopic(rt, child ? 3.5f : 2.4f, m, pos);
            AddTopic(PlaceTopic(ResolvePlace(pos)), 1.8f, m, pos);

            int rank = _ctx.Rank;
            if (rank >= 3) AddTopic(Topic.Legend, 1.6f, m, pos);
            else if (rank >= 1) AddTopic(Topic.KnownLocal, 0.9f, m, pos);

            if (!child) AddTopic(Topic.SmallTalk, 1f, m, pos);
            if (PersonalPool(isEn) != null) AddTopic(Topic.Personal, panelOpening ? 2.2f : 1.6f, m, pos);

            // Legacy prop / accessory / new-car remark (only cases not already covered above)
            if (!_ctx.Hurt && !_ctx.Soaked && _ctx.Heat < 2.2f && Random.value < 0.4f &&
                NpcSmartNavigation.TryGetPlayerContextRemark(isEn, out string legacy, out NpcBubbleMood legacyMood) &&
                !SpeakerHas(m, Hash(legacy)) && !GlobalHas(Hash(legacy), pos, GlobalEchoWindow, GlobalEchoRadiusSq))
            {
                _legacyRemark = legacy;
                _legacyMood = legacyMood;
                AddTopic(Topic.LegacyRemark, 1.4f, m, pos);
            }

            if (!PickWeightedLine(isEn, m, pos, out line, out Topic used)) return false;

            mood = used == Topic.LegacyRemark ? _legacyMood : MoodOf(used);
            CommitTopic(m, used, id, line);
            if (newEncounter) m.Encounters++;
            m.LastEncounterTime = now;
            m.LastSeenDriving = _ctx.Driving;
            return true;
        }

        private static bool PickWeightedLine(bool isEn, SpeakerMemory m, Vector3 pos, out string line, out Topic used)
        {
            line = string.Empty;
            used = Topic.None;
            for (int attempt = 0; attempt < 6 && _topicCount > 0; attempt++)
            {
                float total = 0f;
                for (int i = 0; i < _topicCount; i++) total += WeightBuf[i];
                if (total <= 0f) return false;
                float r = Random.value * total;
                int pick = _topicCount - 1;
                for (int i = 0; i < _topicCount; i++)
                {
                    r -= WeightBuf[i];
                    if (r <= 0f) { pick = i; break; }
                }
                Topic t = TopicBuf[pick];
                if (TryPickFromTopic(t, isEn, m, pos, out line))
                {
                    used = t;
                    return true;
                }
                // exhausted → drop topic and retry
                _topicCount--;
                TopicBuf[pick] = TopicBuf[_topicCount];
                WeightBuf[pick] = WeightBuf[_topicCount];
            }
            return false;
        }

        private static bool TryPickFromTopic(Topic t, bool isEn, SpeakerMemory m, Vector3 pos, out string line)
        {
            line = string.Empty;
            if (t == Topic.LegacyRemark)
            {
                if (string.IsNullOrEmpty(_legacyRemark)) return false;
                line = _legacyRemark;
                return true;
            }
            if (t == Topic.Personal)
            {
                string[] pool = PersonalPool(isEn);
                return pool != null && TryPickFromArray(pool, m, pos, out line);
            }
            (string tr, string en)[] pairs = Pools[(int)t];
            if (pairs == null || pairs.Length == 0) return false;

            int n = Mathf.Min(pairs.Length, CandBuf.Length);
            int fresh = 0, voiced = 0;
            string fallback = null;
            for (int i = 0; i < n; i++)
            {
                string s = isEn ? pairs[i].en : pairs[i].tr;
                if (string.IsNullOrEmpty(s)) continue;
                int h = Hash(s);
                if (SpeakerHas(m, h)) continue;
                if (GlobalHas(h, pos, GlobalEchoWindow, GlobalEchoRadiusSq))
                {
                    if (fallback == null) fallback = s;
                    continue;
                }
                bool v = VoiceoverManager.HasAmbientVoice(s);
                CandBuf[fresh] = i;
                CandVoiced[fresh] = v;
                fresh++;
                if (v) voiced++;
            }
            if (fresh > 0)
            {
                int idx = ChooseCandidate(fresh, voiced);
                line = isEn ? pairs[idx].en : pairs[idx].tr;
                return true;
            }
            if (fallback != null && !GlobalHas(Hash(fallback), pos, 20f, ChorusSuppressRadiusSq))
            {
                line = fallback;
                return true;
            }
            return false;
        }

        private static bool TryPickFromArray(string[] pool, SpeakerMemory m, Vector3 pos, out string line)
        {
            line = string.Empty;
            int n = Mathf.Min(pool.Length, CandBuf.Length);
            int fresh = 0, voiced = 0;
            for (int i = 0; i < n; i++)
            {
                string s = pool[i];
                if (string.IsNullOrEmpty(s)) continue;
                int h = Hash(s);
                if (SpeakerHas(m, h)) continue;
                if (GlobalHas(h, pos, GlobalEchoWindow, GlobalEchoRadiusSq)) continue;
                bool v = VoiceoverManager.HasAmbientVoice(s);
                CandBuf[fresh] = i;
                CandVoiced[fresh] = v;
                fresh++;
                if (v) voiced++;
            }
            if (fresh == 0) return false;
            line = pool[ChooseCandidate(fresh, voiced)];
            return true;
        }

        /// <summary>
        /// Picks one fresh candidate. Lines with a pre-rendered voice clip win ~70% of the time so NPCs are
        /// heard, while unvoiced lines still add variety (subtitle-only bubble).
        /// </summary>
        private static int ChooseCandidate(int fresh, int voiced)
        {
            bool wantVoiced = voiced > 0 && (voiced == fresh || Random.value < VoicedPreference);
            int pool = wantVoiced ? voiced : (voiced == fresh ? fresh : fresh - voiced);
            int target = Random.Range(0, pool);
            for (int i = 0; i < fresh; i++)
            {
                bool match = voiced == fresh || voiced == 0 || CandVoiced[i] == wantVoiced;
                if (!match) continue;
                if (target-- == 0) return CandBuf[i];
            }
            return CandBuf[0];
        }

        private static void AddTopic(Topic t, float weight, SpeakerMemory m, Vector3 pos)
        {
            if (weight <= 0f || t == Topic.None || _topicCount >= TopicBuf.Length) return;
            if (t != Topic.Personal && t != Topic.LegacyRemark)
            {
                var pool = Pools[(int)t];
                if (pool == null || pool.Length == 0) return;
            }
            if (TopicHasVoice(t)) weight *= 2.2f;
            if (m.LastTopic == t) weight *= 0.18f;
            else if (m.PrevTopic == t) weight *= 0.5f;
            // Variety across the crowd: a topic just used nearby is less attractive.
            float now = Time.time;
            for (int i = 0; i < GlobalRingSize; i++)
            {
                ref GlobalEntry e = ref Global[i];
                if (e.Topic != t || e.SpeakerId == m.Id || now - e.Time > 25f) continue;
                if ((e.Pos - pos).sqrMagnitude <= 20f * 20f)
                {
                    weight *= 0.35f;
                    break;
                }
            }
            TopicBuf[_topicCount] = t;
            WeightBuf[_topicCount] = weight;
            _topicCount++;
        }

        private static bool _voiceCacheIsEn;
        private static readonly sbyte[] TopicVoiceCache = new sbyte[(int)Topic.Count];

        private static bool TopicHasVoice(Topic t)
        {
            if (t == Topic.Personal) return true; // personal lines often match the voiced manifest
            if (t == Topic.LegacyRemark || !VoiceoverManager.Enabled) return false;
            bool isEn = LocalizationService.IsEnglish;
            if (isEn != _voiceCacheIsEn)
            {
                _voiceCacheIsEn = isEn;
                for (int i = 0; i < TopicVoiceCache.Length; i++) TopicVoiceCache[i] = 0;
            }
            sbyte c = TopicVoiceCache[(int)t];
            if (c != 0) return c > 0;
            bool any = false;
            (string tr, string en)[] pool = Pools[(int)t];
            if (pool != null)
            {
                for (int i = 0; i < pool.Length && !any; i++)
                    any = VoiceoverManager.HasAmbientVoice(isEn ? pool[i].en : pool[i].tr);
            }
            TopicVoiceCache[(int)t] = any ? (sbyte)1 : (sbyte)-1;
            return any;
        }

        private static void CommitTopic(SpeakerMemory m, Topic used, int id, string line)
        {
            if (used != Topic.None && used != m.LastTopic)
            {
                m.PrevTopic = m.LastTopic;
                m.LastTopic = used;
            }
            int h = Hash(line);
            PushSpeaker(m, h);
            SetPending(id, h, used);
        }

        private static void SetPending(int id, int hash, Topic t)
        {
            _pendingSpeaker = id;
            _pendingHash = hash;
            _pendingTopic = t;
        }

        // ═══════════════════════════════ memory helpers ═══════════════════════════════

        private static SpeakerMemory GetOrCreate(int id)
        {
            if (Speakers.TryGetValue(id, out SpeakerMemory m))
            {
                m.LastUsedTime = Time.time;
                return m;
            }

            if (Speakers.Count >= MaxSpeakers)
            {
                int oldestId = 0;
                float oldest = float.MaxValue;
                foreach (KeyValuePair<int, SpeakerMemory> kv in Speakers)
                {
                    if (kv.Value.LastUsedTime < oldest)
                    {
                        oldest = kv.Value.LastUsedTime;
                        oldestId = kv.Key;
                    }
                }
                if (Speakers.TryGetValue(oldestId, out m)) Speakers.Remove(oldestId);
            }

            if (m == null) m = new SpeakerMemory();
            m.Reset(id);
            Speakers[id] = m;
            return m;
        }

        private static void MarkEncounter(SpeakerMemory m)
        {
            float now = Time.time;
            if (now - m.LastEncounterTime > EncounterGap) m.Encounters++;
            m.LastEncounterTime = now;
            PlayerModeController mode = PlayerModeController.Instance;
            m.LastSeenDriving = mode != null && mode.IsDriving;
        }

        private static int FamiliarityOf(SpeakerMemory m)
        {
            int score = m.Encounters + m.Chats * 3 + m.Kindness * 2 - m.Hostility * 2;
            return score >= 12 ? 3 : (score >= 6 ? 2 : (score >= 2 ? 1 : 0));
        }

        private static void PushMemory(int id, Vector3 pos, int hash, Topic t)
        {
            PushSpeaker(GetOrCreate(id), hash);
            PushGlobal(id, pos, hash, t);
        }

        private static void PushSpeaker(SpeakerMemory m, int hash)
        {
            // Refresh timestamp instead of duplicating when the same hash is already the newest entry.
            int newest = (m.RecentCursor + RecentPerSpeaker - 1) % RecentPerSpeaker;
            if (m.RecentHashes[newest] == hash)
            {
                m.RecentTimes[newest] = Time.time;
                return;
            }
            m.RecentHashes[m.RecentCursor] = hash;
            m.RecentTimes[m.RecentCursor] = Time.time;
            m.RecentCursor = (m.RecentCursor + 1) % RecentPerSpeaker;
        }

        private static void PushGlobal(int id, Vector3 pos, int hash, Topic t)
        {
            ref GlobalEntry e = ref Global[_globalCursor];
            e.Hash = hash;
            e.SpeakerId = id;
            e.Time = Time.time;
            e.Pos = pos;
            e.Topic = t;
            _globalCursor = (_globalCursor + 1) % GlobalRingSize;
        }

        private static bool SpeakerHas(SpeakerMemory m, int hash)
        {
            for (int i = 0; i < RecentPerSpeaker; i++)
            {
                if (m.RecentHashes[i] == hash && m.RecentTimes[i] > -9000f) return true;
            }
            return false;
        }

        private static bool GlobalHas(int hash, Vector3 pos, float window, float radiusSq)
        {
            float now = Time.time;
            for (int i = 0; i < GlobalRingSize; i++)
            {
                ref GlobalEntry e = ref Global[i];
                if (e.Hash != hash || now - e.Time > window) continue;
                if ((e.Pos - pos).sqrMagnitude <= radiusSq) return true;
            }
            return false;
        }

        private static bool IsSimultaneousBlocked(int id, Vector3 pos)
        {
            float now = Time.time;
            for (int i = 0; i < GlobalRingSize; i++)
            {
                ref GlobalEntry e = ref Global[i];
                if (e.SpeakerId == id || e.SpeakerId == 0 || now - e.Time > SimultaneousWindow) continue;
                if ((e.Pos - pos).sqrMagnitude <= SimultaneousRadiusSq) return true;
            }
            return false;
        }

        private static int Hash(string s) => s.GetHashCode();

        private static bool Has(string s, string token) =>
            s.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0;

        private static string[] PersonalPool(bool isEn)
        {
            string[] p = isEn ? _personalEn : _personalTr;
            return p != null && p.Length > 0 ? p : null;
        }

        // ═══════════════════════════════ context ═══════════════════════════════

        private static void RefreshCtx()
        {
            int frame = Time.frameCount;
            if (_ctx.Frame == frame) return;
            _ctx.Frame = frame;

            float unscaled = Time.unscaledTime;
            if (unscaled >= _nextWeekdayCheck)
            {
                _nextWeekdayCheck = unscaled + 60f;
                _isFriday = System.DateTime.Now.DayOfWeek == System.DayOfWeek.Friday;
            }

            _ctx.Hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;
            _ctx.Weather = NeighborhoodWeatherSystem.Instance != null
                ? NeighborhoodWeatherSystem.Instance.CurrentWeather
                : NeighborhoodWeatherState.Clear;

            PlayerModeController mode = PlayerModeController.Instance;
            _ctx.Driving = mode != null && mode.IsDriving;
            _ctx.Cycling = mode != null && mode.CurrentMode == ControlMode.Cycling && mode.CurrentBicycle != null;
            _ctx.Motorcycle = _ctx.Cycling && mode.CurrentBicycle.IsMotorcycle;
            PlayerFootController foot = mode != null ? mode.FootController : null;
            _ctx.Sprinting = foot != null && mode.CurrentMode == ControlMode.OnFoot && foot.CurrentSpeed >= 3.85f;
            _ctx.Soaked = foot != null && foot.IsRainSoaked;
            _ctx.Hurt = PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.Health < 42f;
            _ctx.Wanted = PoliceWantedSystem.Instance != null ? PoliceWantedSystem.Instance.WantedLevel : 0;
            SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _ctx.Money = save != null ? save.money : 250;
            _ctx.Heat = NeighborhoodConsequenceSystem.Instance != null ? NeighborhoodConsequenceSystem.Instance.CurrentHeat : 0f;
            _ctx.Rank = NeighborhoodReputation.CurrentRankIndex;
        }

        private static Topic TimeGreetingTopic(float h)
        {
            if (h >= 5f && h < 11.5f) return Topic.GreetMorning;
            if (h >= 11.5f && h < 14f) return Topic.GreetNoon;
            if (h >= 14f && h < 18f) return Topic.GreetAfternoon;
            if (h >= 18f && h < 21.5f) return Topic.GreetEvening;
            if (h >= 21.5f) return Topic.GreetNight;
            return Topic.GreetLateNight;
        }

        private static Topic RoleTopic(NpcSpeakerRole role, bool night = false)
        {
            switch (role)
            {
                case NpcSpeakerRole.Elder: return night ? Topic.RoleElderNight : Topic.RoleElder;
                case NpcSpeakerRole.Child: return night ? Topic.RoleChildNight : Topic.RoleChild;
                case NpcSpeakerRole.Student: return Topic.RoleStudent;
                case NpcSpeakerRole.Parent: return Topic.RoleParent;
                case NpcSpeakerRole.Worker: return Topic.RoleWorker;
                case NpcSpeakerRole.Courier: return Topic.RoleCourier;
                case NpcSpeakerRole.Vendor: return Topic.RoleVendor;
                case NpcSpeakerRole.Authority: return Topic.RoleAuthority;
                case NpcSpeakerRole.Sweeper: return Topic.RoleSweeper;
                case NpcSpeakerRole.Jogger: return Topic.RoleJogger;
                case NpcSpeakerRole.Spectator: return Topic.RoleSpectator;
                case NpcSpeakerRole.TeaGuest: return Topic.RoleTeaGuest;
                default: return Topic.None;
            }
        }

        private static Topic PlaceTopic(NpcPlace place)
        {
            switch (place)
            {
                case NpcPlace.Market: return Topic.PlaceMarket;
                case NpcPlace.Bakery: return Topic.PlaceBakery;
                case NpcPlace.TeaHouse: return Topic.PlaceTeaHouse;
                case NpcPlace.Mall: return Topic.PlaceMall;
                case NpcPlace.Plaza: return Topic.PlacePlaza;
                case NpcPlace.Lake: return Topic.PlaceLake;
                case NpcPlace.Sports: return Topic.PlaceSports;
                case NpcPlace.Farm: return Topic.PlaceFarm;
                case NpcPlace.Garage: return Topic.PlaceGarage;
                case NpcPlace.Park: return Topic.PlacePark;
                default: return Topic.None;
            }
        }

        private static Topic AmbientTopic(NpcAmbientKind k)
        {
            switch (k)
            {
                case NpcAmbientKind.RainReaction: return Topic.AmbRain;
                case NpcAmbientKind.PhoneCheck: return Topic.AmbPhone;
                case NpcAmbientKind.BumpedByPlayer: return Topic.AmbBumped;
                case NpcAmbientKind.HitByProp: return Topic.AmbHitByProp;
                case NpcAmbientKind.PetCat: return Topic.AmbPetCat;
                case NpcAmbientKind.WatchSport: return Topic.AmbWatchSport;
                case NpcAmbientKind.MissionBeckon: return Topic.AmbMissionBeckon;
                case NpcAmbientKind.WalkStart: return Topic.AmbWalkStart;
                case NpcAmbientKind.WalkEnd: return Topic.AmbWalkEnd;
                default: return Topic.None;
            }
        }

        private static NpcBubbleMood MoodOf(Topic t)
        {
            switch (t)
            {
                case Topic.PlayerWanted:
                case Topic.PlayerWantedHigh:
                case Topic.AuthorityWanted:
                case Topic.PlayerHurt:
                case Topic.PlayerHeat:
                case Topic.RecallHostility:
                case Topic.Grudge:
                    return NpcBubbleMood.Alert;
                case Topic.WeatherRain:
                case Topic.WeatherOvercast:
                case Topic.WeatherSunny:
                case Topic.PlayerSoaked:
                    return NpcBubbleMood.Weather;
                default:
                    return NpcBubbleMood.Friendly;
            }
        }

        // ═══════════════════════════════ data ═══════════════════════════════

        private static readonly (float x, float z, float r, NpcPlace place)[] PlaceZones =
        {
            (24.5f, 4.5f, 8f, NpcPlace.Garage),          // Oto Tamir No:73
            (6.5f, 4.5f, 12f, NpcPlace.Market),          // Selman Bakkal & Manav
            (6.8f, 11.8f, 7f, NpcPlace.Bakery),          // simit cart
            (-9.5f, 6.2f, 7f, NpcPlace.Bakery),          // simit cart
            (-24f, 184f, 16f, NpcPlace.Bakery),          // Havadis taş fırın
            (-16f, -184f, 16f, NpcPlace.TeaHouse),       // Kadife kıraathane
            (-116f, -56f, 32f, NpcPlace.Mall),           // Atlas AVM
            (0f, 136f, 22f, NpcPlace.Plaza),             // Saat Kulesi Meydanı
            (-166f, 0f, 30f, NpcPlace.Lake),             // Gölet
            (16f, -31f, 10f, NpcPlace.Sports),           // Açık havuz
            (-41f, -42f, 13f, NpcPlace.Sports),          // Tennis
            (-14f, -44f, 15f, NpcPlace.Sports),          // Football
            (41f, -44f, 12f, NpcPlace.Sports),           // Basketball
            (59f, -44f, 11f, NpcPlace.Sports),           // Volleyball
            (156f, 0f, 38f, NpcPlace.Farm),              // Aydos Çiftliği
            (-52f, -298f, 26f, NpcPlace.Park)            // Mimar Sinan Kültür Parkı
        };

        private const byte ConvAny = 0, ConvMorning = 1, ConvEvening = 2, ConvHot = 3, ConvFriday = 4, ConvOvercast = 5;

        private static readonly (string aTr, string bTr, string aEn, string bEn, byte cond)[] Conversations =
        {
            ("Kira yine artmış, duydun mu?", "Duymaz olur muyum, ev sahibi kapıya dayandı.", "Rent went up again, did you hear?", "Oh I heard, the landlord was at my door already.", ConvAny),
            ("Akşam maç var, nerede izliyoruz?", "Kıraathanede Sadık Abi büyük ekran kurmuş!", "Big match tonight, where are we watching?", "Sadık set up a big screen at the tea house!", ConvAny),
            ("Muhtar yeni park yapılacak diyor.", "İnşallah söz kalmaz, çocuklara lazım.", "The muhtar says a new park is coming.", "Hope it's not just talk, the kids need it.", ConvAny),
            ("Senin oğlan işe girdi mi?", "Girdi şükür, oto tamirde çıraklık yapıyor.", "Did your son find a job?", "He did, thank God — apprentice at the auto shop.", ConvAny),
            ("Bizim sokağın lambası yine yanmıyor.", "Belediyeyi aradım, yarın geleceklermiş.", "Our street lamp is out again.", "I called the municipality, they'll come tomorrow.", ConvAny),
            ("Pazarda domatesler kaçaydı?", "Kilosu el yakıyor, biber de öyle.", "How much were tomatoes at the bazaar?", "Painfully pricey, peppers too.", ConvAny),
            ("Kaya Holding yine arsa topluyormuş.", "Mahalleyi satmayız, herkes ayakta!", "Kaya Holding is buying up land again.", "We won't sell this neighborhood, everyone's standing firm!", ConvAny),
            ("Kedilere her gün kim mama bırakıyor?", "Üst kattaki teyze, Allah razı olsun.", "Who leaves food for the cats every day?", "The lady upstairs, bless her.", ConvAny),
            ("Otobüs yine yirmi dakika gecikti.", "Ben de yürüyerek geldim, daha hızlı.", "The bus was twenty minutes late again.", "I walked instead — faster anyway.", ConvAny),
            ("Torunlar ne zaman geliyor?", "Bayramda gelecekler, şimdiden hazırlanıyorum.", "When are the grandkids coming?", "For the holiday — I'm already getting ready.", ConvAny),
            ("Yarın su kesintisi varmış.", "Eyvah, bidonları doldurayım hemen.", "Water's cut off tomorrow, apparently.", "Oh no, let me fill up the jugs.", ConvAny),
            ("Karşı apartmana yeni komşu taşınıyor.", "Gördüm, kamyon sabahtan beri boşaltıyor.", "A new neighbor's moving in across the street.", "I saw, the truck's been unloading all morning.", ConvAny),
            ("Usta Hasan trafoyu yine elden geçirmiş.", "Elektrikler gidip gelmiyor artık, eline sağlık.", "Master Hasan fixed up the transformer again.", "No more power cuts, good on him.", ConvAny),
            ("Deniz'i gördün mü bugün?", "Gördüm, yine mahalleye koşturuyordu.", "Have you seen Deniz today?", "Yeah, running around helping the neighborhood again.", ConvAny),
            ("Günaydın, ekmek aldın mı?", "Aldım, fırından sıcak sıcak çıktı.", "Morning! Got bread yet?", "Yep, straight out of the oven.", ConvMorning),
            ("Sabah sabah trafik başlamış bile.", "Herkes işe yetişmeye çalışıyor.", "Traffic's already started this early.", "Everyone's rushing to work.", ConvMorning),
            ("Kahvaltıya ne yaptınız bugün?", "Menemen yaptım, mis gibi oldu.", "What did you make for breakfast?", "Menemen — turned out great.", ConvMorning),
            ("Akşama ne pişiriyorsun?", "Kuru fasulye pilav, klasik!", "What are you cooking tonight?", "Beans and rice, the classic!", ConvEvening),
            ("Gün batımı bugün ne güzeldi.", "Balkondan izledim, gökyüzü kıpkırmızıydı.", "Wasn't the sunset gorgeous today?", "Watched it from the balcony, the sky was crimson.", ConvEvening),
            ("Yorucu bir gündü, değil mi?", "Hem de nasıl, eve gidip uzanacağım.", "Long day, wasn't it?", "Tell me about it, I'm going home to lie down.", ConvEvening),
            ("Hayırlı cumalar komşu.", "Cümlemizin, camide görüşürüz.", "Blessed Friday, neighbor.", "To all of us — see you at the mosque.", ConvFriday),
            ("Bu sıcak bitmek bilmiyor.", "Klimasız ev cehennem gibi.", "This heat just won't quit.", "A house without AC is an oven.", ConvHot),
            ("Dondurmacı geldi mi bugün?", "Köşede, sıra uzun ama değer!", "Is the ice-cream man here today?", "On the corner — long line, but worth it!", ConvHot),
            ("Hava kapattı, yağmur yağacak galiba.", "Çamaşırları içeri alsam iyi olacak.", "It's clouding over, rain's coming I think.", "I'd better bring the laundry in.", ConvOvercast)
        };

        private static void P(Topic t, params (string tr, string en)[] lines) => Pools[(int)t] = lines;

        static NpcDialogueBrain()
        {
            for (int i = 0; i < GlobalRingSize; i++) Global[i].Time = -9999f;
            _ctx.Frame = -1;

            // ── Time greetings ──
            P(Topic.GreetMorning,
                ("Günaydın komşu!", "Good morning, neighbor!"),
                ("Günaydın Deniz, hayırlı sabahlar!", "Good morning Deniz, have a great start to the day!"),
                ("Günaydın komşu, hava bugün harika!", "Good morning neighbor, the weather is wonderful today!"),
                ("Günaydın Deniz, erkencisin bugün!", "Morning Deniz, you're up early!"),
                ("Hayırlı sabahlar komşu, çayını içtin mi?", "Good morning neighbor, had your tea yet?"),
                ("Sabah sabah seni görmek iyi geldi!", "Seeing you first thing in the morning — nice!"),
                ("Günaydın! Fırından ekmek kokusu geliyor, duydun mu?", "Morning! Smell that fresh bread from the bakery?"),
                ("Sabah şerifleriniz hayrolsun Deniz!", "May your morning be blessed, Deniz!"),
                ("Erkenden yollara düşmüşsün, kolay gelsin!", "Out on the road early — good luck today!"));
            P(Topic.GreetNoon,
                ("Selam Deniz, kolay gelsin komşu!", "Hey Deniz, keep up the great work neighbor!"),
                ("Hayırlı öğlenler Deniz!", "Good afternoon, Deniz!"),
                ("Öğle sıcağında nereye böyle?", "Where are you off to in the midday heat?"),
                ("Öğle yemeğini yedin mi komşu?", "Had your lunch yet, neighbor?"),
                ("Ezan okundu, esnaf da biraz soluklanıyor.", "Noon prayer's called, shopkeepers are taking a breather."),
                ("Gün yarılandı bile, kolay gelsin!", "Half the day's gone already — keep it up!"));
            P(Topic.GreetAfternoon,
                ("Hayırlı günler komşu!", "Have a wonderful day, neighbor!"),
                ("Selam Deniz, mahallede her şey yolunda mı?", "Hey Deniz, how are things going around the neighborhood?"),
                ("Selam Deniz, kolay gelsin komşu!", "Hey Deniz, keep up the great work neighbor!"),
                ("İyi günler Deniz, işler yolunda mı?", "Good day Deniz, everything going well?"),
                ("Hayırlı günler komşu!", "Have a good day, neighbor!"),
                ("İkindi çayı vakti geldi, haberin olsun!", "Afternoon tea time, just so you know!"),
                ("Selam Deniz, mahalle bugün pek hareketli.", "Hi Deniz, the neighborhood's buzzing today."),
                ("Kolay gelsin, gün nasıl geçiyor?", "Hey there, how's the day treating you?"));
            P(Topic.GreetEvening,
                ("İyi akşamlar komşu!", "Good evening, neighbor!"),
                ("İyi akşamlar Deniz, gün batımı harika!", "Good evening Deniz, what a gorgeous sunset!"),
                ("İyi akşamlar Deniz!", "Good evening, Deniz!"),
                ("Akşam serinliği geldi, ne güzel değil mi?", "The evening breeze is here — lovely, isn't it?"),
                ("Hayırlı akşamlar komşu, eve mi dönüyorsun?", "Evening neighbor, heading home?"),
                ("Akşam yemeği kokuları sokağa yayılmış!", "Dinner smells are drifting down the whole street!"),
                ("Gün batımını kaçırma, gökyüzü yanıyor!", "Don't miss the sunset, the sky's on fire!"));
            P(Topic.GreetNight,
                ("İyi geceler Deniz, geç saate kalmışsın!", "Good night Deniz, you are out late tonight!"),
                ("İyi geceler Deniz!", "Good night, Deniz!"),
                ("Geç oldu komşu, yorgun görünüyorsun.", "It's late, neighbor — you look tired."),
                ("Mahalle sessizleşti, sen hâlâ ayaktasın.", "The neighborhood's gone quiet and you're still up."),
                ("Hayırlı geceler, evin yolu uzun değil inşallah.", "Good night — hope home isn't far."));
            P(Topic.GreetLateNight,
                ("Bu saatte uyku tutmadı mı Deniz?", "Can't sleep at this hour, Deniz?"),
                ("Gece yarısı sokaklar bomboş, dikkatli ol.", "Streets are empty at midnight, be careful."),
                ("Sabahçı fırıncılar bile daha kalkmadı!", "Even the early bakers aren't up yet!"),
                ("Gecenin bu saatinde ne arıyorsun komşu?", "What are you doing out at this hour, neighbor?"));
            P(Topic.Friday,
                ("Hayırlı cumalar Deniz!", "Blessed Friday, Deniz!"),
                ("Cuma namazına yetişecek misin?", "Going to make it to Friday prayers?"),
                ("Hayırlı cumalar komşu, bereketli olsun.", "Happy Friday, neighbor — may it be fruitful."),
                ("Cuma günü mahalle bir başka oluyor.", "The neighborhood just feels different on Fridays."));

            // ── Weather ──
            P(Topic.WeatherRain,
                ("Şemsiyesiz çıkılmaz bu havada!", "Not a day to go out without an umbrella!"),
                ("Yağmur bereket getirir ama ıslatıyor da!", "Rain brings blessings — and soaks you too!"),
                ("Saçak altına gel komşu, sırılsıklam olma!", "Come under the awning, neighbor, don't get drenched!"),
                ("Toprak mis gibi kokuyor, yağmur iyi geldi.", "The earth smells amazing, this rain was needed."),
                ("Yollar kaygan, aman dikkat Deniz!", "Roads are slippery, careful Deniz!"),
                ("Rüzgârla yağmur bir oldu, şemsiye ters döndü!", "Wind and rain together — my umbrella flipped inside out!"));
            P(Topic.WeatherOvercast,
                ("Hava kapalı, yağacak gibi duruyor.", "It's overcast, looks like rain."),
                ("Bulutlar toplandı, çamaşırları içeri almalı.", "Clouds are gathering, better bring the laundry in."),
                ("Bugün güneş naz yapıyor.", "The sun's playing hard to get today."),
                ("Serin bir rüzgâr var, üşütme komşu.", "Chilly wind today, don't catch a cold."));
            P(Topic.WeatherSunny,
                ("Güneş tepede, gölgeden yürü Deniz!", "Sun's right overhead, stick to the shade Deniz!"),
                ("Bu sıcakta bir soğuk ayran iyi gider.", "A cold ayran would hit the spot in this heat."),
                ("Hava sıcak, su içmeyi unutma!", "It's hot — don't forget to drink water!"),
                ("Güneş pek cömert bugün, şapkasız çıkma.", "Generous sun today, wear a hat."));

            // ── Player state ──
            P(Topic.PlayerSoaked,
                ("Sırılsıklamsın Deniz, havluya ihtiyacın var!", "You're soaked, Deniz — you need a towel!"),
                ("Üstünden su damlıyor, çabuk kurulan!", "You're dripping wet, dry off quick!"),
                ("Bu hâlde gezersen hasta olursun!", "Walk around like that and you'll get sick!"));
            P(Topic.PlayerHurt,
                ("Deniz, iyi misin? Rengin solmuş!", "Deniz, are you okay? You look pale!"),
                ("Yaralanmışsın, kliniğe uğrasan iyi olur.", "You're hurt — you should stop by the clinic."),
                ("Bir otur dinlen evladım, hâlin yok.", "Sit down and rest, kiddo, you look worn out."),
                ("Eczaneye uğra, bir pansuman yapsınlar.", "Go to the pharmacy and get that patched up."));
            P(Topic.PlayerHeat,
                ("Zabıta bugün tetikte, sakin ol Deniz.", "Municipal security is on edge today, stay cool Deniz."),
                ("Mahallede gerginlik var, başını belaya sokma.", "There's tension around here, stay out of trouble."),
                ("Biraz yavaşla, herkes seni konuşuyor.", "Slow down a little, everyone's talking about you."),
                ("Aman Deniz, ortalığı karıştırma!", "Please Deniz, don't stir things up!"));
            P(Topic.PlayerWanted,
                ("Polis seni arıyor Deniz, ne yaptın?!", "The police are looking for you, Deniz — what did you do?!"),
                ("Sirenleri duydum, senin için mi?", "I heard sirens — are they for you?"),
                ("Ben bir şey görmedim, hadi git!", "I didn't see anything, go on!"),
                ("Aman bulaşmayayım, polis peşinde!", "I'm staying out of this, the cops are after you!"),
                ("Arka sokaktan git, cadde polis dolu!", "Take the back street, the avenue's full of cops!"));
            P(Topic.PlayerWantedHigh,
                ("Her yerde polis var, saklan Deniz!", "Police everywhere — hide, Deniz!"),
                ("Bütün ekipler seni arıyor, ne yaptın sen?!", "Every unit's looking for you, what did you do?!"),
                ("Kapıyı kilitliyorum, yaklaşma bana!", "I'm locking my door, stay away from me!"),
                ("Haberlerde bile seni konuşuyorlar!", "They're even talking about you on the news!"));
            P(Topic.AuthorityWanted,
                ("Dur bakalım, polis seni arıyor!", "Hold it right there, the police want you!"),
                ("Seni merkeze bildiriyorum, kaçma!", "I'm reporting you in — don't run!"),
                ("Kimliğini görebilir miyim?", "May I see your ID?"));
            P(Topic.PlayerDriving,
                ("Yavaş sür Deniz, çocuklar oynuyor!", "Drive slow, Deniz, kids are playing!"),
                ("Arabanın sesi ta buradan geliyor!", "I can hear your car from way over here!"),
                ("Benzin pahalı, idareli kullan!", "Fuel's pricey, go easy on it!"),
                ("Kemerini taktın mı bakayım?", "Is your seatbelt on? Let me see!"),
                ("Bu sokakta park yeri bulmak zor!", "Good luck finding parking on this street!"));
            P(Topic.PlayerCycling,
                ("Bisiklet sağlıktır, pedallara kuvvet!", "Cycling's healthy — pedal power!"),
                ("Zil çal da duyalım, sessiz geliyorsun!", "Ring your bell, you're sneaking up on people!"),
                ("Yokuşlarda zorlanma Deniz!", "Don't wear yourself out on the hills, Deniz!"));
            P(Topic.PlayerMotorcycle,
                ("Motorun sesi mahalleyi inletiyor!", "That engine is shaking the whole street!"),
                ("Kask tak Deniz, şaka değil!", "Wear a helmet, Deniz, no joke!"),
                ("Ara sokaklarda yavaş git motorla!", "Take it slow on the side streets with that bike!"));
            P(Topic.PlayerSprinting,
                ("Nereye böyle koşa koşa?", "Where are you running off to?"),
                ("Yangından mal mı kaçırıyorsun?", "What's the rush, is something on fire?"),
                ("Yavaş koş, düşeceksin Deniz!", "Slow down, you'll trip, Deniz!"),
                ("Otobüsü mü kaçırıyorsun?", "Late for the bus?"),
                ("Spor mu yapıyorsun, maşallah!", "Working out? Good for you!"));
            P(Topic.PlayerRich,
                ("İşler iyi gidiyor galiba, yüzün gülüyor!", "Business must be good, you're all smiles!"),
                ("Cebin dolu gibi, bir çay ısmarlarsın artık!", "Looks like your pockets are full — tea's on you!"),
                ("Kazancın bereketli olsun Deniz!", "May your earnings be blessed, Deniz!"));
            P(Topic.PlayerBroke,
                ("Cebin delik gibi, iş arıyorsan esnafa sor.", "Short on cash? Ask the shopkeepers for work."),
                ("Para sıkıntısı mı var? Garajda iş varmış.", "Money tight? The garage is looking for help."),
                ("Ay sonu geldi galiba, hepimiz aynı durumdayız.", "End of the month, huh? We're all in the same boat."));

            // ── Acquaintance ──
            P(Topic.FirstMeet,
                ("Merhaba komşu, yolun buralara düşmüş!", "Hello neighbor, what brings you around here?"),
                ("Selam, ben de bu sokakta oturuyorum.", "Hi, I live on this street too."),
                ("Hoş geldin, Çınarlı'ye alışabildin mi?", "Welcome — getting used to Çınarlı?"),
                ("Seni ilk defa görüyorum, memnun oldum!", "First time I've seen you — nice to meet you!"));
            P(Topic.Recognized,
                ("Seni tanıdım, geçen gün de buradaydın!", "I know you — you were here the other day!"),
                ("Aa, yine karşılaştık Deniz!", "Oh, we meet again, Deniz!"),
                ("Yüzün tanıdık geliyor, Deniz değil mi?", "Your face looks familiar — Deniz, right?"),
                ("Selam! Sen No:48'deki Deniz'sin, değil mi?", "Hi! You're Deniz from No:48, aren't you?"));
            P(Topic.Regular,
                ("Deniz! Artık her gün görüşüyoruz.", "Deniz! We see each other every day now."),
                ("Hoş geldin, nasılsın bakalım bugün?", "Hey there, how are you doing today?"),
                ("Seni gördüğüme sevindim, n'aber?", "Glad to see you, what's new?"),
                ("Selam komşu, sana bir çayım var.", "Hey neighbor, I owe you a tea."));
            P(Topic.CloseFriend,
                ("Canım Deniz! Gel otur, iki lafın belini kıralım.", "Deniz, my dear! Come sit, let's chat a bit."),
                ("Dostum benim! Gözüm seni arıyordu.", "My friend! I was just looking out for you."),
                ("Deniz geldi, mahalle şenlendi!", "Deniz is here — the neighborhood lights up!"),
                ("Sana bir şey anlatacaktım, iyi ki geldin!", "I've got something to tell you, good timing!"));
            P(Topic.SeenAgainSoon,
                ("Yine mi sen? Bugün kaçıncı karşılaşma!", "You again? How many times today!"),
                ("Az önce görmüştük, mahalleyi turluyorsun!", "Just saw you — doing laps of the neighborhood?"),
                ("Dönüp dolaşıp yine buradasın Deniz.", "Round and round and back here again, Deniz."),
                ("Bir şey mi unuttun, yine geldin?", "Forget something? You're back already."));
            P(Topic.LongTimeNoSee,
                ("Deniz! Nerelerdeydin, gözükmüyordun?", "Deniz! Where have you been hiding?"),
                ("Uzun zaman oldu, özlettin kendini!", "It's been ages, we missed you!"),
                ("Kaybolmuştun, seni soruyordum!", "You vanished — I was asking about you!"));
            P(Topic.RecallHostility,
                ("Benden uzak dur! Az önce yaptığını unutmadım.", "Stay away from me! I haven't forgotten what you just did."),
                ("Az önce beni itmiştin, unutmadım!", "You shoved me a minute ago, I haven't forgotten!"),
                ("Sen o çarpan değil misin? Uzak dur!", "Aren't you the one who ran into me? Stay back!"),
                ("Bu sefer dikkat et, geçen sefer canımı yaktın.", "Careful this time, you hurt me last time."),
                ("Yine sen! Bu sefer yavaş ol bari.", "You again! At least slow down this time."));
            P(Topic.RecallForgiven,
                ("Geçen seferki kabalığını unuttum, neyse.", "I've let go of how rude you were last time."),
                ("Eski defterleri kapattık, değil mi Deniz?", "Water under the bridge, right Deniz?"));
            P(Topic.RecallKindness,
                ("Geçen seferki iyiliğini unutmadım!", "I haven't forgotten your kindness last time!"),
                ("Senin gibi komşu bulunmaz Deniz.", "Neighbors like you are hard to find, Deniz."),
                ("Yaptığın yardımı herkese anlattım!", "I told everyone how you helped me!"));
            P(Topic.RecallWasDriving,
                ("Bugün yayasın, araba nerede?", "On foot today? Where's the car?"),
                ("Geçen sefer arabayla vızır vızır geçiyordun!", "Last time you were zooming past in a car!"),
                ("Yürümek iyidir, benzinden de tasarruf!", "Walking's good — saves fuel too!"));
            P(Topic.RecallNowDriving,
                ("Geçen sefer yayaydın, bugün arabayla mısın?", "You were on foot last time — driving today?"),
                ("Vay, bu sefer direksiyondasın!", "Whoa, behind the wheel this time!"));
            P(Topic.Legend,
                ("Selam efsane! Çınarlı seninle gurur duyuyor!", "Hey legend! The whole neighborhood is proud of you!"),
                ("Mahallenin gururu geliyor!", "Here comes the pride of the neighborhood!"),
                ("Herkes senden bahsediyor Deniz!", "Everyone's talking about you, Deniz!"),
                ("Bir fotoğraf çekilelim mi, ünlü oldun!", "Can we take a photo? You're famous now!"));
            P(Topic.KnownLocal,
                ("Selam Deniz, kolay gelsin komşu!", "Hey Deniz, keep up the great work neighbor!"),
                ("Mahallede adın iyiye çıkmış Deniz.", "You've got a good name around here, Deniz."),
                ("Esnaf seni hep iyi anıyor.", "The shopkeepers always speak well of you."));
            P(Topic.LateNightConcern,
                ("Gece geç oldu, evine git evladım.", "It's very late, go home kiddo."),
                ("Bu saatte sokakta kalma, tehlikeli.", "Don't stay out on the street this late, it's not safe."),
                ("Uykusuz kalma Deniz, yarın uzun gün.", "Get some sleep Deniz, tomorrow's a long day."));
            P(Topic.SmallTalk,
                ("Mahallemiz her geçen gün daha da güzelleşiyor.", "Our neighborhood looks livelier every single day."),
                ("Gölet kenarında yürüyüş yaptın mı bugün?", "Have you walked by the lake today?"),
                ("Çay bahçesinde taze dem var, uğra mutlaka!", "Fresh tea is brewing at the tea garden, stop by!"),
                ("Selman Sokağı'nda simit kokusu harika!", "The fresh simit aroma on Selman Street smells amazing!"),
                ("Çamtepe Çiftliği'nin taze sütü efsane olmuş!", "The fresh milk from Çamtepe Farm is amazing!"),
                ("Bakkal Selman yine zam yapmış, duydun mu?", "Selman's market raised prices again, heard?"),
                ("Komşunun oğlu üniversiteyi kazanmış, maşallah!", "The neighbor's son got into university, wonderful!"),
                ("Yarın su kesintisi varmış, bidonları doldur.", "Water cut tomorrow — fill up your jugs."),
                ("Belediye kaldırımları yeniliyor nihayet.", "The municipality is finally fixing the sidewalks."),
                ("Cumartesi pazar kurulacak, domates ucuzmuş.", "The market's on Saturday — tomatoes are cheap, I hear."),
                ("Otobüsler yine geç geliyor, sabrım kalmadı.", "Buses are late again, I'm out of patience."),
                ("Kedilere köşeye mama bıraktım, aç kalmasınlar.", "I left food on the corner for the cats."),
                ("Karşı apartmana yeni komşu taşınıyor.", "A new neighbor's moving in across the street."),
                ("Akşam maç var, kahvede izleyeceğiz.", "Match tonight, we're watching at the café."),
                ("Torunum geldi bu hafta, ev şenlendi.", "My grandkid's visiting this week, the house is lively."),
                ("İnternet yine yavaş, dizimi izleyemedim.", "Internet's slow again, couldn't watch my show."));
            P(Topic.Grudge,
                ("Benden uzak dur! Az önce yaptığını unutmadım.", "Stay away from me! I haven't forgotten what you just did."),
                ("Hey! Az önce yaptığını unutmadım... Ne istiyorsun?", "Hey! I haven't forgotten what you did... What do you want?"),
                ("Seninle konuşacak hâlim yok, canımı yaktın.", "I'm in no mood to talk, you hurt me."),
                ("Önce bir özür dile, sonra konuşuruz.", "Apologize first, then we'll talk."));

            // ── Roles ──
            P(Topic.RoleElder,
                ("Bizim zamanımızda buralar tarlaydı evladım.", "In my day this was all fields, kiddo."),
                ("Dizlerim sızlıyor, yağmur yağacak galiba.", "My knees ache — rain must be coming."),
                ("Gençler hep telefonda, selam veren yok.", "Young folks are glued to phones, nobody says hello."),
                ("Allah seni korusun evladım, torunum gibisin.", "God bless you, kiddo — you're like my grandchild."),
                ("Eskiden bu sokakta herkes birbirini tanırdı.", "Once upon a time everyone on this street knew each other."),
                ("Namaz vakti yaklaştı, camiye yetişeyim.", "Prayer time's close, I'd better get to the mosque."));
            P(Topic.RoleElderNight,
                ("Bu saatte yatmak lazım evladım.", "Should be in bed by now, kiddo."),
                ("Gece ayazı kemiklerime işliyor.", "The night chill gets into my bones."),
                ("Uykum kaçtı, biraz hava alayım dedim.", "Couldn't sleep, thought I'd get some air."));
            P(Topic.RoleChild,
                ("Top oynayalım mı?", "Wanna play ball?"),
                ("Bak ne buldum, renkli bir taş!", "Look what I found, a shiny stone!"),
                ("Annem bana dondurma alacak!", "My mom's getting me ice cream!"),
                ("Yarın okul yok, oleey!", "No school tomorrow, yaaay!"),
                ("Saklambaç oynuyoruz, beni görmedin tamam mı?", "We're playing hide and seek — you didn't see me, okay?"),
                ("Ben büyüyünce futbolcu olacağım!", "When I grow up I'm gonna be a footballer!"));
            P(Topic.RoleChildNight,
                ("Annem eve çağırıyor, gitmem lazım!", "Mom's calling me home, gotta go!"),
                ("Karanlıktan biraz korkuyorum...", "I'm a little scared of the dark..."),
                ("Babam beni almaya geliyor.", "My dad's coming to pick me up."));
            P(Topic.RoleStudent,
                ("Yarın sınav var, hiç çalışmadım!", "Exam tomorrow and I haven't studied at all!"),
                ("Okuldan çıktık, kafa dinleme vakti.", "School's out, time to chill."),
                ("Kütüphane kapanmadan yetişmem lazım.", "Gotta make it before the library closes."),
                ("Harçlık bitti, ay sonu zor geçecek.", "Allowance is gone, rough end of the month."));
            P(Topic.RoleParent,
                ("Çocukları okuldan almam lazım, geç kaldım!", "I need to pick up the kids, I'm late!"),
                ("Ödevler bitmiyor, ben de yoruldum.", "The homework never ends, I'm tired too."),
                ("Pazardan sebze alıp eve koşacağım.", "Grabbing veggies at the market, then rushing home."),
                ("Çocuklar parkta, bir gözüm onlarda.", "The kids are at the park, I'm keeping an eye on them."));
            P(Topic.RoleWorker,
                ("Mesai bitmek bilmiyor, kolay gelsin bize.", "This shift never ends — hang in there, us."),
                ("Şantiyede iş çok, akşama yetişmesi lazım.", "Lots of work at the site, it has to be done by evening."),
                ("Bir çay molası hakkımız değil mi?", "Don't we deserve a tea break?"),
                ("Usta bugün erken bıraktı, şükür.", "The boss let us go early today, thank God."));
            P(Topic.RoleCourier,
                ("Paket yetiştiriyorum, kusura bakma acelem var!", "Delivering a package, sorry, I'm in a hurry!"),
                ("Adres yanlış yazılmış, sokak sokak arıyorum.", "Wrong address on this one, searching street by street."),
                ("Bugün kırk paket dağıttım, ayaklarım koptu.", "Forty packages today, my feet are done."),
                ("Bahşiş veren de az, ne yapalım!", "Hardly anyone tips, oh well!"));
            P(Topic.RoleVendor,
                ("Taze çıtır simit var, sıcak sıcak!", "Fresh crispy simit right here, hot and warm!"),
                ("Buyur Deniz, hepsi taze geldi!", "Come on in, Deniz, it's all fresh!"),
                ("Bugün satışlar yavaş, bir şey alır mısın?", "Slow sales today — want anything?"),
                ("Sana özel indirim yaparım, komşusun!", "Special discount for you, you're a neighbor!"),
                ("Daha siftah yapmadım, sen bereket getir!", "Haven't made a sale yet — bring me luck!"),
                ("Mal yeni indi, ilk bakan sen ol!", "New stock just arrived, have the first look!"));
            P(Topic.RoleAuthority,
                ("Kaldırımı işgal etmeyelim lütfen.", "Let's keep the sidewalk clear, please."),
                ("Mahallede düzen bizden sorulur.", "Order in the neighborhood is our job."),
                ("Bir sorun olursa bize haber ver.", "If there's any trouble, let us know."),
                ("Seyyar satıcılara göz kulak oluyoruz.", "We're keeping an eye on street vendors."));
            P(Topic.RoleSweeper,
                ("Sokaklar temiz olsun, herkes rahat etsin.", "Clean streets, happy people."),
                ("Çöpü yere atmayalım, değil mi Deniz?", "No littering, right Deniz?"),
                ("Sabahtan beri süpürüyorum, yaprak bitmiyor.", "Sweeping since morning, the leaves never end."),
                ("Temiz sokak, mutlu mahalle!", "Clean street, happy neighborhood!"));
            P(Topic.RoleJogger,
                ("Koşuya devam, nefesim yetmiyor ama!", "Keep running — though I'm out of breath!"),
                ("Bugün beş kilometre hedefim var!", "Five kilometers is today's goal!"),
                ("Sabah koşusu gibisi yok!", "Nothing beats a morning run!"),
                ("Sen de katıl, beraber koşalım!", "Join me, let's run together!"));
            P(Topic.RoleSpectator,
                ("Mahalle şampiyonası çok çekişmeli geçiyor!", "The neighborhood championship is heating up!"),
                ("O ne falsolu vuruştu öyle, helal olsun!", "What a curved shot, nicely done!"),
                ("Maç kızıştı, kaçırma!", "The match is heating up, don't miss it!"),
                ("Hakem yine yanlış çaldı!", "The ref got it wrong again!"),
                ("Bizimkiler bugün çok iyi oynuyor!", "Our team's playing great today!"),
                ("Gol olacak, hissediyorum!", "A goal's coming, I can feel it!"));
            P(Topic.RoleTeaGuest,
                ("Buyur otur komşu, çayın hemen geliyor!", "Have a seat neighbor, your tea is coming right up!"),
                ("Tavşan kanı ince belli çaylar taze!", "Freshly brewed Turkish tea, piping hot!"),
                ("Gel bir çay iç, demi yeni aldı.", "Come have a tea, it just finished steeping."),
                ("Tavla oynamaya var mısın?", "Up for a game of backgammon?"),
                ("Çayın ikincisi daha güzel olur.", "The second glass of tea is always better."),
                ("Bugün sohbet koyu, otur biraz.", "Good conversation today, sit a while."));

            // ── Places ──
            P(Topic.PlaceMarket,
                ("Selman Sokağı'nda simit kokusu harika!", "The fresh simit aroma on Selman Street smells amazing!"),
                ("Bakkalda taze ekmek bitti bitecek!", "The market's almost out of fresh bread!"),
                ("Manav bugün kirazı ucuz vermiş.", "The greengrocer has cheap cherries today."),
                ("Selman Bakkal'a yeni süt gelmiş.", "Fresh milk just came in at Selman Market."),
                ("Bakkal veresiye defterini yine çıkardı.", "The grocer pulled out the tab book again."));
            P(Topic.PlaceBakery,
                ("Taze çıtır simit var, sıcak sıcak!", "Fresh crispy simit right here, hot and warm!"),
                ("Selman Sokağı'nda simit kokusu harika!", "The fresh simit aroma on Selman Street smells amazing!"),
                ("Taş fırının poğaçası efsane!", "The stone oven's pastries are legendary!"),
                ("Simitler yeni çıktı, sıcacık!", "Simits just came out, piping hot!"),
                ("Fırının önünden geçip de almamak olmaz.", "You can't walk past the bakery without buying something."));
            P(Topic.PlaceTeaHouse,
                ("Çay bahçesinde taze dem var, uğra mutlaka!", "Fresh tea is brewing at the tea garden, stop by!"),
                ("Kıraathanede okey masası boş kalmıyor.", "The okey tables at the tea house are always full."),
                ("Çaylar taze, demli demli.", "Fresh tea, nice and strong."),
                ("Burada zaman su gibi akıyor.", "Time just flies in here."));
            P(Topic.PlaceMall,
                ("AVM'de indirim var, kalabalık müthiş!", "Big sale at the mall, it's packed!"),
                ("Sinemada yeni film başlamış.", "A new movie's showing at the cinema."),
                ("Yürüyen merdiven yine bozuk.", "The escalator's broken again."),
                ("Her şey pahalı ama klima güzel.", "Everything's pricey, but the AC is nice."));
            P(Topic.PlacePlaza,
                ("Saat Kulesi yine tam vaktinde çaldı.", "The Clock Tower chimed right on time again."),
                ("Meydanda bugün güvercin çok!", "Lots of pigeons in the plaza today!"),
                ("Burası mahallenin kalbi gibi.", "This place is the heart of the neighborhood."));
            P(Topic.PlaceLake,
                ("Gölet kenarında yürüyüş yaptın mı bugün?", "Have you walked by the lake today?"),
                ("Gölet manzarasında sıcak simit gibisi yok!", "Nothing beats warm simit by the lakeside view!"),
                ("Balık tutan amcalar yine erkenden gelmiş.", "The fishing uncles showed up early again."),
                ("Bu manzara insanın içini açıyor.", "This view really lifts your spirits."),
                ("Ördekleri besledim, çok tatlılar.", "I fed the ducks, they're adorable."));
            P(Topic.PlaceSports,
                ("Spor sahaları bugün çok canlı, maç var!", "The sports courts are packed today, game on!"),
                ("Birazdan 50m yüzme yarışı başlayacak!", "The fifty meter swim race is about to start!"),
                ("Sahada bugün kıran kırana maç var!", "Fierce match on the pitch today!"),
                ("Havuzun suyu tam yüzmelik.", "The pool water's perfect for a swim."),
                ("Pota yine dolu, sıra bekliyoruz.", "The hoop's taken again, we're waiting our turn."));
            P(Topic.PlaceFarm,
                ("Çamtepe Çiftliği'nin taze sütü efsane olmuş!", "The fresh milk from Çamtepe Farm is amazing!"),
                ("Çiftlik kokusu, tam köy havası!", "That farm smell — real village vibes!"),
                ("İnekler bugün huzursuz, yağmur gelecek.", "The cows are restless today, rain's coming."),
                ("Taze yumurta lazımsa çiftlikte var.", "If you need fresh eggs, the farm has them."));
            P(Topic.PlaceGarage,
                ("Usta motoru dinliyor, sesi kötü gelmiş.", "The mechanic's listening to an engine, sounds bad."),
                ("Lastiklerin havası azalmış gibi.", "Your tires look a little low."),
                ("Garajda yağ kokusu hiç eksik olmaz.", "The garage always smells of motor oil."));
            P(Topic.PlacePark,
                ("Çamların gölgesi mis gibi.", "The pine shade here is lovely."),
                ("Banklar dolmuş, herkes dışarıda.", "The benches are full, everyone's outside."),
                ("Çocuklar salıncakta, ortalık şenlik.", "Kids on the swings, what a lively scene."));

            // ── Panel chat extras ──
            P(Topic.ChatGossip,
                ("Duydun mu, muhtar yeni bir proje başlatıyormuş.", "Heard? The muhtar is starting a new project."),
                ("Karşı komşu düğün yapacakmış, hepimiz davetliyiz.", "The neighbors across are having a wedding, we're all invited."),
                ("Kaya Holding yine arsalara göz dikmiş diyorlar.", "They say Kaya Holding is eyeing the land again."),
                ("Sadık Abi kıraathaneyi yeniletmiş, gitmek lazım.", "Sadık renovated the tea house, we should go."),
                ("Usta Hasan'ın çırağı ehliyet almış, mahallede tur atıyor.", "Master Hasan's apprentice got his license, he's cruising the block."));
            P(Topic.ChatAdvice,
                ("Akşamüstü Kadife Sokağı'nda yürü, çok huzurlu.", "Take a walk down Kadife Street at dusk, so peaceful."),
                ("Garajda iş arıyorlarmış, bir sor istersen.", "The garage is hiring, ask if you like."),
                ("Gölette gün batımını izle, pişman olmazsın.", "Watch the sunset at the lake, you won't regret it."),
                ("Acıkırsan Havadis'teki taş fırına git.", "If you're hungry, go to the stone bakery on Havadis."),
                ("Kuzey Plaza AVM'nin üst katı daha sakin, bilmiş ol.", "The top floor of Kuzey Plaza Mall is quieter, FYI."));
            P(Topic.ChatFriend,
                ("Seninle konuşmak hep iyi geliyor Deniz.", "Talking with you always does me good, Deniz."),
                ("Bir gün bize yemeğe gel, sarma yaparız.", "Come over for dinner one day, we'll make sarma."),
                ("Senin gibi bir komşum olduğu için şanslıyım.", "I'm lucky to have a neighbor like you."),
                ("Bir derdin olursa bana gel, tamam mı?", "If you ever have a problem, come to me, okay?"));

            // ── Farewells ──
            P(Topic.Farewell,
                ("Görüşürüz Deniz, kendine iyi bak!", "See you, Deniz, take care!"),
                ("Hadi eyvallah komşu!", "Alright, take it easy neighbor!"),
                ("Yolun açık olsun!", "Safe travels!"),
                ("Kolay gelsin, sonra görüşürüz!", "Good luck, catch you later!"),
                ("Hoşça kal, evdekilere selam!", "Bye now, say hi to everyone at home!"));
            P(Topic.FarewellFriend,
                ("Yine gel ha, bekliyorum!", "Come back soon, I'll be waiting!"),
                ("Seni görmek iyi geldi dostum!", "It was good to see you, my friend!"),
                ("Kendini özletme Deniz!", "Don't be a stranger, Deniz!"));
            P(Topic.FarewellNight,
                ("İyi geceler, tatlı rüyalar!", "Good night, sweet dreams!"),
                ("Geç oldu, eve dikkatli git!", "It's late, get home safe!"));
            P(Topic.FarewellRain,
                ("Şemsiyeni unutma, ıslanma!", "Don't forget your umbrella!"),
                ("Yağmur dinmeden çıkma istersen.", "Maybe wait till the rain lets up."));

            // ── Ambient ──
            P(Topic.AmbRain,
                ("Eyvah yağmur bastırdı, şemsiye de yok!", "Oh no, it started raining and I forgot my umbrella!"),
                ("Çamaşırlar balkonda kaldı, eyvah!", "Oh no, my laundry's still on the balcony!"),
                ("Koşun, sağanak geliyor!", "Run, here comes the downpour!"),
                ("Şu saçağın altına girelim!", "Let's get under that awning!"),
                ("Hava durumu güneşli demişti hani!", "The forecast said sunny, didn't it!"),
                ("Eve kadar sırılsıklam olacağım.", "I'll be soaked by the time I get home."));
            P(Topic.AmbPhone,
                ("Bir mesaj gelmiş, bakalım...", "Got a message, let me check..."),
                ("Hava durumu ne diyor acaba?", "What does the forecast say?"),
                ("Saat kaç olmuş, geç kalmayayım.", "What time is it, can't be late."),
                ("Annem aramış, geri döneyim.", "Mom called, let me call her back."),
                ("Otobüs kaç dakikada gelir acaba?", "How many minutes till the bus, I wonder?"),
                ("Grupta yine bir sürü mesaj birikmiş.", "Tons of messages piled up in the group chat."),
                ("Şarjım bitmek üzere, eyvah!", "My battery's almost dead, ugh!"),
                ("Maçın skoruna bir bakayım.", "Let me check the match score."));
            P(Topic.AmbBumped,
                ("Önüne baksana!!", "Watch where you are going!"),
                ("Hop, önüne baksana komşu!", "Whoa, watch it neighbor!"),
                ("Pardon?! Biraz yavaş ol!", "Excuse me?! Slow down a bit!"),
                ("Az kalsın deviriyordun!", "You nearly knocked me over!"),
                ("Kardeşim acelen ne?", "What's the rush, buddy?"),
                ("Gözünü dört aç biraz!", "Keep your eyes open!"),
                ("Of, ayağıma bastın!", "Ow, you stepped on my foot!"),
                ("Bir pardon da demiyorsun bari!", "Not even a sorry?"));
            P(Topic.AmbHitByProp,
                ("Ah!! Niye eşya fırlatıyorsun kafama?!", "Ow!! Why did you throw that at me?!"),
                ("Ayy! Bu ne biçim şaka?!", "Ouch! What kind of joke is that?!"),
                ("Kafam! Delirdin mi sen?!", "My head! Are you crazy?!"),
                ("Bir daha yaparsan polisi ararım!", "Do that again and I'm calling the police!"));
            P(Topic.AmbPetCat,
                ("Pisi pisi, gel bakalım ne tatlısın sen!", "Here kitty kitty, what a sweet little cat!"),
                ("Minnoş, aç mısın yoksa?", "Hey sweetie, are you hungry?"),
                ("Bu kedi her gün burada, adını Tekir koydum.", "This cat's here every day, I named it Tabby."),
                ("Gel bakalım pamuk, sevdireyim seni.", "Come here, fluffball, let me pet you."));
            P(Topic.AmbWatchSport,
                ("Spor sahaları bugün çok canlı, maç var!", "The sports courts are packed today, game on!"),
                ("Mahalle şampiyonası çok çekişmeli geçiyor!", "The neighborhood championship is heating up!"),
                ("Saha bugün çok heyecanlı, güzel maç!", "Great match going on over there!"),
                ("Şu pasa bak, tam profesyonel!", "Look at that pass, totally pro!"),
                ("Gençler iyi oynuyor maşallah!", "The young ones are playing great!"),
                ("Biraz izleyeyim, maç kızıştı.", "Let me watch a bit, it's getting intense."));
            P(Topic.AmbMissionBeckon,
                ("Deniz! Buraya gel, seni bekliyordum!", "Deniz! Come over here, I was waiting for you!"),
                ("Deniz, iyi ki geldin! Konuşmamız lazım.", "Deniz, glad you're here! We need to talk."),
                ("Hey Deniz! Sana önemli bir şey söyleyeceğim.", "Hey Deniz! I've got something important to tell you."),
                ("Deniz, bir dakika gelir misin?", "Deniz, got a minute? Come here."));
            P(Topic.AmbWalkStart,
                ("Harika, hadi mahalleyi beraber turlayalım!", "Awesome, let's stroll through Çınarlı together!"),
                ("Hadi yürüyelim, yolda sohbet ederiz.", "Let's walk, we can chat on the way."),
                ("Tamam, sana mahalleyi gezdireyim!", "Okay, let me show you around the neighborhood!"));
            P(Topic.AmbWalkEnd,
                ("Çok keyifli yürüyüştü Deniz, görüşürüz!", "Great walk! Catch you later, Deniz!"),
                ("Güzel yürüyüştü, bacaklarım açıldı!", "Nice walk, my legs feel great!"),
                ("Bu tur bana iyi geldi, sağ ol Deniz.", "That stroll did me good, thanks Deniz."));
        }
    }
}
