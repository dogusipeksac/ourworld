using NUnit.Framework;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    /// <summary>Pure-data rules of the Kuzeyyaka auto service: complaint ↔ fault, wash panel stages, save JSON.</summary>
    public sealed class AutoServiceJobTests
    {
        private static CustomerServiceJob WashJob()
        {
            var job = new CustomerServiceJob
            {
                IsWashBay = true,
                WashZones = new WashZoneState[8],
                HeavyMud = new bool[8],
                Scrubbed = new bool[8],
                Streaked = new bool[8],
                FoamAt = new float[8]
            };
            return job;
        }

        [TestCase("battery", "Sabahları araba çok zor çalışıyor")]
        [TestCase("brakes", "Frene basınca garip bir ses geliyor")]
        [TestCase("susp", "Direksiyon sağa doğru çekiyor")]
        [TestCase("plugs", "Motor çalışırken tuhaf bir ses duyuyorum, rölantide tekliyor")]
        public void ComplaintSentence_BelongsToTheRealFault(string id, string sentence)
        {
            var pool = KuzeyyakaAutoServiceComplex.BuildRepairFaultPool();
            MechanicPartFault f = pool.Find(x => x.Id == id);
            Assert.That(f.Id, Is.EqualTo(id));
            Assert.That(f.SymptomTr, Is.EqualTo(sentence));
            Assert.That(f.IsTuningMod, Is.False);
        }

        [Test]
        public void EveryRepairFault_HasAHoodClueConsistentWithIt()
        {
            foreach (var f in KuzeyyakaAutoServiceComplex.BuildRepairFaultPool())
            {
                var job = new CustomerServiceJob { ComplaintFaultId = f.Id };
                string clue = KuzeyyakaAutoServiceComplex.EngineInspectionClue(job, false);
                Assert.That(clue, Does.Not.Contain("Gözle görülür hasar yok"), f.Id);
                bool underCar = f.NeedsLift && !f.Electronic;
                Assert.That(clue.Contains("lift"), Is.EqualTo(underCar), f.Id + ": " + clue);
            }
        }

        [Test]
        public void ComplaintFixed_OnlyWhenTheComplaintFaultIsFixed()
        {
            var pool = KuzeyyakaAutoServiceComplex.BuildRepairFaultPool();
            var job = new CustomerServiceJob { ComplaintFaultId = "battery" };
            job.Faults.Add(pool.Find(x => x.Id == "battery"));
            job.Faults.Add(pool.Find(x => x.Id == "oil"));
            Assert.That(KuzeyyakaAutoServiceComplex.IsComplaintFixed(job), Is.False);
            var oil = job.Faults[1]; oil.IsFixed = true; job.Faults[1] = oil;
            Assert.That(KuzeyyakaAutoServiceComplex.IsComplaintFixed(job), Is.False);
            var bat = job.Faults[0]; bat.IsFixed = true; job.Faults[0] = bat;
            Assert.That(KuzeyyakaAutoServiceComplex.IsComplaintFixed(job), Is.True);
        }

        [Test]
        public void WashPanelStage_FollowsDirtyFoamedScrubbedRinsedClean()
        {
            var job = WashJob();
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0), Is.EqualTo(WashPanelStage.Dirty));
            job.WashZones[0] = WashZoneState.Foamed;
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0), Is.EqualTo(WashPanelStage.Foamed));
            job.Scrubbed[0] = true;
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0), Is.EqualTo(WashPanelStage.Scrubbed));
            job.WashZones[0] = WashZoneState.Rinsed;
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0), Is.EqualTo(WashPanelStage.Rinsed));
            job.WashZones[0] = WashZoneState.Dried;
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0), Is.EqualTo(WashPanelStage.Clean));
            job.WashZones[0] = WashZoneState.Waxed;
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0), Is.EqualTo(WashPanelStage.Clean));
            job.Streaked[0] = true; // dirt film after an early rinse → must start over
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashPanelStage(job, 0), Is.EqualTo(WashPanelStage.Dirty));
            Assert.That(KuzeyyakaAutoServiceComplex.WashPanelStageName(WashPanelStage.Scrubbed, false), Is.EqualTo("Ovulmuş"));
        }

        [Test]
        public void WashProgress_ComesFromPanelStates()
        {
            var job = WashJob();
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashProgressPct(job), Is.EqualTo(0));
            for (int i = 0; i < 8; i++) job.WashZones[i] = WashZoneState.Rinsed;
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashProgressPct(job), Is.EqualTo(75));
            for (int i = 0; i < 8; i++) job.WashZones[i] = WashZoneState.Dried;
            Assert.That(KuzeyyakaAutoServiceComplex.GetWashProgressPct(job), Is.EqualTo(100));
        }

        [Test]
        public void JobJson_RoundTripKeepsProgress()
        {
            var pool = KuzeyyakaAutoServiceComplex.BuildRepairFaultPool();
            var job = new CustomerServiceJob { CustomerName = "Selin Kaya", ComplaintFaultId = "brakes", Accepted = true, IsObdScanned = true, Satisfaction = 87f };
            var f = pool.Find(x => x.Id == "brakes");
            f.Discovered = true; f.Stage = 2;
            job.Faults.Add(f);
            var back = JsonUtility.FromJson<CustomerServiceJob>(JsonUtility.ToJson(job));
            Assert.That(back.CustomerName, Is.EqualTo("Selin Kaya"));
            Assert.That(back.Accepted && back.IsObdScanned && !back.Paid, Is.True);
            Assert.That(back.ComplaintFaultId, Is.EqualTo("brakes"));
            Assert.That(back.Faults.Count, Is.EqualTo(1));
            Assert.That(back.Faults[0].Stage, Is.EqualTo(2));
            Assert.That(back.Faults[0].Discovered, Is.True);
            Assert.That(back.Satisfaction, Is.EqualTo(87f).Within(0.01f));
        }
    }
}
