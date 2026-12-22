using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.Agro
{
    /// <summary>Plant models for one 2 x 2 m cell, one per look and distance step.</summary>
    public static class AgroMeshes
    {
        private static readonly Dictionary<string, Mesh> Made = new Dictionary<string, Mesh>(), MadeFar = new Dictionary<string, Mesh>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetStatics() { Made.Clear(); MadeFar.Clear(); }

        private sealed class Pen
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Color> C = new List<Color>(); public readonly List<int> T = new List<int>(); public float Top = 1f; private readonly System.Random _r;
            public Pen(int seed) => _r = new System.Random(seed);
            public float R(float a, float b) => a + (float)_r.NextDouble() * (b - a);
            private void Vert(Vector3 p, Vector3 n, float part, float shade) { V.Add(p); N.Add(n); C.Add(new Color(Mathf.Clamp01(p.y / Top), part, shade, 1f)); }

            /// <summary>Flat strip through the given points; width tapers along it.</summary>
            public void Strip(Vector3[] line, float w0, float w1, Vector3 side, float part, float shade, float belly = 0f)
            {
                int b = V.Count; for (int i = 0; i < line.Length; i++)
                {
                    float t = i / (float)(line.Length - 1), w = Mathf.Lerp(w0, w1, t) + belly * Mathf.Sin(t * Mathf.PI); Vector3 along = (i + 1 < line.Length ? line[i + 1] - line[i] : line[i] - line[i - 1]).normalized, n = Vector3.Cross(along, side).normalized; if (n.y < 0f) n = -n;
                    Vert(line[i] - side * w, n, part, shade); Vert(line[i] + side * w, n, part, shade * .9f);
                    if (i > 0) { int k = b + i * 2; T.AddRange(new[] { k - 2, k, k - 1, k - 1, k, k + 1 }); }
                }
            }

            public void Leaf(Vector3 at, float yaw, float len, float rise, float droop, float w, float part = 0f, int seg = 3)
            {
                Vector3 d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, side = Quaternion.Euler(0f, yaw + 90f, 0f) * Vector3.forward; var p = new Vector3[seg + 1];
                for (int i = 0; i <= seg; i++) { float t = i / (float)seg; p[i] = at + d * (len * t) + Vector3.up * (rise * t - droop * t * t); }
                Strip(p, w * .35f, .004f, side, part, R(.45f, 1f), w);
            }

            public void Stem(Vector3 a, Vector3 b, float w, float part = 0f) { float y = R(0f, 180f); Vector3 s = Quaternion.Euler(0f, y, 0f) * Vector3.right; Strip(new[] { a, b }, w, w * .6f, s, part, R(.5f, .9f)); Strip(new[] { a, b }, w, w * .6f, Quaternion.Euler(0f, 90f, 0f) * s, part, R(.5f, .9f)); }

            /// <summary>Rounded solid from rings, optionally lumpy.</summary>
            public void Blob(Vector3 at, Vector3 r, int rings, int around, float part, float lump = 0f)
            {
                int b = V.Count; float s1 = R(0f, 9f), s2 = R(0f, 9f), shade = R(.55f, 1f);
                for (int i = 0; i <= rings; i++) for (int j = 0; j <= around; j++)
                {
                    float a = Mathf.PI * i / rings, u = 2f * Mathf.PI * j / around; var n = new Vector3(Mathf.Sin(a) * Mathf.Cos(u), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(u)); float k = 1f + lump * (Mathf.Sin(u * 3f + s1 + a * 2f) * .5f + Mathf.Sin(u * 5f + s2 - a * 3f) * .5f) * Mathf.Sin(a);
                    Vert(at + Vector3.Scale(n, r) * k, n, part, Mathf.Clamp01(shade * (.65f + .35f * n.y) + (lump > 0f ? R(-.12f, .12f) : 0f)));
                    if (i > 0 && j > 0) { int q = b + i * (around + 1) + j; T.AddRange(new[] { q, q - 1, q - around - 1, q - 1, q - around - 2, q - around - 1 }); }
                }
            }

            public Mesh Done(string name) { var m = new Mesh { name = name, indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(V); m.SetNormals(N); m.SetColors(C); m.SetTriangles(T, 0); m.RecalculateBounds(); m.UploadMeshData(true); return m; }
        }

        /// <summary>Full-grown height in metres.</summary>
        public static float Height(string look) => look == "corn" ? 2.2f : look == "sunflower" ? 1.75f : look == "tree" ? 3.6f : look == "bush" ? .85f : look == "vine" ? .4f : look == "low" ? .34f : look == "swath" ? .3f : 1f;

        public static Mesh Get(string look, bool far)
        {
            Dictionary<string, Mesh> made = far ? MadeFar : Made; if (made.TryGetValue(look, out Mesh m) && m != null) return m; var p = new Pen(look.Length * 97 + (far ? 5 : 0)) { Top = Height(look) }; float H = p.Top;
            switch (look)
            {
                case "corn": case "sunflower":
                    for (int i = 0; i < 6; i++)
                    {
                        var at = new Vector3((i % 3 - 1) * .68f + p.R(-.08f, .08f), 0f, (i / 3 - .5f) * 1f + p.R(-.12f, .12f)); float h = H * p.R(.88f, 1.04f); p.Stem(at, at + Vector3.up * h, .022f); int leaves = far ? 4 : look == "corn" ? 9 : 7; float yaw = p.R(0f, 360f);
                        for (int k = 0; k < leaves; k++) { float t = Mathf.Lerp(.12f, .86f, k / (float)leaves); p.Leaf(at + Vector3.up * h * t, yaw + k * (look == "corn" ? 175f : 137f), look == "corn" ? .72f * (1.1f - t * .5f) : .36f, look == "corn" ? .42f : .12f, look == "corn" ? .62f : .16f, look == "corn" ? .045f : .11f, 0f, far ? 2 : 4); }
                        if (look == "corn") { p.Blob(at + new Vector3(.06f, h * .52f, 0f), new Vector3(.045f, .15f, .045f), far ? 3 : 5, far ? 4 : 7, 1f); for (int k = 0; k < (far ? 2 : 6); k++) p.Leaf(at + Vector3.up * h * .98f, k * 61f, .16f, .22f, .06f, .008f, .5f, 2); }
                        else { Vector3 top = at + Vector3.up * h; p.Blob(top + Vector3.back * .04f, new Vector3(.12f, .12f, .035f), far ? 3 : 5, far ? 6 : 10, .5f); int petals = far ? 7 : 16; for (int k = 0; k < petals; k++) { float a = k * 360f / petals; Vector3 d = Quaternion.Euler(0f, 0f, a) * Vector3.up; p.Strip(new[] { top + d * .1f + Vector3.back * .05f, top + d * .23f + Vector3.back * .07f }, .032f, .006f, Vector3.Cross(d, Vector3.forward), 1f, p.R(.75f, 1f)); } }
                    }
                    break;
                case "tree":
                    p.Stem(Vector3.zero, new Vector3(.05f, 1.6f, 0f), .1f, .5f); p.Blob(new Vector3(0f, .6f, 0f), new Vector3(.12f, .95f, .12f), 4, 7, .5f); for (int k = 0; k < 4; k++) p.Stem(new Vector3(0f, 1.2f, 0f), new Vector3(Mathf.Sin(k * 1.6f) * .7f, 2.1f + k * .1f, Mathf.Cos(k * 1.6f) * .7f), .045f, .5f);
                    for (int k = 0; k < 7; k++) { float a = k * 1.05f; p.Blob(k == 6 ? new Vector3(0f, 2.9f, 0f) : new Vector3(Mathf.Sin(a) * .82f, 2.15f + p.R(0f, .5f), Mathf.Cos(a) * .82f), Vector3.one * p.R(.62f, .82f), far ? 5 : 9, far ? 7 : 13, 0f, .2f); }
                    for (int k = 0; k < (far ? 16 : 44); k++) { float a = p.R(0f, 6.28f), y = p.R(1.7f, 3.2f), r = Mathf.Lerp(1.45f, .8f, Mathf.InverseLerp(2.3f, 3.4f, y)); p.Blob(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), Vector3.one * .055f, 3, 5, 1f); }
                    break;
                case "bush":
                    for (int i = 0; i < 5; i++)
                    {
                        var at = i == 4 ? new Vector3(0f, 0f, 0f) : new Vector3((i % 2 - .5f) * 1.1f, 0f, (i / 2 - .5f) * 1.1f); at += new Vector3(p.R(-.08f, .08f), 0f, p.R(-.08f, .08f)); float h = H * p.R(.8f, 1f); p.Stem(at, at + Vector3.up * h * .9f, .016f);
                        for (int k = 0; k < (far ? 9 : 30); k++) { float t = p.R(.12f, 1f); p.Leaf(at + Vector3.up * h * t * .92f, k * 137.5f, p.R(.2f, .34f) * (1.25f - t * .6f), p.R(.02f, .16f), p.R(.08f, .22f), far ? .1f : .06f, 0f, 2); }
                        for (int k = 0; k < (far ? 3 : 8); k++) { float a = p.R(0f, 6.28f); p.Blob(at + new Vector3(Mathf.Sin(a) * .22f, h * p.R(.25f, .85f), Mathf.Cos(a) * .22f), Vector3.one * .045f, 3, 6, 1f); }
                    }
                    break;
                case "low":
                    for (int i = 0; i < 9; i++) { var at = new Vector3((i % 3 - 1) * .64f + p.R(-.05f, .05f), 0f, (i / 3 - 1) * .64f + p.R(-.05f, .05f)); for (int k = 0; k < (far ? 5 : 12); k++) p.Leaf(at + Vector3.up * .01f, k * 137.5f, p.R(.16f, .28f), p.R(.18f, .4f), p.R(.12f, .24f), .055f, 0f, far ? 2 : 3); if (!far) for (int k = 0; k < 3; k++) p.Blob(at + new Vector3(p.R(-.15f, .15f), .05f, p.R(-.15f, .15f)), new Vector3(.03f, .035f, .03f), 3, 5, 1f); }
                    break;
                case "vine":
                    for (int i = 0; i < (far ? 14 : 34); i++) { var at = new Vector3(p.R(-.92f, .92f), p.R(.08f, .22f), p.R(-.92f, .92f)); p.Leaf(at, p.R(0f, 360f), p.R(.24f, .36f), .1f, .16f, .15f, 0f, 2); }
                    for (int i = 0; i < 3; i++) p.Blob(new Vector3(-.55f + i * .55f, .15f, i == 1 ? -.45f : .35f), new Vector3(.21f, .16f, .21f), far ? 4 : 8, far ? 7 : 14, 1f);
                    break;
                case "swath": for (int i = 0; i < 40; i++) p.Leaf(new Vector3(p.R(-.35f, .35f), p.R(.02f, .22f), p.R(-1f, 1f)), p.R(0f, 360f), .4f, .04f, .06f, .014f, 0f, 2); break;
                default: // grain and grass
                    int n = far ? 6 : 9; for (int i = 0; i < n * n; i++)
                    {
                        var at = new Vector3((i % n + .5f) / n * 2f - 1f + p.R(-.07f, .07f), 0f, (i / n + .5f) / n * 2f - 1f + p.R(-.07f, .07f)); float h = H * p.R(.82f, 1.02f), yaw = p.R(0f, 360f), w = far ? .02f : .009f; Vector3 lean = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * p.R(.03f, .12f), top = at + lean + Vector3.up * h, side = Quaternion.Euler(0f, yaw + 90f, 0f) * Vector3.forward;
                        p.Strip(new[] { at, at + lean * .4f + Vector3.up * h * .55f, top }, w, w * .6f, side, 0f, p.R(.5f, 1f)); if (!far) { p.Leaf(at + Vector3.up * h * .3f, yaw + 40f, .22f, .16f, .12f, .012f, 0f, 2); p.Leaf(at + Vector3.up * h * .5f, yaw + 210f, .2f, .16f, .12f, .011f, 0f, 2); }
                        p.Strip(new[] { top, top + lean * .25f + Vector3.up * .07f, top + lean * .7f + Vector3.up * .1f }, w * 1.5f, w * .5f, side, .5f, p.R(.7f, 1f), w); if (!far) p.Strip(new[] { top, top + lean * .5f + Vector3.up * .1f }, w * 1.8f, w * .5f, Quaternion.Euler(0f, 90f, 0f) * side, .5f, p.R(.7f, 1f), w);
                    }
                    break;
            }
            return made[look] = p.Done("Crop_" + look + (far ? "_far" : ""));
        }
    }
}
