using System;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.Istanbul
{
    [CreateAssetMenu(menuName = "OurWorld/Istanbul/Surface Palette")]
    public sealed class SurfacePalette : ScriptableObject
    {
        [Serializable]
        struct Entry
        {
            public PhysicsMaterial material;
            public Ground ground;
        }
        [SerializeField] Entry[] entries = Array.Empty<Entry>();

        // Use collider.sharedMaterial. Reading collider.material may clone the material.
        public Ground Resolve(Collider hit)
        {
            if (!hit) return Ground.Asphalt;
            var key = hit.sharedMaterial;
            if (key)
                for (int i = 0; i < entries.Length; i++)
                    if (entries[i].material == key) return entries[i].ground;
            return Ground.Asphalt;
        }

        public VehicleRoadSurface Road(Collider hit)
        {
            switch (Resolve(hit))
            {
                case Ground.Paving: return VehicleRoadSurface.Cobblestone;
                case Ground.Soil: return VehicleRoadSurface.OffroadGrass;
                case Ground.Sand: return VehicleRoadSurface.Sand;
                default: return VehicleRoadSurface.Asphalt;
            }
        }
    }
}
