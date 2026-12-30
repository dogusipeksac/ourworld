using UnityEngine;

namespace OurWorld.World
{
    public enum VolleyballServeType
    {
        Jump = 0,
        Float = 1
    }

    public enum VolleyballMatchPhase
    {
        Serving = 0,
        ServeToss = 1,
        InRally = 2,
        PointPause = 3,
        SetBreak = 4,
        MatchOver = 5
    }

    public enum VolleyballPointReason
    {
        UncoveredBall = 0,
        Kill = 1,
        Ace = 2,
        Block = 3,
        DropTip = 4,
        ServeFault = 5,
        NetFault = 6,
        AntennaFault = 7,
        OutFault = 8,
        FourHitFault = 9,
        Ambient = 10
    }

    public enum VolleyballBlockOutcome
    {
        None = 0,
        StuffBlock = 1,
        SoftTouch = 2,
        Tooled = 3
    }

    /// <summary>
    /// Pure, allocation-free volleyball rules helper:
    /// rally scoring to 25 (win by 2), best of 3 or 5 sets, deciding set to 15 (win by 2),
    /// clockwise 6-position rotation, and net/antenna crossing checks.
    /// </summary>
    public static class VolleyballRules
    {
        public const int RegularSetPoints = 25;
        public const int DecidingSetPoints = 15;
        public const int WinByMargin = 2;
        public const int MaxTeamTouches = 3;
        public const float NetHeightMeters = 2.43f;
        public const float AntennaHalfWidth = 4.25f;

        public static int NormalizeBestOf(int bestOfSets) => bestOfSets >= 5 ? 5 : 3;

        public static int SetsRequiredToWin(int bestOfSets) => (NormalizeBestOf(bestOfSets) / 2) + 1;

        public static bool IsDecidingSet(int setNumber, int bestOfSets) =>
            setNumber >= NormalizeBestOf(bestOfSets);

        public static int GetSetTargetPoints(int setNumber, int bestOfSets) =>
            IsDecidingSet(setNumber, bestOfSets) ? DecidingSetPoints : RegularSetPoints;

        public static bool IsSetWon(int teamScore, int oppScore, int setNumber, int bestOfSets)
        {
            int target = GetSetTargetPoints(setNumber, bestOfSets);
            return teamScore >= target && (teamScore - oppScore) >= WinByMargin;
        }

        public static bool IsMatchWon(int setsWon, int bestOfSets) =>
            setsWon >= SetsRequiredToWin(bestOfSets);

        /// <summary>Advances rotation clockwise through standard volleyball zones 1..6.</summary>
        public static int AdvanceRotation(int currentRotation)
        {
            int cur = Mathf.Clamp(currentRotation, 1, 6);
            return (cur % 6) + 1;
        }

        /// <summary>
        /// Checks whether a ball crossing the net plane (z = 0) commits an antenna fault or net tape fault.
        /// Returns VolleyballPointReason.UncoveredBall when crossing is legal.
        /// </summary>
        public static VolleyballPointReason CheckNetAndAntennaCrossing(float crossX, float crossY)
        {
            if (Mathf.Abs(crossX) >= AntennaHalfWidth)
            {
                return VolleyballPointReason.AntennaFault;
            }
            if (crossY < NetHeightMeters - 0.08f)
            {
                return VolleyballPointReason.NetFault;
            }
            return VolleyballPointReason.UncoveredBall;
        }

        /// <summary>
        /// Serve ace probability when the receiver is within reach.
        /// Keeps aces rare and exciting (~4-7%) so rallies develop naturally.
        /// </summary>
        public static float ComputeServeAceChance(float speedKmh, int defenderTimingQuality)
        {
            float baseAce = Mathf.Clamp(0.036f + (speedKmh - 74f) * 0.0014f, 0.028f, 0.072f);
            if (defenderTimingQuality == 2) return 0f;
            if (defenderTimingQuality == 0) return Mathf.Clamp(baseAce * 1.45f, 0.04f, 0.11f);
            return baseAce;
        }

        /// <summary>
        /// Attack kill probability when the defender reaches the ball.
        /// Models real volleyball's in-system first-ball side-out advantage (receiving team attacking
        /// off serve-receive against a transitioning serving team) vs out-of-system counter-attacks.
        /// </summary>
        public static float ComputeAttackKillChance(
            int rallyCount,
            bool attackerIsReceivingTeam,
            float speedKmh,
            float distRatio01,
            int defenderTimingQuality,
            bool isTip)
        {
            bool firstBall = rallyCount <= 2 && attackerIsReceivingTeam;
            float baseKill = firstBall ? 0.21f : (attackerIsReceivingTeam ? 0.18f : 0.13f);
            if (isTip) baseKill -= 0.02f;
            float fatigue = Mathf.Max(0, rallyCount - 3) * 0.055f;
            float speedFactor = Mathf.Clamp01((speedKmh - 62f) / 50f) * 0.05f;
            float distFactor = Mathf.Clamp01(distRatio01) * 0.05f;
            float timingAdj = defenderTimingQuality == 2 ? -0.05f : (defenderTimingQuality == 0 ? 0.07f : 0f);
            return Mathf.Clamp(baseKill + speedFactor + distFactor + fatigue + timingAdj, 0.05f, 0.76f);
        }

        /// <summary>
        /// Symmetric AI attack error chance (lower on clean in-system first-ball side-out attacks).
        /// </summary>
        public static float ComputeAiAttackErrorChance(in VolleyballDifficultyProfile diff, int rallyCount, bool attackerIsReceivingTeam)
        {
            float mult = (rallyCount <= 2 && attackerIsReceivingTeam) ? 0.45f : (attackerIsReceivingTeam ? 0.56f : 0.70f);
            return Mathf.Clamp(diff.AiAttackErrorRisk * mult, 0.015f, 0.12f);
        }

        /// <summary>
        /// Symmetric net blocker probabilities (stuff block attempt, direct roof-point ratio, soft-block touch).
        /// </summary>
        public static void ComputeBlockerRates(int rallyCount, bool attackerIsReceivingTeam, out float stuffAttemptChance, out float roofPointRatio, out float softBlockChance)
        {
            bool firstBall = rallyCount <= 2 && attackerIsReceivingTeam;
            stuffAttemptChance = firstBall ? 0.14f : (attackerIsReceivingTeam ? 0.19f : 0.22f);
            roofPointRatio = firstBall ? 0.24f : 0.30f;
            softBlockChance = 0.24f;
        }
    }

    /// <summary>
    /// Opponent &amp; league difficulty profile for Volleyball, scaled by league tier &amp; Cup stage (0..4).
    /// Controls AI speed, libero back-row coverage, net blocker reach/height, serve &amp; attack accuracy,
    /// and reward/XP scaling.
    /// </summary>
    public readonly struct VolleyballDifficultyProfile
    {
        public readonly int Tier;
        public readonly string ClubNameTr;
        public readonly string ClubNameEn;
        public readonly string TierLabelTr;
        public readonly string TierLabelEn;
        public readonly float AiBaseSpeed;
        public readonly float LiberoSpeed;
        public readonly float LiberoDigReach;
        public readonly float BlockerSpeed;
        public readonly float BlockerReachX;
        public readonly float BlockerHeightMeters;
        public readonly float AiJumpServeRate;
        public readonly float AiServeFaultRisk;
        public readonly float AiAttackErrorRisk;
        public readonly float AiSpikeSpeedScale;
        public readonly float RewardMultiplier;
        public readonly float XpMultiplier;

        public VolleyballDifficultyProfile(
            int tier,
            string clubNameTr,
            string clubNameEn,
            string tierLabelTr,
            string tierLabelEn,
            float aiBaseSpeed,
            float liberoSpeed,
            float liberoDigReach,
            float blockerSpeed,
            float blockerReachX,
            float blockerHeightMeters,
            float aiJumpServeRate,
            float aiServeFaultRisk,
            float aiAttackErrorRisk,
            float aiSpikeSpeedScale,
            float rewardMultiplier,
            float xpMultiplier)
        {
            Tier = tier;
            ClubNameTr = clubNameTr;
            ClubNameEn = clubNameEn;
            TierLabelTr = tierLabelTr;
            TierLabelEn = tierLabelEn;
            AiBaseSpeed = aiBaseSpeed;
            LiberoSpeed = liberoSpeed;
            LiberoDigReach = liberoDigReach;
            BlockerSpeed = blockerSpeed;
            BlockerReachX = blockerReachX;
            BlockerHeightMeters = blockerHeightMeters;
            AiJumpServeRate = aiJumpServeRate;
            AiServeFaultRisk = aiServeFaultRisk;
            AiAttackErrorRisk = aiAttackErrorRisk;
            AiSpikeSpeedScale = aiSpikeSpeedScale;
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

        public static VolleyballDifficultyProfile GetProfile(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 4))
            {
                case 0:
                    return new VolleyballDifficultyProfile(
                        0, "Sahil File", "Coast Net", "Acemi Lig", "Rookie League",
                        aiBaseSpeed: 3.35f, liberoSpeed: 4.10f, liberoDigReach: 1.62f,
                        blockerSpeed: 2.55f, blockerReachX: 0.72f, blockerHeightMeters: 2.72f,
                        aiJumpServeRate: 0.25f, aiServeFaultRisk: 0.08f, aiAttackErrorRisk: 0.09f,
                        aiSpikeSpeedScale: 0.92f, rewardMultiplier: 1.00f, xpMultiplier: 1.00f);
                case 1:
                    return new VolleyballDifficultyProfile(
                        1, "Çınarlı Kum", "Çınarlı Sand", "Mahalle Ligi", "District League",
                        aiBaseSpeed: 3.70f, liberoSpeed: 4.30f, liberoDigReach: 1.62f,
                        blockerSpeed: 2.95f, blockerReachX: 0.86f, blockerHeightMeters: 2.86f,
                        aiJumpServeRate: 0.42f, aiServeFaultRisk: 0.07f, aiAttackErrorRisk: 0.08f,
                        aiSpikeSpeedScale: 1.00f, rewardMultiplier: 1.22f, xpMultiplier: 1.18f);
                case 2:
                    return new VolleyballDifficultyProfile(
                        2, "Ada Voleybol", "Island Volley", "Ada Pro Ligi", "Island Pro League",
                        aiBaseSpeed: 4.05f, liberoSpeed: 4.70f, liberoDigReach: 1.76f,
                        blockerSpeed: 3.35f, blockerReachX: 1.00f, blockerHeightMeters: 2.98f,
                        aiJumpServeRate: 0.58f, aiServeFaultRisk: 0.06f, aiAttackErrorRisk: 0.07f,
                        aiSpikeSpeedScale: 1.08f, rewardMultiplier: 1.48f, xpMultiplier: 1.38f);
                case 3:
                    return new VolleyballDifficultyProfile(
                        3, "Kuzey Yıldızları", "North Stars", "Yarı Final", "Semifinal Elite",
                        aiBaseSpeed: 4.35f, liberoSpeed: 5.05f, liberoDigReach: 1.90f,
                        blockerSpeed: 3.70f, blockerReachX: 1.12f, blockerHeightMeters: 3.08f,
                        aiJumpServeRate: 0.70f, aiServeFaultRisk: 0.05f, aiAttackErrorRisk: 0.06f,
                        aiSpikeSpeedScale: 1.16f, rewardMultiplier: 1.78f, xpMultiplier: 1.62f);
                default:
                    return new VolleyballDifficultyProfile(
                        4, "Şampiyonlar Altın", "Champions Gold", "Şampiyonlar Kupası", "Champions Cup",
                        aiBaseSpeed: 4.65f, liberoSpeed: 5.40f, liberoDigReach: 2.02f,
                        blockerSpeed: 4.05f, blockerReachX: 1.24f, blockerHeightMeters: 3.18f,
                        aiJumpServeRate: 0.82f, aiServeFaultRisk: 0.04f, aiAttackErrorRisk: 0.05f,
                        aiSpikeSpeedScale: 1.24f, rewardMultiplier: 2.15f, xpMultiplier: 1.90f);
            }
        }
    }

    /// <summary>
    /// Allocation-free volleyball match and per-set statistics struct (supports up to Best of 5 sets).
    /// </summary>
    public struct VolleyballMatchStats
    {
        public int BestOfSets;
        public int SetsPlayed;
        public int TealSetsWon;
        public int BurgundySetsWon;

        // Up to 5 set scores stored inline (zero heap allocation)
        public int Set0Teal, Set0Burgundy;
        public int Set1Teal, Set1Burgundy;
        public int Set2Teal, Set2Burgundy;
        public int Set3Teal, Set3Burgundy;
        public int Set4Teal, Set4Burgundy;

        // Player individual stats
        public int PlayerAces;
        public int PlayerKills;
        public int PlayerBlocks;
        public int PlayerDigs;
        public int PlayerErrors;

        // Team totals
        public int TealAces;
        public int TealKills;
        public int TealBlocks;
        public int TealDigs;
        public int TealErrors;

        public int BurgundyAces;
        public int BurgundyKills;
        public int BurgundyBlocks;
        public int BurgundyDigs;
        public int BurgundyErrors;

        // Rules & match flow counters
        public int TotalRallies;
        public int TotalRallyShots;
        public int LongestRally;
        public int TealSideOutAttempts;
        public int TealSideOutWins;
        public int BurgundySideOutAttempts;
        public int BurgundySideOutWins;
        public int TotalRotations;
        public int TealRotations;
        public int BurgundyRotations;
        public int MaxTouchesInPlay;
        public int FourHitViolations;
        public int NetFaults;
        public int AntennaFaults;
        public int ServeFaults;
        public int OutFaults;
        public int JumpServesUsed;
        public int FloatServesUsed;
        public int SoftBlocks;
        public int LiberoDigs;
        public float PeakSpeedKmh;

        public int DifficultyTier;
        public bool PlayerWon;
        public float PlayerRating;
        public int CareerPayoutTl;
        public int CareerXpEarned;

        public void RecordSetScore(int setIndexZeroBased, int tealPts, int burgundyPts)
        {
            switch (setIndexZeroBased)
            {
                case 0: Set0Teal = tealPts; Set0Burgundy = burgundyPts; break;
                case 1: Set1Teal = tealPts; Set1Burgundy = burgundyPts; break;
                case 2: Set2Teal = tealPts; Set2Burgundy = burgundyPts; break;
                case 3: Set3Teal = tealPts; Set3Burgundy = burgundyPts; break;
                case 4: Set4Teal = tealPts; Set4Burgundy = burgundyPts; break;
            }
            if (setIndexZeroBased + 1 > SetsPlayed) SetsPlayed = setIndexZeroBased + 1;
        }

        public void GetSetScore(int setIndexZeroBased, out int tealPts, out int burgundyPts)
        {
            switch (setIndexZeroBased)
            {
                case 0: tealPts = Set0Teal; burgundyPts = Set0Burgundy; break;
                case 1: tealPts = Set1Teal; burgundyPts = Set1Burgundy; break;
                case 2: tealPts = Set2Teal; burgundyPts = Set2Burgundy; break;
                case 3: tealPts = Set3Teal; burgundyPts = Set3Burgundy; break;
                case 4: tealPts = Set4Teal; burgundyPts = Set4Burgundy; break;
                default: tealPts = 0; burgundyPts = 0; break;
            }
        }

        public void RecomputeOutcomeAndRating()
        {
            PlayerWon = TealSetsWon > BurgundySetsWon;
            float baseRating = PlayerWon ? 6.8f : 5.4f;
            float positive = PlayerKills * 0.22f + PlayerAces * 0.35f + PlayerBlocks * 0.38f + PlayerDigs * 0.14f
                           + (TealSetsWon - BurgundySetsWon) * 0.35f;
            float penalty = PlayerErrors * 0.24f;
            PlayerRating = Mathf.Clamp(baseRating + positive - penalty, 1.0f, 10.0f);
        }
    }
}
