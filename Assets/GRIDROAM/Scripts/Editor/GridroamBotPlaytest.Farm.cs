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
            foreach (var animal in FarmAnimalController.AllAnimals) animal.TickFarm();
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
            var animals = Object.FindObjectsByType<FarmAnimalController>(FindObjectsInactive.Include);
            if (animals.Length == 0) Note("BUG: no animals");
            else
            {
                var animal = animals[0];
                if (!animal.gameObject.activeInHierarchy) { animal.gameObject.SetActive(true); Note("animal was culled (far from player), re-enabled for test"); }
                yield return 0.5f;
                d.invAnimalFeed += 10;
                animal.TryCollectProduct();
                FarmAdvance(24); animal.TickFarm();
                Note($"animal before care health={animal.Health:F2} feed={animal.FeedLevel:F2} water={animal.WaterLevel:F2}");
                for (int i = 0; i < 36 && (!animal.IsProductReady || animal.Health < .35f); i++) { animal.TryFeedAndWater(); FarmAdvance(12); animal.TickFarm(); }
                animal.TryFeedAndWater();
                int products = animal.TryCollectProduct();
                Note($"animal yield={products}, health={animal.Health:F2}, happiness={animal.Happiness:F2}");
                if (products <= 0) Note("BUG: animal yield missing");
            }
            if (!FarmProductionManager.IsOwned(FarmMachineKind.Dairy)) FarmProductionManager.TryBuyMachine(FarmMachineKind.Dairy, out _);
            FarmEconomyManager.AddAnimalProduct(FarmAnimalKind.Cow, 3);
            if (!FarmProductionManager.TryStart(FarmItem.Yogurt, out string feedback)) Note("BUG: processing " + feedback);
            else
            {
                FarmAdvance(12);
                int processed = FarmProductionManager.Collect(FarmMachineKind.Dairy, out _);
                Note($"processed={processed}");
                if (processed <= 0) Note("BUG: processing never finished");
            }
            int sale = FarmEconomyManager.SellSingleItem(FarmItem.Wheat, qty, plot.transform.position);
            Note($"sale={sale} TL");
            if (sale <= 0) Note("BUG: no sale");
            var orders = FarmOrderManager.EnsureOrders();
            var order = orders[0];
            if (!FarmOrderManager.IsActive(order)) { FarmAdvance(3); orders = FarmOrderManager.EnsureOrders(); order = orders[0]; }
            long deadline = order.readyAtUtc;
            Note($"order deadline seconds={FarmClock.SecondsUntil(deadline):F0}");
            FarmAdvance(96);
            if (FarmOrderManager.TryDeliver(0, out _)) Note("BUG: expired order delivered");
            Note($"expired deadline={deadline}, next={order.readyAtUtc}, active={FarmOrderManager.IsActive(order)}");
            FarmAdvance(4);
            orders = FarmOrderManager.EnsureOrders();
            order = orders[0];
            if (FarmOrderManager.IsActive(order))
            {
                for (int i = 0; i < order.items.Count; i++)
                {
                    FarmItem item = (FarmItem)order.items[i];
                    int missing = Mathf.Max(0, order.counts[i] - FarmItems.Count(d, item));
                    FarmItems.Add(d, item, missing);
                }
                int before = d.money;
                if (!FarmOrderManager.TryDeliver(0, out string delivery)) Note("BUG: valid order refused " + delivery);
                Note($"order paid {d.money - before} TL");
            }
            else Note("BUG: replacement order missing");
            yield return 1f;
        }
    }
}
#endif
