using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Vehicle
{
    /// <summary>
    /// Somebody hit by a car: flies ahead of the bonnet, comes down, slides on, lies there and gets up. Works for everybody who has a body,
    /// whatever script moves them otherwise: it runs after that script and has the last word until the person stands again.
    /// </summary>
    [DefaultExecutionOrder(9000)]
    public sealed class StruckPerson : MonoBehaviour
    {
        private const float Gravity = 14f, SlideBrake = 7.5f;
        private static readonly RaycastHit[] Hits = new RaycastHit[12];

        private ProceduralHumanoid _body;
        private Vector3 _pos, _vel, _home;
        private float _yaw, _spin, _down;
        private bool _flying, _walksHome;

        public bool Busy => enabled && (_flying || _down > 0f);

        /// <summary>Throws the person and returns how long they are down; 0 when they are still down from the last hit.</summary>
        public static float Throw(Transform person, ProceduralHumanoid body, Vector3 carPos, Vector3 carVelocity, float speedKmh, bool walksHome = false)
        {
            if (person == null) return 0f;
            bool wasEnabled;
            if (!person.TryGetComponent(out StruckPerson s))
            {
                s = person.gameObject.AddComponent<StruckPerson>();
                wasEnabled = false;
            }
            else
            {
                if (s.Busy) return 0f;
                wasEnabled = s.enabled;
            }

            Vector3 ahead = carVelocity; ahead.y = 0f;
            Vector3 away = person.position - carPos; away.y = 0f;
            ahead = ahead.sqrMagnitude > .04f ? ahead.normalized : away.sqrMagnitude > .001f ? away.normalized : person.forward;
            Vector3 side = Vector3.Cross(Vector3.up, ahead);
            float lateral = Vector3.Dot(away, side), speed = speedKmh / 3.6f;
            // A little faster than the car, so the bonnet does not catch up in the air, and off to the side they were hit on
            s._vel = ahead * Mathf.Clamp(speed * 1.08f, 1.8f, 24f)
                     + side * ((lateral < 0f ? -1f : 1f) * Mathf.Clamp(speed * .2f + Mathf.Abs(lateral) * 1.5f, .8f, 4.5f))
                     + Vector3.up * Mathf.Clamp(speed * .26f, .9f, 5.5f);
            s._body = body;
            s._pos = person.position;
            if (!wasEnabled) s._home = person.position;
            s._walksHome = walksHome;
            s._flying = true;
            s._yaw = Quaternion.LookRotation(-ahead).eulerAngles.y;
            s._spin = (lateral < 0f ? -1f : 1f) * Mathf.Clamp(speed * 14f, 0f, 300f);
            s._down = Mathf.Clamp(3f + speedKmh * .045f, 3.2f, 6.5f);
            s.enabled = true;
            body?.PlayKnockdown(s._down);
            return s._down;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _down -= dt;
            Vector3 flat = new Vector3(_vel.x, 0f, _vel.z);
            if (_flying || flat.sqrMagnitude > .01f)
            {
                float step = flat.magnitude * dt;
                if (step > .0001f && Solid(_pos + Vector3.up * (_flying ? .8f : .45f), flat / flat.magnitude, step + .05f, .25f, out RaycastHit wall) && wall.normal.y < .6f)
                {
                    // Against a wall or a parked car: falls down in front of it
                    Vector3 bounce = Vector3.Reflect(flat, new Vector3(wall.normal.x, 0f, wall.normal.z).normalized) * .15f;
                    _vel = new Vector3(bounce.x, Mathf.Min(_vel.y, 0f), bounce.z);
                }
                else _pos += flat * dt;

                float ground = Floor();
                if (_flying)
                {
                    _vel.y -= Gravity * dt;
                    _pos.y += _vel.y * dt;
                    _yaw += _spin * dt;
                    if (_pos.y <= ground && _vel.y < 0f)
                    {
                        _pos.y = ground;
                        if (_vel.y < -3.2f) _vel = new Vector3(_vel.x * .7f, -_vel.y * .25f, _vel.z * .7f);
                        else { _flying = false; _vel.y = 0f; }
                        _spin *= .4f;
                    }
                }
                else
                {
                    _pos.y = Mathf.MoveTowards(_pos.y, ground, 6f * dt);
                    flat = Vector3.MoveTowards(flat, Vector3.zero, SlideBrake * dt);
                    _vel = flat;
                    _yaw += _spin * dt;
                    _spin = Mathf.MoveTowards(_spin, 0f, 400f * dt);
                }
            }

            if (_down <= 0f && !_flying)
            {
                if ((transform.position - _pos).sqrMagnitude > 2.25f) { enabled = false; return; }
                Vector3 back = _home - _pos; back.y = 0f;
                // Whoever has a place of their own goes back to it; the others walk on from here
                if (!_walksHome || back.sqrMagnitude < .05f || _down < -20f) { if (_walksHome) transform.position = _home; enabled = false; return; }
                _pos += Vector3.ClampMagnitude(back, 1.4f * dt);
                _pos.y = Floor();
                _yaw = Mathf.MoveTowardsAngle(_yaw, Quaternion.LookRotation(back).eulerAngles.y, 360f * dt);
                _body?.SetLocomotion(1.4f, true, 0f);
            }
            else _body?.SetLocomotion(0f, !_flying, _flying ? _vel.y : 0f);
            transform.SetPositionAndRotation(_pos, Quaternion.Euler(0f, _yaw, 0f));
        }

        private void OnDisable() => enabled = false;

        private float Floor()
        {
            int n = Physics.RaycastNonAlloc(_pos + Vector3.up * 1f, Vector3.down, Hits, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float y = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
                if (Hits[i].normal.y > .5f && Hits[i].point.y > y && !Passes(Hits[i].collider)) y = Hits[i].point.y;
            return float.IsNegativeInfinity(y) ? _home.y : y;
        }

        private bool Solid(Vector3 from, Vector3 dir, float length, float radius, out RaycastHit best)
        {
            best = default;
            int n = Physics.SphereCastNonAlloc(from, radius, dir, Hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float near = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (Hits[i].distance > 0f && Hits[i].distance < near && !Passes(Hits[i].collider)) { near = Hits[i].distance; best = Hits[i]; }
            return near < float.MaxValue;
        }

        /// <summary>People, and whatever is moving: the car that hit them is on top of them for a moment.</summary>
        private bool Passes(Collider c)
        {
            if (c.transform.IsChildOf(transform) || NpcSmartNavigation.IsPerson(c)) return true;
            Rigidbody rb = c.attachedRigidbody;
            return rb != null && !rb.isKinematic && rb.linearVelocity.sqrMagnitude > 1f;
        }
    }
}
