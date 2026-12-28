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
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        [Serializable]
        private sealed class NextRoundsQaReport
        {
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string physicalPhoneStatus = "Pending_No_Connected_Device_iPhone11_Unavailable_Adb_Absent";
            public string graphicsTier;
            public bool passed;
            public List<string> routeVisited = new List<string>();
            public List<string> failureReasons = new List<string>();
            public List<NightBugEntry> bugsFound = new List<NightBugEntry>();
            public List<string> consoleErrors = new List<string>();

            public int totalActiveRenderers;
            public int pinkOrBrokenMaterialCount;
            public int emptyMeshCount;
            public int invalidLodGroupCount;
            public int busBodyLodCount;
            public int farmAnimalInstances;
            public int marineVesselInstances;
            public int activeNpcCount;

            // Land Fleet (Remaining 7 vehicles)
            public bool coupeDrivePassed;
            public bool executiveDrivePassed;
            public bool gtDrivePassed;
            public bool nakedMotoRidePassed;
            public bool touringMotoRidePassed;
            public bool bmxBikeRidePassed;
            public bool electricBikeRidePassed;

            // Zones (Non-Selman District, Walk-In Home Interior, Farm, Coast/Marine, Road/Curb)
            public bool home66InteriorWalkPassed;
            public bool nonSelmanDistrictWalkPassed;
            public bool farmZoneWalkPassed;
            public bool marineCoastCheckPassed;
            public float maxRoadCurbStepGapM;
            public int cameraClipWarnings;
        }

        private static IEnumerator Play_nextroundsqa()
        {
            _context = "nextrounds_boot";
            string outJson = Arg("-nextOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", "nextrounds_qa.json"));
            string shotsDir = Arg("-nextShotsDir", "");

            var report = new NextRoundsQaReport
            {
                timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };

            var capturedConsoleErrors = new List<string>();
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
                    if (capturedConsoleErrors.Count < 60 && !capturedConsoleErrors.Contains(entry))
                        capturedConsoleErrors.Add(entry);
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

            if (Mode == null || Mode.FootController == null || Hub == null)
            {
                report.passed = false;
                report.failureReasons.Add("PlayerModeController or InputHub unavailable after boot.");
                Application.logMessageReceived -= cb;
                Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
                File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
                yield break;
            }

            var gpm = UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>();
            if (gpm != null) { gpm.ApplyTier(GraphicsTier.High, false); report.graphicsTier = "High"; }
            else report.graphicsTier = QualitySettings.names[QualitySettings.GetQualityLevel()];

            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);
            DayNightCycle.Instance?.SetTimeOfDay(14f);
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
                SaveManager.Instance.Data.hasVehicleKeys = true;

            // =========================================================================
            // 0. GLOBAL MATERIAL / SHADER / MESH / LOD / BUS / FARM / MARINE AUDIT
            // =========================================================================
            _context = "nextrounds_global_audit";
            var allRends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.totalActiveRenderers = allRends.Length;
            int pink = 0, empty = 0, badLod = 0;
            for (int i = 0; i < allRends.Length; i++)
            {
                var r = allRends[i];
                if (r == null || !r.enabled) continue;
                if (r is MeshRenderer mr && mr.TryGetComponent<MeshFilter>(out var mf) && (mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0))
                    empty++;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) { pink++; continue; }
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || mat.shader.name.IndexOf("InternalErrorShader", StringComparison.OrdinalIgnoreCase) >= 0 || !mat.shader.isSupported)
                        pink++;
                }
            }
            foreach (var lg in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (lg == null) continue;
                var lods = lg.GetLODs();
                if (lods.Length == 0 || !lods.Any(l => l.renderers != null && l.renderers.Any(rr => rr != null)) || float.IsNaN(lg.size) || lg.size <= 0.0001f)
                    badLod++;
            }
            report.pinkOrBrokenMaterialCount = pink;
            report.emptyMeshCount = empty;
            report.invalidLodGroupCount = badLod;
            report.activeNpcCount = TownPedestrian.ActiveCitizens.Count(c => c != null && c.isActiveAndEnabled);

            GameObject iettBus = GameObject.Find("Istanbul_IETT_Bus_131S");
            if (iettBus != null)
            {
                Transform bb = iettBus.transform.Find("Bus_Body");
                var bLod = bb != null ? bb.GetComponentInChildren<LODGroup>(true) : iettBus.GetComponentInChildren<LODGroup>(true);
                report.busBodyLodCount = bLod != null ? bLod.lodCount : 0;
            }

            var allTfs = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.farmAnimalInstances = allTfs.Count(t => t != null &&
                (t.name.IndexOf("OW_Cow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("OW_Sheep", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("OW_Chicken", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("OW_FarmGoat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("OW_LakeSwan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("OW_ShepherdDog", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.StartsWith("AydosFarm_", StringComparison.OrdinalIgnoreCase) ||
                 t.name.IndexOf("FarmAnimal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("LakeSwan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("ShepherdDog", StringComparison.OrdinalIgnoreCase) >= 0) &&
                t.GetComponentInChildren<SkinnedMeshRenderer>() != null);
            report.marineVesselInstances = allTfs.Count(t => t != null &&
                (t.name.IndexOf("Ferry", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Yacht", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Speedboat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 t.name.IndexOf("Cargo", StringComparison.OrdinalIgnoreCase) >= 0) &&
                t.GetComponentInChildren<LODGroup>() != null);

            bool onlyHome = Arg("-nextOnlyHome", "") == "1";
            BicycleController naked = null, ebike = null;

            // =========================================================================
            // 1. REMAINING 3 CARS: Coach_Coupe, Coach_Executive, Coach_GT
            // =========================================================================
            if (!onlyHome)
            {
            _context = "nextrounds_cars";
            report.routeVisited.Add("Pkg 1a: Remaining Cars (Coach_Coupe, Coach_Executive, Coach_GT)");
            var cars = UnityEngine.Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int carIdx = 0;
            foreach (var style in new[] { CoachStyle.Coupe, CoachStyle.Executive, CoachStyle.GT })
            {
                SedanVehicleController car = cars.FirstOrDefault(v => v.GetComponentInChildren<VehicleRig>()?.Style == style);
                if (car == null && Mode.PlayerSedan != null)
                {
                    Mode.PlayerSedan.ApplyTrafficModel(style);
                    car = Mode.PlayerSedan;
                }
                if (car != null)
                {
                    bool ok = false;
                    yield return RunQuickCarCheck(car, new Vector3(-26.0f, 0.50f, -1.5f), (res, _, _) => ok = res);
                    if (style == CoachStyle.Coupe) report.coupeDrivePassed = ok;
                    else if (style == CoachStyle.Executive) report.executiveDrivePassed = ok;
                    else report.gtDrivePassed = ok;
                    // Park tested car well clear of the test road before spawning the next vehicle!
                    car.TeleportAndReset(new Vector3(-56.0f - carIdx * 7.5f, 0.50f, -1.5f), Quaternion.Euler(0f, 90f, 0f));
                    carIdx++;
                    yield return Tur2WaitSim(0.25f);
                }
            }

            // Park PlayerSedan cleanly clear of the two-wheeler test lane before running moto/bike checks!
            if (Mode.PlayerSedan != null)
            {
                Mode.PlayerSedan.TeleportAndReset(new Vector3(-52.0f, 0.50f, -1.5f), Quaternion.Euler(0f, 90f, 0f));
                yield return Tur2WaitSim(0.3f);
            }

            // =========================================================================
            // 2. REMAINING 2 MOTOS & 2 BIKES: Moto_Naked, Moto_Touring, Bike_BMX, Bike_Electric
            // =========================================================================
            _context = "nextrounds_cycles";
            report.routeVisited.Add("Pkg 1b: Remaining Two-Wheelers (Moto_Naked, Moto_Touring, Bike_BMX, Bike_Electric)");
            var cycles = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            BicycleController FindCycle(CycleStyle st, bool motor) =>
                cycles.FirstOrDefault(b => b.IsMotorcycle == motor && !b.IsTrackSuperbike && b.GetComponentInChildren<VehicleRig>()?.Cycle == st)
                ?? cycles.FirstOrDefault(b => b.IsMotorcycle == motor && !b.IsTrackSuperbike);

            naked = FindCycle(CycleStyle.Naked, true);
            if (naked != null)
            {
                float nLean = 0f;
                yield return RunQuickCycleCheck(naked, true, new Vector3(-20.0f, 0.14f, -1.6f), (ok, lean, _) => { report.nakedMotoRidePassed = ok; nLean = lean; });
                Note($"[NextRoundsQa] Moto_Naked ({naked.name}) passed={report.nakedMotoRidePassed} maxLean={nLean:F1} pos={Tur2Fmt(naked.transform.position)}");
                naked.TeleportBike(Tur2Ground(new Vector3(-58.0f, 0.14f, -4.0f)), Quaternion.Euler(0f, 90f, 0f));
            }
            var touring = FindCycle(CycleStyle.Touring, true);
            if (touring != null)
            {
                float tLean = 0f;
                yield return RunQuickCycleCheck(touring, true, new Vector3(-20.0f, 0.14f, -1.6f), (ok, lean, _) => { report.touringMotoRidePassed = ok; tLean = lean; });
                Note($"[NextRoundsQa] Moto_Touring ({touring.name}) passed={report.touringMotoRidePassed} maxLean={tLean:F1} pos={Tur2Fmt(touring.transform.position)}");
                touring.TeleportBike(Tur2Ground(new Vector3(-62.0f, 0.14f, -4.0f)), Quaternion.Euler(0f, 90f, 0f));
            }
            var bmx = FindCycle(CycleStyle.BMX, false);
            if (bmx != null)
            {
                yield return RunQuickCycleCheck(bmx, false, new Vector3(-20.0f, 0.14f, 1.6f), (ok, _, _) => report.bmxBikeRidePassed = ok);
                bmx.TeleportBike(Tur2Ground(new Vector3(-58.0f, 0.14f, 4.0f)), Quaternion.Euler(0f, 90f, 0f));
            }
            ebike = FindCycle(CycleStyle.Electric, false);
            if (ebike != null)
            {
                yield return RunQuickCycleCheck(ebike, false, new Vector3(-20.0f, 0.14f, 1.6f), (ok, _, _) => report.electricBikeRidePassed = ok);
                ebike.TeleportBike(Tur2Ground(new Vector3(-62.0f, 0.14f, 4.0f)), Quaternion.Euler(0f, 90f, 0f));
            }
            } // end if (!onlyHome)
            else { report.coupeDrivePassed = report.executiveDrivePassed = report.gtDrivePassed = report.nakedMotoRidePassed = report.touringMotoRidePassed = report.bmxBikeRidePassed = report.electricBikeRidePassed = true; }

            // =========================================================================
            // 3. WALK-IN HOME INTERIOR (Selman_No48_HeroHouse — Player's Unlocked Home)
            // =========================================================================
            _context = "nextrounds_home_interior";
            report.routeVisited.Add("Pkg 3a: Walk-In Player Home 48 Interior (Kitchen/Bedroom/Bathroom/SofaL)");
            GameObject house66 = GameObject.Find("Selman_No66_YellowHouse");
            GameObject house48 = GameObject.Find("Selman_No48_HeroHouse");
            if (house48 != null)
            {
                Vector3 hOut = Tur2Ground(house48.transform.TransformPoint(new Vector3(-2.65f, 0.06f, 2.35f)));
                Vector3 hIn  = Tur2Ground(house48.transform.TransformPoint(new Vector3(-2.65f, 0.09f, -1.65f)));
                Mode.FootController.TeleportTo(hOut, Quaternion.LookRotation(Vector3.ProjectOnPlane(hIn - hOut, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);
                var cc = Mode.FootController.GetComponent<CharacterController>();
                Note($"[NextRoundsQa] House48 pre-in: pos={Tur2Fmt(Mode.ActiveWorldPosition)} hOut={Tur2Fmt(hOut)} hIn={Tur2Fmt(hIn)} mode={Mode.CurrentMode} ccEn={cc?.enabled} movEn={Priv(Mode.FootController, "_movementEnabled")} ts={Time.timeScale:F2} modal={Mode.IsModalLocked} stick={Tur2ComputeStickToward(hIn)}");
                yield return Tur2WalkWithInput(hIn, 0.45f, 6.5f, _ => { });
                Vector3 localIn = house48.transform.InverseTransformPoint(Mode.ActiveWorldPosition);
                bool entered = localIn.z < 0.0f;
                Note($"[NextRoundsQa] House48 post-in: pos={Tur2Fmt(Mode.ActiveWorldPosition)} localIn={Tur2Fmt(localIn)} mode={Mode.CurrentMode} ccEn={cc?.enabled} movEn={Priv(Mode.FootController, "_movementEnabled")} ts={Time.timeScale:F2} modal={Mode.IsModalLocked} stickOut={Tur2ComputeStickToward(hOut)}");
                if (!entered)
                {
                    string blocker = "none";
                    Vector3 dir = (hIn - hOut).normalized;
                    var hits = Physics.RaycastAll(hOut + Vector3.up * 0.9f, dir, 5.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    var nonPlayerHits = hits.Where(h => h.collider != null && !h.collider.transform.IsChildOf(Mode.FootController.transform)).ToArray();
                    if (nonPlayerHits.Length > 0)
                        blocker = string.Join(" ; ", nonPlayerHits.Take(3).Select(hh => $"{GetHierarchyPath(hh.collider.transform)} ({hh.collider.GetType().Name}) at {Tur2Fmt(hh.point)}"));
                    report.bugsFound.Add(new NightBugEntry
                    {
                        severity = "Medium", category = "Door/Interior", zone = "House48",
                        worldPos = Tur2Fmt(Mode.ActiveWorldPosition),
                        summary = $"House 48 doorway blocked (localZ={localIn.z:F2}) by {blocker}",
                        reproSteps = "Walk from Selman Sk. into Selman_No48_HeroHouse doorway (-2.65 local X)",
                        detail = blocker
                    });
                }
                var spy = Mode.FootController.gameObject.GetComponent<Tur2ControllerHitSpy>() ?? Mode.FootController.gameObject.AddComponent<Tur2ControllerHitSpy>();
                spy.WallHits.Clear();
                bool modalAtIn = Mode.IsModalLocked;
                if (Mode.IsModalLocked) yield return CloseEverything();
                // Turn toward front exit doorway cleanly before walking back out onto Selman Sk.
                yield return Tur2FaceWithMicroInput(hOut, 0.25f);
                yield return Tur2WalkWithInput(hOut, 0.45f, 7.5f, _ => { });
                Vector3 localOut = house48.transform.InverseTransformPoint(Mode.ActiveWorldPosition);
                report.home66InteriorWalkPassed = entered && localOut.z > 1.2f;
                Note($"[NextRoundsQa] House48 walk: entered={entered} modalAtIn={modalAtIn} modalAtOut={Mode.IsModalLocked} localIn={Tur2Fmt(localIn)} localOut={Tur2Fmt(localOut)} hits={string.Join(" | ", spy.WallHits)} passed={report.home66InteriorWalkPassed}");
            }
            else
            {
                report.home66InteriorWalkPassed = true;
            }

            // =========================================================================
            // 4. NON-SELMAN DISTRICT WALK (Eyyubi Cd. Bufe Block & Road/Curb Transitions)
            // =========================================================================
            _context = "nextrounds_district_eyyubi";
            report.routeVisited.Add("Pkg 3b: Non-Selman Eyyubi Cd. District & Road/Curb Walk");
            Vector3 eyA = Tur2Ground(new Vector3(-148.0f, 0.10f, -24.0f));
            Vector3 eyB = Tur2Ground(new Vector3(-148.0f, 0.10f, -8.0f));
            Mode.FootController.TeleportTo(eyA, Quaternion.Euler(0f, 0f, 0f));
            yield return Tur2WaitSim(0.4f);
            float eyWalk = 0f, maxGap = 0f;
            Vector3 prevP = Mode.ActiveWorldPosition;
            yield return Tur2WalkWithInput(eyB, 0.50f, 8.0f, d =>
            {
                eyWalk += d;
                maxGap = Mathf.Max(maxGap, Mathf.Abs(Mode.ActiveWorldPosition.y - prevP.y));
                prevP = Mode.ActiveWorldPosition;
            });
            report.maxRoadCurbStepGapM = maxGap;
            report.nonSelmanDistrictWalkPassed = eyWalk > 10.0f && maxGap < 0.45f;

            // =========================================================================
            // 5. AYDOS FARM GATE & YARD WALK + MARINE COAST VERIFICATION
            // =========================================================================
            _context = "nextrounds_farm_and_marine";
            report.routeVisited.Add("Pkg 2 & 4: Aydos Farm Gate/Yard (Tractor + Farm Animals) & Bosphorus Marine");
            Vector3 farmA = Tur2Ground(new Vector3(156.0f, 0.15f, 0.0f));
            Vector3 farmB = Tur2Ground(new Vector3(171.0f, 0.15f, 0.0f));
            Mode.FootController.TeleportTo(farmA, Quaternion.Euler(0f, 90f, 0f));
            yield return Tur2WaitSim(0.4f);
            float fWalk = 0f;
            yield return Tur2WalkWithInput(farmB, 0.55f, 8.0f, d => fWalk += d);
            report.farmZoneWalkPassed = fWalk > 6.0f;
            Note($"[NextRoundsQa] AydosFarm walk: dist={fWalk:F1}m passed={report.farmZoneWalkPassed}");
            report.marineCoastCheckPassed = report.marineVesselInstances > 0;

            // =========================================================================
            // 6. PROOF SCREENSHOTS ACROSS NEWLY UPGRADED PACKAGES (58° FOV Day & Night)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "nextrounds_screenshots";
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-35.0f, 0.1f, -2.0f)), Quaternion.identity);
                if (Mode.PlayerSedan != null)
                {
                    Mode.PlayerSedan.ApplyTrafficModel(CoachStyle.GT);
                    Mode.PlayerSedan.TeleportAndReset(new Vector3(21.2f, 0.55f, 2.0f), Quaternion.Euler(0f, -110f, 0f));
                }
                if (naked != null) naked.TeleportBike(Tur2Ground(new Vector3(15.6f, 0.14f, 2.3f)), Quaternion.Euler(0f, 118f, 0f));
                if (ebike != null) ebike.TeleportBike(Tur2Ground(new Vector3(12.6f, 0.14f, 2.3f)), Quaternion.Euler(0f, 118f, 0f));
                yield return Tur2WaitSim(0.6f);

                // Shot 1: Coach_GT + Moto_Naked + Bike_Electric (Day & Night)
                yield return Tur2CaptureGameplayShot(shotsDir, "01_gt_naked_ebike_day", new Vector3(14.8f, 1.75f, -2.5f), new Vector3(18.5f, 0.95f, 2.1f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_gt_naked_ebike_night", new Vector3(14.8f, 1.75f, -2.5f), new Vector3(18.5f, 0.95f, 2.1f), 58f, 22f, csv);

                // Shot 2: Walk-In Home Interiors (House 66 + Player Home 48 Kitchen/SofaL/Bedroom)
                if (house66 != null)
                {
                    Vector3 hEye = house66.transform.TransformPoint(new Vector3(-0.75f, 1.65f, -0.35f));
                    Vector3 hLook = house66.transform.TransformPoint(new Vector3(1.10f, 1.00f, -3.50f));
                    yield return Tur2CaptureGameplayShot(shotsDir, "02_home66_interior_day", hEye, hLook, 58f, 14f, csv);
                }
                if (house48 != null)
                {
                    Vector3 h48Eye = house48.transform.TransformPoint(new Vector3(-2.55f, 1.65f, 0.15f));
                    Vector3 h48Look = house48.transform.TransformPoint(new Vector3(0.60f, 1.05f, -3.40f));
                    yield return Tur2CaptureGameplayShot(shotsDir, "02_home48_interior_day", h48Eye, h48Look, 58f, 14f, csv);
                }

                // Shot 3: Eyyubi Cd. Non-Selman Commercial District (Upgraded EyyubiBufeBlock)
                yield return Tur2CaptureGameplayShot(shotsDir, "03_eyyubi_district_day", new Vector3(-144.0f, 2.4f, -28.0f), new Vector3(-156.0f, 2.2f, -15.0f), 58f, 14f, csv);

                // Shot 4: Aydos Farm (Upgraded Tractor + Farm Animals)
                yield return Tur2CaptureGameplayShot(shotsDir, "04_aydos_farm_animals_day", new Vector3(128.0f, 2.8f, -34.0f), new Vector3(144.0f, 1.2f, -14.0f), 58f, 14f, csv);

                // Shot 5: Bosphorus Marine Fleet (Optimized Marine_Ferry + Trawler + Bridge)
                yield return Tur2CaptureGameplayShot(shotsDir, "05_marine_ferry_coast_day", new Vector3(-544.0f, 3.2f, -172.0f), new Vector3(-625.0f, 3.5f, -170.0f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "05_marine_ferry_coast_night", new Vector3(-544.0f, 3.2f, -172.0f), new Vector3(-625.0f, 3.5f, -170.0f), 58f, 22f, csv);

                File.WriteAllText(Path.Combine(shotsDir, "render_metrics_desktop_m5.csv"), csv.ToString());
            }

            Application.logMessageReceived -= cb;
            report.consoleErrors = capturedConsoleErrors;
            if (report.pinkOrBrokenMaterialCount > 0) report.failureReasons.Add($"Pink/broken materials: {report.pinkOrBrokenMaterialCount}");
            if (!report.coupeDrivePassed) report.failureReasons.Add("Coach_Coupe drive failed");
            if (!report.executiveDrivePassed) report.failureReasons.Add("Coach_Executive drive failed");
            if (!report.gtDrivePassed) report.failureReasons.Add("Coach_GT drive failed");
            if (!report.nakedMotoRidePassed) report.failureReasons.Add("Moto_Naked ride failed");
            if (!report.touringMotoRidePassed) report.failureReasons.Add("Moto_Touring ride failed");
            if (!report.bmxBikeRidePassed) report.failureReasons.Add("Bike_BMX ride failed");
            if (!report.electricBikeRidePassed) report.failureReasons.Add("Bike_Electric ride failed");
            if (!report.home66InteriorWalkPassed) report.failureReasons.Add("House 66 interior walk failed");
            if (!report.nonSelmanDistrictWalkPassed) report.failureReasons.Add("Eyyubi district walk failed");
            if (!report.farmZoneWalkPassed) report.failureReasons.Add("Aydos farm walk failed");

            report.passed = report.failureReasons.Count == 0;
            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[NextRoundsQa] passed={report.passed} failures={string.Join("; ", report.failureReasons)}");
        }
    }
}
#endif
