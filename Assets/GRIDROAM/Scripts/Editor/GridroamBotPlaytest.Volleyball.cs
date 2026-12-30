#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode volleyball: verifies Volleyball rules (rally scoring to 25 win-by-2, Bo3/Bo5, deciding set to 15 win-by-2,
    /// rotation 1..6, net/antenna checks), career stat scaling (jump/power/accuracy), then runs a full live match at raised
    /// timeScale exercising Float &amp; Jump serves, bump-set-spike max 3 touches, blocks, digs, rotation changes,
    /// full set/match statistics, and strictly single career payout/XP.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_volleyball()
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

            LiveVolleyballMatch court = Object.FindAnyObjectByType<LiveVolleyballMatch>();
            if (court == null)
            {
                Note("BUG: LiveVolleyballMatch not found in scene");
                yield break;
            }

            // 1. Smoke-test SportsCareerHubPanel UI refresh
            _context = "career-hub";
            SportsCareerHubPanel hub = SportsCareerHubPanel.EnsureInstance();
            hub.Open(0);
            yield return 0.5f;
            hub.Close();
            yield return 0.3f;

            // 2. Verify career stats affect Volleyball jump, power & accuracy
            _context = "career-stats";
            int origSpd = d.athleteSpeedLevel;
            int origPow = d.athletePowerLevel;
            int origTech = d.athleteTechniqueLevel;

            float jumpLv1 = SportsCareerSimulation.GetVolleyballJumpMultiplier();
            float powLv1 = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Volleyball);
            float accLv1 = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Volleyball);

            d.athleteSpeedLevel = 7;
            d.athletePowerLevel = 7;
            d.athleteTechniqueLevel = 7;
            float jumpLv7 = SportsCareerSimulation.GetVolleyballJumpMultiplier();
            float powLv7 = SportsCareerSimulation.GetPowerMultiplier(SportDiscipline.Volleyball);
            float accLv7 = SportsCareerSimulation.GetTechniqueSweetSpotBonus(SportDiscipline.Volleyball);

            d.athleteSpeedLevel = origSpd;
            d.athletePowerLevel = origPow;
            d.athleteTechniqueLevel = origTech;

            if (jumpLv7 <= jumpLv1 + 0.05f || powLv7 <= powLv1 + 0.05f || accLv7 <= accLv1 + 0.04f)
            {
                Note($"BUG: career stats did not scale volleyball jump/power/acc (jump {jumpLv1:F2}->{jumpLv7:F2}, pow {powLv1:F2}->{powLv7:F2}, acc {accLv1:F3}->{accLv7:F3})");
            }
            else
            {
                Note($"career stats verified: jump {jumpLv1:F2}->{jumpLv7:F2}, power {powLv1:F2}->{powLv7:F2}, accuracy {accLv1:F3}->{accLv7:F3}");
            }

            // 3. Verify VolleyballRules pure scoring, deciding set, rotation & net/antenna logic
            _context = "rules-verify";
            bool rulesOk = true;
            if (VolleyballRules.GetSetTargetPoints(1, 3) != 25 || VolleyballRules.GetSetTargetPoints(3, 3) != 15) rulesOk = false;
            if (VolleyballRules.GetSetTargetPoints(4, 5) != 25 || VolleyballRules.GetSetTargetPoints(5, 5) != 15) rulesOk = false;
            if (VolleyballRules.SetsRequiredToWin(3) != 2 || VolleyballRules.SetsRequiredToWin(5) != 3) rulesOk = false;
            if (VolleyballRules.IsSetWon(25, 24, 1, 3) || !VolleyballRules.IsSetWon(26, 24, 1, 3)) rulesOk = false;
            if (VolleyballRules.IsSetWon(15, 14, 3, 3) || !VolleyballRules.IsSetWon(16, 14, 3, 3)) rulesOk = false;
            if (VolleyballRules.AdvanceRotation(6) != 1 || VolleyballRules.AdvanceRotation(2) != 3) rulesOk = false;
            if (VolleyballRules.CheckNetAndAntennaCrossing(4.35f, 3.0f) != VolleyballPointReason.AntennaFault) rulesOk = false;
            if (VolleyballRules.CheckNetAndAntennaCrossing(0f, 2.0f) != VolleyballPointReason.NetFault) rulesOk = false;
            if (VolleyballRules.CheckNetAndAntennaCrossing(0f, 2.85f) != VolleyballPointReason.UncoveredBall) rulesOk = false;
            if (!rulesOk)
            {
                Note("BUG: VolleyballRules failed set/deuce/deciding-set/rotation/net-antenna validation");
            }
            else
            {
                Note("VolleyballRules verified: Bo3/Bo5, 25 win-by-2, deciding set 15 win-by-2, rotation 1..6, net & antenna checks ✓");
            }

            // Record baseline save state
            int moneyBefore = d.money;
            int xpBefore = d.sportsCareerXp;
            int volleyMatchesBefore = d.volleyballMatchesPlayed;
            int totalMatchesBefore = d.sportsTotalMatchesPlayed;

            // 4. Start live volleyball match via public API
            _context = "start-match";
            Mode.StartArenaSport(court);
            yield return 0.6f;

            if (!court.IsPlayerActive)
            {
                Note("BUG: LiveVolleyballMatch did not become active after StartArenaSport");
                yield break;
            }

            // Ensure Bo3 for deterministic fast completion in bot run
            court.SetMatchFormat(3);
            Note($"volleyball started: tier={court.CurrentDifficulty.Tier} ({court.CurrentDifficulty.ClubNameEn}), Bo{court.BestOfSets}, Set {court.CurrentSetNumber} (to {court.CurrentSetTargetPoints})");

            // 5. Play full match at raised timeScale
            _context = "match-play";
            Time.timeScale = 6f;
            int step = 0;
            float realElapsed = 0f;
            const float maxRealSeconds = 200f;
            int maxTouchObserved = 0;
            bool toggledServeType = false;
            int initialTealRot = court.TealRotation;
            int initialBurgRot = court.BurgundyRotation;
            bool sawRotationChange = false;

            while (!court.IsMatchOver && realElapsed < maxRealSeconds)
            {
                if (court.CurrentTouchCount > maxTouchObserved)
                {
                    maxTouchObserved = court.CurrentTouchCount;
                }
                if (court.TealRotation != initialTealRot || court.BurgundyRotation != initialBurgRot)
                {
                    sawRotationChange = true;
                }

                if (court.Phase == VolleyballMatchPhase.Serving)
                {
                    // Alternate between Float and Jump serves so both serve types are exercised
                    if (step % 2 == 0)
                    {
                        VolleyballServeType beforeType = court.PlayerServeType;
                        court.TriggerSecondaryAction();
                        if (court.PlayerServeType != beforeType) toggledServeType = true;
                    }

                    // Aim left/right across the court
                    float aimX = (step % 3 == 0) ? -0.75f : ((step % 3 == 1) ? 0.75f : 0.1f);
                    Hub.SetTouchMove(new Vector2(aimX, 0.45f));
                    court.TriggerPrimaryAction();
                    // At Time.timeScale = 6f, 0.05s real = 0.30s game time (~0.45 charge), avoiding 0.96+ overcharge faults
                    yield return 0.05f;
                    realElapsed += 0.05f;
                    // Release cleanly in golden sweet spot (0.56 / 0.82 = 0.68)
                    court.TriggerPrimaryRelease(0.56f);
                }
                else
                {
                    // For first 8 rallies of Set 1, stand completely still during rallies to prove AI teammate
                    // receives serves, passes, sets and attacks on their own!
                    bool standStillTest = court.CurrentSetNumber == 1 && (court.TealScore + court.BurgundyScore) < 8;
                    if (standStillTest)
                    {
                        Hub.ClearAllTouchInputs();
                    }
                    else
                    {
                        if (court.IsPlayerAttackSet)
                        {
                            // Aim attacks left/right across rival court instead of hitting the same fixed spot every rally
                            float atkAimX = (step % 2 == 0) ? -0.78f : 0.78f;
                            Hub.SetTouchMove(new Vector2(atkAimX, 0.35f));
                        }
                        else
                        {
                            // Let gentle court assist track ball X cleanly while player taps Primary/Secondary!
                            Hub.ClearAllTouchInputs();
                        }
                        if (step % 5 == 0)
                        {
                            court.TriggerSecondaryAction();
                        }
                        else
                        {
                            court.TriggerPrimaryAction();
                        }
                    }
                }

                step++;
                // Poll every 0.04s real (~0.24s game time at 6x) so the bot catches the 0.82s hit window reliably
                yield return 0.04f;
                realElapsed += 0.04f;
            }

            Hub.ClearAllTouchInputs();
            Time.timeScale = 1f;

            // 6. Validate match completion, set scoring rules, max 3 touches, rotation, stats & single payout
            _context = "verify-fulltime";
            if (!court.IsMatchOver)
            {
                Note($"BUG: volleyball match did not finish within {maxRealSeconds:0}s (Set {court.CurrentSetNumber}, Score {court.TealScore}-{court.BurgundyScore}, Sets {court.TealSetsWon}-{court.BurgundySetsWon})");
            }

            VolleyballMatchStats st = court.GetMatchStats();
            Note($"FINAL VOLLEYBALL: Teal {st.TealSetsWon} - {st.BurgundySetsWon} Burgundy (Won={st.PlayerWon}, SetsPlayed={st.SetsPlayed}, Bo{st.BestOfSets}, Tier={st.DifficultyTier} {court.CurrentDifficulty.ClubNameEn})");
            bool anySetUnder10 = false;
            int totalTealPts = 0;
            int totalBurgPts = 0;
            for (int s = 0; s < st.SetsPlayed; s++)
            {
                st.GetSetScore(s, out int tp, out int bp);
                totalTealPts += tp;
                totalBurgPts += bp;
                int target = VolleyballRules.GetSetTargetPoints(s + 1, st.BestOfSets);
                int winPts = Mathf.Max(tp, bp);
                int diffPts = Mathf.Abs(tp - bp);
                Note($"  Set {s + 1} (target {target}): Teal {tp} - {bp} Burgundy");
                if (winPts < target || diffPts < VolleyballRules.WinByMargin)
                {
                    Note($"BUG: Set {s + 1} score ({tp}-{bp}) violated target {target} / win-by-2 rule");
                }
                if (tp < 10)
                {
                    anySetUnder10 = true;
                    Note($"BUG: Human side (Teal) scored < 10 points in Set {s + 1} ({tp}-{bp})");
                }
            }

            int reqSets = VolleyballRules.SetsRequiredToWin(st.BestOfSets);
            if (court.IsMatchOver && st.TealSetsWon < reqSets && st.BurgundySetsWon < reqSets)
            {
                Note($"BUG: match ended without either team reaching {reqSets} sets ({st.TealSetsWon}-{st.BurgundySetsWon})");
            }

            int totalAces = st.TealAces + st.BurgundyAces;
            float acePct = st.TotalRallies > 0 ? (totalAces * 100f / st.TotalRallies) : 0f;
            float burgAcePct = st.TotalRallies > 0 ? (st.BurgundyAces * 100f / st.TotalRallies) : 0f;
            float avgRallyLen = st.TotalRallies > 0 ? (st.TotalRallyShots / (float)st.TotalRallies) : 0f;
            float tealSideOutPct = st.TealSideOutAttempts > 0 ? (st.TealSideOutWins * 100f / st.TealSideOutAttempts) : 0f;
            float burgSideOutPct = st.BurgundySideOutAttempts > 0 ? (st.BurgundySideOutWins * 100f / st.BurgundySideOutAttempts) : 0f;
            int totalMatchPts = totalTealPts + totalBurgPts;
            float tealPointSharePct = totalMatchPts > 0 ? (totalTealPts * 100f / totalMatchPts) : 0f;

            Note($"  Player Stats: Kills={st.PlayerKills}, Aces={st.PlayerAces}, Blocks={st.PlayerBlocks}, Digs={st.PlayerDigs}, Errors={st.PlayerErrors}, Peak={st.PeakSpeedKmh:0} km/h, Rating={st.PlayerRating:F1}/10");
            Note($"  Team Stats: Teal (K:{st.TealKills} A:{st.TealAces} B:{st.TealBlocks} D:{st.TealDigs} E:{st.TealErrors}) | Burgundy (K:{st.BurgundyKills} A:{st.BurgundyAces} B:{st.BurgundyBlocks} D:{st.BurgundyDigs} E:{st.BurgundyErrors})");
            Note($"  Balance Metrics: Ace%={acePct:F1}% (BurgundyAce%={burgAcePct:F1}%, TotalAces={totalAces}/{st.TotalRallies}) | AvgRally={avgRallyLen:F2}, LongestRally={st.LongestRally} | TealPointShare={tealPointSharePct:F1}% ({totalTealPts}/{totalMatchPts}) | SideOut%: Teal={tealSideOutPct:F1}% ({st.TealSideOutWins}/{st.TealSideOutAttempts}), Burgundy={burgSideOutPct:F1}% ({st.BurgundySideOutWins}/{st.BurgundySideOutAttempts})");
            Note($"  Rules/Flow: Rallies={st.TotalRallies}, LongestRally={st.LongestRally}, Rotations={st.TotalRotations} (T:{st.TealRotations}/B:{st.BurgundyRotations}), MaxTouches={st.MaxTouchesInPlay}, 4Hit={st.FourHitViolations}, Net={st.NetFaults}, Antenna={st.AntennaFaults}, ServeFault={st.ServeFaults}, Out={st.OutFaults}, JumpServes={st.JumpServesUsed}, FloatServes={st.FloatServesUsed}, SoftBlocks={st.SoftBlocks}, LiberoDigs={st.LiberoDigs}");
            Note($"  Career Payout: +{st.CareerPayoutTl} TL | Career XP: +{st.CareerXpEarned}");

            if (acePct > 25f || burgAcePct > 25f)
            {
                Note($"BUG: Ace rate too high (Ace%={acePct:F1}%, BurgundyAce%={burgAcePct:F1}%, limit <= 25%)");
            }
            if (avgRallyLen < 3f || avgRallyLen > 8f)
            {
                Note($"BUG: Average rally out of target range (AvgRally={avgRallyLen:F2} contacts, target 3.0..8.0)");
            }
            if (tealPointSharePct < 35f)
            {
                Note($"BUG: Teal point share too low ({tealPointSharePct:F1}%, target >= 35%)");
            }
            if (tealSideOutPct < 45f || tealSideOutPct > 70f || burgSideOutPct < 45f || burgSideOutPct > 70f)
            {
                Note($"BUG: Side-out % out of 45..70% range (Teal={tealSideOutPct:F1}%, Burgundy={burgSideOutPct:F1}%)");
            }
            if (!anySetUnder10 && st.SetsPlayed > 0 && avgRallyLen >= 3f && avgRallyLen <= 8f && acePct <= 25f && tealPointSharePct >= 35f && tealSideOutPct >= 45f && tealSideOutPct <= 70f && burgSideOutPct >= 45f && burgSideOutPct <= 70f)
            {
                Note($"volleyball balance verified: AvgRally={avgRallyLen:F2} (3-8), Aces={acePct:F1}% (<=25%), TealPts={tealPointSharePct:F1}% (>=35%), SideOut Teal={tealSideOutPct:F1}%/Burg={burgSideOutPct:F1}% (45-70%) ✓");
            }

            // Verify full-match payout is within normalised economy cap
            int maxAllowedVolleyPayout = st.DifficultyTier >= 2 && st.PlayerWon
                ? SportsCareerSimulation.TopTierCupFinalMaxPayoutTl
                : SportsCareerSimulation.FullMatchMaxPayoutTl;
            if (st.CareerPayoutTl < SportsCareerSimulation.FullMatchMinPayoutTl || st.CareerPayoutTl > maxAllowedVolleyPayout)
            {
                Note($"BUG: volleyball payout out of normalized cap (+{st.CareerPayoutTl} TL, expected {SportsCareerSimulation.FullMatchMinPayoutTl}..{maxAllowedVolleyPayout} TL)");
            }
            else
            {
                Note($"volleyball payout within cap (+{st.CareerPayoutTl} TL <= {maxAllowedVolleyPayout} TL) ✓");
            }

            if (st.MaxTouchesInPlay > VolleyballRules.MaxTeamTouches || maxTouchObserved > VolleyballRules.MaxTeamTouches)
            {
                Note($"BUG: team exceeded max 3 touches in valid play (statsMax={st.MaxTouchesInPlay}, observed={maxTouchObserved})");
            }
            if (!sawRotationChange || st.TotalRotations <= 0)
            {
                Note($"BUG: no rotation changes occurred during match (totalRotations={st.TotalRotations})");
            }
            if (!toggledServeType || (st.JumpServesUsed + st.FloatServesUsed) <= 0)
            {
                Note($"BUG: serve types not exercised properly (toggled={toggledServeType}, jump={st.JumpServesUsed}, float={st.FloatServesUsed})");
            }
            if (st.TotalRallies <= 0)
            {
                Note("BUG: zero rallies recorded");
            }

            // Verify career payout & XP applied strictly once
            int moneyAfter = d.money;
            int xpAfter = d.sportsCareerXp;
            int volleyMatchesAfter = d.volleyballMatchesPlayed;
            int totalMatchesAfter = d.sportsTotalMatchesPlayed;

            Note($"career delta: money {moneyBefore}->{moneyAfter} (+{moneyAfter - moneyBefore}), xp {xpBefore}->{xpAfter} (+{xpAfter - xpBefore}), volleyMatches {volleyMatchesBefore}->{volleyMatchesAfter}");
            if (moneyAfter <= moneyBefore)
            {
                Note($"BUG: volleyball career payout not applied (money {moneyBefore} -> {moneyAfter})");
            }
            if (xpAfter <= xpBefore)
            {
                Note($"BUG: volleyball career XP not applied (xp {xpBefore} -> {xpAfter})");
            }
            if (volleyMatchesAfter != volleyMatchesBefore + 1 || totalMatchesAfter != totalMatchesBefore + 1)
            {
                Note($"BUG: volleyball match count wrong (volley {volleyMatchesBefore}->{volleyMatchesAfter}, total {totalMatchesBefore}->{totalMatchesAfter})");
            }

            yield return 1.5f;
            if (d.money != moneyAfter || d.sportsCareerXp != xpAfter || d.volleyballMatchesPlayed != volleyMatchesAfter)
            {
                Note($"BUG: volleyball career payout/XP applied more than once! money {moneyAfter}->{d.money}, xp {xpAfter}->{d.sportsCareerXp}");
            }
            else
            {
                Note("career payout/XP applied strictly once ✓");
            }

            // Cleanly exit court
            _context = "exit-match";
            court.EndPlayerMatch();
            Mode.SetOnFootMode(snapCamera: false);
            yield return 0.5f;
            if (court.IsPlayerActive)
            {
                Note("BUG: court still reports IsPlayerActive after EndPlayerMatch");
            }

            _context = "done";
            Note("volleyball bot test completed");
        }
    }
}
#endif
