using System.Collections.Generic;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Diving
{
    /// <summary>What the water looks like: underside of the surface, light shafts, drifting particles, bubbles, torch and depth haze.</summary>
    [DefaultExecutionOrder(250)]
    public sealed class DiveView : MonoBehaviour
    {
        private const int Shafts = 14;
        private Transform _surface, _shaftRoot;
        private readonly Transform[] _shafts = new Transform[Shafts];
        private readonly Vector3[] _shaftAt = new Vector3[Shafts];
        private Material _shaftMat;
        private Mesh _shaftMesh;
        private ParticleSystem _snow, _bubbles, _silt;
        private readonly List<Object> _owned = new List<Object>();
        private bool _on, _solid;
        private CameraClearFlags _flags;
        private Color _background;
        private Camera _cam;
        private Light _torchLight;

        public bool Torch { get; private set; }
        private static readonly int TorchPos = Shader.PropertyToID("_DiveTorchPos"), TorchDir = Shader.PropertyToID("_DiveTorchDir"), SurfaceId = Shader.PropertyToID("_DiveSurfaceY"), GainId = Shader.PropertyToID("_Gain"), DayId = Shader.PropertyToID("_DiveDay");
        private static DiveTuning T => DiveTuning.Get;

        private static float Night => DayNightCycle.Instance != null ? DayNightCycle.Instance.NightFactor : 0f;

        /// <summary>Haze for natural water at a camera height; pools keep their own look.</summary>
        public static bool TryWater(Vector3 eye, float surfaceY, out Color haze, out float density)
        {
            haze = default; density = 0f;
            if (surfaceY > .5f) return false;
            float d = Mathf.Max(0f, surfaceY - eye.y);
            bool inStrait = WestShoreIslandExpansion.InStrait(eye.x, eye.z);
            bool salt = inStrait || IslandDesertedOceanBuilder.SignedDistanceToCoast(eye.x, eye.z) > -8f;
            if (inStrait)
            {
                // Bosphorus/Marmara depth-stratified color absorption (0..14m): coastal emerald-teal -> Marmara blue -> deep channel navy
                float k = Mathf.Pow(Mathf.Clamp01(d / 14f), 0.82f);
                Color shallowCol = new Color(0.09f, 0.42f, 0.48f);
                Color midCol = new Color(0.045f, 0.26f, 0.39f);
                Color deepCol = new Color(0.018f, 0.115f, 0.23f);
                haze = k < 0.5f ? Color.Lerp(shallowCol, midCol, k * 2f) : Color.Lerp(midCol, deepCol, (k - 0.5f) * 2f);
                haze *= Mathf.Lerp(1f, 0.08f, Night);
                haze.a = 1f;
                density = Mathf.Lerp(0.030f, 0.046f, k);
                return true;
            }
            float k2 = Mathf.Pow(Mathf.Clamp01(d / 27f), .8f);
            haze = salt ? Color.Lerp(new Color(.13f, .47f, .55f), new Color(.02f, .185f, .32f), k2) : Color.Lerp(new Color(.20f, .33f, .20f), new Color(.06f, .14f, .09f), Mathf.Clamp01(d / 5f));
            haze *= Mathf.Lerp(1f, .07f, Night);
            haze.a = 1f;
            density = salt ? Mathf.Lerp(T.clarityDensity, T.deepDensity, k2) : T.freshDensity;
            return true;
        }

        private Material Mat(string shader, string name) { var m = new Material(Resources.Load<Shader>("Diving/" + shader)) { name = name }; _owned.Add(m); return m; }

        private void Start()
        {
            // Underside of the water, denser near the eye.
            var plane = new Mesh { name = "WaterUnderside" };
            plane.vertices = new[] { new Vector3(-260, 0, -260), new Vector3(-260, 0, 260), new Vector3(260, 0, 260), new Vector3(260, 0, -260) };
            plane.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            plane.RecalculateBounds();
            _owned.Add(plane);
            _surface = Mesh("WaterUnderside", transform, plane, Mat("DiveSurface", "WaterUnderside"));

            _shaftMat = Mat("DiveGlow", "LightShafts");
            _shaftMat.SetFloat("_Soft", 0f);
            _shaftMesh = new Mesh { name = "LightShaft" };
            _shaftMesh.vertices = new[] { new Vector3(-.5f, 0, 0), new Vector3(.5f, 0, 0), new Vector3(1f, -1, 0), new Vector3(-1f, -1, 0) };
            _shaftMesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            _shaftMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            _shaftMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            _shaftMesh.RecalculateBounds();
            _owned.Add(_shaftMesh);
            _shaftRoot = new GameObject("LightShafts").transform;
            _shaftRoot.SetParent(transform, false);
            for (int i = 0; i < Shafts; i++)
            {
                _shafts[i] = Mesh("Shaft", _shaftRoot, _shaftMesh, _shaftMat);
                _shaftAt[i] = new Vector3(Random.Range(-20f, 20f), Random.Range(0f, 6.28f), Random.Range(-20f, 20f));
            }

            _snow = Particles("Particles", 1f, 420, new Color(.75f, .88f, .9f, .34f), .012f, .034f, 9f);
            var shape = _snow.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(18f, 12f, 18f);
            var em = _snow.emission; em.enabled = true; em.rateOverTime = 46f;
            var vel = _snow.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-.06f, .1f); vel.y = new ParticleSystem.MinMaxCurve(-.06f, .02f); vel.z = new ParticleSystem.MinMaxCurve(-.06f, .06f);

            _bubbles = Particles("Bubbles", 2f, 260, new Color(.8f, .95f, 1f, .6f), .03f, .11f, 7f);
            var up = _bubbles.velocityOverLifetime; up.enabled = true; up.space = ParticleSystemSimulationSpace.World;
            up.x = new ParticleSystem.MinMaxCurve(-.18f, .18f); up.y = new ParticleSystem.MinMaxCurve(.9f, 1.5f); up.z = new ParticleSystem.MinMaxCurve(-.18f, .18f);
            _silt = Particles("Silt", 1f, 160, new Color(.45f, .42f, .32f, .13f), .3f, .7f, 4f);
            var tlGo = new GameObject("DiveTorchSpot");
            tlGo.transform.SetParent(transform, false);
            _torchLight = tlGo.AddComponent<Light>();
            _torchLight.type = LightType.Spot;
            _torchLight.shadows = LightShadows.None; // mobile-safe zero shadow-map cost
            _torchLight.color = new Color(1.0f, 0.93f, 0.78f);
            _torchLight.intensity = 6.5f;
            _torchLight.range = 22f;
            _torchLight.spotAngle = 56f;
            _torchLight.innerSpotAngle = 24f;
            _torchLight.enabled = false;
            SetOn(false, null);
        }

        private Transform Mesh(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }

        private ParticleSystem Particles(string name, float soft, int max, Color c, float s0, float s1, float life)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max;
            main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(s0, s1); main.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life); main.startColor = c;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(1f, .8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            Material m = Mat("DiveGlow", name); m.SetFloat("_Soft", soft);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
            return ps;
        }

        private void OnDestroy() { Restore(); foreach (Object o in _owned) if (o != null) Destroy(o); Shader.SetGlobalVector(TorchPos, Vector4.zero); }

        public void ToggleTorch() { Torch = !Torch; DiveAudio.Click(); }

        private void Emit(ParticleSystem ps, Vector3 at, int n, float spread, float push)
        {
            if (!ps.isPlaying) ps.Play();
            for (int i = 0; i < n; i++)
                ps.Emit(new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * spread, velocity = Random.insideUnitSphere * push }, 1);
        }

        public void Bubbles(Vector3 at, int n, float spread) => Emit(_bubbles, at, n, spread, .4f);
        /// <summary>A thread of bubbles from the sea bed that ends at the surface: something lies there.</summary>
        public void Trail(Vector3 at, float surfaceY)
        {
            if (!_bubbles.isPlaying) _bubbles.Play();
            for (int i = 0; i < 3; i++)
                _bubbles.Emit(new ParticleSystem.EmitParams { position = at + Random.insideUnitSphere * .12f, startLifetime = Mathf.Clamp((surfaceY - at.y) / 1.5f, .6f, 9f), startSize = Random.Range(.05f, .12f) }, 1);
        }

        public void Silt(Vector3 at) => Emit(_silt, at, 22, .35f, .35f);
        public void Ink(Vector3 at)
        {
            GameObject host = _silt.gameObject;
            Emit(_silt, at, 26, .3f, .5f);
            host.SetActive(true);
        }

        private void Restore()
        {
            if (!_solid) return;
            _solid = false;
            if (_cam != null) { _cam.clearFlags = _flags; _cam.backgroundColor = _background; }
        }

        private void SetOn(bool on, Camera cam)
        {
            _on = on;
            _surface.gameObject.SetActive(on);
            _shaftRoot.gameObject.SetActive(on);
            if (on) _snow.Play(); else { _snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); Restore(); }
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            float surf = 0f;
            bool wet = WaterZone.TrySampleWater(eye, out surf, out _) && eye.y < surf - .03f && surf < .5f;
            if (wet != _on) { _cam = cam; SetOn(wet, cam); if (wet && Night > .5f) Torch = true; }
            DiveSystem dive = DiveSystem.Instance;
            bool torch = Torch && dive != null && dive.IsDiving;
            if (torch)
            {
                Vector3 from = cam.transform.position + cam.transform.right * .22f - cam.transform.up * .12f;
                Shader.SetGlobalVector(TorchPos, new Vector4(from.x, from.y, from.z, 6.8f));
                Vector3 dir = cam.transform.forward;
                Shader.SetGlobalVector(TorchDir, new Vector4(dir.x, dir.y, dir.z, 28f));
                if (_torchLight != null)
                {
                    _torchLight.enabled = true;
                    _torchLight.intensity = 9.5f;
                    _torchLight.range = 26f;
                    _torchLight.transform.SetPositionAndRotation(from, Quaternion.LookRotation(dir));
                }
            }
            else
            {
                Shader.SetGlobalVector(TorchPos, Vector4.zero);
                if (_torchLight != null && _torchLight.enabled) _torchLight.enabled = false;
            }
            if (!wet) return;
            Shader.SetGlobalFloat(SurfaceId, surf);
            TryWater(eye, surf, out Color haze, out _);
            if (!_solid) { _solid = true; _flags = cam.clearFlags; _background = cam.backgroundColor; }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = haze;
            _surface.position = new Vector3(eye.x, surf - .02f, eye.z);
            _snow.transform.position = eye + cam.transform.forward * 5f;

            Light sun = RenderSettings.sun;
            Vector3 fall = sun != null ? sun.transform.forward : Vector3.down;
            // Refraction bends the light toward the vertical.
            fall = new Vector3(fall.x * .55f, -Mathf.Max(.75f, Mathf.Abs(fall.y)), fall.z * .55f).normalized;
            float deep = surf - eye.y, strength = (1f - Night) * Mathf.Exp(-deep * .11f) * .11f;
            if (dive == null || !dive.Salt) strength *= .25f;
            Shader.SetGlobalFloat(DayId, 1f - Night);
            _shaftMat.SetFloat(GainId, strength);
            for (int i = 0; i < Shafts; i++)
            {
                // Shafts live on a tile that wraps around the viewer.
                Vector3 s = _shaftAt[i];
                float x = eye.x + Mathf.Repeat(s.x - eye.x, 40f) - 20f, z = eye.z + Mathf.Repeat(s.z - eye.z, 40f) - 20f;
                var top = new Vector3(x, surf - .05f, z);
                Vector3 toEye = Vector3.ProjectOnPlane(eye - top, fall);
                if (toEye.sqrMagnitude < .01f) continue;
                Transform t = _shafts[i];
                t.SetPositionAndRotation(top, Quaternion.LookRotation(toEye, -fall));
                float near = Mathf.InverseLerp(3f, 7f, toEye.magnitude) * Mathf.InverseLerp(20f, 13f, toEye.magnitude), shimmer = .5f + .5f * Mathf.Sin(Time.time * (.35f + i * .037f) + s.y);
                t.localScale = new Vector3((1.35f + i % 4 * .48f) * near * (.5f + shimmer * .7f), 11f + i % 5 * 2f, 1f);
            }
        }
    }
}
