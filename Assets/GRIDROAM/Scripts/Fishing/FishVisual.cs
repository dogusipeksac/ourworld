using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Fishing
{
    /// <summary>Builds each species' body from its data entry (shape, colours, pattern) and animates it.</summary>
    public sealed class FishVisual : MonoBehaviour
    {
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        private static readonly int SwimId = Shader.PropertyToID("_Swim"), WaterId = Shader.PropertyToID("_WaterY"), FadeId = Shader.PropertyToID("_Fade"), VerticalId = Shader.PropertyToID("_Vertical");
        private static Material _material;

        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;
        private float _phase, _bend;
        private bool _gold;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Meshes.Clear(); _material = null; }

        public static FishVisual Create(Transform parent)
        {
            var go = new GameObject("Fish");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<FishVisual>();
            v._filter = go.AddComponent<MeshFilter>();
            v._renderer = go.AddComponent<MeshRenderer>();
            v._renderer.shadowCastingMode = ShadowCastingMode.Off;
            v._renderer.receiveShadows = false;
            if (_material == null)
            {
                Shader sh = Resources.Load<Shader>("Fishing/FishBody") ?? Shader.Find("Universal Render Pipeline/Lit");
                _material = new Material(sh) { name = "FishBody" };
            }
            v._renderer.sharedMaterial = _material;
            v._block = new MaterialPropertyBlock();
            return v;
        }

        public void Show(FishSpeciesDef species, float lengthCm, bool golden)
        {
            _filter.sharedMesh = MeshFor(species);
            _block.SetFloat(VerticalId, 0f);
            transform.localScale = Vector3.one * (lengthCm * .01f);
            _gold = golden;
            _phase = Random.value * 6f;
            gameObject.SetActive(true);
        }

        public void SetMaterial(Material m) => _renderer.sharedMaterial = m;

        /// <summary>A body that is not a fish of the catalogue (one unit long).</summary>
        /// <param name="flat">Lies flat, so the body waves up and down instead of sideways.</param>
        public void ShowMesh(Mesh mesh, float lengthCm, bool flat = false)
        {
            _block.SetFloat(VerticalId, flat ? 1f : 0f);
            _phase = Random.value * 6f;
            _filter.sharedMesh = mesh;
            transform.localScale = Vector3.one * (lengthCm * .01f);
            _gold = false;
            gameObject.SetActive(true);
        }

        /// <param name="effort">0 idle .. 1 sprinting.</param>
        public void Animate(float effort, float bend, float waterY, float fade, float dt)
        {
            _phase += dt * Mathf.Lerp(3.2f, 26f, effort);
            _bend = Mathf.Lerp(_bend, bend, 1f - Mathf.Exp(-6f * dt));
            bool visible = fade > .025f;
            if (_renderer.enabled != visible) _renderer.enabled = visible;
            if (!visible) return;
            _block.SetVector(SwimId, new Vector4(_phase, Mathf.Lerp(.05f, .13f, effort), _bend, _gold ? 1f : 0f));
            _block.SetFloat(WaterId, waterY);
            _block.SetFloat(FadeId, Mathf.Clamp01(fade));
            _renderer.SetPropertyBlock(_block);
        }

        // --- Mesh ---------------------------------------------------------------

        public static Mesh MeshFor(FishSpeciesDef s)
        {
            if (Meshes.TryGetValue(s.id, out Mesh m) && m != null) return m;
            return Meshes[s.id] = Build(s);
        }

        /// <summary>One unit long, nose at +Z, back up.</summary>
        public static Mesh Build(FishSpeciesDef s)
        {
            const int stations = 44, sides = 24;
            const float bodyEnd = .84f;
            var pts = new List<Vector3>(); var cols = new List<Color>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Color top = FishingCatalog.ParseColor(s.topColor), side = FishingCatalog.ParseColor(s.sideColor), belly = FishingCatalog.ParseColor(s.bellyColor), fin = FishingCatalog.ParseColor(s.finColor);

            int Add(Vector3 p, Color c) { pts.Add(p); cols.Add(c.linear); uvs.Add(new Vector2(Mathf.Clamp01(.5f - p.z), p.y)); return pts.Count - 1; }
            float Profile(float u)
            {
                float peak = Mathf.Lerp(.38f, .5f, s.snout);
                if (u < peak) return Mathf.Pow(Mathf.Sin(u / peak * Mathf.PI * .5f), Mathf.Lerp(.5f, 1.05f, s.snout));
                float k = (u - peak) / (1f - peak);
                return Mathf.Lerp(1f, .2f, Mathf.Pow(Mathf.SmoothStep(0f, 1f, k), s.barbels == 4 ? .75f : 1f));
            }
            float Height(float u) => Profile(u) * s.bodyHeight * .5f;
            float Width(float u) => Mathf.Pow(Profile(u), 1.15f) * s.bodyWidth * .5f * (1f - .35f * u);

            for (int i = 0; i <= stations; i++)
            {
                float u = i / (float)stations;
                float h = Mathf.Max(.002f, Height(u)), w = Mathf.Max(.002f, Width(u));
                float z = .5f - u * bodyEnd;
                for (int j = 0; j < sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    float up = Mathf.Cos(a);
                    // Flat-bellied, slightly humped cross-section.
                    var p = new Vector3(Mathf.Sin(a) * w, up > 0f ? up * h * 1.06f : up * h * .94f, z);
                    Color c = up > 0f ? Color.Lerp(side, top, Mathf.Pow(up, 1.3f)) : Color.Lerp(side, belly, Mathf.Pow(-up, .6f));
                    c = Pattern(s, c, top, u, up, i, j);
                    if (u < .2f) c = Color.Lerp(c, top, .22f * (up * .5f + .5f));          // head plate
                    if (Mathf.Abs(u - .215f + .035f * up * up) < .0115f && up > -.75f && up < .7f) c *= .68f;   // gill edge
                    Add(p, c);
                }
                if (i == 0) continue;
                int r0 = (i - 1) * sides, r1 = i * sides;
                for (int j = 0; j < sides; j++)
                {
                    int n = (j + 1) % sides;
                    tris.Add(r0 + j); tris.Add(r1 + j); tris.Add(r1 + n);
                    tris.Add(r1 + n); tris.Add(r0 + n); tris.Add(r0 + j);
                }
            }

            void Blade(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color root)
            {
                int k = Add(a, root); Add(b, fin); Add(c, fin); Add(d, root);
                tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 2); tris.Add(k + 3); tris.Add(k);
            }
            float ZAt(float u) => .5f - u * bodyEnd;
            void Dorsal(float u0, float u1, float tall)
            {
                const int n = 10;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(u0, u1, i / (float)n), b = Mathf.Lerp(u0, u1, (i + 1) / (float)n);
                    float ha = tall * Mathf.Sin(i * Mathf.PI / n), hb = tall * Mathf.Sin((i + 1) * Mathf.PI / n);
                    Blade(new Vector3(0, Height(a) * .95f, ZAt(a)), new Vector3(0, Height(a) + Mathf.Max(.004f, ha), ZAt(a) - .02f), new Vector3(0, Height(b) + Mathf.Max(.004f, hb), ZAt(b) - .02f), new Vector3(0, Height(b) * .95f, ZAt(b)), Color.Lerp(top, fin, .5f));
                }
            }
            float finSize = Mathf.Lerp(.05f, .085f, s.bodyHeight * 2f);
            switch (s.dorsal)
            {
                case "long": Dorsal(.32f, .74f, finSize); break;
                case "double": Dorsal(.32f, .5f, finSize * 1.15f); Dorsal(.56f, .74f, finSize * .8f); break;
                case "short": Dorsal(.45f, .6f, finSize * 1.2f); break;
                case "back": Dorsal(.72f, .88f, finSize * 1.3f); break;
            }
            // Anal fin, pelvic and pectoral pairs.
            Blade(new Vector3(0, -Height(.68f) * .9f, ZAt(.68f)), new Vector3(0, -Height(.68f) - finSize, ZAt(.74f)), new Vector3(0, -Height(.82f) - finSize * .3f, ZAt(.84f)), new Vector3(0, -Height(.82f) * .9f, ZAt(.82f)), side);
            if (s.barbels == 4) Blade(new Vector3(0, -Height(.55f) * .9f, ZAt(.55f)), new Vector3(0, -Height(.6f) - .035f, ZAt(.6f)), new Vector3(0, -Height(.94f) - .03f, ZAt(.94f)), new Vector3(0, -Height(.94f) * .8f, ZAt(.94f)), side);
            foreach (float x in new[] { -1f, 1f })
            {
                float w = Width(.25f), h = Height(.25f);
                Blade(new Vector3(x * w * .95f, -h * .25f, ZAt(.24f)), new Vector3(x * (w + finSize * .5f), -h * .2f, ZAt(.36f)), new Vector3(x * (w + finSize * .6f), -h * .6f, ZAt(.38f)), new Vector3(x * w * .95f, -h * .45f, ZAt(.25f)), side);
                Blade(new Vector3(x * w * .3f, -Height(.42f) * .92f, ZAt(.42f)), new Vector3(x * w * .5f, -Height(.42f) - finSize * .7f, ZAt(.49f)), new Vector3(x * w * .45f, -Height(.42f) - finSize * .45f, ZAt(.53f)), new Vector3(x * w * .3f, -Height(.47f) * .92f, ZAt(.47f)), side);
                // Eye: dark pupil in a pale ring.
                float eu = Mathf.Lerp(.075f, .13f, s.snout), er = Mathf.Lerp(.012f, .02f, 1f - Mathf.Clamp01(s.maxKg / 40f));
                Eye(new Vector3(x * Width(eu) * 1.0f, Height(eu) * .3f, ZAt(eu)), x, er, new Color(.93f, .84f, .48f), new Color(.02f, .02f, .03f));
            }
            void Eye(Vector3 c, float x, float r, Color ring, Color pupil)
            {
                foreach (var (size, col, lift) in new[] { (r, ring, .002f), (r * .67f, pupil, .005f), (r * .17f, Color.white, .007f) })
                {
                    if (size < r * .2f) c += new Vector3(0, r * .26f, r * .24f);
                    int k = Add(c + new Vector3(x * lift, 0, 0), col);
                    for (int i = 0; i <= 16; i++)
                    {
                        float a = i / 16f * Mathf.PI * 2f;
                        Add(c + new Vector3(x * (lift - .002f), Mathf.Sin(a) * size, Mathf.Cos(a) * size), col);
                        if (i > 0) { tris.Add(k); tris.Add(k + i); tris.Add(k + i + 1); }
                    }
                }
            }
            // Tail: two lobes whose notch follows the species' fork.
            float ph = Height(1f), tall = s.bodyHeight * Mathf.Lerp(.42f, .62f, s.tailFork) + .03f, zr = ZAt(1f), notch = Mathf.Lerp(-.5f, -.5f + .11f, s.tailFork);
            Color tailRoot = Color.Lerp(side, fin, .4f);
            // Continuous curved membrane and alternating fin rays across the fork.
            Vector3 TailEdge(float t) => new Vector3(0, tall*t, Mathf.Lerp(notch,-.5f,t*t) - .01f*Mathf.Sin(Mathf.PI*Mathf.Abs(t)));
            for (int i = 0; i < 20; i++)
            {
                float a = i*.1f-1f, b = (i+1)*.1f-1f;
                Blade(new Vector3(0,ph*a,zr+.012f), TailEdge(a), TailEdge(b), new Vector3(0,ph*b,zr+.012f),
                    tailRoot * (i%2 == 0 ? .86f : 1.06f));
            }

            for (int i = 0; i < s.barbels; i++)
            {
                float x = i % 2 == 0 ? -1f : 1f, len = s.barbels == 4 ? .15f : .05f, start = .035f + .03f * (i / 2);
                var root = new Vector3(x * Width(start) * .8f, -Height(start) * .5f, ZAt(start));
                Blade(root, root + new Vector3(x * len * .6f, -len * .35f, len * .1f - .02f), root + new Vector3(x * len * .62f, -len * .38f, len * .1f - .024f), root + new Vector3(0, -.006f, -.004f), side);
            }

            var mesh = new Mesh { name = "Fish_" + s.id };
            mesh.SetVertices(pts); mesh.SetColors(cols); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // Room for the swimming bend and for jumps.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(.8f, .8f, 1.2f));
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static float Hash(int a, int b) { unchecked { uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663); h ^= h >> 13; h *= 1274126177; return (h & 0xffff) / 65535f; } }

        private static Color Pattern(FishSpeciesDef s, Color c, Color dark, float u, float up, int i, int j)
        {
            switch (s.pattern)
            {
                case "scales": return u > .22f ? c * (((i + j) & 1) == 0 ? 1.07f : .9f) : c;
                case "bars": return up > -.45f && Mathf.Sin(u * 42f) > .35f && u > .2f && u < .85f ? Color.Lerp(c, dark, .72f) : c;
                case "waves": return up > .3f && Mathf.Sin(u * 62f + up * 6f) > .1f ? Color.Lerp(c, dark * .5f, .7f) : c;
                case "slashes": return up > .15f && Mathf.Sin(u * 46f + up * 9f) > .3f && u > .35f ? Color.Lerp(c, dark, .75f) : c;
                case "stripe": return Mathf.Abs(up - .12f) < .16f ? Color.Lerp(c, dark, .55f) : c;
                case "spots": return up > -.5f && Hash(i, j) > .72f ? Color.Lerp(c, new Color(.93f, .91f, .66f), .6f) : c;
                case "redspots": return up > -.3f && Hash(i, j) > .8f ? (Hash(j, i) > .5f ? new Color(.78f, .2f, .14f) : new Color(.12f, .11f, .08f)) : c;
                case "mottle": return Color.Lerp(c, Hash(i / 2, j / 2) > .5f ? dark : c * 1.12f, .4f);
                case "specks": return up > 0f && Hash(i, j) > .82f ? new Color(.24f, .5f, .78f) : c;
                case "goldbrow": return u > .06f && u < .13f && up > .35f ? new Color(.95f, .78f, .2f) : u > .2f && u < .27f && up > .1f ? Color.Lerp(c, dark * .4f, .7f) : c;
                default: return c;
            }
        }
    }
}
