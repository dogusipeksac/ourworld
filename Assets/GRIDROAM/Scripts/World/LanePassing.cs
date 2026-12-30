using System.Collections.Generic;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// How a traffic car gets by something that stands in its lane (a car somebody left there, a crate): it waits a moment, looks whether
    /// the other lane is empty, swings out, passes and returns. Never past a queue, a red light, a person or an animal.
    /// </summary>
    public sealed class LanePassing
    {
        private const float Shift = 2.7f, HalfCar = 2.25f, LookFar = 55f;

        /// <summary>Cars that a traffic system drives. They move on by themselves, so nobody overtakes them.</summary>
        private static readonly Dictionary<Transform, Motion> Driven = new Dictionary<Transform, Motion>();
        private sealed class Motion { public Vector3 At; public float Time = -9f; public bool Moving = true; }
        private static readonly Collider[] Hits = new Collider[24];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Driven.Clear();

        public static void Register(Transform car) { if (car != null && !Driven.ContainsKey(car)) Driven[car] = new Motion(); }
        public static void Unregister(Transform car) { if (!ReferenceEquals(car, null)) Driven.Remove(car); }

        /// <summary>Metres to the left of the own lane.</summary>
        public float Side { get; private set; }
        public bool Passing { get; private set; }
        /// <summary>What is being passed; the look ahead leaves it out.</summary>
        public Transform Around { get; private set; }
        private float _wait; private Vector3 _end, _stood;

        public void Reset() { Side = 0f; Passing = false; Around = null; _wait = 0f; }

        /// <summary>Call once a frame. <paramref name="straight"/>: metres of straight road ahead. <paramref name="moved"/>: metres driven in the last frame.</summary>
        public void Step(Transform self, Vector3 dir, Collider blocker, bool blocked, float straight, float moved, float dt)
        {
            Vector3 left = Vector3.Cross(dir, Vector3.up);
            if (!Passing)
            {
                Side = Mathf.MoveTowards(Side, 0f, moved * .6f);
                float patience = blocked ? Patience(blocker) : 0f;
                if (patience > 0f && (blocker.bounds.center - _stood).sqrMagnitude > .0025f) { _stood = blocker.bounds.center; patience = 0f; }     // it is moving
                _wait = patience > 0f ? _wait + dt : 0f;
                if (patience <= 0f || _wait < patience || Side > .05f) return;
                _wait = patience - .5f;     // look again in half a second
                if (Room(self, dir, left, blocker, straight)) Passing = true;
                return;
            }
            bool beside = Around != null && Vector3.Dot(_end - self.position, dir) > 0f;
            // Back into the lane only where it is empty: a second car can stand behind the first.
            if (!beside && Free(self, dir, self.position - left * Side, -HalfCar - .5f, 9f, .95f, null)) { Passing = false; Around = null; return; }
            Side = Mathf.MoveTowards(Side, Shift, moved * .8f);
        }

        /// <summary>Seconds to wait behind it before going round it; 0 when it has to be waited for.</summary>
        private static float Patience(Collider c)
        {
            if (c == null) return 0f;
            AmbientTrafficManager.ColliderMeta m = AmbientTrafficManager.GetColliderMeta(c);
            if (m.IsPedestrian || m.IsAnimalOrPed || m.IsPlayerOrCyclist) return 0f;
            if (!m.IsVehicle) return c.attachedRigidbody == null || c.attachedRigidbody.linearVelocity.sqrMagnitude < .1f ? 1.5f : 0f;
            if (m.VehicleTransform == null || Driven.ContainsKey(m.VehicleTransform) || m.VehicleTransform.GetComponentInParent<IslandBusSystem>() != null) return 0f;
            if (m.Sedan == null) return 1.5f;
            return m.Sedan.SpeedKmh > 2f ? 0f : m.Sedan.IsPlayerDriving ? 4f : 1.5f;
        }

        private bool Room(Transform self, Vector3 dir, Vector3 left, Collider blocker, float straight)
        {
            AmbientTrafficManager.ColliderMeta m = AmbientTrafficManager.GetColliderMeta(blocker);
            Bounds b = blocker.bounds;
            Vector3 centre = m.IsVehicle ? m.VehicleTransform.position : b.center;
            float half = m.IsVehicle ? 2.6f : Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;
            float end = Vector3.Dot(centre - self.position, dir) + half + HalfCar + .6f;
            if (end > 28f || straight < end + 7f) return false;
            Around = m.IsVehicle ? m.VehicleTransform : blocker.transform;
            if (!Free(self, dir, self.position + left * Shift, HalfCar, end + 5f, 1f, Around) || Oncoming(self, dir, left)) { Around = null; return false; }
            _end = self.position + dir * end;
            return true;
        }

        private static bool Oncoming(Transform self, Vector3 dir, Vector3 left)
        {
            foreach (Transform o in Driven.Keys)
            {
                if (o == null || o == self || !o.gameObject.activeInHierarchy) continue;
                Vector3 d = o.position - self.position; float along = Vector3.Dot(d, dir), side = Vector3.Dot(d, left);
                if (along > -2f && along < LookFar && side > .8f && side < 5.5f) return true;
            }
            int n = Physics.OverlapBoxNonAlloc(self.position + dir * (LookFar * .5f) + left * Shift + Vector3.up * .9f, new Vector3(.9f, .4f, LookFar * .5f), Hits, Quaternion.LookRotation(dir), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                AmbientTrafficManager.ColliderMeta m = AmbientTrafficManager.GetColliderMeta(Hits[i]);
                if (m.IsVehicle && m.VehicleTransform != self && (m.Sedan == null || m.Sedan.SpeedKmh > 2f)) return true;
            }
            return false;
        }

        private static bool Free(Transform self, Vector3 dir, Vector3 lane, float from, float to, float half, Transform skip)
        {
            Vector3 mid = lane + dir * ((from + to) * .5f) + Vector3.up * .95f;
            int n = Physics.OverlapBoxNonAlloc(mid, new Vector3(half, .55f, (to - from) * .5f), Hits, Quaternion.LookRotation(dir), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (n >= Hits.Length) return false;
            for (int i = 0; i < n; i++)
            {
                Collider c = Hits[i];
                if (c == null || c.transform.IsChildOf(self) || (skip != null && c.transform.IsChildOf(skip))) continue;
                if (AmbientTrafficManager.GetColliderMeta(c).IsGroundOrRoadName) continue;
                return false;
            }
            return true;
        }

        private static bool IsMoving(Transform t, Motion m)
        {
            float gone = Time.time - m.Time;
            if (gone < .25f) return m.Moving;
            m.Moving = gone > 1f || (t.position - m.At).sqrMagnitude > .04f; m.At = t.position; m.Time = Time.time;
            return m.Moving;
        }

        /// <summary>Somebody comes the other way and will be in the junction: who turns left lets them through first.</summary>
        public static bool MustLetThrough(Transform self, Vector3 dir, bool alsoStanding)
        {
            Vector3 left = Vector3.Cross(dir, Vector3.up); bool any = false;
            foreach (KeyValuePair<Transform, Motion> o in Driven)
            {
                if (o.Key == null || o.Key == self || !o.Key.gameObject.activeInHierarchy) continue;
                Vector3 d = o.Key.position - self.position; float along = Vector3.Dot(d, dir), side = Vector3.Dot(d, left);
                if (along < -5f || along > 30f || side < 1f || side > 5.5f || Vector3.Dot(o.Key.forward, dir) > -.8f) continue;
                if (IsMoving(o.Key, o.Value) || along < 9f || alsoStanding) any = true;
            }
            return any;
        }

        /// <summary>Two cars whose ways cross stop for each other for good unless one of them has the right of way.</summary>
        public static bool GoesFirst(Transform self, Vector3 dir, Transform other)
        {
            if (other == null || !Driven.ContainsKey(other)) return false;
            Vector3 f = other.forward, d = self.position - other.position; f.y = d.y = 0f;
            if (Mathf.Abs(Vector3.Dot(f, dir)) > .7f || d.sqrMagnitude < 4.6f * 4.6f) return false;
            if (Vector3.Dot(f, d.normalized) < .5f) return false;       // it is not held up by this one
            return self.GetInstanceID() < other.GetInstanceID();
        }
    }
}
