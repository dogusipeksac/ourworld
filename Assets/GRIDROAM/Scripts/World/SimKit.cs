using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>Small building blocks for code-built sites: shared materials, boxes, signs, lamps and prompts.</summary>
    public static class SimKit
    {
        private static readonly Dictionary<int, Material> Mats = new Dictionary<int, Material>();
        private static Shader _lit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Mats.Clear(); _lit = null; }

        public static Shader Lit => _lit != null ? _lit : _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        public static Material Mat(Color c, float smooth = .25f, float metal = 0f, float glow = 0f)
        {
            Color32 k = c;
            int key = (k.r << 24 | k.g << 16 | k.b << 8 | k.a) * 31 + Mathf.RoundToInt(smooth * 20f) * 7919 + Mathf.RoundToInt(metal * 20f) * 104729 + Mathf.RoundToInt(glow * 10f) * 1299709;
            if (Mats.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(Lit) { name = "SimKit", enableInstancing = true };
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (glow > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * glow); }
            return Mats[key] = m;
        }

        public static Transform Group(string name, Transform parent, Vector3 local = default, float yaw = 0f)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = local; t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        public static GameObject Box(string name, Transform parent, Vector3 at, Vector3 size, Material m, bool solid = false, Quaternion? rot = null) => Part(PrimitiveType.Cube, name, parent, at, size, m, solid, rot);
        public static GameObject Cyl(string name, Transform parent, Vector3 at, float radius, float height, Material m, bool solid = false, Quaternion? rot = null) => Part(PrimitiveType.Cylinder, name, parent, at, new Vector3(radius * 2f, height * .5f, radius * 2f), m, solid, rot);
        public static GameObject Ball(string name, Transform parent, Vector3 at, Vector3 size, Material m) => Part(PrimitiveType.Sphere, name, parent, at, size, m, false, null);

        private static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 at, Vector3 size, Material m, bool solid, Quaternion? rot)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = rot ?? Quaternion.identity;
            if (!solid) Object.DestroyImmediate(g.GetComponent<Collider>());
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>Moves scattered trees and bushes that stand on a new site just outside of it.</summary>
        public static int ClearPlants(Bounds plot)
        {
            int moved = 0;
            var seen = new HashSet<Transform>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Vector3 c = r.bounds.center;
                if (Mathf.Abs(c.x - plot.center.x) > plot.extents.x + 1.5f || Mathf.Abs(c.z - plot.center.z) > plot.extents.z + 1.5f || r.bounds.size.x > 14f || r.bounds.size.z > 14f) continue;
                Transform plant = null;
                for (Transform t = r.transform; t != null; t = t.parent) if (t.name.StartsWith("TR_") || t.name.Contains("_Pine") || t.name.Contains("Tree") && !t.name.Contains("Trees") || t.name.Contains("Bush") && !t.name.Contains("Bushes") || t.name.Contains("Shrub")) plant = t;
                if (plant == null || !seen.Add(plant)) continue;
                Vector3 p = plant.position, d = p - plot.center;
                if (Mathf.Abs(d.x) / plot.extents.x > Mathf.Abs(d.z) / plot.extents.z) p.x = plot.center.x + Mathf.Sign(d.x) * (plot.extents.x + 3f); else p.z = plot.center.z + Mathf.Sign(d.z) * (plot.extents.z + 3f);
                plant.position = p; moved++;
            }
            return moved;
        }

        /// <summary>Readable from the side the local -Z axis points to.</summary>
        public static TextMesh Sign(string text, Transform parent, Vector3 at, float yaw, float size, Color c)
        {
            var go = new GameObject("Sign_" + parent.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            TextMesh t = go.AddComponent<TextMesh>();
            t.text = text; t.characterSize = size; t.fontSize = 64; t.fontStyle = FontStyle.Bold; t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = c;
            Shader depth = Resources.Load<Shader>("StreetSignText");
            var r = go.GetComponent<MeshRenderer>();
            if (depth != null && r.sharedMaterial != null) r.material = new Material(depth) { mainTexture = r.sharedMaterial.mainTexture };
            return t;
        }

        public static void NightLamp(Transform parent, Vector3 at, float range, float intensity, Color? color = null)
        {
            var go = new GameObject("NightLamp");
            go.transform.SetParent(parent, false); go.transform.localPosition = at;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = color ?? new Color(1f, .93f, .8f); l.shadows = LightShadows.None; l.enabled = false;
            NightLight n = go.AddComponent<NightLight>();
            n.Configure(l, null, Color.black);
            if (NeighborhoodNightLighting.Instance != null) NeighborhoodNightLighting.Instance.RegisterDynamicOutdoorLight(n);
        }

        /// <summary>Townsperson built from the player's rig, without colliders.</summary>
        public static ProceduralHumanoid Person(string name, Transform parent, int seed, Color shirt)
        {
            ProceduralHumanoid template = PlayerModeController.Instance?.FootController?.Humanoid;
            if (template == null) return null;
            ProceduralHumanoid h = ProceduralHumanoid.CloneVisible(template, parent);
            h.name = name;
            foreach (Collider c in h.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            MixamoNpcSkin.TryAttach(h, seed % 3 == 0 ? CharacterArchetype.CasualFemale : seed % 3 == 1 ? CharacterArchetype.CasualMale : CharacterArchetype.SportyYouth, shirt, leatherCoat: false, tintStrength: .78f);
            h.SetLocomotion(0f, true, 0f);
            return h;
        }

        public static InteractableTrigger Prompt(string id, Transform parent, Vector3 local, float radius, string tr, string en)
        {
            var go = new GameObject("Prompt_" + id);
            go.transform.SetParent(parent, false); go.transform.localPosition = local;
            InteractableTrigger t = go.AddComponent<InteractableTrigger>();
            t.Configure(InteractableKind.ServicePoint, id, "ui.btn.talk", radius);
            t.SetCustomPrompt(tr, en);
            return t;
        }
    }

    /// <summary>Looped sounds made from noise and tones, for tools and machines that have no recorded clip.</summary>
    public static class SimAudio
    {
        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clips.Clear();

        /// <summary>One second of filtered noise; low = 0 is a sharp hiss, 1 a rumble; tone adds a motor hum in Hz.</summary>
        public static AudioClip Noise(string name, float low, float tone = 0f)
        {
            if (Clips.TryGetValue(name, out AudioClip c) && c != null) return c;
            const int rate = 22050;
            var data = new float[rate];
            var rnd = new System.Random(name.Length * 31 + 7);
            float y = 0f, k = Mathf.Lerp(.95f, .04f, low);
            for (int i = 0; i < rate; i++)
            {
                y += ((float)rnd.NextDouble() * 2f - 1f - y) * k;
                float t = i / (float)rate;
                data[i] = y * Mathf.Lerp(.5f, 1.8f, low) * (tone > 0f ? .45f : 1f) + (tone > 0f ? (Mathf.Sin(t * tone * 6.2832f) + .5f * Mathf.Sin(t * Mathf.Round(tone * 2f) * 6.2832f)) * .22f : 0f);
            }
            for (int i = 0; i < 400; i++) { float f = i / 400f; data[i] = data[i] * f + data[rate - 400 + i] * (1f - f); }
            c = AudioClip.Create(name, rate - 400, 1, rate, false);
            var trimmed = new float[rate - 400]; System.Array.Copy(data, trimmed, trimmed.Length); c.SetData(trimmed, 0);
            return Clips[name] = c;
        }

        /// <summary>Short sine beep.</summary>
        public static AudioClip Beep(float hz, float seconds)
        {
            string key = $"beep{hz:0}_{seconds:0.00}";
            if (Clips.TryGetValue(key, out AudioClip c) && c != null) return c;
            int n = (int)(22050 * seconds);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Sin(i / 22050f * hz * 6.2832f) * .5f * Mathf.Clamp01(Mathf.Min(i, n - i) / 120f);
            c = AudioClip.Create(key, n, 1, 22050, false); c.SetData(d, 0);
            return Clips[key] = c;
        }

        public static AudioSource Source(GameObject on, bool loop, float spatial = 1f)
        {
            AudioSource a = on.AddComponent<AudioSource>();
            a.playOnAwake = false; a.loop = loop; a.spatialBlend = spatial; a.minDistance = 2f; a.maxDistance = 30f; a.rolloffMode = AudioRolloffMode.Linear;
            return a;
        }
    }

    /// <summary>One particle spray, reused for water, foam, air and dust.</summary>
    public static class SimSpray
    {
        private static Material _mat;

        public static ParticleSystem Create(string name, Transform parent, Color c, float speed, float size, float spread, float life, float gravity)
        {
            if (_mat == null)
            {
                _mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default")) { name = "SimSpray" };
                const int n = 32;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f; t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d))); }
                t.Apply();
                _mat.mainTexture = t;
                if (_mat.HasProperty("_BaseMap")) _mat.SetTexture("_BaseMap", t);
                _mat.SetFloat("_Surface", 1f); _mat.SetFloat("_Blend", 0f);
                _mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); _mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); _mat.SetInt("_ZWrite", 0);
                _mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); _mat.renderQueue = 3000;
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem p = go.AddComponent<ParticleSystem>();
            p.Stop();
            var m = p.main; m.startSpeed = speed; m.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size * 1.4f); m.startLifetime = life; m.startColor = c; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = gravity; m.maxParticles = 600; m.playOnAwake = false;
            var e = p.emission; e.rateOverTime = 0f;
            var s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = spread; s.radius = .012f;
            var col = p.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.9f, 0), new GradientAlphaKey(.6f, .6f), new GradientAlphaKey(0, 1) }); col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = _mat; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .03f; r.lengthScale = 1.2f; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.Play();
            return p;
        }

        public static void Rate(ParticleSystem p, float rate) { if (p == null) return; var e = p.emission; if (!Mathf.Approximately(e.rateOverTime.constant, rate)) e.rateOverTime = rate; }
    }
}
