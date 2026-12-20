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
            GameObject driftGround = null, driftWall = null;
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
                int expectedPrize = racing.PrizePool;
                for (int i = 0; i < 8 && racing.IsRaceActive; i++)
                {
                    car.TeleportAndReset(racing.NextCheckpoint + Vector3.up * .25f, Quaternion.identity);
                    yield return .6f;
                }
                Note($"Race fee={d.racingLastFee} prize={d.racingLastPrize}");
                if (racing.IsRaceActive || d.racingLastPrize != expectedPrize) Note("BUG: checkpoint race prize missing");
                racing.CancelActiveEvent();

                _context = "drift";
                before = d.money;
                racing.StartNightEvent(NightRaceMode.DriftChallenge);
                if (!racing.IsRaceActive || before - d.money != 40)
                {
                    Note("BUG: drift entry failed");
                    yield break;
                }
                // The editor bot runner advances on editor updates, not Unity coroutines.
                // Use normal game speed and sample once per physics tick.
                Time.timeScale = 1f;
                Rigidbody body = car.GetComponent<Rigidbody>();
                if (body == null) { Note("BUG: drift rigidbody missing"); yield break; }
                Vector3 returnPosition = body.position;
                Quaternion returnRotation = body.rotation;
                // Isolated, flat test ground above the traffic and buildings.
                Vector3 center = new Vector3(72f, 100f, 135f);
                driftGround = GameObject.CreatePrimitive(PrimitiveType.Cube);
                driftGround.transform.position = center - Vector3.up * .5f;
                driftGround.transform.localScale = new Vector3(80f, 1f, 80f);
                car.TeleportAndReset(center + Vector3.up * .35f, Quaternion.identity);
                yield return 1f;
                float start = Time.fixedTime;
                float tick = -1f;
                while (Time.fixedTime - start < 4f && racing.IsRaceActive)
                {
                    if (Time.fixedTime != tick)
                    {
                        tick = Time.fixedTime;
                        body.angularVelocity = Vector3.up * 1.5f;
                        Vector3 forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;
                        body.linearVelocity = Quaternion.AngleAxis(40f, Vector3.up) * forward * 13.9f;
                    }
                    yield return null;
                }
                Note($"Drift pending={racing.DriftPendingScore:F0} combo={racing.DriftCombo:F2}");
                if (racing.DriftPendingScore <= 0f || racing.DriftCombo <= 1.5f)
                    Note("BUG: sustained drift did not score or grow combo");
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                yield return 2f;
                float banked = racing.DriftBankedScore;
                if (banked <= 0f) Note("BUG: drift score did not bank");

                // Build another combo, then drive into a real static collider.
                start = Time.fixedTime;
                tick = -1f;
                while (Time.fixedTime - start < 2f && racing.IsRaceActive)
                {
                    if (Time.fixedTime != tick)
                    {
                        tick = Time.fixedTime;
                        body.angularVelocity = Vector3.up * 1.5f;
                        Vector3 forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;
                        Vector3 direction = Quaternion.AngleAxis(40f, Vector3.up) * forward;
                        body.linearVelocity = direction * 13.9f;
                    }
                    yield return null;
                }
                if (racing.DriftCombo <= 1f) Note("BUG: second combo missing");
                Vector3 impactDirection = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).normalized;
                driftWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                driftWall.transform.SetPositionAndRotation(body.position + impactDirection * 5f + Vector3.up,
                    Quaternion.LookRotation(impactDirection));
                driftWall.transform.localScale = new Vector3(12f, 4f, 1f);
                Physics.SyncTransforms();
                body.angularVelocity = Vector3.zero;
                body.linearVelocity = impactDirection * 13.9f;
                float collisionDeadline = Time.time + 1.2f;
                bool broken = false;
                while (Time.time < collisionDeadline && racing.IsRaceActive)
                {
                    if (racing.DriftCombo <= 1.01f && racing.DriftPendingScore < 1f)
                    {
                        broken = true;
                        break;
                    }
                    yield return null;
                }
                Note($"Drift collision reset={broken} banked={racing.DriftBankedScore:F0}");
                if (!broken || Mathf.Abs(racing.DriftBankedScore - banked) > .1f)
                    Note("BUG: collision did not discard only the unbanked combo");
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                Time.timeScale = 3f;
                float finishDeadline = Time.realtimeSinceStartup + 40f;
                while (racing.IsRaceActive && Time.realtimeSinceStartup < finishDeadline) yield return .5f;
                car.TeleportAndReset(returnPosition, returnRotation);
                Object.Destroy(driftWall);
                Object.Destroy(driftGround);
                Note($"Drift fee={d.racingLastFee} score={d.racingLastScore} prize={d.racingLastPrize}");
                if (racing.IsRaceActive || d.racingLastScore <= 0 || d.racingLastPrize != NightRacingAndDriftManager.CalculateDriftPrize(d.racingLastScore))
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
                if (driftWall != null) Object.Destroy(driftWall);
                if (driftGround != null) Object.Destroy(driftGround);
                Time.timeScale = oldScale;
            }
        }
    }
}
#endif
