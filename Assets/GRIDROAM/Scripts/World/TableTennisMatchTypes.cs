using UnityEngine;

namespace OurWorld.World
{
    public enum TableTennisSpinType
    {
        Flat = 0,
        Topspin = 1,
        Backspin = 2,
        SidespinLeft = 3,
        SidespinRight = 4
    }

    public readonly struct TableTennisDifficultyProfile
    {
        public readonly int Tier;
        public readonly string RivalNameTr;
        public readonly string RivalNameEn;
        public readonly float RivalSpeed;
        public readonly float SmashMissThreshold;
        public readonly float NormalMissThreshold;
        public readonly float SpinRate;
        public readonly float UnforcedErrorRate;
        public readonly float RewardMultiplier;
        public readonly float XpMultiplier;

        public TableTennisDifficultyProfile(
            int tier,
            string rivalNameTr,
            string rivalNameEn,
            float rivalSpeed,
            float smashMissThreshold,
            float normalMissThreshold,
            float spinRate,
            float unforcedErrorRate,
            float rewardMultiplier,
            float xpMultiplier)
        {
            Tier = tier;
            RivalNameTr = rivalNameTr;
            RivalNameEn = rivalNameEn;
            RivalSpeed = rivalSpeed;
            SmashMissThreshold = smashMissThreshold;
            NormalMissThreshold = normalMissThreshold;
            SpinRate = spinRate;
            UnforcedErrorRate = unforcedErrorRate;
            RewardMultiplier = rewardMultiplier;
            XpMultiplier = xpMultiplier;
        }

        public static TableTennisDifficultyProfile GetProfile(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 3))
            {
                case 0:
                    return new TableTennisDifficultyProfile(
                        0, "Can (Park Rakibi)", "Can (Park Regular)",
                        rivalSpeed: 1.85f, smashMissThreshold: 0.25f, normalMissThreshold: 0.39f,
                        spinRate: 0.35f, unforcedErrorRate: 0.10f, rewardMultiplier: 1.00f, xpMultiplier: 1.00f);
                case 1:
                    return new TableTennisDifficultyProfile(
                        1, "Mert (Kesme Ustası)", "Mert (Chop Specialist)",
                        rivalSpeed: 2.15f, smashMissThreshold: 0.28f, normalMissThreshold: 0.42f,
                        spinRate: 0.55f, unforcedErrorRate: 0.07f, rewardMultiplier: 1.25f, xpMultiplier: 1.20f);
                case 2:
                    return new TableTennisDifficultyProfile(
                        2, "Ece (Falso & Topspin)", "Ece (Spin Looper)",
                        rivalSpeed: 2.42f, smashMissThreshold: 0.31f, normalMissThreshold: 0.45f,
                        spinRate: 0.72f, unforcedErrorRate: 0.05f, rewardMultiplier: 1.55f, xpMultiplier: 1.45f);
                default:
                    return new TableTennisDifficultyProfile(
                        3, "Usta Kerem (Şampiyon)", "Master Kerem (Champ)",
                        rivalSpeed: 2.68f, smashMissThreshold: 0.34f, normalMissThreshold: 0.47f,
                        spinRate: 0.85f, unforcedErrorRate: 0.03f, rewardMultiplier: 1.90f, xpMultiplier: 1.75f);
            }
        }
    }

    /// <summary>
    /// Allocation-free match statistics for Table Tennis (ITTF 11-point rules).
    /// </summary>
    public struct TableTennisMatchStats
    {
        public int GamesToWin;
        public int PlayerGamesWon;
        public int RivalGamesWon;
        public int FinalPlayerScore;
        public int FinalRivalScore;

        public int PlayerAces;
        public int RivalAces;
        public int PlayerWinners;
        public int RivalWinners;
        public int PlayerUnforcedErrors;
        public int RivalUnforcedErrors;
        public int SpinShotsUsed;
        public int TotalPointsPlayed;
        public int LongestRally;

        public int DifficultyTier;
        public bool PlayerWon;
        public float PlayerRating;
        public int CareerPayoutTl;
        public int CareerXpEarned;

        public void RecomputeOutcomeAndRating()
        {
            PlayerWon = PlayerGamesWon > RivalGamesWon
                        || (PlayerGamesWon == RivalGamesWon && FinalPlayerScore > FinalRivalScore);
            float baseRating = PlayerWon ? 6.8f : 5.4f;
            float positive = PlayerAces * 0.30f + PlayerWinners * 0.22f + SpinShotsUsed * 0.05f + LongestRally * 0.06f;
            float penalty = PlayerUnforcedErrors * 0.20f;
            PlayerRating = Mathf.Clamp(baseRating + positive - penalty, 1.0f, 10.0f);
        }
    }
}
