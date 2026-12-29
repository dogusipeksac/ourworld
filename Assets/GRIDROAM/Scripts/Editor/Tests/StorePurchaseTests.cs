using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OurWorld.Core;
using UnityEngine;
using UnityEngine.Purchasing;

namespace OurWorld.Editor.Tests
{
    /// <summary>What is sold, what an order gives, and that one order never pays twice.</summary>
    public class StorePurchaseTests
    {
        private static readonly OurWorldIapProductSpec[] OnSale = OurWorldIapCatalog.SimulationSpecialItems
            .Concat(OurWorldIapCatalog.PremiumOutfits)
            .Concat(OurWorldIapCatalog.MoneyPacks)
            .Concat(OurWorldIapCatalog.DeveloperSupportTiers)
            .ToArray();
        private static readonly OurWorldIapProductSpec[] Hidden = OurWorldIapCatalog.All.Concat(OurWorldIapCatalog.SimulationMicroIaps).ToArray();

        [Test]
        public void Catalog_SellsExactlyTenSimSpecialsEightOutfitsThreeMoneyPacksAndFiveSupportOptions()
        {
            Assert.AreEqual(10, OurWorldIapCatalog.SimulationSpecialItems.Length);
            Assert.AreEqual(8, OurWorldIapCatalog.PremiumOutfits.Length);
            CollectionAssert.AreEqual(new[] { "money_5000 5000 ₺25", "money_10000 10000 ₺50", "money_100000 100000 ₺250" },
                OurWorldIapCatalog.MoneyPacks.Select(p => $"{p.ProductId.Split('.').Last()} {p.GameMoney} {p.FallbackPriceTr}"));
            CollectionAssert.AreEqual(new[] { "support_dev_10 ₺10", "support_dev_50 ₺50", "support_dev_100 ₺100", "support_dev_200 ₺200", "support_dev_500 ₺500" },
                OurWorldIapCatalog.DeveloperSupportTiers.Select(p => $"{p.ProductId.Split('.').Last()} {p.FallbackPriceTr}"));
            foreach (OurWorldIapProductSpec p in OnSale)
            {
                Assert.IsTrue(OurWorldIapCatalog.IsOnSale(p.ProductId), p.ProductId);
                bool isPermanent = OurWorldIapCatalog.IsSimulationSpecial(p.ProductId) || OurWorldIapCatalog.IsPremiumOutfit(p.ProductId);
                Assert.AreEqual(isPermanent ? ProductType.NonConsumable : ProductType.Consumable, p.Type, p.ProductId + " has wrong ProductType");
                Assert.AreEqual(!isPermanent, OurWorldIapCatalog.IsConsumableProduct(p.ProductId), p.ProductId + " IsConsumableProduct mismatch");
                StringAssert.IsMatch("^com\\.dogusipeksac\\.ourworld\\.[a-z0-9_]+$", p.ProductId);
                foreach (string name in new[] { p.TitleTr, p.TitleEn }) Assert.That(name.Length, Is.InRange(2, 30), name + ": App Store names hold 30 characters");
                foreach (string text in new[] { p.DescTr, p.DescEn }) Assert.That(text.Length, Is.InRange(10, 45), text + ": App Store descriptions hold 45 characters");
            }
            // Verify every single Premium Outfit has its 3D Blender FBX gear, bespoke UV textures & portrait Sprite in Resources!
            foreach (var def in OurWorld.Player.PlayerPremiumOutfitSystem.Definitions)
            {
                Assert.IsNotNull(Resources.Load<GameObject>("Outfits/OutfitGear_" + def.Key), "Missing 3D FBX gear: " + def.Key);
                Assert.IsNotNull(Resources.Load<Texture2D>($"Outfits/Textures/Outfit_{def.Key}_Top"), "Missing Top texture: " + def.Key);
                Assert.IsNotNull(Resources.Load<Texture2D>($"Outfits/Textures/Outfit_{def.Key}_Bottom"), "Missing Bottom texture: " + def.Key);
                Assert.IsNotNull(Resources.Load<Texture2D>($"Outfits/Textures/Outfit_{def.Key}_Shoes"), "Missing Shoes texture: " + def.Key);
                Assert.IsNotNull(Resources.Load<Sprite>("UI/Items/" + def.IconResourceName), "Missing portrait Sprite icon: " + def.IconResourceName);
                if (def.HasTopEmissive)
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>($"Outfits/Textures/Outfit_{def.Key}_Top_Emissive"), "Missing Top Emissive: " + def.Key);
                }
            }
        }

        [Test]
        public void PremiumOutfits_SettleEquipKeepPurchasesAndJsonRoundTrip_All8Work()
        {
            GameObject created = null;
            SaveManager.SuppressPersistence = true;
            SaveManager sm = SaveManager.Instance;
            if (sm == null)
            {
                created = new GameObject("TestSaveManager_OutfitIap");
                sm = created.AddComponent<SaveManager>();
                typeof(SaveManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(sm, null);
            }
            string prevJson = JsonUtility.ToJson(sm.Data);
            try
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new SaveData()), sm.Data);
                SaveData d = sm.Data;
                Assert.IsEmpty(OurWorld.Player.PlayerPremiumOutfitSystem.GetEquippedProductId());
                Assert.IsFalse(OurWorld.Player.PlayerPremiumOutfitSystem.Equip(OurWorldIapCatalog.OutfitGoldTuxedoId, playFeedback: false), "Cannot equip unowned outfit");

                int idx = 0;
                foreach (OurWorldIapProductSpec spec in OurWorldIapCatalog.PremiumOutfits)
                {
                    int tl = int.Parse(spec.FallbackPriceTr.Substring(1));
                    Assert.That(tl, Is.InRange(20, 30), spec.ProductId + " should be priced 20..30 TL");
                    string tx = "outfit-order-" + (++idx);
                    Assert.IsFalse(OurWorldIapManager.IsOwned(spec.ProductId), spec.ProductId);
                    Assert.AreEqual(OurWorldIapManager.Settlement.Paid, OurWorldIapManager.Settle(d, () => true, spec.ProductId, tx), spec.ProductId);
                    Assert.IsTrue(OurWorldIapManager.IsOwned(spec.ProductId), spec.ProductId + " should be owned");
                    Assert.AreEqual(spec.ProductId, d.equippedPremiumOutfitId, "Newly purchased outfit should auto-equip");
                    Assert.AreEqual(OurWorldIapManager.Settlement.AlreadyPaid, OurWorldIapManager.Settle(d, () => true, spec.ProductId, tx), spec.ProductId + " repeat order");
                }

                Assert.IsTrue(OurWorld.Player.PlayerPremiumOutfitSystem.Equip(OurWorldIapCatalog.OutfitCyberStreetId, playFeedback: false));
                Assert.AreEqual(OurWorldIapCatalog.OutfitCyberStreetId, OurWorld.Player.PlayerPremiumOutfitSystem.GetEquippedProductId());

                SaveData fresh = new SaveData();
                SaveManager.KeepPurchases(d, fresh);
                SaveData restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(fresh));
                Assert.IsTrue(restored.ownsIapOutfitGoldTuxedo && restored.ownsIapOutfitCyberStreet && restored.ownsIapOutfitBosphorusCaptain && restored.ownsIapOutfitGtRacer);
                Assert.IsTrue(restored.ownsIapOutfitStreetKing && restored.ownsIapOutfitObsidianBiker && restored.ownsIapOutfitRoyalOttoman && restored.ownsIapOutfitRivieraBoss);
                Assert.AreEqual(OurWorldIapCatalog.OutfitCyberStreetId, restored.equippedPremiumOutfitId);
            }
            finally
            {
                if (created != null)
                {
                    typeof(SaveManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                    Object.DestroyImmediate(created);
                }
                else if (sm != null && sm.Data != null) JsonUtility.FromJsonOverwrite(prevJson, sm.Data);
                SaveManager.SuppressPersistence = false;
            }
        }

        [Test]
        public void SimulationSpecialItems_SettleKeepPurchasesAndGameplayBoosts_All10Work()
        {
            GameObject created = null;
            SaveManager.SuppressPersistence = true;
            SaveManager sm = SaveManager.Instance;
            if (sm == null)
            {
                created = new GameObject("TestSaveManager_SimIap");
                sm = created.AddComponent<SaveManager>();
                typeof(SaveManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(sm, null);
            }
            string prevJson = JsonUtility.ToJson(sm.Data);
            try
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new SaveData()), sm.Data);
                SaveData d = sm.Data;
                d.diving = new DivingSave();
                d.parking = new ParkingSave();
                d.agro = new AgroSave();

                // Baseline measurements before buying any simulation special
                Assert.IsFalse(OurWorld.World.FishingSimulationEconomy.HasSpecialTank);
                Assert.AreEqual(28f, OurWorld.World.FishingSimulationEconomy.MaxOxygenSeconds);
                int baseCooler = OurWorld.World.FishingSimulationEconomy.CoolerCapacity;
                int baseBag = OurWorld.Fishing.FishingProgress.BagCapacity;
                float baseFishBonus = OurWorld.World.FishingSimulationEconomy.GetFishingPriceBonus();
                int baseScan = OurWorld.Automotive.VehicleHealth.ScanSkill(1, false);
                int baseTrainCost = OurWorld.World.SportsCareerSimulation.GetTrainingCost(OurWorld.World.AthleteStatKind.Speed);
                float baseSpeedMul = OurWorld.World.SportsCareerSimulation.GetSpeedMultiplier(OurWorld.World.SportDiscipline.Football);
                int baseCarFee = OurWorld.World.MotorsportCircuitRaceManager.GetEffectiveEntryFee(OurWorld.World.MotorsportDiscipline.CarGtCircuit, 2);
                int baseMotoFee = OurWorld.World.MotorsportCircuitRaceManager.GetEffectiveEntryFee(OurWorld.World.MotorsportDiscipline.MotoGpCircuit, 2);

                Assert.AreEqual(1, baseScan);
                Assert.AreEqual(120, baseCarFee);
                Assert.AreEqual(120, baseMotoFee);

                // Settle every single one of the 10 simulation special IAP products
                int idx = 0;
                foreach (OurWorldIapProductSpec spec in OurWorldIapCatalog.SimulationSpecialItems)
                {
                    string tx = "sim-order-" + (++idx);
                    Assert.IsFalse(OurWorldIapManager.IsOwned(spec.ProductId), spec.ProductId + " should start unowned");
                    Assert.AreEqual(OurWorldIapManager.Settlement.Paid, OurWorldIapManager.Settle(d, () => true, spec.ProductId, tx), spec.ProductId);
                    Assert.IsTrue(OurWorldIapManager.IsOwned(spec.ProductId), spec.ProductId + " should be owned after settle");
                    Assert.AreEqual(OurWorldIapManager.Settlement.AlreadyPaid, OurWorldIapManager.Settle(d, () => true, spec.ProductId, tx), spec.ProductId + " repeat order");
                }

                // Verify real gameplay effects across ALL 10 simulations
                // 1. Diving
                Assert.IsTrue(OurWorld.World.FishingSimulationEconomy.HasSpecialTank);
                Assert.AreEqual(3600f, OurWorld.World.FishingSimulationEconomy.MaxOxygenSeconds);
                Assert.Greater(OurWorld.World.FishingSimulationEconomy.CurrentHarpoonRange, OurWorld.World.FishingSimulationEconomy.HarpoonRanges[0]);
                // 2. Farm / Agro
                OurWorld.Agro.AgroSim.Ensure(d.agro);
                OurWorld.Agro.FarmBuildingDef silo = OurWorld.Agro.AgroCatalog.Building("silo");
                bool built = OurWorld.Agro.AgroFarm.Build(d.agro, "silo", 10f, _ => true, out _);
                Assert.IsTrue(built);
                Assert.AreEqual(10f + silo.hours * 0.5f, OurWorld.Agro.AgroSim.Building(d.agro, "silo").ready, 0.01f);
                // 3. Fishing
                Assert.AreEqual(baseCooler * 2, OurWorld.World.FishingSimulationEconomy.CoolerCapacity);
                Assert.AreEqual(baseBag * 2, OurWorld.Fishing.FishingProgress.BagCapacity);
                Assert.AreEqual(baseFishBonus * 1.40f, OurWorld.World.FishingSimulationEconomy.GetFishingPriceBonus(), 0.01f);
                // 4. Auto Service
                Assert.AreEqual(4, OurWorld.Automotive.VehicleHealth.ScanSkill(1, false));
                Assert.IsTrue(d.hasProObdScanner);
                // 5. Car Wash
                var emptyWash = new AutoBusiness { owned = true };
                var washJob = new BusinessJob { service = OurWorld.Automotive.AutomotiveCatalog.Config.business.washServices[0].id };
                Assert.IsNull(OurWorld.Automotive.BusinessSim.MissingPart(emptyWash, washJob, true));
                // 6. Mall Valet
                Assert.IsTrue(d.hasValetParkSensor && d.hasValetVipRadio && d.hasValetRedCarpet);
                // 7. Parking Academy
                Assert.IsTrue(OurWorld.Parking.ParkingManager.HasPass("mall"));
                int earnedPark = 0;
                var ch = OurWorld.Parking.ParkingCatalog.Config.challenges[0];
                var res = new OurWorld.Parking.ParkingResult { Score = 96, Inside = true, Alignment = 0.99f, Seconds = 20f };
                int earnedBase = 0;
                var baseSave = new SaveData { parking = new ParkingSave() };
                OurWorld.Parking.ParkingProgress.Record(baseSave, res, "Mall", "Perpendicular", ch, assisted: false, day: 1, n => earnedBase += n, out _);
                OurWorld.Parking.ParkingProgress.Record(d, res, "Mall", "Perpendicular", ch, assisted: true, day: 1, n => earnedPark += n, out _);
                Assert.Greater(d.parking.xp, 0, "Smart Park Pilot Pro must award XP even with assistant");
                Assert.AreEqual(earnedBase - ch.reward + Mathf.RoundToInt(ch.reward * 1.50f), earnedPark);
                // 8. Sports
                Assert.AreEqual(Mathf.RoundToInt(baseTrainCost * 0.50f), OurWorld.World.SportsCareerSimulation.GetTrainingCost(OurWorld.World.AthleteStatKind.Speed));
                Assert.AreEqual(baseSpeedMul + 0.20f, OurWorld.World.SportsCareerSimulation.GetSpeedMultiplier(OurWorld.World.SportDiscipline.Football), 0.001f);
                // 9. Car Racing Circuit
                Assert.AreEqual(0, OurWorld.World.MotorsportCircuitRaceManager.GetEffectiveEntryFee(OurWorld.World.MotorsportDiscipline.CarGtCircuit, 2));
                Assert.AreEqual(1275, OurWorld.World.MotorsportCircuitRaceManager.GetEffectiveFirstPlacePrize(OurWorld.World.MotorsportDiscipline.CarGtCircuit, 2));
                // 10. MotoGP Racing Circuit
                Assert.AreEqual(0, OurWorld.World.MotorsportCircuitRaceManager.GetEffectiveEntryFee(OurWorld.World.MotorsportDiscipline.MotoGpCircuit, 2));
                Assert.AreEqual(1275, OurWorld.World.MotorsportCircuitRaceManager.GetEffectiveFirstPlacePrize(OurWorld.World.MotorsportDiscipline.MotoGpCircuit, 2));

                // SaveManager.KeepPurchases + JSON round-trip preserves ALL 10
                SaveData fresh = new SaveData();
                SaveManager.KeepPurchases(d, fresh);
                SaveData restored = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(fresh));
                Assert.IsTrue(restored.ownsIapSimDivingScuba && restored.diving.specialTankOwned);
                Assert.IsTrue(restored.ownsIapSimAgroMaster && restored.ownsIapSimFishingSonar);
                Assert.IsTrue(restored.ownsIapSimAutoProKit && restored.ownsIapSimWashTurbo);
                Assert.IsTrue(restored.ownsIapSimValetVip && restored.ownsIapSimParkingPilot);
                Assert.IsTrue(restored.ownsIapSimSportsPro && restored.ownsIapSimCarRaceNitro && restored.ownsIapSimMotoRaceGp);
            }
            finally
            {
                if (created != null)
                {
                    typeof(SaveManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                    Object.DestroyImmediate(created);
                }
                else if (sm != null && sm.Data != null) JsonUtility.FromJsonOverwrite(prevJson, sm.Data);
                SaveManager.SuppressPersistence = false;
            }
        }

        [Test]
        public void OldPacks_AreNotOnSale_AndShownOnlyToOwners()
        {
            Assert.AreEqual(10, Hidden.Length);
            foreach (OurWorldIapProductSpec p in Hidden)
            {
                Assert.IsFalse(OurWorldIapCatalog.IsOnSale(p.ProductId), p.ProductId);
                Assert.IsTrue(OurWorldIapCatalog.BuildProductDefinitions().Any(d => d.id == p.ProductId), p.ProductId + " must stay registered for past owners");
            }
        }

        [Test]
        public void MoneyPack_PaysOncePerOrder_AndAgainForANewOrder()
        {
            var d = new SaveData { money = 100 };
            int saves = 0;
            bool Save() { saves++; return true; }
            string id = OurWorldIapCatalog.Money10000Id;
            Assert.AreEqual(OurWorldIapManager.Settlement.Paid, OurWorldIapManager.Settle(d, Save, id, "order-1"));
            Assert.AreEqual(10100, d.money);
            Assert.AreEqual(OurWorldIapManager.Settlement.AlreadyPaid, OurWorldIapManager.Settle(d, Save, id, "order-1"));
            Assert.AreEqual(10100, d.money, "The same order paid twice");
            Assert.AreEqual(OurWorldIapManager.Settlement.Paid, OurWorldIapManager.Settle(d, Save, id, "order-2"));
            Assert.AreEqual(20100, d.money);
            Assert.AreEqual(3, saves, "Every settled order is written before it is confirmed");
        }

        [Test]
        public void MoneyPack_ClosedBeforeConfirm_IsNotPaidAgainAfterRestart()
        {
            var d = new SaveData { money = 0 };
            string disk = null;
            OurWorldIapManager.Settle(d, () => { disk = JsonUtility.ToJson(d); return true; }, OurWorldIapCatalog.Money5000Id, "order-1");
            SaveData restarted = JsonUtility.FromJson<SaveData>(disk);
            Assert.AreEqual(OurWorldIapManager.Settlement.AlreadyPaid, OurWorldIapManager.Settle(restarted, () => true, OurWorldIapCatalog.Money5000Id, "order-1"));
            Assert.AreEqual(5000, restarted.money);
        }

        [Test]
        public void MoneyPack_FailedSave_IsNotConfirmed_AndRetryDoesNotPayTwice()
        {
            var d = new SaveData { money = 0 };
            string id = OurWorldIapCatalog.Money100000Id;
            Assert.AreEqual(OurWorldIapManager.Settlement.NotReady, OurWorldIapManager.Settle(d, () => false, id, "order-1"));
            Assert.AreEqual(OurWorldIapManager.Settlement.AlreadyPaid, OurWorldIapManager.Settle(d, () => true, id, "order-1"));
            Assert.AreEqual(100000, d.money);
        }

        [Test]
        public void OrderWithoutSaveNumberOrProduct_GivesNothing()
        {
            var d = new SaveData { money = 7 };
            Assert.AreEqual(OurWorldIapManager.Settlement.NotReady, OurWorldIapManager.Settle(null, () => true, OurWorldIapCatalog.Money5000Id, "order-1"));
            Assert.AreEqual(OurWorldIapManager.Settlement.NotReady, OurWorldIapManager.Settle(d, () => true, OurWorldIapCatalog.Money5000Id, ""));
            Assert.AreEqual(OurWorldIapManager.Settlement.NotReady, OurWorldIapManager.Settle(d, () => true, "com.dogusipeksac.ourworld.unknown", "order-1"));
            Assert.AreEqual(7, d.money);
        }

        [Test]
        public void Support_GivesNoAdvantage()
        {
            foreach (OurWorldIapProductSpec tier in OurWorldIapCatalog.DeveloperSupportTiers)
            {
                var d = new SaveData();
                var untouched = new SaveData();
                Assert.AreEqual(OurWorldIapManager.Settlement.Paid, OurWorldIapManager.Settle(d, () => true, tier.ProductId, "order-1"));
                Assert.AreEqual(1, d.devSupportCount);
                d.devSupportCount = 0; d.devSupportTotalTl = 0; d.processedIapOrderIds.Clear();
                Assert.AreEqual(JsonUtility.ToJson(untouched), JsonUtility.ToJson(d), tier.ProductId + " changed something in the game");
            }
        }

        [Test]
        public void ResetOrRestoredSave_KeepsPaidPacksAndOrderNumbers()
        {
            var old = new SaveData { ownsIapLuxuryGarageBoat = true, ownsIapFarmGoldenTractor = true, money = 9000 };
            old.processedIapOrderIds.Add("order-1");
            var fresh = new SaveData { ownsIapVipPetAccessories = true, money = 5 };
            fresh.processedIapOrderIds.Add("order-0");
            SaveManager.KeepPurchases(old, fresh);
            Assert.IsTrue(fresh.ownsIapLuxuryGarageBoat && fresh.ownsIapFarmGoldenTractor && fresh.ownsIapVipPetAccessories);
            Assert.IsFalse(fresh.ownsIapTacticalWeaponSkins);
            CollectionAssert.AreEquivalent(new[] { "order-0", "order-1" }, fresh.processedIapOrderIds);
            Assert.AreEqual(5, fresh.money, "Only purchases carry over, not the balance");
        }

        [Test]
        public void EveryFailure_HasAPlainMessageInBothLanguages()
        {
            foreach (PurchaseFailureReason reason in System.Enum.GetValues(typeof(PurchaseFailureReason)))
                foreach (bool en in new[] { true, false })
                {
                    string text = OurWorldIapManager.FailureMessage(reason, en);
                    Assert.IsNotEmpty(text);
                    StringAssert.DoesNotContain(reason.ToString(), text);
                }
        }

        [Test]
        public void ConsoleSheet_ListsEveryProductOnSaleAsInTheCatalog()
        {
            string[] sheet = File.ReadAllLines(Path.Combine(Application.dataPath, "../Docs/IAP_PRODUCTS.md"));
            foreach (OurWorldIapProductSpec p in OnSale)
            {
                string typeLabel = p.Type == ProductType.NonConsumable ? "Non-Consumable" : "Consumable";
                Assert.IsTrue(sheet.Any(l => l.Contains("`" + p.ProductId + "`") && l.Contains(p.FallbackPriceTr.Substring(1) + " TL") && l.Contains(typeLabel)), p.ProductId + " or its price/type is missing from Docs/IAP_PRODUCTS.md");
                foreach (string text in new[] { p.TitleTr, p.TitleEn, p.DescTr, p.DescEn }) Assert.IsTrue(sheet.Any(l => l.Contains(p.ProductId.Split('.').Last()) && l.Contains(text)), text + " is missing from Docs/IAP_PRODUCTS.md");
            }
            foreach (OurWorldIapProductSpec p in Hidden) Assert.IsFalse(sheet.Any(l => l.StartsWith("|") && l.Contains(p.ProductId)), p.ProductId + " is not on sale");
        }
    }
}
