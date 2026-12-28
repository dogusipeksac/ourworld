#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [Serializable]
        private sealed class FinalPolishQaReport
        {
            public string tag;
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string physicalPhoneStatus = "Pending_No_Connected_Device_iPhone11_Unavailable_Adb_Absent";
            public string graphicsTier;
            public bool passed;
            public List<string> failureReasons = new List<string>();
            public List<string> consoleErrors = new List<string>();
            public int totalActiveRenderers;
            public int pinkOrBrokenMaterials;
            public int emptyMeshes;
            public int invalidLodGroups;
            public int modelsWith3Lods;
            public bool hasanpasaWalkPassed;
            public bool hasanpasaKioskInteractionPassed;
            public string hasanpasaKioskPrompt;
            public float hasanpasaBushKioskDistanceM;
            public bool hamidiyeWalkPassed;
            public bool mallInteriorWalkPassed;
            public bool coastFairWalkPassed;
            public bool serviceBayWalkPassed;
            public float maxWalkStepGapM;
        }

        private static IEnumerator Play_finalpolishqa()
        {
            _context = "fp_boot";
            string tag = Arg("-fpTag", "before");
            string outJson = Arg("-fpOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", $"finalpolish_qa_{tag}.json"));
            string shotsDir = Arg("-fpShotsDir", "");

            var report = new FinalPolishQaReport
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

            // =========================================================================
            // 1. RENDERER / MATERIAL / LOD AUDIT
            // =========================================================================
            _context = "fp_audit";
            var activeRends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.totalActiveRenderers = activeRends.Length;

            int pink = 0, empty = 0, badLod = 0;
            foreach (var r in activeRends)
            {
                if (r == null || !r.enabled) continue;
                if (r is MeshRenderer mr && mr.TryGetComponent<MeshFilter>(out var mf) && (mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0))
                    empty++;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) { pink++; continue; }
                for (int m = 0; m < mats.Length; m++)
                    if (mats[m] == null || mats[m].shader == null || !mats[m].shader.isSupported || mats[m].shader.name.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0)
                        pink++;
            }

            var threeLodModels = new HashSet<string>(StringComparer.Ordinal);
            foreach (var lg in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (lg == null) continue;
                var lods = lg.GetLODs();
                if (lg.gameObject.activeInHierarchy && (lods.Length == 0 || !lods.Any(l => l.renderers != null && l.renderers.Any(rr => rr != null)) || float.IsNaN(lg.size) || lg.size <= 0.0001f))
                    badLod++;
                if (lods.Length >= 3)
                {
                    var mr0 = lods[0].renderers?.FirstOrDefault(x => x != null) as MeshRenderer;
                    if (mr0 != null && WorldKit.IsKit(mr0) && mr0.TryGetComponent<MeshFilter>(out var mf0) && mf0.sharedMesh != null)
                    {
                        string mn = mf0.sharedMesh.name;
                        int idx = mn.IndexOf("_LOD", StringComparison.OrdinalIgnoreCase);
                        threeLodModels.Add(idx > 0 ? mn.Substring(0, idx) : mn);
                    }
                }
            }
            report.pinkOrBrokenMaterials = pink;
            report.emptyMeshes = empty;
            report.invalidLodGroups = badLod;
            report.modelsWith3Lods = threeLodModels.Count;

            // Measure real clearance between Hasanpasa TeaKiosk (-168, 194) and nearest shrub/bush
            var kioskGo = GameObject.Find("Kiosk_district_hasanpasa_kiosk");
            float minBushDist = 999f;
            if (kioskGo != null)
            {
                Vector3 kp = kioskGo.transform.position;
                foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (t != null && (t.name.IndexOf("OW_BushCluster", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("TR_Shrub", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        float dist = Vector2.Distance(new Vector2(kp.x, kp.z), new Vector2(t.position.x, t.position.z));
                        if (dist > 0.1f && dist < minBushDist) minBushDist = dist;
                    }
                }
            }
            report.hasanpasaBushKioskDistanceM = minBushDist < 900f ? minBushDist : -1f;

            // =========================================================================
            // 2. MATCHED DAY (14:00) & NIGHT (22:00) GAMEPLAY SHOTS (58° FOV)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "fp_shots";
                Directory.CreateDirectory(shotsDir);
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                // Shot 1: Hasanpaşa Millet Parkı (Dist_TeaKiosk, moved OW_BushCluster, Dist_Fitness, Dist_Playground, Dist_Apt*)
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-164f, 0.1f, 189f)), Quaternion.Euler(0f, -35f, 0f));
                yield return Tur2WaitSim(0.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_hasanpasa_kiosk_day", new Vector3(-161f, 2.4f, 188f), new Vector3(-172f, 1.8f, 200f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_hasanpasa_kiosk_night", new Vector3(-161f, 2.4f, 188f), new Vector3(-172f, 1.8f, 200f), 58f, 22f, csv);

                // Shot 2: Hamidiye Avenue (Hamidiye_SeyyidKutupApt, FatihCommercialBlock, PetrolYoluBrandaBlock, Sultanbeyli_Balcony_*)
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-28f, 0.1f, -34f)), Quaternion.Euler(0f, 30f, 0f));
                yield return Tur2WaitSim(0.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_hamidiye_avenue_day", new Vector3(-34f, 3.2f, -40f), new Vector3(-10f, 5.2f, -14f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_hamidiye_avenue_night", new Vector3(-34f, 3.2f, -40f), new Vector3(-10f, 5.2f, -14f), 58f, 22f, csv);

                // Shot 3: Kuzey Plaza Mall Interior (Mall_Chair, Mall_Table, Mall_Planter, Mall_Escalator, Mall_Column, Mall_Counter)
                Vector3 mallCenter = KuzeyPlazaMallBuilder.MallCenter;
                Mode.FootController.TeleportTo(Tur2Ground(mallCenter + new Vector3(2f, 0.2f, -8f)), Quaternion.identity);
                yield return Tur2WaitSim(1.0f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_mall_interior_day", mallCenter + new Vector3(0f, 2.4f, -13f), mallCenter + new Vector3(0f, 1.8f, 4f), 58f, 14f, csv);

                // Shot 4: Coastal Fair, Beach & Bosphorus Islets (Fair_Stage, Fair_WheelRing, Beach_Bar/Cabin/Tower/Pedalo, Nat_Islet)
                var fairStage = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(r => r != null && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Fair_WheelBase", StringComparison.Ordinal));
                Vector3 fairTarget = fairStage != null ? fairStage.bounds.center : new Vector3(-420f, 4f, -260f);
                Mode.FootController.TeleportTo(Tur2Ground(fairTarget + new Vector3(24f, 0.2f, -16f)), Quaternion.Euler(0f, -45f, 0f));
                yield return Tur2WaitSim(0.55f);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_fair_beach_day", fairTarget + new Vector3(28f, 4.2f, -22f), fairTarget + new Vector3(0f, 5.5f, 0f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_fair_beach_night", fairTarget + new Vector3(28f, 4.2f, -22f), fairTarget + new Vector3(0f, 5.5f, 0f), 58f, 22f, csv);

                // Shot 5: Service / Repair Bay (Service_Repair*, Service_OwnBay, LiftFrame, ToolChest, TyreStack, Drum, Bench)
                var liftMr = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(r => r != null && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Service_LiftFrame", StringComparison.Ordinal));
                Vector3 svcTarget = liftMr != null ? liftMr.bounds.center : new Vector3(115f, 1.4f, -52f);
                Mode.FootController.TeleportTo(Tur2Ground(svcTarget + new Vector3(0f, 0.2f, -9f)), Quaternion.identity);
                yield return Tur2WaitSim(0.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "05_service_bay_day", svcTarget + new Vector3(-5.5f, 2.4f, -10.5f), svcTarget + new Vector3(0.5f, 1.4f, 0.5f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "05_service_bay_night", svcTarget + new Vector3(-5.5f, 2.4f, -10.5f), svcTarget + new Vector3(0.5f, 1.4f, 0.5f), 58f, 22f, csv);

                File.WriteAllText(Path.Combine(shotsDir, $"render_metrics_{tag}_desktop_m5.csv"), csv.ToString());
            }

            // =========================================================================
            // 3. PLAYMODE WALK & INTERACTION VERIFICATION (INCLUDING HASANPASA KIOSK)
            // =========================================================================
            float maxGap = 0f;
            IEnumerator WalkCheck(Vector3 a, Vector3 b, float minMeters, Action<bool> onDone)
            {
                Vector3 ga = Tur2Ground(a);
                Vector3 gb = Tur2Ground(b);
                Vector3 dir = Vector3.ProjectOnPlane(gb - ga, Vector3.up);
                Quaternion rot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized) : Quaternion.identity;
                Mode.FootController.TeleportTo(ga, rot);
                yield return Tur2WaitSim(0.4f);
                float walked = 0f;
                Vector3 prev = Mode.ActiveWorldPosition;
                yield return Tur2WalkWithInput(gb, 0.55f, 7.5f, d =>
                {
                    walked += d;
                    maxGap = Mathf.Max(maxGap, Mathf.Abs(Mode.ActiveWorldPosition.y - prev.y));
                    prev = Mode.ActiveWorldPosition;
                });
                onDone(walked >= minMeters);
            }

            // 3A. Hasanpaşa Millet Parkı walkway + real Dist_TeaKiosk interaction!
            _context = "fp_hasanpasa_walk_and_kiosk";
            // Walk along the southern jogging track past the kiosk front (-174, 191.5) -> (-165.5, 191.5)
            yield return WalkCheck(new Vector3(-174.5f, 0.12f, 191.2f), new Vector3(-165.5f, 0.12f, 191.2f), 5.5f, ok => report.hasanpasaWalkPassed = ok);

            // Walk right up to district_hasanpasa_kiosk interactable trigger & verify prompt + real use!
            Mode.RefreshInteractablesCache();
            var kioskTrig = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t != null && string.Equals(t.InteractableId, "district_hasanpasa_kiosk", StringComparison.OrdinalIgnoreCase));
            if (kioskTrig != null)
            {
                Vector3 kPos = kioskTrig.transform.position;
                Vector3 approach = new Vector3(kPos.x, 0.12f, kPos.z - 2.6f);
                Mode.FootController.TeleportTo(Tur2Ground(approach), Quaternion.LookRotation(Vector3.ProjectOnPlane(kPos - approach, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);
                yield return Tur2WalkWithInput(new Vector3(kPos.x, 0.12f, kPos.z - 0.8f), 0.7f, 4.5f, _ => { });
                yield return Tur2FaceWithMicroInput(kPos, 0.25f);
                Mode.RefreshInteractablesCache();
                yield return Tur2WaitSim(0.35f);
                var active = Mode.NearestInteractable;
                if (active != null && string.Equals(active.InteractableId, "district_hasanpasa_kiosk", StringComparison.OrdinalIgnoreCase))
                {
                    report.hasanpasaKioskPrompt = active.GetLocalizedPrompt();
                    if (SaveManager.Instance != null && SaveManager.Instance.Data.money < 100) SaveManager.Instance.AddMoney(200);
                    int moneyBefore = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    Hub.TriggerTouchInteract();
                    yield return Tur2WaitSim(1.2f);
                    int moneyAfter = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    report.hasanpasaKioskInteractionPassed = !string.IsNullOrEmpty(report.hasanpasaKioskPrompt) && (moneyAfter < moneyBefore || Mode.IsModalLocked);
                    yield return CloseEverything();
                }
            }

            // 3B. Hamidiye Avenue sidewalk/boulevard walk (open road outside the sports pitch fence)
            _context = "fp_hamidiye_walk";
            yield return WalkCheck(new Vector3(-12f, 0.1f, -4f), new Vector3(2f, 0.1f, -4f), 8.0f, ok => report.hamidiyeWalkPassed = ok);

            // 3C. Kuzey Plaza Mall interior walk
            _context = "fp_mall_walk";
            Vector3 mc = KuzeyPlazaMallBuilder.MallCenter;
            yield return WalkCheck(mc + new Vector3(0f, 0.2f, -10f), mc + new Vector3(0f, 0.2f, 2f), 6.0f, ok => report.mallInteriorWalkPassed = ok);

            // 3D. Coastal Fair / Beach walk
            _context = "fp_coast_fair_walk";
            yield return WalkCheck(new Vector3(-548f, 0.4f, -174f), new Vector3(-548f, 0.4f, -162f), 5.0f, ok => report.coastFairWalkPassed = ok);

            // 3E. Service bay walk
            _context = "fp_service_walk";
            var liftCheck = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(r => r != null && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Service_LiftFrame", StringComparison.Ordinal));
            Vector3 sp = liftCheck != null ? liftCheck.bounds.center : new Vector3(115f, 0.1f, -52f);
            yield return WalkCheck(new Vector3(sp.x - 5f, 0.1f, sp.z - 8f), new Vector3(sp.x + 5f, 0.1f, sp.z - 8f), 5.0f, ok => report.serviceBayWalkPassed = ok);

            report.maxWalkStepGapM = maxGap;

            Application.logMessageReceived -= cb;
            report.consoleErrors = capturedErrors;
            if (report.pinkOrBrokenMaterials > 0) report.failureReasons.Add($"Broken materials: {report.pinkOrBrokenMaterials}");
            if (report.emptyMeshes > 0) report.failureReasons.Add($"Empty meshes: {report.emptyMeshes}");
            if (report.invalidLodGroups > 0) report.failureReasons.Add($"Invalid LODGroups: {report.invalidLodGroups}");
            if (report.hasanpasaBushKioskDistanceM > 0f && report.hasanpasaBushKioskDistanceM < 3.5f)
                report.failureReasons.Add($"Hasanpasa bush still too close to kiosk: {report.hasanpasaBushKioskDistanceM:F2}m");
            if (!report.hasanpasaWalkPassed) report.failureReasons.Add("Hasanpasa park walk failed");
            if (!report.hasanpasaKioskInteractionPassed) report.failureReasons.Add("Hasanpasa kiosk interaction failed");
            if (!report.hamidiyeWalkPassed) report.failureReasons.Add("Hamidiye avenue walk failed");
            if (!report.mallInteriorWalkPassed) report.failureReasons.Add("Mall interior walk failed");
            if (!report.coastFairWalkPassed) report.failureReasons.Add("Coast/fair walk failed");
            if (!report.serviceBayWalkPassed) report.failureReasons.Add("Service bay walk failed");
            if (report.consoleErrors.Count > 0) report.failureReasons.Add($"Console errors: {report.consoleErrors.Count}");

            report.passed = report.failureReasons.Count == 0;
            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[FinalPolishQa:{tag}] passed={report.passed} 3lod={report.modelsWith3Lods} bushDist={report.hasanpasaBushKioskDistanceM:F2}m kioskOk={report.hasanpasaKioskInteractionPassed} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
