#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using OurWorld.Core;
using OurWorld.Diving;
using OurWorld.Fishing;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [Serializable]
        private sealed class DivingQaReport
        {
            public string tag;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string physicalPhoneStatus = "Pending_No_Connected_Device_iPhone11_Unavailable_Adb_Absent";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> consoleErrors = new List<string>();

            // 1. Bathymetry & real depth measurements
            public float measuredShallowFloorY;
            public float measuredMidSlopeFloorY;
            public float measuredWreckPocketFloorY;
            public float measuredDeepChannelFloorY;
            public float measuredDepthRangeM;
            public float measuredFloorColliderHitY;
            public bool underwaterFloorCollisionPassed;

            // 2. Entry, controls, buoyancy, current, air, torch & safe return
            public bool shoreEntryPassed;
            public bool boatEntryPassed;
            public bool touchDownIncreasedDepth;
            public bool touchUpDecreasedDepth;
            public float depthAfterTouchDownM;
            public float depthAfterTouchUpM;
            public bool airDepletionPassed;
            public float airBeforeDeplete;
            public float airAfterDeplete;
            public bool airRecoveryPassed;
            public bool torchTogglePassed;
            public bool safeSurfaceReturnPassed;
            public float measuredCurrentSpeedMps;

            // 3. Marine life & movement/reaction
            public int bosphorusFishCount;
            public int bosphorusBenthicCount;
            public int fishMovedCount;
            public bool fishReactedToPlayer;
            public int divingLod3Count;

            // 4. Discovery mission & collectibles
            public bool discoveryMissionPassed;
            public bool wreckDiscovered;
            public bool itemCollected;
            public int moneyDelta;

            // 5. Boat & fishing regression + rendering sanity
            public bool boatNavigationRegressionPassed;
            public bool fishingSpotRegressionPassed;
            public int pinkOrBrokenMaterials;
            public int invalidLodGroups;
        }

        private static IEnumerator Play_divingqa()
        {
            _context = "dive_boot";
            string tag = Arg("-diveTag", "before");
            string outJson = Arg("-diveOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", $"diving_qa_{tag}.json"));
            string shotsDir = Arg("-diveShotsDir", "");

            var report = new DivingQaReport
            {
                tag = tag,
                timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };

            var capturedErrors = new List<string>();
            Application.LogCallback cb = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    string combined = (msg ?? "") + "\n" + (stack ?? "");
                    if (combined.Contains("QuickSearch") || combined.Contains("SearchDatabase") || (msg ?? "").StartsWith("[Bot]", StringComparison.Ordinal))
                        return;
                    string firstLine = (msg ?? "").Split('\n')[0];
                    string firstFrame = (stack ?? "").Split('\n').FirstOrDefault(l => l.Contains("OurWorld") || l.Contains("Assets/")) ?? "";
                    string entry = $"[{_context}] {type}: {firstLine} | {firstFrame.Trim()}";
                    if (capturedErrors.Count < 60 && !capturedErrors.Contains(entry))
                        capturedErrors.Add(entry);
                }
            };
            Application.logMessageReceived += cb;

            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return Tur2WaitSim(1.0f);
            StoryIntroOverlay.DismissIfShowing();
            yield return CloseEverything();
            StoryIntroOverlay.DismissIfShowing();
            yield return Tur2WaitSim(1.0f);

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null) { gpm.ApplyTier(GraphicsTier.High, false); report.graphicsTier = "High"; }
            else report.graphicsTier = QualitySettings.names[QualitySettings.GetQualityLevel()];

            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            yield return Tur2WaitSim(0.5f);

            // Give diver full scuba gear during test so deep pocket/channel checks never stall on Lv1 breath hold
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.scubaTankLevel = Mathf.Max(SaveManager.Instance.Data.scubaTankLevel, 3);
                SaveManager.Instance.AddMoney(500);
            }

            // =========================================================================
            // 1. MEASURE REAL BOSPHORUS BATHYMETRY (SHALLOW -> MID -> POCKET -> DEEP)
            // =========================================================================
            _context = "dive_bathymetry";
            float SampleFloor(float x, float z)
            {
                if (WaterZone.TrySampleWater(new Vector3(x, -0.5f, z), out _, out float fl))
                    return fl;
                return -2.3f;
            }
            report.measuredShallowFloorY = SampleFloor(-580f, -148f);
            report.measuredMidSlopeFloorY = SampleFloor(-595f, -148f);
            report.measuredWreckPocketFloorY = SampleFloor(-604f, -148f);
            report.measuredDeepChannelFloorY = SampleFloor(-660f, -45f);
            report.measuredDepthRangeM = Mathf.Abs(report.measuredShallowFloorY - report.measuredDeepChannelFloorY);

            // Check real Physics.Raycast down to sculpted seabed collider in the deep channel
            if (Physics.Raycast(new Vector3(-660f, -0.2f, -45f), Vector3.down, out RaycastHit bedHit, 30f, ~0, QueryTriggerInteraction.Ignore))
                report.measuredFloorColliderHitY = bedHit.point.y;
            else
                report.measuredFloorColliderHitY = -999f;

            // =========================================================================
            // 2. SHORE ENTRY INTO BOSPHORUS WATER & DIVE START
            // =========================================================================
            _context = "dive_shore_entry";
            var dive = DiveSystem.Instance;
            Mode.FootController.TeleportTo(new Vector3(-581.5f, -0.85f, -148f), Quaternion.Euler(0f, -90f, 0f));
            yield return Tur2WaitSim(0.75f);
            bool atSurf = dive != null && dive.AtSurface;
            if (dive != null) dive.RequestDive();
            yield return Tur2WaitSim(1.2f);
            report.shoreEntryPassed = atSurf && dive != null && dive.IsDiving;

            // =========================================================================
            // 3. CAPTURE MATCHED DAY & NIGHT GAMEPLAY SHOTS (58° FOV)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "dive_shots";
                Directory.CreateDirectory(shotsDir);
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                // Shot 1: Üsküdar Shore & Bosphorus Dive Entry Overlook (surface, Day 14:00)
                if (dive != null && dive.IsDiving) dive.LeaveWater();
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-571f, 0.2f, -148f)), Quaternion.Euler(0f, -90f, 0f));
                yield return Tur2WaitSim(0.55f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_bosphorus_shore_entry_day",
                    new Vector3(-569.5f, 3.0f, -143.5f), new Vector3(-612f, 0.4f, -158f), 58f, 14f, csv);

                // Re-enter dive in Bosphorus shallows (clear of moored trawler at -584,-148) so DiveReef/DiveView/DiveLife are live!
                Mode.FootController.TeleportTo(new Vector3(-589f, -0.85f, -138f), Quaternion.Euler(0f, -120f, 0f));
                yield return Tur2WaitSim(0.6f);
                dive?.RequestDive();
                yield return Tur2WaitSim(1.5f);

                // Shot 2: Bosphorus Coastal Shallow Shelf (Day 14:00, clear foreground framing rocks, kelp, pearl & Istavrit)
                float shFloorAtCam = SampleFloor(-585.8f, -138.2f);
                float shCamY = Mathf.Clamp(shFloorAtCam + 1.85f, -3.5f, -0.65f);
                float shLookY = Mathf.Clamp(SampleFloor(-591.5f, -145.5f) + 0.55f, -5.0f, -1.5f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_bosphorus_shallow_day",
                    new Vector3(-585.8f, shCamY, -138.2f), new Vector3(-591.5f, shLookY, -145.5f), 58f, 14f, csv);

                // Shot 3: Kız Kulesi Sunken Taka Discovery Pocket (Day 14:00, diver swimming off-center beside Taka, chest & Lufer)
                float wkFloor = report.measuredWreckPocketFloorY;
                float wkPlayerY = Mathf.Clamp(wkFloor + 1.6f, -12f, -1.4f);
                Mode.FootController.TeleportTo(new Vector3(-601.6f, wkPlayerY, -143.6f), Quaternion.Euler(0f, -155f, 0f));
                yield return Tur2WaitSim(1.6f);
                float wkCamFloor = SampleFloor(-597.8f, -142.8f);
                float wkCamY = Mathf.Clamp(Mathf.Max(wkCamFloor + 2.0f, wkFloor + 2.8f), -11f, -1.0f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_bosphorus_wreck_pocket_day",
                    new Vector3(-597.8f, wkCamY, -142.8f), new Vector3(-604.2f, wkFloor + 0.85f, -148.2f), 58f, 14f, csv);

                // Shot 4: Deep Bosphorus Central Channel (Day 14:00, -13.8m pocket with chest, amphora, basalt rim & Palamut/Kalkan)
                float dpFloor = report.measuredDeepChannelFloorY;
                float dpPlayerY = Mathf.Clamp(dpFloor + 1.8f, -13.5f, -1.4f);
                Mode.FootController.TeleportTo(new Vector3(-657.2f, dpPlayerY, -47.2f), Quaternion.Euler(0f, -45f, 0f));
                yield return Tur2WaitSim(1.6f);
                float dpCamFloor = SampleFloor(-655.6f, -41.6f);
                float dpCamY = Mathf.Clamp(Mathf.Max(dpCamFloor + 2.0f, dpFloor + 2.4f), -12.5f, -1.0f);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_bosphorus_deep_channel_day",
                    new Vector3(-655.6f, dpCamY, -41.6f), new Vector3(-661.2f, dpFloor + 0.7f, -45.8f), 58f, 14f, csv);

                // Shot 5: Sunken Taka Discovery Pocket at Night (22:00) with Underwater Torch ON!
                Mode.FootController.TeleportTo(new Vector3(-601.6f, wkPlayerY, -143.6f), Quaternion.Euler(0f, -155f, 0f));
                if (dive != null && !dive.View.Torch) dive.View.ToggleTorch();
                yield return Tur2WaitSim(0.9f);
                yield return Tur2CaptureGameplayShot(shotsDir, "05_bosphorus_wreck_night_torch",
                    new Vector3(-597.8f, wkCamY, -142.8f), new Vector3(-604.2f, wkFloor + 0.85f, -148.2f), 58f, 22f, csv);

                // Restore daylight & torch off
                DayNightCycle.Instance?.SetTimeOfDay(14f);
                if (dive != null && dive.View.Torch) dive.View.ToggleTorch();
                File.WriteAllText(Path.Combine(shotsDir, $"render_metrics_{tag}_desktop_m5.csv"), csv.ToString());
            }

            // =========================================================================
            // 4. TOUCH CONTROLS (UP / DOWN), TORCH, CURRENT, AIR & SAFE SURFACE RETURN
            // =========================================================================
            _context = "dive_mechanics";
            if (dive != null)
            {
                if (!dive.IsDiving)
                {
                    Mode.FootController.TeleportTo(new Vector3(-602f, -3.0f, -148f), Quaternion.Euler(0f, -90f, 0f));
                    yield return Tur2WaitSim(0.5f);
                    dive.RequestDive();
                    yield return Tur2WaitSim(1.0f);
                }

                // Torch toggle test
                bool t0 = dive.View.Torch;
                dive.View.ToggleTorch();
                bool t1 = dive.View.Torch;
                dive.View.ToggleTorch();
                report.torchTogglePassed = (t1 != t0) && (dive.View.Torch == t0);

                // Check current speed via reflection if BosphorusBathymetry exists
                var bathType = typeof(DiveSystem).Assembly.GetType("OurWorld.Diving.BosphorusBathymetry");
                if (bathType != null)
                {
                    var curMethod = bathType.GetMethod("CurrentAt", BindingFlags.Public | BindingFlags.Static);
                    if (curMethod != null)
                    {
                        Vector3 cur = (Vector3)curMethod.Invoke(null, new object[] { new Vector3(-660f, -5f, -45f) });
                        report.measuredCurrentSpeedMps = cur.magnitude;
                    }
                }

                // Touch Hold Down & Up via DiveHud.SetTouchHold if present
                var setTouch = typeof(DiveHud).GetMethod("SetTouchHold", BindingFlags.Public | BindingFlags.Instance);
                Mode.FootController.TeleportTo(new Vector3(-658f, Mathf.Clamp(report.measuredDeepChannelFloorY + 5.5f, -8f, -1.6f), -45f), Quaternion.identity);
                yield return Tur2WaitSim(0.4f);
                float d0 = dive.Depth;
                if (setTouch != null)
                {
                    setTouch.Invoke(dive.Hud, new object[] { false, true });
                    yield return Tur2WaitSim(1.4f);
                    setTouch.Invoke(dive.Hud, new object[] { false, false });
                    report.depthAfterTouchDownM = dive.Depth;
                    report.touchDownIncreasedDepth = report.depthAfterTouchDownM > d0 + 0.6f;

                    float d1 = dive.Depth;
                    setTouch.Invoke(dive.Hud, new object[] { true, false });
                    yield return Tur2WaitSim(1.4f);
                    setTouch.Invoke(dive.Hud, new object[] { false, false });
                    report.depthAfterTouchUpM = dive.Depth;
                    report.touchUpDecreasedDepth = !dive.IsDiving || report.depthAfterTouchUpM < d1 - 0.6f;
                }

                // Floor collision test: push diver downward near seabed
                if (!dive.IsDiving)
                {
                    Mode.FootController.TeleportTo(new Vector3(-658f, -1.0f, -45f), Quaternion.identity);
                    yield return Tur2WaitSim(0.4f);
                    dive.RequestDive();
                    yield return Tur2WaitSim(1.0f);
                }
                float targetBed = report.measuredDeepChannelFloorY;
                Mode.FootController.TeleportTo(new Vector3(-658f, targetBed + 1.0f, -45f), Quaternion.identity);
                if (setTouch != null) setTouch.Invoke(dive.Hud, new object[] { false, true });
                yield return Tur2WaitSim(1.5f);
                if (setTouch != null) setTouch.Invoke(dive.Hud, new object[] { false, false });
                float yAfterPush = Mode.FootController.transform.position.y;
                report.underwaterFloorCollisionPassed = yAfterPush >= targetBed - 0.55f && yAfterPush <= targetBed + 3.0f;

                // Air depletion check (ensure diver is actively underwater)
                if (!dive.IsDiving)
                {
                    Mode.FootController.TeleportTo(new Vector3(-658f, -1.0f, -45f), Quaternion.identity);
                    yield return Tur2WaitSim(0.4f);
                    dive.RequestDive();
                    yield return Tur2WaitSim(1.0f);
                }
                dive.SetAir01(0.8f);
                report.airBeforeDeplete = dive.Air;
                yield return Tur2WaitSim(1.5f);
                report.airAfterDeplete = dive.Air;
                report.airDepletionPassed = report.airAfterDeplete < report.airBeforeDeplete - 0.5f;

                // Fish visibility, movement & player reaction check in the Bosphorus!
                _context = "dive_marine_life";
                Mode.FootController.TeleportTo(new Vector3(-602f, Mathf.Clamp(report.measuredWreckPocketFloorY + 2.2f, -8f, -1.8f), -148f), Quaternion.Euler(0f, -90f, 0f));
                yield return Tur2WaitSim(1.4f);
                var bosphFish = new List<Transform>();
                int benthic = 0;
                foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (tr == null) continue;
                    string n = tr.name;
                    if (n.StartsWith("BosphFish_", StringComparison.Ordinal) || n.StartsWith("FishVisual", StringComparison.Ordinal))
                        bosphFish.Add(tr);
                    else if (n.StartsWith("BosphBenthic_", StringComparison.Ordinal))
                        benthic++;
                }
                report.bosphorusFishCount = bosphFish.Count + (dive.Life != null ? dive.Life.Fish.Count : 0);
                report.bosphorusBenthicCount = benthic;

                var startPos = bosphFish.Select(t => t != null ? t.position : Vector3.zero).ToArray();
                yield return Tur2WaitSim(1.2f);
                int moved = 0;
                for (int i = 0; i < bosphFish.Count; i++)
                    if (bosphFish[i] != null && Vector3.Distance(bosphFish[i].position, startPos[i]) > 0.15f)
                        moved++;
                report.fishMovedCount = moved;

                // Check reaction: move close to nearest fish and see if it accelerates / turns away
                Transform nearestFish = bosphFish.OrderBy(t => t != null ? (t.position - dive.Centre).sqrMagnitude : 99999f).FirstOrDefault();
                if (nearestFish != null)
                {
                    Vector3 f0 = nearestFish.position;
                    Mode.FootController.TeleportTo(f0 + new Vector3(1.2f, -0.3f, 0f), Quaternion.identity);
                    yield return Tur2WaitSim(0.9f);
                    report.fishReactedToPlayer = Vector3.Distance(nearestFish.position, f0) > 0.65f;
                }

                // =========================================================================
                // 5. FIRST DISCOVERY MISSION (SUNKEN TAKA + COLLECT + SAFE SURFACE)
                // =========================================================================
                _context = "dive_mission";
                int moneyStart = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                Mode.FootController.TeleportTo(new Vector3(-604f, Mathf.Clamp(report.measuredWreckPocketFloorY + 1.2f, -8.5f, -1.6f), -148f), Quaternion.identity);
                yield return Tur2WaitSim(0.9f);
                // Find closest uncollected Bosphorus dive item near (-604, -148)
                DiveReef.Item targetItem = DiveReef.Instance?.Items
                    .Where(it => it != null && !it.Taken && it.Tr != null && Vector2.Distance(new Vector2(it.Tr.position.x, it.Tr.position.z), new Vector2(-604f, -148f)) < 25f)
                    .OrderBy(it => (it.Tr.position - dive.Centre).sqrMagnitude)
                    .FirstOrDefault();
                if (targetItem != null)
                {
                    Mode.FootController.TeleportTo(targetItem.Tr.position + new Vector3(0.7f, -0.2f, 0f), Quaternion.identity);
                    yield return Tur2WaitSim(0.6f);
                    dive.Collect();
                    yield return Tur2WaitSim(0.5f);
                    report.itemCollected = targetItem.Taken;
                }

                // Safe surface return test on critical air!
                dive.SetAir01(0.02f);
                yield return Tur2WaitSim(3.0f);
                report.safeSurfaceReturnPassed = !dive.IsDiving || dive.Depth < 2.2f;
                if (dive.IsDiving) dive.LeaveWater();
                float airBeforeRecover = dive.Air;
                yield return Tur2WaitSim(1.2f);
                report.airRecoveryPassed = dive.Air > airBeforeRecover + 2.0f || dive.Air01 > 0.5f;
                report.moneyDelta = (SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0) - moneyStart;

                if (SaveManager.Instance?.Data?.diving != null)
                {
                    var dSave = SaveManager.Instance.Data.diving;
                    report.wreckDiscovered = dSave.wrecks.Contains("bosphorus_taka") || dSave.wreckFound;
                    var fMission = typeof(DivingSave).GetField("bosphorusMissionDone");
                    report.discoveryMissionPassed = fMission != null && (bool)fMission.GetValue(dSave);
                }
            }

            // =========================================================================
            // 6. BOAT ENTRY & BOAT/FISHING REGRESSION CHECKS
            // =========================================================================
            _context = "dive_boat_and_fishing_regression";
            var naval = NavalFleetManager.Instance;
            if (naval != null)
            {
                var vesselsField = typeof(NavalFleetManager).GetField("_vessels", BindingFlags.NonPublic | BindingFlags.Instance);
                var listObj = vesselsField?.GetValue(naval) as System.Collections.IList;
                if (listObj != null && listObj.Count > 0)
                {
                    // Pick first Bosphorus vessel
                    object chosen = null;
                    foreach (var v in listObj)
                    {
                        var rootProp = v.GetType().GetField("Root");
                        var tr = rootProp?.GetValue(v) as Transform;
                        if (tr != null && WestShoreIslandExpansion.InStrait(tr.position.x, tr.position.z))
                        { chosen = v; break; }
                    }
                    if (chosen != null)
                    {
                        var boardM = typeof(NavalFleetManager).GetMethod("BoardVessel");
                        bool boarded = (bool)boardM.Invoke(naval, new[] { chosen });
                        yield return Tur2WaitSim(0.6f);
                        report.boatNavigationRegressionPassed = boarded && naval.IsPiloting;
                        naval.DropAnchorAndSwim();
                        yield return Tur2WaitSim(0.9f);
                        bool surfAfterJump = dive != null && dive.AtSurface;
                        dive?.RequestDive();
                        yield return Tur2WaitSim(1.0f);
                        report.boatEntryPassed = surfAfterJump && dive != null && dive.IsDiving;
                        if (dive != null && dive.IsDiving) dive.LeaveWater();
                    }
                }
            }

            // Fishing spot & catalog regression check
            var loc = FishingCatalog.Location("ocean_pier_east");
            report.fishingSpotRegressionPassed = loc != null && FishingEnvironment.Sample(loc).TempAt(4f) > 2f;

            // =========================================================================
            // 7. RENDERING & LOD SANITY AUDIT
            // =========================================================================
            _context = "dive_audit";
            int pink = 0, badLod = 0, diveLod3 = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) { pink++; continue; }
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == null || mats[i].shader == null || !mats[i].shader.isSupported || mats[i].shader.name.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0)
                        pink++;
            }
            foreach (var lg in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (lg == null) continue;
                var lods = lg.GetLODs();
                if (lg.gameObject.activeInHierarchy && (lods.Length == 0 || !lods.Any(l => l.renderers != null && l.renderers.Any(rr => rr != null)) || float.IsNaN(lg.size) || lg.size <= 0.0001f))
                    badLod++;
                if (lods.Length >= 3 && (lg.name.StartsWith("Bosph", StringComparison.Ordinal) || lg.name.StartsWith("Sea_", StringComparison.Ordinal)))
                    diveLod3++;
            }
            report.pinkOrBrokenMaterials = pink;
            report.invalidLodGroups = badLod;
            report.divingLod3Count = diveLod3;
            report.consoleErrors = capturedErrors;

            if (capturedErrors.Count > 0) report.failureReasons.Add($"Console errors: {capturedErrors.Count}");
            if (pink > 0) report.failureReasons.Add($"Pink/broken materials: {pink}");
            if (badLod > 0) report.failureReasons.Add($"Invalid LODGroups: {badLod}");
            if (!report.shoreEntryPassed) report.failureReasons.Add("Shore dive entry failed");
            if (!report.boatEntryPassed) report.failureReasons.Add("Boat dive entry failed");
            if (!report.airDepletionPassed || !report.airRecoveryPassed) report.failureReasons.Add("Air cycle failed");
            if (!report.torchTogglePassed) report.failureReasons.Add("Torch toggle failed");
            if (!report.underwaterFloorCollisionPassed) report.failureReasons.Add("Underwater floor collision failed");
            if (!report.boatNavigationRegressionPassed || !report.fishingSpotRegressionPassed) report.failureReasons.Add("Boat/fishing regression failed");
            if (tag == "after")
            {
                if (report.measuredDepthRangeM < 8.0f) report.failureReasons.Add($"Depth range too flat: {report.measuredDepthRangeM:0.0}m");
                if (!report.touchDownIncreasedDepth || !report.touchUpDecreasedDepth) report.failureReasons.Add("Touch up/down dive controls failed");
                if (report.bosphorusFishCount < 8 || report.fishMovedCount < 4) report.failureReasons.Add($"Bosphorus fish insufficient: count={report.bosphorusFishCount}, moved={report.fishMovedCount}");
                if (!report.discoveryMissionPassed || !report.itemCollected) report.failureReasons.Add("Discovery mission / item collection failed");
                if (!report.safeSurfaceReturnPassed) report.failureReasons.Add("Safe surface return failed");
            }
            report.passed = report.failureReasons.Count == 0;

            Application.logMessageReceived -= cb;
            Directory.CreateDirectory(Path.GetDirectoryName(outJson));
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Debug.Log($"[DivingQA] tag={tag} passed={report.passed} depthRange={report.measuredDepthRangeM:0.1}m fish={report.bosphorusFishCount} moved={report.fishMovedCount} mission={report.discoveryMissionPassed}");
            yield return null;
        }
    }
}
#endif
