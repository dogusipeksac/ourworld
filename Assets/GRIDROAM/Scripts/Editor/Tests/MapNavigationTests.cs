using System.Collections.Generic;
using NUnit.Framework;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// EditMode tests verifying OurWorld's upgraded 760m x 760m Sultanbeyli cartographic map,
    /// full-district UV coverage (no clipped outer districts), and road-network A* GPS routing.
    /// </summary>
    public sealed class MapNavigationTests
    {
        [Test]
        public void AllSevenSultanbeyliDistricts_FitStrictlyInsideMapUvBounds()
        {
            (string name, Vector3 pos)[] keySpots =
            {
                ("Hamidiye Merkez", new Vector3(0f, 0f, 0f)),
                ("Sultanbeyli Göleti", new Vector3(-196f, 0f, 0f)),
                ("Abdurrahmangazi Kent Meydanı", new Vector3(180f, 0f, 195f)),
                ("Mehmet Akif M5 Metro", new Vector3(-6f, 0f, 285f)),
                ("Hasanpaşa Millet Parkı", new Vector3(-185f, 0f, 195f)),
                ("Battalgazi Semt Pazarı", new Vector3(-185f, 0f, -185f)),
                ("Mimar Sinan Kültür Parkı", new Vector3(-52f, 0f, -282f)),
                ("Turgut Reis Aydos Kalesi", new Vector3(238f, 0f, -138f)),
                ("4v4 Taktik Arena", new Vector3(96f, 0f, -206f)),
                ("Aydos Çiftlik", new Vector3(148f, 0f, 0f))
            };

            foreach ((string name, Vector3 pos) spot in keySpots)
            {
                Vector2 uv = OurWorldCartographicMap.WorldToNormalizedUv(spot.pos);
                Assert.That(uv.x, Is.InRange(0.05f, 0.95f), $"{spot.name} X UV out of bounds: {uv.x}");
                Assert.That(uv.y, Is.InRange(0.05f, 0.95f), $"{spot.name} Z UV out of bounds: {uv.y}");

                Vector3 roundTrip = OurWorldCartographicMap.NormalizedUvToWorld(uv.x, uv.y);
                Assert.AreEqual(spot.pos.x, roundTrip.x, 0.01f);
                Assert.AreEqual(spot.pos.z, roundTrip.z, 0.01f);
            }
        }

        [TestCase(-855,195,-530,204)]
        [TestCase(-116,-58,-855,-195)]
        [TestCase(-785,106,-164,0)]
        public void CrossShoreRoutesUseTheBridge(float x,float z,float endX,float endZ)
        {
            var path=new List<Vector3>();
            MapGpsRouter.ComputeRoute(new Vector3(x,0,z),new Vector3(endX,0,endZ),path);
            int crossings=0;
            for(int i=1;i<path.Count;i++)
            {
                var a=path[i-1];
                var b=path[i];
                if ((a.x<-660)==(b.x<-660)) continue;
                Assert.That(a.z,Is.EqualTo(0).Within(.1f));
                Assert.That(b.z,Is.EqualTo(0).Within(.1f));
                crossings++;
            }
            Assert.AreEqual(1,crossings);
        }

        [Test]
        public void GpsRouter_ComputesRoadFollowingRoutes_AcrossAllDistricts()
        {
            Vector3 home = new Vector3(-62f, 0.2f, 4f);
            Vector3[] destinations =
            {
                new Vector3(  -6f, 0.2f,  266f), // M5 Metro
                new Vector3( 236f, 0.2f, -138f), // Aydos Castle
                new Vector3( -52f, 0.2f, -268f), // Mimar Sinan
                new Vector3( 172f, 0.2f,  184f), // Kent Meydanı
                new Vector3(-174f, 0.2f,  188f), // Hasanpaşa
                new Vector3(-176f, 0.2f, -174f), // Battalgazi Bazaar
                new Vector3(  96f, 0.2f, -206f), // 4v4 Arena
                new Vector3(-164f, 0.2f,    0f)  // Lake Pier
            };

            List<Vector3> path = new List<Vector3>(24);
            foreach (Vector3 dest in destinations)
            {
                MapGpsRouter.ComputeRoute(home, dest, path);
                Assert.GreaterOrEqual(path.Count, 3, $"Route to {dest} should follow road intersections (got {path.Count} pts).");
                Assert.LessOrEqual(Vector3.Distance(path[0], home), 0.1f);
                Assert.LessOrEqual(Vector3.Distance(path[path.Count - 1], dest), 0.1f);
            }

            // Short nearby target (< 42m) returns clean 2-point direct segment
            MapGpsRouter.ComputeRoute(home, home + new Vector3(20f, 0f, 5f), path);
            Assert.AreEqual(2, path.Count);
        }

        [Test]
        public void CartographicTexture_RendersDarkSlateRoadsWaterAndParks_WithoutWhiteWashout()
        {
            Texture2D tex = OurWorldCartographicMap.BuildTexture(256);
            try
            {
                Assert.IsNotNull(tex);
                Assert.AreEqual(256, tex.width);
                Assert.AreEqual(256, tex.height);

                // Sample Sultanbeyli Lake center (-196, 0) -> should be distinct water blue (B > R)
                Vector2 lakeUv = OurWorldCartographicMap.WorldToNormalizedUv(new Vector3(-186f, 0f, -16f));
                Color lakeCol = tex.GetPixelBilinear(lakeUv.x, lakeUv.y);
                Assert.Greater(lakeCol.b, lakeCol.r + 0.12f, $"Expected water blue at lake, got {lakeCol}");

                // Sample Fatih Bulvarı (0, 136) -> should be readable dark/medium slate road, NOT blown-out white
                Vector2 roadUv = OurWorldCartographicMap.WorldToNormalizedUv(new Vector3(45f, 0f, 136f));
                Color roadCol = tex.GetPixelBilinear(roadUv.x, roadUv.y);
                Assert.Less(roadCol.r, 0.85f, $"Road should not be blown-out pure white, got {roadCol}");
                Assert.Greater(roadCol.b, 0.25f, $"Road should have clear contrast against dark ground, got {roadCol}");
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void IstanbulBusStopsAndRoute_AreRoadAligned_AndInsideMapBounds()
        {
            Assert.GreaterOrEqual(OurWorld.World.IstanbulBusSystem.Stops.Length, 6);
            Assert.GreaterOrEqual(OurWorld.World.IstanbulBusSystem.RouteLoop.Length, 8);

            foreach (var stop in OurWorld.World.IstanbulBusSystem.Stops)
            {
                Vector2 roadUv = OurWorldCartographicMap.WorldToNormalizedUv(stop.RoadStopPos);
                Vector2 shelterUv = OurWorldCartographicMap.WorldToNormalizedUv(stop.ShelterPos);
                Assert.That(roadUv.x, Is.InRange(0.10f, 0.90f), $"{stop.Id} road X out of bounds");
                Assert.That(roadUv.y, Is.InRange(0.10f, 0.90f), $"{stop.Id} road Z out of bounds");
                Assert.That(shelterUv.x, Is.InRange(0.10f, 0.90f), $"{stop.Id} shelter X out of bounds");
                Assert.That(shelterUv.y, Is.InRange(0.10f, 0.90f), $"{stop.Id} shelter Z out of bounds");

                float curbDist = Vector3.Distance(stop.RoadStopPos, stop.ShelterPos);
                Assert.That(curbDist, Is.InRange(5.0f, 9.5f), $"{stop.Id} shelter should sit cleanly on the sidewalk beside the lane.");
            }
        }

        [Test]
        public void NeighborhoodGangTurfs_AreInsideMapBounds_AndRoutable()
        {
            Assert.GreaterOrEqual(OurWorld.World.NeighborhoodGangTurfManager.Turfs.Length, 4);
            List<Vector3> path = new List<Vector3>(24);
            Vector3 home = new Vector3(-62f, 0.2f, 4f);

            foreach (var turf in OurWorld.World.NeighborhoodGangTurfManager.Turfs)
            {
                Vector2 uv = OurWorldCartographicMap.WorldToNormalizedUv(turf.Center);
                Assert.That(uv.x, Is.InRange(0.08f, 0.92f), $"{turf.Id} X out of map bounds");
                Assert.That(uv.y, Is.InRange(0.08f, 0.92f), $"{turf.Id} Z out of map bounds");
                Assert.Greater(turf.CaptureRewardTl, 0);
                Assert.Greater(turf.HourlyTributeTl, 0);

                MapGpsRouter.ComputeRoute(home, turf.Center, path);
                Assert.GreaterOrEqual(path.Count, 3, $"GPS route to gang turf {turf.Id} failed");
            }
        }

        [Test]
        public void ParkTableTennisArena_IsInsideMapBounds_AndRoutable()
        {
            Vector3 center = OurWorld.World.TableTennisMiniGame.TableCenter;
            Vector2 uv = OurWorldCartographicMap.WorldToNormalizedUv(center);
            Assert.That(uv.x, Is.InRange(0.15f, 0.85f));
            Assert.That(uv.y, Is.InRange(0.15f, 0.85f));

            List<Vector3> path = new List<Vector3>(16);
            MapGpsRouter.ComputeRoute(new Vector3(-62f, 0.2f, 4f), center, path);
            Assert.GreaterOrEqual(path.Count, 2);
        }
    }
}
