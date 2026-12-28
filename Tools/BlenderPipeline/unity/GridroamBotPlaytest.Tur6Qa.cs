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
        private sealed class Tur6QaReport
        {
            public string variant;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> diagnostics = new List<string>();

            public Tur6VanResult van = new Tur6VanResult();
            public Tur6DirtMotoResult dirtMoto = new Tur6DirtMotoResult();
            public Tur6BusShelterResult busShelter = new Tur6BusShelterResult();
        }

        [Serializable]
        private sealed class Tur6VanResult
        {
            public bool passed;
            public string vehicleName;
            public string vehicleStyle;
            public int lodCount;
            public int wheelCount;
            public int brakeCarrierCount;
            public bool hasSeparateCargoDoorRig;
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
        private sealed class Tur6DirtMotoResult
        {
            public bool passed;
            public string vehicleName;
            public string cycleStyle;
            public int lodCount;
            public bool hasForkTransform;
            public bool promptSeen;
            public string nearestId;
            public bool mounted;
            public float riddenMeters;
            public float peakSpeedKmh;
            public float maxLeanDegrees;
            public float forkSteerDegrees;
            public bool dismountedToOnFoot;
        }

        [Serializable]
        private sealed class Tur6BusShelterResult
        {
            public bool passed;
            public string stopObjectName;
            public int totalWorldShelterInstances;
            public int lodCount;
            public int solidColliderCount;
            public bool triggerPresent;
            public string stopPromptText;
            public float shelterMinY;
            public float shelterHeight;
            public bool groundedOnPad;
            public bool backWallBlockedCollision;
            public float frontWalkwayWalkedMeters;
            public bool frontWalkwayClear;
        }

        private static SedanVehicleController Tur6FindOrConfigureVan()
        {
            var all = UnityEngine.Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            SedanVehicleController van = all.FirstOrDefault(v =>
            {
                var rig = v.GetComponentInChildren<VehicleRig>();
                return rig != null && rig.Style == CoachStyle.Van;
            });
            if (van == null)
                van = all.FirstOrDefault(v => v.name.IndexOf("Van", StringComparison.OrdinalIgnoreCase) >= 0);

            if (van != null)
            {
                var trig = van.GetComponent<InteractableTrigger>();
                if (trig != null && !trig.enabled) trig.enabled = true;
                var rig = van.GetComponentInChildren<VehicleRig>();
                if (rig != null && rig.Style != CoachStyle.Van)
                    rig.Fit(CoachStyle.Van);
                return van;
            }
            if (Mode != null && Mode.PlayerSedan != null)
            {
                Mode.PlayerSedan.ApplyTrafficModel(CoachStyle.Van);
                return Mode.PlayerSedan;
            }
            return null;
        }

        private static BicycleController Tur6FindDirtMoto()
        {
            var all = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            BicycleController dirt = all.FirstOrDefault(b =>
            {
                if (!b.IsMotorcycle || b.IsTrackSuperbike) return false;
                var rig = b.GetComponentInChildren<VehicleRig>();
                return rig != null && rig.Cycle == CycleStyle.Dirt;
            });
            if (dirt == null)
                dirt = all.FirstOrDefault(b => b.IsMotorcycle && b.name.IndexOf("Eyyubi", StringComparison.OrdinalIgnoreCase) >= 0);
            if (dirt == null)
                dirt = all.FirstOrDefault(b => b.IsMotorcycle && !b.IsTrackSuperbike);
            return dirt;
        }

        private static IEnumerator Play_tur6qa()
        {
            _context = "tur6qa_boot";
            string variant = Arg("-tur6Variant", "tur6_before");
            string outJson = Arg("-tur6Out", Path.Combine(Directory.GetCurrentDirectory(), "Logs", "tur6_qa.json"));
            string shotsDir = Arg("-tur6ShotsDir", "");
            bool shotsOnly = Arg("-tur6ShotsOnly", "0") == "1";

            var report = new Tur6QaReport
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

            SedanVehicleController vanCar = Tur6FindOrConfigureVan();
            BicycleController dirtMoto = Tur6FindDirtMoto();
            GameObject selmanStop = GameObject.Find("IETT_Stop_iett_stop_selman");

            if (vanCar != null)
            {
                vanCar.SetFuel(0.95f);
                var vRig = vanCar.GetComponentInChildren<VehicleRig>();
                var vLod = vanCar.GetComponentInChildren<LODGroup>();
                report.van.vehicleName = vanCar.name;
                report.van.vehicleStyle = vRig != null ? vRig.Style.ToString() : "Van";
                report.van.lodCount = vLod != null ? vLod.lodCount : 0;
                report.van.hasSeparateCargoDoorRig = vanCar.GetComponentsInChildren<InteractableTrigger>(true)
                    .Any(t => t != null && t.gameObject != vanCar.gameObject &&
                              (t.InteractableId.IndexOf("cargo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               t.InteractableId.IndexOf("door", StringComparison.OrdinalIgnoreCase) >= 0));
            }
            if (dirtMoto != null)
            {
                var dRig = dirtMoto.GetComponentInChildren<VehicleRig>();
                var dLod = dirtMoto.GetComponentInChildren<LODGroup>();
                report.dirtMoto.vehicleName = dirtMoto.name;
                report.dirtMoto.cycleStyle = dRig != null ? dRig.Cycle.ToString() : "Dirt";
                report.dirtMoto.lodCount = dLod != null ? dLod.lodCount : 0;
            }

            // =========================================================================
            // 1. MATCHING DAY/NIGHT 58° GAMEPLAY SHOTS (3 focused pairs = 6 JPEGs, quota-lean!)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "tur6_screenshots";
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-35.0f, 0.1f, -2.0f)), Quaternion.identity);
                if (Mode.PlayerSedan != null && Mode.PlayerSedan != vanCar)
                    Mode.PlayerSedan.TeleportAndReset(new Vector3(52.0f, 0.45f, -1.8f), Quaternion.Euler(0f, 90f, 0f));

                // Move ambient traffic cars out of the showcase frame so BEFORE/AFTER stay unobstructed
                foreach (var rb in UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (rb == null || rb.gameObject == vanCar?.gameObject || rb.gameObject == dirtMoto?.gameObject || rb.gameObject == Mode.FootController?.gameObject)
                        continue;
                    if (rb.GetComponent<VehicleRig>() != null &&
                        (Vector3.Distance(rb.position, new Vector3(19.0f, 0f, 1.8f)) < 24.0f ||
                         Vector3.Distance(rb.position, new Vector3(-79.0f, 0f, 8.0f)) < 18.0f))
                    {
                        rb.position = rb.position + new Vector3(60.0f, 0f, 0f);
                    }
                }

                if (vanCar != null)
                    vanCar.TeleportAndReset(new Vector3(21.40f, 0.55f, 2.05f), Quaternion.Euler(0f, -110f, 0f));
                if (dirtMoto != null)
                    dirtMoto.TeleportBike(Tur2Ground(new Vector3(15.60f, 0.14f, 2.35f)), Quaternion.Euler(0f, 118f, 0f));
                yield return Tur2WaitSim(0.8f);

                // Shot 1: Coach_Van (Commercial Panel Van) 3/4 street hero on Selman Sokağı
                Vector3 s1Eye = new Vector3(16.70f, 1.88f, -2.25f);
                Vector3 s1Look = new Vector3(21.40f, 1.18f, 2.05f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_van_commercial_street_day", s1Eye, s1Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_van_commercial_street_night", s1Eye, s1Look, 58f, 22f, csv);

                // Shot 2: Moto_Dirt (450cc Enduro Dirt Motorcycle) 3/4 hero on Selman Sokağı
                Vector3 s2Eye = new Vector3(15.55f, 1.15f, -0.05f);
                Vector3 s2Look = new Vector3(15.60f, 0.66f, 2.35f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_moto_dirt_street_day", s2Eye, s2Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_moto_dirt_street_night", s2Eye, s2Look, 58f, 22f, csv);

                // Shot 3: Selman Sokağı İETT Bus Stop Shelter (`IETT_Stop_iett_stop_selman` @ (-79, 0.05, 8), yaw -90° facing -X)
                Vector3 stopPos = selmanStop != null ? selmanStop.transform.position : new Vector3(-79.0f, 0.05f, 8.0f);
                Vector3 s3Eye = stopPos + new Vector3(-5.80f, 1.85f, -3.60f);
                Vector3 s3Look = stopPos + new Vector3(0.0f, 1.25f, 0.25f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_selman_bus_shelter_day", s3Eye, s3Look, 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_selman_bus_shelter_night", s3Eye, s3Look, 58f, 22f, csv);

                File.WriteAllText(Path.Combine(shotsDir, "render_metrics_desktop_m5.csv"), csv.ToString());
            }

            if (shotsOnly)
            {
                report.passed = true;
                Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
                File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
                Note($"[Tur6Qa] shotsOnly variant={variant} finished.");
                yield break;
            }

            DayNightCycle.Instance?.SetTimeOfDay(14f);

            // =========================================================================
            // 2. COACH_VAN DRIVING + WHEEL SPIN/STEER + BRAKE CALIPER ALIGNMENT
            // =========================================================================
            _context = "tur6_van_drive";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();

            if (vanCar == null)
            {
                report.failureReasons.Add("No Coach_Van commercial vehicle found in scene.");
            }
            else
            {
                Quaternion vanRot = Quaternion.Euler(0f, 90f, 0f);
                Vector3 vanSpot = SedanVehicleController.FindClearSpot(vanCar, new Vector3(-24.0f, 0.50f, -1.5f), vanRot);
                vanSpot.y = Tur2Ground(vanSpot).y + 0.35f;
                vanCar.TeleportAndReset(vanSpot, vanRot);
                vanCar.SetFuel(0.95f);
                yield return Tur2WaitSim(0.8f);
                Mode.RefreshInteractablesCache();

                var rig = vanCar.GetComponentInChildren<VehicleRig>();
                Transform[] wheelTfs = null;
                Transform[] brakeTfs = null;
                if (rig != null)
                {
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                    wheelTfs = typeof(VehicleRig).GetField("wheels", flags)?.GetValue(rig) as Transform[];
                    brakeTfs = typeof(VehicleRig).GetField("brakes", flags)?.GetValue(rig) as Transform[];
                }
                WheelCollider[] wheelCols = vanCar.GetComponentsInChildren<WheelCollider>(true);
                report.van.wheelCount = wheelTfs != null ? wheelTfs.Count(w => w != null) : 0;
                report.van.brakeCarrierCount = brakeTfs != null ? brakeTfs.Count(b => b != null) : 0;

                Vector3 startFoot = Tur2Ground(vanCar.transform.position - vanCar.transform.right * 4.5f - vanCar.transform.forward * 1.4f);
                Mode.FootController.TeleportTo(startFoot, Quaternion.LookRotation(Vector3.ProjectOnPlane(vanCar.transform.position - startFoot, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);

                Vector3 doorStand = Tur2Ground(vanCar.transform.position - vanCar.transform.right * 2.05f);
                float vWalk = 0f;
                yield return Tur2WalkWithInput(doorStand, 0.38f, 10.0f, d => vWalk += d);
                yield return Tur2FaceWithMicroInput(vanCar.transform.position, 0.25f);
                report.van.walkedMeters = vWalk;
                report.diagnostics.Add(Tur2DiagNear("at_van", Mode.ActiveWorldPosition));

                InteractableTrigger nearVan = Mode.NearestInteractable;
                if (nearVan != null)
                {
                    report.van.nearestId = nearVan.InteractableId;
                    report.van.promptText = nearVan.GetLocalizedPrompt();
                    report.van.promptSeen = nearVan.Kind == InteractableKind.PlayerVehicle || nearVan.Kind == InteractableKind.TownVehicle || nearVan.transform.IsChildOf(vanCar.transform);
                }

                if (report.van.promptSeen)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(2.0f);
                    report.van.enteredDriving = Mode.IsDriving && Mode.CurrentVehicle == vanCar;
                }

                if (report.van.enteredDriving)
                {
                    Vector3 dStart = vanCar.transform.position;
                    float peakDist = 0f, peakSpd = 0f, maxSteer = 0f, maxBrakeOffset = 0f, maxBrakePitch = 0f;
                    int groundedSamples = 0, totalWheelSamples = 0;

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

                        peakDist = Mathf.Max(peakDist, Vector3.Distance(dStart, vanCar.transform.position));
                        peakSpd = Mathf.Max(peakSpd, vanCar.SpeedKmh);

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
                                    Vector3 localUp = vanCar.transform.InverseTransformDirection(brakeTfs[i].up);
                                    maxBrakePitch = Mathf.Max(maxBrakePitch, Vector3.Angle(Vector3.up, localUp));
                                }
                            }
                        }
                    }

                    Hub.ClearAllTouchInputs();
                    Hub.SetTouchHandbrake(true);
                    float sEnd = Time.time + 2.5f;
                    while (Time.time < sEnd && vanCar.SpeedKmh > 1.0f) yield return null;
                    Hub.ClearDrivingTouchInputs();

                    report.van.drivenMeters = Mathf.Max(peakDist, Vector3.Distance(dStart, vanCar.transform.position));
                    report.van.peakSpeedKmh = peakSpd;
                    report.van.wheelSpinDegrees = spinAccum.Max();
                    report.van.frontSteerDegrees = maxSteer;
                    report.van.maxBrakeHubOffsetMeters = maxBrakeOffset;
                    report.van.maxBrakePitchDegrees = maxBrakePitch;
                    report.van.groundedFrameRatio = totalWheelSamples > 0 ? (float)groundedSamples / totalWheelSamples : 0f;
                    report.van.wheelAndBrakeAligned =
                        report.van.wheelCount == 4 &&
                        report.van.brakeCarrierCount == 4 &&
                        report.van.wheelSpinDegrees > 180.0f &&
                        report.van.frontSteerDegrees > 8.0f &&
                        report.van.maxBrakeHubOffsetMeters < 0.08f &&
                        report.van.maxBrakePitchDegrees < 18.0f &&
                        report.van.groundedFrameRatio > 0.70f;

                    Hub.TriggerTouchExitVehicle();
                    yield return Tur2WaitSim(1.8f);
                    if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return Tur2WaitSim(1.2f); }
                    report.van.exitedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot && !Mode.IsDriving;
                }

                report.van.passed =
                    report.van.promptSeen &&
                    report.van.enteredDriving &&
                    report.van.drivenMeters > 8.0f &&
                    report.van.peakSpeedKmh > 10.0f &&
                    report.van.wheelAndBrakeAligned &&
                    report.van.exitedToOnFoot;

                if (!report.van.passed)
                    report.failureReasons.Add("Coach_Van driving / wheel spin-steer / brake alignment check failed.");
            }

            // =========================================================================
            // 3. MOTO_DIRT (ENDURO DIRT BIKE) MOUNT, RIDE, LEAN & FORK STEER CHECK
            // =========================================================================
            _context = "tur6_dirt_moto";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();

            if (dirtMoto == null)
            {
                report.failureReasons.Add("No Moto_Dirt (Eyyubi_Motosiklet) found in scene.");
            }
            else
            {
                if (vanCar != null)
                    vanCar.TeleportAndReset(new Vector3(52.0f, 0.50f, -1.8f), Quaternion.Euler(0f, 90f, 0f));

                VehicleRig dRig = dirtMoto.GetComponentInChildren<VehicleRig>();
                Transform forkTf = dRig != null ? dRig.transform.Find("Fork") : null;
                report.dirtMoto.hasForkTransform = forkTf != null;

                dirtMoto.TeleportBike(Tur2Ground(new Vector3(-18.0f, 0.14f, -1.6f)), Quaternion.Euler(0f, 90f, 0f));
                yield return Tur2WaitSim(0.5f);
                Mode.RefreshInteractablesCache();

                Vector3 motoSide = Tur2Ground(dirtMoto.transform.position - dirtMoto.transform.right * 1.15f);
                Mode.FootController.TeleportTo(motoSide, Quaternion.LookRotation(Vector3.ProjectOnPlane(dirtMoto.transform.position - motoSide, Vector3.up).normalized));
                yield return Tur2WaitSim(0.7f);
                report.diagnostics.Add(Tur2DiagNear("at_dirt_moto", Mode.ActiveWorldPosition));

                if (Mode.NearestInteractable != null)
                {
                    report.dirtMoto.nearestId = Mode.NearestInteractable.InteractableId;
                    report.dirtMoto.promptSeen = Mode.NearestInteractable.Kind == InteractableKind.Motorcycle;
                }

                if (report.dirtMoto.promptSeen)
                {
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(1.4f);
                    report.dirtMoto.mounted = Mode.CurrentMode == ControlMode.Cycling && Mode.CurrentBicycle == dirtMoto;
                }

                if (report.dirtMoto.mounted)
                {
                    Vector3 mStart = dirtMoto.transform.position;
                    float maxLean = 0f, maxFork = 0f, peakSpd = 0f;
                    Quaternion initFork = forkTf != null ? forkTf.localRotation : Quaternion.identity;

                    float t0 = Time.time;
                    while (Time.time - t0 < 3.8f)
                    {
                        float el = Time.time - t0;
                        Hub.SetTouchGas(true);
                        Hub.SetTouchSteerRight(el >= 1.2f && el < 2.5f);
                        Hub.SetTouchSteerLeft(el >= 2.5f && el < 3.7f);
                        yield return null;

                        peakSpd = Mathf.Max(peakSpd, dirtMoto.SpeedKmh);
                        maxLean = Mathf.Max(maxLean, Mathf.Abs(dirtMoto.CurrentLeanAngle));
                        if (forkTf != null)
                            maxFork = Mathf.Max(maxFork, Quaternion.Angle(initFork, forkTf.localRotation));
                    }

                    Hub.ClearAllTouchInputs();
                    Hub.SetTouchHandbrake(true);
                    float stopEnd = Time.time + 2.5f;
                    while (Time.time < stopEnd && dirtMoto.SpeedKmh > 0.8f) yield return null;
                    Hub.ClearAllTouchInputs();

                    report.dirtMoto.riddenMeters = Vector3.Distance(mStart, dirtMoto.transform.position);
                    report.dirtMoto.peakSpeedKmh = peakSpd;
                    report.dirtMoto.maxLeanDegrees = maxLean;
                    report.dirtMoto.forkSteerDegrees = maxFork;

                    Hub.TriggerTouchExitVehicle();
                    yield return Tur2WaitSim(1.6f);
                    if (Mode.CurrentMode == ControlMode.Cycling)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.4f);
                    }
                    report.dirtMoto.dismountedToOnFoot = Mode.CurrentMode == ControlMode.OnFoot;
                }

                report.dirtMoto.passed =
                    report.dirtMoto.promptSeen &&
                    report.dirtMoto.mounted &&
                    report.dirtMoto.riddenMeters > 8.0f &&
                    report.dirtMoto.maxLeanDegrees > 8.0f &&
                    report.dirtMoto.dismountedToOnFoot;

                if (!report.dirtMoto.passed)
                    report.failureReasons.Add("Moto_Dirt mount / ride / cornering lean / dismount check failed.");
            }

            // =========================================================================
            // 4. SELMAN SOKAĞI İETT BUS SHELTER: 3-LOD, SOLID COLLISION & PEDESTRIAN WALKWAY
            // =========================================================================
            _context = "tur6_bus_shelter";
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();

            if (selmanStop == null)
            {
                report.failureReasons.Add("IETT_Stop_iett_stop_selman not found in scene.");
            }
            else
            {
                report.busShelter.stopObjectName = selmanStop.name;
                report.busShelter.totalWorldShelterInstances = UnityEngine.Object
                    .FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .Count(t => t != null && t.name.IndexOf("Prop_BusShelter", StringComparison.OrdinalIgnoreCase) >= 0);

                Transform shelterTf = selmanStop.transform.Find("Prop_BusShelter");
                var lodGroup = shelterTf != null ? shelterTf.GetComponentInChildren<LODGroup>(true) : null;
                report.busShelter.lodCount = lodGroup != null ? lodGroup.lodCount : 0;

                var solidCols = selmanStop.GetComponentsInChildren<Collider>(false).Where(c => c != null && !c.isTrigger).ToArray();
                report.busShelter.solidColliderCount = solidCols.Length;

                var stopTrig = selmanStop.GetComponent<InteractableTrigger>();
                report.busShelter.triggerPresent = stopTrig != null && stopTrig.enabled;
                report.busShelter.stopPromptText = stopTrig != null ? stopTrig.GetLocalizedPrompt() : "";

                if (shelterTf != null)
                {
                    var rends = shelterTf.GetComponentsInChildren<Renderer>(false);
                    if (rends.Length > 0)
                    {
                        Bounds b = rends[0].bounds;
                        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                        report.busShelter.shelterMinY = b.min.y;
                        report.busShelter.shelterHeight = b.size.y;
                        report.busShelter.groundedOnPad = b.min.y >= -0.05f && b.min.y <= 0.30f && b.size.y >= 2.20f && b.size.y <= 2.80f;
                    }
                }

                // 4a. Verify solid BackGlass collision blocks walking straight through the rear windscreen
                // Selman stop is at (-79, 0.05, 8) yaw -90°: local +Z (front) points -X (west to road), local -Z (back) points +X (east)!
                Vector3 frontEntry = Tur2Ground(selmanStop.transform.TransformPoint(new Vector3(0.0f, 0.10f, 0.60f)));
                Vector3 behindBackWall = Tur2Ground(selmanStop.transform.TransformPoint(new Vector3(0.0f, 0.10f, -2.00f)));
                Mode.FootController.TeleportTo(frontEntry, Quaternion.LookRotation(Vector3.ProjectOnPlane(behindBackWall - frontEntry, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);
                float pushDist = 0f;
                yield return Tur2WalkWithInput(behindBackWall, 0.25f, 2.2f, d => pushDist += d);
                // Player must NOT have crossed behind BackGlass (local Z must stay > -0.85)
                Vector3 afterPushLocal = selmanStop.transform.InverseTransformPoint(Mode.ActiveWorldPosition);
                report.busShelter.backWallBlockedCollision = afterPushLocal.z > -0.85f;

                // 4b. Verify open pedestrian walkway along the front of the bus shelter (local X = -3.8 -> +3.8 at local Z = +1.75)
                Vector3 walkA = Tur2Ground(selmanStop.transform.TransformPoint(new Vector3(-3.80f, 0.06f, 1.75f)));
                Vector3 walkB = Tur2Ground(selmanStop.transform.TransformPoint(new Vector3( 3.80f, 0.06f, 1.75f)));
                Mode.FootController.TeleportTo(walkA, Quaternion.LookRotation(Vector3.ProjectOnPlane(walkB - walkA, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);
                float wDist = 0f;
                yield return Tur2WalkWithInput(walkB, 0.40f, 8.0f, d => wDist += d);
                Vector3 walkEndLocal = selmanStop.transform.InverseTransformPoint(Mode.ActiveWorldPosition);
                report.busShelter.frontWalkwayWalkedMeters = wDist;
                report.busShelter.frontWalkwayClear = walkEndLocal.x > 3.10f;

                report.busShelter.passed =
                    report.busShelter.lodCount >= 3 &&
                    report.busShelter.solidColliderCount >= 5 &&
                    report.busShelter.triggerPresent &&
                    report.busShelter.groundedOnPad &&
                    report.busShelter.backWallBlockedCollision &&
                    report.busShelter.frontWalkwayClear;

                if (!report.busShelter.passed)
                    report.failureReasons.Add("Selman bus shelter 3-LOD / grounding / collision / pedestrian walkway check failed.");
            }

            report.passed = report.van.passed && report.dirtMoto.passed && report.busShelter.passed;

            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[Tur6Qa] variant={variant} passed={report.passed} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
