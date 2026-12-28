using System;
using System.Collections.Generic;

namespace OurWorld.Core
{
    [Serializable] public sealed class PartStack { public string id; public int count; public float quality = 1f; }
    [Serializable] public sealed class SlotLevel { public string id; public int level; public float wear; }
    [Serializable] public sealed class ActiveFault { public string id; public bool known; public float severity = 1f; }

    [Serializable]
    public sealed class ServiceEntry
    {
        public int day, cost;
        public float hour, km;
        public string kind, textTr, textEn, partsTr, partsEn;
        /// <summary>Component condition before and after, 0..1; -1 when the job did not change one.</summary>
        public float before = -1f, after = -1f;
    }

    /// <summary>Adjustable settings. Every field changes the physics; neutral values reproduce the untouched car.</summary>
    [Serializable]
    public sealed class TuningSetup
    {
        public string name = "";
        public string tyre = "stock";
        public string drive = "";
        public float finalDrive = 1f, gearSpread = 1f;
        public float springF = 1f, springR = 1f, damper = 1f, antiRollF = 1f, antiRollR = 1f;
        public float rideHeight, camberF = -.5f, camberR = -.5f, toeF;
        public float brakeBias = .6f, brakePressure = 1f;
        public float pressureF = 32f, pressureR = 32f;
        public float diffLock = .3f, aeroF = .5f, aeroR = .5f, frontTorque = .4f;
        public int ecuMap = 1;
        public TuningSetup Clone() => (TuningSetup)MemberwiseClone();
    }

    /// <summary>Paint and body choices of one car; mirrors the car* fields while that car is active.</summary>
    [Serializable]
    public sealed class VehicleLook
    {
        public VehicleLook Clone() => (VehicleLook)MemberwiseClone();
        public bool saved;
        public int paint, finish, rim, headlight, neon, tint, drop, plate;
        public bool spoiler, rack, aero;
        public bool customPaint;
        public float r = .5f, g = .5f, b = .5f, metallic = .24f, smoothness = .84f, pearl;
        public int decal;
        public string number = "";
        /// <summary>Body and cabin parts, 0 = none. Looks only: downforce comes from the aero package.</summary>
        public int wing, scoop, fender, tips, rimDesign, tail, cabin, mirror;
        public bool cage, seats;
        /// <summary>Steps above the factory size, 0 = stock. Real hardware: they change grip, weight and steering as well.</summary>
        public int rimSize, rimWidth, tyreWidth, tread, bumper;
        public int steering, shifter, gauges;
        public float decalR = 1f, decalG = 1f, decalB = 1f;
    }

    [Serializable]
    public sealed class VehicleRecord
    {
        public string id;
        /// <summary>Condition 0..1 per <c>VehicleComponent</c>.</summary>
        public float[] condition;
        public float odometerKm, oilKm;
        /// <summary>Dirt mask cells (base64), see DirtMask.</summary>
        public string dirt = "";
        public List<ActiveFault> faults = new List<ActiveFault>();
        public List<ServiceEntry> history = new List<ServiceEntry>();
        public List<SlotLevel> upgrades = new List<SlotLevel>();
        public List<string> tyresOwned = new List<string>();
        public List<string> drivesOwned = new List<string>();
        public TuningSetup setup = new TuningSetup();
        public List<TuningSetup> savedSetups = new List<TuningSetup>();
        public VehicleLook look = new VehicleLook();
        public float alignment = 1f;
        public int races, wins;
    }

    [Serializable]
    public sealed class RaceLogEntry
    {
        public string eventId, vehicleId, setupName, classTier;
        public int day, position, rating, horsepower, prize;
        public TuningSetup setup;
        public List<SlotLevel> upgrades = new List<SlotLevel>();
    }

    [Serializable]
    public sealed class PartOrder { public string part, supplier; public int count; public float quality = 1f, readyHour; public bool business; }

    [Serializable]
    public sealed class BusinessJob
    {
        public int uid, estimate;
        public string customer, car, service, problem;
        public float progress, need, arrivedHour, patience, partQuality = 1f;
        public int stage;       // 0 waiting for a quote, 1 accepted/in queue, 2 in a bay
        public string worker = "";
    }

    [Serializable]
    public sealed class Worker { public string id, name; public int skill = 1; public float mood = 1f; }

    [Serializable]
    public sealed class BusinessDay { public int day, revenue, expenses, served, lost; }

    [Serializable]
    public sealed class AutoBusiness
    {
        public bool owned, open = true;
        public int tier, uid;
        public float priceFactor = 1f, reputation = 25f, satisfaction = .7f, lastHour = -1f, nextArrival;
        public int cash;
        public List<Worker> staff = new List<Worker>();
        public List<PartStack> stock = new List<PartStack>();
        public List<BusinessJob> jobs = new List<BusinessJob>();
        public List<BusinessDay> ledger = new List<BusinessDay>();
    }

    [Serializable]
    public sealed class AutomotiveSave
    {
        public int version;
        /// <summary>The vehicle whose state currently lives in the shared vehicleCare*/car* fields.</summary>
        public string mirrorId = "";
        public List<VehicleRecord> vehicles = new List<VehicleRecord>();
        public List<PartStack> parts = new List<PartStack>();
        public List<PartOrder> orders = new List<PartOrder>();
        /// <summary>Remaining uses of opened shampoo, foam, wax and interior kits.</summary>
        public List<PartStack> opened = new List<PartStack>();
        public int garageCapacity;
        /// <summary>Paid for a tuning part that is not fitted yet; returned if the work never finishes.</summary>
        public int installPaid;
        public List<RaceLogEntry> raceLog = new List<RaceLogEntry>();
        public AutoBusiness workshop = new AutoBusiness();
        public AutoBusiness wash = new AutoBusiness();
    }

    public partial class SaveData
    {
        public int[] cycleStyles = new int[10];
        public AutomotiveSave automotive = new AutomotiveSave();
    }
}
