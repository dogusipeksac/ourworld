using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Grass and asphalt share one shader (GRIDROAM/Ground) and two template materials, whichever builder laid the slab.
    /// A builder keeps its own material (names drive wetness, near grass and footsteps); only the look is copied over it.
    /// </summary>
    public static class WorldSurface
    {
        private static Material _grass, _asphalt;

        /// <summary>Turns a lit material that shows a grass or asphalt photo into the shared ground surface. Others are left alone.</summary>
        public static Material Adapt(Material m)
        {
            if (m == null || !m.HasProperty("_BaseMap")) return m;
            Texture map = m.GetTexture("_BaseMap");
            if (map == null) return m;
            string n = map.name;
            bool grass = n == "ph_grass_albedo";
            if (!grass && n != "hamidiye_asphalt_albedo" && n != "ph_asphalt_albedo") return m;

            if (_grass == null) _grass = Resources.Load<Material>("WorldSurface/WS_Grass");
            if (_asphalt == null) _asphalt = Resources.Load<Material>("WorldSurface/WS_Asphalt");
            Material template = grass ? _grass : _asphalt;
            if (template == null) return m;

            Color tint = m.GetColor("_BaseColor");
            Color.RGBToHSV(tint, out _, out float saturation, out _);
            m.shader = template.shader;
            m.CopyPropertiesFromMaterial(template);
            m.enableInstancing = true;
            if (!grass && saturation > .35f) m.SetColor("_BaseColor", tint); // coloured running track, not a road
            return m;
        }
    }
}
