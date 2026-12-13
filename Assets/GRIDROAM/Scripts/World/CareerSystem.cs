using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Open-world careers: every paid job grows its own career (XP → level 1..10). Each level above 1 adds +5% pay
    /// on that job, and the level title (Çırak → Efsane) shows on the phone's "Para Kazan" list.
    /// Jobs pay through <see cref="Pay"/> (or call <see cref="AddXp"/> + <see cref="PayMult"/> when they already
    /// own the payout, like the capped side jobs in JobManager).
    /// </summary>
    public static class CareerSystem
    {
        public const string Pizza = "pizza";
        public const string Taxi = "taxi";
        public const string Cleanup = "cleanup";
        public const string Paint = "paint";
        public const string Bus = "bus";
        public const string Dolmus = "dolmus";
        public const string Valet = "valet";
        public const string Garage = "garage";
        public const string Simit = "simit";
        public const string Busking = "busking";
        public const string Farm = "farm";
        public const string Courier = "courier";
        public const string Roadside = "roadside";
        public const string Moving = "moving";

        public const int MaxLevel = 10;
        public const float BonusPerLevel = 0.05f;

        private static readonly int[] LevelXp = { 0, 100, 250, 500, 850, 1300, 1900, 2700, 3700, 5000 };

        private static readonly Dictionary<string, (string tr, string en)> Names = new Dictionary<string, (string, string)>
        {
            { Pizza, ("Pizza Kuryesi", "Pizza Courier") },
            { Taxi, ("Taksici", "Taxi Driver") },
            { Cleanup, ("Temizlik Görevlisi", "Street Cleaner") },
            { Paint, ("Boyacı", "House Painter") },
            { Bus, ("Otobüs Şoförü", "Bus Driver") },
            { Dolmus, ("Dolmuşçu", "Dolmuş Driver") },
            { Valet, ("Vale", "Valet") },
            { Garage, ("Oto Tamirci", "Mechanic") },
            { Simit, ("Simitçi", "Simit Seller") },
            { Busking, ("Sokak Müzisyeni", "Street Musician") },
            { Farm, ("Çiftçi", "Farmer") },
            { Courier, ("Moto Kurye", "Moto Courier") },
            { Roadside, ("Yol Yardım Ustası", "Roadside Mechanic") },
            { Moving, ("Nakliyeci", "Mover") },
        };

        public static IEnumerable<string> AllIds => Names.Keys;

        private static bool En => LocalizationService.IsEnglish;

        public static string Name(string id) =>
            Names.TryGetValue(id, out var n) ? (En ? n.en : n.tr) : id;

        public static string Title(int level)
        {
            if (level >= 10) return En ? "Legend" : "Efsane";
            if (level >= 8) return En ? "Expert" : "Uzman";
            if (level >= 5) return En ? "Master" : "Usta";
            if (level >= 3) return En ? "Journeyman" : "Kalfa";
            return En ? "Apprentice" : "Çırak";
        }

        public static int LevelForXp(int xp)
        {
            int lvl = 1;
            for (int i = 1; i < LevelXp.Length; i++) if (xp >= LevelXp[i]) lvl = i + 1;
            return Mathf.Clamp(lvl, 1, MaxLevel);
        }

        public static int Xp(string id)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.careerIds == null) return 0;
            int i = d.careerIds.IndexOf(id);
            return i >= 0 && i < d.careerXp.Count ? d.careerXp[i] : 0;
        }

        public static int JobsDone(string id)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.careerIds == null) return 0;
            int i = d.careerIds.IndexOf(id);
            return i >= 0 && i < d.careerJobs.Count ? d.careerJobs[i] : 0;
        }

        public static int Level(string id) => LevelForXp(Xp(id));

        public static float PayMult(string id) => 1f + BonusPerLevel * (Level(id) - 1);

        /// <summary>XP still needed to reach the next level (0 at max level) and progress 0..1 inside the level.</summary>
        public static (int toNext, float progress01) NextLevelInfo(string id)
        {
            int xp = Xp(id);
            int lvl = LevelForXp(xp);
            if (lvl >= MaxLevel) return (0, 1f);
            int from = LevelXp[lvl - 1];
            int to = LevelXp[lvl];
            return (to - xp, Mathf.Clamp01((xp - from) / (float)Mathf.Max(1, to - from)));
        }

        /// <summary>Short line for the phone list, e.g. "⭐ Sv 3 Kalfa · +%10 · ⚡".</summary>
        public static string Badge(string id)
        {
            int lvl = Level(id);
            int pct = Mathf.RoundToInt((PayMult(id) - 1f) * 100f);
            string lv = En ? "Lv" : "Sv";
            GetRushHourMultiplier(id, out string rush);
            string rushTag = !string.IsNullOrEmpty(rush) ? $" · ⚡ {rush}" : string.Empty;
            return pct > 0 ? $"⭐ {lv} {lvl} {Title(lvl)} · +%{pct}{rushTag}" : $"⭐ {lv} {lvl} {Title(lvl)}{rushTag}";
        }

        /// <summary>
        /// Realistic Istanbul time-of-day surge/rush-hour pay multiplier:
        /// - Morning commute (07:00–10:00): Taxi, Bus, Dolmuş, Simit → +25%
        /// - Lunch/Dinner peak (12:00–14:30 &amp; 18:30–21:30): Pizza, Moto Courier, Valet → +30%
        /// - Night shift (22:00–05:00): Taxi, Roadside, Busking → +35%
        /// </summary>
        public static float GetRushHourMultiplier(string id, out string rushLabel)
        {
            rushLabel = string.Empty;
            DayNightCycle clock = DayNightCycle.Instance;
            if (clock == null) return 1f;
            float h = clock.CurrentHour;

            bool morningCommute = h >= 7f && h < 10f;
            bool mealPeak = (h >= 12f && h < 14.5f) || (h >= 18.5f && h < 21.5f);
            bool nightShift = h >= 22f || h < 5f;

            if (morningCommute && (id == Taxi || id == Bus || id == Dolmus || id == Simit))
            {
                rushLabel = En ? "Morning Rush +25%" : "Sabah Yoğunluğu +%25";
                return 1.25f;
            }
            if (mealPeak && (id == Pizza || id == Courier || id == Valet))
            {
                rushLabel = En ? "Peak Dinner/Lunch +30%" : "Yemek Saati Primi +%30";
                return 1.30f;
            }
            if (nightShift && (id == Taxi || id == Roadside || id == Busking))
            {
                rushLabel = En ? "Night Shift +35%" : "Gece Vardiyası +%35";
                return 1.35f;
            }
            return 1f;
        }

        /// <summary>
        /// Pays <paramref name="baseAmount"/> boosted by career level + Istanbul rush-hour surge + daily shift bonus,
        /// grants XP and boosts Credit Score on shift milestones.
        /// </summary>
        public static int Pay(string id, int baseAmount, bool countsAsJob = true)
        {
            if (baseAmount <= 0) return 0;
            float rushMult = GetRushHourMultiplier(id, out string rushLabel);

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            float shiftBonus = 1f;
            bool hitShiftMilestone = false;
            if (countsAsJob && d != null)
            {
                if (d.lastDailyJobDay != d.gameDayCount)
                {
                    d.lastDailyJobDay = d.gameDayCount;
                    d.dailyJobsCompletedToday = 0;
                }
                d.dailyJobsCompletedToday++;
                if (d.dailyJobsCompletedToday >= 3)
                {
                    shiftBonus = d.dailyJobsCompletedToday >= 6 ? 1.25f : 1.12f;
                }
                if (d.dailyJobsCompletedToday % 3 == 0)
                {
                    hitShiftMilestone = true;
                    BankEconomyService.AdjustCreditScore(10);
                }
            }

            int total = Mathf.Max(1, Mathf.RoundToInt(baseAmount * PayMult(id) * rushMult * shiftBonus));
            SaveManager.Instance?.AddMoney(total);
            AddXp(id, baseAmount, countsAsJob);

            if (!string.IsNullOrEmpty(rushLabel) && PlayerModeController.Instance != null)
            {
                VisualEffectsManager.SpawnFloatingText(
                    PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 2.3f,
                    $"⚡ {rushLabel}", new Color(0.28f, 0.96f, 0.72f), scale: 1.0f, duration: 1.4f);
            }
            if (hitShiftMilestone && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(En
                    ? $"💼 Shift Streak ({d.dailyJobsCompletedToday} jobs today)! Extra pay active & Credit Score +10 ({BankEconomyService.CreditScore})."
                    : $"💼 Mesai Serisi (bugün {d.dailyJobsCompletedToday} iş)! Ekstra mesai primi aktif & Kredi Notu +10 ({BankEconomyService.CreditScore}).");
            }
            return total;
        }

        /// <summary>XP is a third of the base pay (min 5). Shows a level-up toast when a level is gained.</summary>
        public static void AddXp(string id, int baseAmount, bool countsAsJob = true)
        {
            SaveManager sm = SaveManager.Instance;
            SaveData d = sm != null ? sm.Data : null;
            if (d == null || string.IsNullOrEmpty(id) || baseAmount <= 0) return;
            if (d.careerIds == null) d.careerIds = new List<string>();
            if (d.careerXp == null) d.careerXp = new List<int>();
            if (d.careerJobs == null) d.careerJobs = new List<int>();

            int i = d.careerIds.IndexOf(id);
            if (i < 0)
            {
                d.careerIds.Add(id);
                i = d.careerIds.Count - 1;
            }
            while (d.careerXp.Count <= i) d.careerXp.Add(0);
            while (d.careerJobs.Count <= i) d.careerJobs.Add(0);

            int before = LevelForXp(d.careerXp[i]);
            d.careerXp[i] += Mathf.Max(5, baseAmount / 3);
            if (countsAsJob) d.careerJobs[i]++;
            int after = LevelForXp(d.careerXp[i]);
            sm.Save();

            if (after > before)
            {
                int pct = Mathf.RoundToInt(BonusPerLevel * (after - 1) * 100f);
                GameFeelAudio.PlayMilestoneFanfare();
                PlayerModeController mode = PlayerModeController.Instance;
                if (mode != null)
                {
                    mode.RaiseStatusMessage(En
                        ? $"⭐ {Name(id)} level {after} — {Title(after)}! Pay on this job is now +{pct}%."
                        : $"⭐ {Name(id)} seviye {after} — {Title(after)}! Bu işte kazancın artık +%{pct}.");
                    VisualEffectsManager.SpawnFloatingText(mode.ActiveWorldPosition + Vector3.up * 2.6f,
                        En ? $"⭐ LEVEL {after}" : $"⭐ SEVİYE {after}", new Color(1f, 0.82f, 0.25f), scale: 1.25f, duration: 1.6f);
                }
            }
        }
    }
}
