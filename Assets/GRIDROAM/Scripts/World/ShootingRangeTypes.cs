using UnityEngine;

namespace OurWorld.World
{
    public enum ShootingStageFormat
    {
        Qualification = 0,
        Final = 1
    }

    /// <summary>
    /// Pure, allocation-free ISSF decimal scoring, licence tier progression,
    /// series time limits, and range safety corridor validation.
    /// </summary>
    public static class ShootingRangeScoring
    {
        public const int MaxSafetyPenaltiesBeforeDq = 3;
        public const float SafetyPenaltyDecimalPts = 5.0f;
        public const int SafetyPenaltyIntPts = 15;
        public const float StandardTargetOuterRadius = 0.38f;
        public const float StandardTenRingRadius = 0.062f;

        /// <summary>
        /// Evaluates an ISSF decimal ring score (0.0 to 10.9 in 0.1 increments).
        /// Center (r = 0) yields 10.9; 10.5+ is an Inner-10 (X-ring); outer edge is 1.0; outside is 0.0.
        /// </summary>
        public static float EvaluateIssfDecimalScore(float radialMeters, out bool isInnerTen, float outerRadius = StandardTargetOuterRadius)
        {
            isInnerTen = false;
            if (radialMeters < 0f || radialMeters > outerRadius)
            {
                return 0f;
            }

            float raw;
            if (radialMeters <= StandardTenRingRadius)
            {
                // 10-ring spans 10.0 at edge to 10.9 at dead center
                float frac = 1f - (radialMeters / StandardTenRingRadius);
                raw = 10.0f + frac * 0.9f;
            }
            else
            {
                // Rings 9..1 span linearly from StandardTenRingRadius to outerRadius
                float outerSpan = Mathf.Max(0.01f, outerRadius - StandardTenRingRadius);
                float t = Mathf.Clamp01((radialMeters - StandardTenRingRadius) / outerSpan);
                // t = 0 -> 9.9, t = 1 -> 1.0
                raw = Mathf.Lerp(9.9f, 1.0f, t);
            }

            float rounded = Mathf.Clamp(Mathf.Round(raw * 10f) * 0.1f, 0f, 10.9f);
            isInnerTen = rounded >= 10.49f;
            return rounded;
        }

        public static float GetQualificationCutoff(ShootingModeId mode)
        {
            switch (mode)
            {
                case ShootingModeId.ClassicBullseye: return 72.0f; // 10 shots (max 109.0)
                case ShootingModeId.SniperWind100m:  return 56.0f; // 8 shots (max 87.2)
                case ShootingModeId.IpscSteel:       return 220f;
                case ShootingModeId.TrapClay:        return 150f;
                default:                             return 72.0f;
            }
        }

        public static float GetFinalWinThreshold(ShootingModeId mode)
        {
            switch (mode)
            {
                case ShootingModeId.ClassicBullseye: return 86.0f;
                case ShootingModeId.SniperWind100m:  return 68.0f;
                case ShootingModeId.IpscSteel:       return 360f;
                case ShootingModeId.TrapClay:        return 220f;
                default:                             return 86.0f;
            }
        }

        public static float GetSeriesTimeLimitSeconds(ShootingModeId mode, ShootingStageFormat stage)
        {
            bool isFinal = stage == ShootingStageFormat.Final;
            switch (mode)
            {
                case ShootingModeId.ClassicBullseye: return isFinal ? 75f : 120f;
                case ShootingModeId.SniperWind100m:  return isFinal ? 80f : 120f;
                case ShootingModeId.IpscSteel:       return isFinal ? 45f : 60f;
                case ShootingModeId.TrapClay:        return isFinal ? 75f : 95f;
                default:                             return 120f;
            }
        }

        public static int GetRequiredLicenceTier(ShootingWeaponId weapon)
        {
            switch (weapon)
            {
                case ShootingWeaponId.Pistol9mm:       return 0;
                case ShootingWeaponId.TrapShotgun:     return 1;
                case ShootingWeaponId.TacticalCarbine: return 2;
                case ShootingWeaponId.Sniper100m:      return 3;
                default:                               return 0;
            }
        }

        public static int ComputeLicenceTier(int licenceXp, int qualificationsPassed)
        {
            if (licenceXp >= 420 && qualificationsPassed >= 4) return 3; // Master A-Class
            if (licenceXp >= 220 && qualificationsPassed >= 2) return 2; // National B-Class
            if (licenceXp >= 90  && qualificationsPassed >= 1) return 1; // Sport C-Class
            return 0;                                                     // Club Starter
        }

        public static string GetLicenceLabel(int tier, bool isEnglish)
        {
            switch (Mathf.Clamp(tier, 0, 3))
            {
                case 1: return isEnglish ? "Sport C-Class" : "Spor C-Sınıfı";
                case 2: return isEnglish ? "National B-Class" : "Ulusal B-Sınıfı";
                case 3: return isEnglish ? "Master A-Class" : "Usta A-Sınıfı";
                default: return isEnglish ? "Club Licence" : "Kulüp Lisansı";
            }
        }

        /// <summary>
        /// Checks whether a shot direction (in facility local space where downrange is -Z) stays
        /// within the safe downrange firing corridor. Shooting outside the lane is a safety violation.
        /// </summary>
        public static bool IsDirectionInSafeLane(Vector3 localDir, bool isTrapMode)
        {
            if (localDir.sqrMagnitude < 0.0001f) return false;
            Vector3 d = localDir.normalized;
            // Must point downrange (-Z)
            if (d.z >= -0.25f) return false;

            float yawDeg = Mathf.Abs(Mathf.Atan2(d.x, -d.z) * Mathf.Rad2Deg);
            float pitchDeg = Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg;

            float maxYaw = isTrapMode ? 44f : 28f;
            float maxUp = isTrapMode ? 48f : 22f;
            float maxDown = isTrapMode ? -16f : -22f;

            return yawDeg <= maxYaw && pitchDeg <= maxUp && pitchDeg >= maxDown;
        }
    }

    /// <summary>
    /// Allocation-free summary of a completed shooting series for HUD, Career &amp; Bot verification.
    /// </summary>
    public struct ShootingSeriesStats
    {
        public ShootingModeId Mode;
        public ShootingWeaponId Weapon;
        public ShootingStageFormat Stage;
        public int ShotsFired;
        public int HitsCount;
        public int InnerTensCount;
        public int MaxCombo;
        public float TotalDecimalScore;
        public int IntegerScore;
        public int SafetyPenalties;
        public bool Disqualified;
        public bool TimedOut;
        public bool PassedQualification;
        public bool WonFinal;
        public bool IsPersonalBest;
        public float ElapsedSeconds;
        public float TimeLimitSeconds;
        public float WindSpeedMs;
        public int CareerPayoutTl;
        public int CareerXpEarned;
        public int LicenceTierAfter;
    }
}
