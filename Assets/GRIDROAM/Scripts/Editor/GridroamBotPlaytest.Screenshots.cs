#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [MenuItem("OurWorld/Store/Capture Fresh PlayMode Raw Screenshots (All 1920x1080)", priority = 29)]
        public static void RunScreenshotsMenu() => Launch("screenshots");

        private static string RawScreenshotDir =>
            Path.Combine(Directory.GetCurrentDirectory(), "release", "store_screenshots", "raw");

        private static IEnumerator CaptureStoreScreenshots()
        {
            _context = "screenshots_boot";
            Directory.CreateDirectory(RawScreenshotDir);
            Note("Starting fresh PlayMode store screenshot capture (1920x1080)...");

            yield return 2.0f;

            // 1. Capture Main Menu Hub while menu is live
            _context = "shot_menu_hub";
            yield return CaptureCameraShot("live_menu_hub.png", null, null, 56f, hideOverlayCanvas: false);

            // 2. Dismiss main menu and enter live world
            _context = "screenshots_enter_world";
            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
                MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 3.0f;

            DayNightCycle dayNight = UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
            if (dayNight != null) dayNight.SetTimeOfDay(16.5f); // Rich golden-hour Istanbul sunlight!
            yield return 0.8f;

            // 3. Tune the player's sedan with Car Modification 2.0 (Metallic Crimson Red + Cyan Underglow + Carbon Aero + Stance)
            SedanVehicleController sedan = UnityEngine.Object.FindAnyObjectByType<SedanVehicleController>();
            if (sedan != null)
            {
                SaveData showcaseTuning = new SaveData
                {
                    carPaintIndex = 1, // Glossy Metallic Crimson Red (pops brilliantly against sunlit Istanbul!)
                    carPaintFinish = 2, // Metallic
                    carRimIndex = 2, // Gold alloys
                    carHasSpoiler = true,
                    carNeonColorIndex = 1, // Cyan Neon Underglow
                    carWindowTintLevel = 2, // Dark Tint
                    carSuspensionDrop = 2, // Stance (-8cm)
                    carHasAeroKit = true,
                    carHasSportExhaust = true,
                    carEngineStage = 3,
                    carTurboStage = 3,
                    carBrakeStage = 2,
                    carSuspensionStage = 2,
                    carNitroStage = 2
                };
                sedan.ApplyTuningFromSave(showcaseTuning);

                // Place sedan cleanly in the center of sunlit Selman Sokağı heading East
                Rigidbody rb = sedan.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                sedan.transform.position = new Vector3(-20.0f, 0.22f, 0.2f);
                sedan.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            yield return 0.5f;

            // 4. Hero Driving Shots: dramatic 3/4 FRONT-SIDE hero view + sunlit Selman Sokağı vista!
            yield return CaptureCameraShot("shot2_selman_driving.png",
                new Vector3(-13.8f, 1.85f, -3.4f),
                new Vector3(-21.2f, 1.05f, 0.4f), 46f, hideOverlayCanvas: true);

            yield return CaptureCameraShot("live_driving_mobile.png",
                new Vector3(-14.6f, 1.45f, -2.9f),
                new Vector3(-20.6f, 0.90f, 0.3f), 48f, hideOverlayCanvas: true);

            yield return CaptureCameraShot("live_selman_day.png",
                new Vector3(-31.0f, 3.0f, -2.2f),
                new Vector3(16.0f, 1.9f, 0.8f), 54f, hideOverlayCanvas: true);

            // 4b. Newly upgraded 5-story Hamidiye Atlas AVM (oak louvers, 4-facade mullions, glowing vitrines, plane trees!)
            Vector3 mallC = KuzeyPlazaMallBuilder.MallCenter;
            yield return CaptureCameraShot("live_atlas_avm.png",
                mallC + new Vector3(26.0f, 6.2f, -31.0f),
                mallC + new Vector3(-2.0f, 6.8f, -2.0f), 48f, hideOverlayCanvas: true);

            // 5. Landmarks (Fatih Clock Tower, Hz. Osman Camii, Avenues)
            yield return CaptureCameraShot("shot1_fatih_saat_kulesi.png",
                new Vector3(-66.0f, 3.2f, -3.2f),
                new Vector3(-22.0f, 2.2f, 1.4f), 56f, hideOverlayCanvas: true);

            yield return CaptureCameraShot("shot3_hz_osman_camii.png",
                new Vector3(68.0f, 6.2f, -15.0f),
                new Vector3(82.0f, 6.6f, -43.5f), 52f, hideOverlayCanvas: true);

            yield return CaptureCameraShot("shot4_petrol_aziziye_avenues.png",
                new Vector3(-26.0f, 9.2f, -24.0f),
                new Vector3(-14.0f, 1.2f, -44.0f), 54f, hideOverlayCanvas: true);

            // 6. Sports Courts (Football 3v3, Tennis 1v1, Basketball 2v2, Volleyball 2v2, 50m Swim)
            Vector3 footballPos = new Vector3(-14.0f, 0.1f, -44.0f);
            yield return CaptureCameraShot("shot5_street_football_life.png",
                footballPos + new Vector3(-14.0f, 7.5f, 14.0f),
                footballPos + new Vector3(2.0f, 1.0f, -2.0f), 54f, hideOverlayCanvas: true);

            yield return CaptureCameraShot("live_football_3v3.png",
                footballPos + new Vector3(-11.5f, 5.2f, 11.0f),
                footballPos + new Vector3(2.5f, 1.1f, -1.5f), 52f, hideOverlayCanvas: true);

            TennisCourt tennis = UnityEngine.Object.FindAnyObjectByType<TennisCourt>();
            Vector3 tennisPos = tennis != null ? tennis.transform.position : new Vector3(-42.0f, 0.1f, -44.0f);
            yield return CaptureCameraShot("live_tennis_1v1.png",
                tennisPos + new Vector3(-10.0f, 5.5f, 12.0f),
                tennisPos + new Vector3(0.5f, 1.0f, 0f), 52f, hideOverlayCanvas: true);

            Vector3 bballPos = new Vector3(41.0f, 0.1f, -44.0f);
            yield return CaptureCameraShot("live_basketball_2v2.png",
                bballPos + new Vector3(-10.5f, 4.8f, 10.5f),
                bballPos + new Vector3(1.5f, 1.8f, -1.5f), 54f, hideOverlayCanvas: true);

            Vector3 vballPos = new Vector3(59.0f, 0.1f, -44.0f);
            yield return CaptureCameraShot("live_volleyball_2v2.png",
                vballPos + new Vector3(-9.5f, 4.6f, 10.5f),
                vballPos + new Vector3(1.0f, 1.5f, -1.0f), 54f, hideOverlayCanvas: true);

            // Bright midday sun for crystal-clear sports, swimming pool, farm & lake water reflections!
            if (dayNight != null) dayNight.SetTimeOfDay(12.2f);
            yield return 0.5f;

            Vector3 poolPos = new Vector3(16.0f, 0.5f, -40.0f);
            yield return CaptureCameraShot("live_swim_50m.png",
                poolPos + new Vector3(0.5f, 4.8f, -12.8f),
                poolPos + new Vector3(0.0f, 0.9f, 1.5f), 52f, hideOverlayCanvas: true);

            // 7. Aydos Farm 2.0 (crop beds, red barn, windmill, real pine trees & animals)
            FarmPlotInteractable farmPlot = UnityEngine.Object.FindAnyObjectByType<FarmPlotInteractable>();
            FarmMachineStation farmMachine = UnityEngine.Object.FindAnyObjectByType<FarmMachineStation>();
            Vector3 farmCenter = farmPlot != null
                ? farmPlot.transform.position
                : (farmMachine != null ? farmMachine.transform.position : new Vector3(135.0f, 0.5f, 55.0f));
            yield return CaptureCameraShot("live_aydos_farm.png",
                farmCenter + new Vector3(-12.5f, 6.2f, -12.0f),
                farmCenter + new Vector3(5.0f, 1.4f, 5.0f), 52f, hideOverlayCanvas: true);

            // 8. Newly Upgraded Sultanbeyli Lake (normal-mapped deep teal water, mossy rocks, plank pier, real trees!)
            GameObject pierObj = GameObject.Find("Sultanbeyli_FishingPierSpot");
            Vector3 lakeAnchor = pierObj != null ? pierObj.transform.position : new Vector3(-186.0f, 0.5f, 0.0f);
            yield return CaptureCameraShot("live_lake_swans.png",
                lakeAnchor + new Vector3(13.5f, 4.2f, -9.5f),
                lakeAnchor + new Vector3(-12.0f, 0.5f, 2.5f), 52f, hideOverlayCanvas: true);

            // 9. Aydos Shooting Range (from behind the firing bench looking downrange toward the targets)
            Vector3 rangePos = ShootingRangeInstaller.RangeCenter;
            yield return CaptureCameraShot("live_shooting_range.png",
                rangePos + new Vector3(0.0f, 2.35f, 3.8f),
                rangePos + new Vector3(0.0f, 1.5f, -16.0f), 56f, hideOverlayCanvas: true);

            // 10. Voiced Living Neighbors & Missions
            Transform npcTarget = FindBestNpcTransform();
            Vector3 npcPos = npcTarget != null ? npcTarget.position : new Vector3(-6.0f, 0.0f, 3.5f);
            yield return CaptureCameraShot("live_npc_mission.png",
                npcPos + new Vector3(-4.2f, 2.0f, -4.5f),
                npcPos + new Vector3(0.5f, 1.35f, 0.5f), 50f, hideOverlayCanvas: true);

            yield return CaptureCameraShot("live_npc_neighbors.png",
                npcPos + new Vector3(5.5f, 2.6f, -5.8f),
                npcPos + new Vector3(-1.5f, 1.3f, 0.8f), 52f, hideOverlayCanvas: true);

            // 11. NEW ISTANBUL SIDE EXPANSION SHOTS (Bosphorus Bridge, Galata Tower, Sultanahmet Mosque & Maiden's Tower!)
            // Teleport player to each district first & wait 0.9s so all distance-culled chunks, landmarks, shops & citizens activate!
            PlayerModeController pmIst = PlayerModeController.Instance;
            if (dayNight != null) dayNight.SetTimeOfDay(16.8f); // Golden-hour Bosphorus light!
            yield return 0.4f;

            // 11a. 15 Temmuz Şehitler (Bosphorus) Bridge + Shimmering Bosphorus + Şehir Hatları Ferry
            if (pmIst != null && pmIst.FootController != null)
                pmIst.FootController.TeleportTo(new Vector3(-565f, 0.25f, -45f), Quaternion.identity);
            yield return 1.0f;
            yield return CaptureCameraShot("live_bosphorus_bridge.png",
                new Vector3(-562f, 21.5f, -64f),
                new Vector3(-665f, 13.5f, 2f), 54f, hideOverlayCanvas: true);

            // 11b. Maiden's Tower (Kız Kulesi) + Üsküdar Waterfront + Wavy Bosphorus
            if (pmIst != null && pmIst.FootController != null)
                pmIst.FootController.TeleportTo(new Vector3(-558f, 0.25f, -155f), Quaternion.identity);
            yield return 1.0f;
            yield return CaptureCameraShot("live_uskudar_maidens_tower.png",
                new Vector3(-558f, 10.5f, -132f),
                new Vector3(-625f, 7.2f, -170f), 50f, hideOverlayCanvas: true);

            // 11c. Galata Tower + Nostalgic Red İstiklal Tramway + Beyoğlu Living Streets
            if (pmIst != null && pmIst.FootController != null)
                pmIst.FootController.TeleportTo(new Vector3(-835f, 0.25f, 165f), Quaternion.identity);
            yield return 1.0f;
            yield return CaptureCameraShot("live_galata_istiklal.png",
                new Vector3(-818f, 13.5f, 146f),
                new Vector3(-855f, 15.5f, 195f), 52f, hideOverlayCanvas: true);

            // 11d. Sultanahmet Blue Mosque (6 Minarets) + Fountain Plaza
            if (pmIst != null && pmIst.FootController != null)
                pmIst.FootController.TeleportTo(new Vector3(-825f, 0.25f, -165f), Quaternion.identity);
            yield return 1.0f;
            yield return CaptureCameraShot("live_sultanahmet_mosque.png",
                new Vector3(-810f, 13.8f, -144f),
                new Vector3(-858f, 11.8f, -198f), 52f, hideOverlayCanvas: true);

            // 11e. Night Bosphorus Bridge Lights + Neon Istanbul Night
            if (dayNight != null) dayNight.SetTimeOfDay(21.5f);
            if (pmIst != null && pmIst.FootController != null)
                pmIst.FootController.TeleportTo(new Vector3(-565f, 0.25f, -45f), Quaternion.identity);
            yield return 1.1f;
            yield return CaptureCameraShot("live_bosphorus_night.png",
                new Vector3(-562f, 20.5f, -62f),
                new Vector3(-665f, 13.0f, 2f), 54f, hideOverlayCanvas: true);

            // Return to Selman Sokağı for night street shots
            if (pmIst != null && pmIst.FootController != null)
                pmIst.FootController.TeleportTo(new Vector3(-26f, 0.25f, 4f), Quaternion.identity);
            yield return 1.0f;

            yield return CaptureCameraShot("shot6_night_istanbul_lights.png",
                new Vector3(-29.2f, 3.1f, -1.6f),
                new Vector3(16.0f, 1.8f, 0.8f), 56f, hideOverlayCanvas: true);

            yield return CaptureCameraShot("live_selman_night.png",
                new Vector3(-26.5f, 2.3f, -2.0f),
                new Vector3(12.0f, 1.5f, 0.5f), 54f, hideOverlayCanvas: true);

            // Restore daytime
            if (dayNight != null) dayNight.SetTimeOfDay(14.0f);
            Note("Finished capturing all fresh 1920x1080 PlayMode raw store screenshots!");
        }

        private static Transform FindBestNpcTransform()
        {
            MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                MonoBehaviour mb = all[i];
                if (mb == null || !mb.gameObject.activeInHierarchy) continue;
                string tn = mb.GetType().Name;
                if (tn.IndexOf("LivingNpc", StringComparison.OrdinalIgnoreCase) >= 0
                    || tn.IndexOf("NpcDialogue", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Vector3 p = mb.transform.position;
                    if (Mathf.Abs(p.x) < 60f && Mathf.Abs(p.z) < 25f)
                        return mb.transform;
                }
            }
            return null;
        }

        private static IEnumerator CaptureCameraShot(
            string fileName,
            Vector3? camPos,
            Vector3? lookAt,
            float fov,
            bool hideOverlayCanvas)
        {
            _context = "capture_" + fileName;
            Camera cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null)
            {
                Note("WARN: Camera not found for " + fileName);
                yield break;
            }

            // Temporarily disable camera follow scripts while positioning custom store camera
            MonoBehaviour[] camScripts = cam.GetComponents<MonoBehaviour>();
            bool[] origScripts = new bool[camScripts.Length];
            if (camPos.HasValue)
            {
                for (int i = 0; i < camScripts.Length; i++)
                {
                    if (camScripts[i] == null) continue;
                    string n = camScripts[i].GetType().Name;
                    if (n.IndexOf("UniversalAdditionalCameraData", StringComparison.Ordinal) >= 0) continue;
                    origScripts[i] = camScripts[i].enabled;
                    camScripts[i].enabled = false;
                }
            }

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            bool[] origCanvases = new bool[canvases.Length];
            if (hideOverlayCanvas)
            {
                for (int i = 0; i < canvases.Length; i++)
                {
                    origCanvases[i] = canvases[i] != null && canvases[i].enabled;
                    if (canvases[i] != null && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                        canvases[i].enabled = false;
                }
            }

            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFov = cam.fieldOfView;

            if (camPos.HasValue && lookAt.HasValue)
            {
                cam.transform.position = camPos.Value;
                cam.transform.LookAt(lookAt.Value, Vector3.up);
                cam.fieldOfView = fov;
            }

            yield return 0.15f;

            const int width = 1920;
            const int height = 1080;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                string outPath = Path.Combine(RawScreenshotDir, fileName);
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
                Note($"Saved fresh 1920x1080 raw shot: {fileName}");
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.Destroy(rt);

                if (camPos.HasValue)
                {
                    cam.transform.position = oldPos;
                    cam.transform.rotation = oldRot;
                    cam.fieldOfView = oldFov;
                    for (int i = 0; i < camScripts.Length; i++)
                    {
                        if (camScripts[i] != null && origScripts[i])
                            camScripts[i].enabled = true;
                    }
                }
                if (hideOverlayCanvas)
                {
                    for (int i = 0; i < canvases.Length; i++)
                    {
                        if (canvases[i] != null)
                            canvases[i].enabled = origCanvases[i];
                    }
                }
            }
        }
    }
}
#endif
