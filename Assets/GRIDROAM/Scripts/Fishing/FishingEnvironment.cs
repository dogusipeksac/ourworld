using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Fishing
{
    /// <summary>Snapshot of the conditions fish react to. Pure data so it can be built by tests.</summary>
    public struct FishingConditions
    {
        public float Hour, SurfaceTemp, Clarity, Current, Wind, MoonLight, Rain;
        public int Season;               // 0 spring .. 3 winter
        public int Weather;              // 0 clear, 1 overcast, 2 rain
        public Vector2 CurrentDir;       // xz

        public bool IsNight => Hour < 5.5f || Hour > 20.5f;
        public float TempAt(float depth) => Mathf.Max(3f, SurfaceTemp - depth * FishingCatalog.Tuning.depthCoolingPerM * (Season == 1 ? 1f : .5f));
        /// <summary>0 night .. 1 full day; drives shadows and lure visibility.</summary>
        public float Light => Mathf.Clamp01(Mathf.InverseLerp(5f, 8f, Hour)) * Mathf.Clamp01(Mathf.InverseLerp(21f, 18f, Hour)) * (Weather == 0 ? 1f : .65f);
    }

    public static class FishingEnvironment
    {
        public static FishingConditions Sample(LocationDef loc)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            float hour = DayNightCycle.Instance != null ? DayNightCycle.Instance.CurrentHour : 12f;
            int weather = NeighborhoodWeatherSystem.Instance == null ? 0 : NeighborhoodWeatherSystem.Instance.CurrentWeather switch
            {
                NeighborhoodWeatherState.SummerShower => 2,
                NeighborhoodWeatherState.BreezyOvercast => 1,
                _ => 0
            };
            Vector3 w = IslandLivingSoundscape.WindDirection;
            return Build(loc, d != null ? d.gameDayCount : 0, hour, weather, IslandLivingSoundscape.WindStrength01, new Vector2(w.x, w.z));
        }

        public static FishingConditions Build(LocationDef loc, int day, float hour, int weather, float wind, Vector2 windDir)
        {
            FishingTuning t = FishingCatalog.Tuning;
            int seasonDays = Mathf.Max(1, t.seasonDays);
            int season = Mathf.Max(0, day) / seasonDays % 4;
            float intoSeason = (day % seasonDays + hour / 24f) / seasonDays;
            float[] table = loc.IsSalt ? t.seaSeasonTemp : t.freshSeasonTemp;
            // Season values sit mid-season; blend toward the neighbouring one so nothing jumps overnight.
            int other = intoSeason < .5f ? (season + 3) % 4 : (season + 1) % 4;
            float temp = Mathf.Lerp(table[season], table[other], Mathf.Abs(intoSeason - .5f));
            temp += Mathf.Sin((hour - 9f) / 24f * Mathf.PI * 2f) * (loc.IsSalt ? t.diurnalSea : t.diurnalFresh);
            temp += loc.tempOffset - (weather == 2 ? t.rainCooling : weather == 1 ? t.overcastCooling : 0f);

            float phase = Mathf.Repeat((day + hour / 24f) / t.moonCycleDays, 1f);
            float full = .5f - .5f * Mathf.Cos(phase * Mathf.PI * 2f);
            float tide = loc.IsSalt ? Mathf.Sin((day * 24f + hour) / 12.4f * Mathf.PI * 2f) * t.tideCurrent * Mathf.Lerp(.6f, 1f, Mathf.Abs(full - .5f) * 2f) : 0f;
            Vector2 dir = windDir.sqrMagnitude > .001f ? windDir.normalized : Vector2.right;
            return new FishingConditions
            {
                Hour = hour, Season = season, Weather = weather, Wind = wind, MoonLight = full,
                Rain = weather == 2 ? 1f : 0f, SurfaceTemp = Mathf.Max(3f, temp),
                Clarity = Mathf.Clamp(loc.clarity + (weather == 2 ? t.rainClarity : 0f) + wind * t.windClarity, .05f, 1f),
                Current = loc.current * (1f + tide), CurrentDir = dir
            };
        }

        /// <summary>How willing a species is to feed right now, roughly 0..2.</summary>
        public static float Activity(FishSpeciesDef s, in FishingConditions c, float depth)
        {
            float a = TimeOfDay(s.activity, c.Hour);
            a *= s.weather[c.Weather] * s.season[c.Season];
            float temp = c.TempAt(depth);
            float off = temp < s.tempMin ? s.tempMin - temp : temp > s.tempMax ? temp - s.tempMax : 0f;
            a *= Mathf.Max(.12f, Mathf.Exp(-off * off / 40f));
            a *= 1f + s.moon * (c.IsNight ? c.MoonLight : c.MoonLight * .3f);
            return a;
        }

        private static float TimeOfDay(float[] v, float h)
        {
            // Bumps for dawn (6:30) and dusk (19:00) over a day/night base.
            float dayness = Mathf.Clamp01(Mathf.InverseLerp(5f, 8f, h)) * Mathf.Clamp01(Mathf.InverseLerp(21f, 18f, h));
            float baseline = Mathf.Lerp(v[3], v[1], dayness);
            float dawn = Mathf.Clamp01(1f - Mathf.Abs(h - 6.5f) / 2f), dusk = Mathf.Clamp01(1f - Mathf.Abs(h - 19f) / 2f);
            return Mathf.Lerp(Mathf.Lerp(baseline, v[0], dawn), v[2], dusk);
        }

        public static string MoonName(int day, bool en)
        {
            int p = Mathf.RoundToInt(Mathf.Repeat(day / FishingCatalog.Tuning.moonCycleDays, 1f) * 4f) % 4;
            return p switch { 0 => en ? "New moon" : "Yeni ay", 1 => en ? "First quarter" : "İlk dördün", 2 => en ? "Full moon" : "Dolunay", _ => en ? "Last quarter" : "Son dördün" };
        }
    }
}
