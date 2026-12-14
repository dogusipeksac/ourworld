using NUnit.Framework;
using OurWorld.IslandRules;
using OurWorld.Vehicle;

namespace OurWorld.Editor.Tests
{
    public sealed class IslandRulesEditTests
    {
        [Test]
        public void DenizSpeed_MatchesLocomotionThresholds()
        {
            Assert.That(StreetRules.DenizSpeed(0f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(StreetRules.DenizSpeed(2.25f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(StreetRules.DenizSpeed(4.25f), Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(StreetRules.DenizSpeed(10f), Is.EqualTo(1.0f).Within(0.001f));
        }

        [Test]
        public void ApproachSpeed_StopsBeforeCrossingOnRedOrOccupied()
        {
            Assert.That(StreetRules.ApproachSpeed(12f, 10f, false, false, false), Is.EqualTo(12f).Within(0.001f));
            Assert.That(StreetRules.ApproachSpeed(12f, 1.5f, true, false, false), Is.EqualTo(0f).Within(0.001f));
            Assert.That(StreetRules.ApproachSpeed(12f, 1.5f, false, true, false), Is.EqualTo(0f).Within(0.001f));
            Assert.That(StreetRules.ApproachSpeed(12f, 1.5f, false, false, true), Is.EqualTo(0f).Within(0.001f));
            Assert.That(StreetRules.ApproachSpeed(12f, 10f, true, false, false), Is.LessThan(12f));
        }

        [Test]
        public void HeatPolicy_EscalatesAfter5sAndRecoversAfter45s()
        {
            var policy = new HeatPolicy();
            Assert.That(policy.Level, Is.EqualTo(0));

            for (int i = 0; i < 4; i++)
                Assert.That(policy.Sample(false, false, true), Is.False);
            Assert.That(policy.Sample(false, false, true), Is.True);
            Assert.That(policy.Level, Is.EqualTo(1));

            // Severe jumps straight to level 2
            Assert.That(policy.Sample(false, true, false), Is.True);
            Assert.That(policy.Level, Is.EqualTo(2));

            // 44 clean seconds keep level 2; 45th drops to level 1
            for (int i = 0; i < 44; i++)
                Assert.That(policy.Sample(false, false, false), Is.False);
            Assert.That(policy.Sample(false, false, false), Is.True);
            Assert.That(policy.Level, Is.EqualTo(1));

            // Another 45 clean seconds return to level 0
            for (int i = 0; i < 44; i++)
                Assert.That(policy.Sample(false, false, false), Is.False);
            Assert.That(policy.Sample(false, false, false), Is.True);
            Assert.That(policy.Level, Is.EqualTo(0));
        }

        [Test]
        public void SurfacePalette_ClassifiesIstanbulSurfacesAccurately()
        {
            Assert.That(SurfacePalette.Classify("Selman_KilitParke_North"), Is.EqualTo(Ground.Paving));
            Assert.That(SurfacePalette.Classify("Atlas_Parking_Lot"), Is.EqualTo(Ground.Asphalt));
            Assert.That(SurfacePalette.Classify("Aydos_Farm_Soil"), Is.EqualTo(Ground.Soil));
            Assert.That(SurfacePalette.Classify("Sultanbeyli_FishingPier_Wood"), Is.EqualTo(Ground.Timber));
            Assert.That(SurfacePalette.Classify("Beach_Sand_Shore"), Is.EqualTo(Ground.Sand));
            Assert.That(SurfacePalette.Classify("Mall_Marble_Floor"), Is.EqualTo(Ground.Indoor));
            Assert.That(SurfacePalette.Classify("Selman_Asphalt_Main"), Is.EqualTo(Ground.Asphalt));
        }
    }
}
