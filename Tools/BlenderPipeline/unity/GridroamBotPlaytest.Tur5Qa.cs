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
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [Serializable]
        private sealed class Tur5QaReport
        {
            public string variant;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> diagnostics = new List<string>();

            public Tur5SuvResult suv = new Tur5SuvResult();
            public Tur5MtbResult mtb = new Tur5MtbResult();
        }

        [Serializable]
        private sealed class Tur5SuvResult
        {
            public bool passed;
            public string vehicleName;
            public string vehicleStyle;
            public int lodCount;
            public int wheelCount;
            public int brakeCarrierCount;
            public float walkedMeters;
            public bool promptSeen;
            public string nearestId;
            public string promptText;
            public bool enteredDriving;
            public float drivenMeters;
            public float peakSpeedKmh;
            public float wheelSpinDegrees;
            public float frontSteerDegrees;
            public float maxBrakeHubOffsetMeters;
            public float maxBrakePitchDegrees;
            public float groundedFrameRatio;
            public bool wheelAndBrakeAligned;
            public bool exitedToOnFoot;
        }

        [Serializable]
        private sealed class Tur5MtbResult
        {
            public bool passed;
            public string vehicleName;
            public string cycleStyle;
            public int lodCount;
            public bool hasCrankTransform;
            public bool hasForkTransform;
            public bool promptSeen;
            public string nearestId;
            public bool mounted;
            public float riddenMeters;
            public float peakSpeedKmh;
            public float crankRotatedDegrees;
            public float maxLeanDegrees;
            public float forkSteerDegrees;
            public bool dismountedToOnFoot;
        }

        private static SedanVehicleController Tur5FindOrConfigureSuv()
        {
            var all = UnityEngine.Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            SedanVehicleController suv = all.FirstOrDefault(v =>
            {
                var rig = v.GetComponentInChildren<VehicleRig>();
                return rig != null && rig.Style == CoachStyle.Utility;
            });
            if (suv == null)
                suv = all.FirstOrDefault(v => v.name.IndexOf("SUV", StringComparison.OrdinalIgnoreCase) >= 0);

            if (suv != null)
            {
                var trig = suv.GetComponent<InteractableTrigger>();
                if (trig != null && !trig.enabled) trig.enabled = true;
                var rig = suv.GetComponentInChildren<VehicleRig>();
                if (rig != null && rig.Style != CoachStyle.Utility)
                    rig.Fit(CoachStyle.Utility);
                return suv;
            }
            if (Mode != null && Mode.PlayerSedan != null)
            {
                Mode.PlayerSedan.ApplyTrafficModel(CoachStyle.Utility);
                return Mode.PlayerSedan;
            }
            return null;
        }

        private static BicycleController Tur5FindMountainBike()
        {
            var all = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            BicycleController mtb = all.FirstOrDefault(b =>
            {
                if (b.IsMotorcycle) return false;
                var rig = b.GetComponentInChildren<VehicleRig>();
                return rig != null && rig.Cycle == CycleStyle.Mountain;
            });
            if (mtb == null)
            {
                mtb = all.FirstOrDefault(b => !b.IsMotorcycle &&
                    (b.name.IndexOf("Park", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     b.name.IndexOf("Farm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     b.name.IndexOf("Mountain", StringComparison.OrdinalIgnoreCase) >= 0));
            }
            if (mtb == null)
                mtb = all.FirstOrDefault(b => !b.IsMotorcycle);
            return mtb;
        }

        private static IEnumerator Play_tur5qa()
        {
            _context = "tur5qa_boot";
            string variant = Arg("-tur5Variant", "tur5_before");
            string outJson = Arg("-tur5Out", Path.Combine(Directory.GetCurrentDirectory(), "Logs", "tur5_qa.json"));
            string shotsDir = Arg("-tur5ShotsDir", "");
            bool shotsOnly = Arg("-tur5ShotsOnly", "0") == "1";

            var report = new Tur5QaReport
            {
                variant = variant,
                timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };

            yield return 14f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return Tur2WaitSim(1.0f);
            StoryIntroOverlay.DismissIfShowing();
            yield return CloseEverything();
            StoryIntroOverlay.DismissIfShowing();
            yield return Tur2WaitSim(1.0f);

            if (Mode == null || Mode.FootController == null || Hub == null)
            {
                report.passed = false;
                report.failureReasons.Add("PlayerModeController or InputHub unavailable after boot.");
                Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
                File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
                yield break;
            }

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null)
            {
                gpm.ApplyTier(GraphicsTier.High, false);
                report.graphicsTier = "High";
            }
            else
            {
                report.graphicsTier = QualitySettings.names[QualitySettings.GetQualityLevel()];
            }

            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                SaveManager.Instance.Data.hasVehicleKeys = true;

            SedanVehicleController suvCar = Tur5FindOrConfigureSuv();
            BicycleController mtbBike = Tur5FindMountainBike();

            if (suvCar != null)
            {
                suvCar.SetFuel(0.95f);
                var sRig = suvCar.GetComponentInChildren<VehicleRig>();
                var sLod = suvCar.GetComponentInChildren<LODGroup>();
                report.suv.vehicleName = suvCar.name;
                report.suv.vehicleStyle = sRig != null ? sRig.Style.ToString() : "Utility";
                report.suv.lodCount = sLod != null ? sLod.lodCount : 0;
            }
            if (mtbBike != null)
            {
                var bRig = mtbBike.GetComponentInChildren<VehicleRig>();
                var bLod = mtbBike.GetComponentInChildren<LODGroup>();
                report.mtb.vehicleName = mtbBike.name;
                report.mtb.cycleStyle = bRig != null ? bRig.Cycle.ToString() : "Mountain";
                report.mtb.lodCount = bLod != null ? bLod.lodCount : 0;
            }

            // =========================================================================
            // 1. MATCHING DAY/NIGHT 58° GAMEPLAY CAMERA SHOTS (4 pairs = 8 JPEGs)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "tur5_screenshots";
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-35.0f, 0.1f, -2.0f)), Quaternion.identity);
                if (Mode.PlayerSedan != null && Mode.PlayerSedan != suvCar)
                    Mode.PlayerSedan.TeleportAndReset(new Vector3(48.0f, 0.45f, -1.8f), Quaternion.Euler(0f, 90f, 0f));

                // Keep ambient traffic cars out of the Selman Sokağı showcase frame so BEFORE/AFTER shots match cleanly
                foreach (var rb in UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (rb == null || rb.gameObject == suvCar?.gameObject || rb.gameObject == mtbBike?.gameObject || rb.gameObject == Mode.FootController?.gameObject)
                        continue;
                    if (rb.GetComponent<VehicleRig>() != null && Vector3.Distance(rb.position, new Vector3(19.0f, 0f, 1.5f)) < 22.0f)
                        rb.position = rb.position + new Vector3(55.0f, 0f, 0f);
                }

                if (suvCar != null)
                    suvCar.TeleportAndReset(new Vector3(21.40f, 0.55f, 2.05f), Quaternion.Euler(0f, -108f, 0f));
                if (mtbBike != null)
                    mtbBike.TeleportBike(Tur2Ground(new Vector3(15.60f, 0.14f, 2.35f)), Quaternion.Euler(0f, 118f, 0f));
                yield return Tur2WaitSim(0.8f);

                // Shot 1: Coach_Utility (SUV) 3/4 street hero on Selman Sokağı (clear 3/4 front-left angle)
                Vector3 s1Eye = new Vector3(17.15f, 1.65f, -1.55f);
                Vector3 s1Look = new Vector3(21.40f, 1.02f, 2.05f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_suv_utility_street_day", s1Eye, s1Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_suv_utility_street_night", s1Eye, s1Look, 58f, 22f, csv);

                // Shot 2: SUV front-left wheel arch, offroad tire, rim & brake caliper alignment close-up
                Vector3 s2Eye = new Vector3(19.65f, 0.72f, -0.45f);
                Vector3 s2Look = new Vector3(20.32f, 0.46f, 0.78f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_suv_wheel_brake_closeup_day", s2Eye, s2Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_suv_wheel_brake_closeup_night", s2Eye, s2Look, 58f, 22f, csv);

                // Shot 3: Bike_Mountain (Full-Suspension Trail MTB) 3/4 street hero on Selman Sokağı
                Vector3 s3Eye = new Vector3(15.70f, 1.06f, 0.20f);
                Vector3 s3Look = new Vector3(15.60f, 0.62f, 2.35f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_mtb_mountain_street_day", s3Eye, s3Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_mtb_mountain_street_night", s3Eye, s3Look, 58f, 22f, csv);

                // Shot 4: MTB Kashima suspension fork, red rear coil shock & 1x crank/pedals close-up
                Vector3 s4Eye = new Vector3(15.18f, 0.66f, 1.13f);
                Vector3 s4Look = new Vector3(15.68f, 0.54f, 2.30f);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_mtb_suspension_crank_closeup_day", s4Eye, s4Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_mtb_suspension_crank_closeup_night", s4Eye, s4Look, 58f, 22f, csv);

                File.WriteAllText(Path.Combine(shotsDir, "render_metrics_desktop_m5.csv"), csv.ToString());
            }

            if (shotsOnly)
            {
                report.passed = true;
                Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
                File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
                Note($"[Tur5Qa] shotsOnly variant={variant} finished.");
                yield break;
            }

            DayNightCycle.Instance?.SetTimeOfDay(14f);

            // =========================================================================
            // 2. COACH_UTILITY (SUV) DRIVING + WHEEL SPIN/STEER + BRAKE CALIPER ALIGNMENT
            // =========================================================================
            _context = "tur5_suv_drive";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();

            if (suvCar == null)
            {
                report.failureReasons.Add("No Coach_Utility SUV found in scene.");
            }
            else
            {
                Quaternion suvRot = Quaternion.Euler(0f, 90f, 0f);
                Vector3 suvSpot = SedanVehicleController.FindClearSpot(suvCar, new Vector3(-24.0f, 0.50f, -1.5f), suvRot);
                suvSpot.y = Tur2Ground(suvSpot).y + 0.35f;
                suvCar.TeleportAndReset(suvSpot, suvRot);
                suvCar.SetFuel(0.95f);
                yield return Tur2WaitSim(0.8f);
                Mode.RefreshInteractablesCache();

                // Read VehicleRig wheels[] & brakes[] references via reflection (serialized private fields)
                var rig = suvCar.GetComponentInChildren<VehicleRig>();
                Transform[] wheelTfs = null;
                Transform[] brakeTfs = null;
                if (rig != null)
                {
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                    wheelTfs = typeof(VehicleRig).GetField("wheels", flags)?.GetValue(rig) as Transform[];
                    brakeTfs = typeof(VehicleRig).GetField("brakes", flags)?.GetValue(rig) as Transform[];
                }
                WheelCollider[] wheelCols = suvCar.GetComponentsInChildren<WheelCollider>(true);
                report.suv.wheelCount = wheelTfs != null ? wheelTfs.Count(w => w != null) : 0;
                report.suv.brakeCarrierCount = brakeTfs != null ? brakeTfs.Count(b => b != null) : 0;

                Vector3 startFoot = Tur2Ground(suvCar.transform.position - suvCar.transform.right * 4.5f - suvCar.transform.forward * 1.4f);
                Mode.FootController.TeleportTo(startFoot, Quaternion.LookRotation(Vector3.ProjectOnPlane(suvCar.transform.position - startFoot, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);

                Vector3 doorStand = Tur2Ground(suvCar.transform.position - suvCar.transform.right * 2.05f);
                float sWalk = 0f;
                yield return Tur2WalkWithInput(doorStand, 0.38f, 10.0f, d => sWalk += d);
                yield return Tur2FaceWithMicroInput(suvCar.transform.position, 0.25f);
                report.suv.walkedMeters = sWalk;
                report.diagnostics.Add(Tur2DiagNear("at_suv", Mode.ActiveWorldPosition));

                InteractableTrigger nearSuv = Mode.NearestInteractable;
                if (nearSuv != null)
                {
                    report.suv.nearestId = nearSuv.InteractableId;
                    report.suv.promptText = nearSuv.GetLocalizedPrompt();
                    report.suv.promptSeen = nearSuv.Kind == InteractableKind.PlayerVehicle || nearSuv.transform.IsChildOf(suvCar.transform);
                }

                if (report.suv.promptSeen)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(2.0f);
                    report.suv.enteredDriving = Mode.IsDriving && Mode.CurrentVehicle == suvCar;
                }

                if (report.suv.enteredDriving)
                {
                    Vector3 dStart = suvCar.transform.position;
                    float peakDist = 0f;
                    float peakSpd = 0f;
                    float maxSteer = 0f;
                    float maxBrakeOffset = 0f;
                    float maxBrakePitch = 0f;
                    int groundedSamples = 0;
                    int totalWheelSamples = 0;

                    float[] spinAccum = new float[4];
                    Quaternion[] prevWheelRot = new Quaternion[4];
                    for (int i = 0; i < 4; i++)
                    {
                        if (wheelTfs != null && i < wheelTfs.Length && wheelTfs[i] != null)
                            prevWheelRot[i] = wheelTfs[i].localRotation;
                    }

                    float t0 = Time.time;
                    while (Time.time - t0 < 4.2f)
                    {
                        float el = Time.time - t0;
                        Hub.SetTouchGas(true);
                        Hub.SetTouchSteerRight(el >= 1.4f && el < 2.7f);
                        Hub.SetTouchSteerLeft(el >= 2.7f && el < 4.0f);
                        yield return null;

                        peakDist = Mathf.Max(peakDist, Vector3.Distance(dStart, suvCar.transform.position));
                        peakSpd = Mathf.Max(peakSpd, suvCar.SpeedKmh);

                        for (int i = 0; i < wheelCols.Length; i++)
                        {
                            var wc = wheelCols[i];
                            if (wc == null) continue;
                            maxSteer = Mathf.Max(maxSteer, Mathf.Abs(wc.steerAngle));
                            totalWheelSamples++;
                            if (wc.isGrounded) groundedSamples++;
                        }

                        for (int i = 0; i < 4; i++)
                        {
                            if (wheelTfs != null && i < wheelTfs.Length && wheelTfs[i] != null)
                            {
                                spinAccum[i] += Quaternion.Angle(prevWheelRot[i], wheelTfs[i].localRotation);
                                prevWheelRot[i] = wheelTfs[i].localRotation;

                                if (brakeTfs != null && i < brakeTfs.Length && brakeTfs[i] != null)
                                {
                                    float hubDist = Vector3.Distance(brakeTfs[i].position, wheelTfs[i].position);
                                    maxBrakeOffset = Mathf.Max(maxBrakeOffset, hubDist);

                                    // Verify caliper does not roll/spin with the tire (local pitch relative to car chassis stays small)
                                    Vector3 localUp = suvCar.transform.InverseTransformDirection(brakeTfs[i].up);
                                    float tiltDeg = Vector3.Angle(Vector3.up, localUp);
                                    maxBrakePitch = Mathf.Max(maxBrakePitch, tiltDeg);
                                }
                            }
                        }
                    }

                    Hub.ClearAllTouchInputs();
                    Hub.SetTouchHandbrake(true);
                    float sEnd = Time.time + 2.5f;
                    while (Time.time < sEnd && suvCar.SpeedKmh > 1.0f) yield return null;
                    Hub.ClearDrivingTouchInputs();

                    report.suv.drivenMeters = Mathf.Max(peakDist, Vector3.Distance(dStart, suvCar.transform.position));
                    report.suv.peakSpeedKmh = peakSpd;
                    report.suv.wheelSpinDegrees = spinAccum.Max();
                    report.suv.frontSteerDegrees = maxSteer;
                    report.suv.maxBrakeHubOffsetMeters = maxBrakeOffset;
                    report.suv.maxBrakePitchDegrees = maxBrakePitch;
                    report.suv.groundedFrameRatio = totalWheelSamples > 0 ? (float)groundedSamples / totalWheelSamples : 0f;
                    report.suv.wheelAndBrakeAligned =
                        report.suv.wheelCount == 4 &&
                        report.suv.brakeCarrierCount == 4 &&
                        report.suv.wheelSpinDegrees > 180.0f &&
                        report.suv.frontSteerDegrees > 8.0f &&
                        report.suv.maxBrakeHubOffsetMeters < 0.08f &&
                        report.suv.maxBrakePitchDegrees < 18.0f &&
                        report.suv.groundedFrameRatio > 0.70f;

                    Hub.TriggerTouchExitVehicle();
                    yield return Tur2WaitSim(1.8f);
                    if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return Tur2WaitSim(1.2f); }
                    report.suv.exitedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot && !Mode.IsDriving;
                }

                report.suv.passed =
                    report.suv.promptSeen &&
                    report.suv.enteredDriving &&
                    report.suv.drivenMeters > 8.0f &&
                    report.suv.peakSpeedKmh > 10.0f &&
                    report.suv.wheelAndBrakeAligned &&
                    report.suv.exitedToOnFoot;

                if (!report.suv.passed)
                    report.failureReasons.Add("Coach_Utility SUV driving / wheel spin-steer / brake alignment check failed.");
            }

            // =========================================================================
            // 3. BIKE_MOUNTAIN (MTB) MOUNT, PEDAL CRANK, FORK STEER & LEAN VERIFICATION
            // =========================================================================
            _context = "tur5_mtb_ride";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();

            if (mtbBike == null)
            {
                report.failureReasons.Add("No Bike_Mountain bicycle found in scene.");
            }
            else
            {
                if (suvCar != null)
                    suvCar.TeleportAndReset(new Vector3(42.0f, 0.50f, -1.8f), Quaternion.Euler(0f, 90f, 0f));

                VehicleRig bRig = mtbBike.GetComponentInChildren<VehicleRig>();
                Transform crankTf = bRig != null ? bRig.transform.Find("Crank") : null;
                Transform forkTf = bRig != null ? bRig.transform.Find("Fork") : null;
                report.mtb.hasCrankTransform = crankTf != null;
                report.mtb.hasForkTransform = forkTf != null;

                mtbBike.TeleportBike(Tur2Ground(new Vector3(-18.0f, 0.14f, 1.6f)), Quaternion.Euler(0f, 90f, 0f));
                yield return Tur2WaitSim(0.5f);
                Mode.RefreshInteractablesCache();

                Vector3 bikeSide = Tur2Ground(mtbBike.transform.position + mtbBike.transform.right * 1.10f);
                Mode.FootController.TeleportTo(bikeSide, Quaternion.LookRotation(Vector3.ProjectOnPlane(mtbBike.transform.position - bikeSide, Vector3.up).normalized));
                yield return Tur2WaitSim(0.7f);
                report.diagnostics.Add(Tur2DiagNear("at_mtb", Mode.ActiveWorldPosition));

                if (Mode.NearestInteractable != null)
                {
                    report.mtb.nearestId = Mode.NearestInteractable.InteractableId;
                    report.mtb.promptSeen = Mode.NearestInteractable.Kind == InteractableKind.Bicycle;
                }

                if (report.mtb.promptSeen)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(1.4f);
                    report.mtb.mounted = Mode.CurrentMode == ControlMode.Cycling && Mode.CurrentBicycle == mtbBike;
                }

                if (report.mtb.mounted)
                {
                    Vector3 bStart = mtbBike.transform.position;
                    float crankAccum = 0f;
                    float maxLean = 0f;
                    float maxForkSteer = 0f;
                    float peakSpd = 0f;
                    Quaternion prevCrankRot = crankTf != null ? crankTf.localRotation : Quaternion.identity;
                    Quaternion initForkRot = forkTf != null ? forkTf.localRotation : Quaternion.identity;

                    float t0 = Time.time;
                    while (Time.time - t0 < 3.8f)
                    {
                        float el = Time.time - t0;
                        Hub.SetTouchGas(true);
                        Hub.SetTouchSteerRight(el >= 1.3f && el < 2.5f);
                        Hub.SetTouchSteerLeft(el >= 2.5f && el < 3.7f);
                        yield return null;

                        peakSpd = Mathf.Max(peakSpd, mtbBike.SpeedKmh);
                        maxLean = Mathf.Max(maxLean, Mathf.Abs(mtbBike.CurrentLeanAngle));
                        if (crankTf != null)
                        {
                            crankAccum += Quaternion.Angle(prevCrankRot, crankTf.localRotation);
                            prevCrankRot = crankTf.localRotation;
                        }
                        if (forkTf != null)
                        {
                            maxForkSteer = Mathf.Max(maxForkSteer, Quaternion.Angle(initForkRot, forkTf.localRotation));
                        }
                    }

                    Hub.ClearAllTouchInputs();
                    Hub.SetTouchHandbrake(true);
                    float stopEnd = Time.time + 2.2f;
                    while (Time.time < stopEnd && mtbBike.SpeedKmh > 0.6f) yield return null;
                    Hub.ClearAllTouchInputs();

                    report.mtb.riddenMeters = Vector3.Distance(bStart, mtbBike.transform.position);
                    report.mtb.peakSpeedKmh = peakSpd;
                    report.mtb.crankRotatedDegrees = crankAccum;
                    report.mtb.maxLeanDegrees = maxLean;
                    report.mtb.forkSteerDegrees = maxForkSteer;

                    Hub.TriggerTouchExitVehicle();
                    yield return Tur2WaitSim(1.6f);
                    if (Mode.CurrentMode == ControlMode.Cycling)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.4f);
                    }
                    report.mtb.dismountedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot;
                }

                report.mtb.passed =
                    report.mtb.promptSeen &&
                    report.mtb.mounted &&
                    report.mtb.riddenMeters > 6.0f &&
                    report.mtb.crankRotatedDegrees > 180.0f &&
                    (report.mtb.maxLeanDegrees > 3.5f || report.mtb.forkSteerDegrees > 5.0f) &&
                    report.mtb.dismountedToOnFoot;

                if (!report.mtb.passed)
                    report.failureReasons.Add("Bike_Mountain MTB mount / pedal crank / lean-steer / dismount check failed.");
            }

            report.passed = report.suv.passed && report.mtb.passed;

            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[Tur5Qa] variant={variant} passed={report.passed} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
