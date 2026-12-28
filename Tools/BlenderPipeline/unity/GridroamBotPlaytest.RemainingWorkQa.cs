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
        private sealed class LiveAssetEntry
        {
            public string modelName;
            public string category;
            public int instanceCount;
            public int lodCount;
            public int lod0Tris;
            public int lod1Tris;
            public int lod2Tris;
            public string sampleRegion;
            public string samplePos;
        }

        [Serializable]
        private sealed class LiveInventoryReport
        {
            public string timestampUtc;
            public int totalWorldKitInstances;
            public int uniqueWorldKitModels;
            public List<LiveAssetEntry> entries = new List<LiveAssetEntry>();
        }

        [Serializable]
        private sealed class RemainingWorkQaReport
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
            public int upgradedModelsWith3Lods;
            public bool citySidewalkWalkPassed;
            public bool districtPlazaWalkPassed;
            public bool farmYardWalkPassed;
            public bool farmGateTractorClearancePassed;
            public bool shopInteriorWalkPassed;
            public bool homeInteriorWalkPassed;
            public bool coastWalkPassed;
            public float maxWalkStepGapM;
        }

        private static string ClassifyZone(Vector3 p)
        {
            if (p.x < -510f) return "WestShore/Bosphorus";
            if (p.x > 140f && p.z > -70f && p.z < 90f) return "Aydos_Farm";
            if (p.x > 110f && p.z > 120f) return "Abdurrahmangazi_CivicSquare";
            if (p.x < -110f && p.z < -110f) return "Battalgazi_Bazaar";
            if (p.x < -110f && p.z > 110f) return "Hasanpasa_Park";
            if (p.z > 210f) return "MehmetAkif_North";
            if (p.z < -210f) return "Mimarsinan_South";
            if (Mathf.Abs(p.x) < 110f && Mathf.Abs(p.z) < 60f) return "Selman_Hamidiye_Center";
            return "City_Districts";
        }

        private static string ClassifyWorldKitCategory(string name)
        {
            if (name.StartsWith("City_", StringComparison.Ordinal)) return "City_Blocks";
            if (name.StartsWith("Dist_", StringComparison.Ordinal) || name.StartsWith("District_", StringComparison.Ordinal)) return "District_Public";
            if (name.StartsWith("Farm_", StringComparison.Ordinal)) return "Farm";
            if (name.StartsWith("Interior_", StringComparison.Ordinal) || name.StartsWith("Mall_", StringComparison.Ordinal)) return "Decor_Interior";
            if (name.StartsWith("Prop_", StringComparison.Ordinal) || name.StartsWith("Road_", StringComparison.Ordinal) ||
                name.StartsWith("Service_", StringComparison.Ordinal) || name.StartsWith("Street_", StringComparison.Ordinal) ||
                name.StartsWith("Beach_", StringComparison.Ordinal) || name.StartsWith("Fair_", StringComparison.Ordinal))
                return "Decor_StreetOutdoor";
            return "Other_WorldKit";
        }

        private static IEnumerator Play_remainingworkqa()
        {
            _context = "remwork_boot";
            string tag = Arg("-remTag", "before");
            string outJson = Arg("-remOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", $"remwork_qa_{tag}.json"));
            string invJson = Arg("-remInvOut", "");
            string shotsDir = Arg("-remShotsDir", "");

            var report = new RemainingWorkQaReport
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
            // 1. LIVE SCENE INVENTORY OF ALL WORLDKIT MODELS (INCLUDING INACTIVE/CULLED)
            // =========================================================================
            _context = "remwork_inventory";
            var allRends = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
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
            foreach (var lg in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (lg == null) continue;
                var lods = lg.GetLODs();
                if (lods.Length == 0 || !lods.Any(l => l.renderers != null && l.renderers.Any(rr => rr != null)) || float.IsNaN(lg.size) || lg.size <= 0.0001f)
                    badLod++;
            }
            report.pinkOrBrokenMaterials = pink;
            report.emptyMeshes = empty;
            report.invalidLodGroups = badLod;

            // Group WorldKit instances by canonical model stem
            var invMap = new Dictionary<string, LiveAssetEntry>(StringComparer.Ordinal);
            var countedRoots = new HashSet<int>();
            foreach (var mr in allRends)
            {
                if (mr == null || !WorldKit.IsKit(mr)) continue;
                Transform root = mr.transform;
                LODGroup lg = mr.GetComponentInParent<LODGroup>(true);
                if (lg != null) root = lg.transform;
                else if (root.parent != null && (root.name.EndsWith("_LOD0") || root.name.EndsWith("_LOD1") || root.name.EndsWith("_LOD2")))
                    root = root.parent;

                if (!countedRoots.Add(root.GetInstanceID())) continue;

                // Resolve canonical WorldKit asset name from mesh name or root name
                string stem = root.name.Replace("(Clone)", "").Trim();
                if (mr.TryGetComponent<MeshFilter>(out var mf0) && mf0.sharedMesh != null)
                {
                    string mn = mf0.sharedMesh.name;
                    int idx = mn.IndexOf("_LOD", StringComparison.OrdinalIgnoreCase);
                    if (idx > 0) stem = mn.Substring(0, idx);
                    else if (!string.IsNullOrEmpty(mn) && !mn.StartsWith("Cube") && !mn.StartsWith("Combined")) stem = mn;
                }

                if (!invMap.TryGetValue(stem, out LiveAssetEntry entry))
                {
                    int lc = 1, t0 = 0, t1 = 0, t2 = 0;
                    if (lg != null)
                    {
                        var lods = lg.GetLODs();
                        lc = lods.Length;
                        for (int li = 0; li < lods.Length && li < 3; li++)
                        {
                            int s = 0;
                            foreach (var rr in lods[li].renderers)
                                if (rr != null && rr.TryGetComponent<MeshFilter>(out var mfi) && mfi.sharedMesh != null)
                                    s += mfi.sharedMesh.triangles.Length / 3;
                            if (li == 0) t0 = s; else if (li == 1) t1 = s; else t2 = s;
                        }
                    }
                    else if (mr.TryGetComponent<MeshFilter>(out var mfi) && mfi.sharedMesh != null)
                    {
                        t0 = mfi.sharedMesh.triangles.Length / 3;
                    }
                    entry = new LiveAssetEntry
                    {
                        modelName = stem,
                        category = ClassifyWorldKitCategory(stem),
                        instanceCount = 0,
                        lodCount = lc,
                        lod0Tris = t0,
                        lod1Tris = t1,
                        lod2Tris = t2,
                        sampleRegion = ClassifyZone(root.position),
                        samplePos = Tur2Fmt(root.position)
                    };
                    invMap[stem] = entry;
                }
                entry.instanceCount++;
            }

            report.upgradedModelsWith3Lods = invMap.Values.Count(e => e.lodCount >= 3 && e.lod0Tris > e.lod1Tris && e.lod1Tris > e.lod2Tris && e.lod2Tris > 0);

            if (!string.IsNullOrEmpty(invJson))
            {
                var inv = new LiveInventoryReport
                {
                    timestampUtc = report.timestampUtc,
                    totalWorldKitInstances = invMap.Values.Sum(e => e.instanceCount),
                    uniqueWorldKitModels = invMap.Count,
                    entries = invMap.Values.OrderByDescending(e => e.instanceCount).ThenBy(e => e.modelName).ToList()
                };
                Directory.CreateDirectory(Path.GetDirectoryName(invJson) ?? ".");
                File.WriteAllText(invJson, JsonUtility.ToJson(inv, true));
            }

            // =========================================================================
            // 2. MATCHED DAY (14:00) & NIGHT (22:00) GAMEPLAY SHOTS (58° FOV)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "remwork_shots";
                Directory.CreateDirectory(shotsDir);
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                // Shot 1: City_* Residential Avenue (Hamidiye / Kuzeyyaka main boulevard looking along live City_* blocks)
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-118f, 0.1f, 52f)), Quaternion.Euler(0f, 35f, 0f));
                yield return Tur2WaitSim(0.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_city_blocks_day", new Vector3(-114f, 3.2f, 44f), new Vector3(-92f, 5.2f, 72f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_city_blocks_night", new Vector3(-114f, 3.2f, 44f), new Vector3(-92f, 5.2f, 72f), 58f, 22f, csv);

                // Shot 2: District Plaza (Abdurrahmangazi Kent Meydanı: Dist_CivicHall, Dist_Fountain, Dist_Apt*, Dist_Mosque)
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(172f, 0.1f, 178f)), Quaternion.Euler(0f, 20f, 0f));
                yield return Tur2WaitSim(0.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_district_plaza_day", new Vector3(166f, 3.4f, 168f), new Vector3(184f, 4.8f, 202f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_district_plaza_night", new Vector3(166f, 3.4f, 168f), new Vector3(184f, 4.8f, 202f), 58f, 22f, csv);

                // Shot 3: Aydos Çiftliği Yard (Farm_Gate, Farm_House, Farm_Barn, Farm_Silo, Farm_GreenhouseFrame, Farm_Well)
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(154f, 0.1f, 0f)), Quaternion.Euler(0f, 90f, 0f));
                yield return Tur2WaitSim(0.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_farm_yard_day", new Vector3(148f, 3.4f, -12f), new Vector3(182f, 3.2f, 6f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "03_farm_yard_night", new Vector3(148f, 3.4f, -12f), new Vector3(182f, 3.2f, 6f), 58f, 22f, csv);

                // Shot 4: Close-up Street & Shop Decor (Selman Sokağı + Shop 58 Interior Shelves/Fridge + Road Drains/Manhole)
                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(4.5f, 0.1f, 1.5f)), Quaternion.Euler(0f, 15f, 0f));
                yield return Tur2WaitSim(0.45f);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_decor_street_day", new Vector3(1.5f, 1.85f, -3.5f), new Vector3(9.5f, 1.55f, 5.5f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "04_decor_street_night", new Vector3(1.5f, 1.85f, -3.5f), new Vector3(9.5f, 1.55f, 5.5f), 58f, 22f, csv);

                // Shot 5: Park Simit Cart + Parasol + Street Decor (matched camera with BEFORE 05)
                yield return Tur2CaptureGameplayShot(shotsDir, "05_decor_shop_interior_day", new Vector3(10.8f, 1.65f, 6.2f), new Vector3(9.8f, 1.25f, 10.6f), 58f, 14f, csv);

                // Shot 6: Real Interior Close-Up (Home 48 Living Room: TurkishRugKilim, TurkishTeaTable, TvUnitVitrin, WindowCurtain)
                var teaTbl = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(r => r != null && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Interior_TurkishTeaTable", StringComparison.Ordinal));
                if (teaTbl != null)
                {
                    Vector3 tp = teaTbl.bounds.center;
                    yield return Tur2CaptureGameplayShot(shotsDir, "06_home_interior_decor_day", tp + new Vector3(-1.45f, 1.15f, -1.55f), tp + new Vector3(0.15f, 0.15f, 0.25f), 58f, 14f, csv);
                }

                // Shot 7: Real Shop Interior Close-Up (Interior_MarketShelf + Interior_DrinkFridge)
                var shelfMr = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                    .FirstOrDefault(r => r != null && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Interior_MarketShelf", StringComparison.Ordinal));
                if (shelfMr != null)
                {
                    Vector3 sp = shelfMr.bounds.center;
                    yield return Tur2CaptureGameplayShot(shotsDir, "07_shop_interior_shelves_day", sp + new Vector3(0.0f, 0.45f, -2.0f), sp + new Vector3(0.0f, 0.10f, 0.0f), 58f, 14f, csv);
                }

                File.WriteAllText(Path.Combine(shotsDir, $"render_metrics_{tag}_desktop_m5.csv"), csv.ToString());
            }

            // =========================================================================
            // 3. UNIFIED PLAYMODE WALK & INTERACTION VERIFICATION ACROSS ALL ZONES
            // =========================================================================
            _context = "remwork_walk_city";
            float maxGap = 0f;
            IEnumerator WalkCheck(Vector3 a, Vector3 b, float minMeters, Action<bool> onDone)
            {
                Vector3 ga = Tur2Ground(a);
                Vector3 gb = Tur2Ground(b);
                Mode.FootController.TeleportTo(ga, Quaternion.LookRotation(Vector3.ProjectOnPlane(gb - ga, Vector3.up).normalized));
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

            yield return WalkCheck(new Vector3(-118f, 0.1f, 44f), new Vector3(-118f, 0.1f, 58f), 7.0f, ok => report.citySidewalkWalkPassed = ok);
            _context = "remwork_walk_district";
            yield return WalkCheck(new Vector3(172f, 0.1f, 174f), new Vector3(172f, 0.1f, 188f), 7.0f, ok => report.districtPlazaWalkPassed = ok);
            _context = "remwork_walk_farm";
            yield return WalkCheck(new Vector3(156f, 0.15f, 0f), new Vector3(171f, 0.15f, 0f), 7.0f, ok => report.farmYardWalkPassed = ok);

            // Verify tractor passage clearance (3.4m wide x 2.9m tall) through Farm_Gate
            _context = "remwork_farm_gate_clearance";
            var farmGateMr = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(r => r != null && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Farm_Gate", StringComparison.Ordinal));
            if (farmGateMr != null)
            {
                Bounds gb = farmGateMr.bounds;
                Vector3 gateCenter = new Vector3(gb.center.x, gb.min.y + 1.55f, gb.center.z);
                bool blocked = Physics.CheckBox(gateCenter, new Vector3(1.65f, 1.35f, 0.45f), farmGateMr.transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                report.farmGateTractorClearancePassed = !blocked && gb.size.y >= 4.2f;
            }
            else
            {
                report.farmGateTractorClearancePassed = false;
            }

            // Walk into real Shop 58 (Bakkal) through its open doorway to the register trigger
            _context = "remwork_walk_shop";
            var shop58Trigger = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(c => c != null && c.isTrigger && c.gameObject.name.IndexOf("bakkal", StringComparison.OrdinalIgnoreCase) >= 0);
            if (shop58Trigger != null)
            {
                Vector3 tp = shop58Trigger.bounds.center;
                yield return WalkCheck(new Vector3(tp.x, 0.08f, tp.z - 4.2f), new Vector3(tp.x, 0.12f, tp.z - 0.3f), 2.2f, ok => report.shopInteriorWalkPassed = ok);
            }
            else
            {
                yield return WalkCheck(new Vector3(0.5f, 0.08f, 4.6f), new Vector3(0.5f, 0.12f, 8.2f), 2.2f, ok => report.shopInteriorWalkPassed = ok);
            }

            // Walk into Home 48 open doorway (x=-2.65, z=-1.2 -> +3.2)
            _context = "remwork_walk_home";
            yield return WalkCheck(new Vector3(-2.65f, 0.10f, -1.2f), new Vector3(-2.65f, 0.15f, 3.0f), 2.5f, ok => report.homeInteriorWalkPassed = ok);

            _context = "remwork_walk_coast";
            yield return WalkCheck(new Vector3(-548f, 0.40f, -174f), new Vector3(-548f, 0.40f, -162f), 5.0f, ok => report.coastWalkPassed = ok);

            report.maxWalkStepGapM = maxGap;

            Application.logMessageReceived -= cb;
            report.consoleErrors = capturedErrors;
            if (report.pinkOrBrokenMaterials > 0) report.failureReasons.Add($"Broken materials: {report.pinkOrBrokenMaterials}");
            if (report.emptyMeshes > 0) report.failureReasons.Add($"Empty meshes: {report.emptyMeshes}");
            if (report.invalidLodGroups > 0) report.failureReasons.Add($"Invalid LODGroups: {report.invalidLodGroups}");
            if (!report.citySidewalkWalkPassed) report.failureReasons.Add("City sidewalk walk failed");
            if (!report.districtPlazaWalkPassed) report.failureReasons.Add("District plaza walk failed");
            if (!report.farmYardWalkPassed) report.failureReasons.Add("Farm yard walk failed");
            if (!report.farmGateTractorClearancePassed) report.failureReasons.Add("Farm gate tractor clearance failed");
            if (!report.shopInteriorWalkPassed) report.failureReasons.Add("Shop interior walk failed");
            if (!report.homeInteriorWalkPassed) report.failureReasons.Add("Home interior walk failed");
            if (!report.coastWalkPassed) report.failureReasons.Add("Coast walk failed");
            if (report.consoleErrors.Count > 0) report.failureReasons.Add($"Console errors: {report.consoleErrors.Count}");

            report.passed = report.failureReasons.Count == 0;
            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[RemainingWorkQa:{tag}] passed={report.passed} 3lodModels={report.upgradedModelsWith3Lods} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
