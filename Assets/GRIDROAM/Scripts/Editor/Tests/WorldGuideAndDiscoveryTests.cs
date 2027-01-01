using System.Collections.Generic;
using NUnit.Framework;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// EditMode tests guarding the 5-layer World Guide &amp; Discovery System:
    /// unified catalog completeness, distance sorting &amp; category filtering,
    /// cohesive district resolution, landmark classification, and onboarding SaveData round-trip.
    /// </summary>
    public sealed class WorldGuideAndDiscoveryTests
    {
        [Test]
        public void GuideDirectory_CoversAllFiveCategories_WithValidBoundsAndDescriptions()
        {
            WorldGuideDirectory.Invalidate();
            IReadOnlyList<GuidePlace> all = WorldGuideDirectory.All;
            Assert.GreaterOrEqual(all.Count, 24, "World guide should expose all core island activities and landmarks.");

            int[] counts = new int[WorldGuideDirectory.CategoryCount];
            for (int i = 0; i < all.Count; i++)
            {
                GuidePlace p = all[i];
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.Id), "Place Id cannot be empty.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.TitleTr), $"{p.Id} missing TR title.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.TitleEn), $"{p.Id} missing EN title.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.SummaryTr), $"{p.Id} missing TR summary.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.SummaryEn), $"{p.Id} missing EN summary.");

                Vector2 uv = OurWorldCartographicMap.WorldToNormalizedUv(p.Position);
                Assert.That(uv.x, Is.InRange(0.02f, 0.98f), $"{p.Id} X out of cartographic bounds: {p.Position}");
                Assert.That(uv.y, Is.InRange(0.02f, 0.98f), $"{p.Id} Z out of cartographic bounds: {p.Position}");
                counts[(int)p.Category]++;
            }

            for (int c = 0; c < counts.Length; c++)
            {
                Assert.GreaterOrEqual(counts[c], 3, $"Category {(GuideCategory)c} should contain at least 3 guide places.");
            }
        }

        [Test]
        public void GuideDirectory_SortsByDistance_AndFiltersCleanlyByCategory()
        {
            Vector3 origin = new Vector3(-62f, 0f, 4f); // Home No:48
            List<GuidePlace> allSorted = WorldGuideDirectory.SortedByDistance(origin, -1);
            Assert.Greater(allSorted.Count, 10);

            float prevDistSq = -1f;
            for (int i = 0; i < allSorted.Count; i++)
            {
                float dSq = (allSorted[i].Position - origin).sqrMagnitude;
                Assert.GreaterOrEqual(dSq, prevDistSq - 0.01f, "Guide places must be sorted closest-first.");
                prevDistSq = dSq;
            }

            for (int cat = 0; cat < WorldGuideDirectory.CategoryCount; cat++)
            {
                List<GuidePlace> filtered = WorldGuideDirectory.SortedByDistance(origin, cat);
                Assert.Greater(filtered.Count, 0, $"Filter {(GuideCategory)cat} returned 0 items.");
                foreach (GuidePlace p in filtered)
                {
                    Assert.AreEqual((GuideCategory)cat, p.Category);
                }
            }
        }

        [Test]
        public void Districts_ResolveCleanlyAtEveryCenter_WithLocalizedActivityBullets()
        {
            Assert.GreaterOrEqual(WorldGuideDirectory.Districts.Length, 12);

            foreach (WorldDistrictDef d in WorldGuideDirectory.Districts)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.NameTr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.NameEn));
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.ActivitiesTr));
                Assert.IsFalse(string.IsNullOrWhiteSpace(d.ActivitiesEn));

                Vector3 pos = new Vector3(d.Center.x, 0.2f, d.Center.y);
                Assert.IsTrue(WorldGuideDirectory.TryGetDistrictAt(pos, out WorldDistrictDef resolved),
                    $"District {d.Id} did not resolve at its own center {d.Center}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(resolved.Name));
            }
        }

        [Test]
        public void LandmarkClassification_MapsKeyDestinationsToExpectedCategories()
        {
            Assert.AreEqual(GuideCategory.Vehicles, WorldGuideDirectory.ClassifyLandmark("Oto Servis"));
            Assert.AreEqual(GuideCategory.Vehicles, WorldGuideDirectory.ClassifyLandmark("Oto Galeri"));
            Assert.AreEqual(GuideCategory.Vehicles, WorldGuideDirectory.ClassifyLandmark("Araba Pisti"));
            Assert.AreEqual(GuideCategory.Sports, WorldGuideDirectory.ClassifyLandmark("4v4 Arena"));
            Assert.AreEqual(GuideCategory.Sea, WorldGuideDirectory.ClassifyLandmark("Mercan Koyu"));
            Assert.AreEqual(GuideCategory.Sea, WorldGuideDirectory.ClassifyLandmark("Martı Limanı"));
            Assert.AreEqual(GuideCategory.Jobs, WorldGuideDirectory.ClassifyLandmark("Aydos Çiftliği"));
            Assert.AreEqual(GuideCategory.Jobs, WorldGuideDirectory.ClassifyLandmark("Vale"));
            Assert.AreEqual(GuideCategory.Life, WorldGuideDirectory.ClassifyLandmark("Kuzey Plaza AVM"));
        }

        [Test]
        public void SaveData_OnboardingFields_RoundTripThroughJsonUtility()
        {
            SaveData src = new SaveData
            {
                starterGuideStep = 2,
                starterGuideDismissed = true,
                visitedGuideDistrictIds = new List<string> { "dist_center", "dist_marina" }
            };

            string json = JsonUtility.ToJson(src);
            SaveData restored = JsonUtility.FromJson<SaveData>(json);

            Assert.AreEqual(2, restored.starterGuideStep);
            Assert.IsTrue(restored.starterGuideDismissed);
            Assert.IsNotNull(restored.visitedGuideDistrictIds);
            Assert.AreEqual(2, restored.visitedGuideDistrictIds.Count);
            Assert.AreEqual("dist_marina", restored.visitedGuideDistrictIds[1]);
        }
    }
}
