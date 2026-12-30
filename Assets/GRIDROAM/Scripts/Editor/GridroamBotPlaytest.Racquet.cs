#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode racquet: verifies Tennis ITF scoring edge cases (15-30-40, deuce/advantage, 6-6 tie-break,
    /// 1st/2nd serve &amp; double fault), Table Tennis ITTF scoring edge cases (11-pt win-by-2, serve switch every 2 pts
    /// and every 1 pt at 10-10), then plays both a live Tennis match and a live Table Tennis match verifying
    /// spin/shot variety, stats, and strictly single payout per match.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_racquet()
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

            // 2. Verify TennisScoringEngine edge cases: Deuce/Advantage, Double Fault, 6-6 Tie-Break
            _context = "tennis-rules-verify";
            VerifyTennisScoringRules();

            // 3. Verify TableTennisScoringEngine edge cases: 11-pt win-by-2 & serve alternation (2-pt & 1-pt at 10-10)
            _context = "table-tennis-rules-verify";
            VerifyTableTennisScoringRules();

            // Isolate sport payout checks from unrelated ambient bonuses (landmark discovery / net-worth milestones).
            LandmarkDiscoverySystem discovery = Object.FindAnyObjectByType<LandmarkDiscoverySystem>();
            bool discoveryEnabled = discovery != null && discovery.enabled;
            ProgressionGoalsRunner goals = Object.FindAnyObjectByType<ProgressionGoalsRunner>();
            bool goalsEnabled = goals != null && goals.enabled;
            if (discovery != null) discovery.enabled = false;
            if (goals != null) goals.enabled = false;

            try
            {
            // 4. Live Tennis Court match + single payout check
            _context = "tennis-live";
            TennisCourt tennis = Object.FindAnyObjectByType<TennisCourt>();
            if (tennis == null)
            {
                Note("BUG: TennisCourt not found in scene");
            }
            else
            {
                int moneyBefore = d.money;
                int xpBefore = d.sportsCareerXp;
                int tennisMatchesBefore = d.tennisMatchesPlayed;

                Mode.StartTennisMatch(tennis);
                yield return 0.5f;
                if (!tennis.IsPlaying)
                {
                    Note("BUG: TennisCourt did not become active after StartTennisMatch");
                }
                else
                {
                    // Short 2-game set so live bot test completes well within budget while exercising games, serve switch & shots
                    tennis.SetMatchFormat(setsToWin: 1, gamesPerSet: 2);
                    Note($"tennis started: tier={tennis.CurrentDifficulty.Tier} ({tennis.CurrentDifficulty.OpponentNameEn}), style={tennis.CurrentDifficulty.Style}");

                    Time.timeScale = 6f;
                    int step = 0;
                    float elapsed = 0f;
                    const float maxSec = 140f;
                    float minStaminaSeen = 100f;

                    while (!tennis.IsMatchOver && elapsed < maxSec)
                    {
                        if (tennis.PlayerStamina < minStaminaSeen) minStaminaSeen = tennis.PlayerStamina;

                        if (tennis.IsPlayerServePhase)
                        {
                            float aimX = (step % 2 == 0) ? -0.75f : 0.75f;
                            Hub.SetTouchMove(new Vector2(aimX, 0f));
                            tennis.Hit();
                            yield return 0.12f;
                            elapsed += 0.12f;
                            // Release cleanly in golden zone (0.64s)
                            tennis.TriggerPrimaryRelease(0.64f);
                        }
                        else if (tennis.IsBallToPlayer)
                        {
                            int mod = step % 5;
                            if (mod == 0)
                            {
                                // Topspin drive
                                Hub.SetTouchMove(new Vector2(0.70f, 0.50f));
                                tennis.Hit();
                            }
                            else if (mod == 1)
                            {
                                // Slice (back + secondary tap)
                                Hub.SetTouchMove(new Vector2(-0.65f, -0.55f));
                                tennis.TriggerSecondaryAction();
                                yield return 0.05f;
                                elapsed += 0.05f;
                                tennis.TriggerSecondaryRelease(0.08f);
                            }
                            else if (mod == 2)
                            {
                                // Drop Shot (neutral + secondary tap)
                                Hub.SetTouchMove(new Vector2(0.55f, 0.10f));
                                tennis.TriggerSecondaryAction();
                                yield return 0.05f;
                                elapsed += 0.05f;
                                tennis.TriggerSecondaryRelease(0.08f);
                            }
                            else if (mod == 3)
                            {
                                // Lob (secondary hold)
                                Hub.SetTouchMove(new Vector2(-0.55f, 0.20f));
                                tennis.TriggerSecondaryAction();
                                yield return 0.08f;
                                elapsed += 0.08f;
                                tennis.TriggerSecondaryRelease(0.32f);
                            }
                            else
                            {
                                // Flat drive
                                Hub.SetTouchMove(new Vector2(-0.75f, 0.0f));
                                tennis.Hit();
                            }
                        }

                        step++;
                        yield return 0.12f;
                        elapsed += 0.12f;
                    }

                    Hub.ClearAllTouchInputs();
                    Time.timeScale = 1f;

                    if (!tennis.IsMatchOver)
                    {
                        Note($"BUG: live tennis match did not finish within {maxSec:0}s (Games {tennis.Scoring.PlayerGames}-{tennis.Scoring.OpponentGames})");
                    }

                    TennisMatchStats ts = tennis.GetMatchStats();
                    Note($"FINAL TENNIS: Sets {ts.PlayerSetsWon}-{ts.OpponentSetsWon}, Games {ts.PlayerTotalGamesWon}-{ts.OpponentTotalGamesWon}, Won={ts.PlayerWon}, Aces={ts.PlayerAces}, DF={ts.PlayerDoubleFaults}, Winners={ts.PlayerWinners}, UE={ts.PlayerUnforcedErrors}, Peak={ts.PeakServeKmh:0} km/h, MinStamina={minStaminaSeen:0.0}, Payout=+{ts.CareerPayoutTl} TL, XP=+{ts.CareerXpEarned}");

                    int moneyAfter = d.money;
                    int xpAfter = d.sportsCareerXp;
                    int tennisMatchesAfter = d.tennisMatchesPlayed;
                    int tennisDeltaTl = moneyAfter - moneyBefore;
                    Note($"tennis payout check: +{tennisDeltaTl} TL (stats={ts.CareerPayoutTl} TL, shortMatch={ts.IsShortMatch}, cap={SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    if (moneyAfter <= moneyBefore)
                    {
                        Note($"BUG: tennis payout not applied (money {moneyBefore}->{moneyAfter})");
                    }
                    else if (tennisDeltaTl < SportsCareerSimulation.ShortEventMinPayoutTl || tennisDeltaTl > SportsCareerSimulation.ShortEventMaxPayoutTl)
                    {
                        Note($"BUG: short tennis match payout out of cap (+{tennisDeltaTl} TL, expected {SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    }
                    if (xpAfter <= xpBefore)
                    {
                        Note($"BUG: tennis XP not applied (xp {xpBefore}->{xpAfter})");
                    }
                    if (tennisMatchesAfter != tennisMatchesBefore + 1)
                    {
                        Note($"BUG: tennis match count wrong ({tennisMatchesBefore}->{tennisMatchesAfter})");
                    }

                    yield return 1.5f;
                    if (d.money != moneyAfter || d.sportsCareerXp != xpAfter || d.tennisMatchesPlayed != tennisMatchesAfter)
                    {
                        Note($"BUG: tennis payout/XP applied more than once! money {moneyAfter}->{d.money}");
                    }
                    else
                    {
                        Note("tennis single payout/XP verified ✓");
                    }

                    typeof(OurWorld.Player.PlayerModeController).GetMethod("ExitTennis", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(Mode, null);
                    yield return 0.5f;
                }
            }

            // 5. Live Table Tennis match + single payout check
            _context = "table-tennis-live";
            TableTennisMiniGame tt = TableTennisMiniGame.Instance != null
                ? TableTennisMiniGame.Instance
                : Object.FindAnyObjectByType<TableTennisMiniGame>();
            if (tt == null)
            {
                Note("BUG: TableTennisMiniGame not found in scene");
            }
            else
            {
                int moneyBefore = d.money;
                int xpBefore = d.sportsCareerXp;
                int ttMatchesBefore = d.tableTennisMatchesPlayed;

                tt.StartMatch();
                yield return 0.4f;
                if (!tt.IsPlaying)
                {
                    Note("BUG: TableTennisMiniGame did not start after StartMatch");
                }
                else
                {
                    Note($"table tennis started: tier={tt.CurrentDifficulty.Tier} ({tt.CurrentDifficulty.RivalNameEn})");
                    Time.timeScale = 5f;
                    int step = 0;
                    float elapsed = 0f;
                    const float maxSec = 120f;
                    bool sawRivalServe = false;

                    while (!tt.IsMatchOver && elapsed < maxSec)
                    {
                        if (!tt.PlayerServes) sawRivalServe = true;

                        if (step % 4 == 0)
                        {
                            tt.CyclePlayerSpin();
                        }

                        if (tt.IsPlayerServePhase)
                        {
                            tt.TriggerStrikeOrServe();
                        }
                        else if (tt.IsBallToPlayer)
                        {
                            float steer = (step % 2 == 0) ? -0.55f : 0.55f;
                            Hub.SetTouchMove(new Vector2(steer, 0f));
                            tt.TriggerStrikeOrServe();
                        }

                        step++;
                        yield return 0.10f;
                        elapsed += 0.10f;
                    }

                    Hub.ClearAllTouchInputs();
                    Time.timeScale = 1f;

                    if (!tt.IsMatchOver)
                    {
                        Note($"BUG: live table tennis match did not finish within {maxSec:0}s (Score {tt.PlayerScore}-{tt.RivalScore})");
                    }

                    TableTennisMatchStats tts = tt.GetMatchStats();
                    int maxPts = Mathf.Max(tts.FinalPlayerScore, tts.FinalRivalScore);
                    int margin = Mathf.Abs(tts.FinalPlayerScore - tts.FinalRivalScore);
                    Note($"FINAL TABLE TENNIS: Score {tts.FinalPlayerScore}-{tts.FinalRivalScore}, Won={tts.PlayerWon}, Aces={tts.PlayerAces}, Winners={tts.PlayerWinners}, SpinShots={tts.SpinShotsUsed}, LongestRally={tts.LongestRally}, SawRivalServe={sawRivalServe}, Payout=+{tts.CareerPayoutTl} TL, XP=+{tts.CareerXpEarned}");

                    if (maxPts < TableTennisScoringEngine.PointsToWinGame || margin < TableTennisScoringEngine.WinByMargin)
                    {
                        Note($"BUG: table tennis final score ({tts.FinalPlayerScore}-{tts.FinalRivalScore}) violated 11-pt win-by-2 rule");
                    }
                    if (!sawRivalServe)
                    {
                        Note("BUG: table tennis never switched to rival serve during match");
                    }

                    int moneyAfter = d.money;
                    int xpAfter = d.sportsCareerXp;
                    int ttMatchesAfter = d.tableTennisMatchesPlayed;
                    int ttDeltaTl = moneyAfter - moneyBefore;
                    Note($"table tennis payout check: +{ttDeltaTl} TL (stats={tts.CareerPayoutTl} TL, cap={SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    if (moneyAfter <= moneyBefore)
                    {
                        Note($"BUG: table tennis payout not applied (money {moneyBefore}->{moneyAfter})");
                    }
                    else if (ttDeltaTl < SportsCareerSimulation.ShortEventMinPayoutTl || ttDeltaTl > SportsCareerSimulation.ShortEventMaxPayoutTl)
                    {
                        Note($"BUG: table tennis payout out of cap (+{ttDeltaTl} TL, expected {SportsCareerSimulation.ShortEventMinPayoutTl}..{SportsCareerSimulation.ShortEventMaxPayoutTl} TL)");
                    }
                    if (xpAfter <= xpBefore)
                    {
                        Note($"BUG: table tennis XP not applied (xp {xpBefore}->{xpAfter})");
                    }
                    if (ttMatchesAfter != ttMatchesBefore + 1)
                    {
                        Note($"BUG: table tennis match count wrong ({ttMatchesBefore}->{ttMatchesAfter})");
                    }

                    yield return 1.5f;
                    if (d.money != moneyAfter || d.sportsCareerXp != xpAfter || d.tableTennisMatchesPlayed != ttMatchesAfter)
                    {
                        Note($"BUG: table tennis payout/XP applied more than once! money {moneyAfter}->{d.money}");
                    }
                    else
                    {
                        Note("table tennis single payout/XP verified ✓");
                    }

                    tt.ExitMatch(restorePlayer: true);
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
            Note("racquet bot test completed");
        }

        private static void VerifyTennisScoringRules()
        {
            var sc = new TennisScoringEngine();
            sc.Reset(setsToWin: 1, gamesPerSet: 6, playerServesFirst: true, tieBreakTarget: 7);

            // A) 15-30-40, Deuce, Advantage, back to Deuce, Game win
            sc.AwardPoint(true);  // 15-0
            sc.AwardPoint(true);  // 30-0
            sc.AwardPoint(true);  // 40-0
            sc.AwardPoint(false); // 40-15
            sc.AwardPoint(false); // 40-30
            sc.AwardPoint(false); // 40-40 Deuce
            if (!sc.IsDeuce) Note("BUG: Tennis failed to reach Deuce at 40-40");

            sc.AwardPoint(true); // AD-40
            if (!sc.IsPlayerAdvantage) Note("BUG: Tennis failed to enter Player Advantage after Deuce");

            sc.AwardPoint(false); // Back to Deuce
            if (!sc.IsDeuce) Note("BUG: Tennis failed to return to Deuce from Advantage");

            sc.AwardPoint(false); // 40-AD
            if (!sc.IsOpponentAdvantage) Note("BUG: Tennis failed to enter Opponent Advantage");

            sc.AwardPoint(true); // Deuce
            sc.AwardPoint(true); // AD-40
            TennisScoreEvent gameEv = sc.AwardPoint(true); // Player wins game 1-0, serve flips to opponent
            if (gameEv != TennisScoreEvent.GameWon || sc.PlayerGames != 1 || sc.OpponentGames != 0 || sc.PlayerServes)
            {
                Note($"BUG: Tennis game win/serve flip failed (ev={gameEv}, games={sc.PlayerGames}-{sc.OpponentGames}, playerServes={sc.PlayerServes})");
            }

            // B) First serve fault -> 2nd serve -> Double Fault awards point to receiver
            TennisScoreEvent f1 = sc.RegisterServeFault(out _, out bool df1);
            if (f1 != TennisScoreEvent.FirstServeFault || df1 || !sc.IsSecondServe || sc.PlayerPoints != 0)
            {
                Note($"BUG: Tennis 1st serve fault failed (ev={f1}, df={df1}, is2nd={sc.IsSecondServe}, pts={sc.PlayerPoints})");
            }
            TennisScoreEvent f2 = sc.RegisterServeFault(out bool recvWon, out bool df2);
            // Opponent was serving -> Player is receiver -> Player gets point!
            if (!df2 || !recvWon || sc.PlayerPoints != 1 || sc.IsSecondServe || f2 != TennisScoreEvent.DoubleFault)
            {
                Note($"BUG: Tennis double fault failed (ev={f2}, df={df2}, recvWon={recvWon}, pPts={sc.PlayerPoints}, is2nd={sc.IsSecondServe})");
            }

            // C) Drive to 6-6 Tie-Break and verify 7-pt win-by-2 + tie-break serve rotation
            sc.Reset(setsToWin: 1, gamesPerSet: 6, playerServesFirst: true, tieBreakTarget: 7);
            for (int g = 0; g < 6; g++)
            {
                for (int p = 0; p < 4; p++) sc.AwardPoint(true);  // Player game
                for (int p = 0; p < 4; p++) sc.AwardPoint(false); // Opponent game
            }
            if (!sc.IsTieBreak || sc.PlayerGames != 6 || sc.OpponentGames != 6)
            {
                Note($"BUG: Tennis failed to start Tie-Break at 6-6 (tb={sc.IsTieBreak}, games={sc.PlayerGames}-{sc.OpponentGames})");
            }

            bool tbInitServer = sc.PlayerServes;
            sc.AwardPoint(true); // 1-0 -> serve switches after 1st point
            if (sc.PlayerServes == tbInitServer) Note("BUG: Tie-break did not switch server after 1st point");
            sc.AwardPoint(false); // 1-1 -> same server for 2nd point of pair
            if (sc.PlayerServes == tbInitServer) Note("BUG: Tie-break switched too early on 2nd point");
            sc.AwardPoint(true); // 2-1 -> switches back after 3rd point
            if (sc.PlayerServes != tbInitServer) Note("BUG: Tie-break did not switch back after 3rd point");

            // Push tie-break to 6-6, then 7-6 (must NOT end), then 8-6 (must win set 7-6 & match)
            for (int i = 0; i < 4; i++) sc.AwardPoint(true);  // 6-1
            for (int i = 0; i < 5; i++) sc.AwardPoint(false); // 6-6
            sc.AwardPoint(true); // 7-6
            if (sc.IsMatchOver) Note("BUG: Tie-break ended at 7-6 without 2-point margin");
            TennisScoreEvent tbWin = sc.AwardPoint(true); // 8-6 -> Set 7-6 & Match Won!
            if (tbWin != TennisScoreEvent.MatchWon || !sc.IsMatchOver || !sc.PlayerWonMatch || sc.PlayerGames != 7 || sc.OpponentGames != 6)
            {
                Note($"BUG: Tie-break win failed (ev={tbWin}, over={sc.IsMatchOver}, games={sc.PlayerGames}-{sc.OpponentGames})");
            }
            else
            {
                Note("TennisScoringEngine verified: 15-30-40, Deuce/Adv, 1st/2nd Serve & Double Fault, 6-6 Tie-Break win-by-2 ✓");
            }
        }

        private static void VerifyTableTennisScoringRules()
        {
            var tt = new TableTennisScoringEngine();
            tt.Reset(gamesToWin: 1, playerServesFirst: true);

            // Serve alternation every 2 points: 0-0 (P), 1-0 (P), 1-1 (R), 2-1 (R), 2-2 (P)
            if (!tt.PlayerServes) Note("BUG: TT initial server should be player");
            tt.AwardPoint(true);  // 1-0 -> still P
            if (!tt.PlayerServes) Note("BUG: TT switched server after only 1 point at 1-0");
            tt.AwardPoint(false); // 1-1 (total 2) -> switch to R
            if (tt.PlayerServes) Note("BUG: TT failed to switch server at 2 total points (1-1)");
            tt.AwardPoint(true);  // 2-1 (total 3) -> still R
            if (tt.PlayerServes) Note("BUG: TT switched server too early at 2-1");
            tt.AwardPoint(false); // 2-2 (total 4) -> switch back to P
            if (!tt.PlayerServes) Note("BUG: TT failed to switch back to player at 2-2");

            // Advance to 10-10 (deuce)
            for (int i = 0; i < 8; i++)
            {
                tt.AwardPoint(true);
                tt.AwardPoint(false);
            }
            // Now 10-10 (total 20) -> P serves, then MUST switch EVERY SINGLE POINT!
            if (tt.PlayerScore != 10 || tt.RivalScore != 10 || !tt.IsDeuceOrExtra)
            {
                Note($"BUG: TT failed to reach 10-10 deuce ({tt.PlayerScore}-{tt.RivalScore})");
            }

            bool srv10_10 = tt.PlayerServes;
            tt.AwardPoint(true); // 11-10 -> NOT match over (win by 2!), and server MUST switch!
            if (tt.IsMatchOver) Note("BUG: TT ended at 11-10 without 2-point margin");
            if (tt.PlayerServes == srv10_10) Note("BUG: TT did not switch server every point at 10-10 -> 11-10");

            tt.AwardPoint(false); // 11-11 -> server MUST switch back!
            if (tt.PlayerServes != srv10_10) Note("BUG: TT did not switch server at 11-10 -> 11-11");

            tt.AwardPoint(true); // 12-11 -> still not over
            if (tt.IsMatchOver) Note("BUG: TT ended at 12-11 without 2-point margin");

            TableTennisScoreEvent winEv = tt.AwardPoint(true); // 13-11 -> Match Won!
            if (winEv != TableTennisScoreEvent.MatchWon || !tt.IsMatchOver || !tt.PlayerWonMatch)
            {
                Note($"BUG: TT failed to finish at 13-11 (ev={winEv}, over={tt.IsMatchOver})");
            }
            else
            {
                Note("TableTennisScoringEngine verified: 11-pt win-by-2, serve switch every 2 pts & every 1 pt at 10-10 ✓");
            }
        }
    }
}
#endif
