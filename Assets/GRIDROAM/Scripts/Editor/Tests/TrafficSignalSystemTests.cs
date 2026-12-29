using NUnit.Framework;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Tests
{
    public class TrafficSignalSystemTests
    {
        [Test]
        public void TrafficLightCycler_FourPhaseCycleAndPedestrianPhases_AreMutuallySafe()
        {
            GameObject go = new GameObject("Test_TrafficLightCycler");
            try
            {
                TrafficLightCycler ew = go.AddComponent<TrafficLightCycler>();
                ew.Configure(null, null, null, offsetSeconds: 0f, cycleHalfSeconds: 10f);

                GameObject nsGo = new GameObject("Test_NS");
                nsGo.transform.SetParent(go.transform);
                TrafficLightCycler ns = nsGo.AddComponent<TrafficLightCycler>();
                ns.Configure(null, null, null, offsetSeconds: 10f, cycleHalfSeconds: 10f);

                // t = 2.0s: EW Green (ped Red), NS Red (ped Green)
                ew.ForceEvaluateAt(2.0f);
                ns.ForceEvaluateAt(2.0f);
                Assert.IsTrue(ew.IsGreen);
                Assert.IsFalse(ew.IsPedestrianGreen);
                Assert.IsTrue(ns.IsRed);
                Assert.IsTrue(ns.IsPedestrianGreen);

                // t = 8.0s: EW Amber (10 - 1.8 - 1.0 = 7.2 .. 9.0), NS still Red
                ew.ForceEvaluateAt(8.0f);
                ns.ForceEvaluateAt(8.0f);
                Assert.IsTrue(ew.IsAmber);
                Assert.IsTrue(ew.IsRedOrAmber);
                Assert.IsFalse(ew.IsPedestrianGreen);
                Assert.IsTrue(ns.IsRed);

                // t = 9.5s: All-Red clearance (9.0 .. 10.0) — neither direction is Green, pedestrians Red!
                ew.ForceEvaluateAt(9.5f);
                ns.ForceEvaluateAt(9.5f);
                Assert.IsTrue(ew.IsRed);
                Assert.IsTrue(ns.IsRed);
                Assert.IsFalse(ew.IsPedestrianGreen);
                Assert.IsFalse(ns.IsPedestrianGreen);

                // t = 13.0s: EW Red + Pedestrian Green, NS Green
                ew.ForceEvaluateAt(13.0f);
                ns.ForceEvaluateAt(13.0f);
                Assert.IsTrue(ew.IsRed);
                Assert.IsTrue(ew.IsPedestrianGreen);
                Assert.IsFalse(ew.IsPedestrianFlashing);
                Assert.IsTrue(ns.IsGreen);

                // t = 18.0s: EW Pedestrian Green flashing (remaining = 19.0 - 18.0 = 1.0s <= 1.8s)
                ew.ForceEvaluateAt(18.0f);
                Assert.IsTrue(ew.IsPedestrianGreen);
                Assert.IsTrue(ew.IsPedestrianFlashing);

                // Safety sweep: EW and NS can NEVER both be Green at the same timestamp!
                for (float t = 0f; t < 40f; t += 0.25f)
                {
                    ew.ForceEvaluateAt(t);
                    ns.ForceEvaluateAt(t);
                    Assert.IsFalse(ew.IsGreen && ns.IsGreen, $"Both EW and NS were green at t={t:F2}");
                    Assert.IsFalse(ew.IsGreen && ew.IsPedestrianGreen, $"Vehicle green conflicted with pedestrian green at t={t:F2}");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TrafficCrosswalkZone_PedestrianWaitsAtCurbOnRed_CrossesOnGreen_AndFinishesMidRoad()
        {
            GameObject go = new GameObject("Test_CrosswalkSignal");
            try
            {
                TrafficLightCycler signal = go.AddComponent<TrafficLightCycler>();
                signal.Configure(null, null, null, offsetSeconds: 0f, cycleHalfSeconds: 10f);

                TrafficCrosswalkZone zone = new TrafficCrosswalkZone
                {
                    Id = "Test_CW",
                    Center = new Vector3(0f, 0f, 0f),
                    RoadAxis = Vector3.right,
                    CrossAxis = Vector3.forward,
                    HalfRoadWidth = 3.8f,
                    CrosswalkHalfSpan = 1.7f,
                    Signal = signal
                };

                // Vehicle Green -> Pedestrian RED (t = 2.0s)
                signal.ForceEvaluateAt(2.0f);
                Assert.IsFalse(signal.IsPedestrianGreen);

                // 1. Pedestrian on South curb (z = -4.6) walking North (+Z) into road -> MUST WAIT
                bool waitSouth = zone.ShouldPedestrianWaitAtCurb(new Vector3(0.4f, 0f, -4.6f), Vector3.forward, out Vector3 faceN);
                Assert.IsTrue(waitSouth, "Pedestrian at South curb walking into road on RED must wait");
                Assert.Greater(Vector3.Dot(faceN, Vector3.forward), 0.9f);

                // 2. Pedestrian on North curb (z = +4.6) walking South (-Z) into road -> MUST WAIT
                bool waitNorth = zone.ShouldPedestrianWaitAtCurb(new Vector3(-0.3f, 0f, 4.6f), Vector3.back, out Vector3 faceS);
                Assert.IsTrue(waitNorth, "Pedestrian at North curb walking into road on RED must wait");
                Assert.Greater(Vector3.Dot(faceS, Vector3.back), 0.9f);

                // 3. Pedestrian on South curb walking AWAY from road (-Z) -> must NOT be blocked
                Assert.IsFalse(zone.ShouldPedestrianWaitAtCurb(new Vector3(0.4f, 0f, -4.6f), Vector3.back, out _));

                // 4. Pedestrian walking ALONG sidewalk parallel to road (+X) -> must NOT be blocked
                Assert.IsFalse(zone.ShouldPedestrianWaitAtCurb(new Vector3(0.4f, 0f, -4.6f), Vector3.right, out _));

                // 5. Pedestrian ALREADY inside roadway (z = -1.2) -> must FINISH crossing, never freeze in front of cars!
                Assert.IsFalse(zone.ShouldPedestrianWaitAtCurb(new Vector3(0.2f, 0f, -1.2f), Vector3.forward, out _));

                // 6. Signal switches to Pedestrian GREEN (t = 13.0s) -> pedestrian at curb proceeds immediately!
                signal.ForceEvaluateAt(13.0f);
                Assert.IsTrue(signal.IsPedestrianGreen);
                Assert.IsFalse(zone.ShouldPedestrianWaitAtCurb(new Vector3(0.4f, 0f, -4.6f), Vector3.forward, out _));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
