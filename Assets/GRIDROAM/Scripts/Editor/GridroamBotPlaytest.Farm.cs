#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.World;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static void FarmAdvance(float hours)
        {
            SaveData d = SaveManager.Instance.Data;
            float total = DayNightCycle.Instance.CurrentHour + hours;
            d.gameDayCount += Mathf.FloorToInt(total / 24f);
            DayNightCycle.Instance.SetTimeOfDay(Mathf.Repeat(total, 24f));
            foreach (var plot in FarmPlotInteractable.AllPlots) plot.TickFarm();
        }

        private static IEnumerator Play_farm()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            _context = "farm";
            SaveData d = SaveManager.Instance.Data;
            if (DayNightCycle.Instance == null) { Note("BUG: missing game clock"); yield break; }
            FarmPlotInteractable plot = FarmPlotInteractable.AllPlots.Find(p => p.CurrentCrop == FarmCropType.None);
            if (plot == null) { Note("BUG: no empty farm plot"); yield break; }
            SaveManager.Instance.AddMoney(3000);
            d.hasAutoSprinkler = false;
            FarmCropType crop = FarmCropType.Wheat;
            if (!FarmRealism.CanPlant(crop))
                FarmAdvance((30 - d.gameDayCount % 30) * 24);
            if (!plot.TryPlantQuick(crop)) { Note("BUG: planting refused"); yield break; }
            plot.TryWaterQuick();
            float wet = plot.SoilMoisture;
            FarmAdvance(48);
            Note($"soil moisture {wet:F2}->{plot.SoilMoisture:F2}; growth={plot.GrowthProgress:F3}, pests={plot.Pests:F2}, weeds={plot.Weeds:F2}");
            if (plot.SoilMoisture >= wet || plot.GrowthProgress <= 0 || plot.Pests <= 0) Note("BUG: soil simulation");
            for (int i = 0; i < 120 && !plot.IsRipe; i++)
            {
                plot.TryWaterQuick();
                plot.TryTendQuick();
                FarmAdvance(12);
            }
            if (!plot.TryHarvestQuick(out int qty, out _)) { Note("BUG: harvest did not mature"); yield break; }
            Note($"harvest grade={plot.LastHarvestGrade}, quantity={qty}, soil={plot.SoilFertility:F2}");
            while (!FarmRealism.CanPlant(crop)) FarmAdvance(24);
            float fertility = plot.SoilFertility;
            if (!plot.TryPlantQuick(crop) || plot.SoilFertility >= fertility) Note("BUG: rotation penalty");
            Note($"repeat fertility {fertility:F2}->{plot.SoilFertility:F2}");
            int sale = FarmEconomyManager.SellSingleItem(FarmItem.Wheat, qty, plot.transform.position);
            Note($"sale={sale} TL");
            if (sale <= 0) Note("BUG: no sale");
            yield return 1f;
        }
    }
}
#endif
