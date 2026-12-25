using System.Collections.Generic;
using OurWorld.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.World
{
    /// <summary>
    /// The visible rain around the camera: thin, see-through streaks that fall at the speed of real drops and end on what is
    /// really below them. A small height map (one ray per square, a few per frame) knows roofs, awnings and ground, so
    /// nothing falls through a roof, and the splash and ripple of a drop are where that drop landed.
    /// </summary>
    public sealed class RainField : MonoBehaviour
    {
        public const int GridSize = 26;
        public const float CellSize = 1.2f;
        private const float Radius = 14.5f;
        private const float Above = 8f;
        private const float FallSpeed = 21f;
        private const float NoHit = -9999f;

        private struct Cell
        {
            public int X, Z;
            public bool Known, Flat;
            public float Height;
        }

        private struct Landing
        {
            public float At;
            public Vector3 Point;
            public bool Flat;
        }

        private readonly Cell[] _cells = new Cell[GridSize * GridSize];
        private readonly Queue<Landing> _landings = new Queue<Landing>(256);
        private int _nextCell;
        private ParticleSystem _drops, _ripples, _spray;
        private Material _dropMat, _rippleMat, _sprayMat;
        private readonly List<Texture2D> _textures = new List<Texture2D>(3);
        private float _owed;
        private Vector3 _lastEye, _eyeSpeed;

        /// <summary>0..1, set by the weather.</summary>
        public float Intensity { get; set; }
        public int DropCount => _drops != null ? _drops.particleCount : 0;

        private static bool LowTier => GraphicsProfileManager.Instance != null && GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;

        /// <summary>Place of a world square in the ring buffer.</summary>
        public static int Slot(int x, int z) => ((z % GridSize + GridSize) % GridSize) * GridSize + (x % GridSize + GridSize) % GridSize;

        /// <summary>Seconds a drop needs from its start height to the surface below; zero or less when that surface is above it.</summary>
        public static float FallTime(float fromY, float surfaceY, float speed) => (fromY - surfaceY) / Mathf.Max(.1f, speed);

        private void Awake()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            _dropMat = Transparent(sh, Draw(8, 64, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - x * x), 1.5f) * Mathf.SmoothStep(0f, 1f, (1f - Mathf.Abs(y)) * 1.6f)));
            _rippleMat = Transparent(sh, Draw(48, 48, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                return Mathf.Exp(-Mathf.Pow((d - .78f) / .09f, 2f)) + .35f * Mathf.Exp(-Mathf.Pow((d - .42f) / .08f, 2f));
            }));
            _sprayMat = Transparent(sh, Draw(16, 16, (x, y) => Mathf.Clamp01(1.25f * (1f - Mathf.Sqrt(x * x + y * y)))));

            _drops = Build("RainDrops", _dropMat, 760, ParticleSystemRenderMode.Stretch, 0f);
            var r = _drops.GetComponent<ParticleSystemRenderer>();
            r.lengthScale = 1f;
            r.velocityScale = .027f; // streak: what a drop covers while the eye looks
            _ripples = Build("RainRipples", _rippleMat, 150, ParticleSystemRenderMode.HorizontalBillboard, 0f);
            Grow(_ripples, .25f);
            _spray = Build("RainSpray", _sprayMat, 220, ParticleSystemRenderMode.Billboard, 1f);
        }

        private void OnDestroy()
        {
            Destroy(_dropMat); Destroy(_rippleMat); Destroy(_sprayMat);
            foreach (Texture2D t in _textures) Destroy(t);
        }

        private ParticleSystem Build(string name, Material mat, int max, ParticleSystemRenderMode mode, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = mode;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            return ps;
        }

        private static void Grow(ParticleSystem ps, float from)
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, 1f)));
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
        }

        private Texture2D Draw(int w, int h, System.Func<float, float, float> alpha)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            _textures.Add(tex);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x / (w - 1f) * 2f - 1f, y / (h - 1f) * 2f - 1f)));
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Material Transparent(Shader sh, Texture2D tex)
        {
            var m = new Material(sh);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent + 20;
            return m;
        }

        /// <summary>One frame of rain. <paramref name="enclosed"/>: the player is in a closed room, where no sky is seen.</summary>
        public void Tick(Camera cam, bool enclosed, float dt)
        {
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            Vector3 v = (eye - _lastEye) / Mathf.Max(.001f, dt);
            _lastEye = eye;
            if (v.sqrMagnitude > 70f * 70f) v = Vector3.zero; // cut or teleport
            _eyeSpeed = Vector3.Lerp(_eyeSpeed, v, 1f - Mathf.Exp(-6f * dt));

            if (enclosed)
            {
                if (_drops.particleCount > 0) { _drops.Clear(); _ripples.Clear(); _spray.Clear(); }
                _landings.Clear();
                return;
            }
            if (Intensity <= .001f && _landings.Count == 0) return;
            if (!_drops.isPlaying) { _drops.Play(); _ripples.Play(); _spray.Play(); }

            bool low = LowTier;
            Vector3 look = cam.transform.forward;
            look.y = 0f;
            Vector3 middle = eye + look.normalized * 6f + new Vector3(_eyeSpeed.x, 0f, _eyeSpeed.z) * .45f;
            Measure(middle, eye.y, low ? 9 : 16);

            DayNightCycle day = DayNightCycle.Instance;
            float light = Mathf.Lerp(1f, .62f, day != null ? day.NightFactor : 0f);
            NeighborhoodWeatherSystem weather = NeighborhoodWeatherSystem.Instance;
            if (weather != null) light = Mathf.Lerp(light, 1.2f, weather.LightningFlash01 * .7f);
            var tint = new Color(.80f * light, .87f * light, .95f * light, 1f);

            Vector3 wind = IslandLivingSoundscape.WindDirection * (1.2f + IslandLivingSoundscape.WindStrength01 * 3.6f);
            Vector3 fall = new Vector3(wind.x, -FallSpeed, wind.z);
            _owed = Mathf.Min(_owed + dt * Intensity * (low ? 480f : 1300f), 60f);
            for (; _owed >= 1f; _owed -= 1f) Drop(middle, eye, fall, tint);

            while (_landings.Count > 0 && _landings.Peek().At <= Time.time) Splash(_landings.Dequeue(), tint, low);
        }

        private void Drop(Vector3 middle, Vector3 eye, Vector3 fall, Color tint)
        {
            float angle = Random.value * Mathf.PI * 2f, r = Radius * Mathf.Pow(Random.value, .62f);
            float x = middle.x + Mathf.Cos(angle) * r, z = middle.z + Mathf.Sin(angle) * r;
            int cx = Mathf.FloorToInt(x / CellSize), cz = Mathf.FloorToInt(z / CellSize);
            Cell c = _cells[Slot(cx, cz)];
            if (!c.Known || c.X != cx || c.Z != cz) return; // not measured yet: rather no drop than one through a roof
            float ground = c.Height > NoHit ? c.Height : eye.y - 12f;
            // Beside a roof edge or a wall the higher surface counts, so that slanted drops do not slip in under it.
            int sx = x / CellSize - cx > .5f ? 1 : -1, sz = z / CellSize - cz > .5f ? 1 : -1;
            float edge = Mathf.Max(HeightAt(cx + sx, cz), Mathf.Max(HeightAt(cx, cz + sz), HeightAt(cx + sx, cz + sz)));
            if (edge > ground + 1.5f) ground = edge;
            float speed = Random.Range(.9f, 1.12f);
            float from = eye.y + Above * Random.Range(.55f, 1f);
            float life = FallTime(from, ground, FallSpeed * speed);
            if (life <= .02f) return;
            Vector3 velocity = fall * speed;
            float seen = Mathf.Min(life, .75f);
            var land = new Vector3(x, ground, z);
            Vector3 start = land - velocity * life;
            // right before the lens a drop would be a white bar
            Vector3 atEye = start + velocity * Mathf.Clamp((from - eye.y) / (FallSpeed * speed), 0f, life);
            if (new Vector2(atEye.x - eye.x, atEye.z - eye.z).sqrMagnitude < 1.7f * 1.7f) return;

            var p = new ParticleSystem.EmitParams
            {
                position = start,
                velocity = velocity,
                startLifetime = seen,
                startSize = Random.Range(.011f, .019f),
                startColor = new Color(tint.r, tint.g, tint.b, Random.Range(.26f, .5f))
            };
            _drops.Emit(p, 1);
            float away = (land - eye).sqrMagnitude;
            if (seen >= life && away < 11f * 11f && _landings.Count < 300 && Random.value < .7f)
                _landings.Enqueue(new Landing { At = Time.time + life, Point = land, Flat = c.Flat && ground == c.Height });
        }

        private float HeightAt(int x, int z)
        {
            Cell c = _cells[Slot(x, z)];
            return c.Known && c.X == x && c.Z == z ? c.Height : NoHit;
        }

        private void Splash(Landing l, Color tint, bool low)
        {
            if (l.Flat && Random.value < .7f)
                _ripples.Emit(new ParticleSystem.EmitParams
                {
                    position = l.Point + Vector3.up * .025f,
                    velocity = Vector3.zero,
                    startLifetime = Random.Range(.28f, .42f),
                    startSize = Random.Range(.10f, .22f),
                    startColor = new Color(tint.r, tint.g, tint.b, .5f)
                }, 1);
            int n = low ? 1 : 2;
            for (int i = 0; i < n; i++)
                _spray.Emit(new ParticleSystem.EmitParams
                {
                    position = l.Point + Vector3.up * .02f,
                    velocity = new Vector3(Random.Range(-.7f, .7f), Random.Range(.8f, 1.7f), Random.Range(-.7f, .7f)),
                    startLifetime = Random.Range(.12f, .22f),
                    startSize = Random.Range(.016f, .032f),
                    startColor = new Color(tint.r, tint.g, tint.b, .7f)
                }, 1);
        }

        /// <summary>Looks at a few squares per frame: first those never seen, then the oldest.</summary>
        private void Measure(Vector3 middle, float eyeY, int rays)
        {
            int left = Mathf.FloorToInt(middle.x / CellSize) - GridSize / 2, bottom = Mathf.FloorToInt(middle.z / CellSize) - GridSize / 2;
            int refresh = rays / 3;
            for (int i = 0; i < _cells.Length && rays > 0; i++)
            {
                _nextCell = (_nextCell + 1) % _cells.Length;
                int x = left + _nextCell % GridSize, z = bottom + _nextCell / GridSize;
                int slot = Slot(x, z);
                bool stale = !_cells[slot].Known || _cells[slot].X != x || _cells[slot].Z != z;
                if (!stale && refresh-- <= 0) continue;
                _cells[slot] = Look(x, z, eyeY);
                rays--;
            }
        }

        private static Cell Look(int x, int z, float eyeY)
        {
            var c = new Cell { X = x, Z = z, Known = true, Height = NoHit };
            var from = new Vector3((x + .5f) * CellSize, eyeY + 70f, (z + .5f) * CellSize);
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 120f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                c.Height = hit.point.y;
                c.Flat = hit.normal.y > .96f;
            }
            if (WaterZone.TrySampleWater(new Vector3(from.x, c.Height > NoHit ? c.Height : eyeY, from.z), out float water, out _) && water > c.Height)
            {
                c.Height = water;
                c.Flat = true;
            }
            return c;
        }
    }
}
