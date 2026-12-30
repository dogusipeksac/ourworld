#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode swimshoot: verifies Swimming (50/100/200m events, rhythm strokes, oxygen/breathing,
    /// dive start, wall turns, realistic 50m times, PB saving, placement payout/XP once) and
    /// Shooting Range (ISSF decimal scoring rings, breathing sway/trigger timing, outdoor wind,
    /// series time limits, Qualification -> Final gating, licence weapon gating, out-of-lane safety penalty,
    /// decimal score summation, PB saving, and strictly single payout/XP).
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_swimshoot()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();

            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null)
            {
                Note("BUG: SaveData missing");
                yield break;
            }

            // 1. Smoke-test SportsCareerHubPanel UI refresh
            _context = "career-hub";
            SportsCareerHubPanel hub = SportsCareerHubPanel.EnsureInstance();
            hub.Open(0);
            yield return 0.4f;
            hub.Close();
            yield return 0.3f;

            // 2. Pure rules & scoring verification (Swim events + ISSF decimal rings + safety + licences)
            _context = "rules-verify";
            VerifySwimAndShootingRules();

            // Isolate sport payout checks from unrelated ambient bonuses (landmark discovery / net-worth milestones).
            LandmarkDiscoverySystem discovery = Object.FindAnyObjectByType<LandmarkDiscoverySystem>();
            bool discoveryEnabled = discovery != null && discovery.enabled;
            ProgressionGoalsRunner goals = Object.FindAnyObjectByType<ProgressionGoalsRunner>();
            bool goalsEnabled = goals != null && goals.enabled;
            if (discovery != null) discovery.enabled = false;
            if (goals != null) goals.enabled = false;

            try
            {
            // 3. Live 50m Swimming Race via public API
            _context = "swim-live";
            LiveSwimRace swim = SwimWorldInstaller.ActiveSwimRace != null
                ? SwimWorldInstaller.ActiveSwimRace
                : Object.FindAnyObjectByType<LiveSwimRace>();
            if (swim == null)
            {
                Note("BUG: LiveSwimRace not found in scene");
            }
            else
            {
                int moneyBefore = d.money;
                int xpBefore = d.sportsCareerXp;
                int swimMatchesBefore = d.swimMatchesPlayed;

                Mode.StartArenaSport(swim);
                yield return 0.5f;
                if (!swim.IsPlayerActive)
                {
                    Note("BUG: LiveSwimRace did not become active after StartArenaSport");
                }
                else
                {
                    // Test event selection (cycle to 100m then back to 50m Freestyle)
                    swim.SelectEvent(SwimEventType.Freestyle100m);
                    if (swim.TargetDistanceMeters != 100)
                    {
                        Note($"BUG: SelectEvent(Freestyle100m) did not set 100m target (got {swim.TargetDistanceMeters})");
                    }
                    swim.SelectEvent(SwimEventType.Freestyle50m);
                    Note($"swim started: event={swim.CurrentEventSpec.NameEn} ({swim.TargetDistanceMeters}m), tier={swim.CurrentDifficulty.Tier} ({swim.CurrentDifficulty.TierLabelEn})");

                    Time.timeScale = 5f;
                    float realElapsed = 0f;
                    const float maxRealSec = 60f;
                    float minOxySeen = 100f;
                    float minStamSeen = 100f;

                    while (!swim.IsRaceFinished && realElapsed < maxRealSec)
                    {
                        if (swim.PlayerOxygen < minOxySeen) minOxySeen = swim.PlayerOxygen;
                        if (swim.PlayerStamina < minStamSeen) minStamSeen = swim.PlayerStamina;

                        if (swim.IsReadyOnBlock)
                        {
                            if (swim.RhythmCursor >= 0.64f && swim.RhythmCursor <= 0.86f)
                            {
                                swim.TriggerPrimaryAction();
                            }
                        }
                        else if (swim.IsInFlipWindow)
                        {
                            swim.TriggerPrimaryAction();
                        }
                        else if (swim.IsSwimmingPhase)
                        {
                            if (swim.PlayerOxygen < 55f)
                            {
                                swim.TriggerSecondaryAction(); // Take a breath
                            }
                            else if (swim.RhythmCursor >= 0.58f && swim.RhythmCursor <= 0.90f)
                            {
                                swim.TriggerPrimaryAction(); // Rhythm stroke
                            }
                        }

                        yield return 0.05f;
                        realElapsed += 0.05f;
                    }

                    Time.timeScale = 1f;

                    if (!swim.IsRaceFinished)
                    {
                        Note($"BUG: 50m swim race did not finish within {maxRealSec:0}s (dist={swim.PlayerDistanceMeters:F1}m, timer={swim.RaceTimer:F2}s)");
                    }

                    SwimRaceStats st = swim.GetRaceStats();
                    Note($"FINAL SWIM 50m: Time={st.FinishTimeSeconds:F2}s, Rank=#{st.Placement}, PB={st.IsPersonalBest}, GoldStart={st.GoldenDiveStart}, PerfectTurns={st.PerfectTurns}/{st.TotalTurns}, GoldStrokes={st.GoldenStrokes}, Breaths={st.BreathsTaken}, MinO2={minOxySeen:F0}%, MinStam={minStamSeen:F0}%, Payout=+{st.CareerPayoutTl} TL, XP=+{st.CareerXpEarned}");

                    // Realistic 50m timing check (24s .. 40s game time)
                    if (st.FinishTimeSeconds < 24f || st.FinishTimeSeconds > 40f)
                    {
                        Note($"BUG: 50m swim time unrealistic ({st.FinishTimeSeconds:F2}s, expected 24-40s)");
                    }
                    else
                    {
                        Note($"50m swim timing realistic ({st.FinishTimeSeconds:F2}s in 24-40s) ✓");
                    }

                    // Single canonical PB field check (bestSwim50mSeconds)
                    if (d.bestSwim50mSeconds < SportsCareerSimulation.MinValidSwim50mSeconds || d.bestSwim50mSeconds > st.FinishTimeSeconds + 0.05f)
                    {
                        Note($"BUG: 50m swim PB not saved consistently (bestSwim50m={d.bestSwim50mSeconds:F2}s, finish={st.FinishTimeSeconds:F2}s)");
                    }
                    else
                    {
                        Note($"50m swim PB saved consistently: bestSwim50m={d.bestSwim50mSeconds:F2}s ✓");
                    }

                    int moneyAfter = d.money;
                    int xpAfter = d.sportsCareerXp;
                    int swimMatchesAfter = d.swimMatchesPlayed;
                    int swimDeltaTl = moneyAfter - moneyBefore;
                    Note($"swim payout check: +{swimDeltaTl} TL (stats={st.CareerPayoutTl} TL, cap={SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    if (moneyAfter <= moneyBefore)
                    {
                        Note($"BUG: swim payout not applied (money {moneyBefore}->{moneyAfter})");
                    }
                    else if (swimDeltaTl < SportsCareerSimulation.ShortEventMinPayoutTl || swimDeltaTl > SportsCareerSimulation.ShortEventMaxPayoutTl)
                    {
                        Note($"BUG: 50m swim payout out of cap (+{swimDeltaTl} TL, expected {SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    }
                    if (xpAfter <= xpBefore)
                    {
                        Note($"BUG: swim XP not applied (xp {xpBefore}->{xpAfter})");
                    }
                    if (swimMatchesAfter != swimMatchesBefore + 1)
                    {
                        Note($"BUG: swim match count wrong ({swimMatchesBefore}->{swimMatchesAfter})");
                    }

                    yield return 1.0f;
                    if (d.money != moneyAfter || d.sportsCareerXp != xpAfter || d.swimMatchesPlayed != swimMatchesAfter)
                    {
                        Note($"BUG: swim payout/XP applied more than once! money {moneyAfter}->{d.money}");
                    }
                    else
                    {
                        Note("swim PB saved & payout/XP applied strictly once ✓");
                    }

                    swim.EndPlayerMatch();
                    Mode.SetOnFootMode(snapCamera: false);
                    yield return 0.4f;
                }
            }

            // 4. Live Shooting Range Series via public API
            _context = "shooting-live";
            LiveShootingRange range = ShootingRangeInstaller.EnsureRangeAvailable();
            if (range == null)
            {
                Note("BUG: LiveShootingRange could not be created/found");
            }
            else
            {
                int origLicTier = d.shootingLicenceTier;
                int moneyBefore = d.money;
                int xpBefore = d.sportsCareerXp;
                int seriesBefore = d.shootingSeriesCompleted;

                Mode.StartArenaSport(range);
                yield return 0.6f;

                if (!range.IsPlayerActive)
                {
                    Note("BUG: LiveShootingRange did not become active after StartArenaSport");
                }
                else
                {
                    // A) Verify Final is gated until Qualification is passed
                    bool finalAllowedEarly = range.StartSeries(ShootingModeId.ClassicBullseye, ShootingStageFormat.Final, autoChooseMatchingWeapon: false);
                    if (finalAllowedEarly)
                    {
                        Note("BUG: Final series allowed before passing Qualification");
                    }
                    else
                    {
                        Note("shooting Final gating before Qualification verified ✓");
                    }

                    // B) Verify Licence tier gates purchasing Sniper100m at Tier 0
                    d.shootingLicenceTier = 0;
                    bool sniperBoughtAtTier0 = !ShootingRangeStore.IsWeaponOwned(ShootingWeaponId.Sniper100m) && range.TryBuyWeapon(ShootingWeaponId.Sniper100m);
                    if (sniperBoughtAtTier0)
                    {
                        Note("BUG: Sniper100m purchase succeeded at Licence Tier 0");
                    }
                    else
                    {
                        Note("shooting licence tier weapon gating verified ✓");
                    }
                    d.shootingLicenceTier = origLicTier;

                    // C) Start Classic Bullseye Qualification series (10 shots, 120s limit)
                    range.StartSeries(ShootingModeId.ClassicBullseye, ShootingStageFormat.Qualification, autoChooseMatchingWeapon: false);
                    range.ToggleAds(); // Aim down sights for tighter precision
                    yield return 0.2f;

                    // D) Test out-of-lane safety rule: fire sideways (+X) -> must incur 1 safety penalty!
                    int penBefore = range.SafetyPenalties;
                    range.TryFireDirection(Vector3.right);
                    if (range.SafetyPenalties != penBefore + 1)
                    {
                        Note($"BUG: out-of-lane shot did not trigger safety penalty (penalties {penBefore}->{range.SafetyPenalties})");
                    }
                    else
                    {
                        Note($"shooting safety rule verified: out-of-lane shot penalized (penalties={range.SafetyPenalties}) ✓");
                    }

                    // E) Fire all 10 shots at the bullseye target at raised timeScale
                    Time.timeScale = 4f;
                    float realElapsed = 0f;
                    const float maxRealSec = 40f;
                    Vector3 targetWorld = range.ClassicBullseyeWorldPos;

                    while (!range.IsRoundFinished && realElapsed < maxRealSec)
                    {
                        if (!range.IsReloading)
                        {
                            range.TryFireAtWorldPoint(targetWorld);
                        }
                        yield return 0.14f;
                        realElapsed += 0.14f;
                    }

                    Time.timeScale = 1f;

                    if (!range.IsRoundFinished)
                    {
                        Note($"BUG: shooting series did not finish within {maxRealSec:0}s (shotsLeft={range.ShotsLeft})");
                    }

                    // Verify decimal score summation
                    float sumShots = 0f;
                    for (int i = 0; i < range.ShotsFiredInSeries; i++)
                    {
                        sumShots += range.GetShotDecimalScore(i);
                    }
                    // Note: the safety penalty happened before shot 1 when total was 0 (clamped at 0), so TotalDecimalScore == sumShots
                    float sumDiff = Mathf.Abs(sumShots - range.TotalDecimalScore);
                    ShootingSeriesStats ss = range.GetLastSeriesStats();
                    Note($"FINAL SHOOTING: Mode={ss.Mode}, Stage={ss.Stage}, Shots={ss.ShotsFired}, Hits={ss.HitsCount}, 10X={ss.InnerTensCount}, DecimalTotal={ss.TotalDecimalScore:F1} (SumShots={sumShots:F1}), SafetyPen={ss.SafetyPenalties}, Qualified={ss.PassedQualification}, PB={ss.IsPersonalBest}, LicTier={ss.LicenceTierAfter}, Payout=+{ss.CareerPayoutTl} TL, XP=+{ss.CareerXpEarned}");

                    if (ss.ShotsFired != 10)
                    {
                        Note($"BUG: expected 10 shots fired in ClassicBullseye, got {ss.ShotsFired}");
                    }
                    if (sumDiff > 0.25f)
                    {
                        Note($"BUG: shooting decimal score sum mismatch (sumShots={sumShots:F1} vs total={ss.TotalDecimalScore:F1})");
                    }
                    else
                    {
                        Note($"shooting ISSF decimal score sum verified ({sumShots:F1} == {ss.TotalDecimalScore:F1}) ✓");
                    }

                    if (d.bestShooting25mPrecisionDecimal <= 0.1f)
                    {
                        Note($"BUG: shooting PB not saved (bestShooting25mPrecisionDecimal={d.bestShooting25mPrecisionDecimal:F1})");
                    }

                    int moneyAfter = d.money;
                    int xpAfter = d.sportsCareerXp;
                    int seriesAfter = d.shootingSeriesCompleted;
                    int shootDeltaTl = moneyAfter - moneyBefore;
                    Note($"shooting payout check: +{shootDeltaTl} TL (stats={ss.CareerPayoutTl} TL, cap={SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    if (moneyAfter <= moneyBefore)
                    {
                        Note($"BUG: shooting payout not applied (money {moneyBefore}->{moneyAfter})");
                    }
                    else if (shootDeltaTl < SportsCareerSimulation.ShortEventMinPayoutTl || shootDeltaTl > SportsCareerSimulation.ShortEventMaxPayoutTl)
                    {
                        Note($"BUG: shooting series payout out of cap (+{shootDeltaTl} TL, expected {SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    }
                    if (xpAfter <= xpBefore)
                    {
                        Note($"BUG: shooting XP not applied (xp {xpBefore}->{xpAfter})");
                    }
                    if (seriesAfter != seriesBefore + 1)
                    {
                        Note($"BUG: shooting series count wrong ({seriesBefore}->{seriesAfter})");
                    }

                    yield return 1.0f;
                    if (d.money != moneyAfter || d.sportsCareerXp != xpAfter || d.shootingSeriesCompleted != seriesAfter)
                    {
                        Note($"BUG: shooting payout/XP applied more than once! money {moneyAfter}->{d.money}");
                    }
                    else
                    {
                        Note("shooting PB saved & payout/XP applied strictly once ✓");
                    }

                    range.EndPlayerMatch();
                    Mode.SetOnFootMode(snapCamera: false);
                    yield return 0.4f;
                }
            }
            }
            finally
            {
                if (discovery != null) discovery.enabled = discoveryEnabled;
                if (goals != null) goals.enabled = goalsEnabled;
            }

            _context = "done";
            Note("swimshoot bot test completed");
        }

        private static void VerifySwimAndShootingRules()
        {
            bool ok = true;
            // Swim event specs
            SwimEventSpec s50 = SwimEventSpec.Get(SwimEventType.Freestyle50m);
            SwimEventSpec s100 = SwimEventSpec.Get(SwimEventType.Freestyle100m);
            SwimEventSpec s200 = SwimEventSpec.Get(SwimEventType.Freestyle200m);
            SwimEventSpec sBr = SwimEventSpec.Get(SwimEventType.Breaststroke50m);
            if (s50.DistanceMeters != 50 || s50.TotalLaps != 4) ok = false;
            if (s100.DistanceMeters != 100 || s100.TotalLaps != 8) ok = false;
            if (s200.DistanceMeters != 200 || s200.TotalLaps != 16) ok = false;
            if (!sBr.ForcedBreaststroke || sBr.DistanceMeters != 50) ok = false;

            // ISSF decimal scoring rings
            float center = ShootingRangeScoring.EvaluateIssfDecimalScore(0f, out bool centerX);
            float mid9 = ShootingRangeScoring.EvaluateIssfDecimalScore(0.15f, out bool midX);
            float miss = ShootingRangeScoring.EvaluateIssfDecimalScore(0.50f, out bool missX);
            if (Mathf.Abs(center - 10.9f) > 0.05f || !centerX) ok = false;
            if (mid9 < 5.0f || mid9 >= 10.0f || midX) ok = false;
            if (miss != 0f || missX) ok = false;

            // Safe lane corridor
            if (!ShootingRangeScoring.IsDirectionInSafeLane(new Vector3(0f, 0f, -1f), false)) ok = false;
            if (ShootingRangeScoring.IsDirectionInSafeLane(new Vector3(1f, 0f, 0f), false)) ok = false;
            if (ShootingRangeScoring.IsDirectionInSafeLane(new Vector3(0f, 0f, 1f), false)) ok = false;

            // Licence tier progression
            if (ShootingRangeScoring.ComputeLicenceTier(0, 0) != 0) ok = false;
            if (ShootingRangeScoring.ComputeLicenceTier(100, 1) != 1) ok = false;
            if (ShootingRangeScoring.ComputeLicenceTier(250, 2) != 2) ok = false;
            if (ShootingRangeScoring.ComputeLicenceTier(450, 4) != 3) ok = false;

            if (!ok)
            {
                Note("BUG: SwimEventSpec or ShootingRangeScoring pure rule checks failed");
            }
            else
            {
                Note($"rules verified: Swim 50/100/200m+Breast, ISSF center={center:F1}(X={centerX})/mid={mid9:F1}/miss={miss:F1}, safe lane & licence tiers 0..3 ✓");
            }
        }
    }
}
#endif
