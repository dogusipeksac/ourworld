#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode football: starts a live 3v3 football match through the public API, tests stamina drain &amp; recovery,
    /// drives passes/shots/tackles at accelerated timeScale until Full Time, verifies clock/half-time/stats/restarts,
    /// verifies career payout &amp; XP are applied exactly once, and logs the full final match statistics.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_football()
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

            LiveFootballMatch pitch = Object.FindAnyObjectByType<LiveFootballMatch>();
            if (pitch == null)
            {
                Note("BUG: LiveFootballMatch not found in scene");
                yield break;
            }

            // Smoke test SportsCareerHubPanel UI refresh
            _context = "career-hub";
            SportsCareerHubPanel hub = SportsCareerHubPanel.EnsureInstance();
            hub.Open(0);
            yield return 0.5f;
            hub.Close();
            yield return 0.3f;

            // Verify career stat multipliers respond to SaveData stat levels
            int origSpeedLv = d.athleteSpeedLevel;
            float spdLv1 = SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Football);
            d.athleteSpeedLevel = 6;
            float spdLv6 = SportsCareerSimulation.GetSpeedMultiplier(SportDiscipline.Football);
            d.athleteSpeedLevel = origSpeedLv;
            if (spdLv6 <= spdLv1 + 0.05f)
            {
                Note($"BUG: Speed career stat did not increase football speed multiplier ({spdLv1:F2} -> {spdLv6:F2})");
            }
            else
            {
                Note($"career stats verified: speedMul Lv{origSpeedLv}={spdLv1:F2} -> Lv6={spdLv6:F2}");
            }

            // Record baseline save state
            int moneyBefore = d.money;
            int xpBefore = d.sportsCareerXp;
            int footballMatchesBefore = d.footballMatchesPlayed;
            int totalMatchesBefore = d.sportsTotalMatchesPlayed;

            // Start football match via public API
            _context = "start-match";
            Mode.StartArenaSport(pitch);
            yield return 0.8f;

            if (!pitch.IsPlayerActive)
            {
                Note("BUG: LiveFootballMatch did not become active after StartArenaSport");
                yield break;
            }

            Note($"match started: tier={pitch.CurrentDifficulty.Tier} ({pitch.CurrentDifficulty.ClubNameEn}), halfDur={pitch.HalfDurationRealSeconds:0}s");

            // Phase 1: Verify stamina drains while sprinting and recovers when stopping/jogging
            _context = "stamina-check";
            float startStamina = pitch.PlayerStamina;
            Hub.SetTouchMove(new Vector2(0.35f, 1.0f));
            Hub.SetTouchSprint(true);
            yield return 1.8f;
            float minStamina = pitch.PlayerStamina;

            Hub.SetTouchSprint(false);
            Hub.SetTouchMove(Vector2.zero);
            yield return 1.8f;
            float recoveredStamina = pitch.PlayerStamina;

            Note($"stamina check: start={startStamina:F1} -> afterSprint={minStamina:F1} -> afterRest={recoveredStamina:F1}");
            if (minStamina >= startStamina - 5f)
            {
                Note($"BUG: player stamina did not drain during sprint ({startStamina:F1} -> {minStamina:F1})");
            }
            if (recoveredStamina <= minStamina + 5f)
            {
                Note($"BUG: player stamina did not recover after sprinting ({minStamina:F1} -> {recoveredStamina:F1})");
            }

            // Phase 2: Play match at accelerated timeScale until Full Time
            _context = "match-play";
            Time.timeScale = 4f;
            bool sawSecondHalf = false;
            bool sawHalfTime = false;
            float maxClock = 0f;
            int step = 0;
            float realElapsed = 0f;
            const float maxRealSeconds = 180f;

            while (!pitch.IsMatchOver && realElapsed < maxRealSeconds)
            {
                if (pitch.Phase == FootballMatchPhase.HalfTime) sawHalfTime = true;
                if (pitch.MatchHalf >= 2) sawSecondHalf = true;
                if (pitch.MatchClockMinutes > maxClock) maxClock = pitch.MatchClockMinutes;

                // Alternate movement, sprinting, passes, shots (including overcharged shots to trigger goal kicks/corners/throw-ins) and tackles
                int cycle = step % 6;
                if (cycle == 0)
                {
                    Hub.SetTouchMove(new Vector2(0.75f, 0.85f));
                    Hub.SetTouchSprint(true);
                }
                else if (cycle == 1)
                {
                    Hub.SetTouchSprint(false);
                    pitch.TriggerSecondaryAction();
                    yield return 0.12f;
                    realElapsed += 0.12f;
                    pitch.TriggerSecondaryRelease(0.35f);
                }
                else if (cycle == 2)
                {
                    Hub.SetTouchMove(new Vector2(-0.65f, 0.90f));
                    pitch.TriggerPrimaryAction();
                    yield return 0.15f;
                    realElapsed += 0.15f;
                    // Alternate sweet-spot and overcharged shots
                    pitch.TriggerPrimaryRelease(step % 12 == 2 ? 0.96f : 0.62f);
                }
                else if (cycle == 3)
                {
                    Hub.SetTouchMove(new Vector2(-0.4f, -0.5f));
                    pitch.TriggerPrimaryAction(); // press/steal or call pass
                }
                else if (cycle == 4)
                {
                    Hub.SetTouchMove(new Vector2(0.5f, 0.7f));
                    pitch.TriggerSecondaryAction(); // slide tackle or pass
                }
                else
                {
                    Hub.SetTouchMove(new Vector2(0f, 0.8f));
                    Hub.SetTouchSprint(false);
                }

                step++;
                yield return 0.25f;
                realElapsed += 0.25f;
            }

            Hub.ClearAllTouchInputs();
            Time.timeScale = 1f;

            // Phase 3: Validate Full Time, clock, stats, restarts, and single career payout/XP application
            _context = "verify-fulltime";
            if (!pitch.IsMatchOver)
            {
                Note($"BUG: match did not reach Full Time within {maxRealSeconds:0}s (clock={pitch.MatchClockMinutes:F1}', phase={pitch.Phase})");
            }
            if (pitch.MatchClockMinutes < 89f)
            {
                Note($"BUG: final clock did not reach 90' ({pitch.MatchClockMinutes:F1}')");
            }
            if (!sawSecondHalf)
            {
                Note($"BUG: match never entered 2nd half (sawHalfTime={sawHalfTime}, half={pitch.MatchHalf})");
            }

            FootballMatchStats st = pitch.GetMatchStats();
            Note($"FINAL STATS: Score Red {st.RedScore} - {st.BlueScore} Blue ({st.Outcome}) | Clock {pitch.MatchClockMinutes:0.0}' | Tier {st.DifficultyTier} ({pitch.CurrentDifficulty.ClubNameEn})");
            Note($"  Possession: Red {st.RedPossessionPct}% - {st.BluePossessionPct}% Blue");
            Note($"  Shots (On Target): Red {st.RedShots} ({st.RedShotsOnTarget}) - Blue {st.BlueShots} ({st.BlueShotsOnTarget})");
            Note($"  Passes: Red {st.RedPassesCompleted}/{st.RedPassesAttempted} ({st.RedPassAccuracyPct}%) - Blue {st.BluePassesCompleted}/{st.BluePassesAttempted} ({st.BluePassAccuracyPct}%)");
            Note($"  Player: Goals={st.PlayerGoals}, Assists={st.PlayerAssists}, Tackles={st.PlayerTacklesWon}, Fouls={st.PlayerFoulsCommitted}, Cards(Y/R)={st.PlayerYellowCards}/{st.PlayerRedCards}, Peak={st.PeakShotKmh:0} km/h");
            Note($"  Restarts: Total={st.TotalRestarts} (ThrowIns={st.ThrowIns}, Corners={st.Corners}, GoalKicks={st.GoalKicks}, FreeKicks={st.FreeKicks})");
            Note($"  Rating: {st.PlayerRating:0.0}/10 | Career Payout: +{st.CareerPayoutTl} TL | Career XP: +{st.CareerXpEarned}");

            if (st.RedShots + st.BlueShots + st.RedPassesAttempted + st.BluePassesAttempted == 0)
            {
                Note("BUG: no shots or passes were recorded during the entire match");
            }
            if (st.TotalRestarts <= 0)
            {
                Note("BUG: no out-of-play restarts (throw-in/corner/goal kick/free kick) occurred during the match");
            }
            if (st.PlayerRating < 1.0f || st.PlayerRating > 10.0f)
            {
                Note($"BUG: player rating out of 1-10 range: {st.PlayerRating:F2}");
            }

            int moneyAfter = d.money;
            int xpAfter = d.sportsCareerXp;
            int footballMatchesAfter = d.footballMatchesPlayed;
            int totalMatchesAfter = d.sportsTotalMatchesPlayed;

            Note($"career delta: money {moneyBefore}->{moneyAfter} (+{moneyAfter - moneyBefore}), xp {xpBefore}->{xpAfter} (+{xpAfter - xpBefore}), footballMatches {footballMatchesBefore}->{footballMatchesAfter}");
            if (moneyAfter <= moneyBefore)
            {
                Note($"BUG: career payout not applied (money {moneyBefore} -> {moneyAfter})");
            }
            if (xpAfter <= xpBefore)
            {
                Note($"BUG: career XP not applied (xp {xpBefore} -> {xpAfter})");
            }
            if (footballMatchesAfter != footballMatchesBefore + 1 || totalMatchesAfter != totalMatchesBefore + 1)
            {
                Note($"BUG: match count increment wrong (football {footballMatchesBefore}->{footballMatchesAfter}, total {totalMatchesBefore}->{totalMatchesAfter})");
            }

            // Wait briefly at Full Time to confirm payout/XP is NOT applied twice
            yield return 1.5f;
            if (d.money != moneyAfter || d.sportsCareerXp != xpAfter || d.footballMatchesPlayed != footballMatchesAfter)
            {
                Note($"BUG: career payout/XP applied more than once! money {moneyAfter}->{d.money}, xp {xpAfter}->{d.sportsCareerXp}");
            }
            else
            {
                Note("career payout/XP applied strictly once ✓");
            }

            // Cleanly leave the pitch
            _context = "exit-match";
            pitch.EndPlayerMatch();
            Mode.SetOnFootMode(snapCamera: false);
            yield return 0.5f;
            if (pitch.IsPlayerActive)
            {
                Note("BUG: pitch still reports IsPlayerActive after EndPlayerMatch");
            }

            _context = "done";
            Note("football bot test completed");
        }
    }
}
#endif
