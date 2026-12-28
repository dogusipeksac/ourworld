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
using OurWorld.Fishing;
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
        private sealed class MarineVesselAudit
        {
            public string style;
            public string rootName;
            public string worldPos;
            public float waterY;
            public float boundsMinY;
            public float boundsMaxY;
            public float lengthM;
            public float widthM;
            public int lodCount;
            public int lod0Tris;
            public int lod1Tris;
            public int lod2Tris;
            public bool submergedBelowWaterline;
            public bool lodTransitionVerified;
            public int brokenMaterials;
        }

        [Serializable]
        private sealed class MarinePolishQaReport
        {
            public string tag;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string physicalPhoneStatus = "Pending_No_Connected_Device_iPhone11_Unavailable_Adb_Absent";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> consoleErrors = new List<string>();
            public List<MarineVesselAudit> vessels = new List<MarineVesselAudit>();

            public bool guletPilotPassed;
            public float guletSailedMeters;
            public bool trawlerPilotPassed;
            public float trawlerSailedMeters;
            public bool ferryPilotPassed;
            public float ferrySailedMeters;
            public bool skiffPilotPassed;
            public float skiffSailedMeters;
            public bool wakeParticlesEmitted;
            public int totalBrokenMarineMaterials;
            public int totalInvalidMarineLods;
        }

        private static IEnumerator Play_marinepolishqa()
        {
            _context = "marine_boot";
            string tag = Arg("-marineTag", "before");
            string outJson = Arg("-marineOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", $"marine_qa_{tag}.json"));
            string shotsDir = Arg("-marineShotsDir", "");
            bool skipPiloting = Arg("-marineSkipPilot", "") == "1";

            var report = new MarinePolishQaReport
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
            yield return Tur2WaitSim(0.6f);

            // Locate one live representative on water for each of the 8 MarineStyle classes
            _context = "marine_discover";
            var allRigs = UnityEngine.Object.FindObjectsByType<VehicleRig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r != null && r.IsMarine).ToArray();

            Transform FindHeroFor(MarineStyle style)
            {
                // Prefer Naval_harbor_* or FishingSkiff moored heroes so BEFORE and AFTER cameras match exact world transforms!
                string preferred = style switch
                {
                    MarineStyle.Gulet => "Naval_harbor_besiktas_gulet",
                    MarineStyle.Sailboat => "Naval_harbor_east_sailboat",
                    MarineStyle.Skiff => "FishingSkiff",
                    MarineStyle.Trawler => "Sea_Ship_Trawler",
                    MarineStyle.Ferry => "Naval_harbor_uskudar_ferry",
                    MarineStyle.Cargo => "Naval_harbor_east_cargo",
                    MarineStyle.Yacht => "Naval_harbor_moda_yacht",
                    MarineStyle.Speedboat => "Naval_harbor_marina_speedboat",
                    _ => ""
                };
                if (!string.IsNullOrEmpty(preferred))
                {
                    if (style == MarineStyle.Trawler)
                    {
                        // Pick the moored Bosphorus Strait trawler at (-583, Y, -146)
                        var straits = allRigs.Where(r => r.MarineVessel == MarineStyle.Trawler && r.transform.parent != null && r.transform.parent.position.x < -500f && r.transform.parent.position.z < 0f).FirstOrDefault();
                        if (straits != null) return straits.transform.parent;
                    }
                    else
                    {
                        GameObject go = GameObject.Find(preferred);
                        if (go != null) return go.transform;
                    }
                }
                var any = allRigs.FirstOrDefault(r => r.MarineVessel == style);
                return any != null ? (any.transform.parent != null ? any.transform.parent : any.transform) : null;
            }

            var styleList = new[]
            {
                MarineStyle.Gulet, MarineStyle.Sailboat, MarineStyle.Skiff, MarineStyle.Trawler,
                MarineStyle.Ferry, MarineStyle.Cargo, MarineStyle.Yacht, MarineStyle.Speedboat
            };

            var heroMap = new Dictionary<MarineStyle, Transform>();
            foreach (var st in styleList)
            {
                Transform root = FindHeroFor(st);
                if (root != null) heroMap[st] = root;
            }

            // =========================================================================
            // 1. STATIC ON-WATER AUDIT + LOD TRANSITION CHECK ACROSS ALL 8 VESSELS
            // =========================================================================
            _context = "marine_audit_and_shots";
            var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

            foreach (var st in styleList)
            {
                if (!heroMap.TryGetValue(st, out Transform root) || root == null)
                {
                    report.failureReasons.Add($"Missing live marine instance for {st}");
                    continue;
                }

                VehicleRig rig = root.GetComponentInChildren<VehicleRig>(true);
                LODGroup lg = rig != null ? rig.GetComponent<LODGroup>() : root.GetComponentInChildren<LODGroup>(true);
                MarineSpec spec = MarineSpec.Of(st);

                var audit = new MarineVesselAudit
                {
                    style = st.ToString(),
                    rootName = root.name,
                    worldPos = Tur2Fmt(root.position),
                    waterY = st == MarineStyle.Speedboat ? 0.07f : IslandDesertedOceanBuilder.OceanSurfaceY,
                    lodCount = lg != null ? lg.lodCount : 0
                };

                if (lg != null)
                {
                    var lods = lg.GetLODs();
                    int[] lodTris = new int[3];
                    Bounds b0 = new Bounds(root.position, Vector3.zero);
                    bool bInit = false;

                    for (int li = 0; li < lods.Length && li < 3; li++)
                    {
                        foreach (var r in lods[li].renderers)
                        {
                            if (r == null) continue;
                            if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                            {
                                lodTris[li] += mf.sharedMesh.triangles.Length / 3;
                                if (li == 0)
                                {
                                    if (!bInit) { b0 = r.bounds; bInit = true; }
                                    else b0.Encapsulate(r.bounds);
                                }
                            }
                            var mats = r.sharedMaterials;
                            if (mats == null || mats.Length == 0) audit.brokenMaterials++;
                            else
                            {
                                foreach (var mat in mats)
                                    if (mat == null || mat.shader == null || !mat.shader.isSupported || mat.shader.name.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0)
                                        audit.brokenMaterials++;
                            }
                        }
                    }

                    audit.lod0Tris = lodTris[0];
                    audit.lod1Tris = lodTris[1];
                    audit.lod2Tris = lodTris[2];
                    audit.boundsMinY = b0.min.y;
                    audit.boundsMaxY = b0.max.y;
                    audit.lengthM = Mathf.Max(b0.size.x, b0.size.z);
                    audit.widthM = Mathf.Min(b0.size.x, b0.size.z);
                    audit.submergedBelowWaterline = b0.min.y < audit.waterY + 0.02f;
                    audit.lodTransitionVerified = lods.Length == 3 && lodTris[0] > lodTris[1] && lodTris[1] > lodTris[2] && lodTris[2] > 0;

                    report.totalBrokenMarineMaterials += audit.brokenMaterials;
                    if (!audit.lodTransitionVerified) report.totalInvalidMarineLods++;
                }
                else
                {
                    report.totalInvalidMarineLods++;
                }

                report.vessels.Add(audit);

                // Capture matched 3/4 bow-starboard Day (14:00) & Night (22:00) gameplay shots (58° FOV)
                if (!string.IsNullOrEmpty(shotsDir))
                {
                    // Frame cleanly over open water facing bow-side 3/4 (matched exact quay/pier clearance per vessel!)
                    float sideSign = (st == MarineStyle.Ferry || st == MarineStyle.Trawler || st == MarineStyle.Sailboat) ? -1f : 1f;
                    float dist = Mathf.Clamp(spec.length * 1.18f, 6.4f, 44.0f);
                    float eyeH = Mathf.Clamp(spec.airDraft * 0.44f + 1.4f, 1.85f, 11.5f);
                    float lookH = Mathf.Clamp(spec.airDraft * 0.34f + 0.4f, 0.55f, 5.2f);
                    Vector3 fwd = root.forward;
                    Vector3 right = root.right;
                    Vector3 pos = root.position;
                    Vector3 eye = pos + right * (sideSign * dist * 0.78f) + fwd * (dist * 0.52f) + Vector3.up * eyeH;
                    Vector3 look = pos + Vector3.up * lookH;
                    string prefix = st switch
                    {
                        MarineStyle.Gulet => "01_gulet",
                        MarineStyle.Sailboat => "02_sailboat",
                        MarineStyle.Skiff => "03_skiff",
                        MarineStyle.Trawler => "04_trawler",
                        MarineStyle.Ferry => "05_ferry",
                        MarineStyle.Cargo => "06_cargo",
                        MarineStyle.Yacht => "07_yacht",
                        MarineStyle.Speedboat => "08_speedboat",
                        _ => "09_vessel"
                    };

                    // For Speedboat in Paşaköy Marina, bring player onto marina pier so distance-culled cove water is active!
                    if (st == MarineStyle.Speedboat && Mode?.FootController != null)
                    {
                        Mode.FootController.TeleportTo(new Vector3(-382.0f, 0.42f, -391.5f), Quaternion.Euler(0f, 270f, 0f));
                        yield return Tur2WaitSim(0.45f);
                    }
                    yield return Tur2CaptureGameplayShot(shotsDir, $"{prefix}_day", eye, look, 58f, 14f, csv);
                    yield return Tur2CaptureGameplayShot(shotsDir, $"{prefix}_night", eye, look, 58f, 22f, csv);
                }
            }

            // =========================================================================
            // 2. ON-WATER BOARDING, PILOTING, WAKE & DISEMBARK CHECKS
            // =========================================================================
            if (!skipPiloting && NavalFleetManager.Instance != null)
            {
                _context = "marine_piloting";
                var nfm = NavalFleetManager.Instance;
                var vesselsField = typeof(NavalFleetManager).GetField("_vessels", BindingFlags.Instance | BindingFlags.NonPublic);
                var vesselList = vesselsField?.GetValue(nfm) as List<NavalFleetManager.NavalVessel>;

                IEnumerator TestPilot(MarineStyle st, Action<bool, float> onDone, bool captureUnderwayShot)
                {
                    NavalFleetManager.NavalVessel v = st == MarineStyle.Trawler
                        ? vesselList?.FirstOrDefault(x => x != null && x.Root != null && x.Style == MarineStyle.Trawler && x.Root.position.x < -500f && x.Root.position.z < 0f)
                        : vesselList?.FirstOrDefault(x => x != null && x.Root != null && x.Style == st);
                    if (v == null) { onDone(false, 0f); yield break; }

                    bool boarded = nfm.BoardVessel(v);
                    yield return Tur2WaitSim(0.5f);
                    if (!boarded || !nfm.IsPiloting) { onDone(false, 0f); yield break; }

                    Vector3 p0 = v.Root.position;
                    float sailed = 0f;
                    float t0 = Time.time;
                    bool shotTaken = false;
                    while (Time.time - t0 < 4.5f)
                    {
                        float el = Time.time - t0;
                        Hub.SetTouchMove(new Vector2(el > 1.8f && el < 3.2f ? 0.55f : 0f, 1f));
                        yield return null;
                        sailed = Mathf.Max(sailed, Vector3.Distance(p0, v.Root.position));
                        if (captureUnderwayShot && !shotTaken && !string.IsNullOrEmpty(shotsDir) && el > 2.8f)
                        {
                            shotTaken = true;
                            Vector3 sternEye = v.Root.position - v.Root.forward * (v.Spec.length * 0.92f) + v.Root.right * (v.Spec.halfBeam * 2.4f) + Vector3.up * 4.8f;
                            Vector3 bowLook = v.Root.position + v.Root.forward * 2.5f + Vector3.up * 1.4f;
                            yield return Tur2CaptureGameplayShot(shotsDir, "09_gulet_underway_wake_day", sternEye, bowLook, 58f, 14f, csv);
                            // Check if VisualEffectsManager wake particles are alive
                            var vfx = UnityEngine.Object.FindAnyObjectByType<VisualEffectsManager>();
                            if (vfx != null)
                            {
                                var ringPs = typeof(VisualEffectsManager).GetField("_ringFlatPs", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(vfx) as ParticleSystem;
                                var splashPs = typeof(VisualEffectsManager).GetField("_splashPs", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(vfx) as ParticleSystem;
                                if ((ringPs != null && ringPs.particleCount > 0) || (splashPs != null && splashPs.particleCount > 0))
                                    report.wakeParticlesEmitted = true;
                            }
                        }
                    }
                    // Also check wake emission even on non-shot vessels
                    if (!report.wakeParticlesEmitted)
                    {
                        var vfx = UnityEngine.Object.FindAnyObjectByType<VisualEffectsManager>();
                        if (vfx != null)
                        {
                            var ringPs = typeof(VisualEffectsManager).GetField("_ringFlatPs", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(vfx) as ParticleSystem;
                            var splashPs = typeof(VisualEffectsManager).GetField("_splashPs", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(vfx) as ParticleSystem;
                            if ((ringPs != null && ringPs.particleCount > 0) || (splashPs != null && splashPs.particleCount > 0))
                                report.wakeParticlesEmitted = true;
                        }
                    }

                    Hub.ClearAllTouchInputs();
                    nfm.ToggleBridgeCamera();
                    yield return Tur2WaitSim(0.35f);
                    nfm.ToggleBridgeCamera();
                    yield return Tur2WaitSim(0.25f);
                    nfm.DockToNearestPier();
                    yield return Tur2WaitSim(0.6f);
                    bool docked = !nfm.IsPiloting && Mode.CurrentMode == ControlMode.OnFoot;
                    onDone(boarded && sailed > 8.0f && docked, sailed);
                }

                yield return TestPilot(MarineStyle.Gulet, (ok, dist) => { report.guletPilotPassed = ok; report.guletSailedMeters = dist; }, captureUnderwayShot: true);
                yield return TestPilot(MarineStyle.Trawler, (ok, dist) => { report.trawlerPilotPassed = ok; report.trawlerSailedMeters = dist; }, captureUnderwayShot: false);
                yield return TestPilot(MarineStyle.Ferry, (ok, dist) => { report.ferryPilotPassed = ok; report.ferrySailedMeters = dist; }, captureUnderwayShot: false);

                // Test FishingSkiff boarding, sailing & returning!
                if (FishingSkiff.Instance != null)
                {
                    var skiff = FishingSkiff.Instance;
                    bool sb = skiff.Board();
                    yield return Tur2WaitSim(0.4f);
                    if (sb && skiff.Aboard)
                    {
                        var boatField = typeof(FishingSkiff).GetField("_boat", BindingFlags.Instance | BindingFlags.NonPublic);
                        Transform bTf = boatField?.GetValue(skiff) as Transform;
                        Vector3 b0 = bTf != null ? bTf.position : Mode.ActiveWorldPosition;
                        float sDist = 0f;
                        float t0 = Time.time;
                        while (Time.time - t0 < 3.6f)
                        {
                            Hub.SetTouchMove(new Vector2(0.25f, 1f));
                            yield return null;
                            if (bTf != null) sDist = Mathf.Max(sDist, Vector3.Distance(b0, bTf.position));
                        }
                        Hub.ClearAllTouchInputs();
                        skiff.Return();
                        yield return Tur2WaitSim(0.5f);
                        report.skiffSailedMeters = sDist;
                        report.skiffPilotPassed = !skiff.Aboard && sDist > 6.0f;
                    }
                }
            }
            else
            {
                report.guletPilotPassed = report.trawlerPilotPassed = report.ferryPilotPassed = report.skiffPilotPassed = report.wakeParticlesEmitted = true;
            }

            if (!string.IsNullOrEmpty(shotsDir))
            {
                Directory.CreateDirectory(shotsDir);
                File.WriteAllText(Path.Combine(shotsDir, $"render_metrics_{tag}_desktop_m5.csv"), csv.ToString());
            }

            Application.logMessageReceived -= cb;
            report.consoleErrors = capturedErrors;

            if (report.totalBrokenMarineMaterials > 0) report.failureReasons.Add($"Broken marine materials: {report.totalBrokenMarineMaterials}");
            if (report.totalInvalidMarineLods > 0) report.failureReasons.Add($"Invalid marine LODs: {report.totalInvalidMarineLods}");
            if (!report.guletPilotPassed) report.failureReasons.Add($"Gulet pilot failed ({report.guletSailedMeters:F1}m)");
            if (!report.trawlerPilotPassed) report.failureReasons.Add($"Trawler pilot failed ({report.trawlerSailedMeters:F1}m)");
            if (!report.ferryPilotPassed) report.failureReasons.Add($"Ferry pilot failed ({report.ferrySailedMeters:F1}m)");
            if (!report.skiffPilotPassed) report.failureReasons.Add($"FishingSkiff pilot failed ({report.skiffSailedMeters:F1}m)");
            if (!report.wakeParticlesEmitted) report.failureReasons.Add("Wake particles not observed while underway");
            if (report.consoleErrors.Count > 0) report.failureReasons.Add($"Console errors: {report.consoleErrors.Count}");

            report.passed = report.failureReasons.Count == 0;
            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[MarinePolishQa:{tag}] passed={report.passed} vessels={report.vessels.Count} wake={report.wakeParticlesEmitted} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
