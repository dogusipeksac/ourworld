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
            return 90 + (lv - 1) * 75;
        }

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
            }
            return baseMul;
        }

        /// <summary>Expands golden sweet-spot timing windows (0.00 .. 0.24).</summary>
        public static float GetTechniqueSweetSpotBonus(SportDiscipline sport = SportDiscipline.Football)
        {
            float bonus = (GetStatLevel(AthleteStatKind.Technique) - 1) * 0.022f;
            SaveData d = Data;
            if (d != null)
            {
                if (sport == SportDiscipline.Basketball && d.ownsProHoopsShoes) bonus += 0.05f;
                if (sport == SportDiscipline.Tennis && d.ownsCarbonRacket) bonus += 0.06f;
            }
            return Mathf.Clamp(bonus, 0f, 0.26f);
        }

        public static float GetStaminaRegenMultiplier() =>
            1f + (GetStatLevel(AthleteStatKind.Stamina) - 1) * 0.065f; // up to 1.58x

        /// <summary>Lower multiplier means slower sprint/action stamina drain (1.00 at Lv.1 down to 0.64 at Lv.10).</summary>
        public static float GetStaminaDrainMultiplier() =>
            Mathf.Clamp(1f - (GetStatLevel(AthleteStatKind.Stamina) - 1) * 0.04f, 0.60f, 1.0f);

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
        // MATCH COMPLETION, RATING (6.0-10.0) & SPONSOR PRIZE PAYOUT
        // =====================================================================
        public static int RecordMatchResult(SportDiscipline sport, bool won, int playerScore, int rivalScore, float peakSpeedKmh = 0f, int highlights = 0)
        {
            SaveData d = Data;
            if (d == null) return 0;

            d.sportsTotalMatchesPlayed++;
            int basePrize = won ? 180 : 60;
            int scoreBonus = Mathf.Clamp(playerScore * 22 + highlights * 18, 0, 260);
            int totalPrize = Mathf.RoundToInt((basePrize + scoreBonus) * SponsorBonusMultiplier * NeighborhoodReputation.GetJobRewardMultiplier());

            float rating = Mathf.Clamp(6.2f + (won ? 1.5f : 0f) + playerScore * 0.35f + highlights * 0.25f - rivalScore * 0.15f, 5.5f, 10.0f);

            if (won)
            {
                if (sport == SportDiscipline.Basketball)
                {
                    d.basketballWins++;
                    d.basketballLeagueTier = Mathf.Clamp(d.basketballWins / 2, 0, 2);
                }
            }

            // Kuzeyyaka Cup 3-Stage Tournament Ladder Bonus (Quarter -> Semi -> Championship Final!)
            int cupBonus = 0;
            string cupNote = string.Empty;
            if (won)
            {
                int totalWins = d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins;
                int stage = totalWins % 3; // 1 = Quarterfinal won, 2 = Semifinal won, 0 (when >0) = CUP CHAMPION!
                if (totalWins > 0)
                {
                    if (stage == 1) { cupBonus = 250; cupNote = IsEn ? " · 🏅 Quarterfinal Won (+250 ₺)!" : " · 🏅 Çeyrek Final Geçildi (+250 ₺)!"; }
                    else if (stage == 2) { cupBonus = 450; cupNote = IsEn ? " · 🥈 Semifinal Won (+450 ₺)!" : " · 🥈 Yarı Final Geçildi (+450 ₺)!"; }
                    else { cupBonus = 900; cupNote = IsEn ? " · 🏆 KUZEYYAKA CUP CHAMPION (+900 ₺)!" : " · 🏆 KUZEYYAKA KUPASI ŞAMPİYONU (+900 ₺)!"; GameFeelAudio.PlayMilestoneFanfare(); }
                    totalPrize += cupBonus;
                }
            }

            GetCareerLevel(out int beforeLv, out _, out _);
            d.sportsCareerXp += won ? (65 + highlights * 8) : 25;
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

            FootballDifficultyProfile diff = FootballDifficultyProfile.GetProfile(stats.DifficultyTier);

            // Base prize by outcome (Win / Draw / Loss), scaled by player rating (0.55x at 1.0 up to 1.45x at 10.0)
            float basePrize = won ? 190f : (draw ? 115f : 65f);
            float ratingScale = Mathf.Lerp(0.55f, 1.45f, Mathf.Clamp01((stats.PlayerRating - 1f) / 9f));
            int perfBonus = Mathf.Clamp(
                stats.PlayerGoals * 24 + stats.PlayerAssists * 14 + stats.PlayerTacklesWon * 10,
                0, 180);

            int totalPrize = Mathf.RoundToInt(
                (basePrize * ratingScale + perfBonus) *
                diff.RewardMultiplier *
                SponsorBonusMultiplier *
                NeighborhoodReputation.GetJobRewardMultiplier());

            // Kuzeyyaka Cup 3-Stage Tournament Ladder Bonus on wins
            int cupBonus = 0;
            string cupNote = string.Empty;
            if (won)
            {
                int totalWins = d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins;
                int stage = totalWins % 3;
                if (totalWins > 0)
                {
                    if (stage == 1) { cupBonus = 250; cupNote = IsEn ? " · 🏅 Quarterfinal Won (+250 ₺)!" : " · 🏅 Çeyrek Final Geçildi (+250 ₺)!"; }
                    else if (stage == 2) { cupBonus = 450; cupNote = IsEn ? " · 🥈 Semifinal Won (+450 ₺)!" : " · 🥈 Yarı Final Geçildi (+450 ₺)!"; }
                    else { cupBonus = 900; cupNote = IsEn ? " · 🏆 KUZEYYAKA CUP CHAMPION (+900 ₺)!" : " · 🏆 KUZEYYAKA KUPASI ŞAMPİYONU (+900 ₺)!"; GameFeelAudio.PlayMilestoneFanfare(); }
                    totalPrize += cupBonus;
                }
            }

            // XP scales with outcome, rating and opponent tier
            float baseXp = won ? 70f : (draw ? 44f : 26f);
            int xpEarned = Mathf.Max(10, Mathf.RoundToInt(baseXp * ratingScale * diff.XpMultiplier));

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

            BasketballDifficultyProfile diff = BasketballDifficultyProfile.GetProfile(box.DifficultyTier);

            float basePrize = won ? 185f : 65f;
            float perfScale = Mathf.Lerp(0.60f, 1.48f, Mathf.Clamp01((box.PlayerRating - 1f) / 9f));
            int statBonus = Mathf.Clamp(
                p.Points * 7 + p.Assists * 12 + p.Rebounds * 9 + p.Steals * 14 + box.GreenReleases * 8,
                0, 200);

            int totalPrize = Mathf.RoundToInt(
                (basePrize * perfScale + statBonus) *
                diff.RewardMultiplier *
                SponsorBonusMultiplier *
                NeighborhoodReputation.GetJobRewardMultiplier());

            int cupBonus = 0;
            string cupNote = string.Empty;
            if (won)
            {
                int totalWins = d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins;
                int stage = totalWins % 3;
                if (totalWins > 0)
                {
                    if (stage == 1) { cupBonus = 250; cupNote = IsEn ? " · 🏅 Quarterfinal Won (+250 ₺)!" : " · 🏅 Çeyrek Final Geçildi (+250 ₺)!"; }
                    else if (stage == 2) { cupBonus = 450; cupNote = IsEn ? " · 🥈 Semifinal Won (+450 ₺)!" : " · 🥈 Yarı Final Geçildi (+450 ₺)!"; }
                    else { cupBonus = 900; cupNote = IsEn ? " · 🏆 KUZEYYAKA CUP CHAMPION (+900 ₺)!" : " · 🏆 KUZEYYAKA KUPASI ŞAMPİYONU (+900 ₺)!"; GameFeelAudio.PlayMilestoneFanfare(); }
                    totalPrize += cupBonus;
                }
            }

            float baseXp = won ? 72f : 28f;
            int xpEarned = Mathf.Max(12, Mathf.RoundToInt(baseXp * perfScale * diff.XpMultiplier));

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

            float basePrize = won ? 195f : 70f;
            float perfScale = Mathf.Lerp(0.60f, 1.48f, Mathf.Clamp01((stats.PlayerRating - 1f) / 9f));
            int statBonus = Mathf.Clamp(
                stats.PlayerKills * 10 + stats.PlayerAces * 18 + stats.PlayerBlocks * 20 + stats.PlayerDigs * 6 + stats.TealSetsWon * 22,
                0, 220);

            int totalPrize = Mathf.RoundToInt(
                (basePrize * perfScale + statBonus) *
                diff.RewardMultiplier *
                SponsorBonusMultiplier *
                NeighborhoodReputation.GetJobRewardMultiplier());

            int cupBonus = 0;
            string cupNote = string.Empty;
            if (won)
            {
                int totalWins = d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins;
                int stage = totalWins % 3;
                if (totalWins > 0)
                {
                    if (stage == 1) { cupBonus = 250; cupNote = IsEn ? " · 🏅 Quarterfinal Won (+250 ₺)!" : " · 🏅 Çeyrek Final Geçildi (+250 ₺)!"; }
                    else if (stage == 2) { cupBonus = 450; cupNote = IsEn ? " · 🥈 Semifinal Won (+450 ₺)!" : " · 🥈 Yarı Final Geçildi (+450 ₺)!"; }
                    else { cupBonus = 900; cupNote = IsEn ? " · 🏆 KUZEYYAKA CUP CHAMPION (+900 ₺)!" : " · 🏆 KUZEYYAKA KUPASI ŞAMPİYONU (+900 ₺)!"; GameFeelAudio.PlayMilestoneFanfare(); }
                    totalPrize += cupBonus;
                }
            }

            float baseXp = won ? 75f : 30f;
            int xpEarned = Mathf.Max(14, Mathf.RoundToInt(baseXp * perfScale * diff.XpMultiplier));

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

            float basePrize = won ? 190f : 65f;
            float perfScale = Mathf.Lerp(0.60f, 1.48f, Mathf.Clamp01((stats.PlayerRating - 1f) / 9f));
            int statBonus = Mathf.Clamp(
                stats.PlayerAces * 18 + stats.PlayerWinners * 10 + stats.PlayerTotalGamesWon * 12,
                0, 220);

            int totalPrize = Mathf.RoundToInt(
                (basePrize * perfScale + statBonus) *
                diff.RewardMultiplier *
                SponsorBonusMultiplier *
                NeighborhoodReputation.GetJobRewardMultiplier());

            int cupBonus = 0;
            string cupNote = string.Empty;
            if (won)
            {
                int totalWins = d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins;
                int stage = totalWins % 3;
                if (totalWins > 0)
                {
                    if (stage == 1) { cupBonus = 250; cupNote = IsEn ? " · 🏅 Quarterfinal Won (+250 ₺)!" : " · 🏅 Çeyrek Final Geçildi (+250 ₺)!"; }
                    else if (stage == 2) { cupBonus = 450; cupNote = IsEn ? " · 🥈 Semifinal Won (+450 ₺)!" : " · 🥈 Yarı Final Geçildi (+450 ₺)!"; }
                    else { cupBonus = 900; cupNote = IsEn ? " · 🏆 KUZEYYAKA CUP CHAMPION (+900 ₺)!" : " · 🏆 KUZEYYAKA KUPASI ŞAMPİYONU (+900 ₺)!"; GameFeelAudio.PlayMilestoneFanfare(); }
                    totalPrize += cupBonus;
                }
            }

            float baseXp = won ? 74f : 28f;
            int xpEarned = Mathf.Max(12, Mathf.RoundToInt(baseXp * perfScale * diff.XpMultiplier));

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

            TableTennisDifficultyProfile diff = TableTennisDifficultyProfile.GetProfile(stats.DifficultyTier);

            float basePrize = won ? 105f : 35f;
            float perfScale = Mathf.Lerp(0.65f, 1.42f, Mathf.Clamp01((stats.PlayerRating - 1f) / 9f));
            int statBonus = Mathf.Clamp(stats.PlayerAces * 14 + stats.PlayerWinners * 9 + stats.SpinShotsUsed * 3, 0, 120);

            int totalPrize = Mathf.RoundToInt(
                (basePrize * perfScale + statBonus) *
                diff.RewardMultiplier *
                SponsorBonusMultiplier *
                NeighborhoodReputation.GetJobRewardMultiplier());

            float baseXp = won ? 42f : 16f;
            int xpEarned = Mathf.Max(8, Mathf.RoundToInt(baseXp * perfScale * diff.XpMultiplier));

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

            // Check & update Personal Best per event
            float prevBest = stats.EventType switch
            {
                SwimEventType.Freestyle100m   => d.bestSwim100mFreeSeconds,
                SwimEventType.Freestyle200m   => d.bestSwim200mFreeSeconds,
                SwimEventType.Breaststroke50m => d.bestSwim50mBreastSeconds,
                _                             => d.bestSwim50mFreeSeconds > 0.1f ? d.bestSwim50mFreeSeconds : d.bestSwim50mSeconds
            };
            stats.PreviousBestSeconds = prevBest;
            bool isPb = stats.FinishTimeSeconds > 1f && (prevBest <= 0.1f || stats.FinishTimeSeconds < prevBest);
            stats.IsPersonalBest = isPb;

            if (isPb)
            {
                switch (stats.EventType)
                {
                    case SwimEventType.Freestyle100m:   d.bestSwim100mFreeSeconds = stats.FinishTimeSeconds; break;
                    case SwimEventType.Freestyle200m:   d.bestSwim200mFreeSeconds = stats.FinishTimeSeconds; break;
                    case SwimEventType.Breaststroke50m: d.bestSwim50mBreastSeconds = stats.FinishTimeSeconds; break;
                    default:
                        d.bestSwim50mFreeSeconds = stats.FinishTimeSeconds;
                        d.bestSwim50mSeconds = stats.FinishTimeSeconds;
                        break;
                }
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
            SwimDifficultyProfile diff = SwimDifficultyProfile.GetProfile(stats.DifficultyTier);

            float placePrize = stats.Placement == 1 ? 135f : (stats.Placement == 2 ? 85f : 50f);
            int techBonus = (stats.GoldenDiveStart ? 15 : 0) + stats.PerfectTurns * 10 + (isPb ? 25 : 0);
            int totalPrize = Mathf.RoundToInt(
                (placePrize + techBonus) *
                evSpec.RewardMultiplier *
                diff.RewardMultiplier *
                SponsorBonusMultiplier *
                NeighborhoodReputation.GetJobRewardMultiplier());

            int cupBonus = 0;
            string cupNote = string.Empty;
            if (stats.Placement == 1)
            {
                int totalWins = d.footballWins + d.basketballWins + d.volleyballWins + d.tennisWins + d.swimWins;
                int stage = totalWins % 3;
                if (totalWins > 0)
                {
                    if (stage == 1) { cupBonus = 250; cupNote = IsEn ? " · 🏅 Quarterfinal Won (+250 ₺)!" : " · 🏅 Çeyrek Final Geçildi (+250 ₺)!"; }
                    else if (stage == 2) { cupBonus = 450; cupNote = IsEn ? " · 🥈 Semifinal Won (+450 ₺)!" : " · 🥈 Yarı Final Geçildi (+450 ₺)!"; }
                    else { cupBonus = 900; cupNote = IsEn ? " · 🏆 KUZEYYAKA CUP CHAMPION (+900 ₺)!" : " · 🏆 KUZEYYAKA KUPASI ŞAMPİYONU (+900 ₺)!"; GameFeelAudio.PlayMilestoneFanfare(); }
                    totalPrize += cupBonus;
                }
            }

            float baseXp = stats.Placement == 1 ? 62f : (stats.Placement == 2 ? 40f : 24f);
            int xpEarned = Mathf.Max(10, Mathf.RoundToInt((baseXp + (isPb ? 15f : 0f)) * evSpec.XpMultiplier * diff.XpMultiplier));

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

            // Payout & XP scale by qualification/final result, inner-10 precision, personal weapon bonus & sponsor
            float basePrize = stats.WonFinal ? 165f : (stats.PassedQualification ? 105f : 42f);
            float stageMul = stats.Stage == ShootingStageFormat.Final ? 1.45f : 1.0f;
            int precisionBonus = Mathf.Clamp(stats.InnerTensCount * 12 + (isPb ? 20 : 0) - stats.SafetyPenalties * 15, 0, 120);
            float personalWeaponMul = ShootingRangeStore.IsWeaponOwned(stats.Weapon) ? 1.25f : 1.0f;

            int totalPrize = Mathf.Max(15, Mathf.RoundToInt(
                (basePrize * stageMul + precisionBonus) *
                personalWeaponMul *
                SponsorBonusMultiplier *
                NeighborhoodReputation.GetJobRewardMultiplier()));

            int xpEarned = Mathf.Max(10, Mathf.RoundToInt(
                (stats.WonFinal ? 75f : (stats.PassedQualification ? 50f : 24f)) *
                (stats.Stage == ShootingStageFormat.Final ? 1.5f : 1.0f) +
                stats.InnerTensCount * 4));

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
            2 => en ? "Champions League" : "Şampiyonlar Ligi",
            1 => en ? "Island Pro League" : "Ada Pro Ligi",
            _ => en ? "Amateur League" : "Acemi Ligi"
        };
    }
}
