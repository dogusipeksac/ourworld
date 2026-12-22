using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OurWorld.Automotive;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    public sealed class AutomotiveTests
    {
        private static SaveData Save(params string[] cars)
        {
            var d = new SaveData { money = 100000, ownedVehicleIds = new List<string>(cars.Length == 0 ? new[] { VehicleGarage.Starter } : cars) };
            d.activeOwnedVehicleId = d.ownedVehicleIds[0];
            return d;
        }

        private static PerformanceSheet Sheet(string car, Action<VehicleRecord> change = null)
        {
            var r = new VehicleRecord { id = car };
            change?.Invoke(r);
            return VehiclePerformanceCalculator.Measure(VehiclePerformanceCalculator.Build(AutomotiveCatalog.Vehicle(car), r), ConditionEffects.Healthy);
        }

        [Test]
        public void Config_ReferencesExist()
        {
            AutomotiveConfig c = AutomotiveCatalog.Config;
            foreach (UpgradeSlot s in c.slots) { Assert.That(s.levels.Length, Is.EqualTo(AutomotiveCatalog.MaxLevel), s.id); AutomotiveCatalog.Component(s.component); Assert.That(s.levels.Select(l => l.price), Is.Ordered, s.id); }
            foreach (FaultDef f in c.faults) { AutomotiveCatalog.Component(f.component); Assert.NotNull(AutomotiveCatalog.Get<RepairDef>(f.repair), f.id + " has no repair"); Assert.That(f.symptomTr, Is.Not.Empty); }
            foreach (RepairDef r in c.repairs)
            {
                AutomotiveCatalog.Component(r.component);
                Assert.That(r.steps.Length, Is.GreaterThanOrEqualTo(2), r.id + " must be a real job, not one button");
                foreach (string p in r.parts) Assert.NotNull(AutomotiveCatalog.Get<PartDef>(p), r.id + " needs unknown part " + p);
                foreach (RepairStep s in r.steps) Assert.That(Enum.TryParse(s.tool, out ServiceTool _), r.id + ": " + s.tool);
                Assert.That(r.steps.Count(s => s.at == "lift") % 2, Is.EqualTo(0), r.id + " leaves the car in the air");
            }
            foreach (WashServiceDef w in c.business.washServices) foreach (string p in w.stock) Assert.NotNull(AutomotiveCatalog.Get<PartDef>(p), p);
            foreach (string id in new[] { "local", "oem", "race" }) Assert.NotNull(AutomotiveCatalog.Get<SupplierDef>(id));
            foreach (UpgradeSlot s in c.slots) Assert.That(TuningPanel.InstallJob(s, 1).steps.Count(x => x.at == "lift") % 2, Is.EqualTo(0));
        }

        [Test]
        public void StockSedan_IsNeutral_AndInClassC()
        {
            DynamicsProfile p = VehiclePerformanceCalculator.Build(AutomotiveCatalog.Vehicle(VehicleGarage.Starter), new VehicleRecord { id = VehicleGarage.Starter });
            foreach (float v in new[] { p.Torque, p.Brake, p.FrontGrip, p.RearGrip, p.SpringF, p.SpringR, p.Damper, p.FinalDrive, p.GearSpread, p.ShiftTime, p.Efficiency, p.WetGrip, p.DirtGrip, p.HeatRate, p.Cooling }) Assert.That(v, Is.EqualTo(1f).Within(.001f));
            Assert.That(p.MassKg, Is.EqualTo(1350f));
            PerformanceSheet s = Sheet(VehicleGarage.Starter);
            Debug.Log("[SHEETS] " + string.Join(" | ", AutomotiveCatalog.Config.vehicles.Select(v => { PerformanceSheet x = Sheet(v.id); PerformanceSheet m = Sheet(v.id, r => { foreach (UpgradeSlot u in AutomotiveCatalog.Config.slots) r.SetLevel(u.id, 4); r.setup.tyre = "slick"; }); return $"{v.id}: {x.Horsepower}hp {x.ZeroToHundred:0.0}s {x.TopSpeed}km/h {x.BrakeDistance:0}m {x.Lateral:0.00} {x.Rating}{x.Tier} -> {m.Horsepower}hp {m.ZeroToHundred:0.0}s {m.TopSpeed}km/h {m.BrakeDistance:0}m {m.Lateral:0.00} {m.Rating}{m.Tier}"; })));
            Assert.That(s.Tier, Is.EqualTo("C"));
            Assert.That(s.ZeroToHundred, Is.InRange(6f, 13f)); Assert.That(s.TopSpeed, Is.InRange(150, 230));
        }

        [Test]
        public void EveryUpgrade_ChangesTheCar()
        {
            foreach (UpgradeSlot s in AutomotiveCatalog.Config.slots)
                for (int level = 1; level <= 4; level++)
                {
                    var r = new VehicleRecord { id = VehicleGarage.Starter }; r.SetLevel(s.id, level);
                    var before = new VehicleRecord { id = VehicleGarage.Starter }; before.SetLevel(s.id, level - 1);
                    VehicleSpec spec = AutomotiveCatalog.Vehicle(r.id);
                    Assert.That(JsonUtility.ToJson(new Box(VehiclePerformanceCalculator.Build(spec, r))), Is.Not.EqualTo(JsonUtility.ToJson(new Box(VehiclePerformanceCalculator.Build(spec, before)))), s.id + " " + level);
                }
            Assert.That(Sheet(VehicleGarage.Starter, r => r.SetLevel("turbo", 3)).ZeroToHundred, Is.LessThan(Sheet(VehicleGarage.Starter).ZeroToHundred));
            Assert.That(Sheet(VehicleGarage.Starter, r => { r.SetLevel("brakes", 3); r.setup.tyre = "sport"; }).BrakeDistance, Is.LessThan(Sheet(VehicleGarage.Starter).BrakeDistance));
            int fresh = Sheet(VehicleGarage.Starter, r => r.SetLevel("ecu", 3)).Horsepower, worn = Sheet(VehicleGarage.Starter, r => { r.SetLevel("ecu", 3); r.upgrades[0].wear = 1f; }).Horsepower;
            Assert.That(worn, Is.LessThan(fresh), "a worn part must lose performance");
        }

        [Test]
        public void Paint_TouchesTheBodyOnly_OnEveryCarModel()
        {
            string[] cars = UnityEditor.AssetDatabase.FindAssets("Vehicle_ t:Prefab", new[] { "Assets/GRIDROAM/Prefabs" }).Select(UnityEditor.AssetDatabase.GUIDToAssetPath).Where(x => !x.Contains("Placeholder")).ToArray(); Assert.That(cars.Length, Is.GreaterThan(5));
            foreach (string path in cars)
            {
                MeshRenderer body = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "BlenderCarMesh");
                Assert.That(body.sharedMaterials.Select(m => VehicleLookApplier.IsPaint(body, m)), Is.EqualTo(body.sharedMaterials.Select((m, i) => i == 0)), path + ": " + string.Join(", ", body.sharedMaterials.Select(m => m.name)));
            }
        }

        [Test]
        public void WheelSizes_TradeDryGripForWetGripAndWeight()
        {
            VehicleSpec spec = AutomotiveCatalog.Vehicle(VehicleGarage.Starter);
            DynamicsProfile Fit(int rim, int width, int tyre) { var r = new VehicleRecord { id = VehicleGarage.Starter }; r.look.rimSize = rim; r.look.rimWidth = width; r.look.tyreWidth = tyre; return VehiclePerformanceCalculator.Build(spec, r); }
            DynamicsProfile stock = Fit(0, 0, 0), wide = Fit(0, 2, 3), narrowRim = Fit(0, 0, 3), big = Fit(3, 0, 0);
            Assert.That(wide.FrontGrip, Is.GreaterThan(stock.FrontGrip)); Assert.That(wide.WetGrip * wide.FrontGrip, Is.LessThan(stock.WetGrip * stock.FrontGrip), "wide tyres float in the rain");
            Assert.That(narrowRim.FrontGrip, Is.LessThan(wide.FrontGrip), "a wide tyre needs a wide rim");
            Assert.That(big.MassKg, Is.GreaterThan(stock.MassKg)); Assert.That(big.SteerRate, Is.GreaterThan(stock.SteerRate)); Assert.That(big.DirtGrip, Is.LessThan(stock.DirtGrip));
            Assert.That(VehiclePerformanceCalculator.TyreCode(new VehicleLook()), Is.EqualTo("205/55 R16")); Assert.That(VehiclePerformanceCalculator.TyreCode(new VehicleLook { rimSize = 2, tyreWidth = 1 }), Is.EqualTo("225/40 R18"));
            var a = new VehicleLook(); var b = new VehicleLook { rimSize = 2, steering = 1, gauges = 2 }; Assert.That(TuningPanel.LookCost(a, b), Is.GreaterThan(0)); Assert.That(TuningPanel.LookCost(b, b), Is.Zero);
        }

        [Serializable] private sealed class Box
        {
            public float[] v;
            public Box(DynamicsProfile p) => v = typeof(DynamicsProfile).GetFields().Select(f => Convert.ToSingle(f.GetValue(p))).ToArray();
        }

        [Test]
        public void Migration_KeepsUpgrades_AndCarsStaySeparate()
        {
            SaveData d = Save(VehicleGarage.Starter, "car_turkuaz_gt");
            d.carEngineStage = 2; d.carTurboStage = 1; d.vehicleCareTyreWear = .4f; d.carPaintIndex = 3;
            VehicleGarage.Ensure(d);
            Assert.That(VehicleGarage.Find(d, VehicleGarage.Starter).LevelOf("ecu"), Is.EqualTo(2));
            Assert.That(VehicleGarage.Find(d, "car_turkuaz_gt").LevelOf("ecu"), Is.EqualTo(2), "an owned car keeps the upgrades it shared before");
            VehicleRecord first = VehicleGarage.RecordFor(d);
            first.SetLevel("ecu", 4); VehicleGarage.PushUpgrades(d, first);
            VehicleGarage.StoreActive(d); d.activeOwnedVehicleId = "car_turkuaz_gt"; VehicleGarage.Ensure(d);
            Assert.That(d.carEngineStage, Is.EqualTo(2)); Assert.That(d.vehicleCareTyreWear, Is.EqualTo(0f).Within(.001f), "the other car has its own tyres");
            VehicleGarage.StoreActive(d); d.activeOwnedVehicleId = VehicleGarage.Starter; VehicleGarage.Ensure(d);
            Assert.That(VehicleGarage.RecordFor(d).LevelOf("ecu"), Is.EqualTo(4)); Assert.That(d.vehicleCareTyreWear, Is.EqualTo(.4f).Within(.01f)); Assert.That(d.carPaintIndex, Is.EqualTo(3));
        }

        [Test]
        public void SaveRoundTrip_KeepsEverything()
        {
            SaveData d = Save(); VehicleRecord r = VehicleGarage.RecordFor(d);
            VehicleHealth.AddFault(r, "coolant_leak", true); r.setup.camberF = -2.1f; r.savedSetups.Add(TuningPanel.Preset("drift")); r.look.number = "34"; r.look.rimDesign = 2;
            PartsStore.Add(d.automotive.parts, "oil_kit", 3, .9f); d.automotive.workshop.owned = true;
            SaveData back = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(d)); VehicleRecord b = VehicleGarage.RecordFor(back);
            Assert.True(b.HasFault("coolant_leak")); Assert.That(b.setup.camberF, Is.EqualTo(-2.1f)); Assert.That(b.savedSetups[0].tyre, Is.EqualTo("drift"));
            Assert.That(b.look.number, Is.EqualTo("34")); Assert.That(b.look.rimDesign, Is.EqualTo(2)); Assert.That(PartsStore.Count(back.automotive.parts, "oil_kit"), Is.EqualTo(3)); Assert.True(back.automotive.workshop.owned);
            SaveData old = JsonUtility.FromJson<SaveData>("{\"money\":5}"); Assert.NotNull(VehicleGarage.RecordFor(old), "a save from before this feature loads");
        }

        [Test]
        public void Faults_HurtTheCar_AreHiddenUntilScanned_AndRepairsClearThem()
        {
            foreach (FaultDef f in AutomotiveCatalog.Config.faults)
            {
                SaveData d = Save(); VehicleRecord r = VehicleGarage.RecordFor(d);
                string healthy = JsonUtility.ToJson(new Effects(VehicleHealth.Effects(d, r)));
                VehicleHealth.AddFault(r, f.id);
                bool drains = f.id == "oil_leak" || f.id == "alternator_fault";
                if (!drains) Assert.That(JsonUtility.ToJson(new Effects(VehicleHealth.Effects(d, r))), Is.Not.EqualTo(healthy), f.id + " has no effect");
                Assert.That(VehicleHealth.Scan(r, f.skill - 1, null), Is.EqualTo(1)); Assert.False(r.faults[0].known);
                Assert.That(VehicleHealth.Scan(r, f.skill, null), Is.EqualTo(0)); Assert.True(r.faults[0].known);
                VehicleHealth.Complete(d, r, AutomotiveCatalog.Get<RepairDef>(f.repair), 1f);
                Assert.That(r.faults, Is.Empty, f.id);
            }
        }

        [Serializable] private sealed class Effects { public string[] v; public Effects(ConditionEffects e) => v = typeof(ConditionEffects).GetFields().Where(f => !f.IsStatic).Select(f => f.GetValue(e).ToString()).ToArray(); }

        [Test]
        public void Repair_RestoresCondition_LimitedByQuality()
        {
            RepairDef op = AutomotiveCatalog.Config.repairs.First(x => x.component == "brake" && x.restoreTo >= .9f);
            foreach (float q in new[] { .7f, 1f })
            {
                SaveData d = Save(); VehicleRecord r = VehicleGarage.RecordFor(d);
                VehicleHealth.Set(d, r, VehicleComponent.Brake, .2f); VehicleHealth.Complete(d, r, op, q);
                Assert.That(VehicleHealth.Get(d, r, VehicleComponent.Brake), Is.EqualTo(op.restoreTo * q).Within(.01f)); Assert.That(d.vehicleCareBrakeWear, Is.EqualTo(1f - op.restoreTo * q).Within(.01f));
            }
        }

        [Test]
        public void Orders_ArriveLater_AndMissingPartsStayMissing()
        {
            SaveData d = Save(); int paid = 0;
            Assert.False(PartsStore.Take(d.automotive.parts, "oil_kit", out _));
            Assert.False(PartsStore.Order(d, "oil_kit", "oem", 2, false, c => false, 10f, out _)); Assert.That(d.automotive.orders, Is.Empty);
            Assert.True(PartsStore.Order(d, "oil_kit", "oem", 2, false, c => { paid = c; return true; }, 10f, out _)); Assert.That(paid, Is.GreaterThan(0));
            Assert.That(PartsStore.Deliver(d, 12.9f), Is.EqualTo(0)); Assert.That(PartsStore.Deliver(d, 13.1f), Is.EqualTo(1)); Assert.That(PartsStore.Count(d.automotive.parts, "oil_kit"), Is.EqualTo(2));
        }

        [Test]
        public void Wash_CleansOnlyWhatIsTouched_AndDryMudScratches()
        {
            var m = new DirtMask(); for (int i = 0; i < DirtMask.Cells; i++) { m.Mud[i] = .8f; m.Dust[i] = .5f; }
            float all = m.Dirtiness;
            Assert.That(m.Scrub(0, .2f), Is.GreaterThan(0f), "dry mud scratches"); m.AddFoam(1, 1f); Assert.That(m.Scrub(1, .2f), Is.EqualTo(0f));
            m.Around(m.CellPosition(DirtMask.Index(1, 8, 4)), Vector3.left, .4f, (i, w) => m.Rinse(i, 3f * w));
            Assert.That(m.Dirtiness, Is.InRange(all * .8f, all - .001f), "one spot must not clean the whole car"); Assert.That(m.Mud[DirtMask.Index(2, 8, 4)], Is.EqualTo(.8f));
            Assert.False(m.Polish(DirtMask.Index(2, 8, 4), .5f), "no wax on dirt");
            var copy = new DirtMask(); Assert.True(copy.Decode(m.Encode())); Assert.That(copy.Dirtiness, Is.EqualTo(m.Dirtiness).Within(.01f)); Assert.False(copy.Decode("x"));
            Assert.That(CarWashSession.JetPower(110, 1f, 25, 1f), Is.GreaterThan(CarWashSession.JetPower(110, 2.5f, 25, 1f))); Assert.That(CarWashSession.JetPower(110, 1f, 25, 1f), Is.GreaterThan(CarWashSession.JetPower(110, 1f, 25, .2f)));
            Assert.That(CarWashSession.JetHarm(150, .15f, 15), Is.GreaterThan(0f)); Assert.That(CarWashSession.JetHarm(110, 1f, 15), Is.EqualTo(0f)); Assert.That(CarWashSession.JetHarm(150, .15f, 40), Is.EqualTo(0f));
        }

        [Test]
        public void Setup_LoadsOnlyWhatTheCarCanDo()
        {
            var r = new VehicleRecord { id = VehicleGarage.Starter }; r.tyresOwned.Add("stock");
            string missing = TuningPanel.LoadInto(r, TuningPanel.Preset("circuit"));
            Assert.That(missing, Is.Not.Empty); Assert.That(r.setup.tyre, Is.EqualTo("stock")); Assert.That(r.setup.springF, Is.EqualTo(1f)); Assert.That(r.setup.ecuMap, Is.EqualTo(1));
            foreach (UpgradeSlot s in AutomotiveCatalog.Config.slots) r.SetLevel(s.id, 2); r.tyresOwned.Add("semislick");
            Assert.That(TuningPanel.LoadInto(r, TuningPanel.Preset("circuit")), Is.Empty); Assert.That(r.setup.springF, Is.EqualTo(1.5f));
        }

        [Test]
        public void RaceClasses_KeepStrongCarsOutOfTheBeginnerLeague()
        {
            RaceRuleDef amateur = AutomotiveCatalog.Get<RaceRuleDef>("circuit_0"), champions = AutomotiveCatalog.Get<RaceRuleDef>("circuit_2"), drift = AutomotiveCatalog.Get<RaceRuleDef>("drift");
            var r = new VehicleRecord { id = VehicleGarage.Starter };
            Assert.True(RaceRules.Allowed(amateur, Sheet(r.id).Rating, r, out _)); Assert.False(RaceRules.Allowed(champions, Sheet(r.id).Rating, r, out string why)); Assert.That(why, Is.Not.Empty);
            foreach (UpgradeSlot s in AutomotiveCatalog.Config.slots) r.SetLevel(s.id, 4); r.setup.tyre = "slick";
            int max = VehiclePerformanceCalculator.Measure(VehiclePerformanceCalculator.Build(AutomotiveCatalog.Vehicle(r.id), r), ConditionEffects.Healthy).Rating;
            Assert.False(RaceRules.Allowed(amateur, max, r, out _)); Assert.True(RaceRules.Allowed(champions, max, r, out _));
            Assert.False(RaceRules.Allowed(amateur, 100, r, out why), "top level parts are barred from the beginner league"); Assert.That(why, Is.Not.Empty);
            var strict = new RaceRuleDef { id = "x", nameTr = "x", nameEn = "x", banned = "nitro" }; var n = new VehicleRecord { id = VehicleGarage.Starter }; Assert.True(RaceRules.Allowed(strict, 100, n, out _)); n.SetLevel("nitro", 1); Assert.False(RaceRules.Allowed(strict, 100, n, out _));
            Assert.True(RaceRules.Allowed(drift, 400, r, out _)); r.setup.drive = "AWD"; Assert.False(RaceRules.Allowed(drift, 400, r, out _));
        }

        // --- Businesses ------------------------------------------------------------------------------------------------

        private static AutoBusiness Shop(SaveData d, bool wash, int tier = 0)
        {
            Assert.True(BusinessSim.Buy(d, wash, c => true));
            AutoBusiness b = wash ? d.automotive.wash : d.automotive.workshop; b.tier = tier;
            foreach (PartDef p in AutomotiveCatalog.Config.parts) PartsStore.Add(b.stock, p.id, 60, 1f);
            return b;
        }

        [TestCase(false)] [TestCase(true)]
        public void Business_WithStaff_EarnsWhileThePlayerIsAway(bool wash)
        {
            SaveData d = Save(); AutoBusiness b = Shop(d, wash, 1); var rnd = new System.Random(5);
            BusinessSim.Hire(b, wash, 2, rnd); BusinessSim.Hire(b, wash, 2, rnd);
            BusinessSim.Advance(d, 24f, rnd); BusinessSim.Advance(d, 24f * 6f, rnd);
            int served = b.ledger.Sum(x => x.served), revenue = b.ledger.Sum(x => x.revenue), expenses = b.ledger.Sum(x => x.expenses);
            Debug.Log($"[SHEETS] business wash={wash}: served {served}, lost {b.ledger.Sum(x => x.lost)}, revenue {revenue}, expenses {expenses}, reputation {b.reputation:0}, satisfaction {b.satisfaction:0.00}");
            Assert.That(served, Is.GreaterThan(10)); Assert.That(b.cash, Is.EqualTo(revenue - expenses)); Assert.That(revenue, Is.GreaterThan(expenses)); Assert.That(b.reputation, Is.GreaterThan(25f));
        }

        [Test]
        public void Business_ShortageBlocksTheJob_AndNoStaffLosesCustomers()
        {
            SaveData d = Save(); AutoBusiness b = Shop(d, false); var rnd = new System.Random(2);
            b.stock.Clear();
            var j = new BusinessJob { uid = 1, service = "brake_pads", car = VehicleGarage.Starter, customer = "A", need = 1f, patience = 5f, stage = BusinessSim.Queued };
            b.jobs.Add(j); Assert.False(BusinessSim.Start(b, false, j, "player", out string missing)); Assert.That(missing, Is.EqualTo("brake_pads")); Assert.That(j.stage, Is.EqualTo(BusinessSim.Queued));
            PartsStore.Add(b.stock, "brake_pads", 1, .9f); Assert.True(BusinessSim.Start(b, false, j, "player", out _)); Assert.That(PartsStore.Count(b.stock, "brake_pads"), Is.EqualTo(0));
            j.estimate = 100; int before = b.cash; BusinessSim.Finish(b, false, j, 1f, 10f); Assert.That(b.cash, Is.GreaterThanOrEqualTo(before + 100)); Assert.That(b.jobs, Is.Empty);
            float rep = b.reputation; BusinessSim.Advance(d, 8f, rnd); BusinessSim.Advance(d, 60f, rnd);
            Assert.That(b.ledger.Sum(x => x.lost), Is.GreaterThan(0)); Assert.That(b.reputation, Is.LessThan(rep));
        }

        [Test]
        public void Business_PriceUpgradeAndClosing()
        {
            SaveData d = Save(); AutoBusiness b = Shop(d, true);
            b.priceFactor = .8f; float cheap = BusinessSim.AcceptChance(b); b.priceFactor = 1.6f; Assert.That(BusinessSim.AcceptChance(b), Is.LessThan(cheap * .5f));
            b.reputation = 10f; Assert.False(BusinessSim.Upgrade(b, true, c => true)); b.reputation = 90f; Assert.False(BusinessSim.Upgrade(b, true, c => false)); Assert.True(BusinessSim.Upgrade(b, true, c => true)); Assert.That(BusinessSim.Washes(b).Any(w => w.id == "pressure"));
            b.open = false; b.jobs.Clear(); BusinessSim.Advance(d, 8f, new System.Random(1)); BusinessSim.Advance(d, 50f, new System.Random(1)); Assert.That(b.jobs, Is.Empty); Assert.That(b.ledger.Sum(x => x.served), Is.EqualTo(0));
            foreach (string id in AutomotiveCatalog.Config.repairs.Select(r => r.id)) Assert.That(BusinessSim.FairPrice(id, false), Is.GreaterThan(BusinessSim.MaterialCost(id, false)), id);
        }
    }
}
