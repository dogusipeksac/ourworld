using UnityEngine;

namespace OurWorld.World
{
    public enum BasketballMatchPhase
    {
        TipOff = 0,
        InPlay = 1,
        PassFlight = 2,
        ShotFlight = 3,
        Rebound = 4,
        Inbound = 5,
        FreeThrow = 6,
        QuarterBreak = 7,
        FullTime = 8
    }

    public enum BasketballAiIntent
    {
        SpacePerimeter = 0,
        CutToBasket = 1,
        SetScreen = 2,
        RollAfterScreen = 3,
        GuardMan = 4,
        CloseOutShooter = 5,
        CrashRebound = 6
    }

    public enum BasketballReleaseQuality
    {
        Early = 0,
        Good = 1,
        Green = 2,
        Late = 3,
        Overcharged = 4
    }

    /// <summary>
    /// Opponent &amp; league difficulty profile for 2v2 Basketball, scaled by basketball league tier &amp; Cup stage.
    /// </summary>
    public readonly struct BasketballDifficultyProfile
    {
        public readonly int Tier;
        public readonly string ClubNameTr;
        public readonly string ClubNameEn;
        public readonly string TierLabelTr;
        public readonly string TierLabelEn;
        public readonly float AiMoveSpeed;
        public readonly float AiDecisionMinSec;
        public readonly float AiDecisionMaxSec;
        public readonly float AiTwoPtSkill;
        public readonly float AiThreePtSkill;
        public readonly float AiFreeThrowPct;
        public readonly float AiDefenseTightness;
        public readonly float AiStealAggression;
        public readonly float AiReboundSkill;
        public readonly float RewardMultiplier;
        public readonly float XpMultiplier;

        public BasketballDifficultyProfile(
            int tier,
            string clubNameTr,
            string clubNameEn,
            string tierLabelTr,
            string tierLabelEn,
            float aiMoveSpeed,
            float aiDecisionMinSec,
            float aiDecisionMaxSec,
            float aiTwoPtSkill,
            float aiThreePtSkill,
            float aiFreeThrowPct,
            float aiDefenseTightness,
            float aiStealAggression,
            float aiReboundSkill,
            float rewardMultiplier,
            float xpMultiplier)
        {
            Tier = tier;
            ClubNameTr = clubNameTr;
            ClubNameEn = clubNameEn;
            TierLabelTr = tierLabelTr;
            TierLabelEn = tierLabelEn;
            AiMoveSpeed = aiMoveSpeed;
            AiDecisionMinSec = aiDecisionMinSec;
            AiDecisionMaxSec = aiDecisionMaxSec;
            AiTwoPtSkill = aiTwoPtSkill;
            AiThreePtSkill = aiThreePtSkill;
            AiFreeThrowPct = aiFreeThrowPct;
            AiDefenseTightness = aiDefenseTightness;
            AiStealAggression = aiStealAggression;
            AiReboundSkill = aiReboundSkill;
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

        public static BasketballDifficultyProfile GetProfile(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 4))
            {
                case 0:
                    return new BasketballDifficultyProfile(
                        0, "Sahil Potası", "Coast Hoops", "Acemi Lig", "Rookie League",
                        aiMoveSpeed: 3.10f, aiDecisionMinSec: 1.45f, aiDecisionMaxSec: 2.30f,
                        aiTwoPtSkill: 0.46f, aiThreePtSkill: 0.30f, aiFreeThrowPct: 0.68f,
                        aiDefenseTightness: 0.42f, aiStealAggression: 0.14f, aiReboundSkill: 0.44f,
                        rewardMultiplier: 1.00f, xpMultiplier: 1.00f);
                case 1:
                    return new BasketballDifficultyProfile(
                        1, "Hamidiye 3x3", "Hamidiye Ballers", "Mahalle Ligi", "District League",
                        aiMoveSpeed: 3.45f, aiDecisionMinSec: 1.15f, aiDecisionMaxSec: 1.95f,
                        aiTwoPtSkill: 0.52f, aiThreePtSkill: 0.35f, aiFreeThrowPct: 0.74f,
                        aiDefenseTightness: 0.58f, aiStealAggression: 0.20f, aiReboundSkill: 0.54f,
                        rewardMultiplier: 1.22f, xpMultiplier: 1.15f);
                case 2:
                    return new BasketballDifficultyProfile(
                        2, "Kuzeyyaka Basket", "Kuzeyyaka BC", "Ada Pro Ligi", "Island Pro League",
                        aiMoveSpeed: 3.80f, aiDecisionMinSec: 0.95f, aiDecisionMaxSec: 1.65f,
                        aiTwoPtSkill: 0.58f, aiThreePtSkill: 0.40f, aiFreeThrowPct: 0.79f,
                        aiDefenseTightness: 0.72f, aiStealAggression: 0.26f, aiReboundSkill: 0.64f,
                        rewardMultiplier: 1.45f, xpMultiplier: 1.35f);
                case 3:
                    return new BasketballDifficultyProfile(
                        3, "Boğaz Kartalları", "Bosphorus Eagles", "Kupa Yarı Finali", "Cup Semifinal",
                        aiMoveSpeed: 4.10f, aiDecisionMinSec: 0.80f, aiDecisionMaxSec: 1.40f,
                        aiTwoPtSkill: 0.63f, aiThreePtSkill: 0.44f, aiFreeThrowPct: 0.83f,
                        aiDefenseTightness: 0.84f, aiStealAggression: 0.32f, aiReboundSkill: 0.74f,
                        rewardMultiplier: 1.72f, xpMultiplier: 1.55f);
                default:
                    return new BasketballDifficultyProfile(
                        4, "Anadolu Şampiyonları", "Anatolia Champs", "Şampiyonlar Finali", "Champions Final",
                        aiMoveSpeed: 4.35f, aiDecisionMinSec: 0.68f, aiDecisionMaxSec: 1.20f,
                        aiTwoPtSkill: 0.68f, aiThreePtSkill: 0.48f, aiFreeThrowPct: 0.87f,
                        aiDefenseTightness: 0.94f, aiStealAggression: 0.38f, aiReboundSkill: 0.82f,
                        rewardMultiplier: 2.00f, xpMultiplier: 1.80f);
            }
        }
    }

    /// <summary>
    /// Per-player box score line (4 slots: Gold[0]=Player, Gold[1]=Teammate, Navy[0], Navy[1]).
    /// Points is always exact: 2*TwoPm + 3*ThreePm + Ftm.
    /// </summary>
    public struct BasketballPlayerLine
    {
        public int TwoPm;
        public int TwoPa;
        public int ThreePm;
        public int ThreePa;
        public int Ftm;
        public int Fta;
        public int OffRebounds;
        public int DefRebounds;
        public int Assists;
        public int Steals;
        public int Fouls;
        public int Turnovers;

        public int Fgm => TwoPm + ThreePm;
        public int Fga => TwoPa + ThreePa;
        public int Points => TwoPm * 2 + ThreePm * 3 + Ftm;
        public int Rebounds => OffRebounds + DefRebounds;

        public int FgPct => Fga > 0 ? Mathf.Clamp(Mathf.RoundToInt((Fgm * 100f) / Fga), 0, 100) : 0;
        public int ThreePct => ThreePa > 0 ? Mathf.Clamp(Mathf.RoundToInt((ThreePm * 100f) / ThreePa), 0, 100) : 0;
        public int FtPct => Fta > 0 ? Mathf.Clamp(Mathf.RoundToInt((Ftm * 100f) / Fta), 0, 100) : 0;

        /// <summary>
        /// Standard NBA/FIBA Efficiency (EFF):
        /// PTS + REB + AST + STL - MissedFG - MissedFT - TO - 0.5*PF
        /// </summary>
        public float Efficiency =>
            Points + Rebounds + Assists + Steals
            - (Fga - Fgm) - (Fta - Ftm) - Turnovers - Fouls * 0.5f;
    }

    /// <summary>
    /// Complete basketball match box score &amp; game summary snapshot.
    /// Guarantees GoldScore == GoldPlayer.Points + GoldMate.Points and NavyScore == Navy0.Points + Navy1.Points.
    /// </summary>
    public struct BasketballBoxScore
    {
        public int DifficultyTier;
        public bool PlayerWon;
        public int QuartersPlayed; // 4 for regulation, 5+ if OT

        public int GoldScore;
        public int NavyScore;

        public BasketballPlayerLine PlayerLine;
        public BasketballPlayerLine GoldMateLine;
        public BasketballPlayerLine Navy0Line;
        public BasketballPlayerLine Navy1Line;

        public int GoldShotClockViolations;
        public int NavyShotClockViolations;
        public int ShotClockResets;
        public int ShootingFoulsCalled;
        public int ReachInFoulsCalled;
        public int ScreenSwitches;
        public int GreenReleases;

        public float PlayerEfficiency;
        public float PlayerRating; // 1.0 - 10.0
        public int CareerPayoutTl;
        public int CareerXpEarned;

        // Team aggregates
        public int GoldFgm => PlayerLine.Fgm + GoldMateLine.Fgm;
        public int GoldFga => PlayerLine.Fga + GoldMateLine.Fga;
        public int Gold3pm => PlayerLine.ThreePm + GoldMateLine.ThreePm;
        public int Gold3pa => PlayerLine.ThreePa + GoldMateLine.ThreePa;
        public int GoldFtm => PlayerLine.Ftm + GoldMateLine.Ftm;
        public int GoldFta => PlayerLine.Fta + GoldMateLine.Fta;
        public int GoldOffReb => PlayerLine.OffRebounds + GoldMateLine.OffRebounds;
        public int GoldDefReb => PlayerLine.DefRebounds + GoldMateLine.DefRebounds;
        public int GoldRebounds => GoldOffReb + GoldDefReb;
        public int GoldAssists => PlayerLine.Assists + GoldMateLine.Assists;
        public int GoldSteals => PlayerLine.Steals + GoldMateLine.Steals;
        public int GoldFouls => PlayerLine.Fouls + GoldMateLine.Fouls;
        public int GoldBoxPoints => PlayerLine.Points + GoldMateLine.Points;

        public int NavyFgm => Navy0Line.Fgm + Navy1Line.Fgm;
        public int NavyFga => Navy0Line.Fga + Navy1Line.Fga;
        public int Navy3pm => Navy0Line.ThreePm + Navy1Line.ThreePm;
        public int Navy3pa => Navy0Line.ThreePa + Navy1Line.ThreePa;
        public int NavyFtm => Navy0Line.Ftm + Navy1Line.Ftm;
        public int NavyFta => Navy0Line.Fta + Navy1Line.Fta;
        public int NavyOffReb => Navy0Line.OffRebounds + Navy1Line.OffRebounds;
        public int NavyDefReb => Navy0Line.DefRebounds + Navy1Line.DefRebounds;
        public int NavyRebounds => NavyOffReb + NavyDefReb;
        public int NavyAssists => Navy0Line.Assists + Navy1Line.Assists;
        public int NavySteals => Navy0Line.Steals + Navy1Line.Steals;
        public int NavyFouls => Navy0Line.Fouls + Navy1Line.Fouls;
        public int NavyBoxPoints => Navy0Line.Points + Navy1Line.Points;

        public int TotalRebounds => GoldRebounds + NavyRebounds;
        public int TotalFreeThrowAttempts => GoldFta + NavyFta;
        public int TotalShotClockViolations => GoldShotClockViolations + NavyShotClockViolations;

        public int GoldFgPct => GoldFga > 0 ? Mathf.Clamp(Mathf.RoundToInt((GoldFgm * 100f) / GoldFga), 0, 100) : 0;
        public int Gold3pPct => Gold3pa > 0 ? Mathf.Clamp(Mathf.RoundToInt((Gold3pm * 100f) / Gold3pa), 0, 100) : 0;
        public int NavyFgPct => NavyFga > 0 ? Mathf.Clamp(Mathf.RoundToInt((NavyFgm * 100f) / NavyFga), 0, 100) : 0;
        public int Navy3pPct => Navy3pa > 0 ? Mathf.Clamp(Mathf.RoundToInt((Navy3pm * 100f) / Navy3pa), 0, 100) : 0;

        public void RecomputeOutcomeAndEfficiency()
        {
            GoldScore = GoldBoxPoints;
            NavyScore = NavyBoxPoints;
            PlayerWon = GoldScore > NavyScore;

            PlayerEfficiency = Mathf.Round(PlayerLine.Efficiency * 10f) * 0.1f;

            // Map EFF + win/margin + shooting quality into a familiar 1.0–10.0 match rating
            float rating = 5.6f;
            rating += PlayerWon ? 1.1f : -0.55f;
            rating += Mathf.Clamp(PlayerEfficiency * 0.16f, -1.8f, 3.2f);
            rating += Mathf.Clamp((GoldScore - NavyScore) * 0.06f, -0.6f, 0.7f);
            rating += Mathf.Min(GreenReleases * 0.15f, 0.6f);
            PlayerRating = Mathf.Clamp(Mathf.Round(rating * 10f) * 0.1f, 1.0f, 10.0f);
        }
    }
}
