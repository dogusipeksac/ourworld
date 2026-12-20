using UnityEngine;

namespace OurWorld.World
{
    public enum FootballRole
    {
        Goalkeeper = 0,
        Defender = 1,
        Midfielder = 2,
        Forward = 3
    }

    public enum FootballAiIntent
    {
        HoldShape = 0,
        PressCarrier = 1,
        CoverSpace = 2,
        MakeRun = 3,
        SupportPass = 4,
        TrackLooseBall = 5,
        RestartPosition = 6
    }

    public enum FootballMatchPhase
    {
        KickOff = 0,
        InPlay = 1,
        GoalCelebration = 2,
        ThrowIn = 3,
        GoalKick = 4,
        CornerKick = 5,
        FreeKick = 6,
        HalfTime = 7,
        FullTime = 8
    }

    public enum FootballMatchOutcome
    {
        Loss = 0,
        Draw = 1,
        Win = 2
    }

    /// <summary>
    /// Difficulty profile for opponent teams, linked to the player's league tier and Kuzeyyaka Cup stage.
    /// </summary>
    public readonly struct FootballDifficultyProfile
    {
        public readonly int Tier;
        public readonly string ClubNameTr;
        public readonly string ClubNameEn;
        public readonly string TierLabelTr;
        public readonly string TierLabelEn;
        public readonly float AiMoveSpeed;
        public readonly float AiSprintBonus;
        public readonly float AiDecisionMinSec;
        public readonly float AiDecisionMaxSec;
        public readonly float AiPassErrorMeters;
        public readonly float AiShotSpeed;
        public readonly float AiShotErrorMeters;
        public readonly float AiTackleRadius;
        public readonly float AiPressAggression;
        public readonly float GkMoveSpeed;
        public readonly float GkReactionDelaySec;
        public readonly float GkDiveReach;
        public readonly float GkSaveReach;
        public readonly float RewardMultiplier;
        public readonly float XpMultiplier;

        public FootballDifficultyProfile(
            int tier,
            string clubNameTr,
            string clubNameEn,
            string tierLabelTr,
            string tierLabelEn,
            float aiMoveSpeed,
            float aiSprintBonus,
            float aiDecisionMinSec,
            float aiDecisionMaxSec,
            float aiPassErrorMeters,
            float aiShotSpeed,
            float aiShotErrorMeters,
            float aiTackleRadius,
            float aiPressAggression,
            float gkMoveSpeed,
            float gkReactionDelaySec,
            float gkDiveReach,
            float gkSaveReach,
            float rewardMultiplier,
            float xpMultiplier)
        {
            Tier = tier;
            ClubNameTr = clubNameTr;
            ClubNameEn = clubNameEn;
            TierLabelTr = tierLabelTr;
            TierLabelEn = tierLabelEn;
            AiMoveSpeed = aiMoveSpeed;
            AiSprintBonus = aiSprintBonus;
            AiDecisionMinSec = aiDecisionMinSec;
            AiDecisionMaxSec = aiDecisionMaxSec;
            AiPassErrorMeters = aiPassErrorMeters;
            AiShotSpeed = aiShotSpeed;
            AiShotErrorMeters = aiShotErrorMeters;
            AiTackleRadius = aiTackleRadius;
            AiPressAggression = aiPressAggression;
            GkMoveSpeed = gkMoveSpeed;
            GkReactionDelaySec = gkReactionDelaySec;
            GkDiveReach = gkDiveReach;
            GkSaveReach = gkSaveReach;
            RewardMultiplier = rewardMultiplier;
            XpMultiplier = xpMultiplier;
        }

        public static int ComputeEffectiveTier(int leagueTier, int cupStage, int cupsWon)
        {
            // League tier 0..2 forms the base; Cup Semifinal/Final and repeated cups push into Tiers 3 and 4.
            int tier = Mathf.Clamp(leagueTier, 0, 2);
            if (cupStage >= 2) tier += 2;
            else if (cupStage == 1) tier += 1;
            else if (cupsWon >= 2 && leagueTier >= 2) tier += 1;
            return Mathf.Clamp(tier, 0, 4);
        }

        public static FootballDifficultyProfile GetProfile(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 4))
            {
                case 0:
                    return new FootballDifficultyProfile(
                        0, "Mahalle Karması", "Street XI", "Acemi Lig", "Rookie League",
                        aiMoveSpeed: 3.15f, aiSprintBonus: 0.55f,
                        aiDecisionMinSec: 1.25f, aiDecisionMaxSec: 1.90f,
                        aiPassErrorMeters: 1.05f, aiShotSpeed: 12.2f, aiShotErrorMeters: 0.72f,
                        aiTackleRadius: 0.86f, aiPressAggression: 0.45f,
                        gkMoveSpeed: 2.65f, gkReactionDelaySec: 0.28f, gkDiveReach: 1.15f, gkSaveReach: 0.70f,
                        rewardMultiplier: 1.00f, xpMultiplier: 1.00f);
                case 1:
                    return new FootballDifficultyProfile(
                        1, "Çınarlı Gençlik", "Cinarli Youth", "Mahalle Ligi", "District League",
                        aiMoveSpeed: 3.55f, aiSprintBonus: 0.75f,
                        aiDecisionMinSec: 1.00f, aiDecisionMaxSec: 1.55f,
                        aiPassErrorMeters: 0.82f, aiShotSpeed: 13.4f, aiShotErrorMeters: 0.56f,
                        aiTackleRadius: 0.92f, aiPressAggression: 0.62f,
                        gkMoveSpeed: 3.00f, gkReactionDelaySec: 0.23f, gkDiveReach: 1.35f, gkSaveReach: 0.78f,
                        rewardMultiplier: 1.20f, xpMultiplier: 1.15f);
                case 2:
                    return new FootballDifficultyProfile(
                        2, "Kuzeyyaka SK", "Kuzeyyaka FC", "Ada Pro Ligi", "Island Pro League",
                        aiMoveSpeed: 3.92f, aiSprintBonus: 0.95f,
                        aiDecisionMinSec: 0.82f, aiDecisionMaxSec: 1.30f,
                        aiPassErrorMeters: 0.62f, aiShotSpeed: 14.6f, aiShotErrorMeters: 0.44f,
                        aiTackleRadius: 0.98f, aiPressAggression: 0.76f,
                        gkMoveSpeed: 3.35f, gkReactionDelaySec: 0.19f, gkDiveReach: 1.52f, gkSaveReach: 0.86f,
                        rewardMultiplier: 1.45f, xpMultiplier: 1.35f);
                case 3:
                    return new FootballDifficultyProfile(
                        3, "Boğaz Yıldızları", "Bosphorus Stars", "Kupa Yarı Finali", "Cup Semifinal",
                        aiMoveSpeed: 4.22f, aiSprintBonus: 1.12f,
                        aiDecisionMinSec: 0.68f, aiDecisionMaxSec: 1.12f,
                        aiPassErrorMeters: 0.46f, aiShotSpeed: 15.8f, aiShotErrorMeters: 0.34f,
                        aiTackleRadius: 1.04f, aiPressAggression: 0.88f,
                        gkMoveSpeed: 3.65f, gkReactionDelaySec: 0.16f, gkDiveReach: 1.68f, gkSaveReach: 0.92f,
                        rewardMultiplier: 1.70f, xpMultiplier: 1.55f);
                default:
                    return new FootballDifficultyProfile(
                        4, "Atlas United", "Atlas United", "Şampiyonlar Finali", "Champions Final",
                        aiMoveSpeed: 4.50f, aiSprintBonus: 1.28f,
                        aiDecisionMinSec: 0.56f, aiDecisionMaxSec: 0.95f,
                        aiPassErrorMeters: 0.34f, aiShotSpeed: 16.9f, aiShotErrorMeters: 0.26f,
                        aiTackleRadius: 1.08f, aiPressAggression: 0.96f,
                        gkMoveSpeed: 3.95f, gkReactionDelaySec: 0.14f, gkDiveReach: 1.82f, gkSaveReach: 0.96f,
                        rewardMultiplier: 2.00f, xpMultiplier: 1.80f);
            }
        }
    }

    /// <summary>
    /// Complete match statistics snapshot for HUD, full-time summary screen, career payout and automated tests.
    /// </summary>
    public struct FootballMatchStats
    {
        public int RedScore;
        public int BlueScore;
        public int DifficultyTier;
        public FootballMatchOutcome Outcome;

        public float RedPossessionSeconds;
        public float BluePossessionSeconds;

        public int RedShots;
        public int RedShotsOnTarget;
        public int BlueShots;
        public int BlueShotsOnTarget;

        public int RedPassesAttempted;
        public int RedPassesCompleted;
        public int BluePassesAttempted;
        public int BluePassesCompleted;

        public int PlayerGoals;
        public int PlayerAssists;
        public int PlayerShots;
        public int PlayerShotsOnTarget;
        public int PlayerPassesAttempted;
        public int PlayerPassesCompleted;
        public int PlayerTacklesWon;
        public int PlayerFoulsCommitted;
        public int PlayerYellowCards;
        public int PlayerRedCards;

        public int BlueFoulsCommitted;
        public int BlueYellowCards;
        public int BlueRedCards;

        public int ThrowIns;
        public int Corners;
        public int GoalKicks;
        public int FreeKicks;

        public float PeakShotKmh;
        public float PeakSpeedKmh;
        public float PlayerRating;
        public int CareerPayoutTl;
        public int CareerXpEarned;

        public int RedPossessionPct
        {
            get
            {
                float total = RedPossessionSeconds + BluePossessionSeconds;
                if (total <= 0.01f) return 50;
                return Mathf.Clamp(Mathf.RoundToInt((RedPossessionSeconds / total) * 100f), 0, 100);
            }
        }

        public int BluePossessionPct => 100 - RedPossessionPct;

        public int RedPassAccuracyPct => RedPassesAttempted > 0
            ? Mathf.Clamp(Mathf.RoundToInt((RedPassesCompleted * 100f) / RedPassesAttempted), 0, 100)
            : 0;

        public int BluePassAccuracyPct => BluePassesAttempted > 0
            ? Mathf.Clamp(Mathf.RoundToInt((BluePassesCompleted * 100f) / BluePassesAttempted), 0, 100)
            : 0;

        public int PlayerPassAccuracyPct => PlayerPassesAttempted > 0
            ? Mathf.Clamp(Mathf.RoundToInt((PlayerPassesCompleted * 100f) / PlayerPassesAttempted), 0, 100)
            : 0;

        public int TotalRestarts => ThrowIns + Corners + GoalKicks + FreeKicks;

        public void RecomputeOutcomeAndRating()
        {
            Outcome = RedScore > BlueScore
                ? FootballMatchOutcome.Win
                : (RedScore == BlueScore ? FootballMatchOutcome.Draw : FootballMatchOutcome.Loss);

            float rating = 6.0f;
            if (Outcome == FootballMatchOutcome.Win) rating += 1.0f;
            else if (Outcome == FootballMatchOutcome.Draw) rating += 0.35f;
            else rating -= 0.65f;

            rating += Mathf.Min(PlayerGoals * 0.95f, 2.85f);
            rating += Mathf.Min(PlayerAssists * 0.55f, 1.10f);
            rating += Mathf.Min(PlayerShotsOnTarget * 0.18f, 0.72f);
            rating += Mathf.Min(PlayerTacklesWon * 0.28f, 1.12f);

            if (PlayerPassesAttempted >= 2)
            {
                float passRatio = (float)PlayerPassesCompleted / PlayerPassesAttempted;
                rating += (passRatio - 0.55f) * 1.10f;
            }

            // Possession contribution
            rating += ((RedPossessionPct - 50f) / 50f) * 0.45f;

            // Discipline penalties
            rating -= PlayerFoulsCommitted * 0.25f;
            rating -= PlayerYellowCards * 0.45f;
            rating -= PlayerRedCards * 1.40f;

            // Goal difference nudge
            rating += Mathf.Clamp((RedScore - BlueScore) * 0.15f, -0.75f, 0.75f);

            PlayerRating = Mathf.Clamp(Mathf.Round(rating * 10f) * 0.1f, 1.0f, 10.0f);
        }
    }
}
