using System;
using NUnit.Framework;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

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
                UnityEngine.Object.DestroyImmediate(go);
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
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void VehicleOccupants_AllCoachStyles_SeatRealMixamoCharactersWithZeroCollidersAndValidBounds()
        {
            foreach (CoachStyle style in Enum.GetValues(typeof(CoachStyle)))
            {
                Vector3 driverSeat = VehicleOccupants.GetSeatLocalPosition(style, isPassenger: false, out float headroom);
                Assert.Less(driverSeat.x, -0.25f, $"{style} driver should sit on left-hand-drive side");
                Assert.GreaterOrEqual(headroom, 0.65f, $"{style} cabin headroom should fit a seated adult");

                Vector3 paxSeat = VehicleOccupants.GetSeatLocalPosition(style, isPassenger: true, out _);
                Assert.Greater(paxSeat.x, 0.25f, $"{style} front passenger should sit on right side");

                // Strict millimeter check: BOTH Mixamo driver palms must physically lock onto the steering wheel rim!
                Assert.IsTrue(VehicleOccupants.TryMeasureDriverPalmsInVehicle(style, (int)style, out Vector3 leftPalm, out Vector3 rightPalm),
                    $"{style} failed to bake/measure Mixamo driver palms");
                VehicleOccupants.GetSteeringWheelSpec(style, out Vector3 swCenter, out float swRadius, out float swTilt);
                VehicleOccupants.GetSteeringWheelGripTargets(swCenter, swRadius, swTilt, out Vector3 leftRim, out Vector3 rightRim);
                Assert.Less(Vector3.Distance(leftPalm, leftRim), 0.045f,
                    $"{style} driver LEFT hand missed steering wheel rim! palm={leftPalm}, rim={leftRim}, dist={Vector3.Distance(leftPalm, leftRim):F3}m");
                Assert.Less(Vector3.Distance(rightPalm, rightRim), 0.045f,
                    $"{style} driver RIGHT hand missed steering wheel rim! palm={rightPalm}, rim={rightRim}, dist={Vector3.Distance(rightPalm, rightRim):F3}m");
            }

            GameObject dummy = new GameObject("Test_StandaloneDriverRoot");
            try
            {
                GameObject driver = VehicleOccupants.CreateStandaloneDriver(dummy.transform, "Driver", new Vector3(-0.37f, 0.48f, -0.25f), 0.94f, seed: 5);
                Assert.IsNotNull(driver);
                Assert.AreEqual(0, driver.GetComponentsInChildren<Collider>(true).Length, "Cabin driver must have ZERO colliders");
                Assert.AreEqual(0, driver.GetComponentsInChildren<Animator>(true).Length, "Baked Mixamo driver must have ZERO runtime Animator overhead");
                Assert.AreEqual(0, driver.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, "Baked Mixamo driver must be static MeshRenderer for mobile GPU efficiency");

                MeshRenderer[] rends = driver.GetComponentsInChildren<MeshRenderer>(true);
                Assert.GreaterOrEqual(rends.Length, 2, "Real Mixamo driver should include multi-part body/hair/clothing meshes");
                int totalVerts = 0;
                float maxHeadY = float.MinValue;
                foreach (MeshRenderer mr in rends)
                {
                    Assert.IsNotNull(mr.sharedMaterial, $"{mr.name} missing Mixamo material");
                    Assert.AreEqual(ShadowCastingMode.Off, mr.shadowCastingMode, $"{mr.name} must disable shadow casting for mobile GPU budget");
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    Assert.IsNotNull(mf?.sharedMesh, $"{mr.name} missing baked Mixamo mesh");
                    totalVerts += mf.sharedMesh.vertexCount;
                    maxHeadY = Mathf.Max(maxHeadY, mf.sharedMesh.bounds.max.y);
                }
                Assert.Greater(totalVerts, 1500, "Real baked Mixamo character must NOT be a low-poly primitive blob");
                Assert.Greater(maxHeadY, 0.68f, "Baked Mixamo driver head top too low — check BakeMesh scale");
                Assert.Less(maxHeadY, 1.08f, "Baked Mixamo driver head top too tall — check BakeMesh scale");

                GameObject busPax = VehicleOccupants.CreateBusPassengers(dummy.transform);
                Assert.IsNotNull(busPax);
                Assert.AreEqual(0, busPax.GetComponentsInChildren<Collider>(true).Length, "Bus passengers must have ZERO colliders");
                Assert.AreEqual(0, busPax.GetComponentsInChildren<Animator>(true).Length, "Bus passengers must have ZERO Animator overhead");
                Assert.GreaterOrEqual(busPax.transform.childCount, 5, "City bus should have visible seated Mixamo passengers");

                // Occupied car exposes OccupantProfile snapshot; empty car returns false
                Assert.IsTrue(VehicleOccupants.TryCaptureOccupants(driver, out VehicleOccupants.OccupantSnapshot snap),
                    "Occupied driver holder must expose OccupantSnapshot for GTA hijack ejection");
                Assert.IsTrue(snap.HasDriver);
                Assert.IsFalse(string.IsNullOrEmpty(snap.DriverKey));

                GameObject emptyParked = new GameObject("EmptyParkedCar");
                try
                {
                    Assert.IsFalse(VehicleOccupants.TryCaptureOccupants(emptyParked, out _),
                        "Empty parked car must NEVER report an occupant to eject");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(emptyParked);
                }

                // Car with Driver + Front Passenger: stealing ejects BOTH (driver out left door, passenger stepping out right door!)
                GameObject carWithPax = new GameObject("QA_CarWithPassenger");
                try
                {
                    carWithPax.transform.position = new Vector3(0f, 0.05f, 0f);
                    carWithPax.transform.rotation = Quaternion.identity;
                    var dualSnap = new VehicleOccupants.OccupantSnapshot
                    {
                        HasDriver = true,
                        DriverKey = "Baris",
                        DriverLookSeed = 101,
                        HasPassenger = true,
                        PassengerKey = "Elif",
                        PassengerLookSeed = 202
                    };
                    int count = VehicleHijackEjection.SpawnEvictedOccupants(carWithPax.transform, dualSnap);
                    Assert.AreEqual(2, count, "Car with driver + passenger must eject BOTH occupants on hijack");

                    EvictedVehicleOccupantActor[] actors = UnityEngine.Object.FindObjectsByType<EvictedVehicleOccupantActor>(FindObjectsSortMode.None);
                    EvictedVehicleOccupantActor evictedDrv = null;
                    EvictedVehicleOccupantActor evictedPax = null;
                    foreach (var a in actors)
                    {
                        if (a.name == "EvictedDriver_Baris") evictedDrv = a;
                        if (a.name == "EvictedPassenger_Elif") evictedPax = a;
                    }
                    Assert.IsNotNull(evictedDrv, "EvictedDriver_Baris must spawn");
                    Assert.IsNotNull(evictedPax, "EvictedPassenger_Elif must spawn");
                    Assert.Less(evictedDrv.transform.position.x, -0.5f, "Driver must be yanked out left (-X) door");
                    Assert.Greater(evictedPax.transform.position.x, 0.5f, "Front passenger must step out right (+X) door");
                    Assert.IsTrue(evictedPax.IsSteppingOut, "Front passenger must begin in realistic StepOutPassenger state");

                    UnityEngine.Object.DestroyImmediate(evictedDrv.gameObject);
                    UnityEngine.Object.DestroyImmediate(evictedPax.gameObject);

                    // Staged zero-teleport mode: both occupants begin seated inside the vehicle, then pull/bail continuously!
                    var (stagedDrv, stagedPax) = VehicleHijackEjection.SpawnStagedOccupants(
                        carWithPax.transform, dualSnap, stolenController: null, startSeatedInside: true);
                    Assert.IsNotNull(stagedDrv);
                    Assert.IsNotNull(stagedPax);
                    Assert.IsTrue(stagedDrv.IsSeatedOrBeingPulled, "Staged driver must start seated inside the driver seat");
                    Assert.Less(Mathf.Abs(stagedDrv.transform.position.x - (-0.38f)), 0.08f, "Staged driver starts on driver seat cushion");
                    Assert.Less(Mathf.Abs(stagedPax.transform.position.x - 0.38f), 0.08f, "Staged passenger starts on front passenger cushion");
                    stagedDrv.BeginPullOut();
                    Assert.IsTrue(stagedDrv.IsSeatedOrBeingPulled, "BeginPullOut transitions smoothly into BeingPulledOut");
                    UnityEngine.Object.DestroyImmediate(stagedDrv.gameObject);
                    UnityEngine.Object.DestroyImmediate(stagedPax.gameObject);

                    // Articulated door must keep visuals hidden while closed (0 deg) so zero double-frame ears protrude!
                    SedanVehicleController mockCar = carWithPax.AddComponent<SedanVehicleController>();
                    HijackSwingingDoor closedDoor = HijackSwingingDoor.Attach(mockCar, leftSide: true);
                    Assert.IsNotNull(closedDoor);
                    Assert.IsNotNull(closedDoor.HandleTransform, "Closed door must keep HandleTransform active for PlayDoorReach");
                    Assert.IsFalse(closedDoor.AreVisualsVisible, "Door visuals must stay hidden at 0 deg to prevent roof/frame overhang");
                    UnityEngine.Object.DestroyImmediate(closedDoor.gameObject);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(carWithPax);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dummy);
            }
        }

        [Test]
        public void PlayerStyle_MixamoCharacterDye_KeepsWhiteBaseColorAndUpgradesShader()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Assert.IsNotNull(lit);
            GameObject host = new GameObject("QA_StyleHost");
            try
            {
                SkinnedMeshRenderer BuildPart(string name, string matName)
                {
                    GameObject g = new GameObject(name);
                    g.transform.SetParent(host.transform, false);
                    SkinnedMeshRenderer s = g.AddComponent<SkinnedMeshRenderer>();
                    Material m = new Material(lit) { name = matName };
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.5f, 1f));
                    s.sharedMaterial = m;
                    return s;
                }

                SkinnedMeshRenderer tops = BuildPart("Tops", "Topmat");
                SkinnedMeshRenderer bottoms = BuildPart("Bottoms", "Bottommat");
                SkinnedMeshRenderer hair = BuildPart("Hair", "Hairmat");

                OurWorld.Player.CharacterLook.WearPlayer(new[] { tops, bottoms, hair });
                Assert.AreEqual("GRIDROAM/Character", tops.sharedMaterial.shader.name);
                Assert.AreEqual("GRIDROAM/Character", bottoms.sharedMaterial.shader.name);
                Assert.AreEqual("GRIDROAM/Character", hair.sharedMaterial.shader.name);

                // _BaseColor must stay white so GRIDROAM/Character never suppresses normalized dye on dark Remy textures!
                Color topBase = tops.sharedMaterial.GetColor("_BaseColor");
                Assert.Greater(topBase.r + topBase.g + topBase.b, 2.95f, "WearPlayer must keep _BaseColor white for dye");

                OurWorld.Player.CharacterLook.DyePlayerPart(tops, isHair: false, OurWorld.Player.PlayerFootController.GetJacketColor(4), 1f);
                OurWorld.Player.CharacterLook.DyePlayerPart(bottoms, isHair: false, OurWorld.Player.PlayerFootController.GetPantsColor(5), 1f);
                OurWorld.Player.CharacterLook.DyePlayerPart(hair, isHair: true, OurWorld.Player.PlayerFootController.GetHairColor(2), 1f);
                Assert.AreEqual("GRIDROAM/Character", tops.sharedMaterial.shader.name);

                // SeatedPlayerDriverSkin must block MixamoNpcSkin from replacing Deniz with a random NPC inside cars!
                OurWorld.Player.ProceduralHumanoid drvHum = host.AddComponent<OurWorld.Player.ProceduralHumanoid>();
                host.AddComponent<OurWorld.Player.SeatedPlayerDriverSkin>();
                Assert.IsNull(OurWorld.Player.MixamoNpcSkin.AutoAttachFromExistingRig(drvHum),
                    "Seated player driver must keep Deniz's Remy rig instead of attaching a random NPC skin");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
