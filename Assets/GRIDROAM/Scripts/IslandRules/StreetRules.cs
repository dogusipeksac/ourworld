using System;

namespace OurWorld.IslandRules
{
    public enum Role { Commute, Shop, Stroll, Traffic, Tea, Cat, Gull }
    public enum Ground { Asphalt, Paving, Soil, Timber, Water, Sand, Indoor }

    // Pure functions. Hour is game time, speeds are m/s and distances are metres.
    public static class StreetRules
    {
        public static float Unit(float value) => Math.Max(0f, Math.Min(value, 1f));

        public static float DenizSpeed(float metresPerSecond)
        {
            if (metresPerSecond <= 2.25f) return 0.5f * Unit(metresPerSecond / 2.25f);
            return 0.5f + 0.5f * Unit((metresPerSecond - 2.25f) / 2f);
        }

        static float Window(float h, float start, float end)
            => Unit(Math.Min(h - start, end - h) * 2f);

        public static float Demand(Role role, float hour, float wetness)
        {
            float h = (hour % 24f + 24f) % 24f;
            float am = Window(h, 5.5f, 10f);
            float day = Window(h, 8f, 20.5f);
            float lunch = Window(h, 11.5f, 14.5f);
            float pm = Window(h, 16.5f, 22f);
            float dry = 1f - Unit(wetness);
            switch (role)
            {
                case Role.Commute: return 0.08f + 0.92f * Math.Max(am, 0.76f * pm);
                case Role.Shop: return 0.60f * day + 0.40f * lunch;
                case Role.Stroll: return (0.2f * day + 0.8f * pm) * (0.35f + 0.65f * dry);
                case Role.Traffic: return 0.25f + 0.75f * Math.Max(Math.Max(am, pm), 0.65f * day + 0.35f * lunch);
                case Role.Tea: return Window(h, 7f, 23f) * (0.55f + 0.45f * Math.Max(pm, lunch));
                case Role.Cat: return (0.45f + 0.55f * Math.Max(am, pm)) * (0.5f + 0.5f * dry);
                default: return Window(h, 5.5f, 20.5f) * (0.6f + 0.4f * dry);
            }
        }

        public static int TrafficLimit(int capacity, float hour)
            => capacity <= 0 ? 0 : Math.Max(1, (int)(capacity * Demand(Role.Traffic, hour, 0) + 0.5f));

        // Distance measured from the front bumper. Caller has already selected the correct lane.
        public static float ApproachSpeed(float cruise, float gap, bool redOrAmber, bool occupied, bool reserved)
        {
            if (!(redOrAmber || occupied || reserved)) return cruise;
            return Math.Min(cruise, (float)Math.Sqrt(2f * 3.5f * Math.Max(0f, gap - 1.5f)));
        }

        public static float SlipDegrees(float lateral, float forward)
            => (float)(Math.Atan2(Math.Abs(lateral), Math.Max(1f, Math.Abs(forward))) * 180d / Math.PI);

        public static float BoostTarget(float rpm, float pedal, bool canDrive)
            => canDrive ? Unit((rpm - 1700f) / 1900f) * Unit(pedal) : 0f;

        public static int OtherIndex(int count, int last, int draw)
        {
            if (count <= 1) return 0;
            return draw >= last && last >= 0 && last < count ? draw + 1 : draw;
        }
    }
}
