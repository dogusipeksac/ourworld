#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode streetsports: verifies Mahalle Street Sports schedule/weather refusals (03:00 &amp; rain),
    /// evening neighbour gathering, pickup match lifecycle (3-corners penalty rule), friendship growth,
    /// leaderboard updates, payout caps (40-200 TL), and yard/window consequences.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_streetsports()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();

            StreetSportsManager mgr = StreetSportsManager.Instance;
            if (mgr == null)
            {
                Note("BUG: StreetSportsManager.Instance missing after world load");
                yield break;
            }

            DayNightCycle clock = DayNightCycle.Instance;
            NeighborhoodWeatherSystem weather = NeighborhoodWeatherSystem.Instance;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null)
            {
                Note("BUG: SaveManager.Instance.Data is null");
                yield break;
            }

            // The save can leave the player anywhere; a match is called off when they are away from the pitch. Beside it, not on it: a touched ball flies into the yards.
            Mode.SetOnFootMode(true);
            Mode.FootController.TeleportTo(Ground(new Vector3(-62f, .2f, 4f)), Quaternion.identity);
            yield return 1f;

            if (d.money < 500) d.money = 500;
            if (d.reputationXp < 50) d.reputationXp = 50;

            // --- 1. Late-night refusal (03:00) ---
            _context = "late_night";
            if (weather != null) weather.SetWeather(NeighborhoodWeatherState.Clear);
            if (clock != null) clock.SetTimeOfDay(3.0f);
            yield return 0.4f;
            mgr.ForceEvaluateGatheringNow();

            if (mgr.GatheredCount > 0)
                Note($"BUG: neighbors gathered at 03:00 (count={mgr.GatheredCount})");
            if (mgr.TryStartPickupGame(StreetMatchRuleSet.KaleKale, out string nightFb))
                Note("BUG: pickup game started at 03:00!");
            else
                Note("03:00 refusal ok: " + nightFb);

            // --- 2. Rain refusal (18:30 + SummerShower) ---
            _context = "rain";
            if (clock != null) clock.SetTimeOfDay(18.5f);
            if (weather != null)
            {
                weather.SetWeather(NeighborhoodWeatherState.SummerShower);
                yield return 0.4f;
                mgr.ForceEvaluateGatheringNow();

                if (mgr.GatheredCount > 0)
                    Note($"BUG: neighbors gathered in rain (count={mgr.GatheredCount})");
                if (mgr.TryStartPickupGame(StreetMatchRuleSet.KaleKale, out string rainFb))
                    Note("BUG: pickup game started in rain!");
                else
                    Note("rain refusal ok: " + rainFb);

                weather.SetWeather(NeighborhoodWeatherState.Clear);
            }
            else
            {
                Note("weather system not present, skipping rain check");
            }

            // --- 3. Evening gathering & pickup match ---
            _context = "gather_evening";
            if (clock != null) clock.SetTimeOfDay(18.5f);
            Time.timeScale = 2.5f;
            float waitGather = 0f;
            while (mgr.GatheredCount < StreetSportsCatalog.MinNeighborsToStart && waitGather < 10f)
            {
                yield return 0.35f;
                waitGather += 0.35f;
            }
            Time.timeScale = 1f;

            Note($"evening gathered count={mgr.GatheredCount}, state={mgr.State}");
            if (mgr.GatheredCount < StreetSportsCatalog.MinNeighborsToStart)
            {
                Note($"BUG: expected >= {StreetSportsCatalog.MinNeighborsToStart} gathered neighbors in evening, got {mgr.GatheredCount}");
                yield break;
            }

            // UI Panel smoke test
            _context = "panel_ui";
            StreetSportsPanel panel = StreetSportsPanel.EnsureInstance();
            panel.Open(0);
            yield return 0.3f;
            panel.Open(1);
            yield return 0.3f;
            panel.Open(2);
            yield return 0.3f;
            panel.Close();

            // Snapshot before match
            _context = "pickup_match";
            int moneyBefore = d.money;
            int friendshipBefore = mgr.GetTotalFriendshipSum();
            int matchesBefore = d.streetSportsMatchesPlayed;
            int pointsBefore = d.streetSportsPlayerPoints;
            int repBefore = NeighborhoodReputation.CurrentXp;

            if (!mgr.TryStartPickupGame(StreetMatchRuleSet.ThreeCornersPenalty, out string startFb))
            {
                Note("BUG: failed to start evening pickup game: " + startFb);
                yield break;
            }
            Note("match started: " + startFb);

            Time.timeScale = 4.0f;
            float waitMatch = 0f;
            while ((mgr.State == StreetMatchState.Playing || mgr.State == StreetMatchState.PenaltyKick) && waitMatch < 25f)
            {
                yield return 0.35f;
                waitMatch += 0.35f;
            }
            Time.timeScale = 1f;

            if (mgr.State == StreetMatchState.Playing || mgr.State == StreetMatchState.PenaltyKick)
            {
                Note("BUG: pickup match did not finish within timeout");
                mgr.CancelActiveMatch("timeout");
                yield break;
            }

            StreetMatchSummary sum = mgr.LastMatchSummary;
            int friendshipAfter = mgr.GetTotalFriendshipSum();
            int payout = sum.PayoutTl;
            int moneyDelta = d.money - moneyBefore;
            int repAfter = NeighborhoodReputation.CurrentXp;

            Note($"match ended: score={sum.PlayerTeamScore}-{sum.RivalTeamScore}, playerGoals={sum.PlayerGoals}, penalties={sum.PenaltiesAwarded}, payout={payout} TL (moneyDelta={moneyDelta}), friendship {friendshipBefore}->{friendshipAfter}, rep {repBefore}->{repAfter}, rank=#{mgr.GetPlayerLeaderboardRank()}");

            if (!mgr.HasCompletedMatch || d.streetSportsMatchesPlayed != matchesBefore + 1)
                Note($"BUG: streetSportsMatchesPlayed did not increment ({matchesBefore} -> {d.streetSportsMatchesPlayed})");
            if (payout < StreetSportsCatalog.MinPickupPayoutTl || payout > StreetSportsCatalog.MaxPickupPayoutTl)
                Note($"BUG: pickup payout {payout} TL out of cap [{StreetSportsCatalog.MinPickupPayoutTl}, {StreetSportsCatalog.MaxPickupPayoutTl}]");
            if (moneyDelta != payout)
                Note($"BUG: player money delta {moneyDelta} != payout {payout}");
            if (friendshipAfter <= friendshipBefore)
                Note($"BUG: friendship did not increase ({friendshipBefore} -> {friendshipAfter})");
            if (repAfter <= repBefore)
                Note($"BUG: neighborhood reputation did not increase ({repBefore} -> {repAfter})");

            // Verify leaderboard reflects updated player record
            StreetLeaderboardRow[] board = new StreetLeaderboardRow[StreetSportsCatalog.Neighbors.Length + 1];
            int boardCount = mgr.GetLeaderboard(board);
            bool foundPlayerRow = false;
            for (int i = 0; i < boardCount; i++)
            {
                if (board[i].IsPlayer)
                {
                    foundPlayerRow = true;
                    Note($"leaderboard player row: rank #{i + 1}, pts={board[i].Points}, wins={board[i].Wins}, goals={board[i].Goals}, matches={board[i].Matches}");
                    if (board[i].Matches != d.streetSportsMatchesPlayed || board[i].Points != d.streetSportsPlayerPoints)
                        Note("BUG: leaderboard row out of sync with SaveData");
                    break;
                }
            }
            if (!foundPlayerRow) Note("BUG: player row missing from leaderboard");
            if (sum.Won && d.streetSportsPlayerPoints <= pointsBefore)
                Note("BUG: won match but leaderboard points did not increase");

            // --- 4. Window & Yard consequence checks ---
            _context = "consequences";
            int repBeforeInc = NeighborhoodReputation.CurrentXp;
            int winIncBefore = d.streetSportsWindowIncidents;
            mgr.HandleBallPropertyHit(isWindow: true, mgr.PitchCenter, "NeighborWindow");
            if (d.streetSportsWindowIncidents != winIncBefore + 1)
                Note("BUG: window incident counter did not increment");
            if (NeighborhoodReputation.CurrentXp >= repBeforeInc)
                Note($"BUG: reputation did not drop after window hit ({repBeforeInc} -> {NeighborhoodReputation.CurrentXp})");

            // Advance past 4s incident cooldown
            Time.timeScale = 4.0f;
            yield return 1.25f;
            Time.timeScale = 1f;

            mgr.HandleBallPropertyHit(isWindow: false, mgr.PitchCenter, "NeighborYard");
            if (!mgr.IsBallConfiscated)
                Note("BUG: ball not confiscated after yard hit");
            if (mgr.TryStartPickupGame(StreetMatchRuleSet.KaleKale, out string confFb))
                Note("BUG: pickup game started while ball was confiscated");
            else
                Note("confiscated refusal ok: " + confFb);

            if (!mgr.TryApologizeForBall(out string apFb) || mgr.IsBallConfiscated)
                Note("BUG: apologize did not return confiscated ball");
            else
                Note("apologize ok: " + apFb);

            _context = "done";
            Note("streetsports bot playtest finished cleanly");
        }
    }
}
#endif
