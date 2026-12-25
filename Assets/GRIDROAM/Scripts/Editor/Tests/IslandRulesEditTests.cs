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

        private static int Seconds(ref HeatPolicy p, int n, bool severe, bool overloaded)
        {
            for (int i = 0; i < n; i++) p.Sample(false, severe, overloaded);
            return p.Level;
        }

        [Test]
        public void HeatPolicy_NeedsSustainedLoadAndRecoversQuickly()
        {
            var p = new HeatPolicy();
            Assert.That(Seconds(ref p, 4, false, true), Is.EqualTo(0));
            Assert.That(Seconds(ref p, 1, false, true), Is.EqualTo(1));
            Assert.That(Seconds(ref p, 5, false, true), Is.EqualTo(2));
            Assert.That(Seconds(ref p, 11, false, false), Is.EqualTo(2));
            Assert.That(Seconds(ref p, 1, false, false), Is.EqualTo(1), "60 FPS is back after 12 clean seconds");
            Assert.That(Seconds(ref p, 12, false, false), Is.EqualTo(0));

            var q = new HeatPolicy();
            Assert.That(Seconds(ref q, 2, true, true), Is.EqualTo(0), "one or two heavy seconds change nothing");
            Seconds(ref q, 1, false, false);
            Assert.That(Seconds(ref q, 2, true, true), Is.EqualTo(0));
            Assert.That(Seconds(ref q, 1, true, true), Is.EqualTo(2));
        }

        [Test]
        public void HeatPolicy_RestsLongerWhenThePhoneStaysHot()
        {
            var p = new HeatPolicy();
            Seconds(ref p, 3, true, true);
            Assert.That(p.CoolNeeded, Is.EqualTo(12));
            foreach (int expected in new[] { 24, 48, 96, 96 })
            {
                Assert.That(Seconds(ref p, p.CoolNeeded, false, false), Is.EqualTo(1));
                Assert.That(Seconds(ref p, 5, false, true), Is.EqualTo(2));
                Assert.That(p.CoolNeeded, Is.EqualTo(expected));
            }
            Seconds(ref p, 96 * 2 + 60, false, false);
            Assert.That(p.Level, Is.EqualTo(0));
            Assert.That(p.CoolNeeded, Is.EqualTo(12), "a cool minute forgets it");
        }

        [Test]
        public void HeatPolicy_FrameCapIsNeverOverload()
        {
            foreach (int fps in new[] { 30, 45, 60 })
                foreach (float work in new[] { 0f, 8f }) // 0: the device reports no timings
                {
                    HeatPolicy.Judge(1000f / fps * 1.05f, work, fps, out bool severe, out bool overloaded);
                    Assert.That(severe || overloaded, Is.False, fps + " FPS cap, work " + work);
                }
            HeatPolicy.Judge(25f, 25f, 60, out bool s1, out bool o1);
            Assert.That(o1 && !s1, Is.True);
            HeatPolicy.Judge(40f, 40f, 60, out bool s2, out bool _);
            Assert.That(s2, Is.True);
        }

        [Test]
        public void SurfacePalette_ClassifiesIstanbulSurfacesAccurately()
        {
            Assert.That(SurfacePalette.Classify("Selman_KilitParke_North"), Is.EqualTo(Ground.Paving));
            Assert.That(SurfacePalette.Classify("Atlas_Parking_Lot"), Is.EqualTo(Ground.Asphalt));
            Assert.That(SurfacePalette.Classify("Mall_Parking_Asphalt"), Is.EqualTo(Ground.Asphalt));
            Assert.That(SurfacePalette.Classify("Atlas_Mall_Floor"), Is.EqualTo(Ground.Indoor));
            Assert.That(SurfacePalette.Classify("Aydos_Farm_Soil"), Is.EqualTo(Ground.Soil));
            Assert.That(SurfacePalette.Classify("Sultanbeyli_FishingPier_Wood"), Is.EqualTo(Ground.Timber));
            Assert.That(SurfacePalette.Classify("Beach_Sand_Shore"), Is.EqualTo(Ground.Sand));
            Assert.That(SurfacePalette.Classify("Mall_Marble_Floor"), Is.EqualTo(Ground.Indoor));
            Assert.That(SurfacePalette.Classify("Selman_Asphalt_Main"), Is.EqualTo(Ground.Asphalt));
        }
    }
}
