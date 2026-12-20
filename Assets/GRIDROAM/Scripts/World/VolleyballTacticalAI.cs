using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Allocation-free 8 Hz (0.125 s tick) tactical AI for 2v2 Volleyball.
    /// Computes rotation-aware court positioning, front-net blocker tracking,
    /// libero-style back-row seam defence, and AI serve/attack target selection.
    /// </summary>
    public sealed class VolleyballTacticalAI
    {
        public const float DecisionInterval = 0.125f; // 8 Hz (within 5–10 Hz budget)

        private float _accum;

        // Cached tactical targets (local court coordinates) updated at 8 Hz
        public Vector3 Teal0Target;
        public Vector3 Teal1Target;
        public Vector3 Burgundy0Target; // Front blocker / setter
        public Vector3 Burgundy1Target; // Back-row Libero defender

        public float Teal0Speed = 4.2f;
        public float Teal1Speed = 4.2f;
        public float Burgundy0Speed = 3.6f;
        public float Burgundy1Speed = 4.2f;

        public void Reset()
        {
            _accum = DecisionInterval; // Force immediate evaluation on first tick
            Teal0Target = new Vector3(-1.4f, 0f, -2.1f);
            Teal1Target = new Vector3(1.5f, 0f, -5.2f);
            Burgundy0Target = new Vector3(1.4f, 0f, 2.1f);
            Burgundy1Target = new Vector3(-1.5f, 0f, 5.2f);
        }

        /// <summary>
        /// Evaluates court tactics at 8 Hz. Returns true on ticks where decisions updated.
        /// </summary>
        public bool Tick(
            float dt,
            bool playerActive,
            in VolleyballDifficultyProfile diff,
            int targetTeam,
            int targetIdx,
            int teamTouches,
            int tealRotation,
            int burgundyRotation,
            Vector3 flightEnd,
            Vector3 playerLocalPos,
            Vector3 burgundyBlockerPos,
            float halfW,
            float halfL)
        {
            _accum += dt;
            if (_accum < DecisionInterval)
            {
                return false;
            }
            _accum -= DecisionInterval;
            if (_accum > DecisionInterval) _accum = 0f;

            float aiBase = playerActive ? diff.AiBaseSpeed : 4.25f;
            float liberoSpd = playerActive ? diff.LiberoSpeed : 4.65f;
            float blockerSpd = playerActive ? diff.BlockerSpeed : 3.25f;
            // Symmetric teammate speed: Teal AI teammate moves at the same tier-scaled speed as Burgundy!
            float mateSpd = liberoSpd;

            Vector3 catchPos = new Vector3(
                Mathf.Clamp(flightEnd.x, -halfW + 0.45f, halfW - 0.45f),
                0f,
                Mathf.Clamp(flightEnd.z, -halfL + 0.55f, halfL - 0.55f));

            // Rotation-based subtle lateral shift so court formation reflects current rotation (1..6)
            float tealRotSign = (tealRotation % 2 == 0) ? 1f : -1f;
            float burgRotSign = (burgundyRotation % 2 == 0) ? 1f : -1f;

            Vector3 teal0Ready = new Vector3(tealRotSign * -1.35f, 0f, -2.05f);
            Vector3 teal1Ready = new Vector3(tealRotSign * 1.45f, 0f, -5.15f);
            Vector3 burg0Ready = new Vector3(burgRotSign * 1.35f, 0f, 2.05f);
            Vector3 burg1Ready = new Vector3(burgRotSign * -1.45f, 0f, 5.25f);

            // --- TEAL TEAM TARGETS ---
            if (targetTeam == 0)
            {
                if (targetIdx == 0)
                {
                    Teal0Target = catchPos;
                    Teal0Speed = mateSpd;
                    Teal1Target = teal1Ready;
                    Teal1Speed = mateSpd;
                }
                else
                {
                    // Ball going to Teal[1] (player or ambient AI).
                    // If human player is far from the landing zone, Teal[0] shadows the landing zone
                    // so they can step in and cover serves/digs if the human player stands still or misses!
                    float playerDistToBall = Vector2.Distance(
                        new Vector2(playerLocalPos.x, playerLocalPos.z),
                        new Vector2(catchPos.x, catchPos.z));
                    if (playerActive && teamTouches == 0 && playerDistToBall > 2.10f)
                    {
                        Teal0Target = catchPos;
                        Teal0Speed = mateSpd;
                    }
                    else if (playerActive && teamTouches >= 2 && playerDistToBall > 2.45f)
                    {
                        Teal0Target = catchPos;
                        Teal0Speed = mateSpd;
                    }
                    else
                    {
                        // Teammate[0] moves to optimal front setting position
                        Teal0Target = new Vector3(Mathf.Clamp(tealRotSign * -1.15f, -2.2f, 2.2f), 0f, -1.95f);
                        Teal0Speed = aiBase;
                    }
                    Teal1Target = catchPos;
                    Teal1Speed = mateSpd;
                }
            }
            else
            {
                // Burgundy has the ball -> Teal is on DEFENSE (symmetric with Burgundy's blocker + libero logic!)
                bool burgPreparingAttack = teamTouches >= 2;
                if (burgPreparingAttack)
                {
                    float attackerX = flightEnd.x;
                    if (playerActive && playerLocalPos.z < -3.05f)
                    {
                        // Human player is defending back court -> Teal[0] tracks Burgundy attacker at the net to block!
                        float blockX = Mathf.Clamp(attackerX * 0.88f, -3.15f, 3.15f);
                        Teal0Target = new Vector3(blockX, 0f, -1.12f);
                        Teal0Speed = blockerSpd;
                    }
                    else
                    {
                        // Human player is near the net -> Teal[0] drops into back-row Libero seam defence!
                        float seamX = Mathf.Clamp(-playerLocalPos.x * 0.72f + (attackerX > 0f ? -0.85f : 0.85f), -3.25f, 3.25f);
                        float seamZ = -Mathf.Clamp(5.15f + (diff.Tier * 0.12f), 4.65f, 5.95f);
                        Teal0Target = new Vector3(seamX, 0f, seamZ);
                        Teal0Speed = liberoSpd;
                    }
                }
                else
                {
                    float coverX = playerActive ? Mathf.Clamp(-playerLocalPos.x * 0.65f, -2.6f, 2.6f) : teal0Ready.x;
                    float coverZ = playerActive && playerLocalPos.z > -3.1f ? -4.75f : -2.15f;
                    Teal0Target = new Vector3(coverX, 0f, coverZ);
                    Teal0Speed = liberoSpd * 0.92f;
                }
                Teal1Target = teal1Ready;
                Teal1Speed = liberoSpd * 0.88f;
            }

            // --- BURGUNDY TEAM TARGETS (Front Blocker [0] + Back-Row Libero [1]) ---
            if (targetTeam == 1)
            {
                // Ball is heading to Burgundy's court
                if (targetIdx == 0)
                {
                    Burgundy0Target = catchPos;
                    Burgundy0Speed = aiBase;

                    // Libero stays ready behind 3m line to cover block rebounds or approach for back-row pipe
                    float liberoCoverX = Mathf.Clamp(-catchPos.x * 0.45f, -2.4f, 2.4f);
                    Burgundy1Target = new Vector3(liberoCoverX, 0f, 4.85f);
                    Burgundy1Speed = liberoSpd * 0.85f;
                }
                else
                {
                    // Libero[1] pursues the incoming serve/spike/dig!
                    Burgundy1Target = catchPos;
                    Burgundy1Speed = liberoSpd;

                    // Front player[0] prepares at net setting spot
                    Burgundy0Target = new Vector3(Mathf.Clamp(burgRotSign * 1.15f, -2.1f, 2.1f), 0f, 1.90f);
                    Burgundy0Speed = aiBase * 0.90f;
                }
            }
            else
            {
                // Teal has the ball -> Burgundy is on DEFENSE!
                bool tealPreparingAttack = teamTouches >= 2 || (playerActive && teamTouches >= 1);
                if (tealPreparingAttack)
                {
                    // Front Blocker[0] tracks attacker's X at the net (z = 1.15m)
                    float attackerX = playerActive ? playerLocalPos.x : flightEnd.x;
                    float blockX = Mathf.Clamp(attackerX * 0.88f, -3.15f, 3.15f);
                    Burgundy0Target = new Vector3(blockX, 0f, 1.12f);
                    Burgundy0Speed = blockerSpd;

                    // LIBERO-STYLE BACK-ROW DEFENCE:
                    // Blocker seals the line/straight lane; Libero shifts into the open cross-court diagonal seam
                    // behind the 3m attack line (z = 4.7..5.9m) so they can dig hard cross-court spikes!
                    float seamX = Mathf.Clamp(-burgundyBlockerPos.x * 0.72f + (attackerX > 0f ? -0.85f : 0.85f), -3.25f, 3.25f);
                    float seamZ = Mathf.Clamp(5.15f + (diff.Tier * 0.12f), 4.65f, 5.95f);
                    Burgundy1Target = new Vector3(seamX, 0f, seamZ);
                    Burgundy1Speed = liberoSpd;
                }
                else
                {
                    // Base defensive posture
                    Burgundy0Target = burg0Ready;
                    Burgundy0Speed = blockerSpd * 0.92f;
                    Burgundy1Target = burg1Ready;
                    Burgundy1Speed = liberoSpd * 0.88f;
                }
            }

            return true;
        }

        /// <summary>
        /// Chooses whether an AI server uses Jump Serve or Float Serve.
        /// </summary>
        public static VolleyballServeType ChooseAiServeType(in VolleyballDifficultyProfile diff, int ownScore, int oppScore)
        {
            float jumpChance = diff.AiJumpServeRate;
            // Under late-set pressure (20+ points), AI plays slightly safer unless trailing
            if (ownScore >= 21 && ownScore >= oppScore) jumpChance *= 0.78f;
            else if (oppScore >= 21 && ownScore < oppScore) jumpChance = Mathf.Min(0.92f, jumpChance + 0.15f);
            return Random.value < jumpChance ? VolleyballServeType.Jump : VolleyballServeType.Float;
        }

        /// <summary>
        /// Picks a realistic attack landing target on the opponent's court, aiming away from the defender
        /// and occasionally mixing in a short drop-tip over the blocker.
        /// </summary>
        public static Vector3 ChooseAiAttackTarget(
            int targetTeam,
            in VolleyballDifficultyProfile diff,
            Vector3 oppFrontPos,
            Vector3 oppBackPos,
            float halfW,
            float halfL,
            out bool isTip)
        {
            float zSign = targetTeam == 0 ? -1f : 1f;
            isTip = Random.value < (0.16f + diff.Tier * 0.03f);

            if (isTip)
            {
                float tipX = Mathf.Clamp(-oppFrontPos.x * 0.65f + Random.Range(-0.9f, 0.9f), -halfW + 0.85f, halfW - 0.85f);
                float tipZ = zSign * Random.Range(1.85f, 3.05f);
                return new Vector3(tipX, 0.92f, tipZ);
            }

            // Aim away from the back-row defender for smart cross-court/line placement
            float awayX = oppBackPos.x >= 0f
                ? Random.Range(-halfW + 0.65f, -0.55f)
                : Random.Range(0.55f, halfW - 0.65f);
            // Slight randomness so lower tiers aren't robotic
            float mix = Mathf.Lerp(0.45f, 0.92f, diff.Tier / 4f);
            float aimX = Mathf.Lerp(Random.Range(-halfW + 0.7f, halfW - 0.7f), awayX, mix);
            float aimZ = zSign * Random.Range(3.6f, halfL - 0.75f);
            return new Vector3(Mathf.Clamp(aimX, -halfW + 0.45f, halfW - 0.45f), 0.96f, aimZ);
        }
    }
}
