#if UNITY_EDITOR
using System.Collections;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static void CheckEconomyPayout(string activity, int payout, int expected, bool longActivity = false)
        {
            int limit = longActivity ? 2000 : 600;
            Note($"{activity}: {payout} ₺ (expected {expected}, limit {limit})");
            if (payout != expected || payout < 0 || payout > limit)
                Note($"BUG: {activity} payout {payout} ₺; expected {expected}, limit {limit}");
        }

        private static IEnumerator Play_economybalance()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();

            // Fresh catches, neutral market, starter fishing mastery.
            // The 3 kg tuna is a valuation boundary case, below the legal landing size.
            _context = "fish valuation";
            var catalog = FishingSimulationEconomy.Catalog;
            CheckEconomyPayout("Tuna 3 kg", Mathf.RoundToInt(FishingSimulationEconomy.CalculateFishValue(3f, catalog[13].BasePrice)), 600, true);
            CheckEconomyPayout("Tuna 60 kg", Mathf.RoundToInt(FishingSimulationEconomy.CalculateFishValue(60f, catalog[13].BasePrice)), 600, true);
            CheckEconomyPayout("Catfish 10 kg", Mathf.RoundToInt(FishingSimulationEconomy.CalculateFishValue(10f, catalog[6].BasePrice)), 210);
            CheckEconomyPayout("Swordfish 50 kg", Mathf.RoundToInt(FishingSimulationEconomy.CalculateFishValue(50f, catalog[9].BasePrice)), 390, true);

            _context = "race valuation";
            CheckEconomyPayout("Drift 2000", NightRacingAndDriftManager.CalculateDriftPrize(2000), 70);
            CheckEconomyPayout("Drift 5000", NightRacingAndDriftManager.CalculateDriftPrize(5000), 116);
            CheckEconomyPayout("Drift below threshold", NightRacingAndDriftManager.CalculateDriftPrize(399), 0);
            CheckEconomyPayout("Drift maximum", NightRacingAndDriftManager.CalculateDriftPrize(50000), 180);
            CheckEconomyPayout("Tier 0 race", NightRacingAndDriftManager.CalculateRacePrize(NightRacingAndDriftManager.CalculateRaceEntryFee(0), 0), 230);
            CheckEconomyPayout("Tier 2 race", NightRacingAndDriftManager.CalculateRacePrize(NightRacingAndDriftManager.CalculateRaceEntryFee(2), 2), 400);

            _context = "work valuation";
            CheckEconomyPayout("Business order level 1", PlayerBusinessEmpireManager.CalculateOrderPay(1, true), 15);
            CheckEconomyPayout("Incorrect business order", PlayerBusinessEmpireManager.CalculateOrderPay(1, false), 0);
            // Oil, brakes and plugs; starter tools, perfect satisfaction, neutral reputation.
            int repair = KuzeyyakaAutoServiceComplex.CalculateRepairPay(145 + 190 + 170, 1f, 1f, 100f, 1f, 1f);
            int tip = KuzeyyakaAutoServiceComplex.CalculateRepairTip(repair);
            CheckEconomyPayout("Three-fault car including tip", repair + tip, 413);
        }
    }
}
#endif
