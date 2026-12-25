using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Picks and places the WorldKit apartment archetypes (City_{floors}{style}[S]) for footprint data.
    /// Styles A, B, E carry tiled roofs, C and D flat roofs. Colliders stay with the caller.
    /// </summary>
    public static class CityBlocks
    {
        private const float NominalW = 10.4f, NominalD = 8.4f;
        private static readonly float[] Top = { 0f, 0f, 7.0f, 10.1f, 13.2f, 16.3f };

        // Muted Istanbul stucco: warm creams dominate, one cool and one terracotta tone for rhythm.
        private static readonly Color32[] Walls =
        {
            new Color32(230, 221, 203, 255), new Color32(222, 196, 176, 255), new Color32(212, 201, 176, 255),
            new Color32(182, 199, 205, 255), new Color32(198, 158, 138, 255), new Color32(190, 192, 190, 255),
            new Color32(226, 211, 170, 255), new Color32(203, 211, 194, 255), new Color32(236, 232, 222, 255)
        };

        /// <summary>Front of the building faces the +Z of <paramref name="yaw"/>.</summary>
        public static GameObject Place(Transform parent, Vector3 pos, float yaw, float w, float d, float h, int floors, int palette, bool shop, bool pitchedRoof)
        {
            int n = Mathf.Clamp(floors, 2, 5);
            int hash = Hash(pos);
            string style = pitchedRoof ? (hash % 7 < 3 ? "A" : hash % 7 < 6 ? "B" : "E") : (hash % 2 == 0 ? "C" : "D");
            string model = "City_" + n + style + (shop && n > 2 ? "S" : "");
            int wall = (hash / 11) % 3 == 0 ? 6 + (hash / 37) % 3 : Mathf.Clamp(palette, 0, 5);
            Vector3 scale = new Vector3(w / NominalW, h / Top[n], d / NominalD);
            CityHomes.Register(model, parent.TransformPoint(pos), parent.eulerAngles.y + yaw, w, d, scale, null);
            return WorldKit.Place(model, parent, pos, Quaternion.Euler(0f, yaw, 0f), scale, WorldKit.Tint(Walls[wall], (hash / 5) % 8));
        }

        private static int Hash(Vector3 p)
        {
            unchecked { return (int)(((uint)Mathf.RoundToInt(p.x * 10f) * 73856093u ^ (uint)Mathf.RoundToInt(p.z * 10f) * 19349663u) >> 4) & 0xFFFFFF; }
        }
    }
}
