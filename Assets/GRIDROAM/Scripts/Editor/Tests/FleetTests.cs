using System;
using System.Linq;
using NUnit.Framework;
using OurWorld.Core;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OurWorld.Editor.Tests
{
    public class FleetTests
    {
        static void Verify(GameObject model)
        {
            var lods = model.GetComponent<LODGroup>().GetLODs();
            Assert.AreEqual(3, lods.Length);
            int previous = int.MaxValue;
            foreach (var lod in lods)
            {
                int total = 0;
                foreach (var r in lod.renderers)
                {
                    Assert.IsNotNull(r.sharedMaterial);
                    var m = r.GetComponent<MeshFilter>().sharedMesh;
                    Assert.IsTrue(m.bounds.size.sqrMagnitude > 0, m.name);
                    Assert.IsTrue(m.normals.All(n => n.sqrMagnitude > .97f), m.name);
                    total += m.triangles.Length / 3;
                }
                Assert.That(total, Is.InRange(1, previous - 1), model.name);
                previous = total;
            }
        }

        [Test]
        public void WheelsFollowEachPrefabAndGarageChange()
        {
            var paths = AssetDatabase.FindAssets("Vehicle_ t:Prefab", new[] { "Assets/GRIDROAM/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            Assert.Greater(paths.Length, 9);
            foreach (var path in paths)
            {
                GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    if (path.Contains("Traffic"))
                    {
                        VehicleRig.Traffic(go, 1);
                        Verify(go);
                        continue;
                    }
                    var car = go.GetComponent<SedanVehicleController>();
                    var rig = VehicleRig.Install(go.transform, car.BodyVisualRoot, car.WheelVisuals, VehicleRig.Model(go.name));
                    Verify(go);
                    foreach (var t in car.WheelVisuals)
                    {
                        var tire = t.GetComponentsInChildren<MeshFilter>().First(f => f.name == "Trim");
                        Assert.AreEqual(rig.Radius, tire.sharedMesh.bounds.extents.y, .015f, path);
                    }
                    if (!path.Contains("Player")) continue;
                    foreach (CoachStyle style in Enum.GetValues(typeof(CoachStyle)))
                    {
                        if (style == CoachStyle.Patrol) continue;
                        rig.Fit(style, new VehicleLook { tread = 2, rimDesign = 1, rimSize = 2, bumper = 2 });
                        Verify(go);
                        Assert.AreEqual(4, car.WheelVisuals.Count());
                        Assert.IsTrue(car.WheelVisuals.All(t => t.localPosition.y == rig.Radius));
                    }
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void ClonedRigCanAnimateAndChangeModelWithoutDuplicatingRenderers()
        {
            var source = VehicleRig.Display(null, CoachStyle.Coupe, Vector3.zero, Quaternion.identity);
            var clone = Object.Instantiate(source);
            try
            {
                var rig = clone.GetComponent<VehicleRig>();
                int count = clone.GetComponentsInChildren<MeshRenderer>().Length;
                rig.EngineMotion(800f);
                Assert.IsTrue(rig.Exhaust.z < -2f);
                rig.Fit(CoachStyle.Utility);
                Assert.AreEqual(count, clone.GetComponentsInChildren<MeshRenderer>().Length);
                Assert.AreEqual(CoachStyle.Coupe, source.GetComponent<VehicleRig>().Style);
                Assert.AreEqual(.38f, clone.transform.Find("Wheel_FL").localPosition.y, .001f);
                Verify(clone);
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(clone);
            }
        }

        [Test]
        public void AllFramesRetainSteeringAndDrivetrainThroughCustomization()
        {
            foreach (CycleStyle style in Enum.GetValues(typeof(CycleStyle)))
                foreach (int options in new[] { 0, 11111, 22225 })
                {
                    var rig = VehicleRig.TwoWheeler(null, style, options, Color.red);
                    try
                    {
                        Verify(rig.gameObject);
                        Assert.IsNotNull(rig.transform.Find("Fork/Wheel_Front"));
                        Assert.IsNotNull(rig.transform.Find("Wheel_Rear"));
                        Assert.AreEqual((int)style < (int)CycleStyle.Sport, rig.transform.Find("Crank") != null);
                        Assert.Greater(OurWorldModelLibrary.FrontOf(rig.transform), .2f);
                    }
                    finally { Object.DestroyImmediate(rig.gameObject); }
                }
        }

        [Test]
        public void AllMarineVesselsHaveValidLodsGlassLightsAndSpecs()
        {
            foreach (MarineStyle style in Enum.GetValues(typeof(MarineStyle)))
            {
                var rig = VehicleRig.Marine(null, style, new Color(0.14f, 0.32f, 0.56f));
                try
                {
                    Assert.IsTrue(rig.IsMarine);
                    Assert.AreEqual(style, rig.MarineVessel);
                    Verify(rig.gameObject);

                    var lod0 = rig.GetComponent<LODGroup>().GetLODs()[0].renderers;
                    string[] names = lod0.Select(r => r.name).ToArray();
                    CollectionAssert.Contains(names, "Trim", $"{style} missing Trim slot");
                    CollectionAssert.Contains(names, "Glass", $"{style} missing transparent Glass slot");
                    CollectionAssert.Contains(names, "Car_Headlights", $"{style} missing navigation Headlight slot");
                    CollectionAssert.Contains(names, "Car_Taillights", $"{style} missing stern Taillight slot");

                    Bounds b = new Bounds(Vector3.zero, Vector3.zero);
                    foreach (var r in lod0)
                        b.Encapsulate(r.bounds);

                    MarineSpec spec = MarineSpec.Of(style);
                    Assert.Greater(b.size.z, spec.length * 0.85f, $"{style} hull length too short");
                    if (style == MarineStyle.Ferry || style == MarineStyle.Yacht || style == MarineStyle.Trawler || style == MarineStyle.Speedboat)
                    {
                        Assert.Less(b.max.y, 7.82f, $"{style} must fit safely underneath the 8.0m Bosphorus Bridge");
                    }
                    Assert.IsTrue(NavalFleetManager.IsNavigableWater(-660f, 120f, spec.minOffshore, spec.halfBeam),
                        $"{style} should be navigable in Göksu/Bosphorus Strait");
                }
                finally { Object.DestroyImmediate(rig.gameObject); }
            }
        }
    }
}
