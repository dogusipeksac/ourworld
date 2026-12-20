#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode basketball: runs a full 4-quarter (+OT if tied) 2v2 basketball match at raised timeScale,
    /// verifies stamina drain/recovery, career stat multipliers, 24s shot clock violation &amp; resets,
    /// scoring (2PT/3PT), free throws, offensive/defensive rebounds, exact box score sums == team score,
    /// and career payout/XP applied strictly once.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_basketball()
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

            LiveBasketballMatch court = Object.FindAnyObjectByType<LiveBasketballMatch>();
            if (court == null)
            {
                Note("BUG: LiveBasketballMatch not found in scene");
                yield break;
            }

            // Smoke test SportsCareerHubPanel UI refresh
            _context = "career-hub";
            SportsCareerHubPanel hub = SportsCareerHubPanel.EnsureInstance();
            hub.Open(0);
            yield return 0.5f;
            hub.Close();
            yield return 0.3f;

            // Verify career stats affect basketball multipliers
            int origTechLv = d.athleteTechniqueLevel;
            float techLv1 = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Basketball);
            d.athleteTechniqueLevel = 7;
            float techLv7 = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Basketball);
            d.athleteTechniqueLevel = origTechLv;
            if (techLv7 <= techLv1 + 0.04f)
            {
                Note($"BUG: Technique stat did not increase basketball sweet-spot bonus ({techLv1:F3} -> {techLv7:F3})");
            }
            else
            {
                Note($"career stats verified: techSweetSpot Lv{origTechLv}={techLv1:F3} -> Lv7={techLv7:F3}");
            }

            // Record baseline save state
            int moneyBefore = d.money;
            int xpBefore = d.sportsCareerXp;
            int bballMatchesBefore = d.basketballMatchesPlayed;
            int totalMatchesBefore = d.sportsTotalMatchesPlayed;

            // Start basketball match via public API
            _context = "start-match";
            Mode.StartArenaSport(court);
            yield return 0.8f;

            if (!court.IsPlayerActive)
            {
                Note("BUG: LiveBasketballMatch did not become active after StartArenaSport");
                yield break;
            }

            Note($"basketball started: tier={court.CurrentDifficulty.Tier} ({court.CurrentDifficulty.ClubNameEn}), Q{court.CurrentQuarter}, clock={court.QuarterClockSeconds:0}s, shotClock={court.ShotClockSeconds:0}s");

            // Phase 1: Stamina drain & recovery check
            _context = "stamina-check";
            float startStamina = court.PlayerStamina;
            Hub.SetTouchMove(new Vector2(0.4f, 0.9f));
            Hub.SetTouchSprint(true);
            yield return 1.8f;
            float minStamina = court.PlayerStamina;

            Hub.SetTouchSprint(false);
            Hub.SetTouchMove(Vector2.zero);
            yield return 1.8f;
            float recoveredStamina = court.PlayerStamina;

            Note($"stamina check: start={startStamina:F1} -> afterSprint={minStamina:F1} -> afterRest={recoveredStamina:F1}");
            if (minStamina >= startStamina - 5f)
            {
                Note($"BUG: player stamina did not drain during sprint ({startStamina:F1} -> {minStamina:F1})");
            }
            if (recoveredStamina <= minStamina + 5f)
            {
                Note($"BUG: player stamina did not recover after resting ({minStamina:F1} -> {recoveredStamina:F1})");
            }

            // Phase 2: Play full game at raised timeScale
            _context = "match-play";
            Time.timeScale = 4f;
            int maxQuarterSeen = 1;
            bool sawFreeThrowPhase = false;
            bool sawReboundPhase = false;
            int step = 0;
            float realElapsed = 0f;
            const float maxRealSeconds = 180f;

            // Briefly hold the ball on the very first possession to verify 24s shot clock countdown/violation
            float holdReal = 0f;
            while (!court.IsMatchOver && court.GetBoxScore().TotalShotClockViolations == 0 && holdReal < 6.5f)
            {
                Hub.SetTouchMove(new Vector2(0.15f, -0.15f));
                Hub.SetTouchSprint(false);
                yield return 0.25f;
                holdReal += 0.25f;
                realElapsed += 0.25f;
            }

            // Active gameplay loop through all 4 quarters (+ OT if tied)
            while (!court.IsMatchOver && realElapsed < maxRealSeconds)
            {
                if (court.CurrentQuarter > maxQuarterSeen) maxQuarterSeen = court.CurrentQuarter;
                if (court.Phase == BasketballMatchPhase.FreeThrow) sawFreeThrowPhase = true;
                if (court.Phase == BasketballMatchPhase.Rebound) sawReboundPhase = true;

                if (court.Phase == BasketballMatchPhase.FreeThrow)
                {
                    // Shoot free throw with green-window release
                    Hub.SetTouchMove(Vector2.zero);
                    Hub.SetTouchSprint(false);
                    court.TriggerPrimaryAction();
                    yield return 0.18f;
                    realElapsed += 0.18f;
                    court.TriggerPrimaryRelease(0.72f);
                }
                else if (court.Phase == BasketballMatchPhase.Rebound)
                {
                    // Crash the paint and jump for rebound
                    Hub.SetTouchMove(new Vector2(0f, 0.85f));
                    court.TriggerPrimaryAction();
                }
                else
                {
                    int cycle = step % 6;
                    if (cycle == 0)
                    {
                        // Drive toward the rim (draws contests & shooting fouls)
                        Hub.SetTouchMove(new Vector2(0.25f, 1.0f));
                        Hub.SetTouchSprint(true);
                    }
                    else if (cycle == 1)
                    {
                        // Jump shot / driving finish with green-zone timing
                        Hub.SetTouchSprint(false);
                        court.TriggerPrimaryAction();
                        yield return 0.18f;
                        realElapsed += 0.18f;
                        court.TriggerPrimaryRelease(0.72f);
                    }
                    else if (cycle == 2)
                    {
                        // Pass to teammate or attempt steal on defense
                        Hub.SetTouchMove(new Vector2(-0.6f, 0.7f));
                        court.TriggerSecondaryAction();
                    }
                    else if (cycle == 3)
                    {
                        // Space out to 3pt arc and call for pass / steal
                        Hub.SetTouchMove(new Vector2(0.7f, -0.35f));
                        court.TriggerPrimaryAction();
                    }
                    else if (cycle == 4)
                    {
                        // Pull-up 3pt / mid-range shot
                        Hub.SetTouchMove(new Vector2(-0.3f, 0.6f));
                        court.TriggerPrimaryAction();
                        yield return 0.16f;
                        realElapsed += 0.16f;
                        court.TriggerPrimaryRelease(0.68f);
                    }
                    else
                    {
                        // Defensive hustle & steal attempt
                        Hub.SetTouchMove(new Vector2(0f, -0.8f));
                        Hub.SetTouchSprint(false);
                        court.TriggerPrimaryAction();
                    }
                }

                step++;
                yield return 0.22f;
                realElapsed += 0.22f;
            }

            Hub.ClearAllTouchInputs();
            Time.timeScale = 1f;

            // Phase 3: Validate Full Time, box score math, rules & single payout
            _context = "verify-fulltime";
            if (!court.IsMatchOver)
            {
                Note($"BUG: basketball match did not finish within {maxRealSeconds:0}s (Q{court.CurrentQuarter}, clock={court.QuarterClockSeconds:F1}s, phase={court.Phase})");
            }
            if (maxQuarterSeen < 4)
            {
                Note($"BUG: match did not progress through 4 quarters (maxQuarter={maxQuarterSeen})");
            }

            BasketballBoxScore box = court.GetBoxScore();
            BasketballPlayerLine p = box.PlayerLine;
            BasketballPlayerLine m = box.GoldMateLine;

            Note($"FINAL BOX SCORE: Gold {box.GoldScore} - {box.NavyScore} Navy (Won={box.PlayerWon}, Quarters={box.QuartersPlayed}, Tier={box.DifficultyTier} {court.CurrentDifficulty.ClubNameEn})");
            Note($"  Player: {p.Points} PTS | FG {p.Fgm}/{p.Fga} ({p.FgPct}%) | 3P {p.ThreePm}/{p.ThreePa} ({p.ThreePct}%) | FT {p.Ftm}/{p.Fta} ({p.FtPct}%) | REB {p.Rebounds} (O:{p.OffRebounds}/D:{p.DefRebounds}) | AST {p.Assists} | STL {p.Steals} | PF {p.Fouls} | EFF {box.PlayerEfficiency:0.0} | Rating {box.PlayerRating:0.0}/10");
            Note($"  Teammate: {m.Points} PTS | FG {m.Fgm}/{m.Fga} | REB {m.Rebounds} | AST {m.Assists} | STL {m.Steals}");
            Note($"  Team Totals: Gold FG {box.GoldFgm}/{box.GoldFga} ({box.GoldFgPct}%) 3P {box.Gold3pm}/{box.Gold3pa} ({box.Gold3pPct}%) FT {box.GoldFtm}/{box.GoldFta} | Navy FG {box.NavyFgm}/{box.NavyFga} ({box.NavyFgPct}%) 3P {box.Navy3pm}/{box.Navy3pa} ({box.Navy3pPct}%) FT {box.NavyFtm}/{box.NavyFta}");
            Note($"  Rules: ShotClockResets={box.ShotClockResets}, ShotClockViolations={box.TotalShotClockViolations} (G:{box.GoldShotClockViolations}/N:{box.NavyShotClockViolations}), TotalRebounds={box.TotalRebounds} (O:{box.GoldOffReb + box.NavyOffReb}/D:{box.GoldDefReb + box.NavyDefReb}), ShootingFouls={box.ShootingFoulsCalled}, ReachInFouls={box.ReachInFoulsCalled}, FreeThrowAttempts={box.TotalFreeThrowAttempts}, ScreenSwitches={box.ScreenSwitches}");
            Note($"  Career Payout: +{box.CareerPayoutTl} TL | Career XP: +{box.CareerXpEarned}");

            // 1. Verify scoring occurred and no draw at final whistle
            if (box.GoldScore + box.NavyScore <= 0)
            {
                Note("BUG: zero points scored in the entire basketball match");
            }
            if (box.GoldScore == box.NavyScore)
            {
                Note($"BUG: basketball match ended in a tie ({box.GoldScore}-{box.NavyScore}) instead of playing Overtime");
            }

            // 2. Verify box score sums equal the team score
            int expectedGold = p.TwoPm * 2 + p.ThreePm * 3 + p.Ftm + m.TwoPm * 2 + m.ThreePm * 3 + m.Ftm;
            int expectedNavy = box.Navy0Line.TwoPm * 2 + box.Navy0Line.ThreePm * 3 + box.Navy0Line.Ftm
                             + box.Navy1Line.TwoPm * 2 + box.Navy1Line.ThreePm * 3 + box.Navy1Line.Ftm;
            if (expectedGold != box.GoldScore || box.GoldScore != court.GoldScore)
            {
                Note($"BUG: Gold box score sum mismatch (boxSum={expectedGold}, box.GoldScore={box.GoldScore}, court.GoldScore={court.GoldScore})");
            }
            if (expectedNavy != box.NavyScore || box.NavyScore != court.NavyScore)
            {
                Note($"BUG: Navy box score sum mismatch (boxSum={expectedNavy}, box.NavyScore={box.NavyScore}, court.NavyScore={court.NavyScore})");
            }

            // 3. Verify shot clock resets or violations
            if (box.ShotClockResets <= 0 && box.TotalShotClockViolations <= 0)
            {
                Note("BUG: no shot clock resets or violations occurred");
            }

            // 4. Verify rebounds
            if (box.TotalRebounds <= 0)
            {
                Note($"BUG: no rebounds occurred during the match (sawReboundPhase={sawReboundPhase})");
            }

            // 5. Verify free throws
            if (box.TotalFreeThrowAttempts <= 0)
            {
                Note($"BUG: no free throw attempts occurred during the match (sawFreeThrowPhase={sawFreeThrowPhase}, shootingFouls={box.ShootingFoulsCalled}, reachInFouls={box.ReachInFoulsCalled})");
            }

            // 6. Verify career payout & XP applied strictly once
            int moneyAfter = d.money;
            int xpAfter = d.sportsCareerXp;
            int bballMatchesAfter = d.basketballMatchesPlayed;
            int totalMatchesAfter = d.sportsTotalMatchesPlayed;

            Note($"career delta: money {moneyBefore}->{moneyAfter} (+{moneyAfter - moneyBefore}), xp {xpBefore}->{xpAfter} (+{xpAfter - xpBefore}), bballMatches {bballMatchesBefore}->{bballMatchesAfter}");
            if (moneyAfter <= moneyBefore)
            {
                Note($"BUG: basketball career payout not applied (money {moneyBefore} -> {moneyAfter})");
            }
            if (xpAfter <= xpBefore)
            {
                Note($"BUG: basketball career XP not applied (xp {xpBefore} -> {xpAfter})");
            }
            if (bballMatchesAfter != bballMatchesBefore + 1 || totalMatchesAfter != totalMatchesBefore + 1)
            {
                Note($"BUG: basketball match count wrong (bball {bballMatchesBefore}->{bballMatchesAfter}, total {totalMatchesBefore}->{totalMatchesAfter})");
            }

            yield return 1.5f;
            if (d.money != moneyAfter || d.sportsCareerXp != xpAfter || d.basketballMatchesPlayed != bballMatchesAfter)
            {
                Note($"BUG: basketball career payout/XP applied more than once! money {moneyAfter}->{d.money}, xp {xpAfter}->{d.sportsCareerXp}");
            }
            else
            {
                Note("career payout/XP applied strictly once ✓");
            }

            // Cleanly exit the court
            _context = "exit-match";
            court.EndPlayerMatch();
            Mode.SetOnFootMode(snapCamera: false);
            yield return 0.5f;
            if (court.IsPlayerActive)
            {
                Note("BUG: court still reports IsPlayerActive after EndPlayerMatch");
            }

            _context = "done";
            Note("basketball bot test completed");
        }
    }
}
#endif
