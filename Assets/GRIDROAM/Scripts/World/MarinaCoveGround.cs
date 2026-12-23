using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Ground of the marina cove (water and boardwalk, see OuterIslandExpansion.BuildPasakoyMarinaZone).
    /// The street layout was drawn without the cove, so streets are ended at its shore and houses kept out of it,
    /// in the world and on the map alike.
    /// </summary>
    public static class MarinaCoveGround
    {
        private const float HalfX = 38f, HalfZ = 26.3f, MinStreet = 8f, MaxSlide = 7f;
        private static readonly Vector2 Center = new Vector2(
            OuterIslandExpansion.PasakoyMarinaCenter.x - 44f, OuterIslandExpansion.PasakoyMarinaCenter.z - 50.5f);

        public static float Distance(float x, float z)
        {
            float dx = Mathf.Max(Mathf.Abs(x - Center.x) - HalfX, 0f), dz = Mathf.Max(Mathf.Abs(z - Center.y) - HalfZ, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Adds the parts of a street (x0, z0, x1, z1) that stay at least <paramref name="clear"/> away. False: untouched.</summary>
        public static bool ClipStreet(float x0, float z0, float x1, float z1, float clear, List<Vector4> parts)
        {
            parts.Clear();
            float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            int n = Mathf.Max(1, Mathf.CeilToInt(len * 2f)), from = -1;
            bool cut = false;
            for (int i = 0; i <= n + 1; i++)
            {
                bool free = i <= n && Distance(Mathf.Lerp(x0, x1, i / (float)n), Mathf.Lerp(z0, z1, i / (float)n)) >= clear;
                if (i <= n && !free) cut = true;
                if (free && from < 0) from = i;
                if (free || from < 0) continue;
                float a = from / (float)n, b = (i - 1) / (float)n;
                if ((b - a) * len >= MinStreet)
                    parts.Add(new Vector4(Mathf.Lerp(x0, x1, a), Mathf.Lerp(z0, z1, a), Mathf.Lerp(x0, x1, b), Mathf.Lerp(z0, z1, b)));
                from = -1;
            }
            return cut;
        }

        /// <summary>Slides a house that only touches the shore along its street; false when it stands in the cove.</summary>
        public static bool TryKeepHouse(ref float x, ref float z, float yaw, float w, float d)
        {
            float a = yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float hx = (Mathf.Abs(c) * w + Mathf.Abs(s) * d) * 0.5f, hz = (Mathf.Abs(s) * w + Mathf.Abs(c) * d) * 0.5f;
            for (float slide = 0f; slide <= MaxSlide; slide += 0.5f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = x + c * slide * side, pz = z - s * slide * side;
                    if (Mathf.Abs(px - Center.x) < HalfX + hx && Mathf.Abs(pz - Center.y) < HalfZ + hz) continue;
                    x = px; z = pz;
                    return true;
                }
            return false;
        }
    }
}
