using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public enum VehicleCareService { Oil, Tyres, Brakes, Battery, Damage }

    // Distances are actual world kilometres. Service intervals are compressed for the island.
    public static class VehicleCare
    {
        public const float TankLitres = 40f;
        public const float FuelPricePerLitre = 5f; // existing pump charges 2 TL per 1% of tank
        public const float OilIntervalKm = 30f;

        public static float BrakeMultiplier(SaveData d) => d == null ? 1f : 1f - .25f * Mathf.Clamp01(d.vehicleCareBrakeWear);
        public static float GripMultiplier(SaveData d) => d == null ? 1f : 1f - .25f * Mathf.Clamp01(d.vehicleCareTyreWear);
        public static float EngineMultiplier(SaveData d) => d == null ? 1f : 1f - .25f * Mathf.Clamp01(d.vehicleCareEngineDamage + .3f * d.vehicleCareBodyDamage);
        public static float OilRemaining(SaveData d) => Mathf.Clamp01(1f - d.vehicleCareOilKm / OilIntervalKm);

        public static float DriveSample(SaveData d, float metres, float seconds, float speedKmh, float throttle, float braking)
        {
            float km = Mathf.Max(0f, metres) / 1000f;
            throttle = Mathf.Clamp01(throttle);
            braking = Mathf.Clamp01(braking);
            d.vehicleCareOdometerKm += km;
            float oilBefore = d.vehicleCareOilKm;
            d.vehicleCareOilKm += km * (1f + .5f * throttle * throttle);
            d.vehicleCareTyreWear = Mathf.Clamp01(d.vehicleCareTyreWear + km * (1f + throttle + braking) / 120f);
            d.vehicleCareBrakeWear = Mathf.Clamp01(d.vehicleCareBrakeWear + km * (.3f + 2f * braking) / 90f);
            d.vehicleCareBatteryWear = Mathf.Clamp01(d.vehicleCareBatteryWear + km * (1f + .5f * throttle) / 180f);
            if (d.vehicleCareOilKm > OilIntervalKm)
                d.vehicleCareEngineDamage = Mathf.Clamp01(d.vehicleCareEngineDamage + km * Mathf.Clamp01((d.vehicleCareOilKm - Mathf.Max(oilBefore, OilIntervalKm)) / Mathf.Max(.0001f, d.vehicleCareOilKm - oilBefore)) * (1f + throttle) / 15f);
            float litresPer100Km = 5.5f + 5f * throttle + 3f * Mathf.Pow(speedKmh / 120f, 2f);
            return (km * litresPer100Km / 100f + Mathf.Max(0f, seconds) * .7f / 3600f) / TankLitres;
        }

        public static void RecordImpact(SaveData d, float relativeSpeed, float impulse)
        {
            if (relativeSpeed < 3f || impulse < 600f) return;
            d.vehicleCareBodyDamage = Mathf.Clamp01(d.vehicleCareBodyDamage + Mathf.Clamp01((relativeSpeed - 2f) / 30f) * .25f);
        }

        public static int WarningMask(SaveData d, float fuel)
        {
            return (fuel <= .12f ? 1 : 0) | (OilRemaining(d) <= .2f ? 2 : 0) |
                   (d.vehicleCareTyreWear >= .7f ? 4 : 0) | (d.vehicleCareBrakeWear >= .7f ? 8 : 0) |
                   (d.vehicleCareBatteryWear >= .7f ? 16 : 0) | (d.vehicleCareBodyDamage >= .15f ? 32 : 0) |
                   (d.vehicleCareEngineDamage > .01f ? 64 : 0);
        }

        public static string WarningText(int mask, bool en)
        {
            string result = "";
            if ((mask & 1) != 0) result += en ? " LOW FUEL" : " YAKIT AZ";
            if ((mask & 2) != 0) result += en ? " LOW OIL / SERVICE" : " YAĞ AZ / BAKIM";
            if ((mask & 4) != 0) result += en ? " TYRES" : " LASTİK";
            if ((mask & 8) != 0) result += en ? " BRAKES" : " FREN";
            if ((mask & 16) != 0) result += en ? " BATTERY" : " AKÜ";
            if ((mask & 32) != 0) result += en ? " BODY DAMAGE" : " KAPORTA";
            if ((mask & 64) != 0) result += en ? " ENGINE DAMAGE" : " MOTOR HASARI";
            return result;
        }

        public static int Quote(SaveData d, VehicleCareService service)
        {
            switch (service)
            {
                case VehicleCareService.Oil: return d.vehicleCareOilKm > .01f ? 90 : 0;
                case VehicleCareService.Tyres: return d.vehicleCareTyreWear > .001f ? 240 : 0;
                case VehicleCareService.Brakes: return d.vehicleCareBrakeWear > .001f ? 180 : 0;
                case VehicleCareService.Battery: return d.vehicleCareBatteryWear > .001f ? 150 : 0;
                case VehicleCareService.Damage:
                    var damage = OurWorld.Player.PlayerModeController.Instance?.PlayerSedan?.CachedDamageSystem;
                    float body = Mathf.Max(d.vehicleCareBodyDamage, damage != null ? 1f - damage.HealthNormalized : 0f);
                    return Mathf.CeilToInt(body * 900f + d.vehicleCareEngineDamage * 1600f);
                default: return 0;
            }
        }

        public static bool TryService(VehicleCareService service)
        {
            var sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return false;
            var car = OurWorld.Player.PlayerModeController.Instance?.PlayerSedan;
            if (car == null || car.SpeedKmh >= 3.5f ||
                (car.transform.position - RepairServiceLocator.GaragePosition).sqrMagnitude >= 625f) return false;
            var d = sm.Data;
            int price = Quote(d, service);
            if (price <= 0 || !sm.TrySpend(price)) return false;
            switch (service)
            {
                case VehicleCareService.Oil: d.vehicleCareOilKm = 0f; break;
                case VehicleCareService.Tyres: d.vehicleCareTyreWear = 0f; break;
                case VehicleCareService.Brakes: d.vehicleCareBrakeWear = 0f; break;
                case VehicleCareService.Battery: d.vehicleCareBatteryWear = 0f; break;
                case VehicleCareService.Damage:
                    d.vehicleCareBodyDamage = d.vehicleCareEngineDamage = 0f;
                    OurWorld.Player.PlayerModeController.Instance?.PlayerSedan?.RepairVehicleCareVisuals();
                    break;
            }
            sm.Save();
            return true;
        }
    }
}
