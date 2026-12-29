using OurWorld.World;
using UnityEngine;

namespace OurWorld.Diving
{
    public enum BosphorusHabitat
    {
        ShallowShelf = 0,
        MidSlopeReef = 1,
        WreckPocket = 2,
        DeepChannel = 3
    }

    /// <summary>
    /// Physically believable underwater bathymetry, habitat zones and southward surface/mid-water
    /// current profile for the Istanbul Bosphorus Strait (X: -745..-575, Z: -440..+440).
    /// Provides coastal shallows (-2.05..-4.20m), dramatic sloped basalt drop-offs (-4.20..-15.2m),
    /// a deep central shipping channel (-15.2..-20.8m), grounded islet/pylon shoals and two discovery
    /// pockets (Kiz Kulesi Sunken Taka at -11.2m and Bridge Deep Channel trench at -22.6m).
    /// </summary>
    public static class BosphorusBathymetry
    {
        public const float XMin = -745f;
        public const float XMax = -575f;
        public const float ZMin = -440f;
        public const float ZMax = 440f;
        public const float SurfaceY = 0.08f;

        /// <summary>Kiz Kulesi Sunken Taka discovery pocket (30m west of Uskudar quay).</summary>
        public static readonly Vector2 TakaPocketCenter = new Vector2(-604f, -148f);
        public const float TakaPocketFloorY = -11.2f;

        /// <summary>Deep central channel trench south of the Bosphorus Bridge.</summary>
        public static readonly Vector2 BridgeDeepPocketCenter = new Vector2(-660f, -45f);
        public const float BridgeDeepPocketFloorY = -22.6f;

        /// <summary>Kiz Kulesi rocky islet center — raised shoal keeps the islet grounded underwater.</summary>
        public static readonly Vector2 KizKulesiCenter = new Vector2(-625f, -170f);

        private static readonly Vector2 BridgePylonEast = new Vector2(-610f, 0f);
        private static readonly Vector2 BridgePylonWest = new Vector2(-710f, 0f);

        /// <summary>GLSL-style smoothstep returning 0..1 as x moves from edge0 to edge1.</summary>
        private static float Smooth01(float edge0, float edge1, float x)
        {
            float t = Mathf.InverseLerp(edge0, edge1, x);
            return t * t * (3f - 2f * t);
        }

        /// <summary>True when (x, z) lies inside the Bosphorus Strait channel.</summary>
        public static bool InStrait(float x, float z) => WestShoreIslandExpansion.InStrait(x, z);

        /// <summary>
        /// Exact sculpted seabed elevation (meters, negative below SurfaceY=0.08m) at any Bosphorus coordinate.
        /// Smoothly merges into IslandDesertedOceanBuilder.OceanFloorY (-3.15m) at the north/south strait mouths.
        /// </summary>
        public static float FloorAt(float x, float z)
        {
            float cx = Mathf.Clamp(x, XMin, XMax);
            float cz = Mathf.Clamp(z, ZMin, ZMax);
            float dShore = Mathf.Min(cx - XMin, XMax - cx); // 0m at quay .. 85m at center

            // 1. Cross-strait bathymetry profile:
            //    0..10m: coastal shallow shelf (-2.05m -> -4.20m)
            //    10..36m: dramatic sloped basalt drop-off (-4.20m -> -15.2m)
            //    36..82m: deep central shipping channel (-15.2m -> -20.8m)
            float tShallow = Smooth01(0f, 10f, dShore);
            float tSlope = Smooth01(10f, 36f, dShore);
            float tDeep = Smooth01(36f, 82f, dShore);

            float y = Mathf.Lerp(-2.05f, -4.20f, tShallow);
            y = Mathf.Lerp(y, -15.2f, tSlope);
            y = Mathf.Lerp(y, -20.8f, tDeep);

            // 2. Natural sandbars, current-carved undulations and rock outcrops
            float macro = (Mathf.PerlinNoise(cx * 0.032f + 17.3f, cz * 0.024f + 5.7f) - 0.5f) * 1.40f;
            float micro = (Mathf.PerlinNoise(cx * 0.11f + 41.1f, cz * 0.11f + 63.2f) - 0.5f) * 0.38f;
            float ripple = Mathf.Sin(cx * 0.65f + Mathf.Sin(cz * 0.18f) * 1.8f) * 0.045f;
            float shoreCalm = Smooth01(0f, 6f, dShore);
            y += (macro * shoreCalm) + micro + ripple;

            // 3. Discovery Pocket 1: Kiz Kulesi Sunken Taka sandy basin (-8.2m flat floor + low basalt rim)
            float dTaka = Vector2.Distance(new Vector2(cx, cz), TakaPocketCenter);
            if (dTaka < 24f)
            {
                float rim = Mathf.Exp(-Mathf.Pow((dTaka - 15.5f) / 3.6f, 2f)) * 0.95f;
                y += rim;
                float basinBlend = 1f - Smooth01(8.5f, 14.5f, dTaka);
                y = Mathf.Lerp(y, TakaPocketFloorY + ripple * 0.4f, basinBlend);
            }

            // 4. Discovery Pocket 2: Bridge Deep Channel Trough (-13.8m)
            float dDeep = Vector2.Distance(new Vector2(cx, cz), BridgeDeepPocketCenter);
            if (dDeep < 28f)
            {
                float deepBlend = 1f - Smooth01(9f, 24f, dDeep);
                y = Mathf.Lerp(y, BridgeDeepPocketFloorY + ripple * 0.35f, deepBlend);
            }

            // 5. Grounded rocky shoal under Kiz Kulesi islet (-625, -170) so foundation never floats
            float dKiz = Vector2.Distance(new Vector2(cx, cz), KizKulesiCenter);
            if (dKiz < 27f)
            {
                float shoal = 1f - Smooth01(11.5f, 25.5f, dKiz);
                y = Mathf.Lerp(y, -1.75f + micro * 0.35f, shoal);
            }

            // 6. Grounded stone caisson mounds under the twin Bosphorus suspension bridge pylons
            float dPyE = Vector2.Distance(new Vector2(cx, cz), BridgePylonEast);
            float dPyW = Vector2.Distance(new Vector2(cx, cz), BridgePylonWest);
            float dPy = Mathf.Min(dPyE, dPyW);
            if (dPy < 19f)
            {
                float caisson = 1f - Smooth01(5.5f, 18f, dPy);
                y = Mathf.Lerp(y, -2.05f + micro * 0.3f, caisson);
            }

            // 7. Smooth merge to outer ocean floor (-3.15m) near the north & south ends of the strait
            float absZ = Mathf.Abs(cz);
            if (absZ > 382f)
            {
                float mouthBlend = Smooth01(382f, 438f, absZ);
                y = Mathf.Lerp(y, IslandDesertedOceanBuilder.OceanFloorY, mouthBlend);
            }

            return Mathf.Clamp(y, -24.2f, -1.55f);
        }

        /// <summary>Surface normal of the sculpted Bosphorus seabed via central finite differences.</summary>
        public static Vector3 NormalAt(float x, float z)
        {
            const float e = 0.85f;
            float dx = FloorAt(x - e, z) - FloorAt(x + e, z);
            float dz = FloorAt(x, z - e) - FloorAt(x, z + e);
            return new Vector3(dx, 2f * e, dz).normalized;
        }

        /// <summary>
        /// Realistic Bosphorus upper/mid-layer southward current (-Z) with calm quay eddies and
        /// sheltered discovery pockets. Returns m/s world velocity vector (0.08..0.44 m/s).
        /// </summary>
        public static Vector3 CurrentAt(Vector3 worldPos)
        {
            if (!InStrait(worldPos.x, worldPos.z)) return Vector3.zero;
            float dShore = Mathf.Min(worldPos.x - XMin, XMax - worldPos.x);
            float channelFactor = Smooth01(4f, 34f, dShore);
            float depth = Mathf.Max(0f, SurfaceY - worldPos.y);
            float depthFactor = Mathf.Lerp(1.0f, 0.52f, Mathf.InverseLerp(8f, 22f, depth));

            float dTaka = Vector2.Distance(new Vector2(worldPos.x, worldPos.z), TakaPocketCenter);
            float shelter = Mathf.Lerp(0.32f, 1.0f, Smooth01(7f, 18f, dTaka));

            float speed = Mathf.Lerp(0.08f, 0.44f, channelFactor) * depthFactor * shelter;
            float meander = Mathf.Sin(worldPos.z * 0.025f + worldPos.x * 0.04f) * 0.06f * channelFactor;
            return new Vector3(meander, 0f, -speed);
        }

        /// <summary>Classifies the local Bosphorus habitat for depth-stratified fish, benthic fauna and HUD cues.</summary>
        public static BosphorusHabitat HabitatAt(float x, float z, float y)
        {
            if (Vector2.Distance(new Vector2(x, z), TakaPocketCenter) < 17f)
                return BosphorusHabitat.WreckPocket;
            float floor = FloorAt(x, z);
            if (floor > -5.2f) return BosphorusHabitat.ShallowShelf;
            if (floor > -13.8f) return BosphorusHabitat.MidSlopeReef;
            return BosphorusHabitat.DeepChannel;
        }
    }
}
