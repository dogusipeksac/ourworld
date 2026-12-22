using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Automotive
{
    /// <summary>Everything SedanVehicleController needs to know about a tuned car. Neutral values = the untouched car.</summary>
    public sealed class DynamicsProfile
    {
        public float MassKg = 1350f, Torque = 1f, SpecTorque = 1f, TopEnd, RedlineAdd, HeatRate = 1f, Cooling = 1f;
        public float ShiftTime = 1f, Efficiency = 1f, FinalDrive = 1f, GearSpread = 1f, FrontTorque, DiffLock, Launch = 1f, Traction = 1f;
        public float FrontGrip = 1f, RearGrip = 1f, WetGrip = 1f, DirtGrip = 1f, Slide = 1f, TyreWear = 1f;
        public float SpringF = 1f, SpringR = 1f, Damper = 1f, AntiRollF = 1f, AntiRollR = 1f, RideHeight, SteerRate = 1f;
        public float Brake = 1f, BrakeBias = .6f, Fade = 1f;
        public float DragCd = .30f, Area = 2.2f, DownF = .5f, DownR = .5f, FuelUse = 1f;
        public int TurboStage, NitroStage;

        /// <summary>Change of torque towards the redline: intake, cams and exhaust work at high revs.</summary>
        public float Curve(float rpm) => 1f + TopEnd * Mathf.InverseLerp(2500f, 6200f, rpm);
        public float TotalDown => DownF + DownR;
    }

    /// <summary>Losses from wear and faults of a car as it stands now; multiplied on top of the profile.</summary>
    public struct ConditionEffects
    {
        public float Torque, Efficiency, ShiftTime, Brake, FrontGrip, Damper, Roll, Drag, SteerPull, Heat, BatteryDrain, Lights, Fuel, BrakeShake, OilUse;
        public bool NoSignals, CrackedGlass;
        public static ConditionEffects Healthy => new ConditionEffects { Torque = 1, Efficiency = 1, ShiftTime = 1, Brake = 1, FrontGrip = 1, Damper = 1, Roll = 1, Drag = 1, Heat = 1, Lights = 1, Fuel = 1, OilUse = 1 };
    }

    public struct PerformanceSheet
    {
        public int Horsepower, PeakHpRpm, TorqueNm, PeakTorqueRpm, TopSpeed, Rating;
        public float ZeroToHundred, BrakeDistance, Lateral;
        public string Tier;
    }

    /// <summary>The one place where parts and settings become numbers. The car, the dyno and the race classes all use it.</summary>
    public static class VehiclePerformanceCalculator
    {
        public const float WornLoss = .4f;
        public const float IdleRpm = 850f, Redline = 6500f, Upshift = 5800f, FinalDriveRatio = 3.9f, Drivetrain = .85f, WheelRadius = .34f, BaseMass = 1350f;
        public static readonly float[] Gears = { 3.6f, 2.2f, 1.5f, 1.15f, .92f };

        /// <summary>Stock crank torque in Nm at full throttle.</summary>
        public static float BaseTorque(float rpm, float idle, float redline)
        {
            if (rpm >= redline) return 0f;
            if (rpm <= 1000f) return Mathf.Lerp(155f, 180f, Mathf.InverseLerp(idle, 1000f, rpm));
            if (rpm <= 3500f) return Mathf.Lerp(180f, 260f, Mathf.InverseLerp(1000f, 3500f, rpm));
            if (rpm <= 6200f) return Mathf.Lerp(260f, 200f, Mathf.InverseLerp(3500f, 6200f, rpm));
            return Mathf.Lerp(200f, 140f, Mathf.InverseLerp(6200f, redline, rpm));
        }

        public static float GearRatio(int index, float spread) => 1f + (Gears[index] - 1f) * spread;

        public static UpgradeLevel Level(VehicleRecord rec, UpgradeSlot slot)
        {
            int n = rec.LevelOf(slot.id);
            return n <= 0 ? null : slot.levels[Mathf.Min(n, slot.levels.Length) - 1];
        }

        private static float Bump(float x, float best, float width) { float t = (x - best) / width; return Mathf.Max(-1f, 1f - t * t); }

        /// <summary>Tyre code of a fitted size, e.g. 225/45 R17: the outer diameter stays the factory one, so bigger rims take lower tyres.</summary>
        public static string TyreCode(VehicleLook l)
        {
            int width = 205 + 20 * l.tyreWidth, inch = 16 + l.rimSize;
            return $"{width}/{Mathf.RoundToInt((632f - inch * 25.4f) * .5f / width * 20f) * 5} R{inch}";
        }

        /// <summary>Wide tyres hold better in the dry and float on water; big rims are heavier but the low sidewall answers quicker.
        /// A tyre pulled over a rim that is too narrow or too wide for it loses part of that.</summary>
        private static void WheelFit(DynamicsProfile p, VehicleLook l)
        {
            if (l == null) return;
            int size = Mathf.Clamp(l.rimSize, 0, 3), rim = Mathf.Clamp(l.rimWidth, 0, 2), wide = Mathf.Clamp(l.tyreWidth, 0, 3);
            float grip = 1f + .022f * wide + .006f * size - .02f * Mathf.Max(0, Mathf.Abs(wide - rim) - 1);
            p.FrontGrip *= grip; p.RearGrip *= grip;
            p.WetGrip *= 1f - .03f * wide; p.DirtGrip *= 1f - .025f * wide - .03f * size;
            p.SteerRate += .03f * size + .015f * rim; p.MassKg += 6f * size + 4f * rim + 3f * wide;
            p.DragCd += .003f * wide; p.Efficiency -= .004f * size;
        }

        public static DynamicsProfile Build(VehicleSpec spec, VehicleRecord rec)
        {
            var p = new DynamicsProfile { MassKg = spec.massKg, SpecTorque = spec.torque, DragCd = spec.drag, Area = spec.area };
            float fade = 0f, down = 0f, dragAdd = 0f, traction = 0f, launch = 0f, shift = 1f, roll = 0f, spring = 0f, damper = 0f, front = 0f, rear = 0f;
            foreach (UpgradeSlot s in AutomotiveCatalog.Config.slots)
            {
                UpgradeLevel l = Level(rec, s);
                if (l == null) continue;
                float k = 1f - WornLoss * rec.WearOf(s.id); // worn parts lose part of their gain until they are overhauled
                p.Torque += l.torque * k; p.TopEnd += l.topEnd * k; p.RedlineAdd += l.redline; p.HeatRate += l.heat; p.Cooling += l.cooling * k;
                shift *= 1f - l.shift * k; p.Efficiency += l.eff * k; launch += l.launch * k; traction += l.traction * k;
                front += l.frontGrip * k; rear += l.rearGrip * k; spring += l.spring; damper += l.damper; roll += l.roll;
                p.Brake += l.brake * k; fade += l.fade * k; p.MassKg += l.mass; down += l.down; dragAdd += l.drag; p.NitroStage = Mathf.Max(p.NitroStage, (int)l.nitro);
            }
            p.TurboStage = rec.LevelOf("turbo");
            if (rec.LevelOf("suspension") > 0) p.Brake += .08f;

            TuningSetup t = rec.setup;
            DriveDef drive = AutomotiveCatalog.Get<DriveDef>(string.IsNullOrEmpty(t.drive) ? spec.drive : t.drive) ?? AutomotiveCatalog.Get<DriveDef>("RWD");
            bool conversion = drive.id != spec.drive;
            p.FrontTorque = drive.id == "AWD" ? Mathf.Clamp(t.frontTorque, .2f, .7f) : drive.front;
            if (conversion) p.MassKg += drive.mass;
            p.Efficiency -= drive.loss;
            if (t.ecuMap == 0) { p.Torque -= .08f; p.HeatRate -= .15f; p.FuelUse = .88f; }
            else if (t.ecuMap == 2) { p.Torque += .05f; p.HeatRate += .18f; p.FuelUse = 1.15f; }

            p.ShiftTime = shift; p.FinalDrive = t.finalDrive; p.GearSpread = t.gearSpread;
            p.Launch = 1f + launch; p.Traction = 1f + traction; p.DiffLock = Mathf.Clamp01(t.diffLock) * (rec.LevelOf("differential") > 0 ? 1f : .15f);

            TyreDef tyre = AutomotiveCatalog.Tyre(t.tyre);
            // Pressure: 32 psi is right on tarmac; soft tyres help off-road and hurt on it.
            float PressureLoss(float psi) => 1f - .0009f * (psi - 32f) * (psi - 32f);
            float softness = Mathf.Clamp((32f - (t.pressureF + t.pressureR) * .5f) / 12f, -1f, 1f);
            float camberF = .035f * (Bump(t.camberF, -1.8f, 2.6f) - Bump(-.5f, -1.8f, 2.6f)), camberR = .03f * (Bump(t.camberR, -1.2f, 2.4f) - Bump(-.5f, -1.2f, 2.4f));
            p.FrontGrip = (1f + front + camberF) * tyre.dry * PressureLoss(t.pressureF) * (1f - .02f * Mathf.Abs(t.toeF));
            p.RearGrip = (1f + rear + camberR) * tyre.dry * tyre.slide * PressureLoss(t.pressureR);
            p.WetGrip = tyre.wet / tyre.dry; p.DirtGrip = tyre.dirt / tyre.dry * (1f + .1f * softness); p.Slide = tyre.slide;
            p.TyreWear = tyre.wear * (1f + .04f * Mathf.Abs(t.camberF + .5f) + .08f * Mathf.Abs(t.toeF));
            p.SteerRate = 1f + .25f * t.toeF;
            WheelFit(p, rec.look);

            p.SpringF = t.springF * (1f + spring); p.SpringR = t.springR * (1f + spring); p.Damper = t.damper * (1f + damper);
            p.AntiRollF = t.antiRollF * (1f + roll); p.AntiRollR = t.antiRollR * (1f + roll); p.RideHeight = t.rideHeight;
            p.Brake *= t.brakePressure; p.BrakeBias = t.brakeBias; p.Fade = 1f - Mathf.Clamp(fade, 0f, .9f);
            p.DownF = .5f + down * t.aeroF; p.DownR = .5f + down * t.aeroR;
            p.DragCd += dragAdd * (t.aeroF + t.aeroR) + t.rideHeight * .0012f;
            return p;
        }

        /// <summary>Torque at the crank with full boost.</summary>
        public static float Torque(DynamicsProfile p, float rpm, float health = 1f) => BaseTorque(rpm, IdleRpm, Redline + p.RedlineAdd) * p.Torque * p.SpecTorque * p.Curve(rpm) * health;
        public static float Power(float nm, float rpm) => nm * rpm / 7127f;

        /// <summary>Drives the car on paper: same torque curve, gears, shift points, tyres and air as the physics.</summary>
        public static PerformanceSheet Measure(DynamicsProfile p, ConditionEffects e, float gripHealth = 1f, float brakeHealth = 1f, float engineHealth = 1f)
        {
            var s = new PerformanceSheet();
            float engine = e.Torque * engineHealth, redline = Redline + p.RedlineAdd, up = Upshift + p.RedlineAdd * .9f;
            float bestHp = 0f, bestNm = 0f;
            for (float r = 1000f; r < redline; r += 50f)
            {
                float nm = Torque(p, r, engine), hp = Power(nm, r);
                if (nm > bestNm) { bestNm = nm; s.PeakTorqueRpm = (int)r; }
                if (hp > bestHp) { bestHp = hp; s.PeakHpRpm = (int)r; }
            }
            s.Horsepower = Mathf.RoundToInt(bestHp); s.TorqueNm = Mathf.RoundToInt(bestNm);

            const float dt = .02f, air = 1.2f, mu = 1.6f;
            float v = 0f, time = 0f, shift = 0f, cooldown = 0f; int gear = 0;
            float mass = p.MassKg, driven = p.FrontTorque <= 0f ? .56f : p.FrontTorque >= 1f ? .46f : 1f;
            float axleGrip = p.FrontTorque <= 0f ? p.RearGrip : p.FrontTorque >= 1f ? p.FrontGrip * e.FrontGrip : (p.FrontGrip * e.FrontGrip + p.RearGrip) * .5f;
            float drag = .5f * air * p.DragCd * e.Drag * p.Area, eff = Drivetrain * p.Efficiency * e.Efficiency;
            s.ZeroToHundred = 99f;
            for (int i = 0; i < 6000; i++)
            {
                float ratio = GearRatio(gear, p.GearSpread) * FinalDriveRatio * p.FinalDrive;
                float rpm = Mathf.Max(IdleRpm + 750f, v / WheelRadius * 9.549f * ratio);
                if (shift > 0f) shift -= dt;
                cooldown -= dt;
                if (rpm >= up && gear < Gears.Length - 1 && shift <= 0f && cooldown <= 0f) { gear++; shift = .25f * p.ShiftTime * e.ShiftTime; cooldown = shift + .3f; }
                float force = shift > 0f || rpm >= redline ? 0f : Torque(p, rpm, engine) * ratio * eff / WheelRadius;
                float limit = mu * axleGrip * gripHealth * p.Traction * (mass * 9.81f * driven + 16f * p.TotalDown * v);
                float a = (Mathf.Min(force, limit) - drag * v * v - 12f * v) / mass;
                v = Mathf.Max(0f, v + a * dt); time += dt;
                if (s.ZeroToHundred > 98f && v >= 27.78f) s.ZeroToHundred = time;
                if (time > 8f && Mathf.Abs(a) < .012f && shift <= 0f) break;
            }
            s.TopSpeed = Mathf.RoundToInt(v * 3.6f);
            float grip = (p.FrontGrip * e.FrontGrip + p.RearGrip) * .5f * gripHealth;
            float brakeForce = 3200f * p.Brake * e.Brake * brakeHealth * 4f / WheelRadius;
            float decel = Mathf.Min(brakeForce / mass, mu * grip * 9.81f) * (1f - .35f * Mathf.Abs(p.BrakeBias - .6f));
            s.BrakeDistance = 27.78f * 27.78f / (2f * decel);
            s.Lateral = Mathf.Min(p.FrontGrip * e.FrontGrip, p.RearGrip / Mathf.Max(.7f, p.Slide)) * gripHealth * (1f + .02f * (p.TotalDown - 1f));
            float score = 380f * Mathf.InverseLerp(12f, 2.8f, s.ZeroToHundred) + 240f * Mathf.InverseLerp(120f, 300f, s.TopSpeed) + 240f * Mathf.InverseLerp(.75f, 1.75f, s.Lateral) + 140f * Mathf.InverseLerp(48f, 18f, s.BrakeDistance);
            s.Rating = Mathf.RoundToInt(score);
            s.Tier = Tier(s.Rating);
            return s;
        }

        public static string Tier(int rating) => rating >= 820 ? "S+" : rating >= 700 ? "S" : rating >= 580 ? "A" : rating >= 460 ? "B" : rating >= 300 ? "C" : "D";
    }

    public static class VehicleRecordExtensions
    {
        public static int LevelOf(this VehicleRecord r, string slot) { foreach (SlotLevel u in r.upgrades) if (u.id == slot) return u.level; return 0; }

        public static float WearOf(this VehicleRecord r, string slot) { foreach (SlotLevel u in r.upgrades) if (u.id == slot) return u.wear; return 0f; }

        public static void SetLevel(this VehicleRecord r, string slot, int level)
        {
            foreach (SlotLevel u in r.upgrades) if (u.id == slot) { if (u.level != level) u.wear = 0f; u.level = level; return; }
            r.upgrades.Add(new SlotLevel { id = slot, level = level });
        }

        public static bool HasFault(this VehicleRecord r, string id) { foreach (ActiveFault f in r.faults) if (f.id == id) return true; return false; }
    }
}
