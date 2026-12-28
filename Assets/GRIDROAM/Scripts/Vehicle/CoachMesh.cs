using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace OurWorld.Vehicle
{
    // A patch is sampled in metres. Independent seams keep shut lines and machined edges sharp.
    internal sealed partial class CoachMesh
    {
        internal enum Finish { Paint, Glass, Head, Tail, Rim, Trim, Red = 13, Blue = 14, Reverse = 15 }
        const int Paint = 0, Glass = 1, Head = 2, Tail = 3, Rim = 4, Black = 5, Rubber = 6, Steel = 7,
            Alloy = 8, Brake = 9, Leather = 10, Carbon = 11, Gold = 12, Red = 13, Blue = 14, Reverse = 15,
            Graphite = 16, Amber = 17, TrimBlue = 18, White = 19;
        static readonly (uint rgb, float metal, float gloss, float ao)[] Palette = {
            (0xffffff,1,1,1),(0xffffff,1,1,1),(0xffffff,1,1,1),(0xffffff,1,1,1),(0xffffff,1,1,1),
            (0x11151b,.18f,.41f,.57f),(0x26272a,.02f,.31f,.88f),(0x898f99,.83f,.54f,.88f),
            (0xdfe3e6,.88f,.86f,1),(0xd5321b,.4f,.65f,1),(0x372e2c,.04f,.39f,.83f),
            (0x303338,.42f,.75f,.85f),(0xe69c33,.72f,.72f,1),(0xffffff,1,1,1),(0xffffff,1,1,1),
            (0xffffff,1,1,1),(0x42474e,.65f,.6f,.8f),(0xf6972c,.15f,.72f,1),(0x114ca3,.4f,.78f,1),(0xe4e6e8,.2f,.64f,1)
        };
        readonly List<Vector3> v = new(), normals = new();
        readonly List<Color32> color = new();
        readonly List<Vector4> spec = new();
        readonly List<int> tris = new();
        readonly int lod;
        readonly bool near;
        readonly int round;
        readonly Vector3 pivot;
        readonly Dictionary<Finish, CoachMesh> layers;
        const float Tau = 2 * PI;
        static Vector3 P(float x, float y, float z) => new(x, y, z);
        static readonly Vector3 X = Vector3.right, Y = Vector3.up, Z = Vector3.forward;
        internal CoachMesh(int level, Vector3 origin, Dictionary<Finish, CoachMesh> group = null)
        {
            lod = level; near = lod == 0; round = near ? 12 : lod == 1 ? 8 : 5; pivot = origin;
            layers = group ?? new();
        }

        internal IEnumerable<(Finish finish, Mesh mesh)> Bake(string key)
        {
            foreach (var pair in layers)
            {
                var b = pair.Value;
                var m = new Mesh { name = key + " " + pair.Key };
                if (b.v.Count > 65534) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(b.v); m.SetNormals(b.normals); m.SetColors(b.color); m.SetUVs(0, b.spec);
                m.SetTriangles(b.tris, 0);
                yield return (pair.Key, m);
            }
        }

        void Patch(int mat, int u, int w, Func<float, float, Vector3> point, Func<float, float, Vector3> outward)
        {
            Finish f = mat <= 4 || mat >= 13 && mat <= 15 ? (Finish)mat : Finish.Trim;
            if (!layers.TryGetValue(f, out var b)) layers[f] = b = new CoachMesh(lod, pivot, layers);
            var p = Palette[mat];
            Color c = new Color32((byte)(p.rgb >> 16), (byte)(p.rgb >> 8), (byte)p.rgb, 255);
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
            c.a = p.ao;
            var data = new Vector4(p.metal, p.gloss, mat == Amber ? .32f : 0, mat == Carbon ? 1 : 0);
            int start = b.v.Count;
            for (int j = 0; j <= w; j++)
                for (int i = 0; i <= u; i++)
                {
                    float a = (float)i / u, h = (float)j / w;
                    b.v.Add(point(a, h) - pivot); b.color.Add(c); b.spec.Add(data);
                    b.normals.Add(outward(a, h).normalized);
                }
            for (int j = 0; j < w; j++)
                for (int i = 0; i < u; i++)
                {
                    int a = start + j * (u + 1) + i, d = a + u + 1;
                    Face(a, a + 1, d); Face(d, a + 1, d + 1);
                }
            void Face(int a, int h, int k)
            {
                var n = Vector3.Cross(b.v[h] - b.v[a], b.v[k] - b.v[a]);
                if (n.sqrMagnitude < 1e-18f) return;
                b.tris.Add(a);
                if (Vector3.Dot(n, b.normals[a] + b.normals[h] + b.normals[k]) < 0) (h, k) = (k, h);
                b.tris.Add(h); b.tris.Add(k);
            }
        }

        void Skin(int mat, int u, int w, Func<float, float, Vector3> point, Vector3 dir)
        {
            Vector3 Normal(float a, float h)
            {
                const float e = .002f;
                var n = Vector3.Cross(point(Min(a + e, 1), h) - point(Max(0, a - e), h),
                                    point(a, Min(h + e, 1)) - point(a, Max(0, h - e)));
                n *= 1000000f;
                if (n.sqrMagnitude < 1e-9f) return dir;
                return Vector3.Dot(n, dir) < 0 ? -n : n;
            }
            Patch(mat, u, w, point, Normal);
        }

        void Rod(int m, Vector3 a, Vector3 b, float r, int sides = 0, float end = -1)
        {
            Vector3 axis = (b - a).normalized;
            if (axis == Vector3.zero) return;
            var x = Vector3.Cross(axis, Abs(axis.y) < .9f ? Y : Z).normalized;
            var y = Vector3.Cross(axis, x);
            Vector3 N(float t) => Cos(Tau * t) * x + Sin(Tau * t) * y;
            int count = sides > 0 ? sides : round;
            if (end < 0) end = r;
            Patch(m, count, 1, (t, h) => Vector3.Lerp(a, b, h) + Lerp(r, end, h) * N(t), (t, h) => N(t));
            if (near || r > .04f)
            {
                Patch(m, count, 1, (t, h) => a + r * h * N(t), (t, h) => -axis);
                Patch(m, count, 1, (t, h) => b + end * h * N(t), (t, h) => axis);
            }
        }
        void Line(int m, float r, params Vector3[] points)
        {
            for (int i = 1; i < points.Length; i++) Rod(m, points[i - 1], points[i], r, near ? 7 : 4);
        }
        void Ball(int m, Vector3 center, Vector3 size, float tilt = 0, float box = .78f)
        {
            Quaternion rot = Quaternion.Euler(tilt, 0, 0);
            float PowS(float a, float k) => Sign(a) * Pow(Abs(a), k);
            Vector3 Shape(float a, float b, float k)
            {
                float h = PI * (b - .5f);
                return rot * P(PowS(Cos(Tau * a) * Cos(h), k) * (k == box ? size.x : 1 / size.x),
                             PowS(Sin(h), k) * (k == box ? size.y : 1 / size.y),
                             PowS(Sin(Tau * a) * Cos(h), k) * (k == box ? size.z : 1 / size.z));
            }
            Patch(m, near ? 16 : 8, near ? 8 : 4, (a, b) => center + Shape(a, b, box) * .5f, (a, b) => Shape(a, b, 2 - box));
        }
        static Vector3 Rad(float t) => P(0, Cos(t * Tau), Sin(t * Tau));
        void Ring(int m, Vector3 center, float radius, float width, float depth, int n)
        {
            Patch(m, n, near ? 10 : 5, (a, h) => center + Rad(a) * (radius + depth * Cos(Tau * h)) + X * (width * Sin(Tau * h)),
                (a, h) => Rad(a) * Cos(Tau * h) * width + X * Sin(Tau * h) * depth);
        }
    }
}
