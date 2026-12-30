#if OURWORLD_PERF || UNITY_EDITOR
using System;
using System.Collections;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.Perf
{
    public static class PerfScenarios
    {
        public struct ViewPoint
        {
            public readonly string Name;
            public readonly Vector3 Stand;
            public readonly Vector3 Eye;
            public readonly Vector3 Look;
            public readonly float Fov;

            public ViewPoint(string name, Vector3 stand, Vector3 eye, Vector3 look, float fov = 56f)
            {
                Name = name;
                Stand = stand;
                Eye = eye;
                Look = look;
                Fov = fov;
            }
        }

        private static ViewPoint WalkView(string name, float x, float z, float yaw, float fov = 58f)
        {
            Vector3 f = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 p = new Vector3(x, 0.2f, z);
            return new ViewPoint(name, p, p - f * 6f + Vector3.up * 2.6f, p + f * 12f + Vector3.up * 2.2f, fov);
        }

        // Core reference views matching WORLD_PERFORMANCE_REPORT.md and GridroamBotPlaytest.ArtAudit.cs
        public static readonly ViewPoint[] ReferenceViews =
        {
            WalkView("01_selman_east", -30f, 1f, 90f),
            WalkView("02_selman_west", 34f, 1f, 270f),
            WalkView("06_clock_square", -10f, 122f, 0f),
            WalkView("14_mall", -100f, -70f, 330f),
            WalkView("15_sports", 14f, -20f, 180f),
            WalkView("16_gas_station", -84f, 0f, 0f),
            WalkView("19_service", 128f, 12f, 60f),
            WalkView("20_farm_yard", 160f, 10f, 90f),
            WalkView("22_prison", 190f, -96f, 270f),
            WalkView("23_lake", -160f, 0f, 270f),
            WalkView("26_pasakoy_marina", -330f, -320f, 225f),
            WalkView("28_circuit", -210f, 385f, 0f),
            WalkView("33_sultanahmet", -830f, -165f, 225f),
            WalkView("34_grand_bazaar", -915f, -195f, 270f),
            new ViewPoint("50_aerial_town", new Vector3(0f, 0.2f, 0f), new Vector3(-70f, 48f, -75f), new Vector3(15f, 0f, 25f), 60f),
            new ViewPoint("51_aerial_north", new Vector3(0f, 0.2f, 90f), new Vector3(-70f, 46f, 40f), new Vector3(20f, 0f, 140f), 60f),
            new ViewPoint("52_aerial_south", new Vector3(0f, 0.2f, -110f), new Vector3(70f, 46f, -60f), new Vector3(-20f, 0f, -170f), 60f),
            new ViewPoint("53_aerial_farm", new Vector3(150f, 0.2f, 10f), new Vector3(110f, 42f, -45f), new Vector3(185f, 0f, 25f), 60f),
            new ViewPoint("55_aerial_marina", new Vector3(-350f, 0.2f, -320f), new Vector3(-290f, 45f, -280f), new Vector3(-365f, 0f, -355f), 60f),
            new ViewPoint("61_bridge", new Vector3(-565f, 0.2f, -45f), new Vector3(-562f, 21.5f, -64f), new Vector3(-665f, 13.5f, 2f), 54f)
        };

        private const float WarmupSeconds = 3.0f;

        private static readonly Vector3 IdleFixedSpot = new Vector3(-6f, 0.2f, 4f);
        private static readonly Quaternion IdleFixedRot = Quaternion.Euler(0f, 90f, 0f);
        private static readonly Vector3 UiFixedSpot = new Vector3(-6f, 0.2f, 4f);
        private static readonly Quaternion UiFixedRot = Quaternion.Euler(0f, 90f, 0f);
        private static readonly Vector3 DriveStartPos = new Vector3(-86.5f, 0.35f, 8.0f);
        private static readonly Quaternion DriveStartRot = Quaternion.LookRotation(Vector3.forward, Vector3.up);

        // Open-road walking loop following Selman Sk -> Abdülkadir Udeh Cd -> Fatih Blv -> Seyyid Kutup Cd
        // (verified clear of buildings, garden walls, and water bodies).
        private static readonly Vector3[] WalkRoute =
        {
            new Vector3(-48.0f, 0.2f,   1.2f), // 0: Selman Sk west
            new Vector3( -6.0f, 0.2f,   1.2f), // 1: Selman Sk center
            new Vector3( 46.0f, 0.2f,   1.2f), // 2: Selman Sk east
            new Vector3( 97.5f, 0.2f,   1.2f), // 3: Selman / Abdülkadir Udeh junction
            new Vector3( 97.5f, 0.2f,  46.0f), // 4: Abdülkadir Udeh north
            new Vector3( 97.5f, 0.2f,  92.0f), // 5: Abdülkadir Udeh upper
            new Vector3( 97.5f, 0.2f, 136.0f), // 6: Abdülkadir Udeh / Fatih Blvd
            new Vector3( 42.0f, 0.2f, 136.0f), // 7: Fatih Blvd east
            new Vector3(-16.0f, 0.2f, 136.0f), // 8: Fatih Blvd / Clock Square
            new Vector3(-86.5f, 0.2f, 136.0f), // 9: Fatih Blvd / Seyyid Kutup
            new Vector3(-86.5f, 0.2f,  56.0f), // 10: Seyyid Kutup mid-north
            new Vector3(-86.5f, 0.2f,   1.2f)  // 11: Seyyid Kutup / Selman Sk -> loops to 0
        };

        // Closed open-road loop for night_rain along the same clear avenues.
        private static readonly Vector3[] NightRainRoute =
        {
            new Vector3(-48.0f, 0.2f,   1.2f), // 0: Selman Sk west
            new Vector3( 24.0f, 0.2f,   1.2f), // 1: Selman Sk east
            new Vector3( 97.5f, 0.2f,   1.2f), // 2: Selman / Abdülkadir Udeh
            new Vector3( 97.5f, 0.2f, 136.0f), // 3: Abdülkadir Udeh / Fatih Blvd
            new Vector3(  0.0f, 0.2f, 136.0f), // 4: Fatih Blvd / Clock Square
            new Vector3(-86.5f, 0.2f, 136.0f), // 5: Fatih Blvd / Seyyid Kutup
            new Vector3(-86.5f, 0.2f,  56.0f), // 6: Seyyid Kutup mid-north
            new Vector3(-86.5f, 0.2f,   1.2f)  // 7: Seyyid Kutup / Selman Sk -> loops to 0
        };

        // Wide open-boulevard clockwise ring matching IslandBusSystem.RouteLoop
        // (Seyyid Kutup Cd -> Fatih Blv -> Abdülkadir Udeh Cd -> Kadife Sk -> Seyyid Kutup Cd;
        // 4 smooth 90-degree turns, zero U-turns, clear of Sultanbeyli Lake and buildings).
        private static readonly Vector3[] DriveRoute =
        {
            new Vector3(-86.5f, 0.35f,   56.0f), // 0: Seyyid Kutup N (Dealership)
            new Vector3(-86.5f, 0.35f,  136.0f), // 1: NW corner -> Fatih Blv
            new Vector3(  0.0f, 0.35f,  136.0f), // 2: Fatih Blv E (Clock Square)
            new Vector3( 97.5f, 0.35f,  136.0f), // 3: NE corner -> Abdülkadir Udeh Cd
            new Vector3( 97.5f, 0.35f,   56.0f), // 4: Abdülkadir Udeh S
            new Vector3( 97.5f, 0.35f,   -1.2f), // 5: Abdülkadir Udeh / Selman junction
            new Vector3( 97.5f, 0.35f,  -79.5f), // 6: Abdülkadir Udeh / Farm side
            new Vector3( 97.5f, 0.35f, -186.5f), // 7: SE corner -> Kadife Sk
            new Vector3( 52.0f, 0.35f, -186.5f), // 8: Kadife Sk W (4v4 Arena)
            new Vector3( -8.0f, 0.35f, -186.5f), // 9: Kadife Sk W
            new Vector3(-86.5f, 0.35f, -186.5f), // 10: SW corner -> Seyyid Kutup Cd
            new Vector3(-86.5f, 0.35f, -110.0f), // 11: Seyyid Kutup N
            new Vector3(-86.5f, 0.35f,  -54.0f), // 12: Seyyid Kutup N (Kuzey Plaza Mall)
            new Vector3(-86.5f, 0.35f,    8.0f)  // 13: Seyyid Kutup N (Selman junction -> loops to 0)
        };

        private static readonly Vector3[] TeleportTargets =
        {
            new Vector3(182f, 0.2f, 0f),
            new Vector3(-915f, 0.2f, -195f),
            new Vector3(-210f, 0.2f, 365f),
            new Vector3(-52f, 0.2f, -268f),
            new Vector3(-835f, 0.2f, 170f),
            new Vector3(236f, 0.2f, -138f),
            new Vector3(-394f, 0.3f, -368f),
            new Vector3(-6f, 0.2f, 266f),
            new Vector3(-830f, 0.2f, -165f),
            new Vector3(-116f, 0.2f, -58f)
        };

        private static readonly string[] IdleActions = { "idle_plaza" };
        private static readonly string[] WalkActions =
        {
            "walk_wp_0", "walk_wp_1", "walk_wp_2", "walk_wp_3", "walk_wp_4", "walk_wp_5",
            "walk_wp_6", "walk_wp_7", "walk_wp_8", "walk_wp_9", "walk_wp_10", "walk_wp_11",
            "walk_unstuck"
        };
        private static readonly string[] NightRainActions =
        {
            "night_rain_wp_0", "night_rain_wp_1", "night_rain_wp_2", "night_rain_wp_3",
            "night_rain_wp_4", "night_rain_wp_5", "night_rain_wp_6", "night_rain_wp_7",
            "night_rain_unstuck"
        };
        private static readonly string[] DriveActions =
        {
            "drive_wp_0", "drive_wp_1", "drive_wp_2", "drive_wp_3", "drive_wp_4", "drive_wp_5", "drive_wp_6",
            "drive_wp_7", "drive_wp_8", "drive_wp_9", "drive_wp_10", "drive_wp_11", "drive_wp_12", "drive_wp_13",
            "drive_recover"
        };
        private static readonly string[] SportActions = { "sport_football", "sport_tactical_arena" };
        private static readonly string[] UiActions =
        {
            "ui_idle", "ui_phone_map", "ui_phone_jobs", "ui_phone_stats",
            "ui_pause_menu", "ui_pause_districts", "ui_pause_sports", "ui_pause_sims", "ui_pause_settings",
            "ui_premium_store", "ui_sandbox_hub", "ui_shop_menu"
        };
        private static readonly string[] TeleportActions =
        {
            "tp_0_farm", "tp_1_bazaar", "tp_2_circuit", "tp_3_defne", "tp_4_galata",
            "tp_5_castle", "tp_6_marina", "tp_7_metro", "tp_8_sultanahmet", "tp_9_mall"
        };
        private static readonly string[] SoakActions =
        {
            "soak_walk", "soak_drive", "soak_ui", "soak_teleport", "soak_idle"
        };

        private static string[] _viewActionsCache;

        private static string[] GetViewActionLabels()
        {
            if (_viewActionsCache == null)
            {
                _viewActionsCache = new string[ReferenceViews.Length];
                for (int i = 0; i < ReferenceViews.Length; i++)
                {
                    _viewActionsCache[i] = "view_" + ReferenceViews[i].Name;
                }
            }
            return _viewActionsCache;
        }

        public static IEnumerator RunScenario(
            string scenarioName,
            PerfConfig config,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            result.Name = scenarioName;
            result.Valid = true;
            result.InvalidReason = string.Empty;

            PlayerModeController mode = PlayerModeController.Instance;
            InputHub hub = InputHub.Instance;
            GraphicsProfileManager gfx = GraphicsProfileManager.Instance;
            ThirdPersonCameraRig camRig = UnityEngine.Object.FindAnyObjectByType<ThirdPersonCameraRig>();

            if (mode == null || mode.FootController == null || hub == null)
            {
                result.Valid = false;
                result.InvalidReason = "missing_core_controllers";
                yield break;
            }

            UnityEngine.Random.InitState(config.Seed);
            bool policeWasEnabled = SuppressPoliceAndRestoreNeeds();
            PrepareCleanFreeRoam(mode, hub, camRig);

            bool isNightRain = scenarioName == "night_rain";
            PinAtmosphere(isNightRain ? 22f : 14f, isNightRain ? NeighborhoodWeatherState.SummerShower : NeighborhoodWeatherState.Clear, isNightRain ? 1f : 0f);

            float scale = config.DurationScale;

            switch (scenarioName)
            {
                case "idle":
                    yield return RunIdle(60f * scale, mode, hub, gfx, camRig, recorder, result);
                    break;
                case "walk":
                    yield return RunWalkRoute(120f * scale, WalkRoute, WalkActions, 14f, NeighborhoodWeatherState.Clear, 0f, mode, hub, gfx, camRig, recorder, result);
                    break;
                case "drive":
                    yield return RunDrive(180f * scale, mode, hub, gfx, camRig, recorder, result);
                    break;
                case "check":
                    yield return PerfPhoneChecks.Run(mode, hub, camRig, result);
                    break;
                case "texstream":
                    yield return PerfTextureStreaming.Run(mode, camRig, result);
                    break;
                case "views":
                    yield return RunViews(5f * scale, mode, hub, gfx, camRig, recorder, result);
                    break;
                case "night_rain":
                    yield return RunWalkRoute(90f * scale, NightRainRoute, NightRainActions, 22f, NeighborhoodWeatherState.SummerShower, 1f, mode, hub, gfx, camRig, recorder, result);
                    PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f);
                    break;
                case "sport":
                    yield return RunSport(90f * scale, mode, hub, gfx, camRig, recorder, result);
                    break;
                case "ui":
                    yield return RunUi(60f * scale, mode, hub, gfx, camRig, recorder, result);
                    break;
                case "teleport":
                    yield return RunTeleport(30, 4.5f * scale, mode, hub, gfx, camRig, recorder, result);
                    break;
                case "soak":
                    yield return RunSoak(2700f * scale, mode, hub, gfx, camRig, recorder, result);
                    break;
                default:
                    RestorePoliceState(policeWasEnabled);
                    result.Valid = false;
                    result.InvalidReason = "unknown_scenario_" + scenarioName;
                    yield break;
            }

            PrepareCleanFreeRoam(mode, hub, camRig);
            PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f);
            RestorePoliceState(policeWasEnabled);
        }

        private static bool SuppressPoliceAndRestoreNeeds()
        {
            bool wasEnabled = false;
            PoliceWantedSystem police = PoliceWantedSystem.Instance;
            if (police != null)
            {
                wasEnabled = police.enabled;
                police.ClearWantedQuietly();
                police.enabled = false;
            }
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
            TopUpPlayerNeeds();
            return wasEnabled;
        }

        private static void KeepPoliceSuppressed()
        {
            PoliceWantedSystem police = PoliceWantedSystem.Instance;
            if (police != null)
            {
                police.ClearWantedQuietly();
                if (police.enabled) police.enabled = false;
            }
            NeighborhoodConsequenceSystem.CoolDownHeatOnRecovery();
            TopUpPlayerNeeds();
        }

        private static void RestorePoliceState(bool wasEnabled)
        {
            PoliceWantedSystem police = PoliceWantedSystem.Instance;
            if (police != null)
            {
                police.ClearWantedQuietly();
                police.enabled = wasEnabled;
            }
        }

        private static void TopUpPlayerNeeds()
        {
            PlayerNeedsController needs = PlayerNeedsController.Instance;
            if (needs != null)
            {
                needs.SetHealth(100f);
                needs.SetEnergy(100f);
                needs.SetHunger(100f);
            }
        }

        public static void PrepareCleanFreeRoam(PlayerModeController mode, InputHub hub, ThirdPersonCameraRig camRig)
        {
            if (hub != null) hub.ClearAllTouchInputs();

            DismissAllOverlays();

            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
            {
                MainMenuController.Instance.ResumeOrEnterWorld();
            }
            if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen)
                PhonePanelController.Instance.Close();
            if (PremiumStorePanel.Instance != null && PremiumStorePanel.Instance.IsOpen)
                PremiumStorePanel.Instance.Close();
            if (OpenWorldSandboxHubPanel.Instance != null && OpenWorldSandboxHubPanel.Instance.IsOpen)
                OpenWorldSandboxHubPanel.Instance.Close();
            if (ShopMenuPanel.Instance != null && ShopMenuPanel.Instance.IsOpen)
                ShopMenuPanel.Instance.Close();
            if (FastTravelChoiceModal.IsOpen)
                FastTravelChoiceModal.CloseIfOpen();
            if (StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen)
                StreetGigPanel.Instance.QuitIfOpen();

            MissionManager.Instance?.CancelActiveMission(notifyToast: false);

            if (mode != null && mode.CurrentMode != ControlMode.OnFoot)
            {
                mode.SetOnFootMode(snapCamera: true);
            }
            if (camRig != null)
            {
                camRig.ExternalCameraControl = false;
            }
        }

        public static void DismissAllOverlays()
        {
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.hasSeenStoryIntro = true;
            }
            if (WhatsNewOverlay.IsShowing) WhatsNewOverlay.Hide();
            if (AppUpdateOverlay.IsShowing) AppUpdateOverlay.Hide();
            if (StoryIntroOverlay.IsShowing) StoryIntroOverlay.DismissIfShowing();
            if (CloudBackupOverlay.Instance != null && CloudBackupOverlay.Instance.IsOpen)
                CloudBackupOverlay.Instance.Close();
            if (FastTravelChoiceModal.IsOpen) FastTravelChoiceModal.CloseIfOpen();
        }

        public static void PinAtmosphere(float hour, NeighborhoodWeatherState weather, float wetness01)
        {
            DayNightCycle dnc = DayNightCycle.Instance;
            if (dnc != null)
            {
                dnc.PreviewArrival(false);
                dnc.SetTimeOfDay(hour);
            }
            NeighborhoodWeatherSystem nws = NeighborhoodWeatherSystem.Instance;
            if (nws != null)
            {
                nws.SetWeatherImmediate(weather, wetness01);
            }
        }

        private static IEnumerator WaitUnscaled(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private static Vector3 SampleGround(Vector3 p)
        {
            if (Physics.Raycast(new Vector3(p.x, 80f, p.z), Vector3.down, out RaycastHit hit, 100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y >= -0.5f && hit.point.y < 14f)
                {
                    p.y = hit.point.y + 0.12f;
                }
            }
            return p;
        }

        private static IEnumerator RunIdle(
            float durationSec,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            Vector3 spot = SampleGround(IdleFixedSpot);
            mode.FootController.TeleportTo(spot, IdleFixedRot);
            camRig?.SnapBehindTargetImmediate();
            hub.ClearAllTouchInputs();
            yield return WaitUnscaled(WarmupSeconds);
            camRig?.SnapBehindTargetImmediate();

            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(durationSec);

            float startTime = Time.realtimeSinceStartup;
            float nextPin = 15f;
            float elapsed = 0f;

            while (elapsed < durationSec)
            {
                yield return null;
                elapsed = Time.realtimeSinceStartup - startTime;
                recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, 0, gfx);
                if (elapsed >= nextPin)
                {
                    nextPin += 15f;
                    PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f);
                }
            }

            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, elapsed, IdleActions, gfx);
        }

        private static IEnumerator RunWalkRoute(
            float durationSec,
            Vector3[] waypoints,
            string[] actionLabels,
            float pinHour,
            NeighborhoodWeatherState pinWeather,
            float pinWetness,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            Vector3 startPos = SampleGround(waypoints[0]);
            Vector3 initDir = waypoints.Length > 1 ? (waypoints[1] - waypoints[0]) : Vector3.forward;
            initDir.y = 0f;
            Quaternion startRot = initDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(initDir.normalized, Vector3.up) : Quaternion.identity;

            mode.FootController.TeleportTo(startPos, startRot);
            camRig?.SnapBehindTargetImmediate();
            hub.ClearAllTouchInputs();
            yield return WaitUnscaled(WarmupSeconds);
            camRig?.SnapBehindTargetImmediate();

            result.WaypointsTotal = waypoints.Length;
            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(durationSec);

            int wpIdx = waypoints.Length > 1 ? 1 : 0;
            int unstuckActionId = actionLabels.Length - 1;
            Vector3 progressAnchor = mode.ActiveWorldPosition;
            float progressTimer = 0f;
            float unstuckUntil = -1f;
            float unstuckSide = 1f;
            float startTime = Time.realtimeSinceStartup;
            float nextPin = 15f;
            float elapsed = 0f;

            while (elapsed < durationSec)
            {
                Vector3 pos = mode.ActiveWorldPosition;
                Vector3 target = waypoints[wpIdx];
                Vector3 delta = target - pos;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist <= 3.5f)
                {
                    result.WaypointsReached++;
                    wpIdx = (wpIdx + 1) % waypoints.Length;
                    progressAnchor = pos;
                    progressTimer = 0f;
                    unstuckUntil = -1f;
                }
                else
                {
                    Vector3 flatMoved = pos - progressAnchor;
                    flatMoved.y = 0f;
                    if (flatMoved.sqrMagnitude >= 0.75f * 0.75f)
                    {
                        progressAnchor = pos;
                        progressTimer = 0f;
                    }
                    else
                    {
                        progressTimer += Time.unscaledDeltaTime;
                        if (progressTimer >= 4.5f && unstuckUntil < elapsed)
                        {
                            unstuckUntil = elapsed + 1.4f;
                            unstuckSide = -unstuckSide;
                            hub.TriggerTouchJump();
                        }
                        if (progressTimer >= 10.0f)
                        {
                            result.Valid = false;
                            result.InvalidReason = "walk_stuck_at_waypoint_" + wpIdx;
                            break;
                        }
                    }

                    Vector3 dir = delta / Mathf.Max(0.001f, dist);
                    if (elapsed < unstuckUntil)
                    {
                        Vector3 side = new Vector3(-dir.z, 0f, dir.x) * unstuckSide;
                        dir = (dir * 0.4f + side * 0.9f).normalized;
                    }

                    Vector3 fwd = camRig != null ? camRig.FlatForward : Vector3.forward;
                    Vector3 right = camRig != null ? camRig.FlatRight : Vector3.right;
                    Vector2 move = new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, fwd));
                    if (move.sqrMagnitude > 1f) move.Normalize();
                    hub.SetTouchMove(move);
                    hub.SetTouchSprint(true);

                    float camYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                    float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    float yawErr = Mathf.DeltaAngle(camYaw, wantYaw);
                    if (Mathf.Abs(yawErr) > 6f)
                    {
                        hub.AddTouchLookDelta(new Vector2(Mathf.Clamp(yawErr * 1.5f, -40f, 40f), 0f));
                    }
                }

                int actionId = elapsed < unstuckUntil ? unstuckActionId : (wpIdx % (actionLabels.Length - 1));
                yield return null;
                elapsed = Time.realtimeSinceStartup - startTime;
                recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, actionId, gfx);

                if (elapsed >= nextPin)
                {
                    nextPin += 15f;
                    KeepPoliceSuppressed();
                    PinAtmosphere(pinHour, pinWeather, pinWetness);
                }
            }

            hub.ClearAllTouchInputs();
            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, elapsed, actionLabels, gfx);
        }

        private static IEnumerator RunDrive(
            float durationSec,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            SedanVehicleController car = mode.PlayerSedan;
            if (car == null)
            {
                car = UnityEngine.Object.FindAnyObjectByType<SedanVehicleController>();
            }
            if (car == null)
            {
                result.Valid = false;
                result.InvalidReason = "no_drivable_vehicle";
                yield break;
            }

            car.SetFuel(1f);
            Vector3 startPos = DriveStartPos;
            Quaternion startRot = DriveStartRot;
            car.TeleportAndReset(startPos, startRot);
            mode.FootController.TeleportTo(startPos + Vector3.right * 2.5f, startRot);
            yield return WaitUnscaled(0.3f);

            mode.TryEnterVehicle(car, snapCamera: true);
            camRig?.SnapBehindTargetImmediate();
            yield return WaitUnscaled(WarmupSeconds);
            camRig?.SnapBehindTargetImmediate();
            KeepPoliceSuppressed();

            if (!mode.IsDriving || mode.CurrentVehicle == null)
            {
                result.Valid = false;
                result.InvalidReason = "failed_to_enter_vehicle";
                yield break;
            }

            car = mode.CurrentVehicle;
            car.SetFuel(1f);

            result.WaypointsTotal = DriveRoute.Length;
            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(durationSec);

            int wpIdx = 0;
            int recoverActionId = DriveActions.Length - 1;
            Vector3 progressAnchor = car.transform.position;
            float progressTimer = 0f;
            float recoverUntil = -1f;
            float startTime = Time.realtimeSinceStartup;
            float nextPin = 20f;
            float elapsed = 0f;

            while (elapsed < durationSec)
            {
                if (!mode.IsDriving || mode.CurrentVehicle == null)
                {
                    result.Valid = false;
                    result.InvalidReason = "exited_vehicle_unexpectedly";
                    break;
                }

                Vector3 pos = car.transform.position;
                Vector3 target = DriveRoute[wpIdx];
                Vector3 delta = target - pos;
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist <= 10.5f)
                {
                    result.WaypointsReached++;
                    wpIdx = (wpIdx + 1) % DriveRoute.Length;
                    progressAnchor = pos;
                    progressTimer = 0f;
                    recoverUntil = -1f;
                    car.SetFuel(1f);
                }
                else
                {
                    Vector3 flatMoved = pos - progressAnchor;
                    flatMoved.y = 0f;
                    if (flatMoved.sqrMagnitude >= 1.5f * 1.5f)
                    {
                        progressAnchor = pos;
                        progressTimer = 0f;
                    }
                    else
                    {
                        progressTimer += Time.unscaledDeltaTime;
                        if (progressTimer >= 5.0f && recoverUntil < elapsed)
                        {
                            recoverUntil = elapsed + 1.8f;
                        }
                        if (progressTimer >= 12.0f)
                        {
                            result.Valid = false;
                            result.InvalidReason = "drive_stuck_at_waypoint_" + wpIdx;
                            break;
                        }
                    }

                    if (elapsed < recoverUntil)
                    {
                        hub.SetTouchGas(false);
                        hub.SetTouchBrake(true);
                        hub.SetTouchSteerLeft(true);
                        hub.SetTouchSteerRight(false);
                    }
                    else
                    {
                        float wantYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                        float ang = Mathf.DeltaAngle(car.transform.eulerAngles.y, wantYaw);
                        float absAng = Mathf.Abs(ang);
                        float topKmh = absAng > 32f ? 28f : (absAng > 14f ? 48f : 72f);

                        hub.SetTouchSteerLeft(ang < -4f);
                        hub.SetTouchSteerRight(ang > 4f);
                        bool tooFast = car.SpeedKmh > topKmh + 8f;
                        hub.SetTouchGas(!tooFast && car.SpeedKmh < topKmh);
                        hub.SetTouchBrake(tooFast);
                    }
                }

                int actionId = elapsed < recoverUntil ? recoverActionId : (wpIdx % (DriveActions.Length - 1));
                yield return null;
                elapsed = Time.realtimeSinceStartup - startTime;
                recorder.RecordFrame(elapsed, car.transform.position, actionId, gfx);

                if (elapsed >= nextPin)
                {
                    nextPin += 20f;
                    car.SetFuel(1f);
                    KeepPoliceSuppressed();
                    PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f);
                }
            }

            hub.ClearDrivingTouchInputs();
            hub.ClearAllTouchInputs();
            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, elapsed, DriveActions, gfx);

            if (mode.IsDriving)
            {
                mode.TryExitVehicle();
                yield return WaitUnscaled(0.8f);
            }
        }

        private static IEnumerator RunViews(
            float secondsPerView,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                result.Valid = false;
                result.InvalidReason = "no_main_camera";
                yield break;
            }

            Vector3 savedCamPos = cam.transform.position;
            Quaternion savedCamRot = cam.transform.rotation;
            float savedFov = cam.fieldOfView;
            if (camRig != null) camRig.ExternalCameraControl = true;

            // Fixed start pose & camera direction + 3s warmup before recording
            ViewPoint firstView = ReferenceViews[0];
            Vector3 firstLookFlat = firstView.Look - firstView.Stand;
            firstLookFlat.y = 0f;
            Quaternion firstStandRot = firstLookFlat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(firstLookFlat.normalized, Vector3.up) : Quaternion.identity;
            mode.FootController.TeleportTo(SampleGround(firstView.Stand), firstStandRot);
            float initWarmupEnd = Time.realtimeSinceStartup + WarmupSeconds;
            while (Time.realtimeSinceStartup < initWarmupEnd)
            {
                cam.transform.position = firstView.Eye;
                cam.transform.LookAt(firstView.Look);
                cam.fieldOfView = firstView.Fov;
                yield return null;
            }

            float totalMeasureSec = ReferenceViews.Length * secondsPerView;
            result.WaypointsTotal = ReferenceViews.Length;
            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(totalMeasureSec);

            float measuredElapsed = 0f;
            for (int i = 0; i < ReferenceViews.Length; i++)
            {
                ViewPoint v = ReferenceViews[i];
                Vector3 lookFlat = v.Look - v.Stand;
                lookFlat.y = 0f;
                Quaternion standRot = lookFlat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookFlat.normalized, Vector3.up) : Quaternion.identity;
                mode.FootController.TeleportTo(SampleGround(v.Stand), standRot);
                PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f);

                cam.transform.position = v.Eye;
                cam.transform.LookAt(v.Look);
                cam.fieldOfView = v.Fov;

                // Settle streaming/probes for 1.0s before recording frames for this viewpoint
                float settleEnd = Time.realtimeSinceStartup + 1.0f;
                while (Time.realtimeSinceStartup < settleEnd)
                {
                    cam.transform.position = v.Eye;
                    cam.transform.LookAt(v.Look);
                    yield return null;
                }

                float viewStart = Time.realtimeSinceStartup;
                float viewElapsed = 0f;
                while (viewElapsed < secondsPerView)
                {
                    cam.transform.position = v.Eye;
                    cam.transform.LookAt(v.Look);
                    yield return null;
                    float dt = Time.unscaledDeltaTime;
                    viewElapsed = Time.realtimeSinceStartup - viewStart;
                    measuredElapsed += dt;
                    recorder.RecordFrame(measuredElapsed, v.Stand, i, gfx);
                }
                result.WaypointsReached++;
            }

            cam.transform.SetPositionAndRotation(savedCamPos, savedCamRot);
            cam.fieldOfView = savedFov;
            if (camRig != null)
            {
                camRig.ExternalCameraControl = false;
                camRig.SnapBehindTargetImmediate();
            }

            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, measuredElapsed, GetViewActionLabels(), gfx);
        }

        private static IEnumerator RunSport(
            float secondsPerArena,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            LiveFootballMatch football = UnityEngine.Object.FindAnyObjectByType<LiveFootballMatch>();
            TacticalArenaMatch tactical = UnityEngine.Object.FindAnyObjectByType<TacticalArenaMatch>();
            if (football == null && tactical == null)
            {
                result.Valid = false;
                result.InvalidReason = "no_sport_arenas_found";
                yield break;
            }

            mode.FootController.TeleportTo(SampleGround(new Vector3(14f, 0.2f, -20f)), Quaternion.Euler(0f, 180f, 0f));
            camRig?.SnapBehindTargetImmediate();
            hub.ClearAllTouchInputs();
            yield return WaitUnscaled(WarmupSeconds);

            float totalSec = (football != null ? secondsPerArena : 0f) + (tactical != null ? secondsPerArena : 0f);
            result.WaypointsTotal = (football != null ? 1 : 0) + (tactical != null ? 1 : 0);
            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(totalSec);

            float measuredElapsed = 0f;

            // Phase 1: Football (LiveFootballMatch)
            if (football != null)
            {
                mode.StartArenaSport(football);
                yield return WaitUnscaled(1.5f);
                if (mode.CurrentMode != ControlMode.ArenaSport)
                {
                    result.Valid = false;
                    result.InvalidReason = "football_failed_to_start";
                }
                else
                {
                    float phaseStart = Time.realtimeSinceStartup;
                    float nextAction = 0f;
                    int dirStep = 0;
                    while (Time.realtimeSinceStartup - phaseStart < secondsPerArena)
                    {
                        float t = Time.realtimeSinceStartup - phaseStart;
                        if (t >= nextAction)
                        {
                            nextAction = t + 1.8f;
                            dirStep = (dirStep + 1) % 4;
                            Vector2 mv = dirStep == 0 ? new Vector2(0.3f, 1f) :
                                         dirStep == 1 ? new Vector2(1f, 0.2f) :
                                         dirStep == 2 ? new Vector2(-0.3f, -1f) :
                                                        new Vector2(-1f, 0.2f);
                            hub.SetTouchMove(mv.normalized);
                            hub.SetTouchSprint(true);
                            hub.TriggerTouchAttack();
                        }
                        yield return null;
                        measuredElapsed += Time.unscaledDeltaTime;
                        recorder.RecordFrame(measuredElapsed, mode.ActiveWorldPosition, 0, gfx);
                    }
                    hub.ClearAllTouchInputs();
                    result.WaypointsReached++;
                }
                mode.SetOnFootMode(snapCamera: true);
                yield return WaitUnscaled(1.0f);
            }
            else
            {
                result.Valid = false;
                result.InvalidReason = "football_arena_missing";
            }

            // Phase 2: Tactical Arena 4v4 (TacticalArenaMatch)
            if (tactical != null)
            {
                mode.StartArenaSport(tactical);
                yield return WaitUnscaled(1.5f);
                if (mode.CurrentMode != ControlMode.ArenaSport)
                {
                    result.Valid = false;
                    result.InvalidReason = string.IsNullOrEmpty(result.InvalidReason)
                        ? "tactical_arena_failed_to_start"
                        : result.InvalidReason + ";tactical_arena_failed_to_start";
                }
                else
                {
                    float phaseStart = Time.realtimeSinceStartup;
                    float nextAction = 0f;
                    int step = 0;
                    while (Time.realtimeSinceStartup - phaseStart < secondsPerArena)
                    {
                        float t = Time.realtimeSinceStartup - phaseStart;
                        if (t >= nextAction)
                        {
                            nextAction = t + 1.6f;
                            step = (step + 1) % 4;
                            Vector2 mv = step == 0 ? Vector2.up :
                                         step == 1 ? Vector2.right :
                                         step == 2 ? Vector2.left :
                                                     new Vector2(0.5f, 0.8f).normalized;
                            hub.SetTouchMove(mv);
                            hub.SetTouchSprint(step % 2 == 0);
                            hub.SetTouchAttackHeld(step == 0 || step == 2);
                        }
                        hub.AddTouchLookDelta(new Vector2(step % 2 == 0 ? 12f : -12f, 0f));
                        yield return null;
                        measuredElapsed += Time.unscaledDeltaTime;
                        recorder.RecordFrame(measuredElapsed, mode.ActiveWorldPosition, 1, gfx);
                    }
                    hub.ClearAllTouchInputs();
                    result.WaypointsReached++;
                }
                mode.SetOnFootMode(snapCamera: true);
                yield return WaitUnscaled(1.0f);
            }
            else
            {
                result.Valid = false;
                result.InvalidReason = string.IsNullOrEmpty(result.InvalidReason)
                    ? "tactical_arena_missing"
                    : result.InvalidReason + ";tactical_arena_missing";
            }

            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, measuredElapsed, SportActions, gfx);
        }

        private static IEnumerator RunUi(
            float durationSec,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            CloseAllUiPanels();
            mode.FootController.TeleportTo(SampleGround(UiFixedSpot), UiFixedRot);
            camRig?.SnapBehindTargetImmediate();
            hub.ClearAllTouchInputs();
            yield return WaitUnscaled(WarmupSeconds);
            camRig?.SnapBehindTargetImmediate();

            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(durationSec);

            float startTime = Time.realtimeSinceStartup;
            float elapsed = 0f;
            float nextStepAt = 0f;
            int stepIdx = 0;
            int currentAction = 0;

            while (elapsed < durationSec)
            {
                if (elapsed >= nextStepAt)
                {
                    nextStepAt = elapsed + 2.0f;
                    int phase = stepIdx % 12;
                    stepIdx++;
                    currentAction = phase;

                    switch (phase)
                    {
                        case 0: // Close everything -> free HUD
                            CloseAllUiPanels();
                            break;
                        case 1: // Phone Map
                            CloseAllUiPanels();
                            if (PhonePanelController.Instance != null)
                            {
                                PhonePanelController.Instance.Open();
                                PhonePanelController.Instance.SelectTab(0);
                            }
                            break;
                        case 2: // Phone Jobs
                            PhonePanelController.Instance?.SelectTab(1);
                            break;
                        case 3: // Phone Stats
                            PhonePanelController.Instance?.SelectTab(2);
                            break;
                        case 4: // Close phone, Open Pause Menu
                            PhonePanelController.Instance?.Close();
                            MainMenuController.Instance?.OpenMenu(asPauseMenu: true, instant: true);
                            break;
                        case 5: // Pause Menu -> Districts drawer
                            MainMenuController.Instance?.OpenDrawer(MenuDrawer.Districts, instant: true);
                            break;
                        case 6: // Pause Menu -> Sports drawer
                            MainMenuController.Instance?.OpenDrawer(MenuDrawer.Sports, instant: true);
                            break;
                        case 7: // Pause Menu -> Simulations drawer
                            MainMenuController.Instance?.OpenDrawer(MenuDrawer.Simulations, instant: true);
                            break;
                        case 8: // Pause Menu -> Settings drawer
                            MainMenuController.Instance?.OpenDrawer(MenuDrawer.Settings, instant: true);
                            break;
                        case 9: // Resume -> Premium Store
                            if (MainMenuController.IsMenuActive) MainMenuController.Instance?.ResumeOrEnterWorld();
                            PremiumStorePanel.OpenStore();
                            break;
                        case 10: // Sandbox Hub
                            if (PremiumStorePanel.Instance != null && PremiumStorePanel.Instance.IsOpen)
                                PremiumStorePanel.Instance.Close();
                            OpenWorldSandboxHubPanel.OpenToTab(0);
                            break;
                        case 11: // Counter Shop Menu
                            if (OpenWorldSandboxHubPanel.Instance != null && OpenWorldSandboxHubPanel.Instance.IsOpen)
                                OpenWorldSandboxHubPanel.Instance.Close();
                            if (ShopMenuPanel.Instance != null)
                                ShopMenuPanel.Instance.Open("selman_bakkal");
                            break;
                    }
                    result.WaypointsReached++;
                }

                yield return null;
                elapsed = Time.realtimeSinceStartup - startTime;
                recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, currentAction, gfx);
            }

            CloseAllUiPanels();
            result.WaypointsTotal = result.WaypointsReached;
            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, elapsed, UiActions, gfx);
        }

        private static void CloseAllUiPanels()
        {
            if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen)
                PhonePanelController.Instance.Close();
            if (PremiumStorePanel.Instance != null && PremiumStorePanel.Instance.IsOpen)
                PremiumStorePanel.Instance.Close();
            if (OpenWorldSandboxHubPanel.Instance != null && OpenWorldSandboxHubPanel.Instance.IsOpen)
                OpenWorldSandboxHubPanel.Instance.Close();
            if (ShopMenuPanel.Instance != null && ShopMenuPanel.Instance.IsOpen)
                ShopMenuPanel.Instance.Close();
            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
                MainMenuController.Instance.ResumeOrEnterWorld();
        }

        private static IEnumerator RunTeleport(
            int totalTeleports,
            float holdPerStopSec,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            mode.FootController.TeleportTo(SampleGround(IdleFixedSpot), IdleFixedRot);
            camRig?.SnapBehindTargetImmediate();
            hub.ClearAllTouchInputs();
            yield return WaitUnscaled(WarmupSeconds);

            float expectedSec = totalTeleports * holdPerStopSec;
            result.WaypointsTotal = totalTeleports;
            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(expectedSec);

            float startTime = Time.realtimeSinceStartup;
            float elapsed = 0f;
            int failedJumps = 0;

            for (int jump = 0; jump < totalTeleports; jump++)
            {
                int targetIdx = jump % TeleportTargets.Length;
                Vector3 target = TeleportTargets[targetIdx];
                bool ok = PhonePanelController.TeleportFreeFromMenu(target, (jump * 45f) % 360f);
                if (!ok)
                {
                    mode.FootController.TeleportTo(SampleGround(target), Quaternion.Euler(0f, (jump * 45f) % 360f, 0f));
                    failedJumps++;
                }
                else
                {
                    result.WaypointsReached++;
                }
                camRig?.SnapBehindTargetImmediate();

                float stopEnd = Time.realtimeSinceStartup + holdPerStopSec;
                while (Time.realtimeSinceStartup < stopEnd)
                {
                    // Gentle walk + camera look so streaming, LODs and culling update at each landing site
                    hub.SetTouchMove(new Vector2(0f, 0.5f));
                    hub.AddTouchLookDelta(new Vector2(8f, 0f));
                    yield return null;
                    elapsed = Time.realtimeSinceStartup - startTime;
                    recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, targetIdx, gfx);
                }
                hub.ClearAllTouchInputs();
                PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f);
            }

            if (failedJumps > 3)
            {
                result.Valid = false;
                result.InvalidReason = "teleport_safe_landing_failed_" + failedJumps + "_times";
            }

            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, elapsed, TeleportActions, gfx);
        }

        private static IEnumerator RunSoak(
            float durationSec,
            PlayerModeController mode,
            InputHub hub,
            GraphicsProfileManager gfx,
            ThirdPersonCameraRig camRig,
            PerfFrameRecorder recorder,
            PerfScenarioResult result)
        {
            Vector3 soakInitDir = WalkRoute.Length > 1 ? (WalkRoute[1] - WalkRoute[0]) : Vector3.forward;
            soakInitDir.y = 0f;
            Quaternion soakInitRot = soakInitDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(soakInitDir.normalized, Vector3.up) : Quaternion.identity;
            mode.FootController.TeleportTo(SampleGround(WalkRoute[0]), soakInitRot);
            camRig?.SnapBehindTargetImmediate();
            hub.ClearAllTouchInputs();
            yield return WaitUnscaled(WarmupSeconds);

            result.GraphicsStart = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsStart = PerfFrameRecorder.CaptureSceneCounts();
            recorder.BeginScenario(durationSec);

            float startTime = Time.realtimeSinceStartup;
            float elapsed = 0f;
            float nextPin = 30f;
            int cycle = 0;

            while (elapsed < durationSec)
            {
                int modePhase = cycle % 5; // 0=walk, 1=drive, 2=ui, 3=teleport, 4=idle
                cycle++;

                if (modePhase == 0) // Walk segment (~90s)
                {
                    PrepareCleanFreeRoam(mode, hub, camRig);
                    int wp = cycle % WalkRoute.Length;
                    mode.FootController.TeleportTo(SampleGround(WalkRoute[wp]), Quaternion.identity);
                    camRig?.SnapBehindTargetImmediate();
                    float segEnd = Mathf.Min(durationSec, elapsed + 90f);
                    while (elapsed < segEnd)
                    {
                        Vector3 pos = mode.ActiveWorldPosition;
                        Vector3 delta = WalkRoute[wp] - pos;
                        delta.y = 0f;
                        if (delta.magnitude <= 4f)
                        {
                            wp = (wp + 1) % WalkRoute.Length;
                            result.WaypointsReached++;
                        }
                        else
                        {
                            Vector3 dir = delta.normalized;
                            Vector3 fwd = camRig != null ? camRig.FlatForward : Vector3.forward;
                            Vector3 right = camRig != null ? camRig.FlatRight : Vector3.right;
                            hub.SetTouchMove(new Vector2(Vector3.Dot(dir, right), Vector3.Dot(dir, fwd)).normalized);
                            hub.SetTouchSprint(true);
                        }
                        yield return null;
                        elapsed = Time.realtimeSinceStartup - startTime;
                        recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, 0, gfx);
                        if (elapsed >= nextPin) { nextPin += 30f; KeepPoliceSuppressed(); PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f); }
                    }
                    hub.ClearAllTouchInputs();
                }
                else if (modePhase == 1) // Drive segment (~120s)
                {
                    PrepareCleanFreeRoam(mode, hub, camRig);
                    SedanVehicleController car = mode.PlayerSedan != null ? mode.PlayerSedan : UnityEngine.Object.FindAnyObjectByType<SedanVehicleController>();
                    if (car != null)
                    {
                        car.SetFuel(1f);
                        car.TeleportAndReset(DriveStartPos, DriveStartRot);
                        mode.FootController.TeleportTo(DriveStartPos + Vector3.right * 2.5f, DriveStartRot);
                        mode.TryEnterVehicle(car, snapCamera: true);
                        camRig?.SnapBehindTargetImmediate();
                        KeepPoliceSuppressed();
                        int wp = 0;
                        float segEnd = Mathf.Min(durationSec, elapsed + 120f);
                        while (elapsed < segEnd && mode.IsDriving && mode.CurrentVehicle != null)
                        {
                            Vector3 pos = mode.CurrentVehicle.transform.position;
                            Vector3 delta = DriveRoute[wp] - pos;
                            delta.y = 0f;
                            if (delta.magnitude <= 11f)
                            {
                                wp = (wp + 1) % DriveRoute.Length;
                                result.WaypointsReached++;
                                mode.CurrentVehicle.SetFuel(1f);
                            }
                            else
                            {
                                float wantYaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                                float ang = Mathf.DeltaAngle(mode.CurrentVehicle.transform.eulerAngles.y, wantYaw);
                                hub.SetTouchSteerLeft(ang < -4f);
                                hub.SetTouchSteerRight(ang > 4f);
                                float topKmh = Mathf.Abs(ang) > 30f ? 28f : 65f;
                                hub.SetTouchGas(mode.CurrentVehicle.SpeedKmh < topKmh);
                                hub.SetTouchBrake(mode.CurrentVehicle.SpeedKmh > topKmh + 8f);
                            }
                            yield return null;
                            elapsed = Time.realtimeSinceStartup - startTime;
                            recorder.RecordFrame(elapsed, mode.CurrentVehicle.transform.position, 1, gfx);
                            if (elapsed >= nextPin) { nextPin += 30f; KeepPoliceSuppressed(); PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f); }
                        }
                        hub.ClearDrivingTouchInputs();
                        if (mode.IsDriving) mode.TryExitVehicle();
                    }
                }
                else if (modePhase == 2) // UI segment (~30s)
                {
                    PrepareCleanFreeRoam(mode, hub, camRig);
                    float segEnd = Mathf.Min(durationSec, elapsed + 30f);
                    float nextToggle = elapsed;
                    int uiSub = 0;
                    while (elapsed < segEnd)
                    {
                        if (elapsed >= nextToggle)
                        {
                            nextToggle = elapsed + 2.5f;
                            int s = uiSub++ % 4;
                            CloseAllUiPanels();
                            if (s == 0 && PhonePanelController.Instance != null) PhonePanelController.Instance.Open();
                            else if (s == 1) MainMenuController.Instance?.OpenMenu(true, true);
                            else if (s == 2) PremiumStorePanel.OpenStore();
                        }
                        yield return null;
                        elapsed = Time.realtimeSinceStartup - startTime;
                        recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, 2, gfx);
                    }
                    CloseAllUiPanels();
                }
                else if (modePhase == 3) // Teleport burst (3 jumps ~18s)
                {
                    PrepareCleanFreeRoam(mode, hub, camRig);
                    for (int j = 0; j < 3 && elapsed < durationSec; j++)
                    {
                        int idx = (cycle * 3 + j) % TeleportTargets.Length;
                        PhonePanelController.TeleportFreeFromMenu(TeleportTargets[idx], (idx * 36f) % 360f);
                        camRig?.SnapBehindTargetImmediate();
                        result.WaypointsReached++;
                        float holdEnd = Mathf.Min(durationSec, elapsed + 6f);
                        while (elapsed < holdEnd)
                        {
                            yield return null;
                            elapsed = Time.realtimeSinceStartup - startTime;
                            recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, 3, gfx);
                        }
                    }
                }
                else // Idle segment (~30s)
                {
                    PrepareCleanFreeRoam(mode, hub, camRig);
                    mode.FootController.TeleportTo(SampleGround(new Vector3(-6f, 0.2f, 4f)), Quaternion.Euler(0f, 90f, 0f));
                    camRig?.SnapBehindTargetImmediate();
                    float segEnd = Mathf.Min(durationSec, elapsed + 30f);
                    while (elapsed < segEnd)
                    {
                        yield return null;
                        elapsed = Time.realtimeSinceStartup - startTime;
                        recorder.RecordFrame(elapsed, mode.ActiveWorldPosition, 4, gfx);
                        if (elapsed >= nextPin) { nextPin += 30f; KeepPoliceSuppressed(); PinAtmosphere(14f, NeighborhoodWeatherState.Clear, 0f); }
                    }
                }
            }

            result.WaypointsTotal = result.WaypointsReached;
            result.GraphicsEnd = PerfFrameRecorder.CaptureGraphicsSnapshot(gfx);
            result.SceneCountsEnd = PerfFrameRecorder.CaptureSceneCounts();
            recorder.PopulateResult(result, elapsed, SoakActions, gfx);
        }
    }
}
#endif
