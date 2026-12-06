using System;
using System.Collections;
using System.Text;
using NUnit.Framework;
using OurWorld.Player;
using OurWorld.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace OurWorld.Editor.Tests
{
    /// <summary>
    /// Enters Play Mode on the primary build scene and lets every runtime bootstrapper (AfterSceneLoad installers,
    /// open-world managers, street gigs, tactical arena...) build the world. Any Debug.LogError / exception during
    /// boot fails the test (Unity Test Framework LogAssert). Then checks the runtime systems exist and that the
    /// player's spawn is not blocked by a runtime-built structure.
    /// </summary>
    public sealed class OpenWorldBootPlayTests
    {
        private const float BootWaitSec = 8f;

        private static readonly Type[] RequiredRuntimeSystems =
        {
            typeof(StreetHustleSystem),
            typeof(CitizenLifeManager),
            typeof(RealWorldDetailsSystem),
            typeof(HouseLockSystem),
            typeof(AutoDealershipManager),
            typeof(TacticalArenaInstaller),
            typeof(TransitAndDolmusManager),
            typeof(LakeBoatingManager),
            typeof(NightRacingAndDriftManager),
            typeof(ParkourAndPhotoQuestManager),
            typeof(PetCompanionManager),
            typeof(PlayerBusinessEmpireManager),
            typeof(RealEstatePortfolioManager),
            typeof(SocialContactsAndSquadManager),
            typeof(DynamicStreetEventManager),
        };

        private static int Count<T>() where T : UnityEngine.Object =>
            UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude).Length;

        [Test]
        public void ProceduralHumanoid_PoseLod_ThrottlesOnlyDistantRigs()
        {
            Assert.AreEqual(1, ProceduralHumanoid.PoseTickIntervalForDistance(5f));
            Assert.AreEqual(1, ProceduralHumanoid.PoseTickIntervalForDistance(ProceduralHumanoid.PoseLodNearDistance - 0.1f));
            Assert.AreEqual(2, ProceduralHumanoid.PoseTickIntervalForDistance(ProceduralHumanoid.PoseLodNearDistance + 0.1f));
            Assert.AreEqual(4, ProceduralHumanoid.PoseTickIntervalForDistance(ProceduralHumanoid.PoseLodFarDistance + 1f));
        }

        [Test]
        public void MobileShadowRule_DropsOnlySmallOrFlatMeshes()
        {
            Assert.IsTrue(MobileShadowCasterOptimizer.IsShadowNegligible(new Vector3(0.3f, 0.4f, 0.2f)), "small prop");
            Assert.IsTrue(MobileShadowCasterOptimizer.IsShadowNegligible(new Vector3(6f, 0.02f, 0.3f)), "flat road stripe");
            Assert.IsFalse(MobileShadowCasterOptimizer.IsShadowNegligible(new Vector3(0.5f, 1.8f, 0.5f)), "person-sized");
            Assert.IsFalse(MobileShadowCasterOptimizer.IsShadowNegligible(new Vector3(4f, 3f, 0.2f)), "wall");
        }

        [Test]
        public void TintMaterialByKeyword_SharesIdenticalTints_AndLeavesOtherSlotsShared()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material paint = new Material(lit) { name = "MAT_BikePaint" };
            Material chrome = new Material(lit) { name = "MAT_Chrome" };
            GameObject a = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                a.GetComponent<Renderer>().sharedMaterials = new[] { paint, chrome };
                b.GetComponent<Renderer>().sharedMaterials = new[] { paint, chrome };
                OurWorldModelLibrary.TintMaterialByKeyword(a, "BikePaint", Color.red);
                OurWorldModelLibrary.TintMaterialByKeyword(b, "BikePaint", Color.red);
                Material[] ma = a.GetComponent<Renderer>().sharedMaterials;
                Material[] mb = b.GetComponent<Renderer>().sharedMaterials;
                Assert.AreNotSame(paint, ma[0], "tinted slot gets a copy");
                Assert.AreSame(ma[0], mb[0], "identical tints share one material");
                Assert.AreEqual(Color.red, ma[0].GetColor("_BaseColor"));
                Assert.AreSame(chrome, ma[1], "untouched slots stay shared");
                Assert.AreEqual(Color.white, paint.GetColor("_BaseColor"), "source material is not mutated");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        [UnityTest, Timeout(420000)]
        public IEnumerator PrimaryScene_PlayMode_BootsOpenWorldWithoutErrors_AndSpawnIsClear()
        {
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path, OpenSceneMode.Single);
            yield return new EnterPlayMode();

            float until = Time.realtimeSinceStartup + BootWaitSec;
            while (Time.realtimeSinceStartup < until) yield return null;

            PlayerModeController mode = UnityEngine.Object.FindAnyObjectByType<PlayerModeController>();
            Assert.IsNotNull(mode, "PlayerModeController must exist after boot");

            StringBuilder missing = new StringBuilder();
            foreach (Type t in RequiredRuntimeSystems)
            {
                if (UnityEngine.Object.FindAnyObjectByType(t) == null) missing.Append(t.Name).Append(' ');
            }
            Assert.AreEqual(string.Empty, missing.ToString().Trim(), "Runtime systems missing after boot");

            // Systems created lazily on first use must also come up cleanly.
            Assert.IsNotNull(StoreAntiTheftSystem.EnsureInstance(), "StoreAntiTheftSystem.EnsureInstance");

            Assert.Greater(StreetHustleSystem.Stations.Count, 0, "Street gig stations should be placed near spawn");

            Assert.IsTrue(PlayerSpawnGuard.LastCheckRan, "PlayerSpawnGuard must have checked the spawn");
            Vector3 feet = mode.FootController != null ? mode.FootController.transform.position : mode.ActiveWorldPosition;
            Assert.IsFalse(WorldPlacementValidator.IsStandingSpotBlocked(feet, out string blocker),
                $"Player spawn {feet} is blocked by '{blocker}'");

            TacticalArenaInstaller arena = TacticalArenaInstaller.Instance;
            Assert.IsNotNull(arena);
            Assert.IsFalse(TacticalArenaInstaller.LastPlacement.CoversProtectedPoint, "Arena must never be built over the player spawn");
            Assert.IsFalse(WorldPlacementValidator.FootprintContainsPoint(arena.transform.position,
                    TacticalArenaInstaller.FootprintHalfExtents, Quaternion.identity, feet, 1f),
                "Player must not stand inside the arena compound at boot");

            string[] mustAudit = { "AutoDealership", "NightAutoMeet", "CarWashStation", "HamidiyeMall", "LakeBoatDock",
                "LakeHiddenIsland", "FishingPier", "HomeDecorCatalogBoard", "SwimRaceArena", "DivingBoard", "AutoGarageWorkshop",
                "BasketballCourt", "VolleyballCourt", "TennisCourt" };
            // PetDoghouse is only built once the player owns a doghouse, so it is not expected on a fresh boot.
            StringBuilder notAudited = new StringBuilder();
            foreach (string label in mustAudit)
                if (!WorldPlacementValidator.AuditedStructures.Contains(label)) notAudited.Append(label).Append(' ');
            TestContext.WriteLine("Audited: " + string.Join(", ", WorldPlacementValidator.AuditedStructures));
            Assert.AreEqual(string.Empty, notAudited.ToString().Trim(), "Fixed-position structures that skipped the placement audit");

            TestContext.WriteLine($"Arena placement: {TacticalArenaInstaller.LastPlacement}; spawn guard moved player: {PlayerSpawnGuard.LastCheckBlocked}");
            foreach (string w in WorldPlacementValidator.Warnings) TestContext.WriteLine(w);

            Assert.Greater(MobileShadowCasterOptimizer.LastDisabledCount, 0, "Mobile shadow optimizer should have run during boot");

            // Mobile cost census (informational; see Docs/TEKNIK_BORC_RAPORU.md).
            TestContext.WriteLine("[PerfCensus] " +
                $"humanoidRigs={Count<ProceduralHumanoid>()} pedestrians={Count<TownPedestrian>()} " +
                $"renderers={Count<Renderer>()} shadowOffByOptimizer={MobileShadowCasterOptimizer.LastDisabledCount} colliders={Count<Collider>()} lights={Count<Light>()} " +
                $"audioSources={Count<AudioSource>()} animators={Count<Animator>()} rigidbodies={Count<Rigidbody>()} " +
                $"materialsLoaded={Resources.FindObjectsOfTypeAll<Material>().Length} meshesLoaded={Resources.FindObjectsOfTypeAll<Mesh>().Length}");

            yield return new ExitPlayMode();
        }
    }
}
