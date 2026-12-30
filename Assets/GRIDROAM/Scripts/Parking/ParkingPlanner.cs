using System;
using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.Parking
{
    /// <summary>Pose of the rear axle: x, z in metres, heading in radians (0 = +z). Reverse tells how this point is reached.</summary>
    public struct PathPoint { public float X, Z, H; public bool Reverse; }

    /// <summary>
    /// Finds a drivable path from the car to a parking pose with a bicycle model and full stops for direction changes (hybrid A*).
    /// The search runs from the bay outwards, so the parked end of the path is exact and small errors sit at the start,
    /// where the path follower removes them.
    /// </summary>
    public sealed class ParkingPlanner
    {
        private const float Cell = .45f, Step = .7f;
        private const int Heads = 48;
        private sealed class Node { public float X, Z, H, G, F; public bool Reverse; public int Steer; public Node From; public bool Closed; }

        private readonly float _radius; private readonly Func<float, float, float, bool> _free; private readonly Func<float, float, float, float> _penalty;
        private readonly Dictionary<long, Node> _seen = new Dictionary<long, Node>();
        private readonly SortedSet<(float f, int n)> _open = new SortedSet<(float, int)>();
        private readonly List<Node> _nodes = new List<Node>();
        private readonly PathPoint _start; private readonly float _bound;
        public bool Done { get; private set; }
        public List<PathPoint> Path { get; private set; }
        public int Expanded { get; private set; }

        /// <param name="radius">Turning radius of the rear axle.</param>
        /// <param name="free">Whether the car body fits at rear axle x, z, heading.</param>
        public ParkingPlanner(PathPoint start, PathPoint goal, float radius, Func<float, float, float, bool> free, Func<float, float, float, float> penalty = null)
        {
            _start = start; _radius = radius; _free = free; _penalty = penalty;
            _bound = Mathf.Max(18f, 2.2f * new Vector2(start.X - goal.X, start.Z - goal.Z).magnitude);
            _goal = goal;
            Push(new Node { X = goal.X, Z = goal.Z, H = goal.H, Steer = 0 });
        }

        private readonly PathPoint _goal;
        private long Key(float x, float z, float h, bool rev) => ((long)Mathf.RoundToInt((x - _goal.X) / Cell) + 500) * 4000000L + ((long)Mathf.RoundToInt((z - _goal.Z) / Cell) + 500) * 200L + ((Mathf.RoundToInt(h / (Mathf.PI * 2f) * Heads) % Heads + Heads) % Heads) * 2 + (rev ? 1 : 0);
        private float Guess(Node n) { float d = Mathf.Sqrt((n.X - _start.X) * (n.X - _start.X) + (n.Z - _start.Z) * (n.Z - _start.Z)); return Mathf.Max(d, Mathf.Abs(Wrap(n.H - _start.H)) * _radius) * 1.15f; }
        private static float Wrap(float a) { while (a > Mathf.PI) a -= Mathf.PI * 2f; while (a < -Mathf.PI) a += Mathf.PI * 2f; return a; }

        private void Push(Node n)
        {
            long k = Key(n.X, n.Z, n.H, n.Reverse);
            if (_seen.TryGetValue(k, out Node old) && old.G <= n.G) return;
            _seen[k] = n; n.F = n.G + Guess(n);
            _nodes.Add(n); _open.Add((n.F, _nodes.Count - 1));
        }

        /// <summary>Works on a limited number of nodes, so it can be spread over frames.</summary>
        public bool Work(int budget, int limit = 60000)
        {
            while (!Done && budget-- > 0)
            {
                if (_open.Count == 0 || Expanded > limit) { Done = true; Path = _rough; break; }
                (float f, int n) top = _open.Min; _open.Remove(top);
                Node at = _nodes[top.n];
                if (at.Closed || _seen[Key(at.X, at.Z, at.H, at.Reverse)] != at) continue;
                at.Closed = true; Expanded++;
                float dx = at.X - _start.X, dz = at.Z - _start.Z;
                if (dx * dx + dz * dz < .16f && Mathf.Abs(Wrap(at.H - _start.H)) < .14f && Build(at)) break;
                // Travel is undone backwards: a move that ends here driving forwards came from behind.
                for (int gear = 0; gear < 2; gear++)
                    for (int s = -2; s <= 2; s++)
                    {
                        bool rev = gear == 1; float len = rev ? Step : -Step, k = s * .5f / _radius, x = at.X, z = at.Z, h = at.H; bool ok = true; float extra = 0f;
                        for (int i = 0; i < 4 && ok; i++) { float dh = len * .25f * k; x += Mathf.Sin(h + dh * .5f) * len * .25f; z += Mathf.Cos(h + dh * .5f) * len * .25f; h += dh; ok = _free(x, z, h); if (ok && _penalty != null) extra += _penalty(x, z, h); }
                        if (!ok || Mathf.Abs(x - _goal.X) > _bound || Mathf.Abs(z - _goal.Z) > _bound) continue;
                        float cost = Step * (rev ? 1.25f : 1f) + Mathf.Abs(s) * .03f + Mathf.Abs(s - at.Steer) * .05f + (at.From != null && at.Reverse != rev ? 3.2f : 0f) + extra;
                        Push(new Node { X = x, Z = z, H = h, Reverse = rev, Steer = s, From = at, G = at.G + cost });
                    }
            }
            return Done;
        }

        private List<PathPoint> _rough; private int _tries;
        private struct Move { public float K, L; public bool Reverse; }

        private static void Drive(ref float x, ref float z, ref float h, Move m, List<PathPoint> write)
        {
            float len = m.Reverse ? -m.L : m.L;
            for (int i = 0; i < 4; i++) { write?.Add(new PathPoint { X = x, Z = z, H = h, Reverse = m.Reverse }); float dh = len * .25f * m.K; x += Mathf.Sin(h + dh * .5f) * len * .25f; z += Mathf.Cos(h + dh * .5f) * len * .25f; h += dh; }
        }

        /// <summary>
        /// Writes the path. The search meets the car only within a tolerance, so curvature and length of the first moves are corrected
        /// (least change, within the steering limit) until they lead from the car's exact pose onto the rest of the path.
        /// False when no such correction exists or it would touch something.
        /// </summary>
        private bool Build(Node n)
        {
            var moves = new List<Move>(); var at = new List<Node> { n };
            for (Node a = n; a.From != null; a = a.From) { moves.Add(new Move { K = a.Steer * .5f / _radius, L = Step, Reverse = a.Reverse }); at.Add(a.From); }
            int count = Mathf.Min(moves.Count, 14); Node join = at[count]; Move[] m = moves.GetRange(0, count).ToArray(); float limit = 1.06f / _radius, ex = 9f, ez = 9f, eh = 9f;
            void End(out float x, out float z, out float h) { x = _start.X; z = _start.Z; h = _start.H; foreach (Move q in m) Drive(ref x, ref z, ref h, q, null); }
            var j = new float[3, count * 2]; var w = new float[count * 2]; bool Good() => Mathf.Abs(ex) < .008f && Mathf.Abs(ez) < .008f && Mathf.Abs(eh) < .006f;
            for (int pass = 0; pass < 25 && count > 0; pass++)
            {
                End(out float x, out float z, out float h); ex = join.X - x; ez = join.Z - z; eh = Wrap(join.H - h); if (Good()) break;
                for (int i = 0; i < count; i++)
                    for (int part = 0; part < 2; part++)
                    {
                        Move keep = m[i]; float d = part == 0 ? .004f : .01f; if (part == 0) m[i].K += d; else m[i].L += d; End(out float x2, out float z2, out float h2); m[i] = keep; int c = i * 2 + part;
                        j[0, c] = (x2 - x) / d; j[1, c] = (z2 - z) / d; j[2, c] = Wrap(h2 - h) / d; w[c] = part == 0 ? .003f : .02f;
                    }
                // Least change: delta = W Jt (J W Jt)^-1 e; values that already sit at their limit and want to go further are left out, twice.
                var delta = new float[count * 2];
                for (int round = 0; round < 3; round++)
                {
                    var a = Matrix4x4.identity; for (int r = 0; r < 3; r++) for (int c = 0; c < 3; c++) { float sum = r == c ? 1e-7f : 0f; for (int i = 0; i < w.Length; i++) sum += j[r, i] * w[i] * j[c, i]; a[r, c] = sum; }
                    if (Mathf.Abs(a.determinant) < 1e-14f) break; Vector4 y = a.inverse * new Vector4(ex, ez, eh, 0f); bool again = false;
                    for (int i = 0; i < w.Length; i++) { delta[i] = w[i] * (j[0, i] * y.x + j[1, i] * y.y + j[2, i] * y.z); if (w[i] <= 0f) continue; Move q = m[i / 2]; float v = i % 2 == 0 ? q.K : q.L, lo = i % 2 == 0 ? -limit : .42f, hi = i % 2 == 0 ? limit : 1f; if (v >= hi - .0001f && delta[i] > 0f || v <= lo + .0001f && delta[i] < 0f) { w[i] = 0f; again = true; } }
                    if (!again) break;
                }
                for (int i = 0; i < count; i++) { m[i].K = Mathf.Clamp(m[i].K + delta[i * 2], -limit, limit); m[i].L = Mathf.Clamp(m[i].L + delta[i * 2 + 1], .42f, 1f); }
            }
            bool ok = Good(); var path = new List<PathPoint>(); float px = _start.X, pz = _start.Z, ph = _start.H;
            if (ok) { foreach (Move q in m) Drive(ref px, ref pz, ref ph, q, path); for (int i = 2; i < path.Count && ok; i++) ok = _free(path[i].X, path[i].Z, path[i].H); }
            if (!ok) { path.Clear(); px = n.X; pz = n.Z; ph = n.H; for (int i = 0; i < count; i++) Drive(ref px, ref pz, ref ph, moves[i], path); }
            px = join.X; pz = join.Z; ph = join.H; for (int i = count; i < moves.Count; i++) Drive(ref px, ref pz, ref ph, moves[i], path);
            Node last = at[at.Count - 1]; path.Add(new PathPoint { X = last.X, Z = last.Z, H = last.H, Reverse = path.Count > 0 && path[path.Count - 1].Reverse });
            if (ok) { Path = path; Done = true; return true; }
            if (_rough == null) _rough = path; if (++_tries > 80) { Path = _rough; Done = true; return true; }
            return false;
        }
        /// <summary>False when the path starts next to the car instead of at it.</summary>
        public bool Exact => Path != null && Path != _rough;
    }

    /// <summary>Steers a car along a planned path: pure pursuit of the rear axle, slow near cusps and the end.</summary>
    public sealed class PathFollower
    {
        private readonly List<PathPoint> _path; private readonly float _base;
        private int _at; private float _hold;
        public bool Finished { get; private set; }
        public float CrossError { get; private set; }
        public bool Reverse => _path[Mathf.Min(_at, _path.Count - 1)].Reverse;
        public float Left { get; private set; }
        public bool LastLeg => LegEnd(_at) >= _path.Count - 2;
        public void Finish() => Finished = true;
        public int Remaining => _path.Count - _at;
        public PathFollower(List<PathPoint> path, float wheelbase) { _path = path; _base = wheelbase; }

        private int LegEnd(int from) { int i = from; while (i + 1 < _path.Count && _path[i + 1].Reverse == _path[from].Reverse) i++; return i; }

        /// <summary>Returns wheel angle in degrees and the wanted signed speed in m/s.</summary>
        public void Tick(float x, float z, float h, float speed, float steerNow, float dt, out float steer, out float wanted)
        {
            steer = 0f; wanted = 0f;
            if (Finished) return;
            bool rev = _path[_at].Reverse; int end = LegEnd(_at);
            // The switch point belongs to both legs.
            int last = Mathf.Min(end + 1, _path.Count - 1);
            float best = float.MaxValue; int near = _at;
            for (int i = _at; i <= last && i < _at + 14; i++) { float dx = _path[i].X - x, dz = _path[i].Z - z, d = dx * dx + dz * dz; if (d < best) { best = d; near = i; } }
            _at = Mathf.Min(near, end);
            CrossError = Mathf.Sqrt(best);
            PathPoint stop = _path[last];
            float dir = rev ? -1f : 1f;
            // Distance left along the travel direction of the leg's end.
            float left = ((stop.X - x) * Mathf.Sin(stop.H) + (stop.Z - z) * Mathf.Cos(stop.H)) * dir;
            // Far from the end the projection says nothing on a curve: use the length of the remaining points.
            float length = (last - near) * .175f; if (length > 1.4f) left = length;
            Left = left;
            float look = .6f + Mathf.Abs(speed) * .35f; int aim = near; float run = 0f;
            while (aim < last && run < look) { run += Vector2.Distance(new Vector2(_path[aim].X, _path[aim].Z), new Vector2(_path[aim + 1].X, _path[aim + 1].Z)); aim++; }
            float tx = _path[aim].X, tz = _path[aim].Z;
            if (run < look) { tx += Mathf.Sin(stop.H) * dir * (look - run); tz += Mathf.Cos(stop.H) * dir * (look - run); }
            float lx = (tx - x) * Mathf.Cos(h) - (tz - z) * Mathf.Sin(h), lz = (tx - x) * Mathf.Sin(h) + (tz - z) * Mathf.Cos(h);
            steer = Mathf.Atan(2f * _base * lx / Mathf.Max(.2f, lx * lx + lz * lz)) * Mathf.Rad2Deg;
            if (left < .05f)
            {
                _hold += dt;
                if (Mathf.Abs(speed) < .06f && _hold > .35f) { _hold = 0f; if (last >= _path.Count - 1) Finished = true; else _at = last; }
                return;
            }
            _hold = 0f;
            wanted = dir * Mathf.Clamp(Mathf.Sqrt(2f * .45f * Mathf.Max(0f, left - .03f)), .22f, rev ? 1.1f : 1.6f);
            // Wheels need time to turn: wait at a standstill, slow down while rolling, so the drawn arc is the driven one.
            float lag = Mathf.Abs(Mathf.Clamp(steer, -34f, 34f) - steerNow);
            if (Mathf.Abs(speed) < .3f && lag > 6f) wanted = 0f; else if (lag > 4f) wanted *= Mathf.Clamp(1.15f - lag / 28f, .3f, 1f);
        }
    }
}
