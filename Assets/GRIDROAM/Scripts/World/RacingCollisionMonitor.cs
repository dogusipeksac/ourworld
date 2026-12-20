using UnityEngine;

namespace OurWorld.World
{
    public sealed class RacingCollisionMonitor : MonoBehaviour
    {
        public bool Impact { get; private set; }
        private void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude > 3f) Impact = true;
        }
        public bool ConsumeImpact()
        {
            bool impact = Impact;
            Impact = false;
            return impact;
        }
    }
}
