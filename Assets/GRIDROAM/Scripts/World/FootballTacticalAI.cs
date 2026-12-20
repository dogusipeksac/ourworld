using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Low-frequency (5-10 Hz), zero-allocation positional AI &amp; ball-play math for LiveFootballMatch.
    /// Keeps teams in structured shapes (GK, Defender, Midfielder, Forward) without ball-swarming.
    /// </summary>
    public static class FootballTacticalAI
    {
        public static FootballRole GetDefaultRole(int teamIndex, int playerIndex, int teamCount)
        {
            if (playerIndex == 0) return FootballRole.Goalkeeper;
            if (teamCount <= 3)
            {
                // 3v3 Halı Saha: Red[1]=Midfielder (Player), Red[2]=Forward; Blue[1]=Defender, Blue[2]=Forward
                if (teamIndex == 0)
                {
                    return playerIndex == 1 ? FootballRole.Midfielder : FootballRole.Forward;
                }
                return playerIndex == 1 ? FootballRole.Defender : FootballRole.Forward;
            }

            if (playerIndex == 1) return FootballRole.Defender;
            if (playerIndex == teamCount - 1) return FootballRole.Forward;
            return FootballRole.Midfielder;
        }

        /// <summary>
        /// Computes normalized opponent pressure [0..1] on a carrier at <paramref name="carrierPos"/>.
        /// </summary>
        public static float ComputeOpponentPressure01(
            Vector3 carrierPos,
            ProceduralHumanoid[] opponents,
            bool[] oppSentOff,
            bool includeHumanAtIndex1,
            Vector3 humanPos)
        {
            float closestDistSq = 999f;
            if (opponents != null)
            {
                for (int i = 1; i < opponents.Length; i++)
                {
                    if (oppSentOff != null && i < oppSentOff.Length && oppSentOff[i]) continue;
                    Vector3 oppPos;
                    if (includeHumanAtIndex1 && i == 1)
                    {
                        oppPos = humanPos;
                    }
                    else
                    {
                        if (opponents[i] == null || !opponents[i].gameObject.activeSelf) continue;
                        oppPos = opponents[i].transform.localPosition;
                    }

                    float dx = oppPos.x - carrierPos.x;
                    float dz = oppPos.z - carrierPos.z;
                    float dSq = dx * dx + dz * dz;
                    if (dSq < closestDistSq) closestDistSq = dSq;
                }
            }

            // Full pressure at <= 1.1m, zero pressure at >= 3.6m
            float dist = Mathf.Sqrt(closestDistSq);
            return Mathf.Clamp01((3.6f - dist) / 2.5f);
        }

        /// <summary>
        /// Evaluates pass dispersion in meters based on distance, opponent pressure, technique, and fatigue.
        /// </summary>
        public static float ComputePassErrorMeters(
            float passDistance,
            float pressure01,
            float techniqueBonus01,
            float fatigue01,
            float baseErrorMeters)
        {
            float distFactor = Mathf.Clamp(passDistance / 11.0f, 0.25f, 1.85f);
            float pressureFactor = 1f + pressure01 * 0.95f;
            float fatigueFactor = 1f + fatigue01 * 0.55f;
            float techReduction = Mathf.Clamp(1f - techniqueBonus01 * 1.6f, 0.42f, 1f);
            return baseErrorMeters * distFactor * pressureFactor * fatigueFactor * techReduction;
        }

        /// <summary>
        /// Evaluates shot dispersion in meters based on power/charge trade-off, pressure, technique, and fatigue.
        /// </summary>
        public static float ComputeShotErrorMeters(
            float charge01,
            bool inSweetSpot,
            bool isOvercharged,
            float pressure01,
            float techniqueBonus01,
            float fatigue01,
            float baseErrorMeters)
        {
            float chargeFactor;
            if (isOvercharged) chargeFactor = 2.15f;
            else if (inSweetSpot) chargeFactor = 0.58f;
            else if (charge01 < 0.30f) chargeFactor = 0.48f; // Placed low finesse: high accuracy, lower power
            else chargeFactor = Mathf.Lerp(0.65f, 1.15f, charge01);

            float pressureFactor = 1f + pressure01 * 0.65f;
            float fatigueFactor = 1f + fatigue01 * 0.45f;
            float techReduction = Mathf.Clamp(1f - techniqueBonus01 * 1.45f, 0.45f, 1f);
            return baseErrorMeters * chargeFactor * pressureFactor * fatigueFactor * techReduction;
        }

        /// <summary>
        /// Computes tactical target positions, intents and desired speeds for one team's outfield players.
        /// Called at ~7 Hz from LiveFootballMatch.
        /// </summary>
        public static void PlanOutfieldTeam(
            int teamIdx,
            ProceduralHumanoid[] team,
            ProceduralHumanoid[] opponents,
            FootballRole[] roles,
            Vector3[] homes,
            float[] staminas,
            bool[] sentOff,
            bool humanControlsIndex1,
            Vector3 humanPos,
            Vector3 ballPos,
            int carrierTeam,
            int carrierIdx,
            float wallPassRunTimer,
            float halfW,
            float halfL,
            float baseMoveSpeed,
            float sprintBonus,
            float pressAggression,
            Vector3[] outTargets,
            float[] outSpeeds,
            FootballAiIntent[] outIntents)
        {
            if (team == null) return;
            float attackDir = teamIdx == 0 ? 1f : -1f;
            int count = team.Length;

            // 1. Decide which SINGLE outfield player presses the ball carrier or tracks a loose ball (no swarming!).
            int designatedPresser = -1;
            float bestPressScore = float.MaxValue;

            if (carrierTeam != teamIdx)
            {
                for (int i = 1; i < count; i++)
                {
                    if (sentOff[i]) continue;
                    bool isHuman = humanControlsIndex1 && i == 1;
                    if (!isHuman && (team[i] == null || !team[i].gameObject.activeSelf)) continue;

                    Vector3 p = isHuman ? humanPos : team[i].transform.localPosition;
                    float dx = p.x - ballPos.x;
                    float dz = p.z - ballPos.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);

                    // Slight role preference: Defenders press in defensive half, Midfielders/Forwards press higher up
                    float roleBias = 0f;
                    bool ballInOwnHalf = (ballPos.z * attackDir) < 0f;
                    if (roles[i] == FootballRole.Defender && ballInOwnHalf) roleBias = -0.8f;
                    else if (roles[i] == FootballRole.Midfielder) roleBias = -0.35f;

                    float score = dist + roleBias;
                    if (score < bestPressScore)
                    {
                        bestPressScore = score;
                        designatedPresser = i;
                    }
                }
            }

            // Find the most dangerous opposing outfield threat (for CoverSpace marking)
            Vector3 dangerOppPos = new Vector3(-ballPos.x * 0.6f, 0f, ballPos.z - attackDir * 2.5f);
            float dangerScore = float.MinValue;
            if (opponents != null)
            {
                for (int o = 1; o < opponents.Length; o++)
                {
                    if (opponents[o] == null || !opponents[o].gameObject.activeSelf) continue;
                    if (carrierTeam == (1 - teamIdx) && carrierIdx == o) continue; // Presser already handles carrier
                    Vector3 op = opponents[o].transform.localPosition;
                    // Closer to our goal = more dangerous
                    float threat = -op.z * attackDir;
                    if (threat > dangerScore)
                    {
                        dangerScore = threat;
                        dangerOppPos = op;
                    }
                }
            }

            // 2. Assign each outfield AI its role-based tactical target
            for (int i = 1; i < count; i++)
            {
                if (sentOff[i])
                {
                    outIntents[i] = FootballAiIntent.HoldShape;
                    outSpeeds[i] = 0f;
                    continue;
                }
                if (humanControlsIndex1 && i == 1) continue;
                if (team[i] == null || !team[i].gameObject.activeSelf) continue;
                if (carrierTeam == teamIdx && carrierIdx == i) continue;

                float stamina01 = Mathf.Clamp01(staminas[i] / 100f);
                float fatigueSlowdown = stamina01 < 0.30f ? Mathf.Lerp(0.78f, 1f, stamina01 / 0.30f) : 1f;
                bool canSprint = staminas[i] > 18f;

                Vector3 myPos = team[i].transform.localPosition;
                Vector3 target;
                float desiredSpeed = baseMoveSpeed * fatigueSlowdown;
                FootballAiIntent intent;

                if (carrierTeam == -1)
                {
                    // Loose ball: only designated player chases; others hold compact shape
                    if (i == designatedPresser)
                    {
                        intent = FootballAiIntent.TrackLooseBall;
                        target = new Vector3(ballPos.x, 0f, ballPos.z);
                        desiredSpeed = (baseMoveSpeed + (canSprint ? sprintBonus : 0f)) * fatigueSlowdown;
                    }
                    else
                    {
                        intent = FootballAiIntent.HoldShape;
                        float shiftZ = Mathf.Clamp(ballPos.z * 0.55f + homes[i].z * 0.45f, -halfL + 2.4f, halfL - 2.4f);
                        float shiftX = Mathf.Clamp(homes[i].x * 0.75f + ballPos.x * 0.25f, -halfW + 1.2f, halfW - 1.2f);
                        target = new Vector3(shiftX, 0f, shiftZ);
                    }
                }
                else if (carrierTeam == teamIdx)
                {
                    // Our team has possession: make intelligent runs or offer passing triangle!
                    Vector3 carrierPos = (humanControlsIndex1 && carrierIdx == 1)
                        ? humanPos
                        : (team[carrierIdx] != null ? team[carrierIdx].transform.localPosition : ballPos);

                    float oppositeFlankX = carrierPos.x >= 0f ? -halfW * 0.54f : halfW * 0.54f;

                    if (roles[i] == FootballRole.Forward || (teamIdx == 0 && wallPassRunTimer > 0f))
                    {
                        intent = FootballAiIntent.MakeRun;
                        float runAhead = (teamIdx == 0 && wallPassRunTimer > 0f) ? 6.2f : 4.4f;
                        float targetZ = Mathf.Clamp(carrierPos.z + attackDir * runAhead, -halfL + 2.2f, halfL - 1.8f);
                        target = new Vector3(oppositeFlankX, 0f, targetZ);
                        desiredSpeed = (baseMoveSpeed + (canSprint ? sprintBonus * 0.85f : 0f)) * fatigueSlowdown;
                    }
                    else if (roles[i] == FootballRole.Defender)
                    {
                        // Defender holds rest-defense behind the ball to prevent counter-attacks
                        intent = FootballAiIntent.SupportPass;
                        float restZ = Mathf.Clamp(carrierPos.z - attackDir * 3.8f, -halfL + 2.6f, halfL - 3.2f);
                        float restX = Mathf.Clamp(-carrierPos.x * 0.45f, -halfW + 1.5f, halfW - 1.5f);
                        target = new Vector3(restX, 0f, restZ);
                    }
                    else
                    {
                        // Midfielder forms passing triangle at medium depth
                        intent = FootballAiIntent.SupportPass;
                        float midZ = Mathf.Clamp(carrierPos.z + attackDir * 1.6f, -halfL + 2.4f, halfL - 2.4f);
                        target = new Vector3(oppositeFlankX * 0.85f, 0f, midZ);
                    }
                }
                else
                {
                    // Defending: one player presses, others cover passing lanes & space
                    if (i == designatedPresser)
                    {
                        intent = FootballAiIntent.PressCarrier;
                        // Stay slightly goal-side of the ball carrier so we don't dive past them
                        float goalSideOffset = -attackDir * Mathf.Lerp(1.15f, 0.55f, pressAggression);
                        target = new Vector3(ballPos.x, 0f, ballPos.z + goalSideOffset);
                        desiredSpeed = (baseMoveSpeed + (canSprint ? sprintBonus * pressAggression : 0f)) * fatigueSlowdown;
                    }
                    else
                    {
                        intent = FootballAiIntent.CoverSpace;
                        // Bisect the space between the dangerous opponent and our own goal!
                        Vector3 ownGoal = new Vector3(0f, 0f, -attackDir * (halfL - 1.2f));
                        Vector3 coverPt = Vector3.Lerp(dangerOppPos, ownGoal, 0.42f);
                        // Also respect horizontal compactness toward the ball
                        coverPt.x = Mathf.Lerp(coverPt.x, ballPos.x * 0.35f, 0.28f);
                        // Keep minimum separation from the presser to avoid bunching
                        if (designatedPresser > 0 && designatedPresser < count)
                        {
                            Vector3 pressPos = (humanControlsIndex1 && designatedPresser == 1)
                                ? humanPos
                                : (team[designatedPresser] != null ? team[designatedPresser].transform.localPosition : ballPos);
                            Vector3 sep = coverPt - pressPos;
                            sep.y = 0f;
                            if (sep.sqrMagnitude < 6.25f) // < 2.5m
                            {
                                Vector3 push = sep.sqrMagnitude > 0.01f ? sep.normalized : new Vector3(homes[i].x >= 0f ? 1f : -1f, 0f, -attackDir);
                                coverPt = pressPos + push * 2.8f;
                            }
                        }
                        target = coverPt;
                        // Jog into cover unless badly out of position
                        float distToCoverSq = (target - myPos).sqrMagnitude;
                        if (distToCoverSq > 16f && canSprint)
                        {
                            desiredSpeed = (baseMoveSpeed + sprintBonus * 0.55f) * fatigueSlowdown;
                        }
                    }
                }

                target.x = Mathf.Clamp(target.x, -halfW + 0.9f, halfW - 0.9f);
                target.z = Mathf.Clamp(target.z, -halfL + 1.5f, halfL - 1.5f);

                outTargets[i] = target;
                outSpeeds[i] = desiredSpeed;
                outIntents[i] = intent;
            }
        }
    }
}
