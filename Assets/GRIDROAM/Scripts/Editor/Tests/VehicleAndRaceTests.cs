using NUnit.Framework;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    /// <summary>People and cars, and the direction cars face.</summary>
    public sealed class VehicleAndRaceTests
    {
        private static readonly Vector2 Half = new Vector2(.95f, 2.2f);

        /// <summary>A person or a car whose name has "Road" or "Ground" in it is still in the way of the traffic.</summary>
        [Test]
        public void TrafficSeesPeopleAndCarsWhateverTheirName()
        {
            GameObject road = new GameObject("Main_Road_Asphalt", typeof(BoxCollider));
            GameObject person = new GameObject("GroundKeeper_Roadside", typeof(BoxCollider));
            GameObject car = new GameObject("Roadster", typeof(BoxCollider));
            try
            {
                person.AddComponent<OurWorld.World.LivingNpcColliderBridge>();
                car.AddComponent<OurWorld.Vehicle.VehicleRig>();
                var r = OurWorld.World.AmbientTrafficManager.GetColliderMeta(road.GetComponent<Collider>());
                var p = OurWorld.World.AmbientTrafficManager.GetColliderMeta(person.GetComponent<Collider>());
                var c = OurWorld.World.AmbientTrafficManager.GetColliderMeta(car.GetComponent<Collider>());
                Assert.IsTrue(r.IsGroundOrRoadName, "a road is ground");
                Assert.IsTrue(p.IsPedestrian && !p.IsGroundOrRoadName, "a person is a person");
                Assert.IsTrue(c.IsVehicle && !c.IsGroundOrRoadName, "a car is a car");
            }
            finally
            {
                Object.DestroyImmediate(road); Object.DestroyImmediate(person); Object.DestroyImmediate(car);
            }
        }

        [Test]
        public void PersonInsideACar_GetsOutOnTheNearestSide()
        {
            Assert.IsTrue(VehicleBodyPush.WayOut(new Vector2(.7f, .2f), Half, .3f, 0, out Vector2 m));
            Assert.AreEqual(1.25f, .7f + m.x, 1e-4f);
            Assert.AreEqual(0f, m.y);
            Assert.IsTrue(VehicleBodyPush.WayOut(new Vector2(-.1f, -2.1f), Half, .3f, 0, out m));
            Assert.Less(m.y, 0f, "at the tail, one leaves behind the car");
        }

        [Test]
        public void EverySideIsTriedOnce_AndLeadsOutside()
        {
            var seen = new System.Collections.Generic.HashSet<Vector2>();
            var p = new Vector2(.2f, .5f);
            for (int rank = 0; rank < 4; rank++)
            {
                Assert.IsTrue(VehicleBodyPush.WayOut(p, Half, .3f, rank, out Vector2 m));
                Assert.IsTrue(seen.Add(m));
                Assert.IsFalse(VehicleBodyPush.WayOut(p + m * 1.001f, Half, .3f, 0, out _));
            }
        }

        [Test]
        public void PersonBesideACar_IsLeftAlone()
        {
            Assert.IsFalse(VehicleBodyPush.WayOut(new Vector2(1.3f, 0f), Half, .3f, 0, out _));
            Assert.IsFalse(VehicleBodyPush.WayOut(new Vector2(1.2f, 2.45f), Half, .3f, 0, out _), "round the corner of the body");
        }

        [TestCase("OW_CustomerCar")]
        [TestCase("OW_PoliceCruiser")]
        [TestCase("OW_FarmTractor")]
        [TestCase("OW_Motorcycle")]
        [TestCase("OW_Bicycle")]
        public void VehicleModel_FacesForward(string model)
        {
            var parent = new GameObject("facing");
            try
            {
                parent.transform.rotation = Quaternion.Euler(0f, 57f, 0f);
                GameObject car = OurWorldModelLibrary.InstantiateModel(model, parent.transform, Vector3.zero, Quaternion.identity, null, false);
                Assert.IsNotNull(car, model);
                Assert.Greater(OurWorldModelLibrary.FrontOf(car.transform), .2f, "front wheel ahead of the middle");
            }
            finally { Object.DestroyImmediate(parent); }
        }

        // ---------------------------------------------------------------- circuit races

        [Test]
        public void Laps_CountOnlyWholeRoundsFromTheLine()
        {
            var p = new CircuitProgress(300f, 20f);
            Assert.AreEqual(-20f, p.Total, .01f, "the grid is behind the line");
            float at = -20f;
            for (; at < 295f; at += 5f) p.Update(Mathf.Repeat(at, 300f), true);
            Assert.AreEqual(0, p.Laps, "crossing the start line first is not a lap");
            for (; at < 305f; at += 5f) p.Update(Mathf.Repeat(at, 300f), true);
            Assert.AreEqual(1, p.Laps);
            for (; at > 280f; at -= 5f) p.Update(Mathf.Repeat(at, 300f), true);
            for (; at < 310f; at += 5f) p.Update(Mathf.Repeat(at, 300f), true);
            Assert.AreEqual(1, p.Laps, "back and forth over the line earns nothing");
        }

        [Test]
        public void Shortcut_WaitsUntilTheRacerIsBack()
        {
            var p = new CircuitProgress(300f, 0f);
            p.Update(10f, true);
            p.Update(180f, true);
            Assert.IsTrue(p.Cut);
            p.Update(200f, true);
            Assert.AreEqual(10f, p.Total, .01f);
            p.Update(p.LastValidDistance, true);
            Assert.IsFalse(p.Cut);
            p.Update(15f, false);
            Assert.AreEqual(10f, p.Total, .01f, "far beside the track nothing is earned");
        }

        [Test]
        public void Rivals_BrakeBeforeTheBend_AndTakeItOnTheInside()
        {
            const int n = 100;
            var k = new float[n];
            for (int i = 50; i < 60; i++) k[i] = .05f;
            float[] v = CircuitRaceMath.SpeedProfile(k, 400f, 25f, 6f, 7f);
            Assert.AreEqual(Mathf.Sqrt(6f / .05f), v[55], .01f);
            Assert.Less(v[45], 25f, "already braking 20 m before");
            Assert.AreEqual(25f, v[10], .01f);
            for (int i = 0; i < n; i++) Assert.LessOrEqual(v[i] * v[i] - v[(i + 1) % n] * v[(i + 1) % n], 2f * 7f * 4f + .1f);

            var t = new Vector3[n];
            for (int i = 0; i < n; i++) t[i] = Quaternion.Euler(0f, i < 50 ? 0f : i < 60 ? (i - 50) * 9f : 90f, 0f) * Vector3.forward;
            float[] line = CircuitRaceMath.RacingLine(t, 400f, 3f);
            Assert.Greater(line[55], 1f, "right-hand bend: right side");
            Assert.AreEqual(0f, line[25], .01f);
        }

        [Test]
        public void FollowingAndResults()
        {
            Assert.AreEqual(0f, CircuitRaceMath.FollowSpeed(20f, 3f, 0f, 5f), "stops behind a stopped car");
            Assert.AreEqual(20f, CircuitRaceMath.FollowSpeed(20f, 25f, 15f, 5f), "free with enough room");
            Assert.AreEqual(110f, CircuitRaceMath.EstimateFinish(100f, 1000f, 1100f), .01f);
            Assert.AreEqual(2, CircuitRaceMath.LaunchGrade(false, .2f));
            Assert.AreEqual(1, CircuitRaceMath.LaunchGrade(false, .6f));
            Assert.AreEqual(0, CircuitRaceMath.LaunchGrade(false, 1.2f));
            Assert.AreEqual(-1, CircuitRaceMath.LaunchGrade(true, 0f));
            Assert.AreEqual("1:05.30", CircuitRaceMath.Clock(65.3f));
        }

        [Test]
        public void RainGrid_SlotsAreUniqueAndDropsStopAtRoofs()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int z = -5; z < RainField.GridSize - 5; z++)
                for (int x = -7; x < RainField.GridSize - 7; x++)
                {
                    int slot = RainField.Slot(x, z);
                    Assert.That(slot, Is.InRange(0, RainField.GridSize * RainField.GridSize - 1));
                    Assert.IsTrue(seen.Add(slot), "two cells of one window share a slot");
                }
            Assert.AreEqual(.5f, RainField.FallTime(10.5f, 0f, 21f), 1e-4f);
            Assert.LessOrEqual(RainField.FallTime(3f, 4f, 21f), 0f, "no drop starts below a roof");
        }

        // ---------------------------------------------------------------- safe vehicle grounding & hijack placement

        [Test]
        public void VehicleGroundSample_RejectsDynamicAndStaticCarRoofs()
        {
            var root = new GameObject("SafeVehicleGroundTest");
            try
            {
                var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
                road.name = "TestAsphaltRoad";
                road.transform.SetParent(root.transform, false);
                road.transform.position = new Vector3(5000f, -0.25f, 5000f);
                road.transform.localScale = new Vector3(60f, 0.5f, 60f);

                // 1) Dynamic/kinematic traffic car with roof at Y = 1.48 m
                var trafficCar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                trafficCar.name = "TrafficCar_Mock";
                trafficCar.transform.SetParent(root.transform, false);
                trafficCar.transform.position = new Vector3(5000f, 0.74f, 5000f);
                trafficCar.transform.localScale = new Vector3(1.9f, 1.48f, 4.4f);
                var rb = trafficCar.AddComponent<Rigidbody>();
                rb.isKinematic = true;

                // 2) Static parked car (no Rigidbody, roof at Y = 1.50 m)
                var parkedCar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                parkedCar.name = "IstanbulParkedCar_99";
                parkedCar.transform.SetParent(root.transform, false);
                parkedCar.transform.position = new Vector3(5008f, 0.75f, 5000f);
                parkedCar.transform.localScale = new Vector3(1.9f, 1.50f, 4.4f);
                var trig = parkedCar.AddComponent<InteractableTrigger>();
                trig.Configure(InteractableKind.TownVehicle, "test_parked_99", "ui.btn.drive", 4.2f);

                Physics.SyncTransforms();

                Assert.IsTrue(SedanVehicleController.TrySampleDrivableGroundY(
                    new Vector3(5000f, 0f, 5000f), 20f, 30f, -0.5f, 1.2f, null, out float yDyn, rejectWater: false));
                Assert.AreEqual(0f, yDyn, 0.05f, "Must sample asphalt Y=0, never the traffic car roof at Y=1.48");
                Assert.IsFalse(SedanVehicleController.IsVehicleFootprintClear(new Vector3(5000f, yDyn, 5000f), Quaternion.identity),
                    "Footprint directly on top of traffic car must be reported blocked");

                Assert.IsTrue(SedanVehicleController.TrySampleDrivableGroundY(
                    new Vector3(5008f, 0f, 5000f), 20f, 30f, -0.5f, 1.2f, null, out float yStatic, rejectWater: false));
                Assert.AreEqual(0f, yStatic, 0.05f, "Must sample asphalt Y=0, never the static parked car roof at Y=1.50");
                Assert.IsFalse(SedanVehicleController.IsVehicleFootprintClear(new Vector3(5008f, yStatic, 5000f), Quaternion.identity),
                    "Footprint directly on top of static parked car must be reported blocked");

                Vector3 clear = SedanVehicleController.FindClearSpot(null, new Vector3(5000f, 0.08f, 5000f), Quaternion.identity);
                Assert.LessOrEqual(clear.y, 0.20f, "Clear spot must sit on asphalt, never elevated on a roof");
                Assert.Greater(Vector3.Distance(new Vector3(clear.x, 0f, clear.z), new Vector3(5000f, 0f, 5000f)), 2.2f,
                    "Clear spot must step away from the occupied traffic car");

                // 3) Same-frame deactivation before hijack replacement Instantiate must immediately clear the footprint
                SedanVehicleController.DisableHierarchyCollidersImmediate(parkedCar, disableColliders: true);
                Assert.IsTrue(SedanVehicleController.IsVehicleFootprintClear(new Vector3(5008f, 0f, 5000f), Quaternion.identity),
                    "Disabling replaced car colliders must clear PhysX overlap in the exact same frame");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }

        [Test]
        public void MissionVehicleStaging_RejectsCarRoofAndBuildingRoof()
        {
            var root = new GameObject("SafeMissionVehicleTest");
            try
            {
                // Place inside world bounds (x = 420, z = 420)
                Vector3 baseCenter = new Vector3(420f, 0f, 420f);
                var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
                road.name = "TestMissionAsphalt";
                road.transform.SetParent(root.transform, false);
                road.transform.position = baseCenter + new Vector3(0f, -0.25f, 0f);
                road.transform.localScale = new Vector3(70f, 0.5f, 70f);

                // Ring of parked traffic cars at radius 7.8m + building roof on +X side
                for (int i = 0; i < 16; i++)
                {
                    float ang = (i / 16f) * Mathf.PI * 2f;
                    var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blocker.name = $"TrafficCar_Ring_{i}";
                    blocker.transform.SetParent(root.transform, false);
                    blocker.transform.position = baseCenter + new Vector3(Mathf.Cos(ang) * 7.8f, 0.74f, Mathf.Sin(ang) * 7.8f);
                    blocker.transform.localScale = new Vector3(2.4f, 1.48f, 4.6f);
                    var rb = blocker.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                }

                var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
                roof.name = "TestBuildingRoof";
                roof.transform.SetParent(root.transform, false);
                roof.transform.position = baseCenter + new Vector3(11.3f, 6.0f, 0f);
                roof.transform.localScale = new Vector3(12f, 0.4f, 12f);

                Physics.SyncTransforms();

                bool found = MissionManager.TryFindSafeMissionSpotNear(baseCenter, 7.8f, forVehicle: true, out Vector3 carSpot);
                Assert.IsTrue(found, "Should find a clear outer road spot when inner ring is packed with cars");
                Assert.LessOrEqual(carSpot.y, 0.20f, "Staged mission vehicle must NEVER be placed on top of a car roof!");
                Assert.IsTrue(SedanVehicleController.IsVehicleFootprintClear(
                    new Vector3(carSpot.x, carSpot.y - SedanVehicleController.VehicleGroundClearanceY, carSpot.z), Quaternion.identity),
                    "Returned mission car spot must have an unobstructed full-height footprint");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }
    }
}
