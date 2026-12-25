using System.Collections.Generic;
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

        private static void EnsureGraph()
        {
            if (_nodes != null) return;
            _nodes = new List<Node>(80);

            // Core Hamidiye road grid intersections (X x Z)
            float[] xs = { -148f, -85f, 0f, 99f };
            float[] zs = { -186f, -146f, -114f, -78f, 0f, 46f, 97f, 136f, 186f };
            int[,] grid = new int[xs.Length, zs.Length];

            for (int ix = 0; ix < xs.Length; ix++)
            {
                for (int iz = 0; iz < zs.Length; iz++)
                {
                    grid[ix, iz] = AddNode(xs[ix], zs[iz]);
                }
            }

            for (int ix = 0; ix < xs.Length; ix++)
            {
                for (int iz = 0; iz < zs.Length; iz++)
                {
                    if (ix + 1 < xs.Length) Connect(grid[ix, iz], grid[ix + 1, iz]);
                    if (iz + 1 < zs.Length) Connect(grid[ix, iz], grid[ix, iz + 1]);
                }
            }

            // Outer Sultanbeyli District Hubs & Connectors (exact KuzeyyakaDistrictsBuilder road layout)
            // 1. Mehmet Akif M5 Metro (North from Fatih Blv.)
            int nFatihNorth = AddNode(-6f, 186f);
            Connect(nFatihNorth, grid[1, 8]); // Seyyid Kutup & Havadis
            Connect(nFatihNorth, grid[2, 8]); // Center & Havadis
            int nMetro = AddNode(-6f, 266f);
            Connect(nFatihNorth, nMetro);

            // 2. Abdurrahmangazi Kent Meydanı (NE)
            int nCiftlik = AddNode(138f, 0f);
            Connect(nCiftlik, grid[3, 4]); // Abdülkadir Udeh & Selman
            int nCiftlikNorth = AddNode(138f, 46f);
            Connect(nCiftlik, nCiftlikNorth);
            Connect(nCiftlikNorth, grid[3, 5]);
            int nAbdurWest = AddNode(138f, 186f);
            Connect(nCiftlikNorth, nAbdurWest);
            Connect(nAbdurWest, grid[3, 8]);
            int nKentMeydani = AddNode(180f, 186f);
            Connect(nAbdurWest, nKentMeydani);

            // 3. Hasanpaşa Millet Parkı (NW)
            int nHasanpasa = AddNode(-185f, 186f);
            Connect(nHasanpasa, grid[0, 8]); // Eyyubi & Havadis

            // 4. Sultanbeyli Lake Pier (West)
            int nLakePier = AddNode(-164f, 0f);
            Connect(nLakePier, grid[0, 4]);

            // 5. Battalgazi Semt Pazarı (SW)
            int nBattalgazi = AddNode(-185f, -186f);
            Connect(nBattalgazi, grid[0, 0]); // Eyyubi & Kadife

            // 6. Mimar Sinan Kültür Parkı (South)
            int nMimarJunction = AddNode(-40f, -186f);
            Connect(nMimarJunction, grid[1, 0]);
            Connect(nMimarJunction, grid[2, 0]);
            int nMimarSinan = AddNode(-52f, -262f);
            int nKadifeCorner = AddNode(-40f, -200f), nUdehBend = AddNode(-51f, -217f); // round Kadife No. 14, not through it
            Connect(nMimarJunction, nKadifeCorner);
            Connect(nKadifeCorner, nUdehBend);
            Connect(nUdehBend, nMimarSinan);
            int nDefneWest = AddNode(-69f, -262f);
            Connect(nMimarSinan, nDefneWest);

            // 7. 4v4 Tactical Arena (SE)
            int nArena = AddNode(99f, -206f);
            Connect(nArena, grid[3, 0]);

            // 8. Turgut Reis & Aydos Castle (Far SE)
            int nDemokrasiWest = AddNode(146f, -148f);
            Connect(nDemokrasiWest, grid[3, 1]); // Abdülkadir Udeh & Zübeyde Hanım
            int nTurgutJunction = AddNode(214f, -148f);
            Connect(nDemokrasiWest, nTurgutJunction);
            int nTurgutNorth = AddNode(214f, -42f);
            Connect(nTurgutJunction, nTurgutNorth);
            Connect(nTurgutNorth, nCiftlik);
            int nAydosCastle = AddNode(238f, -142f);
            Connect(nTurgutJunction, nAydosCastle);

            // Join both shores to the actual ring roads, keeping the lake out of the route.
            var junctions = AddIstanbulRoads();
            int west = junctions[new Vector2(-350,0)];
            int northWest = AddNode(-350,340), southWest = AddNode(-350,-340);
            int northExit = AddNode(-6,340), southExit = AddNode(-69,-340);
            Connect(west,northWest); Connect(northWest,northExit); Connect(northExit,nMetro);
            Connect(west,southWest); Connect(southWest,southExit); Connect(southExit,nDefneWest);

            int count = _nodes.Count;
            _gScore = new float[count];
            _fScore = new float[count];
            _cameFrom = new int[count];
            _closed = new bool[count];
        }

        // These streets are axis-aligned. Split at every junction, then join
        // consecutive points in road order. Build once for the phone and radar.
        private static Dictionary<Vector2,int> AddIstanbulRoads()
        {
            var nodes = new Dictionary<Vector2,int>();
            var roads = OurWorldCartographicMap.IstanbulRoads;
            var points = new List<float>();
            foreach (var road in roads)
            {
                bool vertical = road.ax == road.bx;
                float fixedAxis = vertical ? road.ax : road.az;
                float a = vertical ? road.az : road.ax;
                float b = vertical ? road.bz : road.bx;
                points.Clear();
                points.Add(a);
                points.Add(b);
                foreach (var cross in roads)
                {
                    if ((cross.ax == cross.bx) == vertical) continue;
                    float cut = vertical ? cross.az : cross.ax;
                    float c = vertical ? cross.ax : cross.az;
                    float d = vertical ? cross.bx : cross.bz;
                    if (cut >= Mathf.Min(a,b) && cut <= Mathf.Max(a,b) &&
                        fixedAxis >= Mathf.Min(c,d) && fixedAxis <= Mathf.Max(c,d)) points.Add(cut);
                }
                points.Sort();
                int previous = -1;
                foreach(float t in points)
                {
                    Vector2 p = vertical ? new Vector2(fixedAxis,t) : new Vector2(t,fixedAxis);
                    if (!nodes.TryGetValue(p,out int id)) nodes.Add(p,id=AddNode(p.x,p.y));
                    if (previous>=0) Connect(previous,id);
                    previous=id;
                }
            }
            return nodes;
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
            outPath.Clear();
            Vector2 a = new Vector2(from.x, from.z);
            Vector2 b = new Vector2(to.x, to.z);
            float directDist = Vector2.Distance(a, b);
            if (directDist < 42f)
            {
                outPath.Add(from);
                outPath.Add(to);
                return;
            }

            EnsureGraph();
            int startIdx = FindNearestNode(a);
            int goalIdx = FindNearestNode(b);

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

            outPath.Add(from);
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
