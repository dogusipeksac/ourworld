using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OurWorld.EditorTools;
using OurWorld.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// Guards the shared runtime placement validator: footprints over the player spawn or overlapping solid
    /// structures are detected, a nearby clear site is found when one exists, and the fallback keeps the
    /// desired spot (with a warning) when none exists.
    /// </summary>
    public sealed class WorldPlacementTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            WorldPlacementValidator.Warnings.Clear();
            // 400 x 400 m flat ground whose top is y = 0.
            Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(400f, 1f, 400f));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            WorldPlacementValidator.Warnings.Clear();
        }

        private GameObject Box(string name, Vector3 center, Vector3 size, Transform parent = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = center;
            go.transform.localScale = size;
            if (parent != null) go.transform.SetParent(parent, true);
            else _spawned.Add(go);
            Physics.SyncTransforms();
            return go;
        }

        /// <summary>
        /// Some imported files keep their size on the root node (100 for a metre). Placed by name they must come out in
        /// their real size: drawn a hundred times too small they were obstacles nobody could see.
        /// </summary>
        [Test]
        public void ModelsPlacedByName_KeepTheirRealSize()
        {
            int sized = 0;
            foreach (GameObject prefab in Resources.LoadAll<GameObject>("OurWorldLife"))
            {
                if (!prefab.name.StartsWith("OW_") || (prefab.transform.localScale - Vector3.one).sqrMagnitude < .01f) continue;
                Vector3 real = Vector3.zero;
                foreach (MeshFilter f in prefab.GetComponentsInChildren<MeshFilter>(true))
                    if (f.sharedMesh != null) real = Vector3.Max(real, Vector3.Scale(f.sharedMesh.bounds.size, f.transform.lossyScale));
                GameObject go = OurWorldModelLibrary.InstantiateModel(prefab.name, null, Vector3.zero, Quaternion.identity, Vector3.one);
                if (go == null) continue;
                _spawned.Add(go);
                Bounds seen = default; bool any = false;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) { if (any) seen.Encapsulate(r.bounds); else seen = r.bounds; any = true; }
                float want = Mathf.Max(real.x, Mathf.Max(real.y, real.z)), got = Mathf.Max(seen.size.x, Mathf.Max(seen.size.y, seen.size.z));
                Assert.That(got, Is.GreaterThan(want * .6f).And.LessThan(want * 1.8f), $"{prefab.name} is drawn {got:0.000} m large instead of {want:0.00} m");
                sized++;
            }
            Assert.That(sized, Is.GreaterThan(8), "models with a scaled root were expected in Resources/OurWorldLife");
        }

        private static List<WorldClashScan.Hit> Scan()
        {
            var found = new List<WorldClashScan.Hit>();
            for (IEnumerator scan = WorldClashScan.Run(found); scan.MoveNext();) { }
            return found;
        }

        [Test]
        public void ClashScan_FindsPlanterInsideBleacher_ButNotBesideIt()
        {
            Transform stand = new GameObject("Bleacher").transform, bed = new GameObject("Planter").transform;
            _spawned.Add(stand.gameObject); _spawned.Add(bed.gameObject);
            Box("Tier", new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 0.1f, 11f), stand);
            Box("Border", new Vector3(0.2f, 0.4f, 0f), new Vector3(3.6f, 0.8f, 1.2f), bed);
            Assert.AreEqual(1, Scan().Count(h => h.What.Contains("Tier") && h.What.Contains("Border")), "planter through a bleacher");
            bed.position = new Vector3(2.2f, 0f, 0f);
            Assert.AreEqual(0, Scan().Count(h => h.What.Contains("Tier") && h.What.Contains("Border")), "planter beside the bleacher");
        }

        [Test]
        public void FootprintContainsPoint_RespectsRotationAndMargin()
        {
            Vector3 half = new Vector3(5f, 2f, 1f);
            Assert.IsTrue(WorldPlacementValidator.FootprintContainsPoint(Vector3.zero, half, Quaternion.identity, new Vector3(4.9f, 0f, 0f), 0f));
            Assert.IsFalse(WorldPlacementValidator.FootprintContainsPoint(Vector3.zero, half, Quaternion.identity, new Vector3(0f, 0f, 2f), 0f));
            Assert.IsTrue(WorldPlacementValidator.FootprintContainsPoint(Vector3.zero, half, Quaternion.identity, new Vector3(0f, 0f, 2f), 1.5f), "margin widens footprint");
            Quaternion rot90 = Quaternion.Euler(0f, 90f, 0f);
            Assert.IsTrue(WorldPlacementValidator.FootprintContainsPoint(Vector3.zero, half, rot90, new Vector3(0f, 0f, 4.9f), 0f), "rotated long axis lies on z");
            Assert.IsFalse(WorldPlacementValidator.FootprintContainsPoint(Vector3.zero, half, rot90, new Vector3(4.9f, 0f, 0f), 0f));
            Assert.IsTrue(WorldPlacementValidator.FootprintContainsPoint(Vector3.zero, half, Quaternion.identity, new Vector3(1f, 50f, 0f), 0f), "height ignored");
        }

        [Test]
        public void Evaluate_IgnoresGroundKerbsAndOwnRoot_ButDetectsSolidStructure()
        {
            Vector3 half = new Vector3(3f, 2f, 3f);
            Assert.IsTrue(WorldPlacementValidator.Evaluate(Vector3.zero, half, Quaternion.identity).Clear, "flat ground alone must be clear");

            Box("Kerb", new Vector3(1f, 0.1f, 0f), new Vector3(1f, 0.2f, 4f));
            Assert.IsTrue(WorldPlacementValidator.Evaluate(Vector3.zero, half, Quaternion.identity).Clear, "low kerbs/slabs count as ground");

            GameObject own = new GameObject("OwnRoot");
            _spawned.Add(own);
            Box("OwnWall", new Vector3(-1f, 1.5f, 0f), new Vector3(0.5f, 3f, 4f), own.transform);
            Assert.IsTrue(WorldPlacementValidator.Evaluate(Vector3.zero, half, Quaternion.identity, own.transform).Clear, "own colliders are ignored");

            Box("SandSet", new Vector3(2f, 1f, 2f), new Vector3(2f, 2f, 2f));
            PlacementReport r = WorldPlacementValidator.Evaluate(Vector3.zero, half, Quaternion.identity, own.transform);
            Assert.IsFalse(r.Clear);
            Assert.AreEqual(1, r.BlockerCount);
            Assert.AreEqual("SandSet", r.FirstBlocker);
        }

        [Test]
        public void Evaluate_FlagsFootprintCoveringPlayerSpawn()
        {
            Vector3 half = new Vector3(10f, 3f, 10f);
            PlacementReport over = WorldPlacementValidator.Evaluate(Vector3.zero, half, Quaternion.identity, null, new Vector3(4f, 0f, -3f));
            Assert.IsFalse(over.Clear);
            Assert.IsTrue(over.CoversProtectedPoint);

            PlacementReport near = WorldPlacementValidator.Evaluate(Vector3.zero, half, Quaternion.identity, null, new Vector3(11.5f, 0f, 0f));
            Assert.IsFalse(near.Clear, "spawn clear radius extends the footprint");

            PlacementReport far = WorldPlacementValidator.Evaluate(Vector3.zero, half, Quaternion.identity, null, new Vector3(30f, 0f, 0f));
            Assert.IsTrue(far.Clear);
        }

        [Test]
        public void ResolveSite_MovesBlockedStructure_ToNearestClearSite_AndWarns()
        {
            Box("SandSet", new Vector3(0f, 1f, 0f), new Vector3(4f, 2f, 4f));
            Vector3 half = new Vector3(3f, 2f, 3f);
            Vector3 site = WorldPlacementValidator.ResolveSite("TestStand", Vector3.zero, half, Quaternion.identity,
                searchRadius: 30f, step: 2f, out PlacementReport report);

            Assert.IsTrue(report.Clear, report.ToString());
            Assert.Greater(new Vector2(site.x, site.z).magnitude, 4.9f, "must leave the blocker's footprint");
            Assert.Less(new Vector2(site.x, site.z).magnitude, 10.1f, "nearest ring wins");
            Assert.AreEqual(0f, site.y, 0.01f, "site snaps to ground");
            Assert.IsTrue(WorldPlacementValidator.Evaluate(site, half, Quaternion.identity).Clear);
            Assert.AreEqual(1, WorldPlacementValidator.Warnings.Count);
            StringAssert.Contains("TestStand", WorldPlacementValidator.Warnings[0]);
        }

        [Test]
        public void ResolveSite_AvoidsPlayerSpawn()
        {
            Vector3 spawn = new Vector3(1f, 0f, 1f);
            Vector3 half = new Vector3(4f, 2f, 4f);
            Vector3 site = WorldPlacementValidator.ResolveSite("TestArena", Vector3.zero, half, Quaternion.identity,
                searchRadius: 40f, step: 3f, out PlacementReport report, protectedPoint: spawn);
            Assert.IsTrue(report.Clear);
            Assert.IsFalse(WorldPlacementValidator.FootprintContainsPoint(site, half, Quaternion.identity, spawn, WorldPlacementValidator.SpawnClearRadius));
        }

        [Test]
        public void ResolveSite_NoClearSite_KeepsDesiredSpot_WithWarning()
        {
            Box("HugeBlock", new Vector3(0f, 3f, 0f), new Vector3(120f, 6f, 120f));
            Vector3 site = WorldPlacementValidator.ResolveSite("TestNoRoom", new Vector3(5f, 0f, 5f), new Vector3(3f, 2f, 3f),
                Quaternion.identity, searchRadius: 20f, step: 5f, out PlacementReport report,
                groundSampler: p => 0f);
            Assert.IsFalse(report.Clear);
            Assert.AreEqual(5f, site.x, 0.001f);
            Assert.AreEqual(5f, site.z, 0.001f);
            Assert.AreEqual(1, WorldPlacementValidator.Warnings.Count);
            StringAssert.Contains("fallback", WorldPlacementValidator.Warnings[0]);
        }

        [Test]
        public void ResolveSite_RejectsCandidatesOnDifferentGroundLevel()
        {
            Box("Tower", new Vector3(0f, 10f, 0f), new Vector3(4f, 20f, 4f));
            // Plateau (ground 5) for x <= 0, valley (ground 0) for x > 0. Desired spot is on the plateau.
            Vector3 site = WorldPlacementValidator.ResolveSite("TestCliff", Vector3.zero, new Vector3(2f, 1f, 2f), Quaternion.identity,
                searchRadius: 20f, step: 2f, out PlacementReport report,
                groundSampler: p => p.x <= 0.01f ? 5f : 0f, maxGroundDelta: 1f);
            Assert.IsTrue(report.Clear);
            Assert.LessOrEqual(site.x, 0.01f, "must not drop into the valley");
            Assert.AreEqual(5f, site.y, 0.001f);
        }

        [Test]
        public void StandingSpot_BlockedInsideStructure_AndFreeSpotFoundOutside()
        {
            Box("Wall", new Vector3(0f, 1.5f, 0f), new Vector3(2f, 3f, 2f));
            Assert.IsTrue(WorldPlacementValidator.IsStandingSpotBlocked(Vector3.zero, out string blocker));
            Assert.AreEqual("Wall", blocker);
            Assert.IsFalse(WorldPlacementValidator.IsStandingSpotBlocked(new Vector3(3f, 0f, 0f), out _));

            Assert.IsTrue(WorldPlacementValidator.TryFindFreeStandingSpot(Vector3.zero, 6f, out Vector3 spot));
            Assert.IsFalse(WorldPlacementValidator.IsStandingSpotBlocked(spot, out _));
            Assert.Less(new Vector2(spot.x, spot.z).magnitude, 2.4f, "closest free ring is used");
        }

        [Test]
        public void TacticalArenaFootprint_CoversWholeCompoundAndGatehouse()
        {
            Assert.GreaterOrEqual(TacticalArenaInstaller.FootprintHalfExtents.x, TacticalArenaMap.HalfWidth);
            Assert.GreaterOrEqual(TacticalArenaInstaller.FootprintHalfExtents.z, TacticalArenaMap.HalfDepth + 2.5f, "north gatehouse at local z 26.5..28.5");
        }

        [Test]
        public void SportsCourtExclusion_CoversAllPitchesAndPushesNpcsOutside()
        {
            // Every football pitch & court interior must be flagged as excluded for roaming/chatting NPCs.
            Vector3[] interiorPoints =
            {
                new Vector3(-14.0f, 0.06f, -44.0f),   // Hamidiye Halı Saha center
                new Vector3(-19.0f, 0.06f, -38.0f),   // Previous crew_sports overlap spot inside Halı Saha
                new Vector3(-21.95f, 0.06f, -35.0f),  // Previous nudged spectator spot inside Halı Saha
                new Vector3(-41.0f, 0.06f, -12.6f),   // Gürsu Mahalle Street Football Pitch center
                new Vector3(-164.0f, 0.06f, -206.0f), // Battalgazi Street Football Mini-Pitch center
                new Vector3(-41.0f, 0.06f, -42.2f),   // Gürsu Tennis Court
                new Vector3( 41.0f, 0.06f, -44.0f),   // Hamidiye Basketball Court
                new Vector3( 59.0f, 0.06f, -44.0f)    // Hamidiye Beach Volleyball Court
            };
            foreach (Vector3 pt in interiorPoints)
            {
                Assert.IsTrue(NpcSmartNavigation.IsInsideSportsCourt(pt), $"Expected {pt} to be inside a sports court");
                Vector3 outside = NpcSmartNavigation.PushOutOfSportsCourt(pt, 1.0f);
                Assert.IsFalse(NpcSmartNavigation.IsInsideSportsCourt(outside), $"PushOutOfSportsCourt({pt}) -> {outside} must leave court");
            }

            // Sideline spectator & plaza crew anchors must remain cleanly outside all courts.
            Vector3[] clearSidelines =
            {
                new Vector3(-24.6f, 0.06f, -35.0f),
                new Vector3( -3.4f, 0.06f, -34.0f),
                new Vector3(-27.0f, 0.06f, -27.5f),
                new Vector3( 10.5f, 0.06f,  64.0f),
                new Vector3( 51.8f, 0.06f, -36.5f),
                new Vector3(-32.0f, 0.06f, -36.0f)
            };
            foreach (Vector3 pt in clearSidelines)
            {
                Assert.IsFalse(NpcSmartNavigation.IsInsideSportsCourt(pt), $"Expected sideline/plaza spot {pt} to stay outside sports courts");
            }
        }
    }

    /// <summary>A class of its own: the set-up above opens an empty scene, which is not possible in play mode.</summary>
    public sealed class BuiltWorldTests
    {
        /// <summary>Boots the real world: nothing that one builder puts down may stand inside what another one built.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator BuiltWorld_NothingStandsInsideAnotherThing()
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path, OpenSceneMode.Single);
            yield return new EnterPlayMode();
            float until = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < until) yield return null;
            var found = new List<WorldClashScan.Hit>();
            for (IEnumerator scan = WorldClashScan.Run(found); scan.MoveNext();) yield return null;
            Assert.Greater(WorldClashScan.Pieces, 10000, "the world must have been built");
            string clashes = string.Join("\n", found.Where(h => !h.Meant));
            if (clashes.Length > 0) Debug.Log("[CLASH_FULL]\n" + clashes);
            Assert.AreEqual(string.Empty, clashes, "Move one of each pair, or list it in WorldClashScan.Together if it belongs together");
            yield return new ExitPlayMode();
        }
    }
}
