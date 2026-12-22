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
        private static void ResetStatics() { _breath = _shots = null; _muffle = null; _tank = null; }

        private static AudioClip Clip(string name, float seconds, System.Func<float, System.Random, float> wave)
        {
            var data = new float[Mathf.RoundToInt(Rate * seconds)];
            var rng = new System.Random(5);
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, rng), -1f, 1f);
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        private static float N(System.Random r) => (float)r.NextDouble() * 2f - 1f;

        public static void Attach(GameObject host)
        {
            if (_shots != null) return;
            _shots = host.AddComponent<AudioSource>(); _breath = host.AddComponent<AudioSource>();
            foreach (AudioSource s in new[] { _shots, _breath }) { s.playOnAwake = false; s.spatialBlend = 0f; s.bypassListenerEffects = true; }
            _breath.loop = true; _breath.volume = 0f;
            float lp = 0f, lp2 = 0f, bub = 0f;
            _tank = Clip("Dive_Regulator", 4.4f, (t, r) =>
            {
                float n = N(r);
                lp += .35f * (n - lp); lp2 += .06f * (n - lp2);
                float inhale = Mathf.Clamp01(t / .15f) * Mathf.Clamp01((1.4f - t) / .2f), ex = Mathf.Clamp01((t - 1.9f) / .1f) * Mathf.Clamp01((3.9f - t) / .7f);
                if (r.NextDouble() < .0016) bub = 1f;                // exhaled bubbles pop as chirps
                bub *= .9975f;
                return (n - lp) * .16f * inhale + ex * (lp2 * .7f + bub * Mathf.Sin(t * 6.283f * (260f + 420f * bub)) * .3f);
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
        public static void Plunge() => Play(_plunge, .7f);
        public static void Surface() => Play(_surface, .6f);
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
            else if (_muffle.enabled != diving) { _muffle.enabled = diving; _muffle.cutoffFrequency = 750f; }
            AudioClip want = tank ? _tank : _heart;
            if (_breath.clip != want) { _breath.Stop(); _breath.clip = want; }
            // The heart of a breath-hold diver gets louder as the air runs out.
            float volume = !diving ? 0f : tank ? .42f : Mathf.Lerp(.75f, .08f, Mathf.InverseLerp(.1f, .7f, air01));
            _breath.volume = Mathf.MoveTowards(_breath.volume, volume, Time.deltaTime * 1.5f);
            _breath.pitch = tank ? .9f + effort * .25f : Mathf.Lerp(1.75f, .95f, Mathf.InverseLerp(.05f, .6f, air01));
            if (_breath.volume > .005f && !_breath.isPlaying) _breath.Play(); else if (_breath.volume <= .005f && _breath.isPlaying) _breath.Stop();
        }
        /// <summary>0..1 position in the regulator loop; bubbles leave on the exhale.</summary>
        public static bool Exhaling => _breath != null && _breath.isPlaying && _breath.clip == _tank && _breath.time > 1.9f && _breath.time < 3.6f;
    }
}
