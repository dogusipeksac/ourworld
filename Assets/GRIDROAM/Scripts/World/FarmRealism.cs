using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public static class FarmRealism
    {
        public static float Hour => (FarmEconomyManager.Data?.gameDayCount ?? 0) * 24f +
            (DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 9f);
        public static float SecondsPerHour => DayNightCycle.Instance != null ? DayNightCycle.Instance.RealSecondsPerGameHour : 60f;
        public static int Season => Mathf.Max(0, Mathf.FloorToInt(Hour / 24f)) / 30 % 4;
        public static string SeasonName(bool en) => Season switch
        {
            0 => en ? "Spring" : "İlkbahar",
            1 => en ? "Summer" : "Yaz",
            2 => en ? "Autumn" : "Sonbahar",
            _ => en ? "Winter" : "Kış"
        };

        // Responsive session-friendly growing-season days (fast enough to experience full seed->harvest->market cycles in-session!).
        public static float GrowthDays(FarmCropType crop) => crop switch
        {
            FarmCropType.Strawberry => 2.2f,
            FarmCropType.Tomato     => 2.6f,
            FarmCropType.Pepper     => 2.9f,
            FarmCropType.Watermelon => 3.1f,
            FarmCropType.Eggplant   => 3.2f,
            FarmCropType.Corn       => 3.6f,
            FarmCropType.Sunflower  => 3.8f,
            FarmCropType.Wheat      => 4.2f,
            FarmCropType.Grape      => 4.8f,
            FarmCropType.Olive      => 5.5f,
            _                       => 2.8f
        };

        public static bool CanPlant(FarmCropType crop)
        {
            if (crop == FarmCropType.None) return false;
            if (crop == FarmCropType.Wheat) return Season == 0 || Season == 2;
            if (crop == FarmCropType.Olive || crop == FarmCropType.Grape) return Season != 3;
            return Season <= 1;
        }

        public static bool TryTractor(out string message)
        {
            SaveData d = FarmEconomyManager.Data;
            bool en = LocalizationService.IsEnglish;
            message = en ? "Tractor requires level 3 and 900 ₺." : "Traktör için seviye 3 ve 900 ₺ gerekli.";
            if (d == null) return false;
            if (!d.farmTractor)
            {
                if (FarmEconomyManager.GetFarmLevel() < 3 || !SaveManager.Instance.TrySpend(900)) return false;
                d.farmTractor = true;
                FarmEconomyManager.RecordSeedSpent(900);
                SaveManager.Instance.Save();
            }
            if (d.farmTractorPaidDay != d.gameDayCount)
            {
                message = en ? "Tractor fuel needs 20 ₺." : "Traktör yakıtı için 20 ₺ gerekli.";
                if (!SaveManager.Instance.TrySpend(20)) return false;
                d.farmTractorPaidDay = d.gameDayCount;
                FarmEconomyManager.RecordSeedSpent(20);
                SaveManager.Instance.Save();
            }
            message = en ? "Tractor ready." : "Traktör hazır.";
            return true;
        }

        public static bool IrrigationActive()
        {
            SaveData d = FarmEconomyManager.Data;
            if (d == null || !d.hasAutoSprinkler) return false;
            if (d.farmIrrigationPaidDay == d.gameDayCount) return true;
            if (!SaveManager.Instance.TrySpend(12)) return false;
            d.farmIrrigationPaidDay = d.gameDayCount;
            FarmEconomyManager.RecordSeedSpent(12);
            return true;
        }
    }
}
