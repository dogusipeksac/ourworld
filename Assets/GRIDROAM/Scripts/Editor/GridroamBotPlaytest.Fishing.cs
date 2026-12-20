#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_fishing()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            var fish = LakeFishingController.Instance;
            var d = FishingSimulationEconomy.Data;
            if (fish == null || d == null) { Note("BUG: fishing unavailable"); yield break; }

            _context = "fight";
            float oldScale = Time.timeScale;
            int snaps = d.fishingSnapped;
            int released = d.fishingReleased;
            int catches = d.totalFishCaught;
            d.fishingRodLevel = 1;
            d.fishingLineTier = 0;
            try
            {
                Time.timeScale = 3;
                fish.BeginFishing(Mode);
                fish.SetDrag(1);
                for (int i = 0; i < 120 && d.fishingSnapped == snaps; i++)
                {
                    fish.SetReeling(fish.HasBite);
                    yield return .25f;
                }
                Note($"snap count {snaps} -> {d.fishingSnapped}, tension {fish.LineTension:0.00}");
                if (d.fishingSnapped == snaps) Note("BUG: locked drag did not snap line");
                fish.SetDrag(.55f);
                for (int i = 0; i < 200 && d.totalFishCaught == catches && d.fishingReleased == released; i++)
                {
                    fish.SetReeling(fish.HasBite && (!fish.FishRunning || fish.LineTension < .10f));
                    yield return .25f;
                }
                Note($"landings {catches} -> {d.totalFishCaught}, releases {released} -> {d.fishingReleased}");
                if (d.totalFishCaught == catches && d.fishingReleased == released) Note("BUG: controlled fight never landed fish");
            }
            finally
            {
                fish.StopFishing();
                Time.timeScale = oldScale;
            }

            _context = "catch rules and market";
            FishingSimulationEconomy.SellAllCoolerFish(Vector3.zero);
            d.fishingDay = -1;
            d.fishingKeepUndersized = false;
            d.fishingCoolerTier = 0;
            var carp = FishingSimulationEconomy.Catalog[0];
            int prior = d.fishingReleased;
            int small = FishingSimulationEconomy.RecordCatch(carp, .01f, false, out _);
            if (small != 0 || d.fishingReleased != prior + 1) Note("BUG: undersized fish not released");
            int xp = d.fishingXp;
            float pb = d.fishBestWeights[0];
            float weight = Mathf.Max(pb + .1f, carp.MinWeightKg);
            int expectedCatchValue = Mathf.RoundToInt(FishingSimulationEconomy.CalculateFishValue(weight, FishingSimulationEconomy.GetLiveUnitPrice(0)));
            int catchValue = FishingSimulationEconomy.RecordCatch(carp, weight, false, out bool record);
            if (catchValue != expectedCatchValue) Note("BUG: catch paid weight cap");
            for (int i = 0; i < 4; i++) FishingSimulationEconomy.RecordCatch(carp, 1f, false, out _);
            var trout = FishingSimulationEconomy.Catalog[2];
            FishingSimulationEconomy.RecordCatch(trout, 1f, false, out _);
            int full = FishingSimulationEconomy.GetCoolerFishCount();
            int refused = FishingSimulationEconomy.RecordCatch(trout, 1f, false, out _);
            if (full != FishingSimulationEconomy.CoolerCapacity || refused != 0) Note("BUG: cooler limit");
            int price = FishingSimulationEconomy.GetLiveUnitPrice(0);
            int cash = d.money;
            int sale1 = FishingSimulationEconomy.SellSingleSpecies(0, 1, Vector3.zero);
            int sale2 = FishingSimulationEconomy.SellSingleSpecies(0, 1, Vector3.zero);
            int newPrice = FishingSimulationEconomy.GetLiveUnitPrice(0);
            Note($"cooler {full}/{FishingSimulationEconomy.CoolerCapacity}; sales {sale1}/{sale2}; kg price {price}->{newPrice}; cash {cash}->{d.money}; XP {xp}->{d.fishingXp}; PB {pb:0.00}->{d.fishBestWeights[0]:0.00}");
            if (newPrice >= price || sale1 <= sale2 || d.money <= cash) Note("BUG: market supply or payout");
            if (!record || d.fishBestWeights[0] <= pb || d.fishingXp <= xp) Note("BUG: journal or progression");

            _context = "heavy catch valuation";
            FishingSimulationEconomy.SellAllCoolerFish(Vector3.zero);
            d.fishingDay = -1;
            var tuna = FishingSimulationEconomy.Catalog[13];
            float tunaWeight = Mathf.Max(60f, d.fishBestWeights[13] + .1f);
            int tunaPrice = FishingSimulationEconomy.GetLiveUnitPrice(13);
            int tunaValue = FishingSimulationEconomy.RecordCatch(tuna, tunaWeight, true, out bool tunaRecord);
            int tunaQuote = FishingSimulationEconomy.QuoteSpecies(13, 1);
            Note($"Tuna {tunaWeight:0.0} kg: catch value {tunaValue}, live quote {tunaQuote}, record {d.fishBestWeights[13]:0.0} kg");
            if (tunaValue != 3 * tunaPrice || tunaQuote != 3 * FishingSimulationEconomy.GetLiveUnitPrice(13))
                Note("BUG: heavy catch valuation exceeds paid weight cap");
            if (!tunaRecord || !Mathf.Approximately(d.fishBestWeights[13], tunaWeight) || !Mathf.Approximately(d.fishingStockKg[13], tunaWeight))
                Note("BUG: heavy catch record or stock weight changed");
        }
    }
}
#endif
