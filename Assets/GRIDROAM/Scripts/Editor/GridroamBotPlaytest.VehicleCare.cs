#if UNITY_EDITOR
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_vehiclecare()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            var sm = SaveManager.Instance;
            var d = sm.Data;
            var car = Mode.PlayerSedan;
            if (car == null) { Note("BUG: own car missing"); yield break; }

            _context = "ownership mileage";
            car.SetFuel(1f);
            float km = d.vehicleCareOdometerKm;
            float tyre = d.vehicleCareTyreWear;
            float brake = d.vehicleCareBrakeWear;
            float battery = d.vehicleCareBatteryWear;
            float oil = d.vehicleCareOilKm;
            // Same distance integration and consumption as physics, accelerated to cover a service interval.
            car.SampleOwnership(900f, 80f, .8f, .9f);
            if (oil == 0f && ((VehicleCare.WarningMask(d, car.Fuel) & 2) == 0 || d.vehicleCareEngineDamage > 0f))
                Note("BUG: oil warning must precede engine damage");
            car.SampleOwnership(900f, 80f, .8f, .9f);
            Note($"km={d.vehicleCareOdometerKm - km:F1} fuel={car.Fuel:F3} tyres={d.vehicleCareTyreWear:F2} brakes={d.vehicleCareBrakeWear:F2} oilKm={d.vehicleCareOilKm:F1} battery={d.vehicleCareBatteryWear:F2}");
            if (d.vehicleCareOdometerKm - km < 39.99f || car.Fuel >= 1f ||
                d.vehicleCareTyreWear <= tyre || d.vehicleCareBrakeWear <= brake ||
                d.vehicleCareBatteryWear <= battery || d.vehicleCareOilKm <= oil)
                Note("BUG: mileage, fuel or wear did not advance");
            int mask = VehicleCare.WarningMask(d, car.Fuel);
            if ((mask & 2) == 0 || d.vehicleCareEngineDamage <= 0f) Note("BUG: overdue oil warning or engine damage missing");
            if (car.CareBrakeMultiplier >= 1f || car.CareGripMultiplier >= 1f ||
                car.CareBrakeMultiplier < .75f || car.CareGripMultiplier < .75f)
                Note("BUG: wear handling multiplier outside expected range");
            Note($"warning={mask} brake={car.CareBrakeMultiplier:F3} grip={car.CareGripMultiplier:F3}");

            _context = "collision";
            d.vehicleCareBodyDamage = 0f; // the loaded save may already be at the cap, where a crash cannot raise it
            VehicleCare.RecordImpact(d, 15f, 4000f);
            if (d.vehicleCareBodyDamage <= 0f) Note("BUG: impact damage missing");
        }
    }
}
#endif
