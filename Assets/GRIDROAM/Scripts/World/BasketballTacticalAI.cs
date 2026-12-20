using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Low-frequency (5-10 Hz), zero-allocation basketball simulation math &amp; tactical AI:
    /// - Shot probability from distance, defender contest, release timing, fatigue &amp; career stats
    /// - Shooting foul &amp; reach-in foul risk models
    /// - Positioning-based offensive/defensive rebound scoring
    /// - Offensive spacing (wings, cuts, screens) &amp; man-to-man defense with screen switching
    /// </summary>
    public static class BasketballTacticalAI
    {
        public const float ThreePointRadius = 4.75f;
        public const float DunkLayupRadius = 2.35f;

        public static float ComputeFatigue01(float stamina)
        {
            if (stamina >= 45f) return 0f;
            return Mathf.Clamp01((45f - stamina) / 45f);
        }

        /// <summary>
        /// Computes normalized defender contest [0..1] on a shooter at <paramref name="shooterPos"/>.
        /// 0 = wide open (&gt;2.9m), 0.35 = light contest, 0.65 = heavy contest, 1.0 = smothered.
        /// </summary>
        public static float ComputeDefenderContest01(
            Vector3 shooterPos,
            Vector3 hoopPos,
            Vector3 def0Pos,
            Vector3 def1Pos,
            out int closestDefIdx,
            out float closestDist)
        {
            Vector3 toHoop = hoopPos - shooterPos;
            toHoop.y = 0f;
            float hoopDist = toHoop.magnitude;
            Vector3 hoopDir = hoopDist > 0.01f ? toHoop / hoopDist : Vector3.forward;

            float c0 = EvalSingleContest(shooterPos, hoopDir, def0Pos, out float d0);
            float c1 = EvalSingleContest(shooterPos, hoopDir, def1Pos, out float d1);

            if (c0 >= c1)
            {
                closestDefIdx = 0;
                closestDist = d0;
                return c0;
            }
            closestDefIdx = 1;
            closestDist = d1;
            return c1;
        }

        private static float EvalSingleContest(Vector3 shooterPos, Vector3 hoopDir, Vector3 defPos, out float flatDist)
        {
            float dx = defPos.x - shooterPos.x;
            float dz = defPos.z - shooterPos.z;
            flatDist = Mathf.Sqrt(dx * dx + dz * dz);
            if (flatDist >= 2.95f) return 0f;

            float prox = Mathf.Clamp01((2.95f - flatDist) / 2.10f);
            float dot = flatDist > 0.01f ? (dx * hoopDir.x + dz * hoopDir.z) / flatDist : 1f;
            // Defenders between shooter and hoop contest much harder than trailing defenders
            float angleMul = dot >= 0.15f ? 1.0f : (dot >= -0.25f ? 0.72f : 0.42f);
            return Mathf.Clamp01(prox * angleMul);
        }

        /// <summary>
        /// Classifies player shot meter release quality, widening the green sweet spot with Technique + Shoes
        /// and narrowing it slightly under heavy contest or high fatigue.
        /// </summary>
        public static BasketballReleaseQuality ClassifyRelease(
            float charge01,
            bool isTap,
            bool isDunk,
            float techBonus01,
            float contest01,
            float fatigue01,
            out float sweetMin,
            out float sweetMax)
        {
            float halfExpand = techBonus01 * 0.42f - contest01 * 0.045f - fatigue01 * 0.035f;
            sweetMin = Mathf.Clamp(0.60f - halfExpand, 0.46f, 0.67f);
            sweetMax = Mathf.Clamp(0.84f + halfExpand, 0.77f, 0.93f);

            if (isDunk) return BasketballReleaseQuality.Green;
            if (isTap) return BasketballReleaseQuality.Good;
            if (charge01 > 0.95f) return BasketballReleaseQuality.Overcharged;
            if (charge01 >= sweetMin && charge01 <= sweetMax) return BasketballReleaseQuality.Green;
            if (charge01 >= sweetMin - 0.12f && charge01 <= sweetMax + 0.08f) return BasketballReleaseQuality.Good;
            return charge01 < sweetMin ? BasketballReleaseQuality.Early : BasketballReleaseQuality.Late;
        }

        /// <summary>
        /// Realistic player FG make probability driven by distance, defender contest, release timing,
        /// fatigue, and career stats (Power for finishes, Technique for jumpers).
        /// </summary>
        public static float EvaluatePlayerShotChance(
            float distToRim,
            bool isThreePt,
            bool isDunk,
            float contest01,
            BasketballReleaseQuality release,
            float fatigue01,
            float powerMul,
            float techBonus01)
        {
            float basePct;
            if (isDunk)
            {
                basePct = 0.84f + (powerMul - 1f) * 0.30f;
            }
            else if (!isThreePt)
            {
                float t = Mathf.Clamp01((distToRim - DunkLayupRadius) / (ThreePointRadius - DunkLayupRadius));
                basePct = Mathf.Lerp(0.64f, 0.49f, t);
            }
            else
            {
                float deepT = Mathf.Clamp01((distToRim - ThreePointRadius) / 3.8f);
                basePct = Mathf.Lerp(0.44f, 0.25f, deepT);
            }

            float releaseMod = release switch
            {
                BasketballReleaseQuality.Green => 0.30f,
                BasketballReleaseQuality.Good => 0.08f,
                BasketballReleaseQuality.Early => -0.15f,
                BasketballReleaseQuality.Late => -0.17f,
                _ => -0.28f
            };

            float techMod = techBonus01 * 0.42f;
            float contestPenalty = contest01 * (isThreePt ? 0.36f : (isDunk ? 0.24f : 0.28f));
            float fatiguePenalty = fatigue01 * 0.14f;

            return Mathf.Clamp(basePct + releaseMod + techMod - contestPenalty - fatiguePenalty, 0.06f, 0.97f);
        }

        /// <summary>
        /// Realistic player Free Throw make probability from release quality, Technique and fatigue.
        /// </summary>
        public static float EvaluatePlayerFreeThrowChance(
            BasketballReleaseQuality release,
            float techBonus01,
            float fatigue01)
        {
            float basePct = 0.72f + techBonus01 * 0.48f - fatigue01 * 0.08f;
            float releaseMod = release switch
            {
                BasketballReleaseQuality.Green => 0.24f,
                BasketballReleaseQuality.Good => 0.08f,
                BasketballReleaseQuality.Early => -0.16f,
                BasketballReleaseQuality.Late => -0.18f,
                _ => -0.26f
            };
            return Mathf.Clamp(basePct + releaseMod, 0.20f, 0.98f);
        }

        /// <summary>
        /// Realistic AI field-goal make probability from distance, defender contest, fatigue and tier skill.
        /// </summary>
        public static float EvaluateAiShotChance(
            float distToRim,
            bool isThreePt,
            float contest01,
            float fatigue01,
            float twoPtSkill,
            float threePtSkill)
        {
            float basePct;
            if (distToRim <= DunkLayupRadius)
            {
                basePct = Mathf.Clamp(twoPtSkill + 0.18f, 0.56f, 0.84f);
            }
            else if (!isThreePt)
            {
                float t = Mathf.Clamp01((distToRim - DunkLayupRadius) / (ThreePointRadius - DunkLayupRadius));
                basePct = Mathf.Lerp(twoPtSkill + 0.06f, twoPtSkill - 0.06f, t);
            }
            else
            {
                float deepT = Mathf.Clamp01((distToRim - ThreePointRadius) / 3.5f);
                basePct = Mathf.Lerp(threePtSkill, threePtSkill - 0.14f, deepT);
            }

            float contestPenalty = contest01 * (isThreePt ? 0.34f : 0.26f);
            float fatiguePenalty = fatigue01 * 0.12f;
            return Mathf.Clamp(basePct - contestPenalty - fatiguePenalty, 0.08f, 0.88f);
        }

        /// <summary>
        /// Probability of drawing a shooting foul when a defender contests closely (higher on drives &amp; tired defenders).
        /// </summary>
        public static float EvaluateShootingFoulChance(
            bool isDriveOrDunk,
            float contest01,
            float defFatigue01,
            float defAggression)
        {
            if (contest01 < 0.36f) return 0f;
            float baseChance = isDriveOrDunk ? 0.24f : 0.13f;
            float contestFactor = Mathf.Clamp01((contest01 - 0.30f) / 0.70f);
            float fatigueBonus = defFatigue01 * 0.10f;
            float aggBonus = defAggression * 0.12f;
            return Mathf.Clamp(baseChance * (0.65f + contestFactor * 0.85f) + fatigueBonus + aggBonus, 0f, 0.42f);
        }

        /// <summary>
        /// Evaluates steal success probability vs reach-in foul risk based on angle, stats and fatigue.
        /// </summary>
        public static void EvaluateStealAttempt(
            Vector3 stealerPos,
            Vector3 carrierPos,
            Vector3 carrierForward,
            float speedMul,
            float techBonus01,
            float stealerFatigue01,
            float oppTierNorm,
            out float stealChance,
            out float foulChance)
        {
            Vector3 toStealer = stealerPos - carrierPos;
            toStealer.y = 0f;
            float dist = toStealer.magnitude;
            Vector3 dir = dist > 0.01f ? toStealer / dist : carrierForward;
            float frontDot = Vector3.Dot(carrierForward, dir); // >0 = stealer is in front of carrier

            float distFactor = Mathf.Clamp01((2.25f - dist) / 1.45f);
            float angleStealBonus = frontDot >= 0.10f ? 0.12f : -0.10f;
            float angleFoulRisk = frontDot < -0.15f ? 0.22f : (frontDot < 0.15f ? 0.10f : 0.04f);

            stealChance = Mathf.Clamp(
                0.28f + distFactor * 0.26f + angleStealBonus
                + (speedMul - 1f) * 0.22f + techBonus01 * 0.35f
                - stealerFatigue01 * 0.14f - oppTierNorm * 0.10f,
                0.10f, 0.76f);

            foulChance = Mathf.Clamp(
                0.14f + angleFoulRisk + stealerFatigue01 * 0.16f
                - techBonus01 * 0.18f + (1f - distFactor) * 0.10f,
                0.08f, 0.56f);
        }

        /// <summary>
        /// Computes a player's rebound positioning score for a missed shot landing at <paramref name="landingSpot"/>.
        /// Closer to landing spot + inside position (between hoop and ball) + box-out + Power stat win boards.
        /// </summary>
        public static float ComputeReboundScore(
            Vector3 playerPos,
            Vector3 landingSpot,
            Vector3 hoopPos,
            bool isDefense,
            float powerMul,
            float stamina01,
            float skillBonus)
        {
            float dx = playerPos.x - landingSpot.x;
            float dz = playerPos.z - landingSpot.z;
            float distToBall = Mathf.Sqrt(dx * dx + dz * dz);

            float distToRim = Vector2.Distance(new Vector2(playerPos.x, playerPos.z), new Vector2(hoopPos.x, hoopPos.z));
            float ballToRim = Vector2.Distance(new Vector2(landingSpot.x, landingSpot.z), new Vector2(hoopPos.x, hoopPos.z));
            bool hasInsidePosition = distToRim <= ballToRim + 0.45f;

            float score = 5.2f - distToBall * 1.15f;
            if (hasInsidePosition) score += 0.85f;
            if (isDefense) score += 0.55f; // Natural defensive box-out advantage
            score += (powerMul - 1f) * 1.65f;
            score += stamina01 * 0.45f;
            score += skillBonus * 0.90f;
            return score;
        }

        /// <summary>
        /// Computes 7 Hz offensive spacing &amp; man-to-man defensive targets with simple screen switching.
        /// Zero allocations — writes directly into caller-owned arrays.
        /// </summary>
        public static void UpdateTactics(
            float halfW,
            float halfL,
            float rimZ,
            float dirZ,
            int handlerIdx,
            Vector3 off0Pos,
            Vector3 off1Pos,
            Vector3 def0Pos,
            Vector3 def1Pos,
            float defTightness,
            float shotClock,
            bool screenActive,
            int[] defMatchups,
            Vector3[] outOffTargets,
            BasketballAiIntent[] outOffIntents,
            Vector3[] outDefTargets,
            BasketballAiIntent[] outDefIntents,
            ref int screenSwitchCount)
        {
            Vector3 hoopPos = new Vector3(0f, 0f, dirZ * rimZ);
            Vector3 handlerPos = handlerIdx == 0 ? off0Pos : off1Pos;
            int mateIdx = 1 - handlerIdx;
            Vector3 matePos = mateIdx == 0 ? off0Pos : off1Pos;

            // --- 1. Offense: Ball-handler attack lane & off-ball spacing / screen ---
            float handlerSide = handlerPos.x >= 0f ? 1f : -1f;
            float driveDepth = shotClock <= 6f ? 2.8f : 4.2f;
            float driveX = Mathf.Clamp(handlerSide * 1.85f + Mathf.Sin(Time.time * 1.1f) * 0.85f, -halfW + 1.1f, halfW - 1.1f);
            outOffTargets[handlerIdx] = new Vector3(driveX, 0f, dirZ * (rimZ - driveDepth));
            outOffIntents[handlerIdx] = BasketballAiIntent.CutToBasket;

            // Off-ball teammate spacing: opposite 3pt wing/corner, backdoor cut, or ball screen
            if (screenActive)
            {
                // Set a screen slightly above & beside the ball-handler's defender
                Vector3 screenSpot = handlerPos + new Vector3(-handlerSide * 1.15f, 0f, dirZ * 0.95f);
                screenSpot.x = Mathf.Clamp(screenSpot.x, -halfW + 1.1f, halfW - 1.1f);
                screenSpot.z = Mathf.Clamp(screenSpot.z, -halfL + 1.4f, halfL - 1.4f);
                outOffTargets[mateIdx] = screenSpot;
                outOffIntents[mateIdx] = BasketballAiIntent.SetScreen;
            }
            else
            {
                float mateDistToHoop = Vector2.Distance(new Vector2(matePos.x, matePos.z), new Vector2(0f, dirZ * rimZ));
                bool handlerDeep = Mathf.Abs(dirZ * rimZ - handlerPos.z) < 3.6f;
                if (handlerDeep)
                {
                    // Handler drove deep -> spot up on opposite 3-point wing for kick-out!
                    outOffTargets[mateIdx] = new Vector3(-handlerSide * 3.85f, 0f, dirZ * (rimZ - 4.45f));
                    outOffIntents[mateIdx] = BasketballAiIntent.SpacePerimeter;
                }
                else if (mateDistToHoop > 5.8f && shotClock < 14f)
                {
                    // Flash cut toward the weak-side short corner / dunker spot
                    outOffTargets[mateIdx] = new Vector3(-handlerSide * 2.25f, 0f, dirZ * (rimZ - 2.35f));
                    outOffIntents[mateIdx] = BasketballAiIntent.CutToBasket;
                }
                else
                {
                    // Classic 2v2 spacing: opposite wing beyond the 3pt arc
                    outOffTargets[mateIdx] = new Vector3(-handlerSide * 3.75f, 0f, dirZ * (rimZ - 4.95f));
                    outOffIntents[mateIdx] = BasketballAiIntent.SpacePerimeter;
                }
            }

            // --- 2. Defense: Man-to-man with simple screen switch ---
            float offPairDist = Vector2.Distance(new Vector2(off0Pos.x, off0Pos.z), new Vector2(off1Pos.x, off1Pos.z));
            if (offPairDist < 1.65f)
            {
                // Check if switching matchups makes each defender closer to their new man
                int m0 = defMatchups[0];
                int m1 = defMatchups[1];
                Vector3 curTarget0 = m0 == 0 ? off0Pos : off1Pos;
                Vector3 curTarget1 = m1 == 0 ? off0Pos : off1Pos;
                float keepCost = (def0Pos - curTarget0).sqrMagnitude + (def1Pos - curTarget1).sqrMagnitude;
                float swapCost = (def0Pos - curTarget1).sqrMagnitude + (def1Pos - curTarget0).sqrMagnitude;
                if (swapCost + 0.15f < keepCost)
                {
                    defMatchups[0] = m1;
                    defMatchups[1] = m0;
                    screenSwitchCount++;
                }
            }

            // Compute defensive positioning between matchup and hoop
            for (int d = 0; d < 2; d++)
            {
                int assignedOff = defMatchups[d];
                Vector3 manPos = assignedOff == 0 ? off0Pos : off1Pos;
                bool guardingBall = assignedOff == handlerIdx;

                Vector3 manToHoop = hoopPos - manPos;
                manToHoop.y = 0f;
                float dist = manToHoop.magnitude;
                Vector3 dirToHoop = dist > 0.01f ? manToHoop / dist : new Vector3(0f, 0f, dirZ);

                // Tighter on the ball-handler, slight help-sag off the non-shooter
                float cushion = guardingBall
                    ? Mathf.Lerp(1.55f, 0.92f, defTightness)
                    : Mathf.Lerp(2.35f, 1.50f, defTightness);

                Vector3 guardPos = manPos + dirToHoop * Mathf.Min(cushion, dist * 0.72f);
                guardPos.x = Mathf.Clamp(guardPos.x, -halfW + 0.85f, halfW - 0.85f);
                guardPos.z = Mathf.Clamp(guardPos.z, -halfL + 1.0f, halfL - 1.0f);

                outDefTargets[d] = guardPos;
                outDefIntents[d] = guardingBall ? BasketballAiIntent.CloseOutShooter : BasketballAiIntent.GuardMan;
            }
        }

        /// <summary>
        /// Decides whether an AI ball-handler should pass to an open teammate instead of forcing a contested shot.
        /// </summary>
        public static bool ShouldAiPassToOpenMate(
            float handlerContest01,
            float mateContest01,
            float mateDistToRim,
            bool mateIsHuman,
            float shotClock)
        {
            if (shotClock <= 3.0f) return false; // Must get a shot up before 24s violation!
            if (mateContest01 < 0.28f && handlerContest01 >= 0.35f) return true;
            if (mateIsHuman && mateContest01 < 0.38f && Random.value < 0.52f) return true;
            if (mateDistToRim < 3.4f && mateContest01 < 0.35f) return true;
            return handlerContest01 > 0.65f && mateContest01 < handlerContest01 - 0.18f;
        }
    }
}
