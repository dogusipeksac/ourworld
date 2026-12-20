using UnityEngine;

namespace OurWorld.World
{
    public enum TennisShotKind
    {
        Flat = 0,
        Topspin = 1,
        Slice = 2,
        Lob = 3,
        DropShot = 4,
        Volley = 5,
        GoldenServe = 6
    }

    public enum TennisTimingQuality
    {
        Late = 0,
        Good = 1,
        Perfect = 2,
        Early = 3
    }

    public enum TennisOpponentStyle
    {
        Baseliner = 0,
        ServeAndVolley = 1
    }

    public enum TennisPointEndReason
    {
        None = 0,
        Ace = 1,
        Winner = 2,
        DoubleFault = 3,
        UnforcedError = 4,
        ForcedError = 5
    }

    /// <summary>
    /// Opponent style &amp; league tier profile for 1v1 Clay Court Tennis (tiers 0..4).
    /// Alternates Baseliner and Serve-and-Volley archetypes so every tier feels tactically distinct.
    /// </summary>
    public readonly struct TennisDifficultyProfile
    {
        public readonly int Tier;
        public readonly string OpponentNameTr;
        public readonly string OpponentNameEn;
        public readonly string TierLabelTr;
        public readonly string TierLabelEn;
        public readonly TennisOpponentStyle Style;
        public readonly float MoveSpeed;
        public readonly float ReactionTime;
        public readonly float FirstServeInRate;
        public readonly float SecondServeInRate;
        public readonly float ServePaceScale;
        public readonly float UnforcedErrorRate;
        public readonly float NetRushChance;
        public readonly float RewardMultiplier;
        public readonly float XpMultiplier;

        public TennisDifficultyProfile(
            int tier,
            string opponentNameTr,
            string opponentNameEn,
            string tierLabelTr,
            string tierLabelEn,
            TennisOpponentStyle style,
            float moveSpeed,
            float reactionTime,
            float firstServeInRate,
            float secondServeInRate,
            float servePaceScale,
            float unforcedErrorRate,
            float netRushChance,
            float rewardMultiplier,
            float xpMultiplier)
        {
            Tier = tier;
            OpponentNameTr = opponentNameTr;
            OpponentNameEn = opponentNameEn;
            TierLabelTr = tierLabelTr;
            TierLabelEn = tierLabelEn;
            Style = style;
            MoveSpeed = moveSpeed;
            ReactionTime = reactionTime;
            FirstServeInRate = firstServeInRate;
            SecondServeInRate = secondServeInRate;
            ServePaceScale = servePaceScale;
            UnforcedErrorRate = unforcedErrorRate;
            NetRushChance = netRushChance;
            RewardMultiplier = rewardMultiplier;
            XpMultiplier = xpMultiplier;
        }

        public static int ComputeEffectiveTier(int leagueTier, int cupStage, int cupsWon)
        {
            int tier = Mathf.Clamp(leagueTier, 0, 2);
            if (cupStage >= 2) tier += 2;
            else if (cupStage == 1) tier += 1;
            else if (cupsWon >= 2 && leagueTier >= 2) tier += 1;
            return Mathf.Clamp(tier, 0, 4);
        }

        public static TennisDifficultyProfile GetProfile(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 4))
            {
                case 0:
                    return new TennisDifficultyProfile(
                        0, "Emre (Çizgi Oyuncusu)", "Emre (Baseliner)", "Acemi Lig", "Rookie League",
                        TennisOpponentStyle.Baseliner,
                        moveSpeed: 3.45f, reactionTime: 0.30f, firstServeInRate: 0.60f, secondServeInRate: 0.86f,
                        servePaceScale: 0.90f, unforcedErrorRate: 0.14f, netRushChance: 0.08f,
                        rewardMultiplier: 1.00f, xpMultiplier: 1.00f);
                case 1:
                    return new TennisDifficultyProfile(
                        1, "Selin (Servis-Vole)", "Selin (Serve & Volley)", "Mahalle Ligi", "District League",
                        TennisOpponentStyle.ServeAndVolley,
                        moveSpeed: 3.95f, reactionTime: 0.25f, firstServeInRate: 0.65f, secondServeInRate: 0.90f,
                        servePaceScale: 1.02f, unforcedErrorRate: 0.11f, netRushChance: 0.68f,
                        rewardMultiplier: 1.24f, xpMultiplier: 1.20f);
                case 2:
                    return new TennisDifficultyProfile(
                        2, "Kaan (Topspin Ustası)", "Kaan (Clay Baseliner)", "Ada Pro Ligi", "Island Pro League",
                        TennisOpponentStyle.Baseliner,
                        moveSpeed: 4.45f, reactionTime: 0.20f, firstServeInRate: 0.68f, secondServeInRate: 0.92f,
                        servePaceScale: 1.10f, unforcedErrorRate: 0.08f, netRushChance: 0.16f,
                        rewardMultiplier: 1.50f, xpMultiplier: 1.40f);
                case 3:
                    return new TennisDifficultyProfile(
                        3, "Defne (File Avcısı)", "Defne (Net Rusher)", "Yarı Final", "Semifinal Elite",
                        TennisOpponentStyle.ServeAndVolley,
                        moveSpeed: 4.85f, reactionTime: 0.16f, firstServeInRate: 0.72f, secondServeInRate: 0.94f,
                        servePaceScale: 1.18f, unforcedErrorRate: 0.06f, netRushChance: 0.78f,
                        rewardMultiplier: 1.82f, xpMultiplier: 1.65f);
                default:
                    return new TennisDifficultyProfile(
                        4, "Bora (Şampiyon)", "Bora (Grand Champion)", "Şampiyonlar Ligi", "Champions League",
                        TennisOpponentStyle.Baseliner,
                        moveSpeed: 5.20f, reactionTime: 0.13f, firstServeInRate: 0.76f, secondServeInRate: 0.95f,
                        servePaceScale: 1.26f, unforcedErrorRate: 0.05f, netRushChance: 0.35f,
                        rewardMultiplier: 2.20f, xpMultiplier: 1.95f);
            }
        }
    }

    /// <summary>
    /// Allocation-free tennis match statistics struct (tracks up to 3 sets inline).
    /// </summary>
    public struct TennisMatchStats
    {
        public int SetsToWin;
        public int GamesPerSet;
        public int SetsPlayed;
        public int PlayerSetsWon;
        public int OpponentSetsWon;

        public bool IsShortMatch =>
            (GamesPerSet > 0 && GamesPerSet < 6)
            || (GamesPerSet == 0 && SetsToWin <= 1 && (PlayerTotalGamesWon + OpponentTotalGamesWon) < 6);

        public int Set0PlayerGames, Set0OppGames;
        public int Set1PlayerGames, Set1OppGames;
        public int Set2PlayerGames, Set2OppGames;

        public int PlayerTotalGamesWon;
        public int OpponentTotalGamesWon;

        public int PlayerAces;
        public int OpponentAces;
        public int PlayerDoubleFaults;
        public int OpponentDoubleFaults;
        public int PlayerFirstServesTotal;
        public int PlayerFirstServesIn;
        public int PlayerWinners;
        public int OpponentWinners;
        public int PlayerUnforcedErrors;
        public int OpponentUnforcedErrors;
        public int TotalPointsPlayed;
        public int TieBreaksPlayed;
        public int LongestRally;
        public float PeakServeKmh;

        public int DifficultyTier;
        public bool PlayerWon;
        public float PlayerRating;
        public int CareerPayoutTl;
        public int CareerXpEarned;

        public float FirstServePercentage =>
            PlayerFirstServesTotal > 0 ? (PlayerFirstServesIn * 100f / PlayerFirstServesTotal) : 0f;

        public void RecordSetScore(int setIndexZeroBased, int pGames, int oGames)
        {
            switch (setIndexZeroBased)
            {
                case 0: Set0PlayerGames = pGames; Set0OppGames = oGames; break;
                case 1: Set1PlayerGames = pGames; Set1OppGames = oGames; break;
                case 2: Set2PlayerGames = pGames; Set2OppGames = oGames; break;
            }
            if (setIndexZeroBased + 1 > SetsPlayed) SetsPlayed = setIndexZeroBased + 1;
        }

        public void GetSetScore(int setIndexZeroBased, out int pGames, out int oGames)
        {
            switch (setIndexZeroBased)
            {
                case 0: pGames = Set0PlayerGames; oGames = Set0OppGames; break;
                case 1: pGames = Set1PlayerGames; oGames = Set1OppGames; break;
                case 2: pGames = Set2PlayerGames; oGames = Set2OppGames; break;
                default: pGames = 0; oGames = 0; break;
            }
        }

        public void RecomputeOutcomeAndRating()
        {
            PlayerWon = PlayerSetsWon > OpponentSetsWon
                        || (PlayerSetsWon == OpponentSetsWon && PlayerTotalGamesWon > OpponentTotalGamesWon);
            float baseRating = PlayerWon ? 6.9f : 5.3f;
            float positive = PlayerAces * 0.34f + PlayerWinners * 0.20f + PlayerSetsWon * 0.55f + PlayerTotalGamesWon * 0.08f;
            float penalty = PlayerDoubleFaults * 0.32f + PlayerUnforcedErrors * 0.18f;
            PlayerRating = Mathf.Clamp(baseRating + positive - penalty, 1.0f, 10.0f);
        }
    }
}
