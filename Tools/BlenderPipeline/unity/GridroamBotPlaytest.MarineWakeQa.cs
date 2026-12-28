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
using OurWorld.Input;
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
        private sealed class MarineWakeQaReport
        {
            public string tag;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string physicalPhoneStatus = "Pending_No_Connected_Device_iPhone11_Unavailable_Adb_Absent";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> consoleErrors = new List<string>();

            // Root-cause diagnostics (explicitly reproduces BEFORE issues & verifies AFTER fixes)
            public Vector3 vfxManagerOrigin;
            public string ringFlatCullingMode;
            public int ringFlatMaxParticles;
            public int ringFlatRenderQueue;
            public int wakeMeshActiveRibbons;
            public int wakeMeshPeakVertices;
            public int wakeMeshPeakParticles;
            public int npcVesselsWithActiveWake;
            public float measuredWakeWaterOffsetM;

            // Core behavioral checks (using real driving inputs & gameplay camera)
            public bool stationaryEmitsZero;
            public bool accelProducesWake;
            public float accelSpeedMps;
            public bool turnCurvesInWorldSpace;
            public float measuredTurnCurvatureM;
            public bool stopStopsEmissionAndFades;
            public int samplesAtStop;
            public int samplesAfterDecay;
            public bool reverseDirectionCorrect;
            public float reverseSpeedMps;

            // Vessel class differentiation (Ferry vs Speedboat vs Sailboat/Gulet)
            public bool vesselClassDifferentiationPassed;
            public float ferryWakeWidthM;
            public float speedboatWakeWidthM;
            public float sailboatPropIntensity;

            // NPC traffic, FishingSkiff, Dive camera & Mobile tier budget
            public bool npcFerryAndSeaTrafficWakePassed;
            public bool fishingSkiffWakeAndRegressionPassed;
            public bool diveCameraRegressionPassed;
            public bool lowTierBudgetScaled;
            public int highTierMaxRibbonSamples;
            public int lowTierMaxRibbonSamples;

            // Rendering sanity
            public int pinkOrBrokenMaterials;
        }

        private static void CaptureLiveGameplayCam(string dir, string name, float hour, StringBuilder csv)
        {
            Camera cam = Camera.main;
            if (cam == null || string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            cam.targetTexture = rt;
            cam.Render();
            sw.Stop();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(90));
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);

            if (csv != null)
            {
                int visRend = 0, visTris = 0;
                var mats = new HashSet<Material>();
                Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
                foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (r == null || !r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    visRend++;
                    if (r is MeshRenderer mr)
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null) visTris += mf.sharedMesh.triangles.Length / 3;
                    }
                    foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m);
                }
                csv.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0},Apple_M5_Desktop_Editor_Batchmode,{1:0.0},{2:0},{3:0.00},{4},{5},{6}",
                    name, hour, cam.fieldOfView, sw.Elapsed.TotalMilliseconds, visRend, visTris, mats.Count));
            }
        }

        private static IEnumerator Play_marinewakeqa()
        {
            _context = "wake_boot";
            string tag = Arg("-wakeTag", "before");
            string outJson = Arg("-wakeOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", $"marine_wake_qa_{tag}.json"));
            string shotsDir = Arg("-wakeShotsDir", "");

            var report = new MarineWakeQaReport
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
            yield return Tur2WaitSim(0.8f);

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null) { gpm.ApplyTier(GraphicsTier.High, false); report.graphicsTier = "High"; }
            else report.graphicsTier = QualitySettings.names[QualitySettings.GetQualityLevel()];

            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            yield return Tur2WaitSim(0.4f);

            var csv = new StringBuilder("shot,platform,hour,fov,render_ms,visible_renderers,visible_tris,visible_materials\n");

            // Inspect VisualEffectsManager & optional MarineWakeSystem via reflection (works identically in BEFORE & AFTER)
            var vfx = VisualEffectsManager.EnsureInstance();
            report.vfxManagerOrigin = vfx.transform.position;
            var ringPsField = typeof(VisualEffectsManager).GetField("_ringFlatPs", BindingFlags.NonPublic | BindingFlags.Instance);
            var splashPsField = typeof(VisualEffectsManager).GetField("_splashPs", BindingFlags.NonPublic | BindingFlags.Instance);
            var ringPs = ringPsField?.GetValue(vfx) as ParticleSystem;
            var splashPs = splashPsField?.GetValue(vfx) as ParticleSystem;
            if (ringPs != null)
            {
                report.ringFlatCullingMode = ringPs.main.cullingMode.ToString();
                report.ringFlatMaxParticles = ringPs.main.maxParticles;
                var pr = ringPs.GetComponent<ParticleSystemRenderer>();
                report.ringFlatRenderQueue = pr != null && pr.sharedMaterial != null ? pr.sharedMaterial.renderQueue : -1;
            }

            Type wakeSysType = typeof(VisualEffectsManager).Assembly.GetType("OurWorld.World.MarineWakeSystem");
            object GetWakeSys() => wakeSysType?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            int GetWakeVerts()
            {
                var ws = GetWakeSys();
                if (ws == null) return 0;
                return (int)(wakeSysType.GetProperty("ActiveVertexCount")?.GetValue(ws) ?? 0);
            }
            int GetWakeRibbons()
            {
                var ws = GetWakeSys();
                if (ws == null) return 0;
                return (int)(wakeSysType.GetProperty("ActiveRibbonCount")?.GetValue(ws) ?? 0);
            }
            int GetVesselSamples(Transform tr)
            {
                var ws = GetWakeSys();
                if (ws == null || tr == null) return 0;
                var m = wakeSysType.GetMethod("GetSampleCount", BindingFlags.Public | BindingFlags.Instance);
                return m != null ? (int)m.Invoke(ws, new object[] { tr }) : 0;
            }
            float GetVesselCurvature(Transform tr)
            {
                var ws = GetWakeSys();
                if (ws == null || tr == null) return 0f;
                var m = wakeSysType.GetMethod("MeasureTrailCurvature", BindingFlags.Public | BindingFlags.Instance);
                return m != null ? (float)m.Invoke(ws, new object[] { tr }) : 0f;
            }
            float GetVesselTrailWidth(Transform tr)
            {
                var ws = GetWakeSys();
                if (ws == null || tr == null) return 0f;
                var m = wakeSysType.GetMethod("GetMaxTrailHalfWidth", BindingFlags.Public | BindingFlags.Instance);
                return m != null ? (float)m.Invoke(ws, new object[] { tr }) * 2f : 0f;
            }
            bool GetVesselReverseFlag(Transform tr)
            {
                var ws = GetWakeSys();
                if (ws == null || tr == null) return false;
                var m = wakeSysType.GetMethod("IsLastEmissionReverse", BindingFlags.Public | BindingFlags.Instance);
                return m != null && (bool)m.Invoke(ws, new object[] { tr });
            }
            float GetVesselPropIntensity(Transform tr)
            {
                var ws = GetWakeSys();
                if (ws == null || tr == null) return 0f;
                var m = wakeSysType.GetMethod("GetProfilePropIntensity", BindingFlags.Public | BindingFlags.Instance);
                return m != null ? (float)m.Invoke(ws, new object[] { tr }) : 0f;
            }
            int GetParticlesAlive() => (ringPs != null ? ringPs.particleCount : 0) + (splashPs != null ? splashPs.particleCount : 0);

            var naval = NavalFleetManager.Instance;
            var input = InputHub.Instance;
            var vesselsField = typeof(NavalFleetManager).GetField("_vessels", BindingFlags.NonPublic | BindingFlags.Instance);
            var speedField = typeof(NavalFleetManager).GetField("_speed", BindingFlags.NonPublic | BindingFlags.Instance);
            var yawField = typeof(NavalFleetManager).GetField("_yaw", BindingFlags.NonPublic | BindingFlags.Instance);
            var syncCaptainMethod = typeof(NavalFleetManager).GetMethod("SyncCaptainOnBridge", BindingFlags.NonPublic | BindingFlags.Instance);
            var boardMethod = typeof(NavalFleetManager).GetMethod("BoardVessel", BindingFlags.Public | BindingFlags.Instance);

            NavalFleetManager.NavalVessel FindVessel(string idPrefix, MarineStyle? styleFilter = null)
            {
                var list = vesselsField?.GetValue(naval) as System.Collections.IList;
                if (list == null) return null;
                foreach (var obj in list)
                {
                    var v = obj as NavalFleetManager.NavalVessel;
                    if (v == null || v.Root == null) continue;
                    if (!string.IsNullOrEmpty(idPrefix) && v.Id.StartsWith(idPrefix, StringComparison.OrdinalIgnoreCase)) return v;
                }
                if (styleFilter.HasValue)
                {
                    foreach (var obj in list)
                    {
                        var v = obj as NavalFleetManager.NavalVessel;
                        if (v != null && v.Root != null && v.Style == styleFilter.Value) return v;
                    }
                }
                return null;
            }

            // =========================================================================
            // 1. FERRY SEQUENCE: IDLE -> ACCELERATING -> TURNING -> STOPPED DECAY -> REVERSE
            // =========================================================================
            _context = "wake_ferry_sequence";
            var ferry = FindVessel("harbor_uskudar_ferry", MarineStyle.Ferry);
            if (ferry != null && naval != null && boardMethod != null)
            {
                boardMethod.Invoke(naval, new object[] { ferry });
                // Place cleanly in open Bosphorus channel near Uskudar facing North (+Z) with room to accelerate & turn
                ferry.Root.SetPositionAndRotation(new Vector3(-625f, 0.10f, -240f), Quaternion.identity);
                yawField?.SetValue(naval, 0f);
                speedField?.SetValue(naval, 0f);
                syncCaptainMethod?.Invoke(naval, new object[] { Mode });
                input?.SetTouchMove(Vector2.zero);
                yield return Tur2WaitSim(1.0f);

                // Shot 1: Stationary Ferry (normal gameplay driving camera)
                int idleSamples = GetVesselSamples(ferry.Root);
                int idleParticles = GetParticlesAlive();
                report.stationaryEmitsZero = idleSamples == 0 && (wakeSysType != null || idleParticles == 0);
                CaptureLiveGameplayCam(shotsDir, "01_ferry_idle_pier_day", 14f, csv);

                // Accelerate straight ahead for 3.6s (real throttle input)
                input?.SetTouchMove(new Vector2(0f, 1f));
                yield return Tur2WaitSim(3.6f);
                report.accelSpeedMps = (float)(speedField?.GetValue(naval) ?? 0f);
                int accelVerts = GetWakeVerts();
                int accelSamples = GetVesselSamples(ferry.Root);
                int accelPart = GetParticlesAlive();
                report.wakeMeshPeakVertices = Mathf.Max(report.wakeMeshPeakVertices, accelVerts);
                report.wakeMeshPeakParticles = Mathf.Max(report.wakeMeshPeakParticles, accelPart);
                report.ferryWakeWidthM = GetVesselTrailWidth(ferry.Root);
                report.accelProducesWake = wakeSysType != null ? (accelVerts >= 24 && accelSamples >= 6) : (accelPart > 0);
                CaptureLiveGameplayCam(shotsDir, "02_ferry_accel_straight_day", 14f, csv);

                // Sharp starboard turn for 3.2s (verify world-space curved wake!)
                input?.SetTouchMove(new Vector2(0.85f, 0.92f));
                yield return Tur2WaitSim(3.2f);
                report.measuredTurnCurvatureM = GetVesselCurvature(ferry.Root);
                report.turnCurvesInWorldSpace = report.measuredTurnCurvatureM >= 0.85f;
                report.wakeMeshPeakVertices = Mathf.Max(report.wakeMeshPeakVertices, GetWakeVerts());
                CaptureLiveGameplayCam(shotsDir, "03_ferry_turn_curve_day", 14f, csv);

                // Cut throttle to 0 and brake to full stop -> verify emission halts & old wake decays naturally
                input?.SetTouchMove(Vector2.zero);
                speedField?.SetValue(naval, 0f);
                yield return Tur2WaitSim(0.45f);
                report.samplesAtStop = GetVesselSamples(ferry.Root);
                CaptureLiveGameplayCam(shotsDir, "04_ferry_stopped_decay_day", 14f, csv);
                yield return Tur2WaitSim(6.8f);
                report.samplesAfterDecay = GetVesselSamples(ferry.Root);
                report.stopStopsEmissionAndFades = report.samplesAtStop >= 4 && report.samplesAfterDecay < report.samplesAtStop;

                // Reverse gear test: hold reverse throttle (-1) for 2.8s
                input?.SetTouchMove(new Vector2(0f, -1f));
                yield return Tur2WaitSim(2.8f);
                report.reverseSpeedMps = (float)(speedField?.GetValue(naval) ?? 0f);
                report.reverseDirectionCorrect = report.reverseSpeedMps < -1.2f && GetVesselReverseFlag(ferry.Root);
                CaptureLiveGameplayCam(shotsDir, "05_ferry_reverse_day", 14f, csv);

                input?.SetTouchMove(Vector2.zero);
                naval.DockToNearestPier();
                yield return Tur2WaitSim(0.6f);
            }

            // =========================================================================
            // 2. SPEEDBOAT (NARROW LONG HIGH-SPEED WAKE)
            // =========================================================================
            _context = "wake_speedboat";
            var speedboat = FindVessel("harbor_marina_speedboat", MarineStyle.Speedboat);
            if (speedboat != null && naval != null && boardMethod != null)
            {
                boardMethod.Invoke(naval, new object[] { speedboat });
                // Give speedboat open water run in Bosphorus south channel so we see a long crisp planing V-wake!
                bool origMarina = speedboat.IsMarinaBasin;
                speedboat.IsMarinaBasin = false;
                speedboat.Root.SetPositionAndRotation(new Vector3(-655f, 0.08f, -310f), Quaternion.identity);
                yawField?.SetValue(naval, 0f);
                speedField?.SetValue(naval, 0f);
                syncCaptainMethod?.Invoke(naval, new object[] { Mode });
                input?.SetTouchMove(new Vector2(0f, 1f));
                yield return Tur2WaitSim(3.0f);
                report.speedboatWakeWidthM = GetVesselTrailWidth(speedboat.Root);
                report.wakeMeshPeakVertices = Mathf.Max(report.wakeMeshPeakVertices, GetWakeVerts());
                CaptureLiveGameplayCam(shotsDir, "06_speedboat_fast_day", 14f, csv);
                input?.SetTouchMove(Vector2.zero);
                speedboat.IsMarinaBasin = origMarina;
                naval.DockToNearestPier();
                yield return Tur2WaitSim(0.5f);
            }

            // =========================================================================
            // 3. SAILBOAT IN OPEN OCEAN (SOFT SILKY WAKE ON TOP OF 0.078m OCEAN SWELL)
            // =========================================================================
            _context = "wake_sailboat_ocean";
            var sailboat = FindVessel("harbor_east_sailboat", MarineStyle.Sailboat);
            if (sailboat != null && naval != null && boardMethod != null)
            {
                boardMethod.Invoke(naval, new object[] { sailboat });
                input?.SetTouchMove(new Vector2(0.2f, 1f));
                yield return Tur2WaitSim(3.5f);
                report.sailboatPropIntensity = GetVesselPropIntensity(sailboat.Root);
                CaptureLiveGameplayCam(shotsDir, "07_sailboat_ocean_swell_day", 14f, csv);
                input?.SetTouchMove(Vector2.zero);
                naval.DockToNearestPier();
                yield return Tur2WaitSim(0.5f);
            }

            report.vesselClassDifferentiationPassed =
                report.ferryWakeWidthM > report.speedboatWakeWidthM + 1.5f &&
                report.speedboatWakeWidthM > 1.2f &&
                report.sailboatPropIntensity > 0f && report.sailboatPropIntensity < 0.45f;

            // =========================================================================
            // 4. NPC BOSPHORUS FERRY AT NIGHT (22:00) FROM SHORE OVERLOOK
            // =========================================================================
            _context = "wake_npc_night";
            DayNightCycle.Instance?.SetTimeOfDay(22f);
            var npcFerry = FindVessel("sehirhatlari_vapur_1", MarineStyle.Ferry);
            if (npcFerry != null)
            {
                // Place player on Asian quay near the cruising NPC ferry so WestShoreIslandExpansion animates it!
                Vector3 fp = npcFerry.Root.position;
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-571f, 0.2f, Mathf.Clamp(fp.z, -300f, -60f))), Quaternion.Euler(0f, -90f, 0f));
                yield return Tur2WaitSim(2.5f);
                fp = npcFerry.Root.position;
                int npcActive = 0;
                var list = vesselsField?.GetValue(naval) as System.Collections.IList;
                if (list != null)
                {
                    foreach (var obj in list)
                    {
                        var v = obj as NavalFleetManager.NavalVessel;
                        if (v != null && v.IsTrafficShip && v.Root != null && GetVesselSamples(v.Root) >= 2)
                            npcActive++;
                    }
                }
                report.npcVesselsWithActiveWake = npcActive;
                report.npcFerryAndSeaTrafficWakePassed = npcActive >= 1;
                yield return Tur2CaptureGameplayShot(shotsDir, "08_npc_ferry_night",
                    new Vector3(-574f, 6.2f, fp.z - 22f), fp + Vector3.up * 1.5f, 58f, 22f, null);
            }
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            yield return Tur2WaitSim(0.4f);

            // =========================================================================
            // 5. FISHING SKIFF WAKE + FISHING REGRESSION
            // =========================================================================
            _context = "wake_fishing_skiff";
            var skiff = FishingSkiff.Instance;
            if (skiff != null)
            {
                bool boarded = skiff.Board();
                if (boarded)
                {
                    input?.SetTouchMove(new Vector2(0f, 1f));
                    yield return Tur2WaitSim(2.6f);
                    var skiffTr = typeof(FishingSkiff).GetField("_boat", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(skiff) as Transform;
                    int skiffSamples = GetVesselSamples(skiffTr);
                    input?.SetTouchMove(Vector2.zero);
                    yield return Tur2WaitSim(0.4f);
                    skiff.Return();
                    var loc = FishingCatalog.Location("skiff_coast");
                    report.fishingSkiffWakeAndRegressionPassed = (wakeSysType != null ? skiffSamples >= 3 : true) && loc != null;
                }
            }

            // =========================================================================
            // 6. DIVE CAMERA REGRESSION & MOBILE QUALITY TIER BUDGET CHECK
            // =========================================================================
            _context = "wake_dive_and_budget";
            var dive = DiveSystem.Instance;
            Mode.FootController.TeleportTo(new Vector3(-589f, -0.85f, -138f), Quaternion.Euler(0f, -120f, 0f));
            yield return Tur2WaitSim(0.6f);
            dive?.RequestDive();
            yield return Tur2WaitSim(1.2f);
            report.diveCameraRegressionPassed = dive != null && dive.IsDiving && DiveView.TryWater(Camera.main.transform.position, dive.SurfaceY, out _, out _);
            if (dive != null && dive.IsDiving) dive.LeaveWater();

            if (gpm != null && wakeSysType != null)
            {
                var ws = GetWakeSys();
                var maxSamplesProp = wakeSysType.GetProperty("CurrentMaxSamplesPerVessel", BindingFlags.Public | BindingFlags.Instance);
                if (ws != null && maxSamplesProp != null)
                {
                    gpm.ApplyTier(GraphicsTier.High, false);
                    yield return null;
                    report.highTierMaxRibbonSamples = (int)maxSamplesProp.GetValue(ws);
                    gpm.ApplyTier(GraphicsTier.Low, false);
                    yield return null;
                    report.lowTierMaxRibbonSamples = (int)maxSamplesProp.GetValue(ws);
                    report.lowTierBudgetScaled = report.lowTierMaxRibbonSamples > 0 && report.lowTierMaxRibbonSamples < report.highTierMaxRibbonSamples;
                    gpm.ApplyTier(GraphicsTier.High, false);
                }
                var liftProp = wakeSysType.GetProperty("WaterlineLiftM", BindingFlags.Public | BindingFlags.Static);
                if (liftProp != null) report.measuredWakeWaterOffsetM = (float)liftProp.GetValue(null);
                report.wakeMeshActiveRibbons = GetWakeRibbons();
            }

            // Pink / broken shader check
            int pink = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == null || mats[i].shader == null || !mats[i].shader.isSupported || mats[i].shader.name.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0)
                        pink++;
            }
            report.pinkOrBrokenMaterials = pink;
            report.consoleErrors = capturedErrors;

            if (capturedErrors.Count > 0) report.failureReasons.Add($"Console errors: {capturedErrors.Count}");
            if (pink > 0) report.failureReasons.Add($"Pink/broken materials: {pink}");
            if (!report.diveCameraRegressionPassed) report.failureReasons.Add("Dive camera regression failed");
            if (!report.fishingSkiffWakeAndRegressionPassed) report.failureReasons.Add("FishingSkiff wake/regression failed");
            if (tag == "after")
            {
                if (!report.stationaryEmitsZero) report.failureReasons.Add("Stationary vessel emitted wake");
                if (!report.accelProducesWake) report.failureReasons.Add("Accelerating ferry did not produce wake");
                if (!report.turnCurvesInWorldSpace) report.failureReasons.Add($"Turn curvature too low: {report.measuredTurnCurvatureM:0.2}m");
                if (!report.stopStopsEmissionAndFades) report.failureReasons.Add("Stop decay failed");
                if (!report.reverseDirectionCorrect) report.failureReasons.Add("Reverse gear wake failed");
                if (!report.vesselClassDifferentiationPassed) report.failureReasons.Add("Vessel class wake differentiation failed");
                if (!report.npcFerryAndSeaTrafficWakePassed) report.failureReasons.Add("NPC vessel wake failed");
                if (!report.lowTierBudgetScaled) report.failureReasons.Add("Low tier budget scaling failed");
            }
            report.passed = report.failureReasons.Count == 0;

            Application.logMessageReceived -= cb;
            if (!string.IsNullOrEmpty(shotsDir))
                File.WriteAllText(Path.Combine(shotsDir, $"render_metrics_{tag}_desktop_m5.csv"), csv.ToString());
            Directory.CreateDirectory(Path.GetDirectoryName(outJson));
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Debug.Log($"[MarineWakeQA] tag={tag} passed={report.passed} verts={report.wakeMeshPeakVertices} curve={report.measuredTurnCurvatureM:0.2}m npc={report.npcVesselsWithActiveWake}");
            yield return null;
        }
    }
}
#endif
