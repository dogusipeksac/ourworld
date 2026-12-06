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
            UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;

        [Test]
        public void ProceduralHumanoid_PoseLod_ThrottlesOnlyDistantRigs()
        {
            Assert.AreEqual(1, ProceduralHumanoid.PoseTickIntervalForDistance(5f));
            Assert.AreEqual(1, ProceduralHumanoid.PoseTickIntervalForDistance(ProceduralHumanoid.PoseLodNearDistance - 0.1f));
            Assert.AreEqual(2, ProceduralHumanoid.PoseTickIntervalForDistance(ProceduralHumanoid.PoseLodNearDistance + 0.1f));
            Assert.AreEqual(4, ProceduralHumanoid.PoseTickIntervalForDistance(ProceduralHumanoid.PoseLodFarDistance + 1f));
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

            // Mobile cost census (informational; see Docs/TEKNIK_BORC_RAPORU.md).
            TestContext.WriteLine("[PerfCensus] " +
                $"humanoidRigs={Count<ProceduralHumanoid>()} pedestrians={Count<TownPedestrian>()} " +
                $"renderers={Count<Renderer>()} colliders={Count<Collider>()} lights={Count<Light>()} " +
                $"audioSources={Count<AudioSource>()} animators={Count<Animator>()} rigidbodies={Count<Rigidbody>()} " +
                $"materialsLoaded={Resources.FindObjectsOfTypeAll<Material>().Length} meshesLoaded={Resources.FindObjectsOfTypeAll<Mesh>().Length}");

            yield return new ExitPlayMode();
        }
    }
}
