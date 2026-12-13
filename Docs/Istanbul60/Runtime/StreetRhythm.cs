using System;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Istanbul
{
    // Only for optional background tableaux, never for mission actors or real passengers.
    public sealed class StreetRhythm : MonoBehaviour
    {
        [Serializable]
        public struct Slot
        {
            public Role role;
            public GameObject group;
            public Renderer[] renderers;
            [Range(0.01f, 1f)] public float threshold;
        }

        [SerializeField] Transform observer;
        [SerializeField] Slot[] slots = Array.Empty<Slot>();
        int cursor;
        float next;

        void Start()
        {
            if (!observer || !DayNightCycle.Instance) return;
            for (int i = 0; i < slots.Length; i++) Refresh(true);
        }

        void Update()
        {
            if (!observer || slots.Length == 0 || Time.time < next || !DayNightCycle.Instance) return;
            next = Time.time + 0.1f;
            Refresh(false);
        }

        void Refresh(bool initial)
        {
            if (cursor >= slots.Length) cursor = 0;
            ref Slot slot = ref slots[cursor++];
            if (!slot.group || slot.renderers == null || slot.renderers.Length == 0) return;
            float d2 = (observer.position - slot.group.transform.position).sqrMagnitude;
            if (!initial && d2 < 18f * 18f) return;
            var weather = NeighborhoodWeatherSystem.Instance;
            float demand = StreetRules.Demand(slot.role, DayNightCycle.Instance.CurrentHour,
                weather ? weather.Wetness01 : 0f);
            bool wasActive = slot.group.activeSelf;
            bool wanted = d2 < (wasActive ? 110f * 110f : 95f * 95f)
                && demand >= Mathf.Max(0.01f, slot.threshold - (wasActive ? 0.06f : 0f));
            if (wanted == wasActive) return;
            if (!initial && wasActive)
            {
                for (int i = 0; i < slot.renderers.Length; i++)
                    if (slot.renderers[i] && slot.renderers[i].isVisible) return;
            }
            else if (!initial)
            {
                // Inactive renderer.isVisible cannot tell whether it would pop into view.
                if (Vector3.Dot(observer.forward, slot.group.transform.position - observer.position) > -3f) return;
            }
            slot.group.SetActive(wanted);
        }
    }
}
