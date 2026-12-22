using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Diving
{
    /// <summary>Small mesh builder for sea-floor scenery: vertex colours plus a sway weight and phase in uv.</summary>
    internal sealed class DiveMesh
    {
        private readonly List<Vector3> _p = new List<Vector3>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _t = new List<int>();
        public Matrix4x4 At = Matrix4x4.identity;
        public float Phase;
        public int Count => _p.Count;

        public int V(Vector3 p, Color c, float sway = 0f) { _p.Add(At.MultiplyPoint3x4(p)); _c.Add(c.linear); _uv.Add(new Vector2(sway, Phase)); return _p.Count - 1; }
        public void T(int a, int b, int c) { _t.Add(a); _t.Add(b); _t.Add(c); }
        public void Q(int a, int b, int c, int d) { T(a, b, c); T(c, d, a); }

        /// <summary>Tapered tube through the points; radius and sway go from start to end.</summary>
        public void Branch(IList<Vector3> path, float r0, float r1, Color c0, Color c1, int sides = 5, float sway = 0f)
        {
            int start = Count;
            for (int i = 0; i < path.Count; i++)
            {
                float k = i / (float)(path.Count - 1);
                Vector3 axis = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized, v = Vector3.Cross(axis, u);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    V(path[i] + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * Mathf.Lerp(r0, r1, k), Color.Lerp(c0, c1, k), sway * k * k);
                }
                if (i == 0) continue;
                for (int j = 0; j < sides; j++)
                {
                    int n = (j + 1) % sides, a = start + (i - 1) * sides, b = start + i * sides;
                    Q(a + j, a + n, b + n, b + j);
                }
            }
            int tip = V(path[path.Count - 1], c1, sway), last = start + (path.Count - 1) * sides;
            for (int j = 0; j < sides; j++) T(last + j, last + (j + 1) % sides, tip);
        }

        /// <summary>Lumpy ellipsoid; <paramref name="rough"/> pushes the surface in and out.</summary>
        public void Blob(Vector3 centre, Vector3 radius, Color top, Color low, float rough, int seed, int rings = 7, int sides = 10)
        {
            int start = Count;
            for (int i = 0; i <= rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    float v = i * Mathf.PI / rings, a = j * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(v) * Mathf.Cos(a), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(a));
                    float bump = 1f + rough * (Mathf.PerlinNoise(d.x * 1.7f + seed * 3.7f, d.z * 1.7f + d.y * 1.3f + seed) * 2f - 1f) + rough * .5f * (Mathf.PerlinNoise(d.x * 4.1f + seed, d.y * 4.3f + d.z * 2.9f) * 2f - 1f);
                    V(centre + Vector3.Scale(d, radius) * bump, Color.Lerp(low, top, d.y * .5f + .5f));
                }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < sides; j++)
                {
                    int n = (j + 1) % sides, a = start + i * sides, b = a + sides;
                    Q(a + j, a + n, b + n, b + j);
                }
        }

        /// <summary>Surface of revolution around local Y (jars, tubes, shells).</summary>
        public void Lathe(IList<Vector2> profile, Color c, int sides = 10, Color? end = null)
        {
            int start = Count;
            for (int i = 0; i < profile.Count; i++)
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2f / sides;
                    V(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x), Color.Lerp(c, end ?? c, i / (float)(profile.Count - 1)));
                }
            for (int i = 0; i < profile.Count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int n = (j + 1) % sides, a = start + i * sides, b = a + sides;
                    Q(a + j, b + j, b + n, a + n);
                }
        }

        public void Box(Vector3 centre, Vector3 size, Color c)
        {
            Vector3 h = size * .5f;
            foreach (int axis in new[] { 0, 1, 2 })
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 n = Vector3.zero, u = Vector3.zero, v = Vector3.zero;
                    n[axis] = h[axis] * s; u[(axis + 1) % 3] = h[(axis + 1) % 3] * s; v[(axis + 2) % 3] = h[(axis + 2) % 3];
                    Q(V(centre + n - u - v, c), V(centre + n + u - v, c), V(centre + n + u + v, c), V(centre + n - u + v, c));
                }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name, indexFormat = _p.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(_p); m.SetColors(_c); m.SetUVs(0, _uv); m.SetTriangles(_t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
