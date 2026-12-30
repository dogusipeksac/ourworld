using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    public struct ApproachingVehicleInfo
    {
        public bool Detected;
        public bool Urgent;
        public Vector3 VehiclePos;
        public Vector3 VehicleForward;
        public Vector3 VehicleRight;
        public float Distance;
        public float LateralOffset;
        public float SpeedKmh;
    }

    /// <summary>
    /// Shared zero-allocation intelligent navigation, multi-whisker dual-height obstacle avoidance,
    /// right-hand sidewalk passing, traffic/bicycle detection, rain shelter seeking, and
    /// player-context awareness library powering ALL Hamidiye Mahallesi NPCs & wildlife.
    /// </summary>
    public static class NpcSmartNavigation
    {
        private static readonly RaycastHit[] SweepHits = new RaycastHit[12];
        private static readonly float[] WhiskerAngles = { 0f, 28f, -28f, 58f, -58f };

        private struct CachedWhiskerSteer
        {
            public Vector3 DesiredDir;
            public Vector3 BestDir;
            public float ExpiresAt;
        }

        private static readonly Dictionary<int, CachedWhiskerSteer> SteerCache = new Dictionary<int, CachedWhiskerSteer>(128);
        private static readonly Dictionary<int, bool> IgnoredActorColliders = new Dictionary<int, bool>(1024);

        private struct IndexedRoadSeg
        {
            public float Ax, Az, Bx, Bz, HalfWidth;
        }

        private const float RoadBucketSize = 32f;
        private static readonly List<IndexedRoadSeg> IndexedRoads = new List<IndexedRoadSeg>(512);
        private static readonly Dictionary<long, List<int>> RoadBuckets = new Dictionary<long, List<int>>(256);
        private static bool _staticRoadsIndexed;
        private static bool _networkRoadsIndexed;

        // Outdoor sports pitches & courts where non-match pedestrians, hangout crews and chatting NPCs must NEVER spawn or linger.
        private readonly struct SportsArenaRect
        {
            public readonly float MinX, MaxX, MinZ, MaxZ;
            public SportsArenaRect(float minX, float maxX, float minZ, float maxZ)
            { MinX = minX; MaxX = maxX; MinZ = minZ; MaxZ = maxZ; }
        }

        private static readonly SportsArenaRect[] SportsArenaBounds =
        {
            new SportsArenaRect(-23.4f,  -4.6f,  -57.6f,  -30.4f), // Hamidiye Halı Saha (Football Pitch, center -14, -44)
            new SportsArenaRect(-44.6f, -37.4f,  -22.5f,   -6.2f), // Gürsu Mahalle Street Football Pitch (center -41, -12.6)
            new SportsArenaRect(-175.4f,-152.6f,-213.4f, -198.6f), // Battalgazi Street Football Mini-Pitch (center -164, -206)
            new SportsArenaRect(-48.8f, -33.2f,  -57.4f,  -27.0f), // Gürsu Tennis Court (center -41, -42.2)
            new SportsArenaRect( 33.6f,  48.4f,  -55.4f,  -32.6f), // Hamidiye Basketball Court (center 41, -44)
            new SportsArenaRect( 53.3f,  64.7f,  -53.3f,  -34.7f)  // Hamidiye Beach Volleyball Court (center 59, -44)
        };

        /// <summary>True when <paramref name="worldPos"/> lies inside any outdoor sports pitch or court.</summary>
        public static bool IsInsideSportsCourt(Vector3 worldPos, float extraMargin = 0f)
        {
            return IsInsideSportsCourt(worldPos, out _, out _, extraMargin);
        }

        /// <summary>
        /// True when <paramref name="worldPos"/> lies inside any outdoor sports pitch or court (expanded by <paramref name="extraMargin"/>).
        /// Outputs the shortest horizontal exit direction and push distance outside that arena.
        /// </summary>
        public static bool IsInsideSportsCourt(Vector3 worldPos, out Vector3 pushOutDir, out float pushMeters, float extraMargin = 0f)
        {
            pushOutDir = Vector3.forward;
            pushMeters = 0f;
            float x = worldPos.x;
            float z = worldPos.z;
            for (int i = 0; i < SportsArenaBounds.Length; i++)
            {
                SportsArenaRect r = SportsArenaBounds[i];
                float minX = r.MinX - extraMargin;
                float maxX = r.MaxX + extraMargin;
                float minZ = r.MinZ - extraMargin;
                float maxZ = r.MaxZ + extraMargin;
                if (x >= minX && x <= maxX && z >= minZ && z <= maxZ)
                {
                    float dWest = x - minX;
                    float dEast = maxX - x;
                    float dSouth = z - minZ;
                    float dNorth = maxZ - z;
                    float best = dWest;
                    pushOutDir = Vector3.left;
                    if (dEast < best) { best = dEast; pushOutDir = Vector3.right; }
                    if (dSouth < best) { best = dSouth; pushOutDir = Vector3.back; }
                    if (dNorth < best) { best = dNorth; pushOutDir = Vector3.forward; }
                    pushMeters = best;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Projects a point inside any sports pitch/court cleanly outside its perimeter.</summary>
        public static Vector3 PushOutOfSportsCourt(Vector3 worldPos, float clearance = 1.15f)
        {
            if (!IsInsideSportsCourt(worldPos, out Vector3 outDir, out float dist, extraMargin: 0.1f))
                return worldPos;
            return worldPos + outDir * (dist + clearance);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SteerCache.Clear();
            IgnoredActorColliders.Clear(); People.Clear();
            IndexedRoads.Clear();
            RoadBuckets.Clear();
            _staticRoadsIndexed = false;
            _networkRoadsIndexed = false;
        }

        private static bool IsIgnoredActorCollider(Collider col)
        {
            int id = col.GetInstanceID();
            if (IgnoredActorColliders.TryGetValue(id, out bool ignored)) return ignored;
            ignored = col.GetComponentInParent<PlayerFootController>() != null ||
                      col.GetComponentInParent<TownPedestrian>() != null ||
                      col.GetComponentInParent<LivingNpcColliderBridge>() != null ||
                      col.GetComponentInParent<MallShopperColliderBridge>() != null ||
                      col.GetComponentInParent<CrosswalkCitizenActor>() != null;
            if (IgnoredActorColliders.Count > 4096) IgnoredActorColliders.Clear();
            IgnoredActorColliders[id] = ignored;
            return ignored;
        }

        // Authentic covered awnings, canopies, gazebos, porches & shelters across Hamidiye Mahallesi
        private static readonly Vector3[] RainShelterSpots =
        {
            // Selman Sokağı shop awnings & café porches
            new Vector3(-32.5f, 0.06f,   5.5f),
            new Vector3(-16.5f, 0.06f,   5.3f),
            new Vector3(  2.6f, 0.06f,   4.6f),
            new Vector3( 22.9f, 0.06f,   5.1f),
            new Vector3(-31.2f, 0.06f,  -5.5f),
            new Vector3( 44.0f, 0.06f,  -5.9f),
            // Town Square & Park tea garden umbrellas / pergola
            new Vector3( 14.5f, 0.06f,  15.2f),
            new Vector3( 18.6f, 0.06f,  15.5f),
            new Vector3(-18.0f, 0.06f,  69.0f),
            // Mosque courtyard portico
            new Vector3( 56.0f, 0.06f, -18.5f),
            // Sports Complex covered Halı Saha tribün & tea deck
            new Vector3( -2.5f, 0.06f, -23.5f),
            new Vector3(  2.2f, 0.06f, -23.5f),
            // Hamidiye Atlas AVM south entrance canopy
            new Vector3(-116.0f, 0.08f, -52.5f),
            // Hamidiye Oto Galeri covered showroom forecourt
            new Vector3(-115.0f, 0.14f,  68.5f),
            // Sultanbeyli Lake wooden gazebos
            new Vector3(-168.0f, 0.22f,  15.0f),
            new Vector3(-168.0f, 0.22f, -15.0f),
            // Havadis Sokağı stone bakery porch & Kadife Kıraathane porch
            new Vector3(-22.0f, 0.06f, 181.2f),
            new Vector3(-16.0f, 0.06f, -181.2f),
            // Aydos gazebo
            new Vector3(205.0f, 0.22f, -40.0f),
            // 6 Neighboring Sultanbeyli Districts (canopies, metro entrances, mosques, market awnings & pavilions)
            new Vector3(180.0f, 0.08f, 214.0f), // Abdurrahmangazi Belediye portico
            new Vector3(212.0f, 0.08f, 198.0f), // Abdurrahmangazi Merkez Camii courtyard portico
            new Vector3( -6.0f, 0.08f, 260.0f), // Mehmet Akif M5 Sultanbeyli Metro canopy
            new Vector3(-164.0f,0.08f, 174.0f), // Hasanpaşa M5 Metro canopy
            new Vector3(-185.0f,0.08f, 212.0f), // Hasanpaşa Millet Parkı pergola
            new Vector3(-186.0f,0.08f,-182.0f), // Battalgazi Semt Pazarı canopy
            new Vector3( -52.0f,0.08f,-298.0f), // Mimar Sinan Kültür Parkı pergola
            new Vector3( 218.0f,0.08f,-154.0f)  // Turgut Reis Akaryakıt canopy
        };

        // Window-shopping, bakery, fountain, coffee & stall interest points for realistic daily micro-stops
        private static readonly (Vector3 pos, Vector3 faceTarget, string trLine, string enLine)[] DailyInterestSpots =
        {
            (new Vector3(  6.8f, 0.06f,  11.8f), new Vector3(  6.8f, 0.8f,  13.8f), "Çıtır simit kokusu buradan geliyor!", "Fresh sesame simit smells amazing!"),
            (new Vector3( -9.5f, 0.06f,   6.2f), new Vector3( -9.5f, 0.8f,   8.2f), "Bir sıcak simit alayım bari.", "Let me grab a warm simit."),
            (new Vector3(  6.5f, 0.06f,   4.8f), new Vector3(  6.5f, 1.2f,   7.5f), "Selman Bakkal'da taze meyve gelmiş!", "Fresh fruit just arrived at Selman Market!"),
            (new Vector3( 47.5f, 0.06f, -17.2f), new Vector3( 47.5f, 1.2f, -15.0f), "Mahalle çeşmesinin suyu buz gibi.", "Water from the neighborhood fountain is ice cold."),
            (new Vector3( -8.5f, 0.06f, -20.3f), new Vector3( -8.5f, 1.2f, -22.5f), "Spordan sonra çeşmeden serinleyelim.", "Nothing beats cool fountain water after sports."),
            (new Vector3( -5.0f, 0.16f, 140.2f), new Vector3(  0.0f, 4.0f, 142.0f), "Saat Kulesi meydanı bugün pek canlı.", "Clock Tower Plaza is bustling today."),
            (new Vector3(-24.0f, 0.06f, 181.5f), new Vector3(-24.0f, 1.2f, 184.5f), "Taş fırından yeni börek çıkmış!", "Fresh pastry just came out of the stone oven!"),
            (new Vector3(-16.0f, 0.06f, -181.5f), new Vector3(-16.0f, 1.2f, -184.5f), "Kıraathanede çaylar taze demlenmiş.", "Fresh tea is brewing at the tea house."),
            (new Vector3(-116.0f, 0.08f, -54.0f), new Vector3(-116.0f, 2.5f, -45.0f), "Kuzey Plaza AVM'de bugün indirim varmış!", "Heard there's a big sale at Kuzey Plaza Mall today!"),
            (new Vector3(-164.0f, 0.06f,   0.0f), new Vector3(-188.0f, 0.4f,   0.0f), "Gölet manzarası insana huzur veriyor.", "The lake view is so peaceful.")
        };

        private static readonly Dictionary<int, bool> People = new Dictionary<int, bool>(1024);

        /// <summary>Somebody who walks about, the player included: they move on, so nobody plans a way round them.</summary>
        internal static bool IsPerson(Collider col)
        {
            if (col == null) return false;
            int id = col.GetInstanceID();
            if (People.TryGetValue(id, out bool person)) return person;
            person = IsIgnoredActorCollider(col) || col.GetComponentInParent<ProceduralHumanoid>() != null;
            if (People.Count > 4096) People.Clear();
            People[id] = person;
            return person;
        }

        /// <summary>
        /// A cast that starts inside a wall reports "blocked" for every direction, so somebody who touched a wall could never leave it.
        /// This tells whether walking along <paramref name="dir"/> really goes deeper into the thing being touched.
        /// </summary>
        internal static bool TouchBlocks(Collider col, Vector3 origin, Vector3 dir, float radius, out Vector3 normal)
        {
            normal = -dir;
            if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mesh && mesh.convex))
            {
                Vector3 away = origin - col.ClosestPoint(origin);
                away.y = 0f;
                if (away.sqrMagnitude < 1e-5f) return false;               // the middle of the body is inside: any way out is right
                normal = away.normalized;
                return Vector3.Dot(dir, normal) < -.05f;
            }
            if (!col.Raycast(new Ray(origin, dir), out RaycastHit hit, radius + .12f)) return false;
            normal = hit.normal;
            return true;
        }

        /// <summary>
        /// 5-whisker dual-height local obstacle avoidance + polite right-hand sidewalk passing.
        /// Curves NPCs proactively around parked cars, trees, benches, stalls, planters, walls,
        /// other NPCs, and the player before any physical collision occurs.
        /// </summary>
        public static Vector3 ComputeSmartSteering(
            Transform self,
            Vector3 desiredDir,
            float probeDistance = 2.15f,
            float bodyRadius = 0.30f,
            bool avoidPlayer = true,
            bool avoidNeighbors = true)
        {
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude < 0.0001f) return self != null ? self.forward : Vector3.forward;
            desiredDir.Normalize();
            if (self == null) return desiredDir;

            Vector3 pos = self.position;
            Vector3 bestDir = desiredDir;

            // 1. Time-sliced whisker clearance cache (0.14s per NPC, invalidates immediately on sharp direction change)
            int selfId = self.GetInstanceID();
            float now = Time.time;
            if (SteerCache.TryGetValue(selfId, out CachedWhiskerSteer cached) &&
                now < cached.ExpiresAt &&
                Vector3.Dot(cached.DesiredDir, desiredDir) >= 0.90f)
            {
                bestDir = cached.BestDir;
            }
            else
            {
                float centerClearance = EvaluateWhiskerClearance(self, pos, desiredDir, probeDistance, bodyRadius);
                if (centerClearance < 0.96f)
                {
                    float bestScore = centerClearance;
                    for (int w = 1; w < WhiskerAngles.Length; w++)
                    {
                        Vector3 candDir = Quaternion.Euler(0f, WhiskerAngles[w], 0f) * desiredDir;
                        float clear = EvaluateWhiskerClearance(self, pos, candDir, probeDistance, bodyRadius);
                        float anglePenalty = Mathf.Abs(WhiskerAngles[w]) * 0.0042f;
                        float rightBias = WhiskerAngles[w] > 0f ? 0.03f : 0f;
                        float score = clear - anglePenalty + rightBias;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestDir = candDir;
                        }
                    }
                }

                if (SteerCache.Count > 512) SteerCache.Clear();
                SteerCache[selfId] = new CachedWhiskerSteer
                {
                    DesiredDir = desiredDir,
                    BestDir = bestDir,
                    ExpiresAt = now + 0.14f + ((selfId & 7) * 0.01f)
                };
            }

            Vector3 steer = bestDir;

            Vector3 sep = Vector3.zero;
            Vector3 passRight = Vector3.Cross(Vector3.up, bestDir);

            // 2. Polite personal-space separation around the player (with right-hand pass bias!)
            if (avoidPlayer)
            {
                PlayerModeController mode = PlayerModeController.Instance;
                if (mode != null && !mode.IsDriving)
                {
                    Vector3 awayPlayer = pos - mode.ActiveWorldPosition;
                    awayPlayer.y = 0f;
                    float pDistSq = awayPlayer.sqrMagnitude;
                    if (pDistSq > 0.001f && pDistSq < 1.95f * 1.95f)
                    {
                        float pDist = Mathf.Sqrt(pDistSq);
                        float w = Mathf.InverseLerp(1.95f, 0.58f, pDist) * 1.25f;
                        Vector3 awayNorm = awayPlayer / pDist;
                        sep += (awayNorm + passRight * 0.45f) * w;
                    }
                }
            }

            // 3. Polite separation from nearby TownPedestrians (with right-hand pass bias to avoid head-on deadlock)
            if (avoidNeighbors)
            {
                List<TownPedestrian> citizens = TownPedestrian.ActiveCitizens;
                for (int i = 0; i < citizens.Count; i++)
                {
                    TownPedestrian other = citizens[i];
                    if (other == null || other.transform == self) continue;
                    Vector3 away = pos - other.transform.position;
                    if (Mathf.Abs(away.y) > 1.8f) continue;
                    away.y = 0f;
                    float dSq = away.sqrMagnitude;
                    if (dSq > 0.001f && dSq < 1.38f * 1.38f)
                    {
                        float d = Mathf.Sqrt(dSq);
                        float w = Mathf.InverseLerp(1.38f, 0.48f, d) * 0.95f;
                        sep += ((away / d) + passRight * 0.42f) * w;
                    }
                }

                TrafficSignalNetwork signalNet = TrafficSignalNetwork.Instance;
                if (signalNet != null)
                {
                    IReadOnlyList<CrosswalkCitizenActor> crosswalkCitizens = signalNet.CrosswalkCitizens;
                    for (int i = 0; i < crosswalkCitizens.Count; i++)
                    {
                        CrosswalkCitizenActor other = crosswalkCitizens[i];
                        if (other == null || !other.gameObject.activeInHierarchy || other.transform == self) continue;
                        Vector3 away = pos - other.transform.position;
                        if (Mathf.Abs(away.y) > 1.8f) continue;
                        away.y = 0f;
                        float dSq = away.sqrMagnitude;
                        if (dSq > 0.001f && dSq < 1.38f * 1.38f)
                        {
                            float d = Mathf.Sqrt(dSq);
                            float w = Mathf.InverseLerp(1.38f, 0.48f, d) * 0.95f;
                            sep += ((away / d) + passRight * 0.45f) * w;
                        }
                    }
                }
            }

            // Never let separation reverse an NPC backwards against bestDir: redirect head-on push laterally
            // so walkers curve cleanly around stationary neighbors instead of oscillating back and forth.
            if (sep.sqrMagnitude > 0.0001f)
            {
                float backDot = Vector3.Dot(sep, bestDir);
                if (backDot < -0.55f)
                {
                    float excess = -0.55f - backDot;
                    sep += bestDir * excess;
                    float sideSign = Vector3.Dot(sep, passRight) >= -0.05f ? 1f : -1f;
                    sep += passRight * (sideSign * excess * 0.85f);
                }
                steer += sep;
            }

            steer.y = 0f;
            return steer.sqrMagnitude > 0.001f ? steer.normalized : bestDir;
        }

        private static float EvaluateWhiskerClearance(
            Transform self,
            Vector3 basePos,
            Vector3 dir,
            float probeDistance,
            float bodyRadius)
        {
            float worst = 1f;
            float r = Mathf.Clamp(bodyRadius * 0.90f, 0.16f, 0.34f);

            // Mid-low body sphere (Y=0.56 +- 0.27m -> 0.29..0.83m) catches low planters/benches and walls while clearing curbs
            Vector3 origin = basePos + Vector3.up * 0.56f;
            int count = Physics.SphereCastNonAlloc(origin, r, dir, SweepHits, probeDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = SweepHits[i];
                if (hit.collider == null) continue;
                if (hit.normal.y > 0.62f) continue; // Ignore walkable ground, ramps & curbs
                if (hit.collider.transform == self || hit.collider.transform.IsChildOf(self)) continue;
                if (IsIgnoredActorCollider(hit.collider)) continue;
                if (hit.distance <= 0f && !TouchBlocks(hit.collider, origin, dir, r, out _)) continue;

                float frac = Mathf.Clamp01(hit.distance / Mathf.Max(0.1f, probeDistance));
                if (frac < worst) worst = frac;
            }
            return worst;
        }

        /// <summary>
        /// Dual-height collision-safe movement with wall sliding, corner escape, lightweight dynamic
        /// prop nudging, and kinematic Rigidbody synchronization so actors NEVER clip through walls or props.
        /// </summary>
        public static bool MoveActorSafely(
            Transform self,
            Rigidbody rb,
            Vector3 displacement,
            ref Vector3 persistentDir,
            bool steerPersistentDir,
            float bodyRadius = 0.30f,
            float lowHeight = 0.44f,
            float highHeight = 1.05f,
            bool clampWorldBounds = true,
            bool urgent = false)
        {
            displacement.y = 0f;
            float dist = displacement.magnitude;
            if (dist < 0.0001f || self == null) return false;

            Vector3 dir = displacement / dist;

            // Obey signalized pedestrian crosswalks: wait calmly at the curb on RED, cross cleanly on GREEN.
            // Whoever chases, flees or is thrown (urgent) does not stop for a light.
            if (!urgent && TrafficSignalNetwork.ShouldPedestrianWait(self.position, dir, out Vector3 faceAcross))
            {
                if (faceAcross.sqrMagnitude > 0.001f)
                {
                    self.rotation = Quaternion.Slerp(self.rotation, Quaternion.LookRotation(faceAcross, Vector3.up), 1f - Mathf.Exp(-9f * Time.deltaTime));
                }
                NpcPathPlanner.NotifyWaiting(self);
                return false;
            }

            // Never walk into a moving or maneuvering vehicle (including slow parking maneuvers):
            // yield outside its swept corridor, or sidestep laterally if caught inside it.
            if (TryAvoidManeuveringVehicle(self, dir, out Vector3 evadeDir))
            {
                if (evadeDir.sqrMagnitude < 0.001f)
                {
                    NpcPathPlanner.NotifyWaiting(self);
                    return false;
                }
                if (Vector3.Dot(dir, evadeDir) < 0.35f)
                {
                    dir = evadeDir;
                    displacement = evadeDir * dist;
                }
            }

            // SphereCast already reaches bodyRadius ahead of origin, so maxDistance only needs step + clearance skin.
            float checkDist = dist + 0.10f;

            bool blocked = FindClosestBlockingHit(self, dir, checkDist, bodyRadius, lowHeight, highHeight, out RaycastHit closest);

            Vector3 finalMove = displacement;
            bool slid = false;

            if (blocked)
            {
                // If the obstacle is a lightweight DynamicWorldProp, nudge it slightly and slide cleanly around
                DynamicWorldProp dynProp = closest.collider != null
                    ? closest.collider.GetComponentInParent<DynamicWorldProp>()
                    : null;
                if (dynProp != null && dynProp.MassKg <= 22f)
                {
                    dynProp.ApplyNudge(dir * 1.4f, closest.point);
                }

                Vector3 flatNormal = closest.normal;
                flatNormal.y = 0f;
                if (flatNormal.sqrMagnitude > 0.001f)
                {
                    flatNormal.Normalize();
                    Vector3 slideDir = Vector3.ProjectOnPlane(dir, flatNormal);
                    if (slideDir.sqrMagnitude < 0.04f)
                    {
                        Vector3 rightTangent = Vector3.Cross(Vector3.up, flatNormal).normalized;
                        slideDir = Vector3.Dot(rightTangent, self.right) >= 0f ? rightTangent : -rightTangent;
                    }
                    else
                    {
                        slideDir.Normalize();
                    }

                    bool slideBlocked = FindClosestBlockingHit(self, slideDir, dist + 0.08f, bodyRadius * 0.9f, lowHeight, highHeight, out _);
                    if (!slideBlocked)
                    {
                        finalMove = slideDir * (dist * 0.92f);
                        slid = true;
                        if (steerPersistentDir) persistentDir = slideDir;
                    }
                    else
                    {
                        // Try opposite tangent before backing out of a tight corner
                        Vector3 altSlide = -slideDir;
                        bool altBlocked = FindClosestBlockingHit(self, altSlide, dist + 0.08f, bodyRadius * 0.9f, lowHeight, highHeight, out _);
                        if (!altBlocked)
                        {
                            finalMove = altSlide * (dist * 0.85f);
                            slid = true;
                            if (steerPersistentDir) persistentDir = altSlide;
                        }
                        else
                        {
                            // Cornered: only nudge out if physically overlapping, and report blocked so the walker stops
                            // marching in place and lets the path planner reroute instead of oscillating against the corner.
                            finalMove = closest.distance <= 0.01f ? flatNormal * Mathf.Min(dist * 0.35f, 0.04f) : Vector3.zero;
                            slid = false;
                            if (steerPersistentDir) persistentDir = flatNormal;
                        }
                    }
                }
                else
                {
                    finalMove = Vector3.zero;
                }
            }

            Vector3 nextPos = self.position + finalMove;
            if (clampWorldBounds)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -1008f, 508f);
                nextPos.z = Mathf.Clamp(nextPos.z, -758f, 758f);
            }

            // Kinematic actors driven in Update() update transform.position immediately so multi-frame Update() never reads stale positions
            self.position = nextPos;
            return !blocked || slid;
        }

        private static bool FindClosestBlockingHit(
            Transform self,
            Vector3 dir,
            float checkDist,
            float radius,
            float lowY,
            float highY,
            out RaycastHit closest)
        {
            closest = default;
            float bestDist = float.MaxValue;
            bool blocked = false;

            int passes = highY > lowY + 0.45f ? 2 : 1;
            for (int p = 0; p < passes; p++)
            {
                float cy = passes == 1 ? (lowY + highY) * 0.5f : (p == 0 ? lowY : highY);
                Vector3 origin = self.position + Vector3.up * cy;
                int hitCount = Physics.SphereCastNonAlloc(origin, radius, dir, SweepHits, checkDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hitCount; i++)
                {
                    RaycastHit h = SweepHits[i];
                    if (h.collider == null) continue;
                    if (h.normal.y > 0.62f) continue; // Ignore walkable floor / curb ramps
                    if (h.collider.transform == self || h.collider.transform.IsChildOf(self)) continue;
                    if (IsIgnoredActorCollider(h.collider)) continue;
                    if (h.distance <= 0f)
                    {
                        if (!TouchBlocks(h.collider, origin, dir, radius, out Vector3 normal)) continue;
                        h.normal = normal;
                    }

                    if (h.distance < bestDist)
                    {
                        bestDist = h.distance;
                        closest = h;
                        blocked = true;
                    }
                }
            }
            return blocked;
        }

        /// <summary>
        /// Keeps pedestrians from walking into a moving or maneuvering vehicle (including slow parking maneuvers).
        /// Returns true when a nearby vehicle takes priority: a non-zero <paramref name="evadeDir"/> means step
        /// laterally out of its swept corridor; Vector3.zero means stop and wait outside the corridor.
        /// </summary>
        public static bool TryAvoidManeuveringVehicle(Transform self, Vector3 intendedDir, out Vector3 evadeDir)
        {
            evadeDir = Vector3.zero;
            if (self == null) return false;

            Vector3 pos = self.position;
            intendedDir.y = 0f;
            if (intendedDir.sqrMagnitude > 0.0001f) intendedDir.Normalize();

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.CurrentVehicle != null)
            {
                SedanVehicleController car = mode.CurrentVehicle;
                bool active = mode.IsDriving || car.ExternallyDriven || car.SpeedKmh > 0.45f || Mathf.Abs(car.ForwardSpeedMs) > 0.12f || car.IsReversing;
                if (active && EvaluateManeuveringEnvelope(pos, intendedDir, car.transform.position, car.transform.forward, car.ForwardSpeedMs, car.SpeedKmh, car.ExternallyDriven || car.IsReversing, out evadeDir))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool EvaluateManeuveringEnvelope(
            Vector3 pedPos,
            Vector3 intendedDir,
            Vector3 carPos,
            Vector3 carFwd,
            float signedSpeedMs,
            float speedKmh,
            bool forcedManeuver,
            out Vector3 evadeDir)
        {
            evadeDir = Vector3.zero;
            if (Mathf.Abs(pedPos.y - carPos.y) > 2.5f) return false;

            Vector3 rel = pedPos - carPos;
            rel.y = 0f;
            if (rel.sqrMagnitude > 11f * 11f) return false;

            // Parking speeds only: faster cars are DetectApproachingVehicle's business, and people can still be hit.
            if (speedKmh > 9f) return false;
            bool moving = forcedManeuver || speedKmh > 0.45f || Mathf.Abs(signedSpeedMs) > 0.12f;
            if (!moving) return false;

            carFwd.y = 0f;
            if (carFwd.sqrMagnitude < 0.0001f) carFwd = Vector3.forward;
            else carFwd.Normalize();
            Vector3 carRight = Vector3.Cross(Vector3.up, carFwd).normalized;

            float lx = Vector3.Dot(rel, carRight);
            float lz = Vector3.Dot(rel, carFwd);

            const float halfW = 1.05f;
            const float halfL = 2.45f;
            float moveSign = signedSpeedMs < -0.05f ? -1f : 1f;
            float lead = 2.4f + Mathf.Clamp(speedKmh * 0.16f, 0f, 5.5f);
            float tail = forcedManeuver ? 2.0f : 1.15f;
            float zMin = moveSign > 0f ? -(halfL + tail) : -(halfL + lead);
            float zMax = moveSign > 0f ? (halfL + lead) : (halfL + tail);

            // Inside the vehicle's swept corridor: actively step aside laterally to clear the lane.
            if (Mathf.Abs(lx) < halfW + 1.05f && lz >= zMin && lz <= zMax)
            {
                float sideSign = Mathf.Abs(lx) > 0.12f
                    ? Mathf.Sign(lx)
                    : (intendedDir.sqrMagnitude > 0.01f && Vector3.Dot(intendedDir, carRight) < 0f ? -1f : 1f);
                evadeDir = carRight * sideSign;
                return true;
            }

            // Outside the corridor, check if the intended walk direction enters the vehicle's safety envelope.
            if (intendedDir.sqrMagnitude > 0.01f)
            {
                Vector3 nextRel = rel + intendedDir * 1.15f;
                float nlx = Vector3.Dot(nextRel, carRight);
                float nlz = Vector3.Dot(nextRel, carFwd);
                bool entersBox = Mathf.Abs(nlx) < halfW + 1.15f && nlz >= zMin - 0.5f && nlz <= zMax + 0.5f;
                if (entersBox && nextRel.sqrMagnitude < rel.sqrMagnitude + 0.6f)
                {
                    evadeDir = Vector3.zero; // Stop and wait outside until the car passes
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Checks ALL approaching vehicles threatening an actor:
        /// 1. Player's driven SedanVehicleController
        /// 2. Player's ridden BicycleController / Motorcycle
        /// 3. Active AmbientTrafficManager vehicles on Hamidiye roads!
        /// </summary>
        public static ApproachingVehicleInfo DetectApproachingVehicle(Vector3 actorPos, Vector3 actorForward)
        {
            ApproachingVehicleInfo best = default;
            float bestThreatScore = 0f;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode != null && mode.IsDriving && mode.CurrentVehicle != null)
            {
                SedanVehicleController car = mode.CurrentVehicle;
                Vector3 moveDir = car.ForwardSpeedMs < -0.15f || car.IsReversing ? -car.transform.forward : car.transform.forward;
                float effectiveKmh = car.ExternallyDriven ? Mathf.Max(car.SpeedKmh, 2.5f) : car.SpeedKmh;
                EvaluateSingleVehicleThreat(actorPos, actorForward, car.transform.position, moveDir, effectiveKmh, 2.65f, ref best, ref bestThreatScore);
            }
            else if (mode != null && mode.CurrentMode == ControlMode.Cycling && mode.CurrentBicycle != null)
            {
                BicycleController bike = mode.CurrentBicycle;
                EvaluateSingleVehicleThreat(actorPos, actorForward, bike.transform.position, bike.transform.forward, bike.SpeedKmh, 1.85f, ref best, ref bestThreatScore);
            }

            // Also check nearby AI ambient traffic cars so pedestrians yield & step off roads cleanly!
            AmbientTrafficManager traffic = AmbientTrafficManager.Instance;
            if (traffic != null)
            {
                int count = traffic.ActiveVehicleCount;
                for (int i = 0; i < count; i++)
                {
                    if (!traffic.TryGetActiveVehicleState(i, out Vector3 vPos, out Vector3 vFwd, out float vSpeedMs)) continue;
                    EvaluateSingleVehicleThreat(actorPos, actorForward, vPos, vFwd, vSpeedMs * 3.6f, 2.45f, ref best, ref bestThreatScore);
                }
            }

            return best;
        }

        private static void EvaluateSingleVehicleThreat(
            Vector3 actorPos,
            Vector3 actorForward,
            Vector3 vehPos,
            Vector3 vehFwd,
            float speedKmh,
            float laneHalfWidth,
            ref ApproachingVehicleInfo best,
            ref float bestThreatScore)
        {
            Vector3 toPed = actorPos - vehPos;
            if (Mathf.Abs(toPed.y) > 2.6f) return;
            toPed.y = 0f;
            float dist = toPed.magnitude;
            if (dist > 14.5f || dist < 0.08f) return;

            vehFwd.y = 0f;
            if (vehFwd.sqrMagnitude < 0.001f) vehFwd = Vector3.forward;
            else vehFwd.Normalize();

            Vector3 vehRight = Vector3.Cross(Vector3.up, vehFwd).normalized;
            float fwdDist = Vector3.Dot(toPed, vehFwd);
            float lateral = Vector3.Dot(toPed, vehRight);
            float absLat = Mathf.Abs(lateral);

            float detectRange = Mathf.Clamp(6.2f + speedKmh * 0.22f, 6.2f, 18.5f);
            bool approaching = speedKmh > 1.8f && fwdDist > 0.25f && fwdDist <= detectRange && absLat <= laneHalfWidth + 0.45f;
            // a car that stands still is something to walk round, not to jump away from
            bool blockingClose = speedKmh > 1.8f && dist <= 4.2f && Vector3.Dot(actorForward, -toPed / dist) > 0.25f;
            if (!approaching && !blockingClose) return;

            bool urgent = approaching && speedKmh >= 14f && dist <= 10.5f && absLat <= laneHalfWidth;
            float score = (urgent ? 100f : 20f) + (15f - dist);
            if (score > bestThreatScore)
            {
                bestThreatScore = score;
                best = new ApproachingVehicleInfo
                {
                    Detected = true,
                    Urgent = urgent,
                    VehiclePos = vehPos,
                    VehicleForward = vehFwd,
                    VehicleRight = vehRight,
                    Distance = dist,
                    LateralOffset = lateral,
                    SpeedKmh = speedKmh
                };
            }
        }

        /// <summary>
        /// Finds the closest rain-sheltered awning, gazebo, or portico within maxRange so
        /// citizens intelligently hurry under cover when a summer shower begins.
        /// </summary>
        public static bool TryFindNearestRainShelter(Vector3 fromPos, float maxRange, out Vector3 shelterPos)
        {
            shelterPos = fromPos;
            float bestSq = maxRange * maxRange;
            bool found = false;
            for (int i = 0; i < RainShelterSpots.Length; i++)
            {
                Vector3 s = RainShelterSpots[i];
                if (Mathf.Abs(s.y - fromPos.y) > 2.2f) continue;
                Vector3 d = s - fromPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    shelterPos = new Vector3(s.x, fromPos.y, s.z);
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// Finds a nearby neighborhood point-of-interest (bakery, simit cart, fountain, café, plaza)
        /// for realistic daily micro-stops.
        /// </summary>
        public static bool TryFindNearbyInterestSpot(
            Vector3 fromPos,
            float maxRange,
            out Vector3 faceTarget,
            out string lineTr,
            out string lineEn)
        {
            faceTarget = fromPos;
            lineTr = string.Empty;
            lineEn = string.Empty;
            float bestSq = maxRange * maxRange;
            bool found = false;
            for (int i = 0; i < DailyInterestSpots.Length; i++)
            {
                var spot = DailyInterestSpots[i];
                if (Mathf.Abs(spot.pos.y - fromPos.y) > 2.2f) continue;
                Vector3 d = spot.pos - fromPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    faceTarget = spot.faceTarget;
                    lineTr = spot.trLine;
                    lineEn = spot.enLine;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>
        /// Produces a lively, localized contextual remark based on what Deniz is physically doing right now
        /// (carrying a heavy prop, soaked in rain, injured/low health, wearing accessories, driving a nice car, etc.).
        /// </summary>
        public static bool TryGetPlayerContextRemark(bool isEn, out string remark, out NpcBubbleMood mood)
        {
            remark = string.Empty;
            mood = NpcBubbleMood.Friendly;

            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) return false;

            // 1. Player injured / low health -> caring neighborhood concern!
            if (PlayerNeedsController.Instance != null && PlayerNeedsController.Instance.Health < 42f)
            {
                remark = isEn
                    ? "Whoa Deniz, you look hurt! Rest up or visit Çınarlı Clinic!"
                    : "İyi misin Deniz?! Yüzün solgun, hemen bir şeyler ye ya da kliniğe uğra!";
                mood = NpcBubbleMood.Alert;
                return true;
            }

            // 2. Player carrying a physical prop (Damacana / crate / traffic cone)
            if (CarryableProp.IsHoldingProp && CarryableProp.CurrentlyHeld != null)
            {
                string label = CarryableProp.CurrentlyHeld.PropLabel;
                remark = isEn
                    ? $"Carrying that {label} around? Easy on your back, neighbor!"
                    : $"Kolay gelsin komşu, o {label} bayağı ağır duruyor!";
                mood = NpcBubbleMood.Friendly;
                return true;
            }

            // 3. Player soaked in Istanbul summer shower
            if (mode.FootController != null && mode.FootController.IsRainSoaked)
            {
                remark = isEn
                    ? "You're drenched from the rain, Deniz! Step under an awning!"
                    : "Sırılsıklam olmuşsun Deniz! Çabuk bir saçağın altına geç, üşüteceksin!";
                mood = NpcBubbleMood.Weather;
                return true;
            }

            // 4. Player driving a dealership car or sleek ride nearby
            if (mode.IsDriving && mode.CurrentVehicle != null)
            {
                SaveData save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
                if (save != null && !string.IsNullOrEmpty(save.activeOwnedVehicleId) && save.activeOwnedVehicleId != "car_classic_sedan")
                {
                    remark = isEn
                        ? "Whoa, sweet new ride from the Auto Gallery! Drive safe!"
                        : "Vay vay, Oto Galeri'den yeni araba çekmişsin Deniz! Kazasız belasız!";
                    mood = NpcBubbleMood.Friendly;
                    return true;
                }
            }

            // 5. Player wearing stylish accessories (sunglasses / street cap)
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d != null && d.ownsSunglasses && d.equipSunglasses && UnityEngine.Random.value < 0.45f)
            {
                remark = isEn
                    ? "Looking sharp in those sunglasses, Deniz!"
                    : "Güneş gözlükleri pek yakışmış Deniz, tarz olmuşsun!";
                mood = NpcBubbleMood.Friendly;
                return true;
            }
            if (d != null && d.ownsStreetCap && d.equipStreetCap && UnityEngine.Random.value < 0.45f)
            {
                remark = isEn
                    ? "Cool cap! Fresh off Kuzey Plaza Mall?"
                    : "Şapka çok yakışmış komşu, Kuzey Plaza AVM'den mi aldın?";
                mood = NpcBubbleMood.Friendly;
                return true;
            }

            // 6. Player currently cycling / motorcycle
            if (mode.CurrentMode == ControlMode.Cycling && mode.CurrentBicycle != null)
            {
                remark = mode.CurrentBicycle.IsMotorcycle
                    ? (isEn ? "Nice motorcycle! Careful on the avenue corners!" : "Motorun sesi harika ama sokak aralarında dikkatli sür komşu!")
                    : (isEn ? "Pedaling around Çınarlı! Great exercise!" : "Bisikletle tur atmak gibisi yok, kolay gelsin Deniz!");
                mood = NpcBubbleMood.Friendly;
                return true;
            }

            // 7. High neighborhood security heat warning
            if (NeighborhoodConsequenceSystem.Instance != null && NeighborhoodConsequenceSystem.Instance.CurrentHeat >= 2.2f)
            {
                remark = isEn
                    ? "Careful Deniz, Municipal Security is keeping an eye on the street..."
                    : "Dikkat et Deniz, zabıta bugün mahallede tetikte bekliyor...";
                mood = NpcBubbleMood.Alert;
                return true;
            }

            return false;
        }

        // =====================================================================
        // FAST O(1) SPATIAL ROADWAY DETECTOR & SIDEWALK PROJECTION
        // Prevents NPCs from spawning, idling, chatting, or freezing on asphalt roads!
        // =====================================================================
        private static long BucketKey(int cx, int cz) => ((long)cx << 32) | (uint)cz;

        private static void AddRoadToIndex(float ax, float az, float bx, float bz, float width)
        {
            float hw = Mathf.Clamp(width * 0.5f, 2.5f, 9.0f);
            int idx = IndexedRoads.Count;
            IndexedRoads.Add(new IndexedRoadSeg { Ax = ax, Az = az, Bx = bx, Bz = bz, HalfWidth = hw });

            float pad = hw + 3.5f;
            int minCx = Mathf.FloorToInt((Mathf.Min(ax, bx) - pad) / RoadBucketSize);
            int maxCx = Mathf.FloorToInt((Mathf.Max(ax, bx) + pad) / RoadBucketSize);
            int minCz = Mathf.FloorToInt((Mathf.Min(az, bz) - pad) / RoadBucketSize);
            int maxCz = Mathf.FloorToInt((Mathf.Max(az, bz) + pad) / RoadBucketSize);

            for (int cx = minCx; cx <= maxCx; cx++)
            {
                for (int cz = minCz; cz <= maxCz; cz++)
                {
                    long key = BucketKey(cx, cz);
                    if (!RoadBuckets.TryGetValue(key, out List<int> list))
                    {
                        list = new List<int>(6);
                        RoadBuckets[key] = list;
                    }
                    list.Add(idx);
                }
            }
        }

        private static void EnsureRoadIndex()
        {
            if (!_staticRoadsIndexed)
            {
                _staticRoadsIndexed = true;
                foreach (IslandRoads.Road r in IslandRoads.Fixed) AddRoadToIndex(r.Ax, r.Az, r.Bx, r.Bz, r.Width);
                foreach (IslandRoads.Road r in IslandRoads.West) AddRoadToIndex(r.Ax, r.Az, r.Bx, r.Bz, r.Width);
            }

            if (!_networkRoadsIndexed && KuzeyyakaStreetNetworkBuilder.Instance != null && KuzeyyakaStreetNetworkBuilder.Instance.IsReady)
            {
                _networkRoadsIndexed = true;
                var segs = KuzeyyakaStreetNetworkBuilder.Instance.RoadSegments;
                if (segs != null)
                {
                    for (int i = 0; i < segs.Count; i++)
                    {
                        var s = segs[i];
                        AddRoadToIndex(s.x0, s.z0, s.x1, s.z1, Mathf.Clamp(s.width, 5.5f, 13f));
                    }
                }
            }
        }

        public static bool IsOnVehicleRoadway(Vector3 worldPos, out Vector3 toCurbDir, out float pushMeters, float extraMargin = 0.25f)
        {
            EnsureRoadIndex();
            toCurbDir = Vector3.right;
            pushMeters = 0f;

            // Keep pedestrians off the closed GT & MotoGP race circuits as well
            if (worldPos.z >= 364f && worldPos.z <= 474f &&
                ((worldPos.x >= -296f && worldPos.x <= -124f) || (worldPos.x >= -90f && worldPos.x <= 70f)))
            {
                toCurbDir = Vector3.back;
                pushMeters = 6f;
                return true;
            }

            int cx = Mathf.FloorToInt(worldPos.x / RoadBucketSize);
            int cz = Mathf.FloorToInt(worldPos.z / RoadBucketSize);
            if (!RoadBuckets.TryGetValue(BucketKey(cx, cz), out List<int> list)) return false;

            float bestPenetration = -1f;
            for (int i = 0; i < list.Count; i++)
            {
                IndexedRoadSeg seg = IndexedRoads[list[i]];
                float vx = seg.Bx - seg.Ax;
                float vz = seg.Bz - seg.Az;
                float lenSq = vx * vx + vz * vz;
                float t = lenSq > 0.001f
                    ? Mathf.Clamp01(((worldPos.x - seg.Ax) * vx + (worldPos.z - seg.Az) * vz) / lenSq)
                    : 0f;
                float projX = seg.Ax + t * vx;
                float projZ = seg.Az + t * vz;
                float dx = worldPos.x - projX;
                float dz = worldPos.z - projZ;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float threshold = seg.HalfWidth + extraMargin;
                if (dist < threshold)
                {
                    float pen = threshold - dist;
                    if (pen > bestPenetration)
                    {
                        bestPenetration = pen;
                        if (dist > 0.12f)
                        {
                            toCurbDir = new Vector3(dx / dist, 0f, dz / dist);
                        }
                        else if (lenSq > 0.001f)
                        {
                            float invL = 1f / Mathf.Sqrt(lenSq);
                            toCurbDir = new Vector3(-vz * invL, 0f, vx * invL);
                        }
                        pushMeters = (seg.HalfWidth + 1.55f) - dist;
                    }
                }
            }
            return bestPenetration > 0f;
        }

        public static Vector3 SnapPointOffRoadwayToSidewalk(Vector3 worldPos, float sidewalkExtra = 1.55f)
        {
            if (!IsOnVehicleRoadway(worldPos, out Vector3 toCurb, out float pushMeters, extraMargin: 0.45f))
            {
                return worldPos;
            }

            float step = Mathf.Max(1.4f, pushMeters + (sidewalkExtra - 1.55f));
            Vector3 candA = worldPos + toCurb * step;
            if (!IsSidewalkCandidateBlocked(candA) && !WallBetween(worldPos, candA) && !IsOnVehicleRoadway(candA, out _, out _, -0.15f) && !IsInsideSportsCourt(candA, 0.35f))
            {
                return candA;
            }

            // Try opposite sidewalk across the lane
            Vector3 candB = worldPos - toCurb * (step + 3.2f);
            if (!IsSidewalkCandidateBlocked(candB) && !IsOnVehicleRoadway(candB, out _, out _, -0.15f) && !IsInsideSportsCourt(candB, 0.35f))
            {
                return candB;
            }

            // A house stands right at the kerb: go as far as there is room, never into the wall.
            for (float part = 0.8f; part > 0.15f; part -= 0.2f)
            {
                Vector3 shorter = worldPos + toCurb * (step * part);
                if (!IsSidewalkCandidateBlocked(shorter) && !WallBetween(worldPos, shorter)) return shorter;
            }
            return worldPos;
        }

        private static bool WallBetween(Vector3 from, Vector3 to)
        {
            Vector3 up = Vector3.up * 1.2f;
            return Physics.Linecast(from + up, to + up, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                   !IsIgnoredActorCollider(hit.collider);
        }

        public static void SanitizePedestrianRouteToSidewalks(Vector3[] route)
        {
            if (route == null) return;
            for (int i = 0; i < route.Length; i++)
            {
                Vector3 snapped = SnapPointOffRoadwayToSidewalk(route[i], 1.65f);
                snapped.y = route[i].y;
                route[i] = snapped;
            }
        }

        private static bool IsSidewalkCandidateBlocked(Vector3 pt)
        {
            int hits = Physics.SphereCastNonAlloc(
                pt + Vector3.up * 2.2f, 0.28f, Vector3.down, SweepHits, 1.35f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider col = SweepHits[i].collider;
                if (col == null || col.isTrigger) continue;
                // A cast that starts inside a solid reports distance 0 and an upward normal: that is a wall, not a floor.
                if (SweepHits[i].distance > 0.001f && SweepHits[i].normal.y > 0.72f) continue;
                if (IsIgnoredActorCollider(col)) continue;
                return true;
            }
            return WaterZone.TrySampleWater(pt + Vector3.up * 0.2f, out _, out _);
        }
    }

    /// <summary>
    /// Lightweight physics bridge placed on every LivingNeighborhoodPopulator NPC's Collider root
    /// so vehicles, bicycles, sprinting player, footballs, and thrown props physically collide with
    /// and trigger realistic reactions on all 68 living neighbors.
    /// </summary>
    public sealed class LivingNpcColliderBridge : MonoBehaviour
    {
        public int NpcIndex { get; private set; } = -1;
        public bool IsDiverseCitizen { get; private set; }

        public void Configure(int npcIndex)
        {
            NpcIndex = npcIndex;
            IsDiverseCitizen = false;
        }

        public void ConfigureDiverse(int citizenIndex)
        {
            NpcIndex = citizenIndex;
            IsDiverseCitizen = true;
        }

        public void NotifyBumpedByPlayer(Vector3 playerPos, Vector3 playerVelocity)
        {
            if (IsDiverseCitizen)
            {
                IslandCitizensPopulator.Instance?.OnDiverseNpcBumpedByPlayer(NpcIndex, playerPos, playerVelocity);
            }
            else
            {
                LivingNeighborhoodPopulator.Instance?.OnLivingNpcBumpedByPlayer(NpcIndex, playerPos, playerVelocity);
            }
        }

        /// <summary>False when they are still down from the last hit, or jumped aside.</summary>
        public bool NotifyHitByVehicle(Vector3 carPos, Vector3 carVelocity, float speedKmh)
            => IsDiverseCitizen
                ? IslandCitizensPopulator.Instance != null && IslandCitizensPopulator.Instance.OnDiverseNpcHitByVehicle(NpcIndex, carPos, carVelocity, speedKmh)
                : LivingNeighborhoodPopulator.Instance != null && LivingNeighborhoodPopulator.Instance.OnLivingNpcHitByVehicle(NpcIndex, carPos, carVelocity, speedKmh);

        public void NotifyHitByThrownProp(Vector3 impactPos, Vector3 impactVelocity, string propLabel)
        {
            if (IsDiverseCitizen)
            {
                IslandCitizensPopulator.Instance?.OnDiverseNpcHitByProp(NpcIndex, impactPos, impactVelocity, propLabel);
            }
            else
            {
                LivingNeighborhoodPopulator.Instance?.OnLivingNpcHitByProp(NpcIndex, impactPos, impactVelocity, propLabel);
            }
        }
    }

    /// <summary>
    /// Lightweight physics bridge placed on every strolling Hamidiye Atlas AVM shopper's Collider root
    /// so players and thrown props cannot walk/pass through mall visitors and trigger realistic bumps.
    /// </summary>
    public sealed class MallShopperColliderBridge : MonoBehaviour
    {
        public int ShopperIndex { get; private set; } = -1;

        public void Configure(int shopperIndex)
        {
            ShopperIndex = shopperIndex;
        }

        public void NotifyBumpedByPlayer(Vector3 playerPos, Vector3 playerVelocity)
        {
            HamidiyeMallInteractionHandler.ActiveInstance?.OnShopperBumpedByPlayer(ShopperIndex, playerPos, playerVelocity);
        }
    }
}
