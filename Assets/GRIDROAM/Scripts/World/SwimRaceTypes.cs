using UnityEngine;

namespace OurWorld.World
{
    public enum SwimEventType
    {
        Freestyle50m = 0,
        Freestyle100m = 1,
        Freestyle200m = 2,
        Breaststroke50m = 3
    }

    public readonly struct SwimEventSpec
    {
        public readonly SwimEventType Type;
        public readonly int DistanceMeters;
        public readonly int TotalLaps; // 12.5m per short-pool lap
        public readonly bool ForcedBreaststroke;
        public readonly float RewardMultiplier;
        public readonly float XpMultiplier;
        public readonly string NameTr;
        public readonly string NameEn;

        public SwimEventSpec(
            SwimEventType type,
            int distanceMeters,
            int totalLaps,
            bool forcedBreaststroke,
            float rewardMultiplier,
            float xpMultiplier,
            string nameTr,
            string nameEn)
        {
            Type = type;
            DistanceMeters = distanceMeters;
            TotalLaps = totalLaps;
            ForcedBreaststroke = forcedBreaststroke;
            RewardMultiplier = rewardMultiplier;
            XpMultiplier = xpMultiplier;
            NameTr = nameTr;
            NameEn = nameEn;
        }

        public static SwimEventSpec Get(SwimEventType type)
        {
            switch (type)
            {
                case SwimEventType.Freestyle100m:
                    return new SwimEventSpec(type, 100, 8, false, 1.35f, 1.35f, "100m Serbest Stil", "100m Freestyle");
                case SwimEventType.Freestyle200m:
                    return new SwimEventSpec(type, 200, 16, false, 1.85f, 1.80f, "200m Serbest Stil", "200m Freestyle");
                case SwimEventType.Breaststroke50m:
                    return new SwimEventSpec(type, 50, 4, true, 1.15f, 1.15f, "50m Kurbağalama", "50m Breaststroke");
                default:
                    return new SwimEventSpec(SwimEventType.Freestyle50m, 50, 4, false, 1.00f, 1.00f, "50m Serbest Stil", "50m Freestyle");
            }
        }
    }

    /// <summary>
    /// AI swimmer tier profile (0..4). Calibrated to realistic Olympic/club swimming speeds:
    /// 50m Freestyle rivals finish in ~36s (Rookie) down to ~23.8s (Champions).
    /// </summary>
    public readonly struct SwimDifficultyProfile
    {
        public readonly int Tier;
        public readonly string TierLabelTr;
        public readonly string TierLabelEn;
        public readonly string Rival1Name;
        public readonly string Rival2Name;
        public readonly float Rival1SpeedMps; // Freestyle 50m base m/s
        public readonly float Rival2SpeedMps;
        public readonly float TurnBoostMps;
        public readonly float FinalLapKick;
        public readonly float RewardMultiplier;
        public readonly float XpMultiplier;

        public SwimDifficultyProfile(
            int tier,
            string tierLabelTr,
            string tierLabelEn,
            string rival1Name,
            string rival2Name,
            float rival1SpeedMps,
            float rival2SpeedMps,
            float turnBoostMps,
            float finalLapKick,
            float rewardMultiplier,
            float xpMultiplier)
        {
            Tier = tier;
            TierLabelTr = tierLabelTr;
            TierLabelEn = tierLabelEn;
            Rival1Name = rival1Name;
            Rival2Name = rival2Name;
            Rival1SpeedMps = rival1SpeedMps;
            Rival2SpeedMps = rival2SpeedMps;
            TurnBoostMps = turnBoostMps;
            FinalLapKick = finalLapKick;
            RewardMultiplier = rewardMultiplier;
            XpMultiplier = xpMultiplier;
        }

        public static int ComputeEffectiveTier(int leagueTier, int cupStage, int cupsWon)
        {
            int t = Mathf.Clamp(leagueTier, 0, 2);
            if (cupStage >= 2) t += 2;
            else if (cupStage == 1) t += 1;
            else if (cupsWon >= 2 && leagueTier >= 2) t += 1;
            return Mathf.Clamp(t, 0, 4);
        }

        public static SwimDifficultyProfile GetProfile(int tier)
        {
            switch (Mathf.Clamp(tier, 0, 4))
            {
                case 0:
                    return new SwimDifficultyProfile(
                        0, "Acemi Kulüp", "Rookie Club", "Mert", "Ece",
                        rival1SpeedMps: 1.28f, rival2SpeedMps: 1.38f, turnBoostMps: 0.16f, finalLapKick: 1.02f,
                        rewardMultiplier: 1.00f, xpMultiplier: 1.00f);
                case 1:
                    return new SwimDifficultyProfile(
                        1, "İlçe Şampiyonası", "District Meet", "Kerem", "Zeynep",
                        rival1SpeedMps: 1.44f, rival2SpeedMps: 1.54f, turnBoostMps: 0.22f, finalLapKick: 1.04f,
                        rewardMultiplier: 1.24f, xpMultiplier: 1.18f);
                case 2:
                    return new SwimDifficultyProfile(
                        2, "Ada Pro Ligi", "Island Pro League", "Arda", "Selin",
                        rival1SpeedMps: 1.58f, rival2SpeedMps: 1.68f, turnBoostMps: 0.28f, finalLapKick: 1.05f,
                        rewardMultiplier: 1.50f, xpMultiplier: 1.38f);
                case 3:
                    return new SwimDifficultyProfile(
                        3, "Ulusal Yarı Final", "National Semifinal", "Burak", "Derin",
                        rival1SpeedMps: 1.72f, rival2SpeedMps: 1.82f, turnBoostMps: 0.32f, finalLapKick: 1.06f,
                        rewardMultiplier: 1.82f, xpMultiplier: 1.62f);
                default:
                    return new SwimDifficultyProfile(
                        4, "Olimpik Şampiyonlar", "Olympic Champions", "Kaan (TR)", "Lina (EU)",
                        rival1SpeedMps: 1.86f, rival2SpeedMps: 1.96f, turnBoostMps: 0.36f, finalLapKick: 1.06f,
                        rewardMultiplier: 2.20f, xpMultiplier: 1.90f);
            }
        }
    }

    /// <summary>
    /// Allocation-free summary of a completed swimming race for HUD, Career &amp; Bot verification.
    /// </summary>
    public struct SwimRaceStats
    {
        public SwimEventType EventType;
        public int DistanceMeters;
        public float FinishTimeSeconds;
        public int Placement; // 1 = Gold, 2 = Silver, 3 = Bronze
        public bool IsPersonalBest;
        public float PreviousBestSeconds;
        public bool GoldenDiveStart;
        public int PerfectTurns;
        public int TotalTurns;
        public int GoldenStrokes;
        public int OffRhythmStrokes;
        public int MaxStrokeCombo;
        public int BreathsTaken;
        public int HypoxiaEvents;
        public int DifficultyTier;
        public int CareerPayoutTl;
        public int CareerXpEarned;
        public float PlayerRating;

        public bool WonGold => Placement == 1;

        public void RecomputeRating()
        {
            float baseR = Placement == 1 ? 7.6f : (Placement == 2 ? 6.4f : 5.4f);
            float bonus = (GoldenDiveStart ? 0.6f : 0f)
                        + PerfectTurns * 0.35f
                        + Mathf.Min(1.2f, MaxStrokeCombo * 0.14f)
                        + (IsPersonalBest ? 0.5f : 0f);
            float pen = HypoxiaEvents * 0.35f + Mathf.Min(1.0f, OffRhythmStrokes * 0.08f);
            PlayerRating = Mathf.Clamp(baseR + bonus - pen, 1.0f, 10.0f);
        }
    }
}
