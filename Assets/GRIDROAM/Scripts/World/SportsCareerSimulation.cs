using System;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    public enum SportDiscipline
    {
        Football = 0,
        Basketball = 1,
        Volleyball = 2,
        Tennis = 3,
        Swimming = 4
    }

    public enum AthleteStatKind
    {
        Speed = 0,
        Power = 1,
        Technique = 2,
        Stamina = 3
    }

    /// <summary>
    /// Unified Athlete Career, Training, Pro Gear &amp; Sponsor Simulation powering ALL 5 Kuzeyyaka Sports:
    /// Football (3v3), Basketball (2v2), Sand Volleyball (2v2), Tennis (1v1) &amp; Swimming!
    /// Training Speed/Power/Technique/Stamina genuinely boosts on-field velocity, shot power (km/h),
    /// golden sweet-spot accuracy, and stamina regen across every court and pitch!
    /// </summary>
    public static class SportsCareerSimulation
    {
        public const int MaxStatLevel = 10;
        public const int MaxCareerLevel = 10;
        public const int MaxSponsorTier = 4;

        // Unified sports payout caps (single source of truth across all sports & bot checks)
        public const int ShortEventMinPayoutTl = 60;
        public const int ShortEventMaxPayoutTl = 250;
        public const int FullMatchMinPayoutTl = 150;
        public const int FullMatchMaxPayoutTl = 600;
        public const int TopTierCupFinalMaxPayoutTl = 1000;
        public const float MinValidSwim50mSeconds = 20.0f;

        public const int ProCleatsCost     = 450;
        public const int ProHoopsShoesCost = 420;
        public const int CarbonRacketCost  = 480;
        public const int ProSwimSuitCost   = 390;

        public static readonly string[] SponsorNamesTr = { "Mahalle Forması", "Kuzey Spor (+%25)", "Ada Enerji (+%50)", "Vela Pro (+%85)", "Şampiyonlar Altın (+%130)" };
        public static readonly string[] SponsorNamesEn = { "Local Jersey", "North Sport (+25%)", "Island Energy (+50%)", "Vela Pro (+85%)", "Champions Gold (+130%)" };
        public static readonly float[] SponsorMultipliers = { 1.00f, 1.25f, 1.50f, 1.85f, 2.30f };
        public static readonly int[] SponsorRequiredCareerLv = { 1, 2, 4, 6, 8 };

        public static event Action OnSportsCareerChanged;

        private static SaveData Data => SaveManager.Instance != null ? SaveManager.Instance.Data : null;
        private static bool IsEn => LocalizationService.IsEnglish;

        public static int GetStatLevel(AthleteStatKind stat)
        {
            SaveData d = Data;
            if (d == null) return 1;
            int v = stat switch
            {
                AthleteStatKind.Speed     => d.athleteSpeedLevel,
                AthleteStatKind.Power     => d.athletePowerLevel,
                AthleteStatKind.Technique => d.athleteTechniqueLevel,
                _                         => d.athleteStaminaLevel
            };
            return Mathf.Clamp(v < 1 ? 1 : v, 1, MaxStatLevel);
        }

        public static int GetTrainingCost(AthleteStatKind stat)
        {
            int lv = GetStatLevel(stat);
            int cost = 90 + (lv - 1) * 75;
            return OurWorldIapManager.HasSimSportsPro ? Mathf.RoundToInt(cost * 0.50f) : cost;
        }

        public static void NotifyChanged() => OnSportsCareerChanged?.Invoke();

        // =====================================================================
        // REAL ON-COURT / ON-PITCH PHYSICS MULTIPLIERS
        // =====================================================================
        public static float GetSpeedMultiplier(SportDiscipline sport = SportDiscipline.Football)
        {
            float baseMul = 1f + (GetStatLevel(AthleteStatKind.Speed) - 1) * 0.032f; // up to 1.29x
            SaveData d = Data;
            if (d != null)
            {
                if (sport == SportDiscipline.Football && d.ownsProCleats) baseMul += 0.08f;
                if (sport == SportDiscipline.Basketball && d.ownsProHoopsShoes) baseMul += 0.08f;
                if (sport == SportDiscipline.Swimming && d.ownsProSwimSuit) baseMul += 0.12f;
                if (d.ownsIapSimSportsPro) baseMul += 0.20f;
            }
            return baseMul;
        }

        public static float GetPowerMultiplier(SportDiscipline sport = SportDiscipline.Football)
        {
            float baseMul = 1f + (GetStatLevel(AthleteStatKind.Power) - 1) * 0.036f; // up to 1.32x
            SaveData d = Data;
            if (d != null)
            {
                if (sport == SportDiscipline.Football && d.ownsProCleats) baseMul += 0.10f;
                if (sport == SportDiscipline.Tennis && d.ownsCarbonRacket) baseMul += 0.12f;
                if (d.ownsIapSimSportsPro) baseMul += 0.20f;
            }
            return baseMul;
        }

        /// <summary>Expands golden sweet-spot timing windows (0.00 .. 0.36).</summary>
        public static float GetTechniqueSweetSpotBonus(SportDiscipline sport = SportDiscipline.Football)
        {
            float bonus = (GetStatLevel(AthleteStatKind.Technique) - 1) * 0.022f;
            SaveData d = Data;
            if (d != null)
            {
                if (sport == SportDiscipline.Basketball && d.ownsProHoopsShoes) bonus += 0.05f;
                if (sport == SportDiscipline.Tennis && d.ownsCarbonRacket) bonus += 0.06f;
                if (d.ownsIapSimSportsPro) bonus += 0.12f;
            }
            return Mathf.Clamp(bonus, 0f, 0.36f);
        }

        public static float GetStaminaRegenMultiplier() =>
            (1f + (GetStatLevel(AthleteStatKind.Stamina) - 1) * 0.065f) * (OurWorldIapManager.HasSimSportsPro ? 2.0f : 1f);

        /// <summary>Lower multiplier means slower sprint/action stamina drain (1.00 at Lv.1 down to 0.36 with Pro Athlete Booster).</summary>
        public static float GetStaminaDrainMultiplier() =>
            Mathf.Clamp((1f - (GetStatLevel(AthleteStatKind.Stamina) - 1) * 0.04f) * (OurWorldIapManager.HasSimSportsPro ? 0.60f : 1f), 0.35f, 1.0f);

        /// <summary>Returns the current opponent difficulty tier (0..4) linked to football league tier and cup stage.</summary>
        public static int GetFootballDifficultyTier()
        {
            SaveData d = Data;
            int leagueTier = d != null ? Mathf.Clamp(d.footballLeagueTier, 0, 2) : 0;
            GetCupProgress(out int cupsWon, out int cupStage);
            return FootballDifficultyProfile.ComputeEffectiveTier(leagueTier, cupStage, cupsWon);
        }

        /// <summary>Returns the current opponent difficulty tier (0..4) linked to basketball league tier and cup stage.</summary>
        public static int GetBasketballDifficultyTier()
        {
            SaveData d = Data;
            int leagueTier = d != null ? Mathf.Clamp(d.basketballLeagueTier, 0, 2) : 0;
            GetCupProgress(out int cupsWon, out int cupStage);
            return BasketballDifficultyProfile.ComputeEffectiveTier(leagueTier, cupStage, cupsWon);
        }

        /// <summary>Vertical jump &amp; net reach multiplier for Volleyball (1.00 at Lv.1 up to 1.30 at Lv.10).</summary>
        public static float GetVolleyballJumpMultiplier()
        {
            float spdFrac = (GetStatLevel(AthleteStatKind.Speed) - 1) / (float)(MaxStatLevel - 1);
            float powFrac = (GetStatLevel(AthleteStatKind.Power) - 1) / (float)(MaxStatLevel - 1);
            float jumpMul = 1f + (spdFrac * 0.14f) + (powFrac * 0.16f);
            return Mathf.Clamp(jumpMul, 1f, 1.32f);
        }

        /// <summary>Returns the current opponent difficulty tier (0..4) linked to volleyball league tier and cup stage.</summary>
        public static int GetVolleyballDifficultyTier()
        {
            SaveData d = Data;
            int leagueTier = d != null ? Mathf.Clamp(d.volleyballLeagueTier, 0, 2) : 0;
            GetCupProgress(out int cupsWon, out int cupStage);
            return VolleyballDifficultyProfile.ComputeEffectiveTier(leagueTier, cupStage, cupsWon);
        }

        /// <summary>Returns the current opponent difficulty tier (0..4) linked to tennis league tier and cup stage.</summary>
        public static int GetTennisDifficultyTier()
        {
            SaveData d = Data;
            int leagueTier = d != null ? Mathf.Clamp(d.tennisLeagueTier, 0, 2) : 0;
            GetCupProgress(out int cupsWon, out int cupStage);
            return TennisDifficultyProfile.ComputeEffectiveTier(leagueTier, cupStage, cupsWon);
        }

        /// <summary>Returns the current swimming AI tier (0..4) linked to swim league tier and cup stage.</summary>
        public static int GetSwimDifficultyTier()
        {
            SaveData d = Data;
            int leagueTier = d != null ? Mathf.Clamp(d.swimLeagueTier, 0, 2) : 0;
            GetCupProgress(out int cupsWon, out int cupStage);
            return SwimDifficultyProfile.ComputeEffectiveTier(leagueTier, cupStage, cupsWon);
        }

        public static void GetCareerLevel(out int level, out int curXp, out int nextXp)
        {
            int xp = Data != null ? Mathf.Max(0, Data.sportsCareerXp) : 0;
            level = 1; nextXp = 120;
            while (level < MaxCareerLevel && xp >= nextXp) { xp -= nextXp; level++; nextXp += 75; }
            curXp = level >= MaxCareerLevel ? nextXp : xp;
        }

        public static int SponsorTier => Data != null ? Mathf.Clamp(Data.sportsSponsorTier, 0, MaxSponsorTier) : 0;
        public static float SponsorBonusMultiplier => SponsorMultipliers[SponsorTier];

        // =====================================================================
        // TRAINING, GEAR & SPONSOR UPGRADES
        // =====================================================================
        public static bool TryTrainStat(AthleteStatKind stat, out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;
            int lv = GetStatLevel(stat);
            if (lv >= MaxStatLevel)
            {
                feedback = IsEn ? "This attribute is already MAX (Lv.10)!" : "Bu özellik zaten maksimumda (Sv.10)!";
                return false;
            }
            int cost = GetTrainingCost(stat);
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = IsEn ? $"Need {cost} ₺ for training session." : $"Antrenman için {cost} ₺ gerekiyor.";
                return false;
            }

            switch (stat)
            {
                case AthleteStatKind.Speed:     d.athleteSpeedLevel = lv + 1; break;
                case AthleteStatKind.Power:     d.athletePowerLevel = lv + 1; break;
                case AthleteStatKind.Technique: d.athleteTechniqueLevel = lv + 1; break;
                default:                        d.athleteStaminaLevel = lv + 1; break;
            }
            d.sportsCareerXp += 22;
            SaveManager.Instance.Save();
            GameFeelAudio.PlayCoinChime();

            string sName = stat switch
            {
                AthleteStatKind.Speed     => IsEn ? "Speed & Agility" : "Hız & Çeviklik",
                AthleteStatKind.Power     => IsEn ? "Shot & Spike Power" : "Şut & Smaç Gücü",
                AthleteStatKind.Technique => IsEn ? "Technique & Curve" : "Teknik & Falso",
                _                         => IsEn ? "Stamina" : "Dayanıklılık"
            };
            feedback = IsEn ? $"💪 Trained {sName} → Lv.{lv + 1}!" : $"💪 {sName} gelişti → Sv.{lv + 1}!";
            OnSportsCareerChanged?.Invoke();
            return true;
        }

        public static bool TryBuyProGear(int gearId, out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null || SaveManager.Instance == null) return false;

            int cost; bool owned; string nameTr, nameEn;
            switch (gearId)
            {
                case 0: cost = ProCleatsCost;     owned = d.ownsProCleats;     nameTr = "Pro Karbon Krampon";       nameEn = "Pro Carbon Cleats"; break;
                case 1: cost = ProHoopsShoesCost; owned = d.ownsProHoopsShoes; nameTr = "Pro Basketbol Ayakkabısı"; nameEn = "Pro Basketball Shoes"; break;
                case 2: cost = CarbonRacketCost;  owned = d.ownsCarbonRacket;  nameTr = "Karbon Tenis Raketi";      nameEn = "Carbon Tennis Racket"; break;
                default:cost = ProSwimSuitCost;   owned = d.ownsProSwimSuit;   nameTr = "Hidrodinamik Yarış Mayosu";nameEn = "Hydrodynamic Swimsuit"; break;
            }

            if (owned) { feedback = IsEn ? "Already equipped!" : "Zaten kuşanıldı!"; return false; }
            if (!SaveManager.Instance.TrySpend(cost))
            {
                feedback = IsEn ? $"Need {cost} ₺ for {nameEn}." : $"{nameTr} için {cost} ₺ gerekiyor.";
                return false;
            }

            if (gearId == 0) d.ownsProCleats = true;
            else if (gearId == 1) d.ownsProHoopsShoes = true;
            else if (gearId == 2) d.ownsCarbonRacket = true;
            else d.ownsProSwimSuit = true;

            SaveManager.Instance.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn ? $"👟 Equipped {nameEn}! Permanent sport boost active!" : $"👟 {nameTr} kuşanıldı! Kalıcı performans artışı aktif!";
            OnSportsCareerChanged?.Invoke();
            return true;
        }

        public static bool TrySignNextSponsor(out string feedback)
        {
            SaveData d = Data;
            feedback = string.Empty;
            if (d == null) return false;
            int cur = SponsorTier;
            if (cur >= MaxSponsorTier)
            {
                feedback = IsEn ? "Top Champions Sponsor already signed!" : "En üst Şampiyonlar Sponsoru zaten imzalı!";
                return false;
            }
            int next = cur + 1;
            GetCareerLevel(out int lv, out _, out _);
            int reqLv = SponsorRequiredCareerLv[next];
            if (lv < reqLv)
            {
                feedback = IsEn ? $"Reach Athlete Career Lv.{reqLv} to unlock {SponsorNamesEn[next]}." : $"{SponsorNamesTr[next]} için Sporcu Kariyeri Sv.{reqLv} olmalısın.";
                return false;
            }
            d.sportsSponsorTier = next;
            SaveManager.Instance?.Save();
            GameFeelAudio.PlayMilestoneFanfare();
            feedback = IsEn ? $"🤝 Signed sponsor: {SponsorNamesEn[next]}!" : $"🤝 Yeni sponsor imzalandı: {SponsorNamesTr[next]}!";
            OnSportsCareerChanged?.Invoke();
            return true;
        }

        // =====================================================================
        // UNIFIED SPORTS ECONOMY NORMALIZER (SINGLE SOURCE OF TRUTH)
        // - Short events (single 50-200m swim race, short tennis match, table tennis game,
        //   single shooting series): 60-250 TL by tier/placement/performance, 15-65 XP.
        // - Full matches (football, basketball, volleyball, full tennis set): 150-600 TL
        //   by tier and performance, 25-120 XP.
        // - Top-tier cup finals (tier >= 2 championship win on a full match): up to 1,000 TL, 180 XP.
        // =====================================================================
        private static int ComputeNormalizedSportReward(
            bool isFullMatch,
            bool won,
            bool draw,
            int difficultyTier,
            float performance01,
            bool allowCupLadder,
            SaveData d,
            out int xpEarned,
            out string cupNote,
            float eventScale = 1f)
        {
            cupNote = string.Empty;
            int clampedTier = Mathf.Clamp(difficultyTier, 0, 4);
            float tierFrac = clampedTier / 4f;
            float perf = Mathf.Clamp01(performance01);
            float sponsorScale = Mathf.Lerp(1.00f, 1.24f, SponsorTier / (float)MaxSponsorTier);
            float repScale = Mathf.Lerp(1.00f, 1.10f, Mathf.Clamp01((NeighborhoodReputation.GetJobRewardMultiplier() - 1f) / 0.35f));

            if (!isFullMatch)
            {
                // Short event: 60-250 TL
                float baseTl = won
                    ? Mathf.Lerp(115f, 185f, tierFrac) + perf * 42f
                    : (draw
                        ? Mathf.Lerp(85f, 130f, tierFrac) + perf * 28f
                        : Mathf.Lerp(60f, 95f, tierFrac) + perf * 24f);
                int prize = Mathf.RoundToInt(baseTl * Mathf.Clamp(eventScale, 0.85f, 1.20f) * sponsorScale * repScale);
                prize = Mathf.Clamp(prize, ShortEventMinPayoutTl, ShortEventMaxPayoutTl);

                float baseXp = won
                    ? Mathf.Lerp(32f, 52f, tierFrac) + perf * 12f
                    : (draw ? Mathf.Lerp(22f, 34f, tierFrac) + perf * 8f : Mathf.Lerp(15f, 24f, tierFrac) + perf * 6f);
                xpEarned = Mathf.Clamp(Mathf.RoundToInt(baseXp * Mathf.Clamp(eventScale, 0.90f, 1.15f)), 15, 65);
                if (d != null && d.ownsIapSimSportsPro)
                {
                    prize = Mathf.RoundToInt(prize * 1.50f);
                    xpEarned *= 2;
                }
                return prize;
            }

            // Full match: 150-600 TL (up to 1,000 TL on top-tier cup final)
            float matchBaseTl = won
                ? Mathf.Lerp(230f, 410f, tierFrac) + perf * 95f
                : (draw
                    ? Mathf.Lerp(185f, 285f, tierFrac) + perf * 55f
                    : Mathf.Lerp(150f, 220f, tierFrac) + perf * 45f);
            int fullPrize = Mathf.RoundToInt(matchBaseTl * sponsorScale * repScale);

            bool isTopTierCupFinal = false;
            if (won && allowCupLadder && d != null)
            {
                int totalWins = d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins;
                int stage = totalWins % 3;
                if (totalWins > 0)
                {
                    if (stage == 1)
                    {
                        fullPrize += 60;
                        cupNote = IsEn ? " · 🏅 Quarterfinal Won (+60 ₺)!" : " · 🏅 Çeyrek Final Geçildi (+60 ₺)!";
                    }
                    else if (stage == 2)
                    {
                        fullPrize += 110;
                        cupNote = IsEn ? " · 🥈 Semifinal Won (+110 ₺)!" : " · 🥈 Yarı Final Geçildi (+110 ₺)!";
                    }
                    else if (clampedTier >= 2)
                    {
                        isTopTierCupFinal = true;
                        fullPrize += 320;
                        cupNote = IsEn ? " · 🏆 KUZEYYAKA CUP CHAMPION (+320 ₺)!" : " · 🏆 KUZEYYAKA KUPASI ŞAMPİYONU (+320 ₺)!";
                        GameFeelAudio.PlayMilestoneFanfare();
                    }
                    else
                    {
                        fullPrize += 150;
                        cupNote = IsEn ? " · 🏆 Local Cup Champion (+150 ₺)!" : " · 🏆 Mahalle Kupası Şampiyonu (+150 ₺)!";
                        GameFeelAudio.PlayMilestoneFanfare();
                    }
                }
            }

            int maxCap = isTopTierCupFinal ? TopTierCupFinalMaxPayoutTl : FullMatchMaxPayoutTl;
            fullPrize = Mathf.Clamp(fullPrize, FullMatchMinPayoutTl, maxCap);

            float fullBaseXp = won
                ? Mathf.Lerp(58f, 96f, tierFrac) + perf * 24f + (isTopTierCupFinal ? 45f : 0f)
                : (draw ? Mathf.Lerp(40f, 64f, tierFrac) + perf * 14f : Mathf.Lerp(26f, 44f, tierFrac) + perf * 10f);
            xpEarned = Mathf.Clamp(Mathf.RoundToInt(fullBaseXp), 25, isTopTierCupFinal ? 180 : 120);
            if (d != null && d.ownsIapSimSportsPro)
            {
                fullPrize = Mathf.RoundToInt(fullPrize * 1.50f);
                xpEarned *= 2;
            }
            return fullPrize;
        }

        // =====================================================================
        // MATCH COMPLETION, RATING (6.0-10.0) & SPONSOR PRIZE PAYOUT
        // =====================================================================
        public static int RecordMatchResult(SportDiscipline sport, bool won, int playerScore, int rivalScore, float peakSpeedKmh = 0f, int highlights = 0)
        {
            SaveData d = Data;
            if (d == null) return 0;

            d.sportsTotalMatchesPlayed++;
            float rating = Mathf.Clamp(6.2f + (won ? 1.5f : 0f) + playerScore * 0.35f + highlights * 0.25f - rivalScore * 0.15f, 5.5f, 10.0f);

            if (won)
            {
                if (sport == SportDiscipline.Basketball)
                {
                    d.basketballWins++;
                    d.basketballLeagueTier = Mathf.Clamp(d.basketballWins / 2, 0, 2);
                }
            }

            bool isFullMatch = sport == SportDiscipline.Football || sport == SportDiscipline.Basketball || sport == SportDiscipline.Volleyball;
            int tier = sport switch
            {
                SportDiscipline.Football   => GetFootballDifficultyTier(),
                SportDiscipline.Basketball => GetBasketballDifficultyTier(),
                SportDiscipline.Volleyball => GetVolleyballDifficultyTier(),
                SportDiscipline.Tennis     => GetTennisDifficultyTier(),
                _                          => GetSwimDifficultyTier()
            };
            float perf01 = Mathf.Clamp01((rating - 1f) / 9f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch, won, draw: false, tier, perf01,
                allowCupLadder: isFullMatch, d, out int xpEarned, out string cupNote);

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                string spName = sport switch
                {
                    SportDiscipline.Football   => IsEn ? "Football" : "Futbol",
                    SportDiscipline.Basketball => IsEn ? "Basketball" : "Basketbol",
                    SportDiscipline.Volleyball => IsEn ? "Volleyball" : "Voleybol",
                    SportDiscipline.Tennis     => IsEn ? "Tennis" : "Tenis",
                    _                          => IsEn ? "Swimming" : "Yüzme"
                };
                string speedStr = peakSpeedKmh > 10f ? $" · {peakSpeedKmh:0} km/s" : string.Empty;
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🏆 {spName} ({playerScore}-{rivalScore}) · Rating: {rating:0.0}/10{speedStr} · Prize: +{totalPrize} ₺{cupNote}{lvUpStr}"
                    : $"🏆 {spName} ({playerScore}-{rivalScore}) · Puan: {rating:0.0}/10{speedStr} · Prim: +{totalPrize} ₺{cupNote}{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        /// <summary>
        /// Records a full football match with detailed stats, scaling payout &amp; XP by result,
        /// player rating (1.0-10.0), opponent difficulty tier, sponsor tier and cup ladder stage.
        /// </summary>
        public static int RecordFootballMatchResult(ref FootballMatchStats stats)
        {
            SaveData d = Data;
            if (d == null) return 0;

            stats.RecomputeOutcomeAndRating();
            bool won = stats.Outcome == FootballMatchOutcome.Win;
            bool draw = stats.Outcome == FootballMatchOutcome.Draw;

            d.sportsTotalMatchesPlayed++;
            d.footballMatchesPlayed++;
            if (won)
            {
                d.footballWins++;
                d.footballLeaguePoints += 3;
            }
            else if (draw)
            {
                d.footballDraws++;
                d.footballLeaguePoints += 1;
            }
            else
            {
                d.footballLosses++;
            }

            // Climb league tiers steadily over multiple matches (6 pts -> District League, 15 pts -> Island Pro / Champions)
            int targetLeagueTier = d.footballLeaguePoints >= 15 ? 2 : (d.footballLeaguePoints >= 6 ? 1 : 0);
            if (targetLeagueTier > d.footballLeagueTier)
            {
                d.footballLeagueTier = targetLeagueTier;
            }

            d.footballTotalShots += stats.PlayerShots;
            d.footballTotalShotsOnTarget += stats.PlayerShotsOnTarget;
            d.footballTotalPassesAttempted += stats.PlayerPassesAttempted;
            d.footballTotalPassesCompleted += stats.PlayerPassesCompleted;
            if (stats.PlayerRating > d.footballBestRating) d.footballBestRating = stats.PlayerRating;
            if (stats.PeakShotKmh > d.footballBestShotKmh) d.footballBestShotKmh = stats.PeakShotKmh;

            float perf01 = Mathf.Clamp01(((stats.PlayerRating - 1f) / 9f) * 0.72f + Mathf.Clamp01((stats.PlayerGoals * 2 + stats.PlayerAssists + stats.PlayerTacklesWon) / 10f) * 0.28f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch: true, won, draw, stats.DifficultyTier, perf01,
                allowCupLadder: true, d, out int xpEarned, out string cupNote);

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            stats.CareerPayoutTl = totalPrize;
            stats.CareerXpEarned = xpEarned;

            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                string outcomeLbl = won
                    ? (IsEn ? "WIN" : "GALİBİYET")
                    : (draw ? (IsEn ? "DRAW" : "BERABERLİK") : (IsEn ? "LOSS" : "MAĞLUBİYET"));
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"⚽ {outcomeLbl} ({stats.RedScore}-{stats.BlueScore}) · Rating {stats.PlayerRating:0.0}/10 · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}"
                    : $"⚽ {outcomeLbl} ({stats.RedScore}-{stats.BlueScore}) · Puan {stats.PlayerRating:0.0}/10 · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        /// <summary>
        /// Records a full basketball game with complete box score, scaling payout &amp; XP by
        /// win/loss, player efficiency (EFF), performance stats, league tier, sponsor and cup ladder.
        /// </summary>
        public static int RecordBasketballMatchResult(ref BasketballBoxScore box)
        {
            SaveData d = Data;
            if (d == null) return 0;

            box.RecomputeOutcomeAndEfficiency();
            bool won = box.PlayerWon;

            d.sportsTotalMatchesPlayed++;
            d.basketballMatchesPlayed++;
            if (won)
            {
                d.basketballWins++;
                d.basketballLeaguePoints += 3;
            }
            else
            {
                d.basketballLosses++;
                d.basketballLeaguePoints += 1; // Participation / close-game point
            }

            // League promotion: 6 pts -> Island Pro League, 15 pts -> Champions League
            int targetLeagueTier = d.basketballLeaguePoints >= 15 ? 2 : (d.basketballLeaguePoints >= 6 ? 1 : 0);
            if (targetLeagueTier > d.basketballLeagueTier)
            {
                d.basketballLeagueTier = targetLeagueTier;
            }

            BasketballPlayerLine p = box.PlayerLine;
            d.basketballCareerPoints += p.Points;
            d.basketballCareerRebounds += p.Rebounds;
            d.basketballCareerAssists += p.Assists;
            d.basketballCareerSteals += p.Steals;
            d.basketballCareerFgm += p.Fgm;
            d.basketballCareerFga += p.Fga;
            d.basketballCareer3pm += p.ThreePm;
            d.basketballCareer3pa += p.ThreePa;
            d.basketballCareerFtm += p.Ftm;
            d.basketballCareerFta += p.Fta;
            if (p.Points > d.basketballBestGamePoints) d.basketballBestGamePoints = p.Points;
            if (box.PlayerEfficiency > d.basketballBestEfficiency) d.basketballBestEfficiency = box.PlayerEfficiency;

            float perf01 = Mathf.Clamp01(((box.PlayerRating - 1f) / 9f) * 0.72f + Mathf.Clamp01((p.Points + p.Assists * 2 + p.Rebounds + p.Steals * 2) / 36f) * 0.28f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch: true, won, draw: false, box.DifficultyTier, perf01,
                allowCupLadder: true, d, out int xpEarned, out string cupNote);

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            box.CareerPayoutTl = totalPrize;
            box.CareerXpEarned = xpEarned;

            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                string outcomeLbl = won ? (IsEn ? "WIN" : "GALİBİYET") : (IsEn ? "LOSS" : "MAĞLUBİYET");
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🏀 {outcomeLbl} ({box.GoldScore}-{box.NavyScore}) · {p.Points} PTS · EFF {box.PlayerEfficiency:0.0} · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}"
                    : $"🏀 {outcomeLbl} ({box.GoldScore}-{box.NavyScore}) · {p.Points} Sayı · EFF {box.PlayerEfficiency:0.0} · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        /// <summary>
        /// Records a full volleyball match (Best of 3 or 5 sets), scaling payout &amp; XP by
        /// win/loss, sets won, player rating, performance (kills, aces, blocks, digs), opponent tier, sponsor &amp; cup ladder.
        /// </summary>
        public static int RecordVolleyballMatchResult(ref VolleyballMatchStats stats)
        {
            SaveData d = Data;
            if (d == null) return 0;

            stats.RecomputeOutcomeAndRating();
            bool won = stats.PlayerWon;

            d.sportsTotalMatchesPlayed++;
            d.volleyballMatchesPlayed++;
            if (won)
            {
                d.volleyballWins++;
                d.volleyballLeaguePoints += 3;
            }
            else
            {
                d.volleyballLosses++;
                d.volleyballLeaguePoints += 1;
            }

            // League promotion: 6 pts -> Island Pro League, 15 pts -> Champions League
            int targetLeagueTier = d.volleyballLeaguePoints >= 15 ? 2 : (d.volleyballLeaguePoints >= 6 ? 1 : 0);
            if (targetLeagueTier > d.volleyballLeagueTier)
            {
                d.volleyballLeagueTier = targetLeagueTier;
            }

            d.volleyballSetsWon += stats.TealSetsWon;
            d.volleyballSetsLost += stats.BurgundySetsWon;
            d.volleyballCareerAces += stats.PlayerAces;
            d.volleyballCareerKills += stats.PlayerKills;
            d.volleyballCareerBlocks += stats.PlayerBlocks;
            d.volleyballCareerDigs += stats.PlayerDigs;
            d.volleyballCareerErrors += stats.PlayerErrors;
            if (stats.PeakSpeedKmh > d.volleyballBestSpikeKmh) d.volleyballBestSpikeKmh = stats.PeakSpeedKmh;
            if (stats.PlayerRating > d.volleyballBestRating) d.volleyballBestRating = stats.PlayerRating;
            if (stats.LongestRally > d.volleyballLongestRally) d.volleyballLongestRally = stats.LongestRally;

            VolleyballDifficultyProfile diff = VolleyballDifficultyProfile.GetProfile(stats.DifficultyTier);

            float perf01 = Mathf.Clamp01(((stats.PlayerRating - 1f) / 9f) * 0.72f + Mathf.Clamp01((stats.PlayerKills + stats.PlayerAces * 2 + stats.PlayerBlocks * 2 + stats.PlayerDigs) / 24f) * 0.28f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch: true, won, draw: false, stats.DifficultyTier, perf01,
                allowCupLadder: true, d, out int xpEarned, out string cupNote);

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            stats.CareerPayoutTl = totalPrize;
            stats.CareerXpEarned = xpEarned;

            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            if (won)
            {
                NeighborhoodReputation.AddReputation(35 + Mathf.Clamp(stats.DifficultyTier, 0, 4) * 8,
                    IsEn ? $"Volleyball [{diff.TierLabelEn}] Victory! (+{totalPrize} ₺)" : $"Voleybol [{diff.TierLabelTr}] Zaferi! (+{totalPrize} ₺)");
            }

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                string outcomeLbl = won ? (IsEn ? "WIN" : "GALİBİYET") : (IsEn ? "LOSS" : "MAĞLUBİYET");
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🏐 {outcomeLbl} ({stats.TealSetsWon}-{stats.BurgundySetsWon} Sets) · {stats.PlayerKills}K/{stats.PlayerAces}A/{stats.PlayerBlocks}B · Rating {stats.PlayerRating:0.0}/10 · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}"
                    : $"🏐 {outcomeLbl} ({stats.TealSetsWon}-{stats.BurgundySetsWon} Set) · {stats.PlayerKills} Smaç/{stats.PlayerAces} Ace/{stats.PlayerBlocks} Blok · Puan {stats.PlayerRating:0.0}/10 · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        /// <summary>
        /// Records a full 1v1 Clay Court Tennis match with ITF scoring &amp; match stats, scaling payout &amp; XP
        /// by win/loss, rating, aces, winners, opponent tier, sponsor, and Kuzeyyaka Cup ladder.
        /// </summary>
        public static int RecordTennisMatchResult(ref TennisMatchStats stats)
        {
            SaveData d = Data;
            if (d == null) return 0;

            stats.RecomputeOutcomeAndRating();
            bool won = stats.PlayerWon;

            d.sportsTotalMatchesPlayed++;
            d.tennisMatchesPlayed++;
            if (won)
            {
                d.tennisWins++;
                d.tennisLeaguePoints += 3;
            }
            else
            {
                d.tennisLosses++;
                d.tennisLeaguePoints += 1;
            }

            int targetLeagueTier = d.tennisLeaguePoints >= 15 ? 2 : (d.tennisLeaguePoints >= 6 ? 1 : 0);
            if (targetLeagueTier > d.tennisLeagueTier)
            {
                d.tennisLeagueTier = targetLeagueTier;
            }

            d.tennisSetsWon += stats.PlayerSetsWon;
            d.tennisSetsLost += stats.OpponentSetsWon;
            d.tennisGamesWon += stats.PlayerTotalGamesWon;
            d.tennisCareerAces += stats.PlayerAces;
            d.tennisCareerDoubleFaults += stats.PlayerDoubleFaults;
            d.tennisCareerWinners += stats.PlayerWinners;
            d.tennisCareerUnforcedErrors += stats.PlayerUnforcedErrors;
            if (stats.PeakServeKmh > d.bestTennisServeKmh) d.bestTennisServeKmh = Mathf.RoundToInt(stats.PeakServeKmh);
            if (stats.PlayerRating > d.tennisBestRating) d.tennisBestRating = stats.PlayerRating;
            if (stats.LongestRally > d.tennisLongestRally) d.tennisLongestRally = stats.LongestRally;

            TennisDifficultyProfile diff = TennisDifficultyProfile.GetProfile(stats.DifficultyTier);

            bool isFullTennisSet = !stats.IsShortMatch;
            float perf01 = Mathf.Clamp01(((stats.PlayerRating - 1f) / 9f) * 0.72f + Mathf.Clamp01((stats.PlayerAces * 2 + stats.PlayerWinners + stats.PlayerTotalGamesWon) / 20f) * 0.28f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch: isFullTennisSet, won, draw: false, stats.DifficultyTier, perf01,
                allowCupLadder: isFullTennisSet, d, out int xpEarned, out string cupNote);

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            stats.CareerPayoutTl = totalPrize;
            stats.CareerXpEarned = xpEarned;

            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            if (won)
            {
                NeighborhoodReputation.AddReputation(30 + Mathf.Clamp(stats.DifficultyTier, 0, 4) * 8,
                    IsEn ? $"Tennis [{diff.TierLabelEn}] Victory! (+{totalPrize} ₺)" : $"Tenis [{diff.TierLabelTr}] Zaferi! (+{totalPrize} ₺)");
            }

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                string outcomeLbl = won ? (IsEn ? "WIN" : "GALİBİYET") : (IsEn ? "LOSS" : "MAĞLUBİYET");
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🎾 {outcomeLbl} ({stats.PlayerSetsWon}-{stats.OpponentSetsWon} Sets) · {stats.PlayerAces}A/{stats.PlayerWinners}W/{stats.PlayerUnforcedErrors}UE · Rating {stats.PlayerRating:0.0}/10 · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}"
                    : $"🎾 {outcomeLbl} ({stats.PlayerSetsWon}-{stats.OpponentSetsWon} Set) · {stats.PlayerAces} Ace/{stats.PlayerWinners} Win/{stats.PlayerUnforcedErrors} Hata · Puan {stats.PlayerRating:0.0}/10 · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        /// <summary>
        /// Records a full 11-point ITTF Table Tennis match, scaling payout &amp; XP by tier, rating,
        /// aces, winners, spin usage, and sponsor multiplier.
        /// </summary>
        public static int RecordTableTennisMatchResult(ref TableTennisMatchStats stats)
        {
            SaveData d = Data;
            if (d == null) return 0;

            stats.RecomputeOutcomeAndRating();
            bool won = stats.PlayerWon;

            d.sportsTotalMatchesPlayed++;
            d.tableTennisMatchesPlayed++;
            if (won)
            {
                d.tableTennisWins++;
                int targetTier = Mathf.Clamp(d.tableTennisWins / 2, 0, 3);
                if (targetTier > d.tableTennisTier) d.tableTennisTier = targetTier;
            }
            else
            {
                d.tableTennisLosses++;
            }

            d.tableTennisCareerAces += stats.PlayerAces;
            d.tableTennisCareerWinners += stats.PlayerWinners;
            d.tableTennisCareerUnforcedErrors += stats.PlayerUnforcedErrors;
            if (stats.LongestRally > d.tableTennisLongestRally) d.tableTennisLongestRally = stats.LongestRally;
            if (stats.PlayerRating > d.tableTennisBestRating) d.tableTennisBestRating = stats.PlayerRating;

            float perf01 = Mathf.Clamp01(((stats.PlayerRating - 1f) / 9f) * 0.72f + Mathf.Clamp01((stats.PlayerAces * 2 + stats.PlayerWinners + stats.SpinShotsUsed * 0.35f) / 14f) * 0.28f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch: false, won, draw: false, stats.DifficultyTier, perf01,
                allowCupLadder: false, d, out int xpEarned, out _);

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            stats.CareerPayoutTl = totalPrize;
            stats.CareerXpEarned = xpEarned;

            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            if (won)
            {
                NeighborhoodReputation.AddReputation(20 + Mathf.Clamp(stats.DifficultyTier, 0, 3) * 5,
                    IsEn ? $"Table Tennis Victory! (+{totalPrize} ₺)" : $"Masa Tenisi Zaferi! (+{totalPrize} ₺)");
            }

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                string outcomeLbl = won ? (IsEn ? "WIN" : "GALİBİYET") : (IsEn ? "LOSS" : "MAĞLUBİYET");
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🏓 Table Tennis {outcomeLbl} ({stats.FinalPlayerScore}-{stats.FinalRivalScore}) · {stats.PlayerWinners}W · +{totalPrize} ₺ · +{xpEarned} XP{lvUpStr}"
                    : $"🏓 Masa Tenisi {outcomeLbl} ({stats.FinalPlayerScore}-{stats.FinalRivalScore}) · {stats.PlayerWinners} Win · +{totalPrize} ₺ · +{xpEarned} XP{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        /// <summary>
        /// Records a completed swimming race with placement-scaled payout &amp; XP, personal best tracking
        /// per event (50/100/200m Free &amp; 50m Breast), league points, and Kuzeyyaka Cup progression.
        /// </summary>
        public static int RecordSwimRaceResult(ref SwimRaceStats stats)
        {
            SaveData d = Data;
            if (d == null) return 0;

            // Check & update Personal Best per event.
            // Use bestSwim50mSeconds as the single canonical 50m Freestyle PB field (mirroring to bestSwim50mFreeSeconds).
            // Any legacy 50m time < MinValidSwim50mSeconds (20.0s, faster than world record) is treated as invalid so real PBs save.
            float prevBest = stats.EventType switch
            {
                SwimEventType.Freestyle100m   => d.bestSwim100mFreeSeconds,
                SwimEventType.Freestyle200m   => d.bestSwim200mFreeSeconds,
                SwimEventType.Breaststroke50m => d.bestSwim50mBreastSeconds,
                _                             => d.bestSwim50mSeconds >= MinValidSwim50mSeconds ? d.bestSwim50mSeconds : 0f
            };
            stats.PreviousBestSeconds = prevBest;
            float minValid = stats.EventType == SwimEventType.Freestyle50m ? MinValidSwim50mSeconds : 1f;
            bool isPb = stats.FinishTimeSeconds >= minValid && (prevBest <= 0.1f || stats.FinishTimeSeconds < prevBest);
            stats.IsPersonalBest = isPb;

            if (isPb)
            {
                switch (stats.EventType)
                {
                    case SwimEventType.Freestyle100m:   d.bestSwim100mFreeSeconds = stats.FinishTimeSeconds; break;
                    case SwimEventType.Freestyle200m:   d.bestSwim200mFreeSeconds = stats.FinishTimeSeconds; break;
                    case SwimEventType.Breaststroke50m: d.bestSwim50mBreastSeconds = stats.FinishTimeSeconds; break;
                    default:
                        d.bestSwim50mSeconds = stats.FinishTimeSeconds;
                        d.bestSwim50mFreeSeconds = stats.FinishTimeSeconds;
                        break;
                }
            }
            else if (stats.EventType == SwimEventType.Freestyle50m && d.bestSwim50mSeconds >= MinValidSwim50mSeconds)
            {
                d.bestSwim50mFreeSeconds = d.bestSwim50mSeconds;
            }

            stats.RecomputeRating();

            d.sportsTotalMatchesPlayed++;
            d.swimMatchesPlayed++;
            if (stats.MaxStrokeCombo > d.swimBestStrokeCombo) d.swimBestStrokeCombo = stats.MaxStrokeCombo;
            d.swimPerfectTurns += stats.PerfectTurns;
            if (stats.GoldenDiveStart) d.swimPerfectStarts++;

            if (stats.Placement == 1)
            {
                d.swimWins++;
                d.swimGoldMedals++;
                d.swimLeaguePoints += 3;
            }
            else if (stats.Placement == 2)
            {
                d.swimSilverMedals++;
                d.swimLeaguePoints += 2;
            }
            else
            {
                d.swimBronzeMedals++;
                d.swimLeaguePoints += 1;
            }

            int targetLeagueTier = d.swimLeaguePoints >= 15 ? 2 : (d.swimLeaguePoints >= 6 ? 1 : 0);
            if (targetLeagueTier > d.swimLeagueTier)
            {
                d.swimLeagueTier = targetLeagueTier;
            }

            SwimEventSpec evSpec = SwimEventSpec.Get(stats.EventType);

            bool swimWon = stats.Placement == 1;
            bool swimSilver = stats.Placement == 2;
            float swimPerf01 = Mathf.Clamp01(
                (stats.Placement == 1 ? 0.55f : (stats.Placement == 2 ? 0.35f : 0.15f))
                + (stats.GoldenDiveStart ? 0.15f : 0f)
                + Mathf.Min(0.18f, stats.PerfectTurns * 0.06f)
                + (isPb ? 0.12f : 0f));
            float distScale = stats.EventType == SwimEventType.Freestyle200m ? 1.18f
                : (stats.EventType == SwimEventType.Freestyle100m ? 1.09f : 1.00f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch: false, won: swimWon, draw: swimSilver, stats.DifficultyTier, swimPerf01,
                allowCupLadder: false, d, out int xpEarned, out string cupNote, eventScale: distScale);

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            stats.CareerPayoutTl = totalPrize;
            stats.CareerXpEarned = xpEarned;

            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            if (stats.Placement == 1)
            {
                NeighborhoodReputation.AddReputation(28 + Mathf.Clamp(stats.DifficultyTier, 0, 4) * 6,
                    IsEn ? $"Swimming [{evSpec.NameEn}] Gold! ({stats.FinishTimeSeconds:F2}s · +{totalPrize} ₺)" : $"Yüzme [{evSpec.NameTr}] Altın! ({stats.FinishTimeSeconds:F2} sn · +{totalPrize} ₺)");
            }

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                string pbNote = isPb ? (IsEn ? " · NEW PB!" : " · YENİ REKOR!") : string.Empty;
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🏊 #{stats.Placement} {evSpec.NameEn} ({stats.FinishTimeSeconds:F2}s{pbNote}) · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}"
                    : $"🏊 #{stats.Placement} {evSpec.NameTr} ({stats.FinishTimeSeconds:F2} sn{pbNote}) · +{totalPrize} ₺ · +{xpEarned} XP{cupNote}{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        /// <summary>
        /// Records a completed shooting range series with ISSF decimal PBs, Qualification -> Final tracking,
        /// licence tier XP progression, safety penalty accounting, and strictly single payout/XP.
        /// </summary>
        public static int RecordShootingSeriesResult(ref ShootingSeriesStats stats)
        {
            SaveData d = Data;
            if (d == null) return 0;

            d.sportsTotalMatchesPlayed++;
            d.shootingSeriesCompleted++;
            d.shootingTotalInnerTens += stats.InnerTensCount;
            d.shootingSafetyPenalties += stats.SafetyPenalties;

            if (stats.Disqualified)
            {
                stats.CareerPayoutTl = 0;
                stats.CareerXpEarned = 0;
                stats.LicenceTierAfter = d.shootingLicenceTier;
                SaveManager.Instance?.Save();
                OnSportsCareerChanged?.Invoke();
                return 0;
            }

            // Personal Best updates per discipline
            bool isPb = false;
            switch (stats.Mode)
            {
                case ShootingModeId.ClassicBullseye:
                    if (stats.TotalDecimalScore > d.bestShooting25mPrecisionDecimal + 0.05f)
                    {
                        d.bestShooting25mPrecisionDecimal = stats.TotalDecimalScore;
                        isPb = true;
                    }
                    break;
                case ShootingModeId.SniperWind100m:
                    if (stats.TotalDecimalScore > d.bestShooting100mRifleDecimal + 0.05f)
                    {
                        d.bestShooting100mRifleDecimal = stats.TotalDecimalScore;
                        isPb = true;
                    }
                    break;
                case ShootingModeId.IpscSteel:
                    if (stats.IntegerScore > d.bestShootingIpscScore)
                    {
                        d.bestShootingIpscScore = stats.IntegerScore;
                        isPb = true;
                    }
                    break;
                case ShootingModeId.TrapClay:
                    if (stats.IntegerScore > d.bestShootingTrapScore)
                    {
                        d.bestShootingTrapScore = stats.IntegerScore;
                        isPb = true;
                    }
                    break;
            }
            stats.IsPersonalBest = isPb;

            if (stats.PassedQualification) d.shootingQualificationsPassed++;
            if (stats.WonFinal) d.shootingFinalsWon++;

            // Normalized short-event payout & XP (60-250 TL) scaled by qualification/final, inner-10s, PB, personal weapon & licence tier
            bool shWon = stats.WonFinal || stats.PassedQualification;
            float shPerf01 = Mathf.Clamp01(
                (stats.InnerTensCount * 0.14f)
                + (isPb ? 0.18f : 0f)
                + (stats.WonFinal ? 0.25f : 0f)
                - (stats.SafetyPenalties * 0.18f));
            float shEventScale = (stats.Stage == ShootingStageFormat.Final ? 1.12f : 1.0f)
                               * (ShootingRangeStore.IsWeaponOwned(stats.Weapon) ? 1.06f : 1.0f);
            int totalPrize = ComputeNormalizedSportReward(
                isFullMatch: false, won: shWon, draw: false, d.shootingLicenceTier, shPerf01,
                allowCupLadder: false, d, out int xpEarned, out _, eventScale: shEventScale);

            d.shootingLicenceXp += xpEarned;
            int newLic = ShootingRangeScoring.ComputeLicenceTier(d.shootingLicenceXp, d.shootingQualificationsPassed);
            if (newLic > d.shootingLicenceTier)
            {
                d.shootingLicenceTier = newLic;
            }
            stats.LicenceTierAfter = d.shootingLicenceTier;

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += xpEarned;
            d.sportsTotalPrizeMoney += totalPrize;
            stats.CareerPayoutTl = totalPrize;
            stats.CareerXpEarned = xpEarned;

            SaveManager.Instance?.AddMoney(totalPrize);
            SaveManager.Instance?.Save();

            GetCareerLevel(out int afterLv, out _, out _);
            if (PlayerModeController.Instance != null)
            {
                bool isPrec = stats.Mode == ShootingModeId.ClassicBullseye || stats.Mode == ShootingModeId.SniperWind100m;
                string scoreStr = isPrec ? $"{stats.TotalDecimalScore:F1}" : $"{stats.IntegerScore}";
                string licName = ShootingRangeScoring.GetLicenceLabel(d.shootingLicenceTier, IsEn);
                string lvUpStr = afterLv > beforeLv ? (IsEn ? $" · CAREER LV.{afterLv}!" : $" · KARİYER SV.{afterLv}!") : string.Empty;
                PlayerModeController.Instance.RaiseStatusMessage(IsEn
                    ? $"🎯 Shooting Range ({scoreStr} · {stats.InnerTensCount}X · {licName}) · +{totalPrize} ₺ · +{xpEarned} XP{lvUpStr}"
                    : $"🎯 Atış Poligonu ({scoreStr} · {stats.InnerTensCount}X · {licName}) · +{totalPrize} ₺ · +{xpEarned} XP{lvUpStr}");
            }

            OnSportsCareerChanged?.Invoke();
            return totalPrize;
        }

        public static void GetCupProgress(out int cupsWon, out int currentStage)
        {
            SaveData d = Data;
            int totalWins = d != null ? (d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins) : 0;
            cupsWon = totalWins / 3;
            currentStage = totalWins % 3; // 0 = Quarterfinal, 1 = Semifinal, 2 = Final
        }

        public static string LeagueTierName(int tier, bool en) => tier switch
        {
            2 => en ? "Champions Cup" : "Şampiyonlar Kupası",
            1 => en ? "Island Pro League" : "Ada Pro Ligi",
            _ => en ? "Amateur League" : "Acemi Ligi"
        };
    }
}
