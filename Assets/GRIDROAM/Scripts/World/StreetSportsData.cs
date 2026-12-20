using System;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public enum StreetMatchRuleSet
    {
        KaleKale = 0,            // First to 5 goals or 60s, flying keeper, no offside
        ThreeCornersPenalty = 1, // "Üç korner bir penaltı" — every 3rd corner awards a penalty kick
        TekKale = 2              // Classic one-goal half-street attack vs defense
    }

    public enum StreetMatchState
    {
        Idle = 0,
        Gathering = 1,
        Ready = 2,
        Playing = 3,
        PenaltyKick = 4,
        Finished = 5
    }

    public enum StreetNpcPersonality
    {
        Competitive = 0,
        Loyal = 1,
        Playful = 2,
        Organizer = 3,
        Energetic = 4,
        Rival = 5,
        Confident = 6,
        Joking = 7
    }

    public enum StreetPickupRefusalReason
    {
        None = 0,
        LateNight = 1,
        QuietHours = 2,
        Raining = 3,
        BallConfiscated = 4,
        NotEnoughPlayers = 5,
        MatchAlreadyActive = 6,
        TournamentAlreadyWonThisWeek = 7
    }

    public struct StreetNeighborProfile
    {
        public string Id;
        public string DisplayName;
        public string NicknameTr;
        public string NicknameEn;
        public int Skill; // 55..90
        public StreetNpcPersonality Personality;
        public Color JerseyTint;
        public bool IsFemale;
        public string InviteTr;
        public string InviteEn;
        public string TrashTalkTr;
        public string TrashTalkEn;
        public string HighFriendTr;
        public string HighFriendEn;
        public string HighRivalTr;
        public string HighRivalEn;
    }

    public struct StreetLeaderboardRow
    {
        public string Id;
        public string Name;
        public bool IsPlayer;
        public int Points;
        public int Wins;
        public int Goals;
        public int Matches;
    }

    public struct StreetMatchSummary
    {
        public StreetMatchRuleSet RuleSet;
        public bool IsTournament;
        public int TournamentRound; // 0 = casual, 1 = semifinal, 2 = final
        public int PlayerTeamScore;
        public int RivalTeamScore;
        public int PlayerGoals;
        public int PenaltiesAwarded;
        public int PayoutTl;
        public int ReputationDelta;
        public int FriendshipGainedTotal;
        public int RivalryGainedTotal;
        public bool Won;
        public bool Draw;
    }

    public static class StreetSportsCatalog
    {
        // Economy caps strictly matching casual street pickup guidelines (40-200 TL)
        public const int MinPickupPayoutTl = 40;
        public const int MaxPickupPayoutTl = 200;
        public const int WindowFineMinTl = 25;
        public const int WindowFineMaxTl = 60;
        public const int BallApologyGestureTl = 20;
        public const float BallConfiscationSeconds = 25f;
        public const int MinNeighborsToStart = 3; // 3 neighbours + player = 2v2
        public const int MaxPooledNeighbors = 6;

        public static readonly string[] DayNamesTr =
        {
            "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar"
        };

        public static readonly string[] DayNamesEn =
        {
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"
        };

        public static readonly StreetNeighborProfile[] Neighbors =
        {
            new StreetNeighborProfile
            {
                Id = "kerem",
                DisplayName = "Kerem",
                NicknameTr = "Füze Kerem",
                NicknameEn = "Rocket Kerem",
                Skill = 78,
                Personality = StreetNpcPersonality.Competitive,
                JerseyTint = new Color(0.84f, 0.20f, 0.18f),
                IsFemale = false,
                InviteTr = "Deniz, akşam oldu! Gel iki tek atalım, takım eksik!",
                InviteEn = "Deniz, it's evening! Come play pickup, we need one more!",
                TrashTalkTr = "Bugün kaleyi deleceğim Deniz, hazırlan!",
                TrashTalkEn = "I'm blasting the net today Deniz, get ready!",
                HighFriendTr = "Kanka seninle aynı takımda yenilmeyiz!",
                HighFriendEn = "With you on my team we're unbeatable, buddy!",
                HighRivalTr = "Geçen maçı şansla aldın Deniz, rövanş vakti!",
                HighRivalEn = "You got lucky last game Deniz, rematch time!"
            },
            new StreetNeighborProfile
            {
                Id = "yusuf",
                DisplayName = "Yusuf",
                NicknameTr = "Duvar Yusuf",
                NicknameEn = "Wall Yusuf",
                Skill = 74,
                Personality = StreetNpcPersonality.Loyal,
                JerseyTint = new Color(0.16f, 0.44f, 0.78f),
                IsFemale = false,
                InviteTr = "Hadi Deniz, saha toplandı. Defansı ben tutarım!",
                InviteEn = "Come on Deniz, the crew is here. I'll hold defense!",
                TrashTalkTr = "Benden kolay kolay geçemezsin!",
                TrashTalkEn = "You won't get past me easily!",
                HighFriendTr = "Arkan sağlam Deniz, sen ileri çık golünü at!",
                HighFriendEn = "I've got your back Deniz, push up and score!",
                HighRivalTr = "Bu sefer sana şut çektirmem!",
                HighRivalEn = "Not letting you take a single shot this time!"
            },
            new StreetNeighborProfile
            {
                Id = "arda",
                DisplayName = "Arda",
                NicknameTr = "Çalım Arda",
                NicknameEn = "Dribble Arda",
                Skill = 82,
                Personality = StreetNpcPersonality.Playful,
                JerseyTint = new Color(0.92f, 0.68f, 0.16f),
                IsFemale = false,
                InviteTr = "Mahalle maçı başlıyor, bacak arası şov var!",
                InviteEn = "Street match starting, nutmeg show incoming!",
                TrashTalkTr = "Bacak arası yemeye hazır mısın?",
                TrashTalkEn = "Ready to get nutmegged?",
                HighFriendTr = "Ver kaç yapalım Deniz, mahalle bizi izlesin!",
                HighFriendEn = "Let's run one-twos Deniz, let the block watch!",
                HighRivalTr = "Bugün seni iki kere yatıracağım!",
                HighRivalEn = "I'm breaking your ankles twice today!"
            },
            new StreetNeighborProfile
            {
                Id = "mert",
                DisplayName = "Mert",
                NicknameTr = "Kaptan Mert",
                NicknameEn = "Captain Mert",
                Skill = 76,
                Personality = StreetNpcPersonality.Organizer,
                JerseyTint = new Color(0.16f, 0.62f, 0.42f),
                IsFemale = false,
                InviteTr = "Deniz gel! Kadroları kurduk, başlama düdüğü sende.",
                InviteEn = "Deniz come over! Teams are picked, ready to kick off.",
                TrashTalkTr = "Kaptan olarak söylüyorum, bu maç bizim!",
                TrashTalkEn = "As captain, this match is ours!",
                HighFriendTr = "Mahalle turnuvasında kadromun ilk ismi sensin!",
                HighFriendEn = "You're my first pick for the weekly tournament!",
                HighRivalTr = "Liderlik koltuğunu sana bırakmam Deniz!",
                HighRivalEn = "I'm not giving up the leaderboard top spot, Deniz!"
            },
            new StreetNeighborProfile
            {
                Id = "efe",
                DisplayName = "Efe",
                NicknameTr = "Koşucu Efe",
                NicknameEn = "Runner Efe",
                Skill = 68,
                Personality = StreetNpcPersonality.Energetic,
                JerseyTint = new Color(0.24f, 0.70f, 0.82f),
                IsFemale = false,
                InviteTr = "Abi gel maç başlıyor, beni de takıma al!",
                InviteEn = "Hey come on, match is starting, pick me for your team!",
                TrashTalkTr = "Yorulmak yok, son dakikaya kadar koşarım!",
                TrashTalkEn = "No getting tired, I'll run till the final whistle!",
                HighFriendTr = "Seninle oynayınca çok şey öğreniyorum abi!",
                HighFriendEn = "I learn so much playing with you!",
                HighRivalTr = "Bu sefer senden daha hızlı koşacağım!",
                HighRivalEn = "I'm gonna outrun you this time!"
            },
            new StreetNeighborProfile
            {
                Id = "baran",
                DisplayName = "Baran",
                NicknameTr = "Sert Baran",
                NicknameEn = "Iron Baran",
                Skill = 85,
                Personality = StreetNpcPersonality.Rival,
                JerseyTint = new Color(0.22f, 0.24f, 0.30f),
                IsFemale = false,
                InviteTr = "Hala kendine güveniyorsan sahaya in Deniz.",
                InviteEn = "If you still think you've got it, step on the pitch Deniz.",
                TrashTalkTr = "Mahallenin kralı benim, görelim bakalım!",
                TrashTalkEn = "I run this pitch, let's see what you've got!",
                HighFriendTr = "Helal olsun Deniz, sahada saygımı kazandın.",
                HighFriendEn = "Respect Deniz, you earned it on the pitch.",
                HighRivalTr = "Sıralamada beni geçemezsin, meydan okuyorum!",
                HighRivalEn = "You won't pass me on the board, challenge accepted!"
            },
            new StreetNeighborProfile
            {
                Id = "selin",
                DisplayName = "Selin",
                NicknameTr = "Şutör Selin",
                NicknameEn = "Striker Selin",
                Skill = 80,
                Personality = StreetNpcPersonality.Confident,
                JerseyTint = new Color(0.76f, 0.24f, 0.50f),
                IsFemale = true,
                InviteTr = "Akşam maçı kuruluyor Deniz, kaçırma!",
                InviteEn = "Evening pickup is forming Deniz, don't miss it!",
                TrashTalkTr = "Sokak maçında kimse beni tutamaz!",
                TrashTalkEn = "Nobody can guard me in street football!",
                HighFriendTr = "Harika paslaşıyoruz Deniz, süper ikiliyiz!",
                HighFriendEn = "Great chemistry Deniz, unstoppable duo!",
                HighRivalTr = "Bakalım bugün kaç gol yiyeceksin!",
                HighRivalEn = "Let's see how many goals you concede today!"
            },
            new StreetNeighborProfile
            {
                Id = "caner",
                DisplayName = "Caner",
                NicknameTr = "Kova Caner",
                NicknameEn = "Keeper Caner",
                Skill = 65,
                Personality = StreetNpcPersonality.Joking,
                JerseyTint = new Color(0.46f, 0.56f, 0.24f),
                IsFemale = false,
                InviteTr = "Üç korner bir penaltı oynuyoruz, gel Deniz!",
                InviteEn = "Playing 3-corners-1-penalty, get over here Deniz!",
                TrashTalkTr = "Bugün kaleyi kapattım, sinek bile geçmez!",
                TrashTalkEn = "Goal is locked down today, not even a fly gets in!",
                HighFriendTr = "Maçtan sonra çaylar benden Deniz!",
                HighFriendEn = "Tea's on me after the match, Deniz!",
                HighRivalTr = "Penaltını kurtaracağım, izle gör!",
                HighRivalEn = "I'm saving your penalty, just watch!"
            }
        };

        public static string GetRuleName(StreetMatchRuleSet rule, bool en)
        {
            switch (rule)
            {
                case StreetMatchRuleSet.ThreeCornersPenalty:
                    return en ? "3 Corners = 1 Penalty" : "Üç Korner Bir Penaltı";
                case StreetMatchRuleSet.TekKale:
                    return en ? "One-Goal (Tek Kale)" : "Tek Kale";
                default:
                    return en ? "Goal-to-Goal (Kale Kale)" : "Kale Kale (5'te Biter)";
            }
        }

        public static string GetDayName(int dayOfWeek, bool en)
        {
            int idx = ((dayOfWeek % 7) + 7) % 7;
            return en ? DayNamesEn[idx] : DayNamesTr[idx];
        }

        public static bool IsWeekendDay(int dayOfWeek)
        {
            int idx = ((dayOfWeek % 7) + 7) % 7;
            return idx == 5 || idx == 6; // Saturday or Sunday
        }

        /// <summary>
        /// Evaluates how many neighbours naturally want to gather at the street pitch right now.
        /// Late night (22:30-07:59) = 0, Rain = 0, Weekday morning/school (08:00-14:59) = 1,
        /// After-school/evening (15:00-22:29) = 4..5, Weekends (10:00-22:29) = 5..6.
        /// </summary>
        public static int ComputeTargetGatherCount(float hour, int dayOfWeek, bool isRaining)
        {
            if (isRaining) return 0;
            if (hour >= 22.5f || hour < 8.0f) return 0;

            bool weekend = IsWeekendDay(dayOfWeek);
            if (weekend)
            {
                if (hour < 10.0f) return 2;
                if (hour >= 15.0f && hour <= 21.5f) return 6;
                return 5;
            }

            // Weekday
            if (hour < 15.0f) return 1; // School / work hours
            if (hour >= 17.0f && hour <= 21.5f) return 5; // Prime evening mahalle hour
            return 4; // After school (15:00-17:00) or late evening (21:30-22:30)
        }

        public static string GetRefusalMessage(StreetPickupRefusalReason reason, bool en, float remainingSeconds = 0f)
        {
            switch (reason)
            {
                case StreetPickupRefusalReason.LateNight:
                    return en
                        ? "Too late for street football! Neighbors are sleeping (available 15:00–22:30, weekends 10:00–22:30)."
                        : "Gece yarısı mahalle maçı olmaz! Komşular uyuyor (15:00–22:30 arası, hafta sonu 10:00–22:30).";
                case StreetPickupRefusalReason.QuietHours:
                    return en
                        ? "Everyone is at school or work right now. Come back after 15:00 or on the weekend!"
                        : "Herkes okulda veya işte. 15:00 sonrası ya da hafta sonu tekrar gel!";
                case StreetPickupRefusalReason.Raining:
                    return en
                        ? "No street games in the rain! The pitch is slippery and neighbors went inside."
                        : "Yağmurda sokak maçı oynanmaz! Yerler kaygan, komşular içeri kaçtı.";
                case StreetPickupRefusalReason.BallConfiscated:
                    int secs = Mathf.Max(1, Mathf.CeilToInt(remainingSeconds));
                    return en
                        ? $"The neighbor is holding the ball! Wait {secs}s or apologize to get it back."
                        : $"Komşu topa el koydu! {secs} sn bekle ya da özür dileyip topu geri al.";
                case StreetPickupRefusalReason.NotEnoughPlayers:
                    return en
                        ? "Not enough neighbors gathered yet (need at least 3)."
                        : "Henüz yeterli komşu toplanmadı (en az 3 kişi gerek).";
                case StreetPickupRefusalReason.MatchAlreadyActive:
                    return en
                        ? "A street pickup match is already underway!"
                        : "Zaten aktif bir mahalle maçı oynanıyor!";
                case StreetPickupRefusalReason.TournamentAlreadyWonThisWeek:
                    return en
                        ? "You already played this week's Mahalle Tournament! Come back next week."
                        : "Bu haftanın Mahalle Turnuvası'nı zaten oynadın! Haftaya tekrar gel.";
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// Calculates a balanced casual street payout strictly clamped to [40, 200] TL.
        /// Reads SportsCareerSimulation sponsor/reputation context lightly without ever exceeding the cap.
        /// </summary>
        public static int ComputePickupPayoutTl(bool won, bool draw, int playerGoals, bool isTournament, int tournamentRound)
        {
            float baseTl;
            if (isTournament)
            {
                if (won && tournamentRound >= 2) baseTl = 185f;
                else if (won) baseTl = 125f;
                else baseTl = 65f;
            }
            else
            {
                baseTl = won ? 115f : (draw ? 75f : 48f);
                baseTl += Mathf.Clamp(playerGoals, 0, 5) * 14f;
            }

            float sponsorScale = Mathf.Lerp(1.0f, 1.12f, Mathf.Clamp01((SportsCareerSimulation.SponsorBonusMultiplier - 1f) / 1.3f));
            float repScale = Mathf.Lerp(1.0f, 1.08f, Mathf.Clamp01((NeighborhoodReputation.GetJobRewardMultiplier() - 1f) / 0.35f));

            int payout = Mathf.RoundToInt(baseTl * sponsorScale * repScale);
            return Mathf.Clamp(payout, MinPickupPayoutTl, MaxPickupPayoutTl);
        }
    }
}
