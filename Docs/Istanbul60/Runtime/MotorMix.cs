using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.Istanbul
{
    // Dedicated audio sources, on a different object from EngineAudio's OnAudioFilterRead.
    public sealed class MotorMix : MonoBehaviour
    {
        [SerializeField] SedanVehicleController car;
        [SerializeField] AudioSource low, high, whistle, impact;
        [SerializeField] AudioClip bump, crash;
        public float Boost;
        float load, nextImpact;

        void OnEnable()
        {
            if (car) car.OnCollisionImpulse += Impact;
        }

        void OnDisable()
        {
            if (car) car.OnCollisionImpulse -= Impact;
            if (low) low.Stop();
            if (high) high.Stop();
            if (whistle) whistle.Stop();
            if (impact) impact.Stop();
            load = Boost = nextImpact = 0f;
        }

        void Update()
        {
            bool active = car && car.IsPlayerDriving && !car.IsEngineFlooded && car.Fuel > 0f &&
                          Time.timeScale > 0f && !AudioListener.pause;
            float rpm = active ? car.EngineRpm : 850f;
            float blend = Mathf.InverseLerp(1650f, 3800f, rpm);
            load = Mathf.MoveTowards(load, active ? Mathf.Clamp01(car.CurrentThrottle) : 0f, Time.unscaledDeltaTime * 6f);
            float gain = active ? 0.18f + 0.19f * load : 0f;
            Mix(low, gain * Mathf.Sqrt(1f - blend), rpm / 1600f);
            Mix(high, gain * Mathf.Sqrt(blend), rpm / 4300f);
            Mix(whistle, active ? 0.11f * Mathf.Clamp01(Boost) : 0f, 0.8f + 0.6f * Boost);
        }

        static void Mix(AudioSource source, float gain, float pitch)
        {
            if (!source || !source.clip) return;
            if (!source.isPlaying)
            {
                if (gain < 0.001f) return;
                source.volume = 0f;
                source.loop = true;
                source.Play();
            }
            source.pitch = Mathf.Clamp(pitch, 0.55f, 2.1f);
            source.volume = Mathf.MoveTowards(source.volume, gain, 3f * Time.unscaledDeltaTime);
            if (source.volume <= 0f && gain <= 0f) source.Stop();
        }

        void Impact(SedanVehicleController sender, float impulse)
        {
            if (!impact || !sender.IsPlayerDriving || impulse < 650f || Time.time < nextImpact) return;
            float value = Mathf.InverseLerp(650f, 8000f, impulse);
            AudioClip clip = value > 0.45f ? crash : bump;
            if (!clip) return;
            nextImpact = Time.time + 0.17f;
            impact.volume = 0.1f + 0.55f * Mathf.Sqrt(value);
            impact.clip = clip;
            impact.Play();
        }
    }
}
