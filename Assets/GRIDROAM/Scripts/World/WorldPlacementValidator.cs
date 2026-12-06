using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>Result of checking one runtime-built structure's footprint against the world.</summary>
    public struct PlacementReport
    {
        public bool Clear;
        public bool CoversProtectedPoint;
        public int BlockerCount;
        public string FirstBlocker;
        /// <summary>Up to five blockers as "name@position" (diagnostics).</summary>
        public string BlockerList;
        public Vector3 Position;

        public override string ToString()
        {
            if (Clear) return $"clear at {Position}";
            string spawn = CoversProtectedPoint ? "covers player spawn; " : string.Empty;
            return $"{spawn}{BlockerCount} blocker(s), first '{FirstBlocker}' at {Position}" + (string.IsNullOrEmpty(BlockerList) ? string.Empty : $" [{BlockerList}]");
        }
    }

    /// <summary>
    /// Shared safety net for structures (stands, doors, arenas, dealerships...) that are built in code at runtime.
    /// A footprint box is tested against solid colliders that rise above the ground (floors/roads/terrain are ignored),
    /// and against the player's spawn. When the desired spot is invalid, a ring search looks for a nearby clear,
    /// level site; when none exists the desired spot is kept (no silent disappearance) and a warning is logged.
    /// </summary>
    public static class WorldPlacementValidator
    {
        /// <summary>Colliders whose top is within this height above the footprint base count as ground (kerbs, rugs, slabs).</summary>
        public const float GroundTolerance = 0.35f;

        /// <summary>Clear radius kept around the player's spawn for any runtime structure.</summary>
        public const float SpawnClearRadius = 2.5f;

        private static readonly Collider[] Buffer = new Collider[128];

        /// <summary>Every warning this validator raised since startup (tests and debug overlays read it).</summary>
        public static readonly List<string> Warnings = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Warnings.Clear();
            AuditedStructures.Clear();
        }

        /// <summary>Labels of every structure that went through <see cref="AuditBuilt"/> since startup.</summary>
        public static readonly List<string> AuditedStructures = new List<string>();

        /// <summary>Player's current world position when a player exists (the spawn, right after load).</summary>
        public static Vector3? CurrentPlayerPosition()
        {
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) mode = UnityEngine.Object.FindAnyObjectByType<PlayerModeController>();
            return mode != null ? mode.ActiveWorldPosition : (Vector3?)null;
        }

        /// <summary>Pure math: does a rotated XZ footprint (plus margin) contain the point? Height is ignored.</summary>
        public static bool FootprintContainsPoint(Vector3 baseCenter, Vector3 halfExtents, Quaternion rotation, Vector3 point, float margin)
        {
            Vector3 local = Quaternion.Inverse(rotation) * (point - baseCenter);
            return Mathf.Abs(local.x) <= halfExtents.x + margin && Mathf.Abs(local.z) <= halfExtents.z + margin;
        }

        /// <summary>
        /// Checks a footprint whose base sits at <paramref name="baseCenter"/> (ground level) and spans
        /// 2*halfExtents (y = half height). Colliders under <paramref name="ignoreRoot"/>, triggers, terrain,
        /// moving rigidbodies and the player are ignored.
        /// </summary>
        public static PlacementReport Evaluate(Vector3 baseCenter, Vector3 halfExtents, Quaternion rotation,
            Transform ignoreRoot = null, Vector3? protectedPoint = null, float protectedRadius = SpawnClearRadius)
        {
            Physics.SyncTransforms();

            PlacementReport report = new PlacementReport { Position = baseCenter, Clear = true };
            if (protectedPoint.HasValue && FootprintContainsPoint(baseCenter, halfExtents, rotation, protectedPoint.Value, protectedRadius))
            {
                report.CoversProtectedPoint = true;
                report.Clear = false;
            }

            float halfHeight = Mathf.Max(0.1f, halfExtents.y);
            Vector3 boxCenter = baseCenter + Vector3.up * (GroundTolerance + halfHeight);
            Vector3 boxHalf = new Vector3(Mathf.Max(0.05f, halfExtents.x), halfHeight, Mathf.Max(0.05f, halfExtents.z));
            int count = Physics.OverlapBoxNonAlloc(boxCenter, boxHalf, Buffer, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = Buffer[i];
                if (!IsBlocker(c, ignoreRoot, baseCenter.y)) continue;
                report.BlockerCount++;
                if (report.FirstBlocker == null) report.FirstBlocker = c.name;
                if (report.BlockerCount <= 5)
                    report.BlockerList += (report.BlockerCount > 1 ? ", " : string.Empty) + c.name + "@" + c.bounds.center.ToString("F1");
                report.Clear = false;
            }
            return report;
        }

        private static bool IsBlocker(Collider c, Transform ignoreRoot, float baseY)
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy || c.isTrigger) return false;
            if (c is TerrainCollider) return false;
            if (ignoreRoot != null && c.transform.IsChildOf(ignoreRoot)) return false;
            if (c.bounds.max.y <= baseY + GroundTolerance) return false;
            Rigidbody rb = c.attachedRigidbody;
            if (rb != null && !rb.isKinematic) return false;
            if (c is CharacterController) return false;
            if (c.GetComponentInParent<PlayerFootController>() != null) return false;
            return true;
        }

        /// <summary>
        /// Returns the desired spot when it is clear, otherwise the nearest clear level site found on rings
        /// (step..searchRadius). Falls back to the desired spot with a warning when nothing is clear.
        /// The returned point's y is the sampled ground height.
        /// </summary>
        public static Vector3 ResolveSite(string label, Vector3 desired, Vector3 halfExtents, Quaternion rotation,
            float searchRadius, float step, out PlacementReport report,
            Transform ignoreRoot = null, Vector3? protectedPoint = null, float maxGroundDelta = 1.2f,
            Func<Vector3, float> groundSampler = null)
        {
            // Default: ground near the expected height (casting from far above would treat the roof of the very
            // structure we are avoiding as "ground").
            float refY = desired.y;
            Func<Vector3, float> ground = groundSampler ?? (p => SampleGround(new Vector3(p.x, refY, p.z), out _, refY + maxGroundDelta));
            Vector3 start = new Vector3(desired.x, ground(desired), desired.z);
            report = Evaluate(start, halfExtents, rotation, ignoreRoot, protectedPoint);
            if (report.Clear) return start;

            PlacementReport firstReport = report;
            step = Mathf.Max(0.5f, step);
            for (float r = step; r <= searchRadius + 0.01f; r += step)
            {
                int samples = Mathf.Max(8, Mathf.CeilToInt(2f * Mathf.PI * r / step));
                for (int i = 0; i < samples; i++)
                {
                    float a = i / (float)samples * Mathf.PI * 2f;
                    Vector3 c = desired + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    c.y = ground(c);
                    if (Mathf.Abs(c.y - start.y) > maxGroundDelta) continue;
                    PlacementReport candidate = Evaluate(c, halfExtents, rotation, ignoreRoot, protectedPoint);
                    if (!candidate.Clear) continue;
                    report = candidate;
                    Warn($"[Placement] {label}: desired spot invalid ({firstReport}); moved {r:0.#} m to {c}.");
                    return c;
                }
            }

            report = firstReport;
            Warn($"[Placement] {label}: no clear site within {searchRadius:0.#} m ({firstReport}); keeping desired spot as fallback.");
            return start;
        }

        /// <summary>
        /// Report-only audit for a structure that was already built at a fixed spot (other code references that
        /// spot, so it cannot move): checks every own solid collider against foreign solid geometry, and the structure
        /// against a player standing at the spawn, and logs a warning when the placement is invalid.
        /// </summary>
        public static PlacementReport AuditBuilt(string label, Transform root)
        {
            PlacementReport report = new PlacementReport { Clear = true };
            if (root == null) return report;
            AuditedStructures.Add(label);
            // Colliders created this frame report stale (origin) bounds until transforms are pushed to physics.
            Physics.SyncTransforms();
            // Each own solid collider is checked on its own (an AABB of the whole structure would flag neighbours
            // that only sit in the empty corner of an L-shaped building).
            Collider[] cols = root.GetComponentsInChildren<Collider>(false);
            float baseY = root.position.y; // ground level; sunk foundations must not turn the bedrock into a "blocker"
            Vector3? spawn = CurrentPlayerPosition();
            HashSet<Collider> seen = new HashSet<Collider>();
            report.Position = root.position;
            if (spawn.HasValue)
            {
                // Does the structure itself intersect a standing player at the spawn?
                Vector3 feet = spawn.Value;
                int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (GroundTolerance + 0.35f), feet + Vector3.up * 1.45f, 0.35f, Buffer, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    if (Buffer[k] == null || Buffer[k].isTrigger || !Buffer[k].transform.IsChildOf(root)) continue;
                    report.CoversProtectedPoint = true;
                    report.Clear = false;
                    break;
                }
            }
            for (int i = 0; i < cols.Length; i++)
            {
                Collider own = cols[i];
                if (own == null || own.isTrigger) continue;
                Bounds ob = own.bounds;
                // Shrink so parts that merely touch a neighbour do not count; only the part above the ground band.
                float minY = Mathf.Max(ob.min.y, baseY + GroundTolerance);
                if (ob.max.y - minY < 0.05f) continue;
                Vector3 half = new Vector3(Mathf.Max(0.02f, ob.extents.x - 0.1f), (ob.max.y - minY) * 0.5f, Mathf.Max(0.02f, ob.extents.z - 0.1f));
                Vector3 center = new Vector3(ob.center.x, (ob.max.y + minY) * 0.5f, ob.center.z);
                int count = Physics.OverlapBoxNonAlloc(center, half, Buffer, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < count; k++)
                {
                    Collider c = Buffer[k];
                    if (!IsBlocker(c, root, baseY) || !seen.Add(c)) continue;
                    report.BlockerCount++;
                    if (report.FirstBlocker == null) report.FirstBlocker = c.name;
                    if (report.BlockerCount <= 5)
                        report.BlockerList += (report.BlockerCount > 1 ? ", " : string.Empty) + c.name + "@" + c.bounds.center.ToString("F1") + " vs " + own.name;
                    report.Clear = false;
                }
            }
            if (!report.Clear) Warn($"[Placement] {label}: built at an invalid spot ({report}).");
            return report;
        }

        /// <summary>First non-trigger surface below <paramref name="fromHeight"/> at the point's XZ, or the point's own y.</summary>
        public static float SampleGround(Vector3 p, out bool found, float fromHeight = 220f)
        {
            Physics.SyncTransforms();
            found = false;
            if (Physics.Raycast(new Vector3(p.x, fromHeight, p.z), Vector3.down, out RaycastHit hit, Mathf.Max(50f, fromHeight - p.y + 50f), ~0, QueryTriggerInteraction.Ignore))
            {
                found = true;
                return hit.point.y;
            }
            return p.y;
        }

        /// <summary>
        /// True when a standing player capsule at <paramref name="feet"/> would intersect solid world geometry
        /// (the ground under the feet is excluded).
        /// </summary>
        public static bool IsStandingSpotBlocked(Vector3 feet, out string blocker, float radius = 0.35f, float height = 1.8f)
        {
            Physics.SyncTransforms();
            blocker = null;
            Vector3 bottom = feet + Vector3.up * (GroundTolerance + radius);
            Vector3 top = feet + Vector3.up * Mathf.Max(GroundTolerance + radius, height - radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, Buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = Buffer[i];
                if (!IsBlocker(c, null, feet.y)) continue;
                blocker = c.name;
                return true;
            }
            return false;
        }

        /// <summary>Nearest standing spot (rings around <paramref name="feet"/>) that is not blocked, on level ground.</summary>
        public static bool TryFindFreeStandingSpot(Vector3 feet, float searchRadius, out Vector3 spot)
        {
            for (float r = 0.75f; r <= searchRadius + 0.01f; r += 0.75f)
            {
                int samples = Mathf.Max(8, Mathf.CeilToInt(2f * Mathf.PI * r / 0.75f));
                for (int i = 0; i < samples; i++)
                {
                    float a = i / (float)samples * Mathf.PI * 2f;
                    Vector3 c = feet + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    // Ground just under the candidate (not a roof far above): cast from chest height of the original spot.
                    if (!Physics.Raycast(new Vector3(c.x, feet.y + 1.6f, c.z), Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.normal.y < 0.8f) continue;
                    if (IsStandingSpotBlocked(hit.point, out _)) continue;
                    spot = hit.point;
                    return true;
                }
            }
            spot = feet;
            return false;
        }

        private static void Warn(string message)
        {
            Warnings.Add(message);
            Debug.LogWarning(message);
        }

        internal static void WarnForGuard(string message) => Warn(message);
    }

    /// <summary>
    /// Runs once a few seconds after the world finished building at runtime: if the player ended up inside a
    /// runtime-built structure (the "arena built over the spawn" class of bug), moves them to the nearest free
    /// standing spot and logs a warning instead of leaving the game unplayable.
    /// </summary>
    public sealed class PlayerSpawnGuard : MonoBehaviour
    {
        public const float CheckDelaySec = 3.5f;
        public const float SearchRadius = 12f;

        public static bool LastCheckBlocked { get; private set; }
        public static bool LastCheckRan { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LastCheckBlocked = false;
            LastCheckRan = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            if (FindAnyObjectByType<PlayerSpawnGuard>() != null) return;
            new GameObject("OurWorld_PlayerSpawnGuard").AddComponent<PlayerSpawnGuard>();
        }

        private IEnumerator Start()
        {
            // Runtime installers build over several frames (some wait 2-4 frames, some a second or two).
            yield return new WaitForSecondsRealtime(CheckDelaySec);
            CheckNow();
            Destroy(gameObject);
        }

        /// <summary>Checks (and fixes) the on-foot player's standing spot. Returns true when the player had to be moved.</summary>
        public static bool CheckNow()
        {
            LastCheckRan = true;
            LastCheckBlocked = false;
            PlayerModeController mode = PlayerModeController.Instance;
            if (mode == null) mode = FindAnyObjectByType<PlayerModeController>();
            PlayerFootController foot = mode != null ? mode.FootController : null;
            if (foot == null || !foot.gameObject.activeInHierarchy) return false;
            if (mode.CurrentMode != ControlMode.OnFoot) return false;

            Vector3 feet = foot.transform.position;
            if (!WorldPlacementValidator.IsStandingSpotBlocked(feet, out string blocker)) return false;
            LastCheckBlocked = true;

            if (WorldPlacementValidator.TryFindFreeStandingSpot(feet, SearchRadius, out Vector3 spot))
            {
                WorldPlacementValidator.WarnForGuard($"[Placement] Player spawn {feet} was blocked by '{blocker}'; moved player to {spot}.");
                foot.TeleportTo(spot + Vector3.up * 0.05f, foot.transform.rotation);
                return true;
            }
            WorldPlacementValidator.WarnForGuard($"[Placement] Player spawn {feet} is blocked by '{blocker}' and no free spot within {SearchRadius} m.");
            return false;
        }
    }
}
