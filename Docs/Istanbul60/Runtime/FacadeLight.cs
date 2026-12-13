using System;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Istanbul
{
    // One renderer per combined group of emissive panes, not per window.
    public sealed class FacadeLight : MonoBehaviour
    {
        [Serializable]
        public struct Bank
        {
            public Renderer panes;
            [Range(0.01f, 1f)] public float threshold;
            public bool shop;
        }
        [SerializeField] Bank[] banks = Array.Empty<Bank>();
        [SerializeField] Material cold, warm;
        [SerializeField] int perTick = 4;
        float next;
        int cursor;

        void Update()
        {
            var clock = DayNightCycle.Instance;
            if (!clock || !cold || !warm || Time.time < next) return;
            next = Time.time + 0.2f;
            int count = Mathf.Min(Mathf.Max(1, perTick), banks.Length);
            for (int n = 0; n < count; n++)
            {
                if (cursor >= banks.Length) cursor = 0;
                ref Bank bank = ref banks[cursor++];
                if (!bank.panes) continue;
                float h = clock.CurrentHour;
                float presence = bank.shop ? (h >= 7f && h < 22f ? 1f : 0.02f)
                    : (h >= 0f && h < 5.5f ? 0.17f : 0.82f);
                Material target = clock.NightFactor * presence >= Mathf.Max(0.01f, bank.threshold) ? warm : cold;
                if (bank.panes.sharedMaterial != target) bank.panes.sharedMaterial = target;
            }
        }
    }
}
