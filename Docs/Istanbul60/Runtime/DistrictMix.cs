using System;
using UnityEngine;
using UnityEngine.Audio;
using OurWorld.World;

namespace OurWorld.Istanbul
{
    public sealed class DistrictMix : MonoBehaviour
    {
        [Serializable]
        public struct Layer
        {
            public AudioSource source;
            [Min(1f)] public float radius;
            [Range(0f, 1f)] public float day, night;
        }

        [SerializeField] AudioMixer mixer;
        [SerializeField] Transform listener;
        [SerializeField] Layer[] layers = Array.Empty<Layer>();
        public bool Phone, Dialogue;
        float duck;
        float next;

        void Update()
        {
            float target = Phone || Dialogue ? -9f : 0f;
            if (mixer && duck != target)
            {
                duck = Mathf.MoveTowards(duck, target, Time.unscaledDeltaTime * (target < duck ? 90f : 18f));
                mixer.SetFloat("StreetDuckDb", duck);
            }

            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.05f;
            float night = DayNightCycle.Instance ? DayNightCycle.Instance.NightFactor : 0f;
            for (int i = 0; i < layers.Length; i++)
            {
                ref Layer layer = ref layers[i];
                var source = layer.source;
                if (!source || !source.clip) continue;
                float d2 = listener ? (source.transform.position - listener.position).sqrMagnitude : float.MaxValue;
                float radius = Mathf.Max(1f, layer.radius);
                float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, d2 / (radius * radius)));
                float gain = Time.timeScale > 0f && !AudioListener.pause ?
                    weight * Mathf.Lerp(layer.day, layer.night, night) : 0f;
                if (gain < 0.002f) gain = 0f;
                if (!source.isPlaying)
                {
                    if (gain == 0f) continue;
                    source.volume = 0f;
                    source.loop = true;
                    source.Play();
                }
                source.volume = Mathf.MoveTowards(source.volume, gain, 0.014f);
                if (source.volume == 0f && gain == 0f) source.Stop();
            }
        }

        void OnDisable()
        {
            if (mixer && duck != 0f) mixer.ClearFloat("StreetDuckDb");
            duck = 0f;
            for (int i = 0; i < layers.Length; i++)
                if (layers[i].source) layers[i].source.Stop();
        }
    }
}
