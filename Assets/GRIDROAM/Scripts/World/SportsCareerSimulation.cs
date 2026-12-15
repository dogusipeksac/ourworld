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
