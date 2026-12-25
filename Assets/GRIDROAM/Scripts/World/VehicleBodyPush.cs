using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Keeps people out of car bodies. Cars that are moved by code (traffic, police, rivals) slide over a standing person without
    /// a contact, because the physics engine never moves a character for a kinematic body: whoever ends up inside is put
    /// back outside here, on the nearest side that is free.
    /// </summary>
    public static class VehicleBodyPush
    {
        private static readonly Collider[] Hits = new Collider[16];
        private static readonly Collider[] Free = new Collider[8];

        /// <summary>
        /// The way out of a car's box for a person standing at <paramref name="p"/> (both in the car's own axes, metres).
        /// <paramref name="rank"/> 0 is the nearest side, 3 the farthest. False when the person is already outside.
        /// </summary>
        public static bool WayOut(Vector2 p, Vector2 half, float radius, int rank, out Vector2 move)
        {
            move = Vector2.zero;
            float hx = half.x + radius, hz = half.y + radius;
            if (Mathf.Abs(p.x) >= hx || Mathf.Abs(p.y) >= hz) return false;
            // beyond the corner of the body the round person is already clear
            float cx = Mathf.Abs(p.x) - half.x, cz = Mathf.Abs(p.y) - half.y;
            if (cx > 0f && cz > 0f && cx * cx + cz * cz >= radius * radius) return false;

            float right = hx - p.x, left = hx + p.x, front = hz - p.y, back = hz + p.y;
            for (int i = 0; ; i++)
            {
                float best = Mathf.Min(Mathf.Min(right, left), Mathf.Min(front, back));
                if (best == right) { move = new Vector2(best, 0f); right = float.MaxValue; }
                else if (best == left) { move = new Vector2(-best, 0f); left = float.MaxValue; }
                else if (best == front) { move = new Vector2(0f, best); front = float.MaxValue; }
                else { move = new Vector2(0f, -best); back = float.MaxValue; }
                if (i >= rank) return true;
            }
        }

        /// <summary>A block the size of a car, van or bus on a rigidbody. Thin parts (bus walls, lift doors, decks) are not.</summary>
        public static bool IsCarBody(Collider c, out BoxCollider box)
        {
            box = c as BoxCollider;
            if (box == null || box.isTrigger || !box.enabled || box.attachedRigidbody == null) return false;
            Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
            return Mathf.Abs(size.x) > 1.3f && Mathf.Abs(size.x) < 3.4f && Mathf.Abs(size.z) > 2.2f && Mathf.Abs(size.z) < 14f && Mathf.Abs(size.y) > .6f;
        }

        /// <summary>How far a person has to be moved to stand outside of the car they are in; false when they are in none.</summary>
        public static bool Find(Vector3 feet, float radius, float height, Transform self, out Vector3 move, out Rigidbody car)
        {
            move = Vector3.zero;
            car = null;
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (radius + .1f), feet + Vector3.up * (height - radius), radius,
                Hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!IsCarBody(Hits[i], out BoxCollider box)) continue;
                Rigidbody body = box.attachedRigidbody;
                if (self != null && (self.IsChildOf(body.transform) || body.transform.IsChildOf(self))) continue; // the driver
                Transform t = box.transform;
                Vector3 scale = t.lossyScale;
                Vector3 half = Vector3.Scale(box.size, scale) * .5f;
                half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
                Vector3 center = t.TransformPoint(box.center);
                if (feet.y > center.y + half.y - .3f) continue; // standing on it

                Vector3 right = Vector3.ProjectOnPlane(t.right, Vector3.up).normalized;
                Vector3 forward = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
                if (right == Vector3.zero || forward == Vector3.zero) continue;
                Vector3 d = feet - center;
                var local = new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, forward));
                for (int rank = 0; rank < 4; rank++)
                {
                    if (!WayOut(local, new Vector2(half.x, half.z), radius, rank, out Vector2 m)) break;
                    Vector3 w = right * m.x + forward * m.y;
                    if (car == null) { move = w; car = body; } // no free side: at least towards the nearest one
                    if (!IsFree(feet + w, radius * .9f, height, self, body)) continue;
                    move = w;
                    car = body;
                    return true;
                }
            }
            return car != null;
        }

        private static bool IsFree(Vector3 feet, float radius, float height, Transform self, Rigidbody car)
        {
            int n = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (radius + .35f), feet + Vector3.up * (height - radius), radius,
                Free, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Free[i];
                if (c.attachedRigidbody == car || (self != null && c.transform.IsChildOf(self))) continue;
                return false;
            }
            return true;
        }
    }
}
