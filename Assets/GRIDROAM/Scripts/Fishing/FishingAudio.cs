using UnityEngine;

namespace OurWorld.Fishing
{
    /// <summary>Synthesised reel, drag, bell and line sounds.</summary>
    public static class FishingAudio
    {
        private const int Rate = 22050;
        private static AudioSource _loop, _shots;
        private static AudioClip _drag, _tick, _bell, _snap;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _loop = _shots = null; _drag = _tick = _bell = _snap = null; }

        private static AudioClip Clip(string name, float seconds, System.Func<float, System.Random, float> wave)
        {
            var data = new float[Mathf.RoundToInt(Rate * seconds)];
            var rng = new System.Random(11);
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, rng), -1f, 1f);
            AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        private static float Noise(System.Random r) => (float)r.NextDouble() * 2f - 1f;

        public static void Attach(GameObject host)
        {
            if (_shots != null) return;
            _shots = host.AddComponent<AudioSource>();
            _shots.playOnAwake = false;
            _loop = host.AddComponent<AudioSource>();
            _loop.playOnAwake = false;
            _loop.loop = true;
            _drag = Clip("Fishing_Drag", .5f, (t, r) => { float k = Mathf.Repeat(t, .025f); return Mathf.Exp(-k * 420f) * (Mathf.Sin(k * 2f * Mathf.PI * 2600f) * .4f + Noise(r) * .25f); });
            _tick = Clip("Fishing_Tick", .09f, (t, r) => Mathf.Exp(-t * 60f) * (Mathf.Sin(t * 2f * Mathf.PI * 340f) * .5f + Noise(r) * .12f));
            _bell = Clip("Fishing_Bell", .45f, (t, _) => Mathf.Exp(-t * 7f) * (Mathf.Sin(t * 2f * Mathf.PI * 2090f) * .35f + Mathf.Sin(t * 2f * Mathf.PI * 3140f) * .16f));
            _snap = Clip("Fishing_Snap", .25f, (t, r) => Mathf.Exp(-t * 34f) * Noise(r) * .8f + Mathf.Exp(-t * 14f) * Mathf.Sin(t * 2f * Mathf.PI * (240f - t * 500f)) * .25f);
            _loop.clip = _drag;
        }

        public static void Tick(float strength) { if (_shots != null) _shots.PlayOneShot(_tick, Mathf.Clamp01(strength) * .7f); }
        public static void Bell(float volume) { if (_shots != null) _shots.PlayOneShot(_bell, Mathf.Clamp01(volume) * .6f); }
        public static void Snap(bool line) { if (_shots != null) _shots.PlayOneShot(line ? _snap : _tick, .8f); }

        /// <summary>Drag clicker / winding noise. Zero speed stops it.</summary>
        public static void Reel(float metresPerSecond, bool dragging)
        {
            if (_loop == null) return;
            float volume = dragging ? Mathf.Clamp01(.18f + metresPerSecond * .12f) : metresPerSecond > .05f ? .06f : 0f;
            _loop.volume = Mathf.Lerp(_loop.volume, volume, .25f);
            _loop.pitch = dragging ? Mathf.Clamp(.7f + metresPerSecond * .28f, .7f, 2.2f) : .55f;
            if (volume > .01f && !_loop.isPlaying) _loop.Play();
            else if (volume <= .01f && _loop.isPlaying && _loop.volume < .01f) _loop.Stop();
        }
    }
}
