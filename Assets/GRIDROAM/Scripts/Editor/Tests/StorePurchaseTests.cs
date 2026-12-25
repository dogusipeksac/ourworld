using System.IO;
using System.Linq;
using NUnit.Framework;
using OurWorld.Core;
using UnityEngine;
using UnityEngine.Purchasing;

namespace OurWorld.Editor.Tests
{
    /// <summary>What is sold, what an order gives, and that one order never pays twice.</summary>
    public class StorePurchaseTests
    {
        private static readonly OurWorldIapProductSpec[] OnSale = OurWorldIapCatalog.MoneyPacks.Concat(OurWorldIapCatalog.DeveloperSupportTiers).ToArray();
        private static readonly OurWorldIapProductSpec[] Hidden = OurWorldIapCatalog.All.Concat(OurWorldIapCatalog.SimulationMicroIaps).ToArray();

        [Test]
        public void Catalog_SellsExactlyTheThreeMoneyPacksAndFiveSupportOptions()
        {
            CollectionAssert.AreEqual(new[] { "money_5000 5000 ₺25", "money_10000 10000 ₺50", "money_100000 100000 ₺250" },
                OurWorldIapCatalog.MoneyPacks.Select(p => $"{p.ProductId.Split('.').Last()} {p.GameMoney} {p.FallbackPriceTr}"));
            CollectionAssert.AreEqual(new[] { "support_dev_10 ₺10", "support_dev_50 ₺50", "support_dev_100 ₺100", "support_dev_200 ₺200", "support_dev_500 ₺500" },
                OurWorldIapCatalog.DeveloperSupportTiers.Select(p => $"{p.ProductId.Split('.').Last()} {p.FallbackPriceTr}"));
            foreach (OurWorldIapProductSpec p in OnSale)
            {
                Assert.IsTrue(OurWorldIapCatalog.IsOnSale(p.ProductId), p.ProductId);
                Assert.AreEqual(ProductType.Consumable, p.Type, p.ProductId + " must be buyable again");
                StringAssert.IsMatch("^com\\.dogusipeksac\\.ourworld\\.[a-z0-9_]+$", p.ProductId);
                foreach (string name in new[] { p.TitleTr, p.TitleEn }) Assert.That(name.Length, Is.InRange(2, 30), name + ": App Store names hold 30 characters");
                foreach (string text in new[] { p.DescTr, p.DescEn }) Assert.That(text.Length, Is.InRange(10, 45), text + ": App Store descriptions hold 45 characters");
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
            string[] sheet = File.ReadAllLines(Path.Combine(Application.dataPath, "../docs/IAP_PRODUCTS.md"));
            foreach (OurWorldIapProductSpec p in OnSale)
            {
                Assert.IsTrue(sheet.Any(l => l.Contains("`" + p.ProductId + "`") && l.Contains(p.FallbackPriceTr.Substring(1) + " TL")), p.ProductId + " or its price is missing from docs/IAP_PRODUCTS.md");
                foreach (string text in new[] { p.TitleTr, p.TitleEn, p.DescTr, p.DescEn }) Assert.IsTrue(sheet.Any(l => l.Contains(p.ProductId.Split('.').Last()) && l.Contains(text)), text + " is missing from docs/IAP_PRODUCTS.md");
            }
            foreach (OurWorldIapProductSpec p in Hidden) Assert.IsFalse(sheet.Any(l => l.StartsWith("|") && l.Contains(p.ProductId)), p.ProductId + " is not on sale");
        }
    }
}
