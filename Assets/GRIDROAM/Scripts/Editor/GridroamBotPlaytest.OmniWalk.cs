#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private const float OmniFloodStep = 1.0f;
        private const float OmniFloodMargin = 4.0f;
        private const float OmniFloodLayerHeight = 2.2f;
        private const int OmniMaxFloodNodes = 26000;
        private const float OmniCellTimeoutSeconds = 6.0f;
        private const float OmniPedScanRadius = 25.0f;

        private static readonly Collider[] _omniOverlapBuf = new Collider[24];
        private static readonly RaycastHit[] _omniRayBuf = new RaycastHit[24];
        private static readonly (int dx, int dz)[] _omniDirs4 = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        private sealed class OmniFloodNode
        {
            public int Fx, Fz, Ly;
            public float Y;
            public long Key;
            public readonly List<long> Neighbors = new List<long>(4);
        }

        private sealed class OmniTileFlood
        {
            public float OriginX, OriginZ;
            public int GridN;
            public readonly Dictionary<long, OmniFloodNode> Nodes = new Dictionary<long, OmniFloodNode>(2048);

            public Vector3 ToWorld(int fx, int fz, float y) =>
                new Vector3(OriginX + (fx + 0.5f) * OmniFloodStep, y, OriginZ + (fz + 0.5f) * OmniFloodStep);

            public static long NodeKey(int fx, int fz, int ly) =>
                ((long)(ly + 256) << 40) | ((long)(fx + 4096) << 20) | (uint)(fz + 4096);

            public OmniFloodNode FindNearest(Vector3 worldPos, float maxDist = 4.5f)
            {
                int cx = Mathf.FloorToInt((worldPos.x - OriginX) / OmniFloodStep);
                int cz = Mathf.FloorToInt((worldPos.z - OriginZ) / OmniFloodStep);
                int rMax = Mathf.CeilToInt(maxDist / OmniFloodStep);
                OmniFloodNode best = null;
                float bestScore = float.MaxValue;

                for (int r = 0; r <= rMax; r++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        for (int dz = -r; dz <= r; dz++)
                        {
                            if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                            int fx = cx + dx, fz = cz + dz;
                            if (fx < 0 || fz < 0 || fx >= GridN || fz >= GridN) continue;
                            int baseLy = Mathf.RoundToInt(worldPos.y / OmniFloodLayerHeight);
                            for (int dly = -1; dly <= 1; dly++)
                            {
                                if (!Nodes.TryGetValue(NodeKey(fx, fz, baseLy + dly), out OmniFloodNode node)) continue;
                                Vector3 np = ToWorld(node.Fx, node.Fz, node.Y);
                                float dy = Mathf.Abs(np.y - worldPos.y);
                                if (dy > 2.2f) continue;
                                float dSq = (np.x - worldPos.x) * (np.x - worldPos.x)
                                          + (np.z - worldPos.z) * (np.z - worldPos.z)
                                          + dy * dy * 4f;
                                if (dSq < bestScore)
                                {
                                    bestScore = dSq;
                                    best = node;
                                }
                            }
                        }
                    }
                    if (best != null && bestScore <= (r + 0.5f) * (r + 0.5f)) break;
                }
                return best;
            }
        }

        private sealed class OmniAnimTrack
        {
            public int Id;
            public bool IsPlayer;
            public string Name;
            public Transform Root;
            public Animator Anim;
            public ProceduralHumanoid Hum;

            public Transform LUpperLeg, RUpperLeg, LLowerLeg, RLowerLeg;
            public Transform LFoot, RFoot;
            public bool FootIsToes;
            public Transform LUpperArm, RUpperArm, LLowerArm, RLowerArm;

            public bool HasPrev;
            public Vector3 PrevPos;
            public Quaternion PrevLU, PrevRU, PrevLL, PrevRL;
            public Quaternion PrevLArm, PrevRArm;

            public float MovingTime, MovingLegDegSum, MovingDistSum;
            public float StillTime, StillLegDegSum;
            public Vector3 StillOrigin;
            public float FootOffsetTime;
            public float TPoseTime;
        }

        private static readonly Dictionary<int, OmniAnimTrack> _omniAnimTracks = new Dictionary<int, OmniAnimTrack>();
        private static float _omniNextPedScanTime;
        private static float _omniNextAnimTickTime;
        private static float _omniLastAnimTickTime;
        private static float _omniNextCamCheckTime;

        private static float _omniFloatTimer;
        private static float _omniSinkTimer;
        private static float _omniCamInsideTimer;
        private static Vector3 _omniLastSafePos;
        private static bool _omniHasSafePos;

        private static Vector3 _omniStuckOrigin;
        private static float _omniStuckTimer;

        // ------------------------------------------------------------------ main walk runner
        private static IEnumerator OmniRunWalk()
        {
            _context = "omni_walk_init";
            _omniAnimTracks.Clear();
            _omniNextPedScanTime = 0f;
            _omniNextAnimTickTime = 0f;
            _omniLastAnimTickTime = 0f;
            _omniNextCamCheckTime = 0f;
            _omniFloatTimer = 0f;
            _omniSinkTimer = 0f;
            _omniCamInsideTimer = 0f;
            _omniHasSafePos = false;

            yield return EnsureOnFoot();
            yield return CloseEverything();
            OmniSafeCloseExternalPanels();

            DayNightCycle.Instance?.SetTimeOfDay(11.5f);
            PoliceWantedSystem.Instance?.ClearWantedQuietly();

            // Resolve -botOnly for walk (either a finding ID or "cx,cz")
            OmniBoundsBox effectiveBox = _omniBox;
            bool singleTargetMode = false;
            if (!string.IsNullOrEmpty(_omniOnlyRaw))
            {
                if (_omniOnlyTarget != null)
                {
                    effectiveBox = new OmniBoundsBox
                    {
                        Active = true,
                        MinX = _omniOnlyTarget.x - 16f,
                        MaxX = _omniOnlyTarget.x + 16f,
                        MinZ = _omniOnlyTarget.z - 16f,
                        MaxZ = _omniOnlyTarget.z + 16f
                    };
                    singleTargetMode = true;
                }
                else
                {
                    string[] parts = _omniOnlyRaw.Split(',');
                    if (parts.Length == 2 &&
                        int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ocx) &&
                        int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ocz))
                    {
                        float wx = OurWorldCartographicMap.WorldMinX + (ocx + 0.5f) * OmniCellSize;
                        float wz = OurWorldCartographicMap.WorldMinZ + (ocz + 0.5f) * OmniCellSize;
                        effectiveBox = new OmniBoundsBox
                        {
                            Active = true,
                            MinX = wx - 12f,
                            MaxX = wx + 12f,
                            MinZ = wz - 12f,
                            MaxZ = wz + 12f
                        };
                        singleTargetMode = true;
                    }
                }
            }

            float minX = OurWorldCartographicMap.WorldMinX;
            float maxX = OurWorldCartographicMap.WorldMaxX;
            float minZ = OurWorldCartographicMap.WorldMinZ;
            float maxZ = OurWorldCartographicMap.WorldMaxZ;

            int tilesX = Mathf.CeilToInt((maxX - minX) / OmniTileSize);
            int tilesZ = Mathf.CeilToInt((maxZ - minZ) / OmniTileSize);

            // Build checkerboard-filtered 100 m tiles in snake order for locality.
            var tiles = new List<(int tx, int tz)>();
            for (int tz = 0; tz < tilesZ; tz++)
            {
                for (int i = 0; i < tilesX; i++)
                {
                    int tx = (tz % 2 == 0) ? i : (tilesX - 1 - i);
                    if (!singleTargetMode && !OmniInSelectedHalf(tx, tz)) continue;

                    float tx0 = minX + tx * OmniTileSize;
                    float tz0 = minZ + tz * OmniTileSize;
                    float tx1 = Mathf.Min(maxX, tx0 + OmniTileSize);
                    float tz1 = Mathf.Min(maxZ, tz0 + OmniTileSize);
                    if (!effectiveBox.IntersectsTile(tx0, tz0, tx1, tz1)) continue;

                    string tileKey = $"{tx},{tz}";
                    if (_omniResume && !singleTargetMode && _omniDoneTiles.Contains(tileKey)) continue;
                    tiles.Add((tx, tz));
                }
            }

            Note($"omni walk starting: tiles={tiles.Count} half={OmniHalfTag()} box='{_omniBoxRaw}' resume={_omniResume} only='{_omniOnlyRaw}'");

            for (int ti = 0; ti < tiles.Count; ti++)
            {
                if (OmniTimeUp())
                {
                    Note($"omni walk stopping cleanly for deadline at tile {ti}/{tiles.Count}");
                    yield break;
                }

                var (tx, tz) = tiles[ti];
                string tileKey = $"{tx},{tz}";
                float tx0 = minX + tx * OmniTileSize;
                float tz0 = minZ + tz * OmniTileSize;
                float tx1 = Mathf.Min(maxX, tx0 + OmniTileSize);
                float tz1 = Mathf.Min(maxZ, tz0 + OmniTileSize);

                _context = $"walk tile ({tx},{tz}) [{tx0:F0}..{tx1:F0},{tz0:F0}..{tz1:F0}]";

                // 1. Teleport ONCE per tile, wake up culled districts, SweepNow + SyncTransforms.
                yield return EnsureOnFoot();
                OmniSafeCloseExternalPanels();
                if (Mode.IsModalLocked) yield return CloseEverything();

                Vector3 landing = OmniFindTileLandingSpot(tx0, tz0, tx1, tz1, effectiveBox);
                Mode.FootController.TeleportTo(landing, Quaternion.identity);
                OmniRecordTeleport("tile_start");
                _omniAnimTracks.Clear();
                _omniFloatTimer = 0f;
                _omniSinkTimer = 0f;
                _omniCamInsideTimer = 0f;
                _omniHasSafePos = false;

                yield return 1.0f; // wait for distant districts to wake up
                if (UniversalColliderCoverage.Instance != null)
                {
                    UniversalColliderCoverage.Instance.SweepNow();
                    yield return 0.05f;
                }
                Physics.SyncTransforms();

                // Re-ground player gently on freshly woken geometry if landing shifted.
                Vector3 groundedLand = OmniFindTileLandingSpot(tx0, tz0, tx1, tz1, effectiveBox);
                if (Vector3.Distance(groundedLand, Mode.ActiveWorldPosition) > 0.6f &&
                    (Mathf.Abs(groundedLand.y - Mode.ActiveWorldPosition.y) > 0.5f || !OmniIsPointGrounded(Mode.ActiveWorldPosition)))
                {
                    Mode.FootController.TeleportTo(groundedLand, Quaternion.identity);
                    Physics.SyncTransforms();
                    yield return 0.25f;
                }

                // Scan tile renderers ONCE per tile for null / InternalErrorShader materials & missing scripts.
                OmniScanTileMaterials(tx0, tz0, tx1, tz1);

                // 2. Capsule 1 m flood-fill using the player's actual CharacterController stepOffset/radius/height.
                OmniTileFlood flood = OmniBuildTileFlood(tx0, tz0, tx1, tz1, Mode.ActiveWorldPosition);

                // 3. Classify all 8 m cells overlapping this tile.
                var cellTargets = new Dictionary<long, OmniFloodNode>();
                var unstepped = new List<long>();
                OmniClassifyTileCells(tx0, tz0, tx1, tz1, effectiveBox, flood, cellTargets, unstepped);

                if (unstepped.Count == 0)
                {
                    _omniDoneTiles.Add(tileKey);
                    OmniMaybeFlushProgress();
                    continue;
                }

                // Record current position as safe and mark the starting cell only if feet are really on ground there.
                _omniLastSafePos = Mode.ActiveWorldPosition;
                _omniHasSafePos = true;
                OmniMarkCurrentFootCell(unstepped);

                // 4. Traverse reachable 8 m cells in nearest-neighbor order with A* on the 1 m flood grid.
                int consecutiveFails = 0;
                while (unstepped.Count > 0 && !OmniTimeUp())
                {
                    Vector3 curPos = Mode.ActiveWorldPosition;
                    long nextCellKey = OmniPickNearestCell(curPos, unstepped);
                    if (!_omniWalkCells.TryGetValue(nextCellKey, out OmniWalkCellRecord rec))
                    {
                        unstepped.Remove(nextCellKey);
                        continue;
                    }
                    if (rec.status == "stepped")
                    {
                        unstepped.Remove(nextCellKey);
                        continue;
                    }

                    _context = $"walk tile({tx},{tz}) cell({rec.cx},{rec.cz}) @ {rec.wx:F0},{rec.wz:F0}";

                    // Ensure we have a flood node near the player and near the goal cell.
                    OmniFloodNode startNode = flood.FindNearest(curPos, 4.5f);
                    cellTargets.TryGetValue(nextCellKey, out OmniFloodNode goalNode);

                    if (startNode == null || goalNode == null)
                    {
                        rec.status = "failed";
                        rec.reason = startNode == null ? "player_off_flood_grid" : "no_goal_flood_node";
                        unstepped.Remove(nextCellKey);
                        consecutiveFails++;
                    }
                    else
                    {
                        List<Vector3> path = OmniFindFloodPath(flood, startNode, goalNode);
                        if (path == null || path.Count == 0)
                        {
                            rec.status = "failed";
                            rec.reason = "no_flood_path";
                            unstepped.Remove(nextCellKey);
                            consecutiveFails++;
                        }
                        else
                        {
                            string failReason = null;
                            bool reached = false;
                            yield return OmniWalkAlongPath(path, rec, unstepped, r => { reached = r.reached; failReason = r.reason; });

                            if (reached || rec.status == "stepped")
                            {
                                unstepped.Remove(nextCellKey);
                                consecutiveFails = 0;
                            }
                            else
                            {
                                rec.status = "failed";
                                rec.reason = string.IsNullOrEmpty(failReason) ? "timeout_6s" : failReason;
                                unstepped.Remove(nextCellKey);
                                consecutiveFails++;
                            }
                        }
                    }

                    // 3 consecutive failures -> refresh 1 m flood from player's current position.
                    if (consecutiveFails >= 3 && unstepped.Count > 0 && !OmniTimeUp())
                    {
                        Note($"omni walk: 3 consecutive cell failures in tile ({tx},{tz}) — refreshing flood from {Mode.ActiveWorldPosition:F1}");
                        Hub.SetTouchMove(Vector2.zero);
                        Hub.SetTouchSprint(false);
                        OmniSafeCloseExternalPanels();
                        if (Mode.CurrentMode != ControlMode.OnFoot || Mode.IsModalLocked)
                            yield return CloseEverything();
                        if (UniversalColliderCoverage.Instance != null)
                        {
                            UniversalColliderCoverage.Instance.SweepNow();
                            yield return 0.05f;
                        }
                        Physics.SyncTransforms();

                        flood = OmniBuildTileFlood(tx0, tz0, tx1, tz1, Mode.ActiveWorldPosition);
                        OmniRebindCellTargets(flood, cellTargets, unstepped);
                        consecutiveFails = 0;
                    }

                    OmniMaybeFlushProgress();
                }

                Hub.SetTouchMove(Vector2.zero);
                Hub.SetTouchSprint(false);

                if (!OmniTimeUp())
                {
                    _omniDoneTiles.Add(tileKey);
                }
                OmniMaybeFlushProgress();
            }

            Note($"omni walk finished: cells={_omniWalkCells.Count}, stepped={_omniWalkCells.Values.Count(c => c.status == "stepped")}, failed={_omniWalkCells.Values.Count(c => c.status == "failed")}");
        }

        // ------------------------------------------------------------------ tile landing & flood
        private static bool OmniIsDynamicOrIgnoredCollider(Collider c)
        {
            if (c == null || c.isTrigger) return true;
            if (Mode != null && Mode.FootController != null && c.transform.IsChildOf(Mode.FootController.transform)) return true;
            if (c is CharacterController) return true;
            if (PlayerModeController.IsPerson(c)) return true;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return true;
            if (c.GetComponentInParent<OurWorld.Vehicle.SedanVehicleController>() != null) return true;
            return false;
        }

        private static bool OmniRaycastStaticGround(Vector3 origin, float maxDist, out RaycastHit bestHit)
        {
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, _omniRayBuf, maxDist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float bestDist = float.MaxValue;
            bestHit = default;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = _omniRayBuf[i];
                if (OmniIsDynamicOrIgnoredCollider(h.collider)) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    bestHit = h;
                    found = true;
                }
            }
            return found;
        }

        private static bool OmniIsCapsuleFreeStatic(Vector3 feetPos, float radius, float height, float stepOffset)
        {
            float r = Mathf.Max(0.20f, radius - 0.03f);
            float lowY = Mathf.Max(r + 0.10f, stepOffset + r * 0.4f);
            float highY = Mathf.Max(lowY + 0.25f, height - r - 0.05f);
            Vector3 p1 = feetPos + Vector3.up * lowY;
            Vector3 p2 = feetPos + Vector3.up * highY;
            int n = Physics.OverlapCapsuleNonAlloc(p1, p2, r, _omniOverlapBuf, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!OmniIsDynamicOrIgnoredCollider(_omniOverlapBuf[i])) return false;
            }
            return true;
        }

        private static bool OmniIsPointGrounded(Vector3 pos)
        {
            return OmniRaycastStaticGround(pos + Vector3.up * 1.2f, 2.6f, out _);
        }

        private static Vector3 OmniFindTileLandingSpot(float tx0, float tz0, float tx1, float tz1, OmniBoundsBox box)
        {
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            float radius = cc != null ? Mathf.Max(0.24f, cc.radius) : 0.30f;
            float height = cc != null ? Mathf.Max(1.4f, cc.height) : 1.80f;
            float step = cc != null ? Mathf.Max(0.25f, cc.stepOffset) : 0.40f;

            float bx0 = box.Active ? Mathf.Max(tx0, box.MinX) : tx0;
            float bx1 = box.Active ? Mathf.Min(tx1, box.MaxX) : tx1;
            float bz0 = box.Active ? Mathf.Max(tz0, box.MinZ) : tz0;
            float bz1 = box.Active ? Mathf.Min(tz1, box.MaxZ) : tz1;
            float cx = (bx0 + bx1) * 0.5f;
            float cz = (bz0 + bz1) * 0.5f;

            Vector3 best = new Vector3(cx, 1.5f, cz);
            float bestScore = float.MaxValue;
            int samples = 7;

            for (int ix = 0; ix < samples; ix++)
            {
                for (int iz = 0; iz < samples; iz++)
                {
                    float u = (ix + 0.5f) / samples;
                    float v = (iz + 0.5f) / samples;
                    float x = Mathf.Lerp(bx0, bx1, u);
                    float z = Mathf.Lerp(bz0, bz1, v);
                    if (!OmniRaycastStaticGround(new Vector3(x, 65f, z), 72f, out RaycastHit hit)) continue;
                    if (hit.point.y < -3f || hit.point.y > 40f || hit.normal.y < 0.7f) continue;
                    bool inWater = WaterZone.TrySampleWater(hit.point, out float wy, out _) && hit.point.y < wy - 0.15f;
                    if (inWater) continue;
                    if (!OmniIsCapsuleFreeStatic(hit.point, radius, height, step)) continue;

                    // Prefer low-elevation open ground near tile center (streets/plazas over narrow rooftops).
                    float distCenter = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
                    float score = distCenter + Mathf.Max(0f, hit.point.y - 2.5f) * 8f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = hit.point + Vector3.up * 0.12f;
                    }
                }
            }
            return best;
        }

        private static OmniTileFlood OmniBuildTileFlood(float tx0, float tz0, float tx1, float tz1, Vector3 seedPos)
        {
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            float radius = cc != null ? Mathf.Max(0.24f, cc.radius) : 0.30f;
            float height = cc != null ? Mathf.Max(1.4f, cc.height) : 1.80f;
            float stepOffset = cc != null ? Mathf.Clamp(cc.stepOffset, 0.20f, 0.85f) : 0.40f;
            float minNormalY = Mathf.Cos((cc != null ? cc.slopeLimit : 45f) * Mathf.Deg2Rad) - 0.08f;

            float ox = tx0 - OmniFloodMargin;
            float oz = tz0 - OmniFloodMargin;
            int gn = Mathf.CeilToInt((Mathf.Max(tx1 - tx0, tz1 - tz0) + OmniFloodMargin * 2f) / OmniFloodStep);

            var flood = new OmniTileFlood { OriginX = ox, OriginZ = oz, GridN = gn };
            var queue = new Queue<OmniFloodNode>(1024);

            bool TrySeedAt(Vector3 p)
            {
                int fx = Mathf.FloorToInt((p.x - ox) / OmniFloodStep);
                int fz = Mathf.FloorToInt((p.z - oz) / OmniFloodStep);
                if (fx < 0 || fz < 0 || fx >= gn || fz >= gn) return false;
                Vector3 colTop = flood.ToWorld(fx, fz, p.y + 1.5f);
                if (!OmniRaycastStaticGround(colTop, 4.5f, out RaycastHit g)) return false;
                if (g.normal.y < minNormalY) return false;
                if (WaterZone.TrySampleWater(g.point, out float wy, out _) && g.point.y < wy - 0.2f) return false;
                if (!OmniIsCapsuleFreeStatic(g.point, radius, height, stepOffset)) return false;
                int ly = Mathf.RoundToInt(g.point.y / OmniFloodLayerHeight);
                long key = OmniTileFlood.NodeKey(fx, fz, ly);
                if (flood.Nodes.ContainsKey(key)) return true;
                var node = new OmniFloodNode { Fx = fx, Fz = fz, Ly = ly, Y = g.point.y, Key = key };
                flood.Nodes[key] = node;
                queue.Enqueue(node);
                return true;
            }

            // Primary seed: player's current position (or immediate neighborhood if standing tightly against a prop).
            if (!TrySeedAt(seedPos))
            {
                for (int r = 1; r <= 4 && queue.Count == 0; r++)
                {
                    for (int dx = -r; dx <= r && queue.Count == 0; dx++)
                    {
                        for (int dz = -r; dz <= r && queue.Count == 0; dz++)
                        {
                            TrySeedAt(seedPos + new Vector3(dx * OmniFloodStep, 0f, dz * OmniFloodStep));
                        }
                    }
                }
            }

            float skin = cc != null ? Mathf.Clamp(cc.skinWidth, 0.04f, 0.12f) : 0.08f;
            float capR = radius + skin;
            float capLow = stepOffset + capR * 0.5f;
            float capHigh = Mathf.Max(capLow + 0.25f, height - capR - 0.05f);

            while (queue.Count > 0 && flood.Nodes.Count < OmniMaxFloodNodes)
            {
                OmniFloodNode cur = queue.Dequeue();
                Vector3 curW = flood.ToWorld(cur.Fx, cur.Fz, cur.Y);

                for (int di = 0; di < 4; di++)
                {
                    int nx = cur.Fx + _omniDirs4[di].dx;
                    int nz = cur.Fz + _omniDirs4[di].dz;
                    if (nx < 0 || nz < 0 || nx >= gn || nz >= gn) continue;

                    // Ground probe at neighbor using player's real stepOffset upward allowance.
                    Vector3 probeTop = flood.ToWorld(nx, nz, cur.Y + stepOffset + 0.35f);
                    if (!OmniRaycastStaticGround(probeTop, stepOffset + 2.15f, out RaycastHit ng)) continue;
                    float dy = ng.point.y - cur.Y;
                    if (dy > stepOffset - 0.02f || dy < -1.8f) continue;
                    if (ng.normal.y < minNormalY && Mathf.Abs(dy) > stepOffset * 0.8f) continue;
                    if (WaterZone.TrySampleWater(ng.point, out float wy, out _) && ng.point.y < wy - 0.25f) continue;

                    // Capsule sweep horizontally at step clearance to verify unobstructed passage.
                    float sweepBaseY = Mathf.Max(cur.Y, ng.point.y);
                    Vector3 p1 = new Vector3(curW.x, sweepBaseY + capLow, curW.z);
                    Vector3 p2 = new Vector3(curW.x, sweepBaseY + capHigh, curW.z);
                    Vector3 dir = new Vector3(_omniDirs4[di].dx, 0f, _omniDirs4[di].dz);
                    int hn = Physics.CapsuleCastNonAlloc(p1, p2, capR, dir, _omniRayBuf, OmniFloodStep, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int h = 0; h < hn; h++)
                    {
                        RaycastHit hit = _omniRayBuf[h];
                        if (OmniIsDynamicOrIgnoredCollider(hit.collider)) continue;
                        if (hit.normal.y > 0.65f) continue; // walkable slope/ramp
                        blocked = true;
                        break;
                    }
                    if (blocked) continue;

                    if (!OmniIsCapsuleFreeStatic(ng.point, radius, height, stepOffset)) continue;

                    int nly = Mathf.RoundToInt(ng.point.y / OmniFloodLayerHeight);
                    long nkey = OmniTileFlood.NodeKey(nx, nz, nly);
                    if (!flood.Nodes.TryGetValue(nkey, out OmniFloodNode nextNode))
                    {
                        nextNode = new OmniFloodNode { Fx = nx, Fz = nz, Ly = nly, Y = ng.point.y, Key = nkey };
                        flood.Nodes[nkey] = nextNode;
                        queue.Enqueue(nextNode);
                    }
                    if (!cur.Neighbors.Contains(nkey)) cur.Neighbors.Add(nkey);
                    if (!nextNode.Neighbors.Contains(cur.Key)) nextNode.Neighbors.Add(cur.Key);
                }
            }

            return flood;
        }

        private static void OmniClassifyTileCells(
            float tx0, float tz0, float tx1, float tz1,
            OmniBoundsBox box,
            OmniTileFlood flood,
            Dictionary<long, OmniFloodNode> cellTargets,
            List<long> unstepped)
        {
            float mapMinX = OurWorldCartographicMap.WorldMinX;
            float mapMinZ = OurWorldCartographicMap.WorldMinZ;

            int cx0 = Mathf.Max(0, Mathf.FloorToInt((tx0 - mapMinX) / OmniCellSize));
            int cx1 = Mathf.FloorToInt((tx1 - 0.01f - mapMinX) / OmniCellSize);
            int cz0 = Mathf.Max(0, Mathf.FloorToInt((tz0 - mapMinZ) / OmniCellSize));
            int cz1 = Mathf.FloorToInt((tz1 - 0.01f - mapMinZ) / OmniCellSize);

            // Bucket flooded nodes by 8 m cell so classification is O(floodNodes + tileCells).
            var bestNodePerCell = new Dictionary<long, (OmniFloodNode node, float dSq)>();
            foreach (OmniFloodNode node in flood.Nodes.Values)
            {
                Vector3 wp = flood.ToWorld(node.Fx, node.Fz, node.Y);
                if (wp.x < tx0 || wp.x >= tx1 || wp.z < tz0 || wp.z >= tz1) continue;
                int cx = Mathf.FloorToInt((wp.x - mapMinX) / OmniCellSize);
                int cz = Mathf.FloorToInt((wp.z - mapMinZ) / OmniCellSize);
                float cellMidX = mapMinX + (cx + 0.5f) * OmniCellSize;
                float cellMidZ = mapMinZ + (cz + 0.5f) * OmniCellSize;
                float dSq = (wp.x - cellMidX) * (wp.x - cellMidX) + (wp.z - cellMidZ) * (wp.z - cellMidZ);
                long ck = OmniCellKey(cx, cz);
                if (!bestNodePerCell.TryGetValue(ck, out var cur) || dSq < cur.dSq)
                {
                    bestNodePerCell[ck] = (node, dSq);
                }
            }

            for (int cx = cx0; cx <= cx1; cx++)
            {
                for (int cz = cz0; cz <= cz1; cz++)
                {
                    float wx = mapMinX + (cx + 0.5f) * OmniCellSize;
                    float wz = mapMinZ + (cz + 0.5f) * OmniCellSize;
                    if (!box.Contains(wx, wz)) continue;

                    long ck = OmniCellKey(cx, cz);
                    if (_omniWalkCells.TryGetValue(ck, out OmniWalkCellRecord existing) && existing.status == "stepped")
                        continue;

                    if (bestNodePerCell.TryGetValue(ck, out var hitNode))
                    {
                        var rec = existing ?? new OmniWalkCellRecord { cx = cx, cz = cz, wx = wx, wz = wz };
                        rec.status = "unvisited";
                        rec.reason = string.Empty;
                        _omniWalkCells[ck] = rec;
                        cellTargets[ck] = hitNode.node;
                        unstepped.Add(ck);
                    }
                    else
                    {
                        var rec = existing ?? new OmniWalkCellRecord { cx = cx, cz = cz, wx = wx, wz = wz };
                        OmniClassifyNonFloodedCell(wx, wz, rec);
                        _omniWalkCells[ck] = rec;
                    }
                }
            }
        }

        private static void OmniClassifyNonFloodedCell(float wx, float wz, OmniWalkCellRecord rec)
        {
            Vector3 probeWater = new Vector3(wx, 0.05f, wz);
            bool hasGround = OmniRaycastStaticGround(new Vector3(wx, 65f, wz), 75f, out RaycastHit g);

            if (WaterZone.TrySampleWater(probeWater, out float wy, out _) && (!hasGround || g.point.y < wy - 0.1f))
            {
                rec.status = "water";
                rec.reason = "water_zone";
                return;
            }

            if (!hasGround)
            {
                rec.status = "unreachable";
                rec.reason = "no_ground";
                return;
            }

            // Check if a solid building/roof volume occupies this cell at human height.
            int ov = Physics.OverlapBoxNonAlloc(
                new Vector3(wx, 1.5f, wz),
                new Vector3(2.5f, 1.2f, 2.5f),
                _omniOverlapBuf,
                Quaternion.identity,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            string blockerName = string.Empty;
            bool looksLikeBuilding = g.point.y > 3.2f;
            for (int i = 0; i < ov; i++)
            {
                Collider c = _omniOverlapBuf[i];
                if (OmniIsDynamicOrIgnoredCollider(c)) continue;
                if (c.bounds.size.y > 2.5f && (c.bounds.size.x > 3f || c.bounds.size.z > 3f))
                {
                    looksLikeBuilding = true;
                    blockerName = c.name;
                    break;
                }
                if (string.IsNullOrEmpty(blockerName)) blockerName = c.name;
            }

            if (looksLikeBuilding)
            {
                rec.status = "building";
                rec.reason = string.IsNullOrEmpty(blockerName) ? "building_footprint" : "building:" + blockerName;
            }
            else
            {
                rec.status = "unreachable";
                rec.reason = string.IsNullOrEmpty(blockerName) ? "disconnected_from_flood" : "blocked_by:" + blockerName;
            }
        }

        private static void OmniRebindCellTargets(
            OmniTileFlood flood,
            Dictionary<long, OmniFloodNode> cellTargets,
            List<long> unstepped)
        {
            float mapMinX = OurWorldCartographicMap.WorldMinX;
            float mapMinZ = OurWorldCartographicMap.WorldMinZ;

            var byCell = new Dictionary<long, (OmniFloodNode node, float dSq)>();
            foreach (OmniFloodNode node in flood.Nodes.Values)
            {
                Vector3 wp = flood.ToWorld(node.Fx, node.Fz, node.Y);
                int cx = Mathf.FloorToInt((wp.x - mapMinX) / OmniCellSize);
                int cz = Mathf.FloorToInt((wp.z - mapMinZ) / OmniCellSize);
                float mx = mapMinX + (cx + 0.5f) * OmniCellSize;
                float mz = mapMinZ + (cz + 0.5f) * OmniCellSize;
                float dSq = (wp.x - mx) * (wp.x - mx) + (wp.z - mz) * (wp.z - mz);
                long ck = OmniCellKey(cx, cz);
                if (!byCell.TryGetValue(ck, out var cur) || dSq < cur.dSq)
                    byCell[ck] = (node, dSq);
            }

            for (int i = unstepped.Count - 1; i >= 0; i--)
            {
                long ck = unstepped[i];
                if (byCell.TryGetValue(ck, out var entry))
                {
                    cellTargets[ck] = entry.node;
                }
                else
                {
                    if (_omniWalkCells.TryGetValue(ck, out OmniWalkCellRecord rec) && rec.status != "stepped")
                    {
                        rec.status = "failed";
                        rec.reason = "unreachable_after_reflood";
                    }
                    unstepped.RemoveAt(i);
                }
            }
        }

        private static long OmniPickNearestCell(Vector3 pos, List<long> unstepped)
        {
            long bestKey = unstepped[0];
            float bestSq = float.MaxValue;
            for (int i = 0; i < unstepped.Count; i++)
            {
                long k = unstepped[i];
                if (!_omniWalkCells.TryGetValue(k, out OmniWalkCellRecord r)) continue;
                float dx = r.wx - pos.x;
                float dz = r.wz - pos.z;
                float sq = dx * dx + dz * dz;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    bestKey = k;
                }
            }
            return bestKey;
        }

        // ------------------------------------------------------------------ A* on 1 m flood graph
        private static List<Vector3> OmniFindFloodPath(OmniTileFlood flood, OmniFloodNode start, OmniFloodNode goal)
        {
            if (start.Key == goal.Key)
                return new List<Vector3> { flood.ToWorld(goal.Fx, goal.Fz, goal.Y) };

            var openKeys = new List<long>(256) { start.Key };
            var openSet = new HashSet<long> { start.Key };
            var closed = new HashSet<long>();
            var cameFrom = new Dictionary<long, long>(512);
            var gScore = new Dictionary<long, float>(512) { [start.Key] = 0f };
            var fScore = new Dictionary<long, float>(512) { [start.Key] = OmniHeuristic(start, goal) };

            int expansions = 0;
            const int MaxExpansions = 8000;

            while (openKeys.Count > 0 && expansions++ < MaxExpansions)
            {
                // Pop lowest fScore (linear scan on small frontier avoids GC / custom heap boilerplate).
                int bestIdx = 0;
                float bestF = fScore[openKeys[0]];
                for (int i = 1; i < openKeys.Count; i++)
                {
                    float f = fScore[openKeys[i]];
                    if (f < bestF) { bestF = f; bestIdx = i; }
                }

                long curKey = openKeys[bestIdx];
                openKeys[bestIdx] = openKeys[openKeys.Count - 1];
                openKeys.RemoveAt(openKeys.Count - 1);
                openSet.Remove(curKey);

                if (curKey == goal.Key)
                    return OmniReconstructWaypoints(flood, cameFrom, curKey);

                closed.Add(curKey);
                OmniFloodNode cur = flood.Nodes[curKey];
                float curG = gScore[curKey];

                for (int i = 0; i < cur.Neighbors.Count; i++)
                {
                    long nk = cur.Neighbors[i];
                    if (closed.Contains(nk) || !flood.Nodes.TryGetValue(nk, out OmniFloodNode next)) continue;

                    float stepCost = 1.0f + Mathf.Abs(next.Y - cur.Y) * 0.5f;
                    float tentativeG = curG + stepCost;
                    if (!gScore.TryGetValue(nk, out float oldG) || tentativeG < oldG)
                    {
                        cameFrom[nk] = curKey;
                        gScore[nk] = tentativeG;
                        fScore[nk] = tentativeG + OmniHeuristic(next, goal);
                        if (openSet.Add(nk)) openKeys.Add(nk);
                    }
                }
            }
            return null;
        }

        private static float OmniHeuristic(OmniFloodNode a, OmniFloodNode b)
        {
            return Mathf.Abs(a.Fx - b.Fx) + Mathf.Abs(a.Fz - b.Fz) + Mathf.Abs(a.Y - b.Y) * 0.5f;
        }

        private static List<Vector3> OmniReconstructWaypoints(OmniTileFlood flood, Dictionary<long, long> cameFrom, long curKey)
        {
            var raw = new List<Vector3>(64);
            while (true)
            {
                OmniFloodNode n = flood.Nodes[curKey];
                raw.Add(flood.ToWorld(n.Fx, n.Fz, n.Y));
                if (!cameFrom.TryGetValue(curKey, out curKey)) break;
            }
            raw.Reverse();

            // Simplify collinear points so steering is smooth.
            if (raw.Count <= 2) return raw;
            var simp = new List<Vector3>(raw.Count) { raw[0] };
            for (int i = 1; i < raw.Count - 1; i++)
            {
                Vector2 d1 = new Vector2(raw[i].x - raw[i - 1].x, raw[i].z - raw[i - 1].z).normalized;
                Vector2 d2 = new Vector2(raw[i + 1].x - raw[i].x, raw[i + 1].z - raw[i].z).normalized;
                if (Vector2.Dot(d1, d2) < 0.96f || Mathf.Abs(raw[i + 1].y - raw[i - 1].y) > 0.35f)
                    simp.Add(raw[i]);
            }
            simp.Add(raw[raw.Count - 1]);
            return simp;
        }

        // ------------------------------------------------------------------ real walking + live checks
        private static void OmniMarkCurrentFootCell(List<long> unstepped)
        {
            if (Mode == null || Mode.CurrentMode != ControlMode.OnFoot) return;
            Vector3 p = Mode.ActiveWorldPosition;
            if (float.IsNaN(p.x + p.y + p.z) || p.y < -12f) return;

            CharacterController cc = Mode.FootController != null ? Mode.FootController.GetComponent<CharacterController>() : null;
            bool feetTouching = (cc != null && cc.isGrounded)
                                || (Mode.FootController != null && Mode.FootController.IsSwimming)
                                || OmniIsPointGrounded(p);
            if (!feetTouching) return;

            int cx = Mathf.FloorToInt((p.x - OurWorldCartographicMap.WorldMinX) / OmniCellSize);
            int cz = Mathf.FloorToInt((p.z - OurWorldCartographicMap.WorldMinZ) / OmniCellSize);
            long ck = OmniCellKey(cx, cz);
            if (_omniWalkCells.TryGetValue(ck, out OmniWalkCellRecord rec) && rec.status != "stepped")
            {
                rec.status = "stepped";
                rec.reason = string.Empty;
                unstepped?.Remove(ck);
            }
        }

        private static bool OmniIsFootInsideCell(Vector3 pos, OmniWalkCellRecord cell)
        {
            int cx = Mathf.FloorToInt((pos.x - OurWorldCartographicMap.WorldMinX) / OmniCellSize);
            int cz = Mathf.FloorToInt((pos.z - OurWorldCartographicMap.WorldMinZ) / OmniCellSize);
            return cx == cell.cx && cz == cell.cz;
        }

        private static IEnumerator OmniWalkAlongPath(
            List<Vector3> waypoints,
            OmniWalkCellRecord targetCell,
            List<long> unstepped,
            Action<(bool reached, string reason)> onDone)
        {
            float pathLen = 0f;
            for (int i = 1; i < waypoints.Count; i++)
                pathLen += Vector2.Distance(new Vector2(waypoints[i - 1].x, waypoints[i - 1].z), new Vector2(waypoints[i].x, waypoints[i].z));

            // Strictly 6 s for local cells; if walking across the tile (>20 m), still fails after 6 s without progress.
            float totalBudget = pathLen <= 20f ? OmniCellTimeoutSeconds : Mathf.Clamp(pathLen / 3.0f + 2.0f, OmniCellTimeoutSeconds, 18.0f);
            float elapsed = 0f;
            float noProgressElapsed = 0f;
            int wpIdx = 0;

            Vector3 startPos = Mode.ActiveWorldPosition;
            Vector3 finalWp = waypoints[waypoints.Count - 1];
            float bestGoalDist = Vector2.Distance(new Vector2(startPos.x, startPos.z), new Vector2(finalWp.x, finalWp.z));

            _omniStuckOrigin = startPos;
            _omniStuckTimer = 0f;
            string lastBlocker = string.Empty;
            float prevTime = Time.time;

            // Local corner/pole turn-around steering when the bot rubs against a real solid obstacle.
            Vector3 avoidProbePos = startPos;
            float avoidProbeElapsed = 0f;
            float avoidHoldTimer = 0f;
            Vector3 avoidDir = Vector3.zero;
            int avoidSidePref = 1;

            while (elapsed < totalBudget && noProgressElapsed < OmniCellTimeoutSeconds && !OmniTimeUp())
            {
                yield return OmniNextFrame();
                float dt = Mathf.Clamp(Time.time - prevTime, 0.001f, 0.25f);
                prevTime = Time.time;
                elapsed += dt;

                if (Mode == null || Mode.FootController == null)
                {
                    onDone((false, "controller_missing"));
                    yield break;
                }
                if (Mode.IsModalLocked || Mode.CurrentMode != ControlMode.OnFoot)
                {
                    Hub.SetTouchMove(Vector2.zero);
                    Hub.SetTouchSprint(false);
                    onDone((false, "interrupted_by_mode_or_modal:" + Mode.CurrentMode));
                    yield break;
                }

                Vector3 pos = Mode.ActiveWorldPosition;

                // Y-drop / NaN check
                if (float.IsNaN(pos.x + pos.y + pos.z) || pos.y < -12f)
                {
                    Hub.SetTouchMove(Vector2.zero);
                    Hub.SetTouchSprint(false);
                    OmniRecordFinding(
                        severity: "P0",
                        type: "walk_fall_through_world",
                        part: "walk",
                        objectName: "Player",
                        pos: float.IsNaN(pos.x + pos.y + pos.z) ? _omniLastSafePos : pos,
                        expected: "Player stays supported on valid ground.",
                        actual: $"Player fell to y={pos.y:F2} at ({pos.x:F1},{pos.z:F1}).",
                        captureShot: true,
                        cellX: targetCell.cx,
                        cellZ: targetCell.cz);
                    if (_omniHasSafePos)
                    {
                        Mode.FootController.TeleportTo(_omniLastSafePos + Vector3.up * 0.2f, Quaternion.identity);
                        OmniRecordTeleport("recover_fall");
                    }
                    onDone((false, "fell_through_world"));
                    yield break;
                }

                // Mark any 8 m cell the player's feet genuinely stepped into.
                OmniMarkCurrentFootCell(unstepped);
                if (targetCell.status == "stepped" || OmniIsFootInsideCell(pos, targetCell))
                {
                    OmniMarkCurrentFootCell(unstepped);
                    if (targetCell.status == "stepped")
                    {
                        onDone((true, string.Empty));
                        yield break;
                    }
                }

                // Advance waypoint index without cutting tight corners into building/pole edges.
                while (wpIdx < waypoints.Count - 1)
                {
                    Vector3 wp = waypoints[wpIdx];
                    float wd = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(wp.x, wp.z));
                    Vector3 toWp = wp - pos; toWp.y = 0f;
                    Vector3 toNext = waypoints[wpIdx + 1] - wp; toNext.y = 0f;
                    bool isCorner = toWp.sqrMagnitude > 0.04f && toNext.sqrMagnitude > 0.04f && Vector3.Dot(toWp.normalized, toNext.normalized) < 0.90f;
                    float advanceRadius = isCorner ? 0.55f : 1.05f;
                    if (wd < advanceRadius) wpIdx++;
                    else break;
                }

                Vector3 target = waypoints[wpIdx];
                Vector3 to = target - pos;
                to.y = 0f;
                if (to.sqrMagnitude < 0.04f && wpIdx >= waypoints.Count - 1)
                {
                    // Reached final waypoint; step slightly toward cell center if still on border.
                    to = new Vector3(targetCell.wx - pos.x, 0f, targetCell.wz - pos.z);
                }

                Vector3 desiredDir = to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.forward;
                Vector3 moveDir = desiredDir;

                // Detect rubbing/pinning on a solid corner/pole/ramp back and smoothly steer around it.
                avoidProbeElapsed += dt;
                if (avoidHoldTimer > 0f)
                {
                    avoidHoldTimer -= dt;
                    if (avoidDir.sqrMagnitude > 0.01f) moveDir = avoidDir;
                }
                if (avoidProbeElapsed >= 0.30f)
                {
                    float stepMoved = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(avoidProbePos.x, avoidProbePos.z));
                    avoidProbePos = pos;
                    avoidProbeElapsed = 0f;
                    if (stepMoved < 0.16f)
                    {
                        if (OmniTryPickObstacleTurnDir(pos, desiredDir, ref avoidSidePref, out Vector3 detour))
                        {
                            avoidDir = detour;
                            avoidHoldTimer = 0.70f;
                            moveDir = detour;
                        }
                        else
                        {
                            avoidSidePref = -avoidSidePref;
                        }
                    }
                }

                // Camera-relative joystick (matching WalkInto in GridroamBotPlaytest.Missions.cs) + sprint.
                Camera cam = Camera.main;
                Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector2 stick = new Vector2(Vector3.Dot(moveDir, right), Vector3.Dot(moveDir, fwd));
                if (stick.sqrMagnitude > 1f) stick.Normalize();
                Hub.SetTouchMove(stick);
                Hub.SetTouchSprint(true);

                // Progress tracking toward target cell
                float curGoalDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(finalWp.x, finalWp.z));
                if (curGoalDist < bestGoalDist - 0.6f)
                {
                    bestGoalDist = curGoalDist;
                    noProgressElapsed = 0f;
                }
                else
                {
                    noProgressElapsed += dt;
                }

                // Live physics, stuck, invisible obstacle, camera, and animation checks.
                string blocker = OmniTickWalkLiveChecks(dt, pos, moveDir, stick, targetCell);
                if (!string.IsNullOrEmpty(blocker)) lastBlocker = blocker;
            }

            Hub.SetTouchMove(Vector2.zero);
            Hub.SetTouchSprint(false);

            Vector3 endPos = Mode.ActiveWorldPosition;
            float rem = Vector2.Distance(new Vector2(endPos.x, endPos.z), new Vector2(targetCell.wx, targetCell.wz));
            string reason = !string.IsNullOrEmpty(lastBlocker)
                ? $"timeout_6s_blocked_by:{lastBlocker}_rem_{rem:F1}m"
                : $"timeout_6s_rem_{rem:F1}m";
            onDone((false, reason));
        }

        private static bool OmniTryPickObstacleTurnDir(Vector3 pos, Vector3 desiredDir, ref int sidePref, out Vector3 detour)
        {
            detour = desiredDir;
            CharacterController cc = Mode != null && Mode.FootController != null ? Mode.FootController.GetComponent<CharacterController>() : null;
            float r = cc != null ? Mathf.Max(0.24f, cc.radius) + Mathf.Clamp(cc.skinWidth, 0.04f, 0.12f) : 0.42f;
            float h = cc != null ? Mathf.Max(1.4f, cc.height) : 1.80f;
            float step = cc != null ? Mathf.Clamp(cc.stepOffset, 0.20f, 0.85f) : 0.35f;
            Vector3 p1 = pos + Vector3.up * (step + r * 0.5f);
            Vector3 p2 = pos + Vector3.up * Mathf.Max(step + r * 0.5f + 0.25f, h - r - 0.05f);

            float[] mags = { 40f, 75f, 110f, 145f };
            for (int m = 0; m < mags.Length; m++)
            {
                for (int s = 0; s < 2; s++)
                {
                    int sign = s == 0 ? sidePref : -sidePref;
                    Vector3 cand = Quaternion.Euler(0f, mags[m] * sign, 0f) * desiredDir;
                    cand.y = 0f;
                    if (cand.sqrMagnitude < 0.001f) continue;
                    cand.Normalize();

                    int hn = Physics.CapsuleCastNonAlloc(p1, p2, r, cand, _omniRayBuf, 1.55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int i = 0; i < hn; i++)
                    {
                        RaycastHit hit = _omniRayBuf[i];
                        if (OmniIsDynamicOrIgnoredCollider(hit.collider)) continue;
                        if (hit.normal.y > 0.65f) continue;
                        blocked = true;
                        break;
                    }
                    if (!blocked)
                    {
                        sidePref = sign;
                        detour = cand;
                        return true;
                    }
                }
            }
            return false;
        }

        private static string OmniTickWalkLiveChecks(float dt, Vector3 pos, Vector3 moveDir, Vector2 stick, OmniWalkCellRecord cell)
        {
            string blockerHit = string.Empty;
            CharacterController cc = Mode.FootController.GetComponent<CharacterController>();
            bool swimming = Mode.FootController.IsSwimming;

            // 1. Ground sink / float (> 0.35 m for 0.5 s)
            if (cc != null && !swimming && !Mode.FootController.IsSprintSliding)
            {
                float feetY = cc.transform.position.y + cc.center.y - cc.height * 0.5f - cc.skinWidth;
                if (OmniRaycastStaticGround(pos + Vector3.up * 1.25f, 6.0f, out RaycastHit gh))
                {
                    float delta = feetY - gh.point.y;
                    if (Mathf.Abs(delta) < 0.25f && cc.isGrounded)
                    {
                        _omniLastSafePos = pos;
                        _omniHasSafePos = true;
                    }

                    if (delta > 0.35f)
                    {
                        _omniFloatTimer += dt;
                        _omniSinkTimer = 0f;
                        if (_omniFloatTimer >= 0.5f)
                        {
                            OmniRecordFinding(
                                severity: "P1",
                                type: "walk_floating",
                                part: "walk",
                                objectName: gh.collider != null ? gh.collider.name : "ground",
                                pos: pos,
                                expected: "Player feet stay within 0.35 m of ground surface.",
                                actual: $"Player floating {delta:F2} m above '{OmniGetHierarchyPath(gh.collider?.transform)}' for {_omniFloatTimer:F2} s.",
                                captureShot: true,
                                cellX: cell.cx,
                                cellZ: cell.cz);
                            _omniFloatTimer = 0f;
                        }
                    }
                    else if (delta < -0.35f)
                    {
                        _omniSinkTimer += dt;
                        _omniFloatTimer = 0f;
                        if (_omniSinkTimer >= 0.5f)
                        {
                            OmniRecordFinding(
                                severity: "P1",
                                type: "walk_sunk_in_ground",
                                part: "walk",
                                objectName: gh.collider != null ? gh.collider.name : "ground",
                                pos: pos,
                                expected: "Player feet stay above ground surface (within 0.35 m).",
                                actual: $"Player sunk {-delta:F2} m below '{OmniGetHierarchyPath(gh.collider?.transform)}' for {_omniSinkTimer:F2} s.",
                                captureShot: true,
                                cellX: cell.cx,
                                cellZ: cell.cz);
                            _omniSinkTimer = 0f;
                        }
                    }
                    else
                    {
                        _omniFloatTimer = 0f;
                        _omniSinkTimer = 0f;
                    }
                }
            }

            // 2. Stuck while joystick held for 2 s + obstacle identification + invisible obstacle check
            if (stick.sqrMagnitude > 0.25f)
            {
                float movedFlat = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(_omniStuckOrigin.x, _omniStuckOrigin.z));
                if (movedFlat >= 0.45f)
                {
                    _omniStuckOrigin = pos;
                    _omniStuckTimer = 0f;
                }
                else
                {
                    _omniStuckTimer += dt;
                    if (_omniStuckTimer >= 2.0f)
                    {
                        Collider col = OmniFindBlockingCollider(pos, moveDir, out Vector3 hitPoint);
                        string colName = col != null ? col.name : "(none)";
                        string colPath = col != null ? OmniGetHierarchyPath(col.transform) : OmniDiagnoseOpenGroundBlocker(pos, moveDir);
                        blockerHit = colName;

                        OmniRecordFinding(
                            severity: "P1",
                            type: "walk_stuck_obstacle",
                            part: "walk",
                            objectName: colName,
                            pos: pos,
                            expected: "Player makes forward progress while joystick is held along flooded path.",
                            actual: $"No progress ({movedFlat:F2} m in 2.0 s) while holding joystick; obstacle='{colPath}'.",
                            captureShot: true,
                            cellX: cell.cx,
                            cellZ: cell.cz);

                        if (col != null && !OmniHasVisibleRenderer(col, hitPoint))
                        {
                            OmniRecordFinding(
                                severity: "P1",
                                type: "walk_invisible_obstacle",
                                part: "walk",
                                objectName: colName,
                                pos: hitPoint,
                                expected: "Every solid obstacle blocking the player has a visible Renderer.",
                                actual: $"Collider '{colPath}' ({col.GetType().Name}, size={col.bounds.size:F1}) blocked player with no visible Renderer.",
                                captureShot: true,
                                cellX: cell.cx,
                                cellZ: cell.cz);
                        }

                        _omniStuckOrigin = pos;
                        _omniStuckTimer = 0f;
                    }
                }
            }

            // 3. Camera inside solid collider (throttled ~5 Hz)
            if (Time.time >= _omniNextCamCheckTime)
            {
                _omniNextCamCheckTime = Time.time + 0.20f;
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 cp = cam.transform.position;
                    int cn = Physics.OverlapSphereNonAlloc(cp, 0.10f, _omniOverlapBuf, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Collider solidInside = null;
                    for (int i = 0; i < cn; i++)
                    {
                        Collider c = _omniOverlapBuf[i];
                        if (OmniIsDynamicOrIgnoredCollider(c)) continue;
                        if (c.bounds.size.magnitude < 0.35f) continue;
                        bool isConvexOrPrimitive = !(c is MeshCollider mc) || mc.convex;
                        if (isConvexOrPrimitive)
                        {
                            Vector3 closest = c.ClosestPoint(cp);
                            if ((closest - cp).sqrMagnitude < 0.0009f) { solidInside = c; break; }
                        }
                        else
                        {
                            solidInside = c;
                            break;
                        }
                    }

                    if (solidInside != null)
                    {
                        _omniCamInsideTimer += 0.20f;
                        if (_omniCamInsideTimer >= 0.45f)
                        {
                            OmniRecordFinding(
                                severity: "P2",
                                type: "walk_camera_inside_solid",
                                part: "walk",
                                objectName: solidInside.name,
                                pos: cp,
                                expected: "Gameplay camera stays outside solid geometry.",
                                actual: $"Main camera at {cp:F1} inside solid collider '{OmniGetHierarchyPath(solidInside.transform)}' for {_omniCamInsideTimer:F1} s.",
                                captureShot: true,
                                cellX: cell.cx,
                                cellZ: cell.cz);
                            _omniCamInsideTimer = 0f;
                        }
                    }
                    else
                    {
                        _omniCamInsideTimer = 0f;
                    }
                }
            }

            // 4. Animation checks: player + pedestrians within 25 m (throttled: scan 1.2 s, tick 0.1 s)
            if (Time.time >= _omniNextAnimTickTime)
            {
                float animDt = _omniLastAnimTickTime <= 0f ? 0.1f : Mathf.Clamp(Time.time - _omniLastAnimTickTime, 0.05f, 0.35f);
                _omniLastAnimTickTime = Time.time;
                _omniNextAnimTickTime = Time.time + 0.10f;
                OmniTickAnimationMonitors(animDt, pos, cell);
            }

            return blockerHit;
        }

        private static Collider OmniFindBlockingCollider(Vector3 feetPos, Vector3 dir, out Vector3 hitPoint)
        {
            hitPoint = feetPos + dir * 0.6f + Vector3.up * 0.8f;
            Vector3 p1 = feetPos + Vector3.up * 0.45f;
            Vector3 p2 = feetPos + Vector3.up * 1.45f;
            int n = Physics.CapsuleCastNonAlloc(p1, p2, 0.28f, dir, _omniRayBuf, 1.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = _omniRayBuf[i];
                if (OmniIsDynamicOrIgnoredCollider(h.collider)) continue;
                if (h.normal.y > 0.72f) continue; // floor
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    best = h.collider;
                    hitPoint = h.point;
                }
            }
            return best;
        }

        private static string OmniDiagnoseOpenGroundBlocker(Vector3 feetPos, Vector3 dir)
        {
            // Secondary diagnostic when standard 0.45..1.45 m static capsulecast finds nothing:
            // checks dynamic/person/vehicle colliders and the low 0.14..0.45 m band above stepOffset.
            Vector3 pLow = feetPos + Vector3.up * 0.18f;
            Vector3 pHigh = feetPos + Vector3.up * 1.45f;
            int n = Physics.CapsuleCastNonAlloc(pLow, pHigh, 0.30f, dir, _omniRayBuf, 1.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Collider best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = _omniRayBuf[i];
                Collider c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (Mode != null && Mode.FootController != null && c.transform.IsChildOf(Mode.FootController.transform)) continue;
                if (h.normal.y > 0.72f) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    best = c;
                }
            }
            if (best == null) return "(open_ground)";
            string tag = PlayerModeController.IsPerson(best) ? "person"
                : best.GetComponentInParent<OurWorld.Vehicle.SedanVehicleController>() != null ? "vehicle"
                : (best.attachedRigidbody != null && !best.attachedRigidbody.isKinematic) ? "dynamic"
                : "low_static";
            return $"({tag}:{OmniGetHierarchyPath(best.transform)}@{bestDist:F2}m)";
        }

        private static bool OmniHasVisibleRenderer(Collider col, Vector3 hitPoint)
        {
            if (col == null) return true;
            bool CheckR(Renderer r)
            {
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) return false;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) return false;
                Material m = r.sharedMaterial;
                if (m == null) return false;
                if (m.renderQueue >= 3000 && m.HasProperty("_BaseColor") && m.GetColor("_BaseColor").a < 0.06f) return false;
                return true;
            }

            foreach (Renderer r in col.GetComponentsInChildren<Renderer>(false))
                if (CheckR(r)) return true;

            Transform parent = col.transform.parent;
            if (parent != null)
            {
                foreach (Renderer r in parent.GetComponents<Renderer>())
                    if (CheckR(r) && r.bounds.SqrDistance(hitPoint) < 1.0f) return true;
                // Sibling visual meshes under the same immediate prop root
                if (parent.childCount <= 16)
                {
                    foreach (Renderer r in parent.GetComponentsInChildren<Renderer>(false))
                        if (CheckR(r) && r.bounds.SqrDistance(hitPoint) < 0.64f) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ material & missing-script scan (once per tile)
        private static void OmniScanTileMaterials(float tx0, float tz0, float tx1, float tz1)
        {
            var tileBounds = new Bounds(
                new Vector3((tx0 + tx1) * 0.5f, 15f, (tz0 + tz1) * 0.5f),
                new Vector3((tx1 - tx0) + 12f, 80f, (tz1 - tz0) + 12f));

            Renderer[] all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null || !r.enabled || r.forceRenderingOff || !r.gameObject.activeInHierarchy) continue;
                if (r.gameObject.layer == 5) continue; // UI
                if (!r.bounds.Intersects(tileBounds)) continue;

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    OmniRecordFinding(
                        severity: "P2",
                        type: "walk_broken_material",
                        part: "walk",
                        objectName: r.name,
                        pos: r.bounds.center,
                        expected: "Active renderer has valid non-error materials.",
                        actual: $"Renderer '{OmniGetHierarchyPath(r.transform)}' has empty sharedMaterials.",
                        captureShot: true,
                        shotEye: r.bounds.center + new Vector3(3.5f, 2.2f, 3.5f),
                        shotLook: r.bounds.center);
                    continue;
                }

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    bool bad = mat == null || mat.shader == null ||
                               string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal) ||
                               mat.shader.name.IndexOf("Error", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!bad) continue;
                    string reason = mat == null ? "null material" : (mat.shader == null ? "null shader" : mat.shader.name);
                    OmniRecordFinding(
                        severity: "P2",
                        type: "walk_broken_material",
                        part: "walk",
                        objectName: r.name,
                        pos: r.bounds.center,
                        expected: "Active renderer has valid non-error materials.",
                        actual: $"Renderer '{OmniGetHierarchyPath(r.transform)}' slot {m} has {reason}.",
                        captureShot: true,
                        shotEye: r.bounds.center + new Vector3(3.5f, 2.2f, 3.5f),
                        shotLook: r.bounds.center);
                    break;
                }

                int missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(r.gameObject);
                if (missingScripts > 0)
                {
                    OmniRecordFinding(
                        severity: "P2",
                        type: "walk_missing_script",
                        part: "walk",
                        objectName: r.name,
                        pos: r.bounds.center,
                        expected: "No GameObject has missing MonoBehaviour scripts.",
                        actual: $"GameObject '{OmniGetHierarchyPath(r.transform)}' has {missingScripts} missing script(s).",
                        captureShot: false);
                }
            }
        }

        // ------------------------------------------------------------------ animation monitor (player + 25 m pedestrians)
        private static void OmniTickAnimationMonitors(float dt, Vector3 playerPos, OmniWalkCellRecord cell)
        {
            // Ensure player track exists
            if (Mode != null && Mode.FootController != null)
            {
                int pid = Mode.FootController.GetInstanceID();
                if (!_omniAnimTracks.ContainsKey(pid))
                {
                    var tr = OmniCreateAnimTrack(pid, isPlayer: true, "Player", Mode.FootController.transform, Mode.FootController.CharacterAnimator, Mode.FootController.Humanoid);
                    if (tr != null) _omniAnimTracks[pid] = tr;
                }
            }

            // Refresh nearby pedestrians every 1.2 s (never FindObjectsByType every frame!)
            if (Time.time >= _omniNextPedScanTime)
            {
                _omniNextPedScanTime = Time.time + 1.2f;
                float rSq = OmniPedScanRadius * OmniPedScanRadius;
                var seenIds = new HashSet<int>();
                if (Mode != null && Mode.FootController != null) seenIds.Add(Mode.FootController.GetInstanceID());

                ProceduralHumanoid[] hums = UnityEngine.Object.FindObjectsByType<ProceduralHumanoid>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < hums.Length; i++)
                {
                    ProceduralHumanoid h = hums[i];
                    if (h == null || !h.isActiveAndEnabled) continue;
                    if (Mode != null && Mode.FootController != null && h.transform.IsChildOf(Mode.FootController.transform)) continue;
                    TownPedestrian ped = h.GetComponentInParent<TownPedestrian>();
                    Transform root = ped != null ? ped.transform : h.transform;
                    if ((root.position - playerPos).sqrMagnitude > rSq) continue;

                    int id = h.GetInstanceID();
                    seenIds.Add(id);
                    if (!_omniAnimTracks.ContainsKey(id))
                    {
                        Animator anim = h.GetComponentInChildren<Animator>();
                        var tr = OmniCreateAnimTrack(id, isPlayer: false, root.name, root, anim, h);
                        if (tr != null) _omniAnimTracks[id] = tr;
                    }
                }

                // Prune out-of-range / destroyed tracks
                var remove = new List<int>();
                foreach (var kv in _omniAnimTracks)
                    if (!seenIds.Contains(kv.Key) || kv.Value.Root == null) remove.Add(kv.Key);
                for (int i = 0; i < remove.Count; i++) _omniAnimTracks.Remove(remove[i]);
            }

            foreach (OmniAnimTrack t in _omniAnimTracks.Values)
            {
                if (t.Root == null) continue;
                OmniEvaluateAnimTrack(t, dt, cell);
            }
        }

        private static OmniAnimTrack OmniCreateAnimTrack(int id, bool isPlayer, string name, Transform root, Animator anim, ProceduralHumanoid hum)
        {
            var tr = new OmniAnimTrack { Id = id, IsPlayer = isPlayer, Name = name, Root = root, Anim = anim, Hum = hum };

            if (anim != null && anim.isHuman)
            {
                tr.LUpperLeg = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                tr.RUpperLeg = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                tr.LLowerLeg = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                tr.RLowerLeg = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                Transform lToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                Transform rToes = anim.GetBoneTransform(HumanBodyBones.RightToes);
                if (lToes != null && rToes != null)
                {
                    tr.LFoot = lToes;
                    tr.RFoot = rToes;
                    tr.FootIsToes = true;
                }
                else
                {
                    tr.LFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    tr.RFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                    tr.FootIsToes = false;
                }
                tr.LUpperArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                tr.RUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                tr.LLowerArm = anim.GetBoneTransform(HumanBodyBones.LeftHand) ?? anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                tr.RLowerArm = anim.GetBoneTransform(HumanBodyBones.RightHand) ?? anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }

            if (tr.LUpperLeg == null && hum != null)
            {
                tr.LUpperLeg = hum.LeftHipPivot;
                tr.RUpperLeg = hum.RightHipPivot;
                tr.LLowerLeg = hum.LeftKneePivot;
                tr.RLowerLeg = hum.RightKneePivot;
                tr.LFoot = hum.LeftAnklePivot;
                tr.RFoot = hum.RightAnklePivot;
                tr.FootIsToes = false;
                tr.LUpperArm = hum.LeftShoulderPivot;
                tr.RUpperArm = hum.RightShoulderPivot;
                tr.LLowerArm = hum.LeftElbowPivot;
                tr.RLowerArm = hum.RightElbowPivot;
            }

            if (tr.LUpperLeg == null || tr.RUpperLeg == null) return null;
            return tr;
        }

        private static void OmniEvaluateAnimTrack(OmniAnimTrack t, float dt, OmniWalkCellRecord cell)
        {
            if (t.LUpperLeg == null || t.RUpperLeg == null) return;

            // People outside the camera are not animated on purpose: keep the watched ones animated, or they all read as frozen.
            if (!t.IsPlayer)
            {
                Animator body = t.LUpperLeg.GetComponentInParent<Animator>();
                if (body == null || !body.isActiveAndEnabled) { t.HasPrev = false; return; }
                if (body.cullingMode != AnimatorCullingMode.AlwaysAnimate) { body.cullingMode = AnimatorCullingMode.AlwaysAnimate; t.HasPrev = false; return; }
            }

            // Skip seated, swimming, driving, or special action states
            bool skipPose = false;
            if (t.IsPlayer)
            {
                if (Mode.CurrentMode != ControlMode.OnFoot || Mode.FootController.IsSwimming || Mode.FootController.IsSprintSliding || PlayerActionAnimator.IsBusyOn(Mode))
                    skipPose = true;
            }
            else
            {
                if (t.Hum != null && (t.Hum.IsSitting || t.Hum.IsLyingDown)) skipPose = true;
                NpcDailyMind mind = NpcDailyMind.Of(t.Root) ?? (t.Hum != null ? NpcDailyMind.Of(t.Hum.transform) : null);
                if (mind != null && mind.Now == NpcDailyMind.Doing.Seated) skipPose = true;
            }

            Vector3 pos = t.Root.position;
            Quaternion lu = t.LUpperLeg.localRotation;
            Quaternion ru = t.RUpperLeg.localRotation;
            Quaternion ll = t.LLowerLeg != null ? t.LLowerLeg.localRotation : Quaternion.identity;
            Quaternion rl = t.RLowerLeg != null ? t.RLowerLeg.localRotation : Quaternion.identity;
            Quaternion la = t.LUpperArm != null ? t.LUpperArm.localRotation : Quaternion.identity;
            Quaternion ra = t.RUpperArm != null ? t.RUpperArm.localRotation : Quaternion.identity;

            if (!t.HasPrev || skipPose)
            {
                t.HasPrev = true;
                t.PrevPos = pos;
                t.PrevLU = lu; t.PrevRU = ru; t.PrevLL = ll; t.PrevRL = rl;
                t.PrevLArm = la; t.PrevRArm = ra;
                t.MovingTime = t.StillTime = t.FootOffsetTime = t.TPoseTime = 0f;
                t.MovingLegDegSum = t.MovingDistSum = t.StillLegDegSum = 0f;
                t.StillOrigin = pos;
                return;
            }

            float flatDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(t.PrevPos.x, t.PrevPos.z));
            if (flatDist > 3.0f)
            {
                // Teleported / warped — reset track cleanly
                t.PrevPos = pos;
                t.PrevLU = lu; t.PrevRU = ru; t.PrevLL = ll; t.PrevRL = rl;
                t.PrevLArm = la; t.PrevRArm = ra;
                t.MovingTime = t.StillTime = t.FootOffsetTime = t.TPoseTime = 0f;
                t.MovingLegDegSum = t.MovingDistSum = t.StillLegDegSum = 0f;
                t.StillOrigin = pos;
                return;
            }

            float speed = flatDist / dt;
            float legDeg = Quaternion.Angle(t.PrevLU, lu) + Quaternion.Angle(t.PrevRU, ru)
                         + Quaternion.Angle(t.PrevLL, ll) + Quaternion.Angle(t.PrevRL, rl);
            float armDeg = Quaternion.Angle(t.PrevLArm, la) + Quaternion.Angle(t.PrevRArm, ra);
            float armDegPerSec = armDeg / dt;

            // (1) Moving while legs do not rotate (skating / frozen legs)
            if (speed > 0.65f)
            {
                t.MovingTime += dt;
                t.MovingLegDegSum += legDeg;
                t.MovingDistSum += flatDist;
                t.StillTime = 0f;
                t.StillLegDegSum = 0f;
                t.StillOrigin = pos;

                if (t.MovingTime >= 1.0f && t.MovingDistSum >= 0.7f)
                {
                    float avgLegDegSec = t.MovingLegDegSum / t.MovingTime;
                    if (avgLegDegSec < 12f)
                    {
                        OmniRecordFinding(
                            severity: t.IsPlayer ? "P1" : "P2",
                            type: "anim_moving_legs_frozen",
                            part: "walk",
                            objectName: t.Name,
                            pos: pos,
                            expected: "Leg bones swing smoothly while character moves.",
                            actual: $"{t.Name} moved {t.MovingDistSum:F2} m in {t.MovingTime:F1} s (speed {t.MovingDistSum / t.MovingTime:F2} m/s) with leg rotation only {avgLegDegSec:F1} deg/s.",
                            captureShot: true,
                            cellX: cell.cx,
                            cellZ: cell.cz,
                            shotEye: t.IsPlayer ? (Vector3?)null : pos + new Vector3(2.2f, 1.5f, 2.2f),
                            shotLook: t.IsPlayer ? (Vector3?)null : pos + Vector3.up * 0.9f);
                    }
                    t.MovingTime = 0f;
                    t.MovingLegDegSum = 0f;
                    t.MovingDistSum = 0f;
                }
            }
            // (2) Standing still while legs keep running
            else if (speed < 0.08f)
            {
                t.MovingTime = 0f;
                t.MovingLegDegSum = 0f;
                t.MovingDistSum = 0f;

                if (t.StillTime <= 0f) t.StillOrigin = pos;
                t.StillTime += dt;
                t.StillLegDegSum += legDeg;

                if (t.StillTime >= 1.2f)
                {
                    float netDisp = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(t.StillOrigin.x, t.StillOrigin.z));
                    float avgLegDegSec = t.StillLegDegSum / t.StillTime;
                    if (netDisp < 0.15f && avgLegDegSec > 110f)
                    {
                        OmniRecordFinding(
                            severity: "P2",
                            type: "anim_idle_legs_running",
                            part: "walk",
                            objectName: t.Name,
                            pos: pos,
                            expected: "Legs remain idle when character is standing still.",
                            actual: $"{t.Name} stood still (disp {netDisp:F2} m in {t.StillTime:F1} s) while legs rotated at {avgLegDegSec:F0} deg/s.",
                            captureShot: true,
                            cellX: cell.cx,
                            cellZ: cell.cz,
                            shotEye: t.IsPlayer ? (Vector3?)null : pos + new Vector3(2.2f, 1.5f, 2.2f),
                            shotLook: t.IsPlayer ? (Vector3?)null : pos + Vector3.up * 0.9f);
                    }
                    t.StillTime = 0f;
                    t.StillLegDegSum = 0f;
                    t.StillOrigin = pos;
                }
            }
            else
            {
                t.MovingTime = 0f;
                t.MovingLegDegSum = 0f;
                t.MovingDistSum = 0f;
                t.StillTime = 0f;
                t.StillLegDegSum = 0f;
            }

            // (3) Foot detached or sunk > 0.25 m from ground
            bool groundedCheck = !t.IsPlayer || (Mode.FootController.GetComponent<CharacterController>() is CharacterController pcc && pcc.isGrounded);
            if (groundedCheck && t.LFoot != null && t.RFoot != null && !WaterZone.TrySampleWater(pos, out _, out _))
            {
                float soleCorr = t.FootIsToes ? 0.02f : 0.08f;
                float lDiff = OmniSampleFootGroundDelta(t.LFoot.position, soleCorr);
                float rDiff = OmniSampleFootGroundDelta(t.RFoot.position, soleCorr);

                if (!float.IsNaN(lDiff) && !float.IsNaN(rDiff))
                {
                    // Lower (planted) foot must not float > 0.25 m; neither foot may be buried > 0.25 m underground.
                    float plantedAbove = Mathf.Min(lDiff, rDiff);
                    float deepestBuried = -Mathf.Min(lDiff, rDiff);
                    if (plantedAbove > 0.25f || deepestBuried > 0.25f)
                    {
                        t.FootOffsetTime += dt;
                        if (t.FootOffsetTime >= 0.6f)
                        {
                            string kindTxt = plantedAbove > 0.25f ? $"floating +{plantedAbove:F2} m" : $"sunk -{deepestBuried:F2} m";
                            OmniRecordFinding(
                                severity: "P2",
                                type: "anim_foot_ground_offset",
                                part: "walk",
                                objectName: t.Name,
                                pos: pos,
                                expected: "Planted foot stays within 0.25 m of ground surface.",
                                actual: $"{t.Name} foot {kindTxt} from ground for {t.FootOffsetTime:F1} s (L={lDiff:F2}m, R={rDiff:F2}m).",
                                captureShot: true,
                                cellX: cell.cx,
                                cellZ: cell.cz,
                                shotEye: t.IsPlayer ? (Vector3?)null : pos + new Vector3(1.9f, 0.8f, 1.9f),
                                shotLook: t.IsPlayer ? (Vector3?)null : pos + Vector3.up * 0.25f);
                            t.FootOffsetTime = 0f;
                        }
                    }
                    else
                    {
                        t.FootOffsetTime = 0f;
                    }
                }
            }

            // (4) T-pose: both arms horizontal, spread outward in opposite directions, motionless > 1.0 s
            if (t.LUpperArm != null && t.RUpperArm != null && t.LLowerArm != null && t.RLowerArm != null)
            {
                Vector3 lVec = t.LLowerArm.position - t.LUpperArm.position;
                Vector3 rVec = t.RLowerArm.position - t.RUpperArm.position;
                if (lVec.sqrMagnitude > 0.01f && rVec.sqrMagnitude > 0.01f)
                {
                    Vector3 lDir = lVec.normalized;
                    Vector3 rDir = rVec.normalized;
                    bool armsHorizontalOut = Mathf.Abs(lDir.y) < 0.22f && Mathf.Abs(rDir.y) < 0.22f && Vector3.Dot(lDir, rDir) < -0.70f;
                    if (armsHorizontalOut && armDegPerSec < 10f)
                    {
                        t.TPoseTime += dt;
                        if (t.TPoseTime > 1.0f)
                        {
                            OmniRecordFinding(
                                severity: "P1",
                                type: "anim_tpose",
                                part: "walk",
                                objectName: t.Name,
                                pos: pos,
                                expected: "Character arms animate naturally (not stuck in T-pose).",
                                actual: $"{t.Name} held horizontal motionless T-pose for {t.TPoseTime:F1} s (lDir.y={lDir.y:F2}, rDir.y={rDir.y:F2}, dot={Vector3.Dot(lDir, rDir):F2}).",
                                captureShot: true,
                                cellX: cell.cx,
                                cellZ: cell.cz,
                                shotEye: t.IsPlayer ? (Vector3?)null : pos + new Vector3(2.4f, 1.4f, 2.4f),
                                shotLook: t.IsPlayer ? (Vector3?)null : pos + Vector3.up * 1.1f);
                            t.TPoseTime = 0f;
                        }
                    }
                    else
                    {
                        t.TPoseTime = 0f;
                    }
                }
            }

            t.PrevPos = pos;
            t.PrevLU = lu; t.PrevRU = ru; t.PrevLL = ll; t.PrevRL = rl;
            t.PrevLArm = la; t.PrevRArm = ra;
        }

        private static float OmniSampleFootGroundDelta(Vector3 footPos, float soleCorrection)
        {
            if (!OmniRaycastStaticGround(footPos + Vector3.up * 0.65f, 1.85f, out RaycastHit hit))
                return float.NaN;
            return (footPos.y - soleCorrection) - hit.point.y;
        }

        // ------------------------------------------------------------------ walk coverage outputs
        private static void OmniWriteWalkCoverageTsv(string path)
        {
            var sb = new StringBuilder(_omniWalkCells.Count * 42 + 64);
            sb.AppendLine("cx\tcz\tworld_x\tworld_z\tstatus\treason");
            foreach (OmniWalkCellRecord c in _omniWalkCells.Values.OrderBy(c => c.cz).ThenBy(c => c.cx))
            {
                sb.Append(c.cx).Append('\t')
                  .Append(c.cz).Append('\t')
                  .Append(c.wx.ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(c.wz.ToString("F1", CultureInfo.InvariantCulture)).Append('\t')
                  .Append(c.status).Append('\t')
                  .Append(c.reason ?? string.Empty).AppendLine();
            }
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static void OmniWriteWalkCoveragePng(string path)
        {
            int cols = Mathf.CeilToInt((OurWorldCartographicMap.WorldMaxX - OurWorldCartographicMap.WorldMinX) / OmniCellSize);
            int rows = Mathf.CeilToInt((OurWorldCartographicMap.WorldMaxZ - OurWorldCartographicMap.WorldMinZ) / OmniCellSize);
            const int Scale = 2;
            int w = cols * Scale;
            int h = rows * Scale;

            var pixels = new Color32[w * h];
            Color32 colBg = new Color32(24, 27, 32, 255);
            Color32 colStepped = new Color32(46, 204, 113, 255);    // green: basıldı
            Color32 colFailed = new Color32(231, 76, 60, 255);      // red: basılamadı
            Color32 colWater = new Color32(52, 152, 219, 255);      // blue: su
            Color32 colBuilding = new Color32(127, 140, 141, 255);  // gray: yapı içi
            Color32 colUnreach = new Color32(68, 74, 82, 255);      // dark gray: ulaşılamaz
            Color32 colUnvisited = new Color32(241, 196, 15, 255);  // yellow: reachable but unvisited (timeout)

            for (int i = 0; i < pixels.Length; i++) pixels[i] = colBg;

            foreach (OmniWalkCellRecord c in _omniWalkCells.Values)
            {
                if (c.cx < 0 || c.cz < 0 || c.cx >= cols || c.cz >= rows) continue;
                Color32 col = c.status == "stepped" ? colStepped
                            : c.status == "failed" ? colFailed
                            : c.status == "water" ? colWater
                            : c.status == "building" ? colBuilding
                            : c.status == "unreachable" ? colUnreach
                            : colUnvisited;

                int px0 = c.cx * Scale;
                int py0 = c.cz * Scale;
                for (int dy = 0; dy < Scale; dy++)
                {
                    int rowOff = (py0 + dy) * w + px0;
                    for (int dx = 0; dx < Scale; dx++)
                        pixels[rowOff + dx] = col;
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
#endif
