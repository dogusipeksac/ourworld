#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode gigsdispatch: exercises Simit Stand, Busking, Moto Courier, Roadside Assistance, and Moving
    /// through public APIs at raised time scale, verifying realistic rules, refusals, progression &amp; 80–450 ₺ caps.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_gigsdispatch()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();

            SaveData d = SaveManager.Instance.Data;
            d.money = 2500;
            d.hasVehicleKeys = true;
            d.hasSimitPermit = false;
            d.hasMovingDolly = false;
            DayNightCycle clock = DayNightCycle.Instance;
            if (clock != null)
            {
                clock.SetTimeOfDay(8.5f); // Morning rush (07-10)
                // Let LivingCostSystem process any backward time-wrap day rollover before stamping bake day.
                yield return 0.15f;
            }
            d.simitStockFresh = 8;
            d.simitStockStale = 0;
            d.simitStockBakedGameHour = 8f;
            d.simitStockBakedDay = d.gameDayCount;
            d.buskingLastSongIndex = -1;
            d.buskingSameSongStreak = 0;

            // ================================================================= 1. SIMIT STAND
            _context = "simit";
            var morningClear = GigsSimitModel.EvaluateMarket(8.5f, NeighborhoodWeatherState.Clear, SimitZoneKind.PermittedSidewalk, 1, false);
            var quietRain = GigsSimitModel.EvaluateMarket(2.5f, NeighborhoodWeatherState.SummerShower, SimitZoneKind.PermittedSidewalk, 2, false);
            Note($"simit market: morningClear demand={morningClear.CombinedDemand:F2} conv={morningClear.PriceConversion:F2}, quietRainHigh demand={quietRain.CombinedDemand:F2} conv={quietRain.PriceConversion:F2}");
            if (morningClear.CombinedDemand <= quietRain.CombinedDemand)
                Note("BUG: simit morning/clear demand should exceed quiet/rainy demand");
            if (quietRain.PriceConversion >= morningClear.PriceConversion)
                Note("BUG: simit high price should reduce buyer conversion");

            // Fresh -> stale aging after 5 in-game hours
            GigsSimitModel.SyncStockFreshness(d, 13.5f, d.gameDayCount);
            Note($"simit aging after 5.5h: fresh={d.simitStockFresh}, stale={d.simitStockStale}");
            if (d.simitStockFresh != 0 || d.simitStockStale != 8)
                Note("BUG: fresh simits did not turn stale after >4 game hours");

            // Restock fresh simits (costs 48 TL)
            int moneyBeforeRestock = d.money;
            bool restocked = GigsSimitModel.TryRestockFresh(d, GigsSimitModel.RestockBatchCount, GigsSimitModel.RestockBatchCostTl, 8.5f, d.gameDayCount, out string restockFb);
            Note($"simit restock: ok={restocked} spent={moneyBeforeRestock - d.money} fresh={d.simitStockFresh} fb='{restockFb}'");
            if (!restocked || moneyBeforeRestock - d.money != GigsSimitModel.RestockBatchCostTl)
                Note("BUG: simit restock did not charge expected wholesale cost");

            StreetGigStation simitStation = FindGigStation(StreetGigKind.SimitStand);
            StreetGigStation buskStation = FindGigStation(StreetGigKind.Busking);
            if (simitStation == null || buskStation == null)
            {
                Note("BUG: street gig stations missing");
            }
            else
            {
                yield return WalkInto(simitStation.transform.position + simitStation.transform.forward * 1.4f);
                simitStation.ResetCooldownForTest();
                simitStation.Interact(Mode);
                yield return 0.5f;
                StreetGigPanel panel = StreetGigPanel.Instance;
                if (panel == null || !panel.IsOpen) Note("BUG: simit panel did not open");
                else
                {
                    // Test forbidden zone zabıta risk without permit
                    panel.SetSimitZone(SimitZoneKind.ForbiddenPrimePlaza);
                    int fines0 = d.simitZabitaFinesCount;
                    bool fined = panel.TriggerZabitaCheckNow();
                    Note($"simit zabita without permit: fined={fined} totalFines={d.simitZabitaFinesCount}");
                    if (!fined || d.simitZabitaFinesCount <= fines0) Note("BUG: zabita did not fine unpermitted prime plaza");

                    // Buy permit and set fair price
                    bool permitOk = panel.TryBuySimitPermit(out string permitFb);
                    Note($"simit permit: ok={permitOk} hasPermit={d.hasSimitPermit} fb='{permitFb}'");
                    if (!permitOk || !d.hasSimitPermit) Note("BUG: simit permit purchase failed");
                    panel.SetSimitPriceTier(1);

                    // Serve 6 orders cleanly at raised timeScale
                    Time.timeScale = 4f;
                    int[] ord = new int[4];
                    int attempts = 0;
                    while (panel.SimitServedCount < 6 && attempts++ < 20 && panel.IsOpen)
                    {
                        panel.GetCurrentSimitOrderCopy(ord);
                        int sum = ord[0] + ord[1] + ord[2] + ord[3];
                        if (sum == 0) { yield return 0.5f; continue; }
                        if (d.simitStockFresh + d.simitStockStale < ord[0])
                        {
                            panel.TryRestockSimit(true, out _);
                        }
                        for (int k = 0; k < 4; k++)
                            for (int c = 0; c < ord[k]; c++)
                                panel.AddSimitTrayItem(k);
                        panel.ServeSimitOrder();
                        yield return 0.25f;
                    }
                    // Let shift finish
                    float wSimit = 0f;
                    while (panel.IsOpen && wSimit < 18f) { yield return 0.5f; wSimit += 0.5f; }
                    Time.timeScale = 1f;
                    if (panel.IsOpen) panel.QuitIfOpen();
                    yield return 0.5f;

                    Note($"simit finished: served={panel.SimitServedCount} paid={simitStation.LastPaidTl} TL fresh={d.simitStockFresh} stale={d.simitStockStale} walkaways={panel.SimitWalkawaysCount} rating={d.simitRating:F2} shifts={d.simitShiftsDone} streak={d.gigDailyStreak}");
                    if (panel.SimitServedCount <= 0)
                        Note("BUG: simit served 0 customers");
                    if (simitStation.LastPaidTl < GigsProgression.MinCompletedRunPayoutTl || simitStation.LastPaidTl > GigsProgression.MaxRunPayoutTl)
                        Note($"BUG: simit payout {simitStation.LastPaidTl} outside 80-450 TL cap");
                }

                // ================================================================= 2. BUSKING
                _context = "busking";
                yield return WalkInto(buskStation.transform.position + buskStation.transform.forward * 1.4f);
                buskStation.ResetCooldownForTest();
                buskStation.Interact(Mode);
                yield return 0.5f;
                panel = StreetGigPanel.Instance;
                if (panel == null || !panel.IsOpen) Note("BUG: busking panel did not open");
                else
                {
                    int mBeforeInst = d.money;
                    bool instOk = panel.SelectBuskingInstrument(BuskingInstrument.Guitar, out string instFb);
                    Note($"busking guitar unlock: ok={instOk} spent={mBeforeInst - d.money} fb='{instFb}'");
                    if (!instOk || !GigsBuskingModel.IsInstrumentUnlocked(d, BuskingInstrument.Guitar))
                        Note("BUG: acoustic guitar did not unlock");

                    panel.SelectBuskingSong(0);
                    panel.StartBuskingPerformance();
                    float crowdStart = panel.BuskingCrowd01;
                    Time.timeScale = 3.5f;
                    float wBusk = 0f;
                    while (panel.IsOpen && wBusk < 18f)
                    {
                        int lane = panel.GetNextHittableBuskingLane();
                        if (lane >= 0) panel.PressBuskingLane(lane);
                        yield return 0.04f;
                        wBusk += 0.04f;
                    }
                    Time.timeScale = 1f;
                    if (panel.IsOpen) panel.QuitIfOpen();
                    yield return 0.5f;

                    Note($"busking finished: crowd {crowdStart:F2}->{panel.BuskingCrowd01:F2}, tips={panel.BuskingTipsCount} (last {panel.BuskingLastTipTl} TL), paid={buskStation.LastPaidTl} TL, rating={d.buskingRating:F2}");
                    if (panel.BuskingTipsCount <= 0) Note("BUG: busking dropped 0 coin tips");
                    if (panel.BuskingLastTipTl < 5 || panel.BuskingLastTipTl > 50) Note($"BUG: busking coin tip {panel.BuskingLastTipTl} outside 5-50 TL");
                    if (buskStation.LastPaidTl < GigsProgression.MinCompletedRunPayoutTl || buskStation.LastPaidTl > GigsProgression.MaxRunPayoutTl)
                        Note($"BUG: busking payout {buskStation.LastPaidTl} outside 80-450 TL cap");

                    // Verify repeated song fatigue
                    float fatiguePreview = GigsBuskingModel.PreviewSongFatigueMultiplier(d, 0);
                    Note($"busking repeat song 0 fatigue preview={fatiguePreview:F2}");
                    if (fatiguePreview >= 0.99f) Note("BUG: repeated song fatigue did not reduce multiplier");
                }
            }

            // ================================================================= 3. MOTO COURIER
            _context = "courier";
            OpenWorldDispatchJobs jobs = OpenWorldDispatchJobs.Instance;
            if (jobs == null) { Note("BUG: OpenWorldDispatchJobs missing"); yield break; }

            jobs.ForceFragileOnNextCourier = true;
            jobs.ForceNotHomeOnNextCourier = true;
            if (!jobs.TryStart(OpenWorldDispatchJobs.Kind.Courier))
            {
                Note("BUG: courier failed to start");
            }
            else
            {
                CourierParcel p0 = jobs.ActiveCourierParcel;
                if (p0 == null || !p0.IsFragile || p0.WeightKg <= 0f)
                    Note("BUG: courier parcel missing weight/fragile metadata");
                else
                {
                    bool impacted = jobs.ReportCourierImpact(0.45f);
                    Note($"courier fragile impact: ok={impacted} integrity={p0.Integrity:F0}% weight={p0.WeightKg:F1}kg size={p0.Size}");
                    if (!impacted || p0.Integrity >= 99f) Note("BUG: fragile parcel was not damaged by crash impact");
                }

                bool testedNotHome = false;
                int guard = 0;
                while (jobs.Active == OpenWorldDispatchJobs.Kind.Courier && guard++ < 8)
                {
                    yield return WalkInto(jobs.CurrentTargetPosition);
                    yield return InteractWithStop($"courier stop {guard}");
                    if (jobs.IsAwaitingNotHomeChoice)
                    {
                        bool resolved = jobs.ResolveCourierNotHome(leaveAtNeighbour: false, out string nhFb);
                        testedNotHome = resolved;
                        Note($"courier not-home retry later: ok={resolved} fb='{nhFb}'");
                        yield return 0.4f;
                    }
                }
                Note($"courier done: earned={jobs.LastCompletedRunEarnedTl} TL, notHomeResolved={d.courierNotHomeResolved}, rating={d.courierRating:F2}");
                if (!testedNotHome) Note("BUG: customer-not-home choice did not trigger");
                if (jobs.LastCompletedRunEarnedTl < GigsProgression.MinCompletedRunPayoutTl || jobs.LastCompletedRunEarnedTl > GigsProgression.MaxRunPayoutTl)
                    Note($"BUG: courier payout {jobs.LastCompletedRunEarnedTl} outside 80-450 TL cap");
            }

            // ================================================================= 4. ROADSIDE ASSISTANCE
            _context = "roadside";
            jobs.ForceNextRoadsideType = RoadsideCallType.TowNeeded;
            if (!jobs.TryStart(OpenWorldDispatchJobs.Kind.Roadside))
            {
                Note("BUG: roadside failed to start");
            }
            else
            {
                yield return WalkInto(jobs.CurrentTargetPosition);
                yield return InteractWithStop("roadside diagnose");
                if (!jobs.IsAwaitingRoadsideDiagnosis) Note("BUG: roadside did not enter diagnosis stage");
                else
                {
                    int wrong0 = d.roadsideWrongDiagnoses;
                    bool wrongAccepted = jobs.TryDiagnoseRoadside(RoadsideCallType.FlatTyre, out string wrongFb);
                    Note($"roadside wrong diagnosis: accepted={wrongAccepted} totalWrong={d.roadsideWrongDiagnoses} fb='{wrongFb}'");
                    if (wrongAccepted || d.roadsideWrongDiagnoses <= wrong0) Note("BUG: wrong roadside diagnosis was not refused/counted");

                    bool rightAccepted = jobs.TryDiagnoseRoadside(RoadsideCallType.TowNeeded, out string rightFb);
                    Note($"roadside right diagnosis: accepted={rightAccepted} fb='{rightFb}'");
                    if (!rightAccepted) Note("BUG: correct roadside diagnosis was refused");

                    int mBeforeFix = d.money;
                    Time.timeScale = 4f;
                    yield return 2.5f;
                    Time.timeScale = 1f;
                    int fixEarned = d.money - mBeforeFix;
                    Note($"roadside fix paid={fixEarned} TL rating={d.roadsideRating:F2} totalFixed={d.roadsideCarsFixed}");
                    if (fixEarned < GigsProgression.MinCompletedRunPayoutTl || fixEarned > GigsProgression.MaxRunPayoutTl)
                        Note($"BUG: roadside payout {fixEarned} outside 80-450 TL cap");
                }
                jobs.EndShift(false);
            }

            // ================================================================= 5. MOVING JOB
            _context = "moving";
            d.hasMovingDolly = false;
            jobs.ForceHeavyAndFragileOnNextMove = true;
            if (!jobs.TryStart(OpenWorldDispatchJobs.Kind.Moving))
            {
                Note("BUG: moving failed to start");
            }
            else
            {
                MovingCargoItem heavy = jobs.ActiveMovingItems.Count > 0 ? jobs.ActiveMovingItems[0] : null;
                if (heavy == null || heavy.Kind != MovingItemWeight.Heavy || heavy.LoadStepsRequired != 2)
                    Note("BUG: heavy moving item did not require 2 trips without dolly");
                else
                    Note($"moving heavy item '{heavy.NameTr}' requires {heavy.LoadStepsRequired} trips without dolly");

                yield return WalkInto(jobs.CurrentTargetPosition);
                // First lift of heavy item (step 1/2)
                yield return InteractWithStop("load heavy 1/2");
                if (heavy != null && heavy.LoadStepsDone != 1) Note("BUG: heavy item did not track partial 1/2 lift");
                // Second lift of heavy item (step 2/2)
                yield return InteractWithStop("load heavy 2/2");

                // Buy dolly for future heavy items & unload
                bool dollyOk = jobs.TryBuyMovingDolly(out string dollyFb);
                Note($"moving dolly: ok={dollyOk} hasDolly={d.hasMovingDolly} fb='{dollyFb}'");
                if (!dollyOk || !d.hasMovingDolly) Note("BUG: moving dolly purchase failed");

                // Load remaining 2 items (wait >0.3s between fragile loads so we test deliberate impact break separately)
                yield return 0.5f;
                yield return InteractWithStop("load fragile");
                yield return 0.5f;
                yield return InteractWithStop("load standard");

                // Simulate rough driving impact breaking fragile item
                int broken0 = d.movingBrokenItems;
                bool brokeFragile = jobs.ReportMovingImpact(0.75f);
                Note($"moving fragile break test: broke={brokeFragile} totalBroken={d.movingBrokenItems}");
                if (!brokeFragile || d.movingBrokenItems <= broken0) Note("BUG: fragile moving item did not break on impact");

                // Drive car to destination & unload
                Vector3 dest = jobs.CurrentTargetPosition;
                yield return EnsureDriving();
                if (Mode.CurrentVehicle != null)
                {
                    Vector3 near = SedanVehicleController.FindClearSpot(Mode.CurrentVehicle, dest + (Mode.ActiveWorldPosition - dest).normalized * 9f, Mode.CurrentVehicle.transform.rotation);
                    Mode.CurrentVehicle.TeleportAndReset(near + Vector3.up * 0.3f, Mode.CurrentVehicle.transform.rotation);
                    yield return 1.5f;
                    Mode.TryExitVehicle();
                    yield return 1.0f;
                }
                yield return WalkInto(dest);
                for (int u = 0; u < 5 && jobs.Active == OpenWorldDispatchJobs.Kind.Moving; u++)
                {
                    yield return 0.4f;
                    yield return InteractWithStop($"unload {u + 1}");
                }
                Note($"moving done: earned={jobs.LastCompletedRunEarnedTl} TL stars={jobs.LastMovingCustomerStars:F2} rating={d.movingRating:F2} totalMoves={d.movingJobsDone}");
                if (jobs.LastCompletedRunEarnedTl < GigsProgression.MinCompletedRunPayoutTl || jobs.LastCompletedRunEarnedTl > GigsProgression.MaxRunPayoutTl)
                    Note($"BUG: moving payout {jobs.LastCompletedRunEarnedTl} outside 80-450 TL cap");
            }

            // ================================================================= 6. STREAKS & CONTRACT UNLOCKS
            _context = "progression";
            int streakBefore = d.gigDailyStreak;
            d.gameDayCount++;
            int streakAfter = GigsProgression.RegisterDailyActivity();
            CareerSystem.AddXp(CareerSystem.Courier, 1600, countsAsJob: false);
            GigContractTier unlockedTier = GigsProgression.GetUnlockedContractTier(CareerSystem.Courier);
            Note($"progression: dailyStreak {streakBefore}->{streakAfter}, courierLv={CareerSystem.Level(CareerSystem.Courier)}, contractTier={unlockedTier}, totalEarned={d.gigTotalEarnedTl} TL, bestRun={d.gigBestSingleRunTl} TL");
            if (streakAfter != streakBefore + 1) Note("BUG: daily streak did not increment on next game day");
            if (unlockedTier < GigContractTier.Express) Note("BUG: higher career level did not unlock Express contract tier");

            Time.timeScale = 1f;
            _context = "done";
            Note("gigsdispatch bot done");
        }

        private static StreetGigStation FindGigStation(StreetGigKind kind)
        {
            for (int i = 0; i < StreetHustleSystem.Stations.Count; i++)
            {
                StreetGigStation st = StreetHustleSystem.Stations[i];
                if (st != null && st.Kind == kind) return st;
            }
            return null;
        }
    }
}
#endif
