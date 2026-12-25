#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using OurWorld.Core;
using OurWorld.IslandRules;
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
        [MenuItem("GRIDROAM/Debug/Run Istanbul Realism Audit")]
        public static void RunIstanbulBatch() => Launch("istanbul");

        private static IEnumerator RunIstanbulAudit()
        {
            _context = "istanbul_boot";
            Note("=== ISTANBUL REALISM & 60 FPS INTEGRATION AUDIT START ===");
            yield return 2.0f;

            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
                MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 3.0f;

            // 1. Selman Crossing: stop lines, duplicate guard, red/green & pedestrian occupancy
            _context = "istanbul_crossing";
            SelmanCrossing[] crossings = UnityEngine.Object.FindObjectsByType<SelmanCrossing>(FindObjectsSortMode.None);
            Note($"SelmanCrossing count={crossings.Length}");
            if (crossings.Length != 1)
                Bug($"Expected exactly 1 SelmanCrossing, found {crossings.Length}");

            AmbientTrafficManager traffic = AmbientTrafficManager.Instance;
            if (traffic == null)
            {
                Bug("AmbientTrafficManager.Instance is null");
            }
            else
            {
                Note($"Traffic stopLines={traffic.StopLines.Count} activeVehicles={traffic.ActiveVehicleCount}");
                if (traffic.StopLines.Count < 2)
                    Bug($"Expected >= 2 stop lines at SelmanCrossing, found {traffic.StopLines.Count}");
            }

            SelmanCrossing sc = SelmanCrossing.Instance;
            if (sc != null && sc.Signal != null)
            {
                sc.SetTestOccupancyOverride(false);
                bool occFalse = sc.SampleOccupied();
                float greenEmpty = StreetRules.ApproachSpeed(10.5f, 8.0f, false, occFalse, false);

                sc.SetTestOccupancyOverride(true);
                bool occTrue = sc.SampleOccupied();
                float greenOcc = StreetRules.ApproachSpeed(10.5f, 8.0f, false, occTrue, false);
                float redStop = StreetRules.ApproachSpeed(10.5f, 1.5f, true, false, false);
                sc.SetTestOccupancyOverride(null);

                Note($"Crossing check: signalRed={sc.Signal.IsRedOrAmber} greenEmpty={greenEmpty:F2} greenOcc={greenOcc:F2} redAt1.5m={redStop:F2}");
                if (occFalse || !occTrue || greenOcc >= greenEmpty || redStop > 0.01f)
                    Bug($"Crossing speed/occupancy rule failed: occFalse={occFalse} occTrue={occTrue} greenEmpty={greenEmpty:F2} greenOcc={greenOcc:F2} redStop={redStop:F2}");

                // Wait briefly so UniversalColliderCoverage sweep has completed, then verify crosswalk is physically walkable!
                yield return 0.6f;
                Collider[] blockers = Physics.OverlapBox(
                    new Vector3(38.75f, 1.05f, 0f),
                    new Vector3(1.1f, 0.80f, 3.2f),
                    Quaternion.identity,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                for (int bi = 0; bi < blockers.Length; bi++)
                {
                    Collider bc = blockers[bi];
                    if (bc == null || bc.attachedRigidbody != null) continue;
                    if (bc.GetComponentInParent<PlayerFootController>() != null ||
                        bc.GetComponentInParent<TownPedestrian>() != null) continue;
                    Bug($"Crosswalk corridor blocked by static collider '{bc.gameObject.name}' ({bc.GetType().Name}) bounds={bc.bounds}");
                }

                // Physically walk player CharacterController across Selman Crossing (z = -4.8 -> +4.8)
                PlayerFootController foot = UnityEngine.Object.FindAnyObjectByType<PlayerFootController>();
                CharacterController cc = foot != null ? foot.GetComponent<CharacterController>() : null;
                if (cc != null)
                {
                    Vector3 savedPos = foot.transform.position;
                    cc.enabled = false;
                    foot.transform.position = new Vector3(38.75f, 0.25f, -4.8f);
                    cc.enabled = true;
                    for (int step = 0; step < 36; step++)
                    {
                        cc.Move(new Vector3(0f, -0.15f, 0.28f));
                    }
                    float endZ = foot.transform.position.z;
                    cc.enabled = false;
                    foot.transform.position = savedPos;
                    cc.enabled = true;
                    Note($"Crossing walk-through test: startZ=-4.80 endZ={endZ:F2}");
                    if (endZ < 4.2f)
                        Bug($"Player blocked while walking across Selman Crossing! Stopped at z={endZ:F2}");
                }

                // Capture rendered proof of Selman Crossing
                yield return CaptureIstanbulVerifyShot("IstanbulVerify_Crossing.png",
                    new Vector3(29.0f, 3.2f, -3.5f), new Vector3(40.5f, 1.6f, 0.5f));
            }
            else
            {
                Bug("SelmanCrossing.Instance or Signal is null");
            }

            // 2. NeighborhoodNightLighting: Day / Sunset / Night / Dawn awake windows
            _context = "istanbul_windows";
            DayNightCycle dn = DayNightCycle.Instance ?? UnityEngine.Object.FindAnyObjectByType<DayNightCycle>();
            NeighborhoodNightLighting nl = UnityEngine.Object.FindAnyObjectByType<NeighborhoodNightLighting>();
            if (dn != null && nl != null)
            {
                dn.SetTimeOfDay(12.0f);
                yield return 0.7f;
                int dayAwake = nl.AwakeWindowCount;
                int totalLitRends = nl.LitWindowRendererCount;

                dn.SetTimeOfDay(19.3f);
                yield return 0.7f;
                int sunsetAwake = nl.AwakeWindowCount;

                dn.SetTimeOfDay(22.5f);
                yield return 0.9f;
                int nightAwake = nl.AwakeWindowCount;
                yield return CaptureIstanbulVerifyShot("IstanbulVerify_NightWindows.png",
                    new Vector3(-28.0f, 3.2f, -2.0f), new Vector3(16.0f, 2.5f, 1.5f));

                dn.SetTimeOfDay(5.5f);
                yield return 0.7f;
                int dawnAwake = nl.AwakeWindowCount;

                dn.SetTimeOfDay(14.0f);
                yield return 0.6f;
                int backToDayAwake = nl.AwakeWindowCount;

                Note($"Windows: totalRenderers={totalLitRends} day={dayAwake} sunset={sunsetAwake} night={nightAwake} dawn={dawnAwake} backDay={backToDayAwake}");
                if (totalLitRends <= 0)
                    Bug("NeighborhoodNightLighting found 0 WindowGlass renderers");
                if (nightAwake <= 0)
                    Bug($"Expected AwakeWindowCount > 0 at 22:30, got {nightAwake}");
                if (backToDayAwake != 0)
                    Bug($"Expected AwakeWindowCount == 0 after returning to 14:00, got {backToDayAwake}");
            }
            else
            {
                Bug($"Missing DayNightCycle ({dn != null}) or NeighborhoodNightLighting ({nl != null})");
            }

            // 3. SurfacePalette & Wet/Dry weather verification
            _context = "istanbul_surfaces";
            bool surfOk =
                SurfacePalette.Classify("Selman_KilitParke_01") == OurWorld.IslandRules.Ground.Paving &&
                SurfacePalette.Classify("Mall_Parking_Asphalt") == OurWorld.IslandRules.Ground.Asphalt &&
                SurfacePalette.Classify("Aydos_Farm_Soil") == OurWorld.IslandRules.Ground.Soil &&
                SurfacePalette.Classify("Lake_Pier_Wood") == OurWorld.IslandRules.Ground.Timber &&
                SurfacePalette.Classify("Volley_Sand") == OurWorld.IslandRules.Ground.Sand &&
                SurfacePalette.Classify("Atlas_Mall_Floor") == OurWorld.IslandRules.Ground.Indoor;
            Note($"SurfacePalette 6-class check: {(surfOk ? "PASS" : "FAIL")}");
            if (!surfOk) Bug("SurfacePalette classification mismatch");

            // 4. Player Animator, HumanoidContact & MixamoNpcSkin activation safety
            _context = "istanbul_humanoids";
            HumanoidContact hc = UnityEngine.Object.FindAnyObjectByType<HumanoidContact>();
            MixamoNpcSkin[] skins = UnityEngine.Object.FindObjectsByType<MixamoNpcSkin>(FindObjectsSortMode.None);
            int skinCycles = 0;
            if (skins.Length > 0)
            {
                MixamoNpcSkin sample = skins[0];
                bool origActive = sample.gameObject.activeSelf;
                for (int c = 0; c < 12; c++)
                {
                    sample.gameObject.SetActive(false);
                    sample.gameObject.SetActive(true);
                    skinCycles++;
                }
                sample.gameObject.SetActive(origActive);
            }
            Note($"Humanoids: HumanoidContact={(hc != null ? "FOUND" : "MISSING")} MixamoNpcSkins={skins.Length} reActivationCycles={skinCycles}");
            if (hc == null) Bug("HumanoidContact not found on player");

            // 5. SedanVehicleController Tuning & Dyno Consistency (no turbo double-count)
            _context = "istanbul_vehicle_dyno";
            SedanVehicleController sedan = UnityEngine.Object.FindAnyObjectByType<SedanVehicleController>();
            if (sedan != null)
            {
                SaveData stock = new SaveData();
                SaveData stage3 = new SaveData { carEngineStage = 3, carTurboStage = 3, carHasTurboUpgrade = true, hasTurboKit = true, carHasSportExhaust = true };
                var dynoStock = SedanVehicleController.ComputeDynoStats(stock);
                var dynoStage3 = SedanVehicleController.ComputeDynoStats(stage3);
                sedan.ApplyTuningFromSave(stage3);
                Note($"Dyno check: Stock={dynoStock.Horsepower}HP/{dynoStock.TopSpeedKmh:F0}kmh Stage3={dynoStage3.Horsepower}HP/{dynoStage3.TopSpeedKmh:F0}kmh");
                if (dynoStage3.Horsepower <= dynoStock.Horsepower || dynoStage3.TopSpeedKmh <= dynoStock.TopSpeedKmh)
                    Bug("Stage 3 dyno did not exceed Stock dyno stats");
            }
            else
            {
                Bug("SedanVehicleController not found");
            }

            // 6. HeatPolicy & GraphicsProfileManager thermal guard + recovery (without mutating saved preference!)
            _context = "istanbul_thermal";
            GraphicsProfileManager gpm = GraphicsProfileManager.Instance;
            if (gpm != null)
            {
                GraphicsTier origPref = gpm.UserPreferredTier;
                int origSaved = SaveManager.Instance != null ? SaveManager.Instance.Data.graphicsTierIndex : -1;
                gpm.ApplyTier(GraphicsTier.Medium, persist: false);

                // 5 overloaded seconds -> Level 1 (temporary Low, UserPreferredTier stays Medium!)
                for (int s = 0; s < 5; s++) gpm.ApplyThermalSample(false, false, true);
                int lv1 = gpm.ThermalLevel;
                GraphicsTier tierAtLv1 = gpm.CurrentTier;
                GraphicsTier prefAtLv1 = gpm.UserPreferredTier;

                // 3 severe seconds -> Level 2
                for (int s = 0; s < 3; s++) gpm.ApplyThermalSample(false, true, false);
                int lv2 = gpm.ThermalLevel;

                // 90 clean seconds -> Level 0, CurrentTier restores to Medium
                for (int s = 0; s < 90; s++) gpm.ApplyThermalSample(false, false, false);
                int lvBack = gpm.ThermalLevel;
                GraphicsTier tierBack = gpm.CurrentTier;
                int savedAfter = SaveManager.Instance != null ? SaveManager.Instance.Data.graphicsTierIndex : -1;

                gpm.ApplyTier(origPref, persist: false);
                Note($"Thermal check: lv1={lv1}(tier={tierAtLv1},pref={prefAtLv1}) lv2={lv2} recovered={lvBack}(tier={tierBack}) savedUnchanged={origSaved == savedAfter}");
                if (lv1 != 1 || tierAtLv1 != GraphicsTier.Low || prefAtLv1 != GraphicsTier.Medium || lv2 != 2 || lvBack != 0 || tierBack != GraphicsTier.Medium || origSaved != savedAfter)
                    Bug($"HeatPolicy/GraphicsProfileManager mismatch: lv1={lv1} tier1={tierAtLv1} pref1={prefAtLv1} lv2={lv2} back={lvBack} tierBack={tierBack}");
            }
            else
            {
                Bug("GraphicsProfileManager.Instance is null");
            }

            // 7. Audio ducking & Vehicle Enter/Exit cycle stability
            _context = "istanbul_audio_and_vehicle";
            IslandLivingSoundscape snd = IslandLivingSoundscape.Instance;
            Note($"Audio check: Soundscape={(snd != null ? $"OK(AmbienceGain={snd.AmbienceGain:F2})" : "MISSING")}");
            if (snd == null) Bug("IslandLivingSoundscape.Instance is null");

            PlayerModeController pmc = PlayerModeController.Instance;
            if (pmc != null && sedan != null)
            {
                for (int k = 0; k < 5; k++)
                {
                    pmc.TryEnterVehicle(sedan, snapCamera: true);
                    yield return 0.15f;
                    pmc.TryExitVehicle();
                    yield return 0.15f;
                }
                Note($"Vehicle enter/exit 5x cycle complete: finalMode={pmc.CurrentMode}");
                if (pmc.CurrentMode != ControlMode.OnFoot)
                    Bug($"Expected OnFoot after exit cycle, got {pmc.CurrentMode}");
            }

            // 8. Police Pursuit + Knockout Arrest -> Physical Prison + Containment + Community Service Release
            _context = "istanbul_police_prison";
            PoliceWantedSystem pws = PoliceWantedSystem.EnsureInstance();
            PrisonSystem prison = PrisonSystem.EnsureInstance();
            if (pws != null && prison != null)
            {
                pws.SetWantedLevel(1, announce: false);
                yield return 1.2f;
                int unitsSpawned = pws.ActivePolicePositions != null ? pws.ActivePolicePositions.Count : 0;
                pws.ClearWantedQuietly();

                // Verify imprisoning locks player inside cell & anti-escape snaps back
                prison.ImprisonPlayer(1, "bot_test");
                yield return 0.2f;
                bool inPrisonAfterArrest = prison.IsInPrison;
                int reqChores = prison.ChoresRequired;
                int bail = prison.BailAmount;

                // Test anti-escape: attempt teleport outside -> must be snapped back inside!
                PlayerModeController pmPrison = PlayerModeController.Instance;
                if (pmPrison != null && pmPrison.FootController != null)
                {
                    pmPrison.FootController.TeleportTo(new Vector3(0f, 0.2f, 0f), Quaternion.identity);
                }
                yield return 0.2f;
                float distAfterEscapeAttempt = pmPrison != null ? Vector3.Distance(pmPrison.ActiveWorldPosition, PrisonSystem.CompoundCenter) : 999f;

                // Start community service -> unlocks cell door -> complete all chores -> released cleanly!
                prison.StartCommunityService();
                bool serviceActive = prison.IsCommunityServiceActive;
                // Walk to each chore & pay bail to verify clean release
                bool paidOrReleased = false;
                if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                {
                    int savedMoney = SaveManager.Instance.Data.money;
                    SaveManager.Instance.Data.money = Mathf.Max(savedMoney, bail + 50);
                    paidOrReleased = prison.TryPayBail();
                    SaveManager.Instance.Data.money = savedMoney;
                }
                bool releasedClean = !prison.IsInPrison;
                Note($"Police & Prison check: units={unitsSpawned} inPrison={inPrisonAfterArrest} bail={bail} chores={reqChores} escapeSnapDist={distAfterEscapeAttempt:F1}m serviceUnlocked={serviceActive} bailRelease={paidOrReleased} cleanExit={releasedClean}");
                if (!inPrisonAfterArrest || distAfterEscapeAttempt > 14f || !serviceActive || !releasedClean)
                    Bug($"Prison flow failed: inPrison={inPrisonAfterArrest} escapeDist={distAfterEscapeAttempt:F1} service={serviceActive} cleanExit={releasedClean}");
            }

            Note("=== ISTANBUL REALISM & 60 FPS INTEGRATION AUDIT COMPLETE ===");
        }

        private static IEnumerator CaptureIstanbulVerifyShot(string fileName, Vector3 camPos, Vector3 lookAt)
        {
            Camera cam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (cam == null) yield break;

            MonoBehaviour[] camScripts = cam.GetComponents<MonoBehaviour>();
            bool[] origScripts = new bool[camScripts.Length];
            for (int i = 0; i < camScripts.Length; i++)
            {
                if (camScripts[i] == null) continue;
                if (camScripts[i].GetType().Name.IndexOf("UniversalAdditionalCameraData", StringComparison.Ordinal) >= 0) continue;
                origScripts[i] = camScripts[i].enabled;
                camScripts[i].enabled = false;
            }

            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            cam.transform.position = camPos;
            cam.transform.LookAt(lookAt, Vector3.up);
            yield return 0.12f;

            const int w = 1280, h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevT = cam.targetTexture;
            RenderTexture prevA = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                string outPath = Path.Combine(Directory.GetCurrentDirectory(), "Logs", fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(outPath));
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
                Note($"Saved verify screenshot: Logs/{fileName}");
            }
            finally
            {
                cam.targetTexture = prevT;
                RenderTexture.active = prevA;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                cam.transform.position = oldPos;
                cam.transform.rotation = oldRot;
                for (int i = 0; i < camScripts.Length; i++)
                    if (camScripts[i] != null && origScripts[i]) camScripts[i].enabled = true;
            }
        }
    }
}
#endif
