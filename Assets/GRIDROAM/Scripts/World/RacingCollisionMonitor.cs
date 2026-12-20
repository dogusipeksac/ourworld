using UnityEngine;

namespace OurWorld.World
{
    public sealed class RacingCollisionMonitor : MonoBehaviour
    {
        public bool Impact { get; private set; }
        private void OnCollisionEnter(Collision collision)
        {
            // Tangential speed alone is not an impact (for example a tyre
            // touching the road while the car is sliding sideways).
            Vector3 velocity = collision.relativeVelocity;
            for (int i = 0; i < collision.contactCount; i++)
            {
                if (Mathf.Abs(Vector3.Dot(velocity, collision.GetContact(i).normal)) > 3f)
                {
                    Impact = true;
                    break;
                }
            }
        }
        public bool ConsumeImpact()
        {
            bool impact = Impact;
            Impact = false;
            return impact;
        }
    }
}
