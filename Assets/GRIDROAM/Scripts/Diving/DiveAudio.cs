using UnityEngine;

namespace OurWorld.Diving
{
    /// <summary>Breathing through a regulator, heartbeat of a breath-hold diver, speargun and water sounds; everything else is muffled.</summary>
    public static class DiveAudio
    {
        private const int Rate = 22050;
        private static AudioSource _breath, _shots;
        private static AudioClip _tank, _heart, _shot, _hit, _plunge, _surface, _click, _empty;
        private static AudioLowPassFilter _muffle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _breath = _shots = null; _muffle = null; _tank = null; _heard = 0f; }

        private static AudioClip Clip(string name, float seconds, System.Func<float, System.Random, float> wave)
        {
            var data = new float[Mathf.RoundToInt(Rate * seconds)];
            var rng = new System.Random(5);
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, rng), -1f, 1f);
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        private const float BreathSeconds = 5f, ExhaleFrom = 2.1f;
        private static float _heard;

        private static float Swell(float x) { float s = Mathf.Sin(Mathf.Clamp01(x) * Mathf.PI); return s * s; }
        private static float N(System.Random r) => (float)r.NextDouble() * 2f - 1f;

        public static void Attach(GameObject host)
        {
            if (_shots != null) return;
            _shots = host.AddComponent<AudioSource>(); _breath = host.AddComponent<AudioSource>();
            foreach (AudioSource s in new[] { _shots, _breath }) { s.playOnAwake = false; s.spatialBlend = 0f; s.bypassListenerEffects = true; }
            _breath.loop = true; _breath.volume = 0f;
            // Three calm breaths. Only a soft band around 150-700 Hz: the regulator used to be a bright hiss that tired the ear.
            float a = 0f, b = 0f, low = 0f, deep = 0f, phase = 0f, level = 0f, target = 0f, tone = 200f, gap = 0f;
            _tank = Clip("Dive_Regulator", BreathSeconds * 3f, (t, r) =>
            {
                float n = N(r), k = t % BreathSeconds;
                a += .18f * (n - a); b += .18f * (a - b); low += .042f * (b - low); deep += .03f * (n - deep);
                float inhale = Swell(k / 1.5f), exhale = Swell((k - ExhaleFrom) / 2.2f);
                gap -= 1f / Rate;
                if (exhale > .15f && gap <= 0f)                      // round bubbles, never a click: each one swells and sinks
                {
                    gap = .07f + .2f * (float)r.NextDouble(); target = .5f + .5f * (float)r.NextDouble(); tone = 150f + 170f * (float)r.NextDouble();
                    phase = level = 0f;
                }
                level += .012f * (target - level); target *= .99935f; phase += tone / Rate;
                return (b - low) * (.42f + .05f * Mathf.Floor(t / BreathSeconds)) * inhale + exhale * (deep * .5f + level * Mathf.Sin(phase * 6.283f) * .17f);
            });
            _heart = Clip("Dive_Heart", 1f, (t, _) => { float A(float s) { float k = t - s; return k < 0f ? 0f : Mathf.Exp(-k * 22f) * Mathf.Sin(k * 6.283f * 54f); } return (A(.02f) + A(.27f) * .7f) * .9f; });
            _shot = Clip("Dive_Shot", .45f, (t, r) => Mathf.Exp(-t * 26f) * (Mathf.Sin(t * 6.283f * 190f) * .6f + N(r) * .35f) + Mathf.Exp(-t * 9f) * Mathf.Sin(t * 6.283f * (92f + 20f * Mathf.Sin(t * 60f))) * .35f);
            _hit = Clip("Dive_Hit", .2f, (t, r) => Mathf.Exp(-t * 40f) * (Mathf.Sin(t * 6.283f * 130f) + N(r) * .3f) * .8f);
            float w = 0f;
            _plunge = Clip("Dive_Plunge", 1.3f, (t, r) => { w += (.3f - t * .2f) * (N(r) - w); return Mathf.Exp(-t * 3f) * w * 1.5f; });
            float w2 = 0f;
            _surface = Clip("Dive_Surface", .8f, (t, r) => { w2 += .5f * (N(r) - w2); return Mathf.Clamp01(t / .03f) * Mathf.Exp(-t * 5.5f) * w2 * .8f; });
            _click = Clip("Dive_Click", .05f, (t, r) => Mathf.Exp(-t * 160f) * N(r) * .5f);
            _empty = Clip("Dive_Reload", .32f, (t, r) => (Mathf.Exp(-t * 70f) + (t > .2f ? Mathf.Exp(-(t - .2f) * 70f) : 0f)) * (N(r) * .3f + Mathf.Sin(t * 6.283f * 700f) * .2f));
        }

        private static void Play(AudioClip c, float v) { if (_shots != null && c != null) _shots.PlayOneShot(c, v); }
        public static void Shot() => Play(_shot, .8f);
        public static void Hit() => Play(_hit, .8f);
        public static void Plunge() => Play(_plunge, .45f);
        public static void Surface() => Play(_surface, .4f);
        public static void Click() => Play(_click, .7f);
        public static void Reload() => Play(_empty, .5f);

        public static void Tick(bool diving, bool tank, float air01, float effort)
        {
            if (_breath == null) return;
            if (_muffle == null)
            {
                AudioListener ear = Object.FindAnyObjectByType<AudioListener>();
                if (ear != null) { _muffle = ear.GetComponent<AudioLowPassFilter>(); if (_muffle == null) _muffle = ear.gameObject.AddComponent<AudioLowPassFilter>(); _muffle.enabled = false; }
            }
            else
            {
                if (_muffle.enabled != diving) _muffle.enabled = diving;
                if (diving)
                {
                    float d = DiveSystem.Instance != null ? DiveSystem.Instance.Depth : 0f;
                    _muffle.cutoffFrequency = Mathf.Lerp(820f, 360f, Mathf.Clamp01(d / 14f));
                }
            }
            AudioClip want = tank ? _tank : _heart;
            if (_breath.clip != want) { _breath.Stop(); _breath.clip = want; }
            // The heart of a breath-hold diver gets louder as the air runs out.
            // The regulator is heard at the start of a dive, then sinks into the background; hard work or little air brings it back a little.
            _heard = diving ? _heard + Time.deltaTime : 0f;
            float calm = Mathf.Lerp(.4f, .18f, Mathf.InverseLerp(6f, 18f, _heard));
            float volume = !diving ? 0f : tank ? Mathf.Max(calm, .32f * Mathf.Max(Mathf.InverseLerp(.6f, 1f, effort), Mathf.InverseLerp(.25f, .1f, air01))) : Mathf.Lerp(.5f, .06f, Mathf.InverseLerp(.1f, .6f, air01));
            _breath.volume = Mathf.MoveTowards(_breath.volume, volume, Time.deltaTime * (diving ? .4f : 1.5f));
            _breath.pitch = tank ? Mathf.MoveTowards(_breath.pitch, .95f + effort * .15f, Time.deltaTime * .1f) : Mathf.Lerp(1.75f, .95f, Mathf.InverseLerp(.05f, .6f, air01));
            if (_breath.volume > .005f && !_breath.isPlaying) _breath.Play(); else if (_breath.volume <= .005f && _breath.isPlaying) _breath.Stop();
        }
        /// <summary>0..1 position in the regulator loop; bubbles leave on the exhale.</summary>
        public static bool Exhaling => _breath != null && _breath.isPlaying && _breath.clip == _tank && _breath.time % BreathSeconds > ExhaleFrom + .2f && _breath.time % BreathSeconds < ExhaleFrom + 1.9f;
    }
}
