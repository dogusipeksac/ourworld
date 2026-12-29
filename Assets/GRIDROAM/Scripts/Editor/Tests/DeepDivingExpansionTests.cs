using System.Reflection;
using NUnit.Framework;
using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    public sealed class DeepDivingExpansionTests
    {
        private bool _prevSuppress;
        private SaveManager _tempSaveMgr;

        [SetUp]
        public void SetUp()
        {
            _prevSuppress = SaveManager.SuppressPersistence;
            SaveManager.SuppressPersistence = true;
            if (SaveManager.Instance == null)
            {
                var go = new GameObject("TempSaveManager_DeepDiveTest");
                _tempSaveMgr = go.AddComponent<SaveManager>();
                typeof(SaveManager)
                    .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.Invoke(_tempSaveMgr, null);
            }
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempSaveMgr != null)
            {
                typeof(SaveManager)
                    .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                    ?.SetValue(null, null);
                Object.DestroyImmediate(_tempSaveMgr.gameObject);
                _tempSaveMgr = null;
            }
            SaveManager.SuppressPersistence = _prevSuppress;
        }

        [Test]
        public void Bathymetry_IsSignificantlyDeeper_WhileKeepingShoresAndShoalsGrounded()
        {
            // Bosphorus coastal shelf stays gently swimmable near Uskudar quay
            float shoreY = BosphorusBathymetry.FloorAt(-577f, -148f);
            Assert.That(shoreY, Is.InRange(-3.5f, -1.6f), "Coastal shelf should remain gentle near quay");

            // Sunken Taka pocket deepened to ~-11.2m
            float takaY = BosphorusBathymetry.FloorAt(BosphorusBathymetry.TakaPocketCenter.x, BosphorusBathymetry.TakaPocketCenter.y);
            Assert.That(takaY, Is.LessThan(-10.5f), "Taka pocket should be deepened past -10.5m");

            // Deep central shipping channel & Bridge trench deepened past -18.5m / -21.8m
            float channelY = BosphorusBathymetry.FloorAt(-660f, 120f);
            float trenchY = BosphorusBathymetry.FloorAt(BosphorusBathymetry.BridgeDeepPocketCenter.x, BosphorusBathymetry.BridgeDeepPocketCenter.y);
            Assert.That(channelY, Is.LessThan(-18.5f), "Central Bosphorus channel should be deeper than -18.5m");
            Assert.That(trenchY, Is.LessThan(-21.8f), "Bridge deep trench should reach ~-22.6m");

            // Grounded Maiden's Tower shoal and Bosphorus bridge pylon caissons must never float
            float kizY = BosphorusBathymetry.FloorAt(BosphorusBathymetry.KizKulesiCenter.x, BosphorusBathymetry.KizKulesiCenter.y);
            float pylonY = BosphorusBathymetry.FloorAt(-610f, 0f);
            Assert.That(kizY, Is.GreaterThan(-2.4f), "Kiz Kulesi rocky shoal must stay grounded");
            Assert.That(pylonY, Is.GreaterThan(-2.5f), "Bridge pylon caisson must stay grounded");

            // Surrounding ocean and East Reef deepened cleanly
            Assert.That(IslandDesertedOceanBuilder.OceanFloorY, Is.LessThanOrEqualTo(-5.5f), "Surrounding ocean floor should be deepened to -5.6m");
            float reefDeepY = DiveReef.FloorAt(820f, 0f);
            Assert.That(reefDeepY, Is.LessThan(-31f), "East Reef deep plain should exceed 31m depth");
        }

        [Test]
        public void MarineExpansion_All25SpeciesAndNewBlenderAssetsLoadCleanly()
        {
            Assert.That(FishingSimulationEconomy.SpeciesCount, Is.EqualTo(25));
            Assert.That(FishingSimulationEconomy.Catalog.Length, Is.EqualTo(25));
            Assert.That(FishingSimulationEconomy.MinimumSizes.Length, Is.EqualTo(25));

            for (int i = 0; i < FishingSimulationEconomy.SpeciesCount; i++)
            {
                FishSpeciesSpec sp = FishingSimulationEconomy.Catalog[i];
                Assert.That(sp.Index, Is.EqualTo(i));
                Assert.That(sp.NameTr, Is.Not.Null.And.Not.Empty);
                Assert.That(sp.NameEn, Is.Not.Null.And.Not.Empty);
                Assert.That(sp.MaxWeightKg, Is.GreaterThan(sp.MinWeightKg));
                Assert.That(FishingSimulationEconomy.MinimumSizes[i], Is.GreaterThan(0));
            }

            string[] newModels =
            {
                "MarineLife/GiantTuna",
                "MarineLife/GiantGrouper",
                "MarineLife/Amberjack",
                "MarineLife/Dentex",
                "MarineLife/Sailfish",
                "MarineLife/SeaBream",
                "MarineLife/EagleRay",
                "MarineLife/Hammerhead",
                "Diving/SpecialScubaTank"
            };
            foreach (string path in newModels)
            {
                GameObject asset = Resources.Load<GameObject>(path);
                Assert.That(asset, Is.Not.Null, "Missing Blender FBX asset: " + path);
                MeshFilter mf = asset.GetComponentInChildren<MeshFilter>(true);
                Assert.That(mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 100, "Invalid mesh on: " + path);
            }

            foreach (OurWorldIconId iconId in new[] { OurWorldIconId.FishAmberjack, OurWorldIconId.FishDentex, OurWorldIconId.FishSailfish, OurWorldIconId.DiveSpecialTank })
            {
                Sprite sp = OurWorldItemIcons.Get(iconId);
                Assert.That(sp, Is.Not.Null, "Missing UI icon sprite: " + iconId);
            }
        }

        [Test]
        public void SpecialScubaTank_Costs50Tl_GrantsFullHour_AndPersistsInSave()
        {
            Assert.That(FishingSimulationEconomy.SpecialTankCost, Is.EqualTo(50));
            Assert.That(FishingSimulationEconomy.SpecialTankDurationSeconds, Is.EqualTo(3600f));

            SaveData data = SaveManager.Instance.Data;
            data.scubaTankLevel = 1;
            data.ownsIapSimDivingScuba = false;
            data.diving = new DivingSave { specialTankOwned = false };
            data.money = 40;

            Assert.That(FishingSimulationEconomy.HasSpecialTank, Is.False);
            Assert.That(FishingSimulationEconomy.MaxOxygenSeconds, Is.EqualTo(28f));

            // Real-money IAP unlock (50 TL Non-Consumable) grants 3600s (1 full hour) underwater oxygen
            OurWorldIapProductSpec scubaSpec = OurWorldIapCatalog.Find(OurWorldIapCatalog.SimDivingScubaId);
            Assert.That(scubaSpec, Is.Not.Null);
            Assert.That(scubaSpec.FallbackPriceTr, Is.EqualTo("₺50"));
            Assert.That(OurWorldIapManager.Settle(data, () => true, OurWorldIapCatalog.SimDivingScubaId, "dive-scuba-test-1"), Is.EqualTo(OurWorldIapManager.Settlement.Paid));
            Assert.That(FishingSimulationEconomy.HasSpecialTank, Is.True);
            Assert.That(FishingSimulationEconomy.MaxOxygenSeconds, Is.EqualTo(3600f));
            Assert.That(DiveSystem.Clock(3600f), Is.EqualTo("60:00"));

            // Save JSON round-trip & KeepPurchases preserve ownership
            string json = JsonUtility.ToJson(data);
            SaveData restored = JsonUtility.FromJson<SaveData>(json);
            Assert.That(restored.ownsIapSimDivingScuba, Is.True);
            Assert.That(restored.diving.specialTankOwned, Is.True);
        }
    }
}
