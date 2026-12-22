using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>
    /// One record per owned car. The old save fields (vehicleCare*, car*) stay the live copy of the active car, so every
    /// existing screen keeps working; they are stored in the record when the player changes cars and read back afterwards.
    /// </summary>
    public static class VehicleGarage
    {
        public const string Starter = "car_classic_sedan";
        public static event Action Changed;
        public static void RaiseChanged() => Changed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Changed = null;

        public static SaveData Live => SaveManager.Instance != null ? SaveManager.Instance.Data : null;
        public static SedanVehicleController Car => PlayerModeController.Instance != null ? PlayerModeController.Instance.PlayerSedan : null;
        public static VehicleRecord Active => Live != null ? RecordFor(Live) : null;
        public static VehicleSpec ActiveSpec => AutomotiveCatalog.Vehicle(Live?.activeOwnedVehicleId);

        public static VehicleRecord Find(SaveData d, string id) { foreach (VehicleRecord r in d.automotive.vehicles) if (r.id == id) return r; return null; } // every frame: no closure

        /// <summary>The active car's record, created or migrated on first use and in step with the shared save fields.</summary>
        public static VehicleRecord RecordFor(SaveData d)
        {
            Ensure(d);
            VehicleRecord r = Find(d, d.automotive.mirrorId);
            PullUpgrades(d, r);
            return r;
        }

        public static void Ensure(SaveData d)
        {
            if (d.automotive == null) d.automotive = new AutomotiveSave();
            AutomotiveSave a = d.automotive;
            string active = string.IsNullOrEmpty(d.activeOwnedVehicleId) ? Starter : d.activeOwnedVehicleId;
            if (a.garageCapacity <= 0) a.garageCapacity = Mathf.Max(AutomotiveCatalog.Config.garage.baseCapacity, d.ownedVehicleIds != null ? d.ownedVehicleIds.Count : 1);
            if (a.version == 0)
            {
                // Upgrades used to be shared by every car: each car already owned keeps them.
                a.version = 1;
                foreach (string id in d.ownedVehicleIds ?? new List<string>()) if (Find(d, id) == null) a.vehicles.Add(NewRecord(id, d, id == active));
            }
            if (a.mirrorId == active && Find(d, active) != null) { Repair(Find(d, active)); return; }
            VehicleRecord target = Find(d, active);
            bool known = target != null;
            if (!known) { target = NewRecord(active, d, string.IsNullOrEmpty(a.mirrorId)); a.vehicles.Add(target); }
            Repair(target);
            a.mirrorId = active;
            Restore(d, target);
        }

        private static readonly int Components = Enum.GetValues(typeof(VehicleComponent)).Length;

        private static void Repair(VehicleRecord r)
        {
            int n = Components;
            if (r.condition == null || r.condition.Length != n)
            {
                float[] old = r.condition;
                r.condition = new float[n];
                for (int i = 0; i < n; i++) r.condition[i] = old != null && i < old.Length ? old[i] : 1f;
            }
            if (r.setup == null) r.setup = new TuningSetup();
            if (r.look == null) r.look = new VehicleLook();
            if (r.tyresOwned.Count == 0) r.tyresOwned.Add("stock");
        }

        private static VehicleRecord NewRecord(string id, SaveData d, bool inheritWear)
        {
            var r = new VehicleRecord { id = id };
            Repair(r);
            bool inheritParts = d.automotive.vehicles.Count == 0 || d.automotive.mirrorId.Length == 0;
            if (inheritParts) PullUpgrades(d, r);
            if (inheritWear) StoreWear(d, r);
            if (inheritParts && inheritWear) StoreLook(d, r);
            return r;
        }

        // --- Shared fields <-> record ------------------------------------------------------------------------

        private static int Legacy(SaveData d, string slot)
        {
            switch (slot)
            {
                case "ecu": return Mathf.Clamp(d.carEngineStage, 0, 3);
                case "turbo": return Mathf.Clamp(Mathf.Max(d.carTurboStage, d.carHasTurboUpgrade || d.hasTurboKit ? 1 : 0), 0, 3);
                case "brakes": return Mathf.Clamp(d.carBrakeStage, 0, 3);
                case "suspension": return Mathf.Clamp(Mathf.Max(d.carSuspensionStage, d.carHasSportSuspension ? 1 : 0), 0, 3);
                case "nitro": return Mathf.Clamp(Mathf.Max(d.carNitroStage, d.carHasNitroUpgrade ? 1 : 0), 0, 3);
                case "exhaust": return d.carHasSportExhaust ? 1 : 0;
                case "aero": return d.carHasAeroKit ? 1 : 0;
                default: return -1;
            }
        }

        private static bool Matches(string slot, int level, int legacy) => slot == "exhaust" || slot == "aero" ? Mathf.Min(level, 1) == legacy : Mathf.Min(level, 3) == legacy;

        /// <summary>Parts bought on the older garage screens end up in the record.</summary>
        private static void PullUpgrades(SaveData d, VehicleRecord r)
        {
            foreach (UpgradeSlot s in AutomotiveCatalog.Config.slots)
            {
                int legacy = Legacy(d, s.id);
                if (legacy >= 0 && !Matches(s.id, r.LevelOf(s.id), legacy)) r.SetLevel(s.id, legacy);
            }
        }

        public static void PushUpgrades(SaveData d, VehicleRecord r)
        {
            int L(string s) => Mathf.Min(3, r.LevelOf(s));
            d.carEngineStage = L("ecu");
            d.carTurboStage = L("turbo"); d.carHasTurboUpgrade = d.carTurboStage > 0;
            d.carBrakeStage = L("brakes");
            d.carSuspensionStage = L("suspension"); d.carHasSportSuspension = d.carSuspensionStage > 0;
            d.carNitroStage = L("nitro"); d.carHasNitroUpgrade = d.carNitroStage > 0;
            d.carHasSportExhaust = r.LevelOf("exhaust") > 0;
            d.carHasAeroKit = r.LevelOf("aero") > 0;
        }

        private static void StoreWear(SaveData d, VehicleRecord r)
        {
            r.oilKm = d.vehicleCareOilKm;
            foreach (VehicleComponent c in VehicleHealth.Shared) if (VehicleHealth.ReadShared(d, c, out float v)) r.condition[(int)c] = v;
        }

        private static void StoreLook(SaveData d, VehicleRecord r)
        {
            VehicleLook l = r.look;
            l.saved = true;
            l.paint = d.carPaintIndex; l.finish = d.carPaintFinish; l.rim = d.carRimIndex; l.headlight = d.carHeadlightMode; l.neon = d.carNeonColorIndex;
            l.tint = d.carWindowTintLevel; l.drop = d.carSuspensionDrop; l.plate = d.carPlateIndex; l.spoiler = d.carHasSpoiler; l.rack = d.carHasRoofRack; l.aero = d.carHasAeroKit;
        }

        public static void WriteLook(SaveData d, VehicleLook l)
        {
            d.carPaintIndex = l.paint; d.carPaintFinish = l.finish; d.carRimIndex = l.rim; d.carHeadlightMode = l.headlight; d.carNeonColorIndex = l.neon;
            d.carWindowTintLevel = l.tint; d.carSuspensionDrop = l.drop; d.carPlateIndex = l.plate; d.carHasSpoiler = l.spoiler; d.carHasRoofRack = l.rack;
        }

        /// <summary>Shows a look on the car without buying it: the save is untouched.</summary>
        public static void Preview(VehicleLook look)
        {
            if (Live == null || Car == null) return;
            VehicleRecord r = Active;
            StoreLook(Live, r);
            VehicleLook own = r.look;
            WriteLook(Live, look); r.look = look;
            Car.ApplyTuningFromSave(Live); VehicleLookApplier.Apply(Car, r);
            WriteLook(Live, own); r.look = own;
        }

        /// <summary>Makes another owned car the active one, with its own parts, wear and look.</summary>
        public static bool Select(string id)
        {
            SaveData d = Live;
            if (d == null || !d.ownedVehicleIds.Contains(id) || d.activeOwnedVehicleId == id) return false;
            StoreActive(d);
            d.activeOwnedVehicleId = id;
            Ensure(d);
            Apply();
            SaveManager.Instance.Save();
            return true;
        }

        private static void Restore(SaveData d, VehicleRecord r)
        {
            d.vehicleCareOilKm = r.oilKm;
            foreach (VehicleComponent c in VehicleHealth.Shared) VehicleHealth.Set(d, r, c, r.condition[(int)c]);
            if (r.look.saved)
            {
                WriteLook(d, r.look);
            }
            else
            {
                // A car bought new: factory parts except the sport suspension some models ship with.
                if (d.carHasSportSuspension && r.LevelOf("suspension") == 0 && r.upgrades.Count == 0) r.SetLevel("suspension", 1);
                d.carPaintFinish = 0; d.carNeonColorIndex = 0; d.carWindowTintLevel = 0; d.carSuspensionDrop = 0;
            }
            if (d.hasTurboKit && r.LevelOf("turbo") == 0) r.SetLevel("turbo", 1);
            PushUpgrades(d, r);
            StoreLook(d, r);
        }

        /// <summary>Call before the shared fields are overwritten for another car.</summary>
        public static void StoreActive(SaveData d)
        {
            if (d == null) return;
            VehicleRecord r = RecordFor(d);
            StoreWear(d, r);
            StoreLook(d, r);
        }

        public static void Forget(SaveData d, string id)
        {
            d.automotive.vehicles.RemoveAll(r => r.id == id);
            if (d.automotive.mirrorId == id) d.automotive.mirrorId = "-";
        }

        public static bool HasRoom(SaveData d) { Ensure(d); return d.ownedVehicleIds.Count < d.automotive.garageCapacity; }

        // --- Physics -------------------------------------------------------------------------------------------

        public static DynamicsProfile ProfileFor(SaveData d) { VehicleRecord r = RecordFor(d); return VehiclePerformanceCalculator.Build(AutomotiveCatalog.Vehicle(r.id), r); }

        public static PerformanceSheet Sheet(SaveData d, VehicleRecord r, bool asItStands)
        {
            DynamicsProfile p = VehiclePerformanceCalculator.Build(AutomotiveCatalog.Vehicle(r.id), r);
            if (!asItStands) return VehiclePerformanceCalculator.Measure(p, ConditionEffects.Healthy);
            return VehiclePerformanceCalculator.Measure(p, VehicleHealth.Effects(d, r),
                VehicleHealth.GripFactor(VehicleHealth.Get(d, r, VehicleComponent.Tyre)), VehicleHealth.GripFactor(VehicleHealth.Get(d, r, VehicleComponent.Brake)),
                VehicleHealth.EngineFactor(VehicleHealth.Get(d, r, VehicleComponent.Engine), VehicleHealth.Get(d, r, VehicleComponent.Body)));
        }

        /// <summary>Applies the record to the car in the world after any change.</summary>
        public static void Apply()
        {
            if (Live == null) return;
            VehicleRecord r = Active;
            PushUpgrades(Live, r);
            StoreLook(Live, r);
            if (Car != null) { Car.ApplyTuningFromSave(Live); VehicleLookApplier.Apply(Car, r); }
            RaiseChanged();
        }
    }
}
