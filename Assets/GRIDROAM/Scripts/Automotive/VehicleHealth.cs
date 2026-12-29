using System.Collections.Generic;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Component condition, wear, faults and what they do to the car.</summary>
    public static class VehicleHealth
    {
        /// <summary>Kept in the older shared save fields while the car is active.</summary>
        public static readonly VehicleComponent[] Shared = { VehicleComponent.Engine, VehicleComponent.Brake, VehicleComponent.Tyre, VehicleComponent.Battery, VehicleComponent.Body };

        public static float GripFactor(float condition) => 1f - .25f * (1f - Mathf.Clamp01(condition));
        public static float EngineFactor(float engine, float body) => 1f - .25f * Mathf.Clamp01(1f - engine + .3f * (1f - body));

        /// <summary>Condition from the older shared save fields; false for components they never had.</summary>
        public static bool ReadShared(SaveData d, VehicleComponent c, out float v)
        {
            switch (c)
            {
                case VehicleComponent.Engine: v = 1f - Mathf.Clamp01(d.vehicleCareEngineDamage); return true;
                case VehicleComponent.Brake: v = 1f - Mathf.Clamp01(d.vehicleCareBrakeWear); return true;
                case VehicleComponent.Tyre: v = 1f - Mathf.Clamp01(d.vehicleCareTyreWear); return true;
                case VehicleComponent.Battery: v = 1f - Mathf.Clamp01(d.vehicleCareBatteryWear); return true;
                case VehicleComponent.Body: v = 1f - Mathf.Clamp01(d.vehicleCareBodyDamage); return true;
                default: v = 1f; return false;
            }
        }

        public static float Get(SaveData d, VehicleRecord r, VehicleComponent c)
        {
            if (d.automotive.mirrorId == r.id && ReadShared(d, c, out float v)) return v;
            return Mathf.Clamp01(r.condition[(int)c]);
        }

        public static void Set(SaveData d, VehicleRecord r, VehicleComponent c, float value)
        {
            value = Mathf.Clamp01(value);
            r.condition[(int)c] = value;
            if (d.automotive.mirrorId != r.id) return;
            switch (c)
            {
                case VehicleComponent.Engine: d.vehicleCareEngineDamage = 1f - value; break;
                case VehicleComponent.Brake: d.vehicleCareBrakeWear = 1f - value; break;
                case VehicleComponent.Tyre: d.vehicleCareTyreWear = 1f - value; break;
                case VehicleComponent.Battery: d.vehicleCareBatteryWear = 1f - value; break;
                case VehicleComponent.Body: d.vehicleCareBodyDamage = 1f - value; break;
            }
        }

        public static void Wear(SaveData d, VehicleRecord r, VehicleComponent c, float amount) { if (amount > 0f) Set(d, r, c, Get(d, r, c) - amount); }

        public static float Overall(SaveData d, VehicleRecord r)
        {
            float sum = 0f; int n = 0;
            for (var c = VehicleComponent.Engine; c <= VehicleComponent.Windshield; c++) { sum += Get(d, r, c); n++; }
            return sum / n;
        }

        public static ConditionEffects Effects(SaveData d, VehicleRecord r)
        {
            ConditionEffects e = ConditionEffects.Healthy;
            float Bad(VehicleComponent c) => 1f - Get(d, r, c);
            float trans = Bad(VehicleComponent.Transmission), susp = Bad(VehicleComponent.Suspension), exhaust = Bad(VehicleComponent.Exhaust);
            e.Efficiency -= .12f * trans; e.ShiftTime += 1.4f * trans;
            e.Damper -= .55f * susp; e.Roll -= .4f * susp; e.FrontGrip -= .06f * susp;
            e.Torque -= .07f * exhaust; e.Fuel += .12f * exhaust;
            e.Heat += .8f * Bad(VehicleComponent.Cooling);
            e.Drag += .22f * Bad(VehicleComponent.Body);
            e.CrackedGlass = Get(d, r, VehicleComponent.Windshield) < .55f;
            e.SteerPull += (1f - Mathf.Clamp01(r.alignment)) * 2.2f;
            foreach (ActiveFault a in r.faults)
            {
                FaultDef f = AutomotiveCatalog.Get<FaultDef>(a.id);
                if (f == null) continue;
                e.Torque += f.torque; e.Efficiency += f.eff; e.ShiftTime += f.shift; e.Brake += f.brake; e.BrakeShake += f.shake; e.SteerPull += f.pull; e.FrontGrip += f.grip;
                e.Damper += f.damper; e.BatteryDrain += f.drain; e.Lights += f.lights; e.Heat += f.heat; e.Fuel += f.fuel; e.OilUse += f.oil; e.NoSignals |= f.signals > 0f;
            }
            e.Torque = Mathf.Max(.3f, e.Torque); e.Damper = Mathf.Max(.15f, e.Damper); e.Efficiency = Mathf.Max(.5f, e.Efficiency); e.Brake = Mathf.Max(.3f, e.Brake); e.Lights = Mathf.Clamp01(e.Lights);
            return e;
        }

        /// <summary>Wear of a stretch driven. The shared components are already worn by VehicleCare.DriveSample.</summary>
        public static void Drive(SaveData d, VehicleRecord r, float km, float throttle, float braking, bool rough, float shifts, float overheat, DynamicsProfile p, System.Func<float> random)
        {
            if (km <= 0f) return;
            r.odometerKm += km;
            Wear(d, r, VehicleComponent.Transmission, km * (.6f + throttle) / 260f + shifts * .00004f * p.Torque);
            Wear(d, r, VehicleComponent.Suspension, km * (rough ? 5f : 1f) / 260f);
            Wear(d, r, VehicleComponent.Cooling, km * (1f + overheat * 14f) / 340f);
            Wear(d, r, VehicleComponent.Exhaust, km * (1f + .5f * throttle) / 420f);
            Wear(d, r, VehicleComponent.Paint, km / 900f);
            Wear(d, r, VehicleComponent.Interior, km / 60f);
            if (overheat > 0f) Wear(d, r, VehicleComponent.Engine, km * overheat / 6f);
            // Harder tuning wears tyres and engine faster than the shared model assumes.
            Wear(d, r, VehicleComponent.Tyre, km * (p.TyreWear - 1f) * (1f + throttle + braking) / 120f);
            Wear(d, r, VehicleComponent.Engine, km * Mathf.Max(0f, p.Torque - 1.3f) * throttle / 110f);
            foreach (SlotLevel u in r.upgrades) if (u.level > 0) u.wear = Mathf.Clamp01(u.wear + km / 900f);
            foreach (ActiveFault a in r.faults) if (a.id == "oil_leak") d.vehicleCareOilKm += km * 1.6f;
            if (r.HasFault("alternator_fault")) Wear(d, r, VehicleComponent.Battery, km / 9f);

            foreach (FaultDef f in AutomotiveCatalog.Config.faults)
            {
                if (r.HasFault(f.id)) continue;
                float bad = 1f - Get(d, r, AutomotiveCatalog.Component(f.component));
                float perKm = f.chance * (.12f + 3.2f * bad * bad);
                if (random() < perKm * km) AddFault(r, f.id);
            }
        }

        public static void AddFault(VehicleRecord r, string id, bool known = false)
        {
            if (AutomotiveCatalog.Get<FaultDef>(id) == null || r.HasFault(id)) return;
            r.faults.Add(new ActiveFault { id = id, known = known });
        }

        /// <summary>A crash hurts whatever it hits: nose = lights, radiator and glass; wheels and sides = suspension and alignment.</summary>
        public static void Impact(SaveData d, VehicleRecord r, Vector3 localPoint, float relativeSpeed, System.Func<float> random)
        {
            if (relativeSpeed < 3f) return;
            float hit = Mathf.Clamp01((relativeSpeed - 2f) / 26f);
            Wear(d, r, VehicleComponent.Paint, .06f + hit * .3f);
            bool front = localPoint.z > 1.2f, rear = localPoint.z < -1.2f;
            if (front)
            {
                Wear(d, r, VehicleComponent.Cooling, hit * .35f);
                Wear(d, r, VehicleComponent.Windshield, hit > .3f ? hit * .6f : 0f);
                if (hit > .18f && random() < hit) AddFault(r, "dead_headlight");
                if (hit > .4f && random() < hit) AddFault(r, "coolant_leak");
            }
            else if (rear) Wear(d, r, VehicleComponent.Exhaust, hit * .4f);
            Wear(d, r, VehicleComponent.Suspension, hit * (localPoint.y < .55f ? .35f : .12f));
            r.alignment = Mathf.Clamp01(r.alignment - hit * (localPoint.y < .55f ? .5f : .2f));
        }

        // --- Diagnosis ---------------------------------------------------------------------------------------------

        /// <summary>Highest fault difficulty the player can identify: mechanic skill, plus one with the professional scanner (4/4 instantly with Master Auto Repair Kit).</summary>
        public static int ScanSkill(int mechanicLevel, bool proScanner) => OurWorldIapManager.HasSimAutoProKit ? 4 : 1 + mechanicLevel / 3 + (proScanner ? 1 : 0);

        /// <summary>Reveals the faults this mechanic can read; returns how many stay unexplained.</summary>
        public static int Scan(VehicleRecord r, int skill, List<FaultDef> found)
        {
            int unknown = 0;
            foreach (ActiveFault a in r.faults)
            {
                FaultDef f = AutomotiveCatalog.Get<FaultDef>(a.id);
                if (f == null) continue;
                if (f.skill <= skill) { a.known = true; found?.Add(f); } else if (!a.known) unknown++;
            }
            return unknown;
        }

        public static int Quote(RepairDef op, System.Func<string, int> inStock)
        {
            int cost = op.labour;
            foreach (string part in op.parts) if (inStock(part) <= 0) cost += AutomotiveCatalog.Get<PartDef>(part).price;
            return cost;
        }

        /// <summary>Effects of a finished repair; quality comes from the parts and the torque check.</summary>
        public static void Complete(SaveData d, VehicleRecord r, RepairDef op, float quality)
        {
            VehicleComponent c = AutomotiveCatalog.Component(op.component);
            if (op.restoreTo > 0f) Set(d, r, c, Mathf.Max(Get(d, r, c), op.restoreTo * Mathf.Clamp(quality, .5f, 1f)));
            r.faults.RemoveAll(a => { FaultDef f = AutomotiveCatalog.Get<FaultDef>(a.id); return f == null || f.repair == op.id; });
            if (op.id == "oil_change" || op.id == "engine_rebuild") d.vehicleCareOilKm = r.oilKm = 0f;
            if (op.id == "alignment") r.alignment = 1f;
            if (op.id == "panel") r.faults.RemoveAll(a => a.id == "dead_headlight");
            if (op.id == "radiator") r.faults.RemoveAll(a => a.id == "thermostat_stuck");
            if (op.id == "tyre_set") r.faults.RemoveAll(a => a.id == "slow_puncture");
        }
    }
}
