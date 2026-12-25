using System;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.IslandRules
{
    // Existing baked and runtime roads share Default physics material. Cache legacy names
    // on first contact only. A fixed number of slots also bounds retention across streaming.
    public static class SurfacePalette
    {
        struct Entry { public Collider collider; public Ground kind; }
        static readonly Entry[] Cache = new Entry[512];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Array.Clear(Cache, 0, Cache.Length);

        public static Ground Resolve(Collider hit)
        {
            if (!hit) return Ground.Asphalt;
            ref Entry entry = ref Cache[(hit.GetHashCode() >> 1) & (Cache.Length - 1)];
            if (!ReferenceEquals(hit, entry.collider))
            {
                entry.collider = hit;
                entry.kind = Classify(hit.name);
            }
            return entry.kind;
        }

        public static Ground Classify(string name)
        {
            bool Has(string token) => name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
            // KilitParke must win over Park. A parking lot is not grass.
            if (Has("parke") || Has("cobble") || Has("plaza") || Has("sidewalk") ||
                Has("promenade") || Has("pavement") || Has("kaldirim")) return Ground.Paving;
            if (Has("wood") || Has("plank") || Has("pier") || Has("deck") || Has("porch") ||
                Has("dock") || Has("bench") || Has("bleacher")) return Ground.Timber;
            if (Has("sand") || Has("beach") || Has("volley") || Has("shore")) return Ground.Sand;
            // Before the indoor words: the car park of the mall is outdoors.
            if (Has("asphalt") || Has("parking")) return Ground.Asphalt;
            if (Has("tile") || Has("marble") || Has("mall") || Has("carpet") || Has("floor") ||
                Has("interior") || Has("shop") || Has("house")) return Ground.Indoor;
            if (Has("grass") || Has("meadow") || Has("lawn") || Has("turf") || Has("farm") ||
                Has("hill") || Has("valley") || Has("pitch") || Has("field") || Has("soil") ||
                Has("dirt") || Has("parkground")) return Ground.Soil;
            return Ground.Asphalt;
        }

        public static VehicleRoadSurface Road(Collider hit) => Resolve(hit) switch
        {
            Ground.Paving => VehicleRoadSurface.Cobblestone,
            Ground.Soil => VehicleRoadSurface.OffroadGrass,
            Ground.Sand => VehicleRoadSurface.Sand,
            _ => VehicleRoadSurface.Asphalt
        };
    }
}
