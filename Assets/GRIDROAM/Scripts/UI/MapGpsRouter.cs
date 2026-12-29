using System.Collections.Generic;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.UI
{
    /// <summary>
    /// Lightweight road-network A* GPS router across Sultanbeyli &amp; Hamidiye Mahallesi.
    /// Produces crisp street-following breadcrumb routes for both the circular Minimap and Full-Screen Phone Map.
    /// </summary>
    public static class MapGpsRouter
    {
        private sealed class Node
        {
            public Vector2 Pos;
            public bool Main;
            public readonly List<int> Neighbors = new List<int>(6);
        }

        private static List<Node> _nodes;

        // Reusable scratch buffers for zero-GC runtime queries
        private static float[] _gScore;
        private static float[] _fScore;
        private static int[] _cameFrom;
        private static bool[] _closed;
        private static readonly List<int> OpenSet = new List<int>(64);
        private static readonly List<Vector3> ReverseScratch = new List<Vector3>(32);

        /// <summary>Every road of the island, cut where another one meets it. Built once for the phone and the radar.</summary>
        private static void EnsureGraph()
        {
            if (_nodes != null) return;
            var a = new List<Vector2>(320); var b = new List<Vector2>(320);
            void Road(float ax, float az, float bx, float bz) { a.Add(new Vector2(ax, az)); b.Add(new Vector2(bx, bz)); }
            foreach (IslandRoads.Road[] list in new[] { IslandRoads.Fixed, IslandRoads.West, IslandRoads.WestStreets })
                foreach (IslandRoads.Road r in list) Road(r.Ax, r.Az, r.Bx, r.Bz);
            OurWorldCartographicMap.EachIslandStreet(Road);

            var nodes = new List<Node>(900);
            _nodes = nodes;
            var at = new Dictionary<Vector2Int, int>(900);
            int NodeAt(Vector2 p)
            {
                // Ends that meet are written a few centimetres apart
                Vector2Int c = Vector2Int.RoundToInt(p);
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        if (at.TryGetValue(c + new Vector2Int(x, y), out int near) && (nodes[near].Pos - p).sqrMagnitude < 1f) return near;
                return at[c] = AddNode(p.x, p.y);
            }
            var cuts = new List<float>(16);
            for (int i = 0; i < a.Count; i++)
            {
                Vector2 d = b[i] - a[i];
                float l = d.magnitude;
                if (l < 1f) continue;
                d /= l;
                cuts.Clear(); cuts.Add(0f); cuts.Add(l);
                for (int j = 0; j < a.Count; j++)
                {
                    if (j == i) continue;
                    Vector2 e = b[j] - a[j], v = a[j] - a[i];
                    float m = e.magnitude;
                    if (m < 1f) continue;
                    e /= m;
                    float k = d.x * e.y - d.y * e.x;
                    if (Mathf.Abs(k) > .05f)
                    {
                        float t = (v.x * e.y - v.y * e.x) / k, u = (v.x * d.y - v.y * d.x) / k;
                        if (t > -.9f && t < l + .9f && u > -.9f && u < m + .9f) cuts.Add(Mathf.Clamp(t, 0f, l));
                    }
                    foreach (Vector2 p in new[] { a[j], b[j] })
                    {
                        float t = Vector2.Dot(p - a[i], d);
                        if (t > -.9f && t < l + .9f && Mathf.Abs((p.x - a[i].x) * d.y - (p.y - a[i].y) * d.x) < .9f) cuts.Add(Mathf.Clamp(t, 0f, l));
                    }
                }
                // Long stretches get points in between, so that the nearest point of the net is near.
                for (float t = 30f; t < l - 12f; t += 30f) cuts.Add(t);
                cuts.Sort();
                int last = -1;
                foreach (float t in cuts)
                {
                    int id = NodeAt(a[i] + d * t);
                    if (last >= 0) Connect(last, id);
                    last = id;
                }
            }

            // Only the net that hangs together counts.
            int count = nodes.Count, main = 0, most = 0;
            var part = new int[count];
            var todo = new Stack<int>();
            for (int i = 0, id = 1; i < count; i++)
            {
                if (part[i] != 0) continue;
                int size = 0;
                part[i] = id; todo.Push(i);
                while (todo.Count > 0) { size++; foreach (int n in nodes[todo.Pop()].Neighbors) if (part[n] == 0) { part[n] = id; todo.Push(n); } }
                if (size > most) { most = size; main = id; }
                id++;
            }
            for (int i = 0; i < count; i++) nodes[i].Main = part[i] == main;
            _gScore = new float[count];
            _fScore = new float[count];
            _cameFrom = new int[count];
            _closed = new bool[count];
        }

        private static int AddNode(float x, float z)
        {
            int idx = _nodes.Count;
            _nodes.Add(new Node { Pos = new Vector2(x, z) });
            return idx;
        }

        private static void Connect(int a, int b)
        {
            if (a == b) return;
            if (!_nodes[a].Neighbors.Contains(b)) _nodes[a].Neighbors.Add(b);
            if (!_nodes[b].Neighbors.Contains(a)) _nodes[b].Neighbors.Add(a);
        }

        /// <summary>
        /// Computes a street-following GPS polyline from <paramref name="from"/> to <paramref name="to"/>.
        /// For short distances (&lt; 42m) returns a direct 2-point segment.
        /// </summary>
        public static void ComputeRoute(Vector3 from, Vector3 to, List<Vector3> outPath)
        {
            Route(from, to, outPath, false);
        }

        // Project both stops onto connected streets. Keep the approach on the same
        // graph as the ride, including short trips where GPS normally draws a chord.
        public static bool TaxiRoute(Vector3 from, Vector3 to, List<Vector3> approach, List<Vector3> ride)
        {
            EnsureGraph();
            approach.Clear();
            ride.Clear();
            Vector3 Stop(Vector3 point)
            {
                Vector2 p = new Vector2(point.x, point.z), best = default;
                float distance = float.MaxValue;
                for (int i = 0; i < _nodes.Count; i++)
                {
                    if (!_nodes[i].Main) continue;
                    foreach (int j in _nodes[i].Neighbors)
                    {
                        if (j <= i) continue;
                        Vector2 a = _nodes[i].Pos, d = _nodes[j].Pos - a;
                        Vector2 q = a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
                        if ((p - q).sqrMagnitude >= distance) continue;
                        distance = (p - q).sqrMagnitude;
                        best = q;
                    }
                }
                return new Vector3(best.x, .2f, best.y);
            }

            Vector3 pickup = Stop(from), drop = Stop(to);
            if (Vector3.Distance(pickup, drop) < 8f) return false;
            Route(pickup, drop, ride, true);
            if (ride.Count < 2) return false;
            Vector3 heading = (ride[1] - pickup).normalized;
            Vector3 start = Stop(pickup - heading * 36f);
            if (Vector3.Distance(start, pickup) < 12f) start = Stop(pickup + heading * 36f);
            Route(start, pickup, approach, true);
            return approach.Count >= 2;
        }

        private static void Route(Vector3 from, Vector3 to, List<Vector3> outPath, bool taxi)
        {
            outPath.Clear();
            Vector2 a = new Vector2(from.x, from.z);
            Vector2 b = new Vector2(to.x, to.z);
            float directDist = Vector2.Distance(a, b);
            if (!taxi && directDist < 42f)
            {
                outPath.Add(from);
                outPath.Add(to);
                return;
            }

            EnsureGraph();
            int startIdx = FindNearestNode(a);
            int goalIdx = FindNearestNode(b);

            if (taxi)
            {
                // Split the two road edges temporarily, so A* chooses the correct
                // direction even when a stop is midway down a long block.
                int count = _nodes.Count;
                try
                {
                    startIdx = InsertStop(a);
                    goalIdx = InsertStop(b);
                    if (_gScore.Length < _nodes.Count)
                    {
                        _gScore = new float[count + 2];
                        _fScore = new float[count + 2];
                        _cameFrom = new int[count + 2];
                        _closed = new bool[count + 2];
                    }
                    Search(from, to, outPath, startIdx, goalIdx, true);
                }
                finally
                {
                    for (int i = _nodes.Count - 1; i >= count; i--)
                    {
                        foreach (int j in _nodes[i].Neighbors) _nodes[j].Neighbors.Remove(i);
                        _nodes.RemoveAt(i);
                    }
                }
                return;
            }
            Search(from, to, outPath, startIdx, goalIdx, false);
        }

        private static int InsertStop(Vector2 p)
        {
            int nearest = FindNearestNode(p);
            if ((_nodes[nearest].Pos - p).sqrMagnitude < .0001f) return nearest;
            int id = AddNode(p.x, p.y);
            _nodes[id].Main = true;
            for (int i = 0; i < id; i++)
            {
                if (!_nodes[i].Main) continue;
                Vector2 a = _nodes[i].Pos;
                for (int k = 0; k < _nodes[i].Neighbors.Count; k++)
                {
                    int j = _nodes[i].Neighbors[k];
                    if (j <= i || j >= id) continue;
                    Vector2 d = _nodes[j].Pos - a;
                    Vector2 q = a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
                    if ((q - p).sqrMagnitude > .0001f) continue;
                    Connect(i, id);
                    Connect(j, id);
                }
            }
            return id;
        }

        private static void Search(Vector3 from, Vector3 to, List<Vector3> outPath, int startIdx, int goalIdx, bool taxi)
        {
            if (startIdx < 0 || goalIdx < 0 || startIdx == goalIdx)
            {
                outPath.Add(from);
                outPath.Add(to);
                return;
            }

            int n = _nodes.Count;
            for (int i = 0; i < n; i++)
            {
                _gScore[i] = float.MaxValue;
                _fScore[i] = float.MaxValue;
                _cameFrom[i] = -1;
                _closed[i] = false;
            }

            OpenSet.Clear();
            _gScore[startIdx] = 0f;
            _fScore[startIdx] = Vector2.Distance(_nodes[startIdx].Pos, _nodes[goalIdx].Pos);
            OpenSet.Add(startIdx);

            bool found = false;
            while (OpenSet.Count > 0)
            {
                int bestOpenPos = 0;
                int current = OpenSet[0];
                float bestF = _fScore[current];
                for (int i = 1; i < OpenSet.Count; i++)
                {
                    int cand = OpenSet[i];
                    if (_fScore[cand] < bestF)
                    {
                        bestF = _fScore[cand];
                        current = cand;
                        bestOpenPos = i;
                    }
                }

                if (current == goalIdx)
                {
                    found = true;
                    break;
                }

                OpenSet.RemoveAt(bestOpenPos);
                _closed[current] = true;

                List<int> neighbors = _nodes[current].Neighbors;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    int nb = neighbors[i];
                    if (_closed[nb]) continue;

                    float tentativeG = _gScore[current] + Vector2.Distance(_nodes[current].Pos, _nodes[nb].Pos);
                    if (tentativeG < _gScore[nb])
                    {
                        _cameFrom[nb] = current;
                        _gScore[nb] = tentativeG;
                        _fScore[nb] = tentativeG + Vector2.Distance(_nodes[nb].Pos, _nodes[goalIdx].Pos);
                        if (!OpenSet.Contains(nb)) OpenSet.Add(nb);
                    }
                }
            }

            if (!found)
            {
                if (taxi) return;
                outPath.Add(from);
                outPath.Add(to);
                return;
            }

            ReverseScratch.Clear();
            int cur = goalIdx;
            while (cur >= 0)
            {
                Vector2 p = _nodes[cur].Pos;
                ReverseScratch.Add(new Vector3(p.x, 0.2f, p.y));
                cur = _cameFrom[cur];
            }

            if (taxi)
            {
                for (int i = ReverseScratch.Count - 1; i >= 0; i--)
                    outPath.Add(ReverseScratch[i]);
                return;
            }
            outPath.Add(from);
            Vector2 a = new Vector2(from.x, from.z), b = new Vector2(to.x, to.z);
            // Skip first node if player is already right next to it or backtracking behind start->node1
            int firstIdx = ReverseScratch.Count - 1;
            if (firstIdx >= 1)
            {
                Vector2 p0 = new Vector2(ReverseScratch[firstIdx].x, ReverseScratch[firstIdx].z);
                Vector2 p1 = new Vector2(ReverseScratch[firstIdx - 1].x, ReverseScratch[firstIdx - 1].z);
                if (Vector2.Distance(a, p0) < 12f || Vector2.Dot(p0 - a, p1 - p0) < -10f)
                {
                    firstIdx--;
                }
            }

            int lastIdx = 0;
            if (ReverseScratch.Count >= 2)
            {
                Vector2 pn = new Vector2(ReverseScratch[0].x, ReverseScratch[0].z);
                Vector2 pm = new Vector2(ReverseScratch[1].x, ReverseScratch[1].z);
                if (Vector2.Distance(b, pn) < 12f || Vector2.Dot(b - pn, pn - pm) < -10f)
                {
                    lastIdx = 1;
                }
            }

            for (int i = firstIdx; i >= lastIdx; i--)
            {
                // Keep corners, discard redundant intermediate junctions on straight roads.
                if (i<firstIdx && i>lastIdx)
                {
                    var incoming = ReverseScratch[i]-ReverseScratch[i+1];
                    var outgoing = ReverseScratch[i-1]-ReverseScratch[i];
                    if (Vector3.Dot(incoming.normalized,outgoing.normalized)>.9999f) continue;
                }
                outPath.Add(ReverseScratch[i]);
            }
            outPath.Add(to);
        }

        private static int FindNearestNode(Vector2 pos)
        {
            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (!_nodes[i].Main) continue;
                float sq = (_nodes[i].Pos - pos).sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }
            return best;
        }
    }
}
