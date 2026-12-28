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
        private sealed class NightBugEntry
        {
            public string severity;
            public string category;
            public string zone;
            public string worldPos;
            public string summary;
            public string reproSteps;
            public string detail;
        }

        [Serializable]
        private sealed class NightTourReport
        {
            public string timestampUtc;
            public string measurementPlatform = "Apple_M5_Desktop_Editor_Batchmode_Not_Phone";
            public string graphicsTier;
            public bool passed;
            public List<string> routeVisited = new List<string>();
            public List<string> failureReasons = new List<string>();
            public List<NightBugEntry> bugsFound = new List<NightBugEntry>();
            public List<string> consoleErrors = new List<string>();

            // Scene-wide asset & shader integrity metrics
            public int totalActiveRenderers;
            public int pinkOrBrokenMaterialCount;
            public int emptyMeshCount;
            public int invalidLodGroupCount;
            public int activeNpcCount;
            public int streetDogCount;
            public int streetCatCount;
            public int cinarTreeCount;
            public int selviTreeCount;
            public int fistikCamiTreeCount;

            // Zone 1-6 functional verification flags
            public bool neighborhoodWalkPassed;
            public float neighborhoodWalkedMeters;
            public bool shop58WalkAndCheckoutPassed;
            public bool garage73WalkInPassed;
            public bool patrolCarDrivePassed;
            public float patrolDrivenMeters;
            public float patrolBrakeOffsetM;
            public bool compactCarDrivePassed;
            public float compactDrivenMeters;
            public bool cruiserMotoRidePassed;
            public float cruiserMaxLeanDeg;
            public bool roadBikeRidePassed;
            public float roadBikeCrankDeg;
            public bool coastTourPassed;
            public string coastPosSample;
            public bool waterZoneDetectedAtCoast;
            public float groundMaxStepGapMeters;
            public int cameraClipWarnings;
        }

        private static IEnumerator Play_nighttour()
        {
            _context = "nighttour_boot";
            string outJson = Arg("-nightOut", Path.Combine(Directory.GetCurrentDirectory(), "Logs", "night_tour_qa.json"));
            string shotsDir = Arg("-nightShotsDir", "");

            var report = new NightTourReport
            {
                timestampUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };

            var capturedConsoleErrors = new List<string>();
            Application.LogCallback nightLogCb = (msg, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    if (msg.Contains("QuickSearch") || msg.Contains("SearchDatabase") || msg.StartsWith("[Bot]", StringComparison.Ordinal))
                        return;
                    string firstLine = (msg ?? "").Split('\n')[0];
                    string firstFrame = (stack ?? "").Split('\n').FirstOrDefault(l => l.Contains("OurWorld") || l.Contains("Assets/")) ?? "";
                    string entry = $"[{_context}] {type}: {firstLine} | {firstFrame.Trim()}";
                    if (capturedConsoleErrors.Count < 60 && !capturedConsoleErrors.Contains(entry))
                        capturedConsoleErrors.Add(entry);
                }
            };
            Application.logMessageReceived += nightLogCb;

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
                Application.logMessageReceived -= nightLogCb;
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
            // 0. SCENE-WIDE MATERIAL, SHADER, MESH, LOD, NPC, ANIMAL & TREE INTEGRITY AUDIT
            // =========================================================================
            _context = "nighttour_global_audit";
            var allRends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.totalActiveRenderers = allRends.Length;

            int pinkCount = 0, emptyMeshes = 0, badLods = 0;
            var pinkSamples = new HashSet<string>();
            for (int i = 0; i < allRends.Length; i++)
            {
                Renderer r = allRends[i];
                if (r == null || !r.enabled) continue;

                if (r is MeshRenderer mr && mr.TryGetComponent<MeshFilter>(out var mf))
                {
                    if (mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0)
                    {
                        emptyMeshes++;
                        if (emptyMeshes <= 5)
                        {
                            report.bugsFound.Add(new NightBugEntry
                            {
                                severity = "Low",
                                category = "Mesh",
                                zone = "GlobalAudit",
                                worldPos = Tur2Fmt(r.transform.position),
                                summary = $"Empty or null MeshFilter on active MeshRenderer '{r.name}'",
                                reproSteps = "Boot main scene -> inspect active MeshRenderer with null/empty mesh",
                                detail = GetHierarchyPath(r.transform)
                            });
                        }
                    }
                }

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    pinkCount++;
                    continue;
                }
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    bool broken = mat == null || mat.shader == null ||
                                  mat.shader.name.IndexOf("InternalErrorShader", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  !mat.shader.isSupported;
                    if (broken)
                    {
                        pinkCount++;
                        string key = $"{r.name}|{(mat ? mat.name : "NULL")}";
                        if (pinkSamples.Add(key) && pinkSamples.Count <= 8)
                        {
                            report.bugsFound.Add(new NightBugEntry
                            {
                                severity = "High",
                                category = "Material/Shader",
                                zone = "GlobalAudit",
                                worldPos = Tur2Fmt(r.transform.position),
                                summary = $"Broken/pink or missing material on '{r.name}'",
                                reproSteps = $"Move camera to {Tur2Fmt(r.transform.position)} and inspect '{r.name}'",
                                detail = $"path={GetHierarchyPath(r.transform)} mat={(mat ? mat.name : "null")} shader={(mat && mat.shader ? mat.shader.name : "null")}"
                            });
                        }
                    }
                }
            }

            foreach (var lg in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (lg == null) continue;
                var lods = lg.GetLODs();
                bool hasAnyRenderer = lods.Any(l => l.renderers != null && l.renderers.Any(rr => rr != null));
                if (lods.Length == 0 || !hasAnyRenderer || float.IsNaN(lg.size) || lg.size <= 0.0001f)
                {
                    badLods++;
                    if (badLods <= 5)
                    {
                        report.bugsFound.Add(new NightBugEntry
                        {
                            severity = "Medium",
                            category = "LOD",
                            zone = "GlobalAudit",
                            worldPos = Tur2Fmt(lg.transform.position),
                            summary = $"Invalid/empty LODGroup on '{lg.name}' (lods={lods.Length}, size={lg.size:F3})",
                            reproSteps = $"Inspect LODGroup at {Tur2Fmt(lg.transform.position)}",
                            detail = GetHierarchyPath(lg.transform)
                        });
                    }
                }
            }

            report.pinkOrBrokenMaterialCount = pinkCount;
            report.emptyMeshCount = emptyMeshes;
            report.invalidLodGroupCount = badLods;
            report.activeNpcCount = TownPedestrian.ActiveCitizens.Count(c => c != null && c.isActiveAndEnabled);

            var allTfs = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var allTrigs = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.streetDogCount = allTrigs.Count(t => t != null && t.InteractableId.StartsWith("living_dog_", StringComparison.OrdinalIgnoreCase));
            report.streetCatCount = allTrigs.Count(t => t != null && t.InteractableId.StartsWith("living_cat_", StringComparison.OrdinalIgnoreCase));
            report.cinarTreeCount = allTfs.Count(t => t != null && t.name.IndexOf("TR_Cinar", StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<LODGroup>() != null);
            report.selviTreeCount = allTfs.Count(t => t != null && t.name.IndexOf("TR_Selvi", StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<LODGroup>() != null);
            report.fistikCamiTreeCount = allTfs.Count(t => t != null && t.name.IndexOf("TR_FistikCami", StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<LODGroup>() != null);

            // =========================================================================
            // 1. ZONE 1: NEIGHBORHOOD ON-FOOT WALK (Selman -> Bus Stop/Totem/Dumpster)
            // =========================================================================
            _context = "nighttour_zone1_neighborhood";
            report.routeVisited.Add("Zone 1: Selman Sokagi & IETT Bus Stop (On Foot)");
            Vector3 nStart = Tur2Ground(new Vector3(10.0f, 0.06f, 4.55f));
            Vector3 nMid   = Tur2Ground(new Vector3(24.0f, 0.06f, 4.55f));
            Mode.FootController.TeleportTo(nStart, Quaternion.Euler(0f, 90f, 0f));
            yield return Tur2WaitSim(0.5f);
            float nWalk = 0f;
            float maxStepGap = 0f;
            Vector3 prevPos = Mode.ActiveWorldPosition;
            yield return Tur2WalkWithInput(nMid, 0.45f, 10.0f, d =>
            {
                nWalk += d;
                float dy = Mathf.Abs(Mode.ActiveWorldPosition.y - prevPos.y);
                if (dy > maxStepGap) maxStepGap = dy;
                prevPos = Mode.ActiveWorldPosition;
            });
            // Check camera wall-clipping
            if (Camera.main != null && Physics.CheckSphere(Camera.main.transform.position, 0.08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                report.cameraClipWarnings++;

            // Also walk past Selman IETT Bus Stop + StopTotem + Dumpster
            GameObject selmanStop = GameObject.Find("IETT_Stop_iett_stop_selman");
            if (selmanStop != null)
            {
                Vector3 stopA = Tur2Ground(selmanStop.transform.TransformPoint(new Vector3(-3.6f, 0.06f, 1.85f)));
                Vector3 stopB = Tur2Ground(selmanStop.transform.TransformPoint(new Vector3( 3.6f, 0.06f, 1.85f)));
                Mode.FootController.TeleportTo(stopA, Quaternion.LookRotation(Vector3.ProjectOnPlane(stopB - stopA, Vector3.up).normalized));
                yield return Tur2WaitSim(0.4f);
                yield return Tur2WalkWithInput(stopB, 0.45f, 8.0f, d => nWalk += d);
            }
            report.neighborhoodWalkedMeters = nWalk;
            report.groundMaxStepGapMeters = maxStepGap;
            report.neighborhoodWalkPassed = nWalk > 14.0f;
            if (!report.neighborhoodWalkPassed)
                report.failureReasons.Add("Neighborhood on-foot walk blocked or stuck.");

            // =========================================================================
            // 2. ZONE 2: WALK-IN SHOP 58 (Doorway, Interior_MarketCounter Checkout, Exit)
            // =========================================================================
            _context = "nighttour_zone2_shop58";
            report.routeVisited.Add("Zone 2: Shop 58 Bakkal Walk-In & Checkout (On Foot)");
            GameObject shop58 = GameObject.Find("Selman_No58_OrangeShop_ArchGate");
            if (shop58 != null)
            {
                Transform kasaTf = shop58.transform.Find("Bakkal_KasaBandi");
                PlayerShoppingCart.GetOrCreate(Mode)?.ClearCart(silent: true);
                CarryableProp.DropHeldPropIfAny();
                SetMoney(250);
                Vector3 outside = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.20f, 0.05f, 3.10f)));
                Vector3 inside  = Tur2Ground(shop58.transform.TransformPoint(new Vector3(4.20f, 0.09f, -1.10f)));
                Vector3 kasaPos = Tur2Ground(shop58.transform.TransformPoint(new Vector3(2.45f, 0.09f, -0.58f)));
                Vector3 shelfSt = Tur2Ground(shop58.transform.TransformPoint(new Vector3(5.65f, 0.09f, -3.00f)));

                Mode.FootController.TeleportTo(outside, Quaternion.LookRotation(Vector3.ProjectOnPlane(inside - outside, Vector3.up).normalized));
                yield return Tur2WaitSim(0.5f);
                Mode.RefreshInteractablesCache();
                yield return Tur2WalkWithInput(inside, 0.35f, 7.0f, _ => { });
                bool enteredShop = Mode.ActiveWorldPosition.z > 6.95f;

                Transform shelfL = shop58.transform.Find("Bakkal_ShelfSideL");
                PhysicalShopItem item = shelfL != null
                    ? shelfL.GetComponentsInChildren<PhysicalShopItem>(false).FirstOrDefault()
                    : shop58.GetComponentsInChildren<PhysicalShopItem>(false).FirstOrDefault();
                bool paid = false;
                if (enteredShop && item != null)
                {
                    yield return Tur2WalkWithInput(shelfSt, 0.35f, 6.0f, _ => { });
                    yield return Tur2FaceWithMicroInput(item.transform.position, 0.26f);
                    if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.ShopItem)
                    {
                        Hub.TriggerTouchInteract();
                        yield return Tur2WaitSim(1.4f);
                        yield return Tur2WaitForMovementReady(5f);
                    }
                    yield return Tur2WalkWithInput(inside, 0.35f, 5.0f, _ => { });
                    yield return Tur2WalkWithInput(kasaPos, 0.30f, 5.0f, _ => { });
                    if (kasaTf != null) yield return Tur2FaceWithMicroInput(kasaTf.position, 0.25f);
                    int beforeM = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    if (Mode.NearestInteractable != null && Mode.NearestInteractable.Kind == InteractableKind.ShopCounter)
                    {
                        Hub.TriggerTouchInteract();
                        float wEnd = Time.time + 7.0f;
                        while (Time.time < wEnd && (PlayerShoppingCart.HasActiveItems || Tur2IsActionPlaying())) yield return null;
                        yield return Tur2WaitForMovementReady(6f);
                    }
                    int afterM = SaveManager.Instance != null ? SaveManager.Instance.Data.money : 0;
                    paid = afterM < beforeM;
                }
                yield return Tur2WalkWithInput(inside, 0.35f, 5.0f, _ => { });
                yield return Tur2WalkWithInput(outside, 0.38f, 7.0f, _ => { });
                bool exitedShop = Mode.ActiveWorldPosition.z < 5.00f;
                report.shop58WalkAndCheckoutPassed = enteredShop && paid && exitedShop;
                if (!report.shop58WalkAndCheckoutPassed)
                {
                    report.failureReasons.Add("Shop 58 walk-in / checkout / exit check failed.");
                    report.bugsFound.Add(new NightBugEntry
                    {
                        severity = "High", category = "Shop/Door", zone = "Shop58",
                        worldPos = Tur2Fmt(Mode.ActiveWorldPosition),
                        summary = $"Shop 58 interaction incomplete (entered={enteredShop}, paid={paid}, exited={exitedShop})",
                        reproSteps = "Walk from Selman Sk. into Shop 58 -> pick shelf item -> pay at Bakkal_KasaBandi -> walk out",
                        detail = Tur2DiagNear("shop58_fail", Mode.ActiveWorldPosition)
                    });
                }
            }

            // =========================================================================
            // 3. ZONE 3: WALK-IN GARAGE 73 (Doorway, Floor Contact, Interior_GarageTools)
            // =========================================================================
            _context = "nighttour_zone3_garage73";
            report.routeVisited.Add("Zone 3: Garage 73 Oto Tamir Walk-In (On Foot)");
            GameObject garage73 = GameObject.Find("Selman_No73_Garage_LilacGate") ?? GameObject.Find("Selman_No73_Garage");
            if (garage73 == null)
            {
                garage73 = allTfs.FirstOrDefault(t => t != null && t.name.IndexOf("Garage73", StringComparison.OrdinalIgnoreCase) >= 0 || (t != null && t.name.IndexOf("No73", StringComparison.OrdinalIgnoreCase) >= 0))?.gameObject;
            }
            Vector3 gOut = Tur2Ground(new Vector3(24.5f, 0.06f, 4.0f));
            Vector3 gIn  = Tur2Ground(new Vector3(24.5f, 0.08f, 9.2f));
            Mode.FootController.TeleportTo(gOut, Quaternion.Euler(0f, 0f, 0f));
            yield return Tur2WaitSim(0.4f);
            yield return Tur2WalkWithInput(gIn, 0.45f, 7.0f, _ => { });
            Vector3 gStopPos = Mode.ActiveWorldPosition;
            bool reachedInside = gStopPos.z > 7.8f;
            if (!reachedInside)
            {
                string blocker = "none";
                if (Physics.Raycast(new Vector3(24.5f, 1.0f, 4.5f), Vector3.forward, out RaycastHit gHit, 6.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    blocker = $"{GetHierarchyPath(gHit.collider.transform)} ({gHit.collider.GetType().Name}) at {Tur2Fmt(gHit.point)}";
                report.bugsFound.Add(new NightBugEntry
                {
                    severity = "High", category = "Collision/Doorway", zone = "Garage73",
                    worldPos = Tur2Fmt(gStopPos),
                    summary = $"Garage 73 open doorway blocked at Z={gStopPos.z:F2} by {blocker}",
                    reproSteps = "Walk north on foot from Selman Sk. (24.5, 0, 4.0) straight into OTO TAMIR NO:73 open shutter doorway (24.5, 0, 9.2)",
                    detail = $"blocker={blocker} | {Tur2DiagNear("garage73_blocked", gStopPos)}"
                });
            }
            yield return Tur2WalkWithInput(gOut, 0.45f, 7.0f, _ => { });
            bool exitedGarage = Mode.ActiveWorldPosition.z < 5.2f;
            report.garage73WalkInPassed = reachedInside && exitedGarage;
            if (!report.garage73WalkInPassed)
                report.failureReasons.Add("Garage 73 walk-in/out check failed.");

            // =========================================================================
            // 4. ZONE 4: AUTOMOBILE TOUR (Coach_Patrol + Coach_Compact)
            // =========================================================================
            _context = "nighttour_zone4_cars";
            report.routeVisited.Add("Zone 4: Automobile Tour — Coach_Patrol & Coach_Compact");
            var allCars = UnityEngine.Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            SedanVehicleController patrolCar = allCars.FirstOrDefault(v => v.GetComponentInChildren<VehicleRig>()?.Style == CoachStyle.Patrol);
            if (patrolCar == null && Mode.PlayerSedan != null)
            {
                Mode.PlayerSedan.ApplyTrafficModel(CoachStyle.Patrol);
                patrolCar = Mode.PlayerSedan;
            }
            if (patrolCar != null)
            {
                yield return RunQuickCarCheck(patrolCar, new Vector3(-24.0f, 0.50f, -1.5f), (ok, dist, bOff) =>
                {
                    report.patrolCarDrivePassed = ok;
                    report.patrolDrivenMeters = dist;
                    report.patrolBrakeOffsetM = bOff;
                });
            }
            SedanVehicleController compactCar = allCars.FirstOrDefault(v => v != patrolCar && v.GetComponentInChildren<VehicleRig>()?.Style == CoachStyle.Compact);
            if (compactCar == null && Mode.PlayerSedan != null)
            {
                Mode.PlayerSedan.ApplyTrafficModel(CoachStyle.Compact);
                compactCar = Mode.PlayerSedan;
            }
            if (compactCar != null)
            {
                yield return RunQuickCarCheck(compactCar, new Vector3(-18.0f, 0.50f, -1.5f), (ok, dist, _) =>
                {
                    report.compactCarDrivePassed = ok;
                    report.compactDrivenMeters = dist;
                });
            }
            if (!report.patrolCarDrivePassed || !report.compactCarDrivePassed)
                report.failureReasons.Add($"Car drive check failed (patrol={report.patrolCarDrivePassed}, compact={report.compactCarDrivePassed}).");

            // =========================================================================
            // 5. ZONE 5: TWO-WHEELER TOUR (Moto_Cruiser + Bike_Road)
            // =========================================================================
            _context = "nighttour_zone5_twowheelers";
            report.routeVisited.Add("Zone 5: Two-Wheeler Tour — Moto_Cruiser & Bike_Road");
            var allCycles = UnityEngine.Object.FindObjectsByType<BicycleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            BicycleController cruiser = allCycles.FirstOrDefault(b => b.IsMotorcycle && !b.IsTrackSuperbike && b.GetComponentInChildren<VehicleRig>()?.Cycle == CycleStyle.Cruiser)
                ?? allCycles.FirstOrDefault(b => b.IsMotorcycle && !b.IsTrackSuperbike);
            if (cruiser != null)
            {
                yield return RunQuickCycleCheck(cruiser, true, new Vector3(-18.0f, 0.14f, -1.6f), (ok, lean, _) =>
                {
                    report.cruiserMotoRidePassed = ok;
                    report.cruiserMaxLeanDeg = lean;
                });
            }
            BicycleController roadBike = allCycles.FirstOrDefault(b => !b.IsMotorcycle && b.GetComponentInChildren<VehicleRig>()?.Cycle == CycleStyle.Road)
                ?? allCycles.FirstOrDefault(b => !b.IsMotorcycle);
            if (roadBike != null)
            {
                yield return RunQuickCycleCheck(roadBike, false, new Vector3(-18.0f, 0.14f, 1.6f), (ok, _, crankDeg) =>
                {
                    report.roadBikeRidePassed = ok;
                    report.roadBikeCrankDeg = crankDeg;
                });
            }
            if (!report.cruiserMotoRidePassed || !report.roadBikeRidePassed)
                report.failureReasons.Add($"Two-wheeler ride check failed (cruiser={report.cruiserMotoRidePassed}, roadBike={report.roadBikeRidePassed}).");

            // =========================================================================
            // 6. ZONE 6: REAL COAST / BOSPHORUS SHORELINE & LAKE SHORE TOUR (On Foot)
            // =========================================================================
            _context = "nighttour_zone6_coast";
            report.routeVisited.Add("Zone 6: Uskudar Bosphorus Coast Promenade & Lake Shoreline (On Foot)");
            var waterZones = UnityEngine.Object.FindObjectsByType<WaterZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.waterZoneDetectedAtCoast = waterZones.Length > 0;
            // Visit real Uskudar Bosphorus Coast Promenade (-548, 0, -170) overlooking Maiden's Tower & Bosphorus!
            Vector3 coastStart = Tur2Ground(new Vector3(-548.0f, 0.40f, -174.0f));
            Vector3 coastWalkTo = Tur2Ground(new Vector3(-548.0f, 0.40f, -162.0f));
            Mode.FootController.TeleportTo(coastStart, Quaternion.Euler(0f, 0f, 0f));
            yield return Tur2WaitSim(0.5f);
            float coastWalk = 0f;
            yield return Tur2WalkWithInput(coastWalkTo, 0.50f, 7.0f, d => coastWalk += d);
            report.coastPosSample = Tur2Fmt(Mode.ActiveWorldPosition);
            report.coastTourPassed = coastWalk > 4.0f && Mode.ActiveWorldPosition.y > -5.0f;
            if (!report.coastTourPassed)
            {
                report.failureReasons.Add("Coast shoreline walk/ground check failed.");
                report.bugsFound.Add(new NightBugEntry
                {
                    severity = "Medium", category = "Coast/Ground", zone = "Coast",
                    worldPos = Tur2Fmt(Mode.ActiveWorldPosition),
                    summary = $"Coast walk blocked or fell (walked={coastWalk:F2}m, y={Mode.ActiveWorldPosition.y:F2})",
                    reproSteps = $"Teleport to coast edge {Tur2Fmt(coastStart)} and walk 8m along shoreline",
                    detail = Tur2DiagNear("coast_fail", Mode.ActiveWorldPosition)
                });
            }

            // =========================================================================
            // 7. PROOF SCREENSHOTS ACROSS ALL 4 ZONES + UPGRADED PACKAGES (Day & Night)
            // =========================================================================
            if (!string.IsNullOrEmpty(shotsDir))
            {
                _context = "nighttour_screenshots";
                var csv = new StringBuilder("shot,platform,hour,fov,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials\n");

                Mode.FootController.TeleportTo(Tur2Ground(new Vector3(-35.0f, 0.1f, -2.0f)), Quaternion.identity);
                if (patrolCar != null) patrolCar.TeleportAndReset(new Vector3(21.4f, 0.55f, 2.0f), Quaternion.Euler(0f, -110f, 0f));
                if (cruiser != null) cruiser.TeleportBike(Tur2Ground(new Vector3(15.2f, 0.14f, 2.3f)), Quaternion.Euler(0f, 118f, 0f));
                if (roadBike != null) roadBike.TeleportBike(Tur2Ground(new Vector3(12.2f, 0.14f, 2.3f)), Quaternion.Euler(0f, 118f, 0f));
                yield return Tur2WaitSim(0.6f);

                // Shot 1: Patrol Cruiser + Moto_Cruiser + Bike_Road + Selman Street (Day & Night)
                yield return Tur2CaptureGameplayShot(shotsDir, "01_fleet_patrol_cruiser_road_day", new Vector3(14.5f, 1.80f, -2.6f), new Vector3(18.5f, 1.0f, 2.2f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "01_fleet_patrol_cruiser_road_night", new Vector3(14.5f, 1.80f, -2.6f), new Vector3(18.5f, 1.0f, 2.2f), 58f, 22f, csv);

                // Shot 2: Selman IETT Bus Stop + Upgraded StopTotem + Upgraded Dumpster + Trees (Day & Night)
                Vector3 stopP = selmanStop != null ? selmanStop.transform.position : new Vector3(-79.0f, 0.05f, 8.0f);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_busstop_totem_dumpster_day", stopP + new Vector3(-6.2f, 1.90f, -4.0f), stopP + new Vector3(0.0f, 1.25f, 0.3f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "02_busstop_totem_dumpster_night", stopP + new Vector3(-6.2f, 1.90f, -4.0f), stopP + new Vector3(0.0f, 1.25f, 0.3f), 58f, 22f, csv);

                // Shot 3: Walk-In Shop 58 Interior (Upgraded Interior_MarketCounter)
                if (shop58 != null)
                {
                    Vector3 shEye = shop58.transform.TransformPoint(new Vector3(4.10f, 1.65f, -0.35f));
                    Vector3 shLook = shop58.transform.TransformPoint(new Vector3(1.50f, 1.05f, -1.20f));
                    yield return Tur2CaptureGameplayShot(shotsDir, "03_shop58_interior_counter_day", shEye, shLook, 58f, 14f, csv);
                }

                // Shot 4: Walk-In Garage 73 Interior (Upgraded Interior_GarageTools)
                yield return Tur2CaptureGameplayShot(shotsDir, "04_garage73_interior_tools_day", new Vector3(24.5f, 1.65f, 5.4f), new Vector3(24.5f, 1.15f, 10.2f), 58f, 14f, csv);

                // Shot 5: Real Uskudar Bosphorus Coast & Maiden's Tower (Day & Night)
                yield return Tur2CaptureGameplayShot(shotsDir, "05_coast_shoreline_trees_day", new Vector3(-544.0f, 3.2f, -172.0f), new Vector3(-625.0f, 3.5f, -170.0f), 58f, 14f, csv);
                yield return Tur2CaptureGameplayShot(shotsDir, "05_coast_shoreline_trees_night", new Vector3(-544.0f, 3.2f, -172.0f), new Vector3(-625.0f, 3.5f, -170.0f), 58f, 22f, csv);

                File.WriteAllText(Path.Combine(shotsDir, "render_metrics_desktop_m5.csv"), csv.ToString());
            }

            Application.logMessageReceived -= nightLogCb;
            // Re-sample live spawned dogs & cats after world populators finish
            var finalTrigs = UnityEngine.Object.FindObjectsByType<InteractableTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.streetDogCount = finalTrigs.Count(t => t != null && t.InteractableId.StartsWith("living_dog_", StringComparison.OrdinalIgnoreCase));
            report.streetCatCount = finalTrigs.Count(t => t != null && t.InteractableId.StartsWith("living_cat_", StringComparison.OrdinalIgnoreCase));
            report.consoleErrors = capturedConsoleErrors;
            if (report.pinkOrBrokenMaterialCount > 0)
                report.failureReasons.Add($"Found {report.pinkOrBrokenMaterialCount} broken/pink materials.");

            report.passed =
                report.pinkOrBrokenMaterialCount == 0 &&
                report.neighborhoodWalkPassed &&
                report.shop58WalkAndCheckoutPassed &&
                report.garage73WalkInPassed &&
                report.patrolCarDrivePassed &&
                report.compactCarDrivePassed &&
                report.cruiserMotoRidePassed &&
                report.roadBikeRidePassed &&
                report.coastTourPassed;

            Directory.CreateDirectory(Path.GetDirectoryName(outJson) ?? ".");
            File.WriteAllText(outJson, JsonUtility.ToJson(report, true));
            Note($"[NightTour] passed={report.passed} bugs={report.bugsFound.Count} consoleErrors={report.consoleErrors.Count} failures={string.Join("; ", report.failureReasons)}");
        }

        private static string GetHierarchyPath(Transform t)
        {
            if (t == null) return "";
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static IEnumerator RunQuickCarCheck(SedanVehicleController car, Vector3 pos, Action<bool, float, float> onDone)
        {
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();
            Quaternion rot = Quaternion.Euler(0f, 90f, 0f);
            Vector3 spot = SedanVehicleController.FindClearSpot(car, pos, rot);
            spot.y = Tur2Ground(spot).y + 0.35f;
            car.TeleportAndReset(spot, rot);
            car.SetFuel(0.95f);
            yield return Tur2WaitSim(0.6f);
            Mode.RefreshInteractablesCache();

            var rig = car.GetComponentInChildren<VehicleRig>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            Transform[] wheelTfs = rig != null ? typeof(VehicleRig).GetField("wheels", flags)?.GetValue(rig) as Transform[] : null;
            Transform[] brakeTfs = rig != null ? typeof(VehicleRig).GetField("brakes", flags)?.GetValue(rig) as Transform[] : null;

            Vector3 stand = Tur2Ground(car.transform.position - car.transform.right * 2.05f);
            Mode.FootController.TeleportTo(stand, Quaternion.LookRotation(Vector3.ProjectOnPlane(car.transform.position - stand, Vector3.up).normalized));
            yield return Tur2WaitSim(0.5f);
            Hub.TriggerTouchInteract();
            yield return Tur2WaitSim(1.8f);
            bool entered = Mode.IsDriving && Mode.CurrentVehicle == car;
            float driven = 0f, maxOff = 0f;
            bool exited = false;
            if (entered)
            {
                Vector3 d0 = car.transform.position;
                float t0 = Time.time;
                while (Time.time - t0 < 3.4f)
                {
                    Hub.SetTouchGas(true);
                    Hub.SetTouchSteerRight(Time.time - t0 > 1.4f && Time.time - t0 < 2.4f);
                    yield return null;
                    driven = Mathf.Max(driven, Vector3.Distance(d0, car.transform.position));
                    if (wheelTfs != null && brakeTfs != null)
                    {
                        for (int i = 0; i < 4; i++)
                            if (wheelTfs[i] != null && brakeTfs[i] != null)
                                maxOff = Mathf.Max(maxOff, Vector3.Distance(wheelTfs[i].position, brakeTfs[i].position));
                    }
                }
                Hub.ClearAllTouchInputs();
                Hub.SetTouchHandbrake(true);
                float se = Time.time + 2.0f;
                while (Time.time < se && car.SpeedKmh > 1.2f) yield return null;
                Hub.ClearDrivingTouchInputs();
                Hub.TriggerTouchExitVehicle();
                yield return Tur2WaitSim(1.5f);
                if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return Tur2WaitSim(1.0f); }
                exited = Mode.CurrentMode == ControlMode.OnFoot && !Mode.IsDriving;
            }
            onDone(entered && driven > 6.0f && maxOff < 0.08f && exited, driven, maxOff);
        }

        private static IEnumerator RunQuickCycleCheck(BicycleController cycle, bool isMoto, Vector3 pos, Action<bool, float, float> onDone)
        {
            if (Mode.IsModalLocked) yield return CloseEverything();
            yield return Tur2WaitForMovementReady();
            VehicleRig rig = cycle.GetComponentInChildren<VehicleRig>();
            Transform crankTf = rig != null ? rig.transform.Find("Crank") : null;
            cycle.TeleportBike(Tur2Ground(pos), Quaternion.Euler(0f, 90f, 0f));
            yield return Tur2WaitSim(0.5f);
            Mode.RefreshInteractablesCache();

            Vector3 side = Tur2Ground(cycle.transform.position + cycle.transform.right * (isMoto ? -1.15f : 1.10f));
            Mode.FootController.TeleportTo(side, Quaternion.LookRotation(Vector3.ProjectOnPlane(cycle.transform.position - side, Vector3.up).normalized));
            yield return Tur2WaitSim(0.6f);
            Hub.TriggerTouchInteract();
            yield return Tur2WaitSim(1.3f);
            bool mounted = Mode.CurrentMode == ControlMode.Cycling && Mode.CurrentBicycle == cycle;
            float ridden = 0f, maxLean = 0f, crankDeg = 0f;
            bool dismounted = false;
            if (mounted)
            {
                Vector3 b0 = cycle.transform.position;
                Quaternion prevCrank = crankTf != null ? crankTf.localRotation : Quaternion.identity;
                float t0 = Time.time;
                while (Time.time - t0 < 3.4f)
                {
                    float el = Time.time - t0;
                    Hub.SetTouchGas(true);
                    Hub.SetTouchSteerRight(el >= 1.2f && el < 2.3f);
                    Hub.SetTouchSteerLeft(el >= 2.3f && el < 3.3f);
                    yield return null;
                    ridden = Mathf.Max(ridden, Vector3.Distance(b0, cycle.transform.position));
                    maxLean = Mathf.Max(maxLean, Mathf.Abs(cycle.CurrentLeanAngle));
                    if (crankTf != null)
                    {
                        crankDeg += Quaternion.Angle(prevCrank, crankTf.localRotation);
                        prevCrank = crankTf.localRotation;
                    }
                }
                Hub.ClearAllTouchInputs();
                Hub.SetTouchHandbrake(true);
                float se = Time.time + 2.0f;
                while (Time.time < se && cycle.SpeedKmh > 0.8f) yield return null;
                Hub.ClearAllTouchInputs();
                Hub.TriggerTouchExitVehicle();
                yield return Tur2WaitSim(1.4f);
                if (Mode.CurrentMode == ControlMode.Cycling) { Hub.TriggerTouchInteract(); yield return Tur2WaitSim(1.2f); }
                dismounted = Mode.CurrentMode == ControlMode.OnFoot;
            }
            bool ok = mounted && ridden > 5.0f && dismounted && (isMoto ? maxLean > 6.0f : crankDeg > 180.0f);
            onDone(ok, maxLean, crankDeg);
        }
    }
}
#endif
