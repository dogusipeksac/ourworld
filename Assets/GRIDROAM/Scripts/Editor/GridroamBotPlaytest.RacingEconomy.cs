#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_racingeconomy()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            var sm = SaveManager.Instance;
            var d = sm.Data;
            var racing = NightRacingAndDriftManager.Instance;
            var business = PlayerBusinessEmpireManager.Instance;
            var property = RealEstatePortfolioManager.Instance;
            if (racing == null || business == null || property == null)
            {
                Note("BUG: racing/economy manager missing");
                yield break;
            }
            sm.AddMoney(10000);
            d.hasVehicleKeys = true;
            float oldScale = Time.timeScale;
            try
            {
                Time.timeScale = 3f;
                _context = "race";
                int before = d.money;
                racing.StartNightEvent(NightRaceMode.AydosRival1v1);
                var car = PlayerModeController.Instance.CurrentVehicle;
                if (!racing.IsRaceActive || car == null)
                {
                    Note("BUG: race start refused");
                    yield break;
                }
                if (before - d.money != d.racingLastFee) Note("BUG: race entry fee mismatch");
                for (int i = 0; i < 8 && racing.IsRaceActive; i++)
                {
                    car.TeleportAndReset(racing.NextCheckpoint + Vector3.up * .25f, Quaternion.identity);
                    yield return .6f;
                }
                Note($"Race fee={d.racingLastFee} prize={d.racingLastPrize}");
                if (racing.IsRaceActive || d.racingLastPrize <= d.racingLastFee) Note("BUG: checkpoint race prize missing");
                racing.CancelActiveEvent();

                _context = "drift";
                before = d.money;
                racing.StartNightEvent(NightRaceMode.DriftChallenge);
                if (!racing.IsRaceActive || before - d.money != 40) Note("BUG: drift entry failed");
                // Controlled velocity samples through the actual rigidbody; no direct score injection.
                Rigidbody body = car.GetComponent<Rigidbody>();
                for (int i = 0; body != null && i < 12 && racing.IsRaceActive; i++)
                {
                    car.TeleportAndReset(new Vector3(72f, .4f, 135f), Quaternion.identity);
                    body.linearVelocity = new Vector3(9f, 0f, 12f);
                    yield return .25f;
                }
                yield return 76f;
                Note($"Drift fee={d.racingLastFee} score={d.racingLastScore} prize={d.racingLastPrize}");
                if (racing.IsRaceActive || d.racingLastScore <= 0 || (d.racingLastScore < 400 && d.racingLastPrize != 0))
                    Note("BUG: invalid drift result");

                _context = "investment";
                EconomyInvestmentLedger.Tick();
                if (!PlayerBusinessEmpireManager.IsOwned(0) && !business.TryBuyBusiness(0, out _))
                    Note("BUG: business purchase failed");
                if (!RealEstatePortfolioManager.IsOwned(0) && !property.TryBuyProperty(0, out _))
                    Note("BUG: property purchase failed");
                if (!RealEstatePortfolioManager.IsRentedOut(0)) property.ToggleRentOut(0, out _);
                int gross = d.ownerEconomyGross, costs = d.ownerEconomyCosts;
                int pending = d.businessPendingCash + d.ownerRentPending;
                d.gameDayCount += 7;
                EconomyInvestmentLedger.Tick();
                int income = d.ownerEconomyGross - gross, upkeep = d.ownerEconomyCosts - costs;
                int net = d.businessPendingCash + d.ownerRentPending - pending;
                Note($"Week gross={income} upkeep={upkeep} net={net} event={d.ownerEconomyEvent}");
                if (income <= 0 || upkeep <= 0 || net != income - upkeep || d.ownerEconomyEvent == 0)
                    Note("BUG: weekly ledger mismatch");
                int saleBusiness = business.SellBusiness(0), saleProperty = property.SellProperty(0);
                Note($"Resale business={saleBusiness} property={saleProperty}");
                if (saleBusiness <= 0 || saleBusiness >= PlayerBusinessEmpireManager.Catalog[0].BuyPrice ||
                    saleProperty <= 0 || saleProperty >= RealEstatePortfolioManager.Catalog[0].BuyPrice)
                    Note("BUG: resale not partial value");
            }
            finally
            {
                racing.CancelActiveEvent();
                Time.timeScale = oldScale;
            }
        }
    }
}
#endif
