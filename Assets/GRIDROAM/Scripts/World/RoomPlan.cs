using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>What stands where on the ground floor of a walk-in house, in the house's own axes: used to put furniture where there is room.</summary>
    public sealed class RoomPlan
    {
        public struct Flight
        {
            public bool Found, AlongX;
            /// <summary>+1 climbs towards +X/+Z, -1 towards -X/-Z.</summary>
            public float Sign;
            /// <summary>First step's edge along the climb, centre line across it, length on the floor.</summary>
            public float Start, Across, Run;

            public Vector3 At(float t, float y) { float a = Start + Sign * Run * t; return AlongX ? new Vector3(a, y, Across) : new Vector3(Across, y, a); }
            public Vector3 Size(float along, float height, float across) => AlongX ? new Vector3(along, height, across) : new Vector3(across, height, along);
            public Vector3 Dir => AlongX ? new Vector3(Sign, 0f, 0f) : new Vector3(0f, 0f, Sign);
        }

        public readonly Bounds Room;
        public readonly List<Bounds> Solid = new List<Bounds>();
        /// <summary>Floor that must stay free: in front of the street door and inside inner doorways (Hall: the room behind has a second door).</summary>
        public readonly List<(Bounds box, bool hall)> Doors = new List<(Bounds, bool)>();

        public RoomPlan(Transform house, Bounds room, float streetDoorX, Transform except = null)
        {
            Room = room;
            AddDoor(new Bounds(new Vector3(streetDoorX, room.center.y, room.max.z), new Vector3(1.6f, 2f, 0.1f)), 1.7f, false);
            foreach (MeshRenderer r in house.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (except != null && r.transform.IsChildOf(except) || !r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) continue;
                Bounds b = Local(house, r.transform, f.sharedMesh.bounds);
                if (r.name.EndsWith("_Lintel")) { AddDoor(b, 0.55f, r.name.Contains("Hall")); continue; }
                if (r.name == "DoorPanel") continue; // stands open or shut, the floor before it is kept free above
                if (b.size.x > 5f && b.size.z > 5f || b.size.y < 0.12f && !r.name.StartsWith("Step_") || !b.Intersects(room)) continue;
                if (b.max.y < room.min.y + 0.12f || b.min.y > room.max.y) continue;
                Solid.Add(b);
            }
            // Stairs already built: the floor one steps on them from stays free as well
            Transform f2 = house.Find("SecondFloor_Walkable"), s0 = f2 != null ? f2.Find("Step_0") : null, s1 = f2 != null ? f2.Find("Step_1") : null;
            if (s0 != null && s1 != null)
            {
                Vector3 back = s0.localPosition - s1.localPosition; back.y = 0f;
                Doors.Add((new Bounds(s0.localPosition + back.normalized * 0.6f + Vector3.up, new Vector3(1.1f, 2f, 1.1f)), false));
            }
        }

        private void AddDoor(Bounds b, float depth, bool hall)
        {
            b.SetMinMax(new Vector3(b.min.x, Room.min.y, b.min.z), new Vector3(b.max.x, Room.min.y + 2f, b.max.z));
            b.Expand(b.size.x > b.size.z ? new Vector3(-0.1f, 0f, depth * 2f) : new Vector3(depth * 2f, 0f, -0.1f));
            Doors.Add((b, hall));
        }

        public static Bounds Local(Transform frame, Transform t, Bounds b)
        {
            Matrix4x4 m = frame.worldToLocalMatrix * t.localToWorldMatrix;
            Vector3 e = b.extents, c = m.MultiplyPoint3x4(b.center);
            return new Bounds(c, 2f * new Vector3(Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z, Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z, Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z));
        }

        /// <summary>A free place against a wall for something of this size (front +Z), its back to the wall. Rotation is about Y in the house's axes.</summary>
        public bool FindWallSpot(Vector3 size, out Vector3 floor, out float yaw)
        {
            float y = Room.min.y;
            for (int side = 0; side < 4; side++)
            {
                yaw = side * 90f;
                bool x = side % 2 == 1;                                   // back to the -Z, -X, +Z, +X wall
                float half = size.z * 0.5f + 0.05f, lo = (x ? Room.min.z : Room.min.x) + size.x * 0.5f + 0.05f, hi = (x ? Room.max.z : Room.max.x) - size.x * 0.5f - 0.05f;
                for (float a = lo; a <= hi; a += 0.2f)
                {
                    floor = side == 0 ? new Vector3(a, y, Room.min.z + half) : side == 1 ? new Vector3(Room.min.x + half, y, a) : side == 2 ? new Vector3(a, y, Room.max.z - half) : new Vector3(Room.max.x - half, y, a);
                    var b = new Bounds(floor + Vector3.up * (size.y * 0.5f + 0.05f), x ? new Vector3(size.z, size.y, size.x) : size);
                    if (!Hits(b) && !Doors.Exists(d => d.box.Intersects(b))) return true;
                }
            }
            floor = default; yaw = 0f;
            return false;
        }

        private bool Hits(Bounds b)
        {
            foreach (Bounds s in Solid) if (s.Intersects(b)) return true;
            return false;
        }
    }
}
