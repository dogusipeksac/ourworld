using System;
using System.Collections.Generic;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.Automotive
{
    public enum VehicleComponent { Engine, Transmission, Brake, Tyre, Suspension, Battery, Cooling, Exhaust, Body, Paint, Windshield, Interior, Exterior }

    [Serializable] public class NamedDef { public string id, nameTr, nameEn; public string Name => LocalizationService.IsEnglish ? nameEn : nameTr; }
    [Serializable] public sealed class VehicleSpec : NamedDef { public int price; public float massKg = 1350f, torque = 1f, drag = .3f, area = 2.2f; public string drive = "RWD"; }

    /// <summary>What one upgrade level adds, relative to the stock part. Unset fields do nothing.</summary>
    [Serializable]
    public sealed class UpgradeLevel
    {
        public int price;
        public float torque, topEnd, redline, heat, cooling, shift, eff, launch, traction, frontGrip, rearGrip, spring, damper, roll, brake, fade, mass, down, drag, nitro;
    }

    [Serializable] public sealed class UpgradeSlot : NamedDef { public string group, component; public UpgradeLevel[] levels; }
    [Serializable] public sealed class TyreDef : NamedDef { public int price; public float dry = 1f, wet = 1f, dirt = 1f, slide = 1f, wear = 1f; }
    [Serializable] public sealed class DriveDef : NamedDef { public int price; public float front, mass, loss; }
    [Serializable] public sealed class PartDef : NamedDef { public int price; public string component; }
    [Serializable] public sealed class SupplierDef : NamedDef { public float price = 1f, quality = 1f, hours; }

    [Serializable]
    public sealed class FaultDef : NamedDef
    {
        public string component, symptomTr, symptomEn, code, repair;
        public int skill = 1;
        public float chance, torque, oil, eff, shift, brake, shake, pull, grip, damper, drain, signals, lights, heat, fuel;
        public string Symptom => LocalizationService.IsEnglish ? symptomEn : symptomTr;
    }

    [Serializable]
    public sealed class RepairStep
    {
        public string textTr, textEn, at, tool; public float seconds = 1.8f; public bool low, torque;
        public string Text => LocalizationService.IsEnglish ? textEn : textTr;
    }

    [Serializable]
    public sealed class RepairDef : NamedDef
    {
        public string component; public int labour, level = 1; public string[] parts; public RepairStep[] steps;
        /// <summary>Condition the job brings the component to; 0 = it only clears faults / resets service counters.</summary>
        public float restoreTo;
    }

    [Serializable] public sealed class BusinessTier { public string nameTr, nameEn; public int cost, bays = 1, staff = 1, equipment = 1; public float reputation; public string Name => LocalizationService.IsEnglish ? nameEn : nameTr; }
    [Serializable] public sealed class WashServiceDef : NamedDef { public int price, tier = 1; public float minutes; public string[] stock; }
    [Serializable] public sealed class BusinessConfig { public int repairPrice, washPrice; public float wagePerHour, rentPerHour, openHour, closeHour; public BusinessTier[] repairTiers, washTiers; public WashServiceDef[] washServices; }
    [Serializable] public sealed class RaceRuleDef : NamedDef { public int maxRating = 9999, minRating, maxLevel = 4; public string drive, tyre, banned; }
    [Serializable] public sealed class GarageConfig { public int baseCapacity = 3, slotPrice = 600, maxCapacity = 8; }

    [Serializable]
    public sealed class AutomotiveConfig
    {
        public VehicleSpec[] vehicles; public UpgradeSlot[] slots; public TyreDef[] tyres; public DriveDef[] drives; public PartDef[] parts;
        public SupplierDef[] suppliers; public FaultDef[] faults; public RepairDef[] repairs; public BusinessConfig business; public RaceRuleDef[] events; public GarageConfig garage;
    }

    /// <summary>Loads Resources/Automotive/AutomotiveConfig.json: every number of the vehicle systems lives there.</summary>
    public static class AutomotiveCatalog
    {
        public const string ResourcePath = "Automotive/AutomotiveConfig";
        public const int MaxLevel = 4;
        private static AutomotiveConfig _config;
        private static readonly Dictionary<Type, Dictionary<string, NamedDef>> Index = new Dictionary<Type, Dictionary<string, NamedDef>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _config = null; Index.Clear(); }

        public static AutomotiveConfig Config { get { if (_config == null) Load(); return _config; } }

        private static void Load()
        {
            var text = Resources.Load<TextAsset>(ResourcePath);
            if (text == null) throw new InvalidOperationException("Missing Resources/" + ResourcePath + ".json");
            _config = JsonUtility.FromJson<AutomotiveConfig>(text.text);
            Index.Clear();
            Add(_config.vehicles); Add(_config.slots); Add(_config.tyres); Add(_config.drives); Add(_config.parts); Add(_config.suppliers);
            Add(_config.faults); Add(_config.repairs); Add(_config.events); Add(_config.business.washServices);
        }

        private static void Add<T>(T[] defs) where T : NamedDef
        {
            var map = new Dictionary<string, NamedDef>();
            foreach (T d in defs) map.Add(d.id, d);
            Index[typeof(T)] = map;
        }

        public static T Get<T>(string id) where T : NamedDef
        {
            _ = Config;
            return id != null && Index[typeof(T)].TryGetValue(id, out NamedDef d) ? (T)d : null;
        }

        public static VehicleSpec Vehicle(string id) => Get<VehicleSpec>(id) ?? Config.vehicles[0];
        public static TyreDef Tyre(string id) => Get<TyreDef>(id) ?? Config.tyres[0];

        public static readonly string[] ComponentTr = { "Motor", "Şanzıman", "Fren", "Lastik", "Süspansiyon", "Akü", "Soğutma", "Egzoz", "Kaporta", "Boya", "Ön cam", "İç temizlik", "Dış temizlik" };
        public static readonly string[] ComponentEn = { "Engine", "Transmission", "Brakes", "Tyres", "Suspension", "Battery", "Cooling", "Exhaust", "Body", "Paint", "Windshield", "Interior cleanliness", "Exterior cleanliness" };
        public static string Name(VehicleComponent c) => (LocalizationService.IsEnglish ? ComponentEn : ComponentTr)[(int)c];
        public static VehicleComponent Component(string id) => (VehicleComponent)Enum.Parse(typeof(VehicleComponent), id, true);
        public static string LevelName(int level) => level <= 0 ? (LocalizationService.IsEnglish ? "Stock" : "Stok") : level >= MaxLevel ? "Pro" : "Stage " + level;
    }
}
