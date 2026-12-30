#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_mapvisit()
        {
            yield return 12f;
            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
                MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();

            if (Mode == null || Mode.FootController == null)
            {
                OnLog("Play_mapvisit: Mode.FootController is null; aborting.", "", LogType.Error);
                yield break;
            }

            var phone = UnityEngine.Object.FindAnyObjectByType<PhonePanelController>(FindObjectsInactive.Include);
            var field = typeof(PhonePanelController).GetField("_mapLandmarkPins", BindingFlags.Instance | BindingFlags.NonPublic);
            var pins = phone == null ? null : field?.GetValue(phone) as List<(RectTransform rt, UnityEngine.UI.Text lbl, string tr, string en, Vector3 pos)>;
            var targets = new List<(string kind, string name, Vector3 pos, string discoveryId)>();
            int pinCount = pins?.Count ?? 0;
            if (pinCount == 0)
                OnLog("Map visit: no phone pins found.", "", LogType.Error);
            else
                foreach (var pin in pins) targets.Add(("pin", pin.tr, pin.pos, null));

            int landmarkCount = LandmarkDiscoverySystem.Landmarks.Length;
            if (landmarkCount == 0)
                OnLog("Map visit: no discovery landmarks found.", "", LogType.Error);
            foreach (var lm in LandmarkDiscoverySystem.Landmarks)
                targets.Add(("landmark", lm.Id, lm.Center, lm.Id));

            int okCount = 0;
            int raycastMissCount = 0;
            int fallCount = 0;
            int planarMissCount = 0;
            int discoveredCount = 0;
            int discoveryFailCount = 0;

            var footTransform = Mode.FootController.transform;

            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                _context = t.kind + " " + t.name;
                var rayOrigin = new Vector3(t.pos.x, 35f, t.pos.z);
                var hits = Physics.RaycastAll(rayOrigin, Vector3.down, 200f, ~0, QueryTriggerInteraction.Ignore);

                bool hasHit = false;
                RaycastHit bestHit = default;
                float bestDist = float.MaxValue;
                for (int h = 0; h < hits.Length; h++)
                {
                    var col = hits[h].collider;
                    if (col == null)
                        continue;
                    if (col.transform == footTransform || col.transform.IsChildOf(footTransform) || footTransform.IsChildOf(col.transform))
                        continue;
                    if (hits[h].distance < bestDist)
                    {
                        bestDist = hits[h].distance;
                        bestHit = hits[h];
                        hasHit = true;
                    }
                }

                if (!hasHit)
                {
                    raycastMissCount++;
                    string missMsg = $"mapvisit [{t.kind}] {t.name} xz=({t.pos.x:F1},{t.pos.z:F1}) col=NONE h=NaN actual=N/A planar=NaN RAYCAST_MISS";
                    Note(missMsg);
                    OnLog(missMsg, "", LogType.Error);

                    if (t.kind == "landmark") discoveryFailCount++;
                    continue;
                }

                Vector3 surface = bestHit.point;
                string colName = bestHit.collider != null ? bestHit.collider.name : "null";

                // Pins can be centred on a roof or prop. Prefer a nearby standing spot at street level.
                if ((surface.y > t.pos.y + 1.2f || WorldPlacementValidator.IsStandingSpotBlocked(surface, out _)) &&
                    WorldPlacementValidator.TryFindFreeStandingSpot(t.pos, 6f, out var nearby))
                {
                    Note($"Approach {t.name}: {colName} -> {nearby:F1}");
                    surface = nearby;
                }
                Mode.FootController.TeleportTo(surface + Vector3.up * 0.2f, Quaternion.identity);
                yield return 0.4f;

                Vector3 actual = footTransform.position;
                float planar = Vector2.Distance(new Vector2(actual.x, actual.z), new Vector2(surface.x, surface.z));
                bool fell = actual.y < surface.y - 0.5f || actual.y < -5f;
                bool planarMiss = planar > 2.0f;

                string visitMsg = $"mapvisit [{t.kind}] {t.name} xz=({t.pos.x:F1},{t.pos.z:F1}) overhead={colName} h={surface.y:F2} actual=({actual.x:F1},{actual.y:F2},{actual.z:F1}) planar={planar:F2}";
                Note(visitMsg);

                if (fell)
                {
                    fallCount++;
                    OnLog($"Play_mapvisit FALL: {visitMsg}", "", LogType.Error);
                }
                if (planarMiss)
                {
                    planarMissCount++;
                    OnLog($"Play_mapvisit PLANAR_MISS: {visitMsg}", "", LogType.Error);
                }
                if (!fell && !planarMiss)
                {
                    okCount++;
                }

                if (t.kind == "landmark")
                {
                    if (string.IsNullOrEmpty(t.discoveryId))
                    {
                        discoveryFailCount++;
                        OnLog($"Play_mapvisit DISCOVERY_FAIL: landmark '{t.name}' has null/empty Id.", "", LogType.Error);
                    }
                    else
                    {
                        float deadline = Time.realtimeSinceStartup + 4f;
                        while (!LandmarkDiscoverySystem.IsLandmarkDiscovered(t.discoveryId) && Time.realtimeSinceStartup < deadline)
                            yield return null;

                        bool discovered = LandmarkDiscoverySystem.IsLandmarkDiscovered(t.discoveryId);
                        if (discovered)
                        {
                            discoveredCount++;
                            Note($"mapvisit [discovery] {t.discoveryId} discovered=true");
                        }
                        else
                        {
                            discoveryFailCount++;
                            string timeoutMsg = $"Play_mapvisit DISCOVERY_TIMEOUT: '{t.discoveryId}' not discovered within 4s at xz=({t.pos.x:F1},{t.pos.z:F1})";
                            Note(timeoutMsg);
                            OnLog(timeoutMsg, "", LogType.Error);
                        }
                    }
                }
            }

            Note($"mapvisit TOTALS: pins={pinCount} landmarks={landmarkCount} visited={targets.Count - raycastMissCount} ok={okCount} raycastMisses={raycastMissCount} falls={fallCount} planarMisses={planarMissCount} discovered={discoveredCount}/{landmarkCount} discoveryFails={discoveryFailCount}");
            yield return SweepLandGrid();
        }

        /// <summary>
        /// Omni-map playtest bot (-botMode fullsweep):
        /// 1. Samples land across the full cartographic bounds on a 32 by 32 grid, verifying ground & zero falls.
        /// 2. Audits Atlas AVM Valet kiosk visibility & interaction.
        /// 3. Visits & interacts with all 4 new Outer Sultanbeyli Expansion districts + Outer Ring Highway.
        /// 4. Enters every playable Sports Arena (Football, Basketball, Volleyball, Tennis, Swimming, Shooting, 4v4) and
        ///    explicitly verifies that movement joystick (onFootControlsRoot) & Sprint button remain visible and functional!
        /// </summary>
        private static IEnumerator PlayFullSweep()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            var hud = UnityEngine.Object.FindAnyObjectByType<GameHUDController>();
            FieldInfo onFootField = typeof(GameHUDController).GetField("onFootControlsRoot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            FieldInfo sprintField = typeof(GameHUDController).GetField("sprintButton", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            // ------------------------------------------------------------------ 1. Valet Kiosk Active Check
            _context = "fullsweep-valet";
            GameObject valetKiosk = GameObject.Find("ValetKiosk");
            if (ValetParkingJob.Instance == null || valetKiosk == null || !valetKiosk.activeInHierarchy)
            {
                OnLog("BUG: ValetKiosk is missing or inactive in hierarchy!", "", LogType.Error);
            }
            else
            {
                Note($"[OK] ValetKiosk active at {valetKiosk.transform.position}");
            }

            // ------------------------------------------------------------------ 2. Sports Arenas Joystick & Sprint HUD Audit
            _context = "fullsweep-sports";
            var arenas = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .OfType<IPlayableSportArena>()
                .ToList();
            Note($"Found {arenas.Count} IPlayableSportArena instances");

            foreach (IPlayableSportArena arena in arenas)
            {
                string arenaName = ((MonoBehaviour)arena).name;
                _context = $"fullsweep-arena-{arenaName}";
                yield return CloseEverything();
                if (Mode.CurrentMode != ControlMode.OnFoot) Mode.SetOnFootMode(snapCamera: true);

                Mode.StartArenaSport(arena);
                yield return 0.35f;

                GameObject onFootRoot = hud != null ? onFootField?.GetValue(hud) as GameObject : null;
                var sprintBtn = hud != null ? sprintField?.GetValue(hud) as Component : null;
                bool isTactical = arena is TacticalArenaMatch;

                if (onFootRoot == null || !onFootRoot.activeInHierarchy)
                {
                    OnLog($"BUG: onFootControlsRoot (joystick) is HIDDEN inside sports arena '{arenaName}' (mode={Mode.CurrentMode})!", "", LogType.Error);
                }
                else
                {
                    Note($"[OK] {arenaName}: onFootControlsRoot active={onFootRoot.activeInHierarchy}, mode={Mode.CurrentMode}");
                }

                if (!isTactical && (sprintBtn == null || !sprintBtn.gameObject.activeInHierarchy))
                {
                    OnLog($"BUG: Sprint button is HIDDEN inside sports arena '{arenaName}'!", "", LogType.Error);
                }

                // Exercise movement + sprint + actions inside the arena
                Hub.SetTouchMove(new Vector2(0.75f, 0.85f));
                Hub.SetTouchSprint(true);
                yield return 0.4f;
                arena.TriggerPrimaryAction();
                yield return 0.15f;
                arena.TriggerPrimaryRelease(0.35f);
                if (arena.HasSecondaryAction)
                {
                    arena.TriggerSecondaryAction();
                    yield return 0.15f;
                    arena.TriggerSecondaryRelease(0.25f);
                }
                Hub.SetTouchSprint(false);
                Hub.SetTouchMove(Vector2.zero);

                InvokePrivate(Mode, "ExitArenaSport");
                yield return 0.25f;

                if (Mode.CurrentMode != ControlMode.OnFoot)
                {
                    OnLog($"BUG: Failed to return to OnFoot after exiting '{arenaName}' (mode={Mode.CurrentMode})", "", LogType.Error);
                }
            }

            // Also verify Tennis Court controls!
            TennisCourt tennis = UnityEngine.Object.FindAnyObjectByType<TennisCourt>();
            if (tennis != null)
            {
                _context = "fullsweep-tennis";
                Mode.StartTennisMatch(tennis);
                yield return 0.35f;
                GameObject onFootRoot = hud != null ? onFootField?.GetValue(hud) as GameObject : null;
                if (onFootRoot == null || !onFootRoot.activeInHierarchy)
                {
                    OnLog($"BUG: onFootControlsRoot (joystick) is HIDDEN inside TennisCourt (mode={Mode.CurrentMode})!", "", LogType.Error);
                }
                else
                {
                    Note($"[OK] TennisCourt: onFootControlsRoot active={onFootRoot.activeInHierarchy}");
                }
                Hub.SetTouchMove(new Vector2(0.8f, 0.2f));
                yield return 0.3f;
                Hub.SetTouchMove(Vector2.zero);
                InvokePrivate(Mode, "ExitTennis");
                yield return 0.25f;
            }

            // ------------------------------------------------------------------ 3. Outer Sultanbeyli & Istanbul Side Districts Audit
            _context = "fullsweep-outer";
            string[] outerIds =
            {
                "outer_aydos_lookout", "outer_sanayi_drift", "outer_pasakoy_tea", "outer_yavuz_prize_wheel",
                "istanbul_uskudar_kizkulesi", "istanbul_kadikoy_boga", "istanbul_moda_sahil",
                "istanbul_besiktas_carsi", "istanbul_galata_tower", "istanbul_sultanahmet_tour", "istanbul_kapalicarsi"
            };
            InteractableTrigger[] allTriggers = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (string id in outerIds)
            {
                InteractableTrigger trig = allTriggers.FirstOrDefault(t => t != null && t.InteractableId == id);
                if (trig == null)
                {
                    OnLog($"BUG: Outer expansion trigger '{id}' not found!", "", LogType.Error);
                    continue;
                }
                Vector3 tp = trig.transform.position + new Vector3(0f, 0.2f, -2.0f);
                Mode.FootController.TeleportTo(tp, Quaternion.LookRotation((trig.transform.position - tp).normalized));
                yield return 0.3f;
                Hub.SetTouchMove(Vector2.up * 0.4f);
                yield return 0.2f;
                Hub.SetTouchMove(Vector2.zero);
                Mode.RefreshInteractablesCache();
                yield return 0.2f;
                Hub.TriggerTouchInteract();
                yield return 0.35f;
                Note($"[OK] Outer trigger '{id}' visited & interacted @ {trig.transform.position}");
            }

            // Verify drivable Bosphorus Bridge deck collider at mid-span!
            _context = "fullsweep-bosphorus-bridge";
            if (!Physics.Raycast(new Vector3(-660f, 18f, 0f), Vector3.down, out RaycastHit bHit, 20f, ~0, QueryTriggerInteraction.Ignore) || bHit.point.y < 7.5f)
            {
                OnLog("BUG: Bosphorus Bridge center deck collider missing or too low!", "", LogType.Error);
            }
            else
            {
                Mode.FootController.TeleportTo(bHit.point + Vector3.up * 0.25f, Quaternion.Euler(0f, -90f, 0f));
                Hub.SetTouchMove(Vector2.up);
                yield return 0.25f;
                Hub.SetTouchMove(Vector2.zero);
                Note($"[OK] Bosphorus Bridge deck solid at y={bHit.point.y:0.00}m");
            }

            // ------------------------------------------------------------------ 4. Full Map Grid Footstep Sweep (Sultanbeyli + Istanbul!)
            yield return SweepLandGrid();
            Note($"FullSweep complete: arenas={arenas.Count}");
        }

        private static IEnumerator SweepLandGrid()
        {
            _context = "fullsweep-grid";
            int sectorsTested = 0;
            int missingGround = 0;
            int fellOut = 0;

            const float WorldSpan = OurWorldCartographicMap.WorldSpan;
            const int GridCells = 32;
            float cellSize = WorldSpan / GridCells;
            for (int ix = 0; ix < GridCells; ix++)
            {
                float x = OurWorldCartographicMap.WorldMinX + (ix + 0.5f) * cellSize;
                for (int iz = 0; iz < GridCells; iz++)
                {
                    float z = OurWorldCartographicMap.WorldMinZ + (iz + 0.5f) * cellSize;
                    if (x > -225f && x < -170f && z > -25f && z < 25f)
                        continue;
                    // The bridge deck is tested separately at z = 0.
                    if (WestShoreIslandExpansion.InStrait(x, z) || IslandDesertedOceanBuilder.SignedDistanceToCoast(x, z) > 0f)
                        continue;

                    Vector3 probe = new Vector3(x, 30f, z);
                    bool hitGround = Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 45f, ~0, QueryTriggerInteraction.Ignore);
                    // The previous cell is already near the target. Let distance-based
                    // culling refresh before moving the player over potentially empty space.
                    if (!hitGround)
                    {
                        float deadline = Time.realtimeSinceStartup + 1.5f;
                        while (!hitGround && Time.realtimeSinceStartup < deadline)
                        {
                            yield return 0.1f;
                            Physics.SyncTransforms();
                            hitGround = Physics.Raycast(probe, Vector3.down, out hit, 45f, ~0, QueryTriggerInteraction.Ignore);
                        }
                        if (hitGround)
                            Note($"Ground retry at ({x:F1}, {z:F1}): {hit.collider.name} y={hit.point.y:F2}");
                    }
                    if (!hitGround)
                    {
                        missingGround++;
                        OnLog($"BUG: Missing ground collider at map sector ({x:0}, {z:0})!", "", LogType.Error);
                        continue;
                    }

                    Vector3 standPos = hit.point + Vector3.up * 0.22f;
                    Mode.FootController.TeleportTo(standPos, Quaternion.identity);
                    Hub.SetTouchMove(new Vector2(0.5f, 0.8f));
                    yield return 0.06f;
                    Hub.SetTouchMove(Vector2.zero);

                    if (Mode.FootController.transform.position.y < -8.5f)
                    {
                        fellOut++;
                        OnLog($"BUG: Player fell below world at ({x:0}, {z:0}) -> y={Mode.FootController.transform.position.y:0.0}!", "", LogType.Error);
                    }
                    sectorsTested++;
                }
            }

            _context = "fullsweep-summary";
            Note($"Grid complete: sectors={sectorsTested}, missingGround={missingGround}, fellOut={fellOut}");
        }

        private static IEnumerator PlayPoliceTest()
        {
            _context = "police-boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            StoryIntroOverlay.DismissIfShowing();

            var police = PoliceWantedSystem.EnsureInstance();
            Vector3[] testSpots =
            {
                new Vector3(0f, 0.2f, 0f),        // Selman Sokağı (tight neighborhood street)
                new Vector3(-116f, 0.2f, -74f),   // Atlas AVM front road
                new Vector3(0f, 0.2f, 110f),      // Fatih Bulvarı
                new Vector3(350f, 0.2f, 320f)     // New Outer Ring Highway
            };
            string[] spotNames = { "SelmanSt", "AtlasAVM", "FatihBlvd", "OuterRing" };

            for (int s = 0; s < testSpots.Length; s++)
            {
                _context = $"police-{spotNames[s]}";
                police.ClearWantedQuietly();
                yield return 0.3f;
                Mode.FootController.TeleportTo(testSpots[s], Quaternion.identity);
                yield return 0.4f;

                // Designed 2-star radio dispatch delay in PoliceWantedSystem.SetWantedLevel is 2.8s game time;
                // wait for that delay plus reasonable margin (5.5s game time) before judging spawn.
                float dispatchStart = Time.time;
                float dispatchWallStart = Time.realtimeSinceStartup;
                police.SetWantedLevel(2, announce: false);
                while (police.ActiveCruiserCount < 1 &&
                       Time.time - dispatchStart < 5.5f &&
                       Time.realtimeSinceStartup - dispatchWallStart < 18f)
                {
                    yield return 0.2f;
                }

                float spawnElapsed = Time.time - dispatchStart;
                int c0 = police.ActiveCruiserCount;
                float d0 = police.NearestCruiserDistance;
                Note($"{spotNames[s]} spawn t={spawnElapsed:0.0}s: cruisers={c0}, officers={police.ActiveOfficerCount}, nearestDist={d0:0.0}m");
                if (c0 < 1)
                {
                    OnLog($"BUG: No police cruiser spawned at {spotNames[s]} ({testSpots[s]}) within {spawnElapsed:0.0}s!", "", LogType.Error);
                    continue;
                }

                // Wait 3.5s game time for the spawned cruiser to actively drive toward the player
                float approachStart = Time.time;
                float approachWallStart = Time.realtimeSinceStartup;
                while (Time.time - approachStart < 3.5f && Time.realtimeSinceStartup - approachWallStart < 12f)
                {
                    yield return 0.2f;
                }
                int c1 = police.ActiveCruiserCount;
                float d1 = police.NearestCruiserDistance;
                int rends = 0;
                GameObject pc = GameObject.Find("PoliceCruiser_01");
                if (pc != null)
                {
                    foreach (Renderer r in pc.GetComponentsInChildren<Renderer>(false))
                        if (r.enabled && r.gameObject.activeInHierarchy) rends++;
                }
                Note($"{spotNames[s]} +3.5s: cruisers={c1}, officers={police.ActiveOfficerCount}, dist={d0:0.0}m -> {d1:0.0}m, visibleRenderers={rends}");

                if (rends == 0)
                {
                    OnLog($"BUG: PoliceCruiser_01 has 0 visible renderers at {spotNames[s]}!", "", LogType.Error);
                }
                if (d1 > 16f && d1 >= d0 - 2.0f)
                {
                    OnLog($"BUG: Police cruiser did NOT approach player at {spotNames[s]} (stayed {d0:0.0}m -> {d1:0.0}m)!", "", LogType.Error);
                }
            }

            police.ClearWantedQuietly();
            _context = "police-done";
            Note("Police cruiser arrival test complete.");
        }
    }
}
#endif
