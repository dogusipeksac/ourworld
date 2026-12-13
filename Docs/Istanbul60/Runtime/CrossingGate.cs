using OurWorld.World;
using UnityEngine;

namespace OurWorld.Istanbul
{
    // Place at the stop stripe, local +Z facing the lane's travel direction.
    // Assign one gate per lane. Only the crossing is probed, not the entire city.
    public sealed class CrossingGate : MonoBehaviour
    {
        [SerializeField] TrafficLightCycler signal;
        [SerializeField] LayerMask pedestrianMask;
        [SerializeField] Vector3 centre = new Vector3(0f, 1f, 2.8f);
        [SerializeField] Vector3 halfSize = new Vector3(2f, 1f, 1.4f);
        public bool Reserved;
        float next, release;
        bool occupied;

        public float Limit(Vector3 front, Vector3 direction, float cruise, out float allowedTravel)
        {
            allowedTravel = float.PositiveInfinity;
            Vector3 local = transform.InverseTransformPoint(front);
            float gap = -local.z;
            if (gap < -0.05f || gap > 55f || Mathf.Abs(local.x) > 1.9f || Mathf.Abs(local.y) > 2.5f ||
                Vector3.Dot(direction, transform.forward) < 0.7f) return cruise;

            if (Time.time >= next)
            {
                next = Time.time + 0.08f;
                if (Physics.CheckBox(transform.TransformPoint(centre), halfSize, transform.rotation,
                        pedestrianMask, QueryTriggerInteraction.Collide)) release = Time.time + 0.35f;
                occupied = Time.time < release;
            }
            bool red = signal && signal.IsRedOrAmber;
            if (red || occupied || Reserved) allowedTravel = Mathf.Max(0f, gap - 1.5f);
            return StreetRules.ApproachSpeed(cruise, gap, red, occupied, Reserved);
        }
    }
}
