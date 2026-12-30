using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.World
{
    public enum NpcWay
    {
        /// <summary>Walk along the returned direction.</summary>
        Go,
        /// <summary>Something is in the way and the way round is still being worked out: stand for a moment.</summary>
        Thinking,
        /// <summary>There is no way to that place: choose another one.</summary>
        Blocked
    }

    /// <summary>
    /// Finds the way round houses, fences, stalls and parked cars for everybody who walks in the streets.
    /// People used to walk straight at their next point and only bent a little in front of an obstacle, so a house on the line held them for good.
    /// A* over a grid that is probed only where somebody needs it; one search at a time and a fixed number of probes per frame.
    /// </summary>
    public static class NpcPathPlanner
    {
        private const float Cell = .6f;
        private const int Half = 46, Side = Half * 2 + 1;                    // 27 m to every side of the walker
        private const int ProbesPerFrame = 48, StepsPerFrame = 160, MaxSteps = 2600;
        private const float BodyRadius = .3f, BodyCentre = .62f, ClimbUp = .30f, ClimbDown = .75f;
        private const float RoadCost = 2.6f;

        private sealed class Track
        {
            public Transform Self;
            public Vector3 Goal, Mark, Velocity, LastPos;
            public readonly List<Vector3> Path = new List<Vector3>(16);
            public int Next, Failures;
            public bool Searching, Clear, ShowingWalk;
            public float NextLook, NextMark, BlockedUntil, LastCall, LastShown;
        }

        private struct Probe { public float Y, Until; public bool Free, Road; }

        private static readonly Dictionary<int, Track> Tracks = new Dictionary<int, Track>(128);
        private static readonly Dictionary<long, Probe> Probes = new Dictionary<long, Probe>(8192);
        private static readonly List<Track> Waiting = new List<Track>(16);
        private static readonly Collider[] Touching = new Collider[16];
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        // The search in progress.
        private static readonly float[] Cost = new float[Side * Side], Height = new float[Side * Side];
        private static readonly int[] From = new int[Side * Side], Seen = new int[Side * Side], Closed = new int[Side * Side];
        private static readonly List<(float f, int cell)> Heap = new List<(float, int)>(1024);
        private static Track _job;
        private static Vector3 _origin;
        private static int _stamp, _steps, _best, _frame, _probesLeft;
        private static float _bestLeft, _startLeft;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            ClearCaches();
        }

        private static void HandleSceneUnloaded(Scene _) => ClearCaches();

        private static void ClearCaches()
        {
            Tracks.Clear(); Probes.Clear(); Waiting.Clear(); Heap.Clear();
            _job = null; _stamp = 0; _frame = -1;
            System.Array.Clear(Seen, 0, Seen.Length); System.Array.Clear(Closed, 0, Closed.Length);
        }

        /// <summary>Which way to walk now to reach <paramref name="goal"/>. <paramref name="reach"/> is the free distance along it.</summary>
        public static NpcWay Guide(Transform self, Vector3 goal, out Vector3 dir, out float reach)
        {
            Pump();
            Vector3 pos = self.position;
            float now = Time.time;
            int id = self.GetInstanceID();
            if (!Tracks.TryGetValue(id, out Track t))
            {
                if (Tracks.Count > 400) Forget(now);
                Tracks[id] = t = new Track { Self = self, Goal = goal, Mark = pos, LastPos = pos, NextMark = now + 1.4f };
            }
            if (Flat(goal - t.Goal).sqrMagnitude > .36f)
            {
                // A companion's place moves a little all the time; only a really new place throws the found way away.
                bool far = Flat(goal - t.Goal).sqrMagnitude > 4f;
                t.Goal = goal; t.NextLook = 0f; t.BlockedUntil = 0f;
                if (far) { t.Path.Clear(); t.Failures = 0; }
            }
            if (now - t.LastCall > .6f) { t.Mark = t.LastPos = pos; t.NextMark = now + 1.4f; t.Velocity = Vector3.zero; t.NextLook = 0f; t.LastShown = 0f; t.ShowingWalk = false; }
            t.LastCall = now;

            Vector3 to = Flat(goal - pos);
            float left = to.magnitude;
            dir = left > .01f ? to / left : Flat(self.forward).normalized;
            reach = left;
            if (now < t.BlockedUntil) return NpcWay.Blocked;

            // No headway for a while: forget what the ground here looked like and look for another way.
            if (now >= t.NextMark)
            {
                bool still = Flat(pos - t.Mark).sqrMagnitude < .20f && !t.Searching && left > .45f;
                t.Mark = pos; t.NextMark = now + 1.4f;
                if (still)
                {
                    ForgetAround(pos);
                    t.Path.Clear();
                    t.Clear = false;
                    if (++t.Failures >= 2) { t.Failures = 0; t.BlockedUntil = now + 3.5f; return NpcWay.Blocked; }
                    Ask(t);
                    return NpcWay.Thinking;
                }
                else if (t.Failures > 0 && t.Path.Count == 0) t.Failures--;
            }

            if (t.Path.Count > 0)
            {
                while (t.Next < t.Path.Count && Flat(t.Path[t.Next] - pos).sqrMagnitude < (t.Next == t.Path.Count - 1 ? .2f : .16f)) t.Next++;
                if (t.Next < t.Path.Count)
                {
                    Vector3 leg = Flat(t.Path[t.Next] - pos);
                    reach = leg.magnitude; dir = leg / Mathf.Max(.01f, reach);
                    return NpcWay.Go;
                }
                t.Path.Clear(); t.NextLook = 0f;
            }

            if (now >= t.NextLook)
            {
                t.NextLook = now + .3f + (id & 7) * .02f;
                t.Clear = LineFree(self, pos, pos + dir * Mathf.Min(left, 6f), out float free);
                if (!t.Clear)
                {
                    Ask(t);
                    if (free < .55f) return NpcWay.Thinking;
                }
            }
            if (!t.Clear && t.Searching && (t.Path.Count == 0 || !LineFree(self, pos, pos + dir * .8f, out _))) return NpcWay.Thinking;
            return NpcWay.Go;
        }

        /// <summary>The found way, bent a little round people and things that move. One call for everybody who walks somewhere.</summary>
        public static NpcWay Steer(Transform self, Vector3 goal, out Vector3 dir, bool avoidPlayer = true, bool avoidNeighbors = true)
        {
            NpcWay way = Guide(self, goal, out dir, out float reach);
            if (way != NpcWay.Go) return way;
            Vector3 straight = dir;
            dir = NpcSmartNavigation.ComputeSmartSteering(self, dir, Mathf.Clamp(reach + .25f, .5f, 2.15f), .30f, avoidPlayer, avoidNeighbors);
            // Nobody is pushed over the edge of a quay or a pier while making room for others.
            if (!OverWater(self.position + dir * .7f) || OverWater(self.position)) return way;
            dir = straight;
            return OverWater(self.position + dir * .7f) ? NpcWay.Blocked : way;
        }

        /// <summary>True when feet at this place would be in the water, or above it with nothing to stand on: a quay is higher than the sea beside it.</summary>
        public static bool OverWater(Vector3 feet)
        {
            if (WaterZone.TrySampleWater(feet, out float surface, out _)) return feet.y < surface + .02f || !Floor(feet);
            return feet.y > 0f && WaterZone.TrySampleWater(new Vector3(feet.x, 0f, feet.z), out _, out _) && !Floor(feet);
        }

        private static bool Floor(Vector3 feet)
        {
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * .5f, Vector3.down, Hits, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Hits[i].normal.y > .6f && Hits[i].point.y > -.1f && !NpcSmartNavigation.IsPerson(Hits[i].collider)) return true;
            return false;
        }

        private const float MaxDrop = 3.2f;

        /// <summary>Feet follow a kerb or a step under them. Nobody climbs higher than a step, but who walks off a quay or a wall comes down.</summary>
        public static void SettleOnGround(Transform self, float dt)
        {
            if (((Time.frameCount + self.GetInstanceID()) & 3) != 0) return;
            Vector3 p = self.position;
            float best = float.MaxValue, y = p.y;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * .72f, Vector3.down, Hits, .72f + MaxDrop, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Hits[i].distance < best && Hits[i].normal.y > .6f && !Hits[i].collider.transform.IsChildOf(self) && !NpcSmartNavigation.IsPerson(Hits[i].collider)) { best = Hits[i].distance; y = Hits[i].point.y; }
            float gap = y - p.y;
            if (best == float.MaxValue || gap > .45f || Mathf.Abs(gap) < .004f) return;
            bool drop = gap < -.32f;
            if (drop && y < -.1f) return;                                   // the bed of the sea is no place to land on
            p.y = Mathf.MoveTowards(p.y, y, (drop ? 18f : 6.4f) * dt);      // every fourth frame, so a quarter of this per second
            self.position = p;
        }

        /// <summary>Called when an actor waits legally (e.g. at a red crosswalk) so waiting never counts as a stall or plays a walk cycle.</summary>
        public static void NotifyWaiting(Transform self)
        {
            if (self == null) return;
            if (Tracks.TryGetValue(self.GetInstanceID(), out Track t))
            {
                Vector3 pos = self.position;
                t.Mark = pos;
                t.LastPos = pos;
                t.NextMark = Time.time + 1.4f;
                t.Velocity = Vector3.zero;
                t.LastShown = 0f;
                t.ShowingWalk = false;
            }
        }

        /// <summary>Zeros smoothed locomotion speed immediately when an actor stops or cannot advance.</summary>
        public static void ResetMotion(Transform self)
        {
            if (self == null) return;
            if (Tracks.TryGetValue(self.GetInstanceID(), out Track t))
            {
                t.LastPos = self.position;
                t.Velocity = Vector3.zero;
                t.LastShown = 0f;
                t.ShowingWalk = false;
            }
        }

        /// <summary>The speed the legs should show: what the body really covers, so nobody marches on the spot against a wall.</summary>
        public static float ShownSpeed(Transform self, float wanted, float dt)
        {
            if (self == null || dt <= 0f || wanted <= .01f) return 0f;
            float now = Time.time;
            int id = self.GetInstanceID();
            if (!Tracks.TryGetValue(id, out Track t))
            {
                if (Tracks.Count > 400) Forget(now);
                Vector3 pos = self.position;
                Tracks[id] = t = new Track { Self = self, Goal = pos, Mark = pos, LastPos = pos, NextMark = now + 1.4f, LastCall = now, LastShown = now };
                return 0f;
            }
            float sampleDt = dt;
            if (t.LastShown > 0f)
            {
                float elapsed = now - t.LastShown;
                if (elapsed >= .6f)
                {
                    t.LastPos = self.position;
                    t.Velocity = Vector3.zero;
                    t.LastShown = now;
                    t.LastCall = now;
                    t.ShowingWalk = false;
                    return 0f;
                }
                if (elapsed > sampleDt) sampleDt = elapsed;
            }
            t.LastShown = now;
            t.LastCall = now;
            Vector3 v = Flat(self.position - t.LastPos) / sampleDt;
            t.LastPos = self.position;
            if (v.sqrMagnitude > 64f) v = Vector3.zero;                    // moved by something else
            float tau = v.sqrMagnitude < .01f ? .08f : .22f;
            if (t.Velocity == Vector3.zero) t.Velocity = v;
            else t.Velocity = Vector3.Lerp(t.Velocity, v, 1f - Mathf.Exp(-sampleDt / tau)); // a vector: going to and fro adds up to nothing
            float real = t.Velocity.magnitude;
            float cut = t.ShowingWalk ? .11f : .18f;
            if (real < cut) { t.ShowingWalk = false; return 0f; }
            t.ShowingWalk = true;
            return Mathf.Min(wanted, real);
        }

        /// <summary>True when a body can walk straight from one place to the other.</summary>
        public static bool LineFree(Transform self, Vector3 from, Vector3 to, out float free)
        {
            Vector3 way = Flat(to - from);
            float length = way.magnitude;
            free = length;
            if (length < .05f) return true;
            way /= length;
            int n = Physics.SphereCastNonAlloc(from + Vector3.up * BodyCentre, BodyRadius, way, Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool clear = true;
            for (int i = 0; i < n; i++)
            {
                RaycastHit h = Hits[i];
                if (h.collider == null || h.normal.y > .62f || h.collider.transform.IsChildOf(self) || NpcSmartNavigation.IsPerson(h.collider)) continue;
                if (h.distance <= 0f && !NpcSmartNavigation.TouchBlocks(h.collider, from + Vector3.up * BodyCentre, way, BodyRadius, out _)) continue;
                clear = false;
                free = Mathf.Min(free, h.distance);
            }
            if (clear)
                for (float d = 1.5f; d < length + .74f; d += 1.5f)
                    if (OverWater(from + way * Mathf.Min(d, length))) { free = Mathf.Max(0f, d - 1.5f); return false; }
            return clear;
        }

        /// <summary>A free spot to stand on near a point, for people who ended up inside something.</summary>
        public static bool NearestFree(Vector3 at, float range, out Vector3 spot)
        {
            for (float r = Cell; r <= range; r += Cell)
            {
                int n = Mathf.CeilToInt(r * 6.283f / .9f);
                for (int i = 0; i < n; i++)
                {
                    float a = i * 6.283f / n;
                    Probe p = Look(at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), at.y);
                    if (!p.Free || p.Road) continue;
                    spot = new Vector3(at.x + Mathf.Cos(a) * r, p.Y, at.z + Mathf.Sin(a) * r);
                    return true;
                }
            }
            spot = at;
            return false;
        }

        /// <summary>A random place in the open, dry, level with <paramref name="around"/> and with no roof above. By the kerb of a street unless
        /// <paramref name="street"/> is false. For everything that has to turn up anywhere on the map: never in a house or a closed yard.</summary>
        public static bool OpenSpot(Transform self, Vector3 around, float min, float max, out Vector3 spot, int tries = 24, bool street = true)
        {
            // Asking for the street is cheap, looking at the ground is not: only the second kind counts as a try.
            for (int samples = tries * 8; samples > 0 && tries > 0; samples--)
            {
                float a = Random.value * 6.283f, r = Mathf.Lerp(min, max, Random.value);
                Vector3 at = around + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), toOpen = Flat(around - at).normalized;
                if (street)
                {
                    if (!NpcSmartNavigation.IsOnVehicleRoadway(at, out _, out _, 9f)) continue;                             // too far from any street
                    at = NpcSmartNavigation.SnapPointOffRoadwayToSidewalk(at);
                    if (NpcSmartNavigation.IsOnVehicleRoadway(at, out Vector3 fromRoad, out _, 9f)) toOpen = -fromRoad;
                }
                tries--;
                if (NpcSmartNavigation.IsInsideSportsCourt(at, 0.65f)) continue;
                Probe p = Look(at, around.y);
                if (!p.Free || p.Road) continue;
                at.x = Mathf.Round(at.x / Cell) * Cell; at.z = Mathf.Round(at.z / Cell) * Cell; at.y = p.Y;
                float back = Flat(at - around).magnitude;
                if (back < min * .7f || back > max * 1.2f) continue;
                if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.up, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue; // indoors
                if (!LineFree(self, at, at + toOpen * 3f, out float free) && free < 1.2f) continue;
                spot = at;
                return true;
            }
            spot = around;
            return false;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private static void Forget(float now)
        {
            var old = new List<int>();
            foreach (var pair in Tracks) if (pair.Value.Self == null || now - pair.Value.LastCall > 20f) old.Add(pair.Key);
            foreach (int k in old) Tracks.Remove(k);
        }

        // --- The ground --------------------------------------------------------------------

        private static long Key(Vector3 p, float y) => ((long)(Mathf.RoundToInt(p.x / Cell) + 32768) << 32) | ((long)(Mathf.RoundToInt(p.z / Cell) + 32768) << 8) | (uint)(Mathf.RoundToInt(y / 2.4f) + 64 & 255);

        private static void ForgetAround(Vector3 pos)
        {
            for (int x = -5; x <= 5; x++)
                for (int z = -5; z <= 5; z++) Probes.Remove(Key(pos + new Vector3(x * Cell, 0f, z * Cell), pos.y));
        }

        private static Probe Look(Vector3 at, float fromY)
        {
            at.x = Mathf.Round(at.x / Cell) * Cell; at.z = Mathf.Round(at.z / Cell) * Cell;
            long key = Key(at, fromY);
            if (Probes.TryGetValue(key, out Probe p) && Time.time < p.Until) return p;
            _probesLeft--;
            if (Probes.Count > 24000) Probes.Clear();
            p = new Probe { Y = fromY, Free = true, Until = Time.time + 45f };
            float near = float.MaxValue;
            int n = Physics.RaycastNonAlloc(new Vector3(at.x, fromY + 1.1f, at.z), Vector3.down, Hits, 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Hits[i].distance < near && Hits[i].normal.y > .6f && !NpcSmartNavigation.IsPerson(Hits[i].collider)) { near = Hits[i].distance; p.Y = Hits[i].point.y; }
            if (near == float.MaxValue || p.Y - fromY > ClimbUp || fromY - p.Y > ClimbDown) p.Free = false;
            if (p.Free)
            {
                n = Physics.OverlapSphereNonAlloc(new Vector3(at.x, p.Y + BodyCentre + .02f, at.z), BodyRadius + .04f, Touching, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n && p.Free; i++)
                {
                    if (NpcSmartNavigation.IsPerson(Touching[i])) continue;
                    p.Free = false;
                    if (Touching[i].attachedRigidbody != null) p.Until = Time.time + 4f;       // a car or a crate will not stay for ever
                }
            }
            if (p.Free && OverWater(new Vector3(at.x, p.Y, at.z))) p.Free = false;
            if (p.Free && NpcSmartNavigation.IsInsideSportsCourt(at, 0.25f)) p.Free = false;
            if (p.Free) p.Road = NpcSmartNavigation.IsOnVehicleRoadway(at, out _, out _, 0f);
            return Probes[key] = p;
        }

        // --- The search ----------------------------------------------------------------------

        private static void Ask(Track t)
        {
            if (t.Searching) return;
            t.Searching = true;
            Waiting.Add(t);
        }

        private static Vector3 CellAt(int c, float y) => new Vector3(_origin.x + (c % Side - Half) * Cell, y, _origin.z + (c / Side - Half) * Cell);

        private static float Left(int c)
        {
            Vector3 p = CellAt(c, 0f);
            float dx = p.x - _job.Goal.x, dz = p.z - _job.Goal.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Works on the search once per frame, whoever asks first.</summary>
        private static void Pump()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            _probesLeft = ProbesPerFrame;
            if (_job != null && _job.Self == null) _job = null;
            while (_job == null && Waiting.Count > 0)
            {
                Track t = Waiting[0];
                Waiting.RemoveAt(0);
                if (t.Self == null || !t.Self.gameObject.activeInHierarchy) { t.Searching = false; continue; }
                Begin(t);
            }
            if (_job == null) return;
            for (int i = 0; i < StepsPerFrame && _probesLeft > 0; i++)
                if (Step()) { Finish(); return; }
        }

        private static void Begin(Track t)
        {
            _job = t;
            Vector3 p = t.Self.position;
            _origin = new Vector3(Mathf.Round(p.x / Cell) * Cell, p.y, Mathf.Round(p.z / Cell) * Cell);
            _stamp++; _steps = 0;
            Heap.Clear();
            int start = Half * Side + Half;
            Cost[start] = 0f; Height[start] = p.y; From[start] = -1; Seen[start] = _stamp;
            _best = start; _bestLeft = _startLeft = Left(start);
            Push(_startLeft, start);
        }

        private static bool Step()
        {
            if (Heap.Count == 0 || ++_steps > MaxSteps) return true;
            int c = Pop();
            if (Closed[c] == _stamp) return false;
            Closed[c] = _stamp;
            float left = Left(c);
            if (left < _bestLeft) { _bestLeft = left; _best = c; }
            if (left < Cell * .8f || _startLeft - left > 16f) { _best = c; return true; }      // there, or far enough past the obstacle
            int cx = c % Side, cz = c / Side;
            for (int k = 0; k < 8; k++)
            {
                int dx = k < 4 ? (k == 0 ? 1 : k == 1 ? -1 : 0) : (k & 1) == 0 ? 1 : -1, dz = k < 4 ? (k == 2 ? 1 : k == 3 ? -1 : 0) : k < 6 ? 1 : -1;
                int x = cx + dx, z = cz + dz;
                if (x < 0 || z < 0 || x >= Side || z >= Side) continue;
                int n = z * Side + x;
                if (Closed[n] == _stamp) continue;
                Probe p = Look(CellAt(n, 0f), Height[c]);
                if (!p.Free) continue;
                if (k >= 4 && (!Look(CellAt(cz * Side + x, 0f), Height[c]).Free || !Look(CellAt(z * Side + cx, 0f), Height[c]).Free)) continue; // no cutting corners
                float cost = Cost[c] + (k < 4 ? Cell : Cell * 1.414f) * (p.Road ? RoadCost : 1f);
                if (Seen[n] == _stamp && cost >= Cost[n]) continue;
                Seen[n] = _stamp; Cost[n] = cost; Height[n] = p.Y; From[n] = c;
                Push(cost + Left(n), n);
            }
            return false;
        }

        private static void Finish()
        {
            Track t = _job;
            _job = null;
            t.Searching = false;
            t.Path.Clear(); t.Next = 0; t.NextLook = 0f;
            if (Heap.Count == 0 && _steps < 30) { Free(t); return; }
            if (_startLeft - _bestLeft < .7f) { t.BlockedUntil = Time.time + 5f; return; }
            for (int c = _best; c >= 0; c = From[c]) t.Path.Add(CellAt(c, Height[c]));
            t.Path.Reverse();
            // Straighten the staircase, but keep a way that goes round a road off the road.
            var turns = new List<Vector3>(12);
            int at = 0;
            while (at < t.Path.Count - 1)
            {
                int far = at + 1;
                for (int step = 16; step >= 2; step /= 2)
                    while (far + step < t.Path.Count && Straight(t.Self, t.Path[at], t.Path[far + step])) far += step;
                turns.Add(t.Path[far]);
                at = far;
            }
            t.Path.Clear(); t.Path.AddRange(turns);
            if (t.Path.Count == 0) t.BlockedUntil = Time.time + 5f;
        }

        /// <summary>Somebody stands inside something, or in a gap with no way out. A step gets them free; a longer way only while nobody looks.</summary>
        private static void Free(Track t)
        {
            Vector3 pos = t.Self.position;
            t.BlockedUntil = Time.time + 5f;
            if (!NearestFree(pos, 6f, out Vector3 spot)) return;
            if (Flat(spot - pos).magnitude < 1.3f) { t.BlockedUntil = 0f; t.Path.Add(spot); return; }
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 seen = pos - cam.transform.position;
            if (seen.magnitude < 45f && Vector3.Dot(seen.normalized, cam.transform.forward) > .3f) return;
            Vector3 spotSeen = spot - cam.transform.position;
            if (spotSeen.magnitude < 45f && Vector3.Dot(spotSeen.normalized, cam.transform.forward) > .3f) return;
            t.Self.position = spot;
            t.BlockedUntil = 0f; t.LastPos = t.Mark = spot; t.Velocity = Vector3.zero;
        }

        private static bool Straight(Transform self, Vector3 a, Vector3 b)
        {
            if (Mathf.Abs(a.y - b.y) > .3f || !LineFree(self, a, b, out _)) return false;
            if (NpcSmartNavigation.IsOnVehicleRoadway(a, out _, out _, 0f) || NpcSmartNavigation.IsOnVehicleRoadway(b, out _, out _, 0f)) return true;
            for (float k = .25f; k < .9f; k += .25f) if (NpcSmartNavigation.IsOnVehicleRoadway(Vector3.Lerp(a, b, k), out _, out _, 0f)) return false;
            return true;
        }

        private static void Push(float f, int cell)
        {
            Heap.Add((f, cell));
            int i = Heap.Count - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (Heap[up].f <= Heap[i].f) break;
                (Heap[up], Heap[i]) = (Heap[i], Heap[up]);
                i = up;
            }
        }

        private static int Pop()
        {
            int cell = Heap[0].cell, last = Heap.Count - 1;
            Heap[0] = Heap[last]; Heap.RemoveAt(last);
            for (int i = 0; ;)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < Heap.Count && Heap[l].f < Heap[m].f) m = l;
                if (r < Heap.Count && Heap[r].f < Heap[m].f) m = r;
                if (m == i) break;
                (Heap[m], Heap[i]) = (Heap[i], Heap[m]);
                i = m;
            }
            return cell;
        }
    }
}
