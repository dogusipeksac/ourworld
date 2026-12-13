using System;
using UnityEngine;

namespace OurWorld.Istanbul
{
    public sealed class FootBank : MonoBehaviour
    {
        [Serializable]
        public class Set
        {
            public Ground ground;
            public AudioClip[] clips;
            [NonSerialized] public int last = -1;
        }

        [SerializeField] Set[] sets = Array.Empty<Set>();
        [SerializeField] AudioSource[] voices = Array.Empty<AudioSource>();
        int cursor;
        System.Random rng;

        void Awake() => rng = new System.Random(GetHashCode());

        // Call once per stride contact, preserving the existing dust / footprint effects.
        public bool Step(Ground ground, float run)
        {
            if (!isActiveAndEnabled || voices.Length == 0) return false;
            for (int i = 0; i < sets.Length; i++)
            {
                Set s = sets[i];
                if (s == null || s.ground != ground || s.clips == null || s.clips.Length == 0) continue;
                int n = s.clips.Length;
                int count = s.last >= 0 && s.last < n && n > 1 ? n - 1 : n;
                int index = StreetRules.OtherIndex(n, s.last, rng.Next(count));
                var source = voices[cursor];
                cursor = (cursor + 1) % voices.Length;
                if (!source || !s.clips[index]) return false;
                s.last = index;
                source.pitch = 0.95f + 0.10f * (float)rng.NextDouble();
                source.clip = s.clips[index];
                source.volume = Mathf.Lerp(0.23f, 0.44f, run) * (0.88f + 0.12f * (float)rng.NextDouble());
                source.Play();
                return true;
            }
            return false;
        }
    }
}
