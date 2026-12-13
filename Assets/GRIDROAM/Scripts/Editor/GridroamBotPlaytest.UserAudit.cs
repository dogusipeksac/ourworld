#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.Vehicle;
using OurWorld.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode audit: Comprehensive runtime QA bot targeting:
    ///   1. Trees / props / poles / buildings blocking drivable roads
    ///   2. Invisible walls / oversized colliders blocking empty-looking roads
    ///   3. Real-physics Jump & Climb / Parkour courses & Aydos Castle ramp
    ///   4. iOS & Android HUD touch-target ergonomics (in Apple pt)
    ///   5. Android performance & rendering bottleneck census
    /// Report: Logs/BotAuditReport.txt
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator RunUserAudit()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 8f; // Wait for runtime builders & MobileShadowCasterOptimizer
            yield return CloseEverything();

            if (Mode == null || Hub == null)
            {
                Note("FATAL: PlayerModeController or InputHub missing");
                yield break;
            }

            // 1. Performance & Rendering Census
            _context = "perf-audit";
            AuditAndroidPerformance();
            yield return 0.5f;

            // 2. iOS & Android UI Touch-Target Audit
            _context = "ui-audit";
            AuditIosButtonSizes();
            yield return 0.5f;

            // 3. Road Obstacles (Trees, Props, Poles) + Invisible/Oversized Colliders on Roads
            _context = "road-audit";
            AuditRoadsAndBlockers();
            yield return 0.5f;

            // 4. Real-Physics Jump + Parkour + Climbing Ramp Audit
            _context = "jump-climb-audit";
            yield return AuditJumpAndParkourPhysics();
            yield return AuditAydosCastleRampClimb();

            // 5. Real Driving Sweep along main avenues to catch invisible walls & road trees
            _context = "drive-sweep";
            yield return AuditRoadCapsuleSweep();

            // 6. Farm & Production Simulation 2.0 Live Verification
            _context = "farm-audit";
            yield return AuditFarmSimulation();
        }

        private static IEnumerator AuditFarmSimulation()
        {
            Note("=== 6. FARM & PRODUCTION SIMULATION 2.0 AUDIT ===");
            FarmMachineStation[] stations = UnityEngine.Object.FindObjectsByType<FarmMachineStation>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Note($"World FarmMachineStations={stations.Length} (OrderBoards={stations.Count(s => s.IsOrderBoard)}, Machines={stations.Count(s => !s.IsOrderBoard)})");
            Note($"Farm Crops={FarmEconomyManager.Crops.Length}, Recipes={FarmProductionManager.Recipes.Length}, HotDemand={FarmItems.Name(FarmEconomyManager.GetHotDemandItem(), false)}");

            SaveData d = FarmEconomyManager.Data;
            if (d != null && SaveManager.Instance != null)
            {
                d.money = Mathf.Max(d.money, 5000);
                // Test buying all 4 machines, upgrading Mill, crafting multi-ingredient recipe, buying fertilizer & feed
                foreach (FarmMachineKind mk in new[] { FarmMachineKind.Dairy, FarmMachineKind.Kettle, FarmMachineKind.Mill, FarmMachineKind.Loom })
                {
                    FarmProductionManager.TryBuyMachine(mk, out string mMsg);
                    Note($"  Buy {mk}: owned={FarmProductionManager.IsOwned(mk)} ({mMsg})");
                }
                bool upOk = FarmProductionManager.TryUpgradeMachine(FarmMachineKind.Mill, out string upMsg);
                Note($"  Upgrade Mill: ok={upOk} lv={FarmProductionManager.GetMachineLevel(FarmMachineKind.Mill)} ({upMsg})");

                FarmEconomyManager.TryBuyFertilizerPack(out string fMsg);
                FarmEconomyManager.TryBuyAnimalFeedPack(out string aMsg);
                Note($"  Supplies: fert={d.invFertilizer} ({fMsg}) | feed={d.invAnimalFeed} ({aMsg})");

                // Craft multi-ingredient Menemen Sauce (2 Tomato + 2 Pepper) & Anatolian Rug (4 Wool + 1 Sunflower)
                d.invTomatoes += 4; d.invPeppers += 4; d.invWool += 6; d.invSunflowers += 3; d.invWheat += 4;
                bool c1 = FarmProductionManager.TryStart(FarmItem.MenemenSauce, out string c1m);
                bool c2 = FarmProductionManager.TryStart(FarmItem.AnatolianRug, out string c2m);
                bool c3 = FarmProductionManager.TryStart(FarmItem.AnimalFeed, out string c3m);
                Note($"  Multi-ingredient craft: Menemen={c1} ({c1m}) | Rug={c2} ({c2m}) | Feed={c3} ({c3m})");

                // Open both upgraded Farm UI panels to verify zero UI exceptions
                FarmPanelController fp = FarmPanelController.EnsureInstance();
                fp.Open();
                yield return 0.4f;
                fp.Close();
                FarmWorkshopPanelController wp = FarmWorkshopPanelController.EnsureInstance();
                wp.Open(FarmWorkshopPanelController.Focus.Production, FarmMachineKind.Loom);
                yield return 0.4f;
                wp.Close();
                Note($"  Farm UI panels opened & closed cleanly! FarmLv={FarmEconomyManager.GetFarmLevel()} XP={d.farmXp}");
            }
        }

        // =====================================================================
        // 1. ANDROID PERFORMANCE CENSUS
        // =====================================================================
        private static void AuditAndroidPerformance()
        {
            Note("=== 1. ANDROID PERFORMANCE AUDIT ===");
            GraphicsProfileManager gpm = GraphicsProfileManager.Instance;
            UniversalRenderPipelineAsset activeUrp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Note($"TargetFPS={Application.targetFrameRate} vSync={QualitySettings.vSyncCount} fixedDt={Time.fixedDeltaTime:F4} maxDt={Time.maximumDeltaTime:F4} tier={(gpm != null ? gpm.CurrentTier.ToString() : "null")}");
            if (activeUrp != null)
            {
                Note($"URP '{activeUrp.name}': renderScale={activeUrp.renderScale:F2} msaa={activeUrp.msaaSampleCount} hdr={activeUrp.supportsHDR} " +
                     $"shadowDist={activeUrp.shadowDistance:F1} cascades={activeUrp.shadowCascadeCount} shadowRes={activeUrp.mainLightShadowmapResolution} " +
                     $"addLights={activeUrp.additionalLightsRenderingMode} maxAddLights={activeUrp.maxAdditionalLightsCount} " +
                     $"opaqueTex={activeUrp.supportsCameraOpaqueTexture} depthTex={activeUrp.supportsCameraDepthTexture} srpBatcher={activeUrp.useSRPBatcher}");
            }
            Camera cam = Camera.main;
            if (cam != null)
            {
                var uac = cam.GetUniversalAdditionalCameraData();
                Note($"MainCam: farClip={cam.farClipPlane:F0} postFX={(uac != null && uac.renderPostProcessing)} aa={(uac != null ? uac.antialiasing.ToString() : "none")} shadows={(uac != null && uac.renderShadows)}");
            }

            Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int meshR = 0, skinnedR = 0, shadowCasters = 0, particleR = 0, dynamicShadowCasters = 0;
            var shadowByParent = new Dictionary<string, int>();
            foreach (Renderer r in allRenderers)
            {
                if (!r.enabled) continue;
                if (r is MeshRenderer) meshR++;
                else if (r is SkinnedMeshRenderer) skinnedR++;
                else if (r is ParticleSystemRenderer) particleR++;

                if (r.shadowCastingMode != ShadowCastingMode.Off)
                {
                    shadowCasters++;
                    if (r.GetComponentInParent<Rigidbody>() != null || r.GetComponentInParent<ProceduralHumanoid>() != null)
                        dynamicShadowCasters++;
                    string rootName = r.transform.root != null ? r.transform.root.name : r.name;
                    shadowByParent[rootName] = shadowByParent.TryGetValue(rootName, out int c) ? c + 1 : 1;
                }
            }
            Note($"Renderers: total={allRenderers.Length} mesh={meshR} skinned={skinnedR} particles={particleR} shadowCasters={shadowCasters} (dynamic={dynamicShadowCasters})");
            Note("Top shadow-casting roots: " + string.Join(", ", shadowByParent.OrderByDescending(kv => kv.Value).Take(12).Select(kv => $"{kv.Key}:{kv.Value}")));

            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int shadowLights = lights.Count(l => l.enabled && l.shadows != LightShadows.None);
            Note($"Lights: active={lights.Count(l => l.enabled)} shadowLights={shadowLights} byType=" +
                 string.Join(",", lights.Where(l => l.enabled).GroupBy(l => l.type).Select(g => $"{g.Key}:{g.Count()}")));

            Collider[] cols = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int nonConvexMeshCols = cols.Count(c => c is MeshCollider mc && !mc.convex);
            int triggers = cols.Count(c => c.isTrigger);
            Rigidbody[] rbs = UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int nonKinRbs = rbs.Count(rb => !rb.isKinematic);
            Animator[] anims = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Note($"Physics/Scene: colliders={cols.Length} (triggers={triggers}, nonConvexMesh={nonConvexMeshCols}) rbs={rbs.Length} (nonKin={nonKinRbs}) animators={anims.Length} canvases={canvases.Length}");

            MonoBehaviour[] mbs = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var topMbs = mbs.Where(m => m != null && m.enabled)
                .GroupBy(m => m.GetType().Name)
                .OrderByDescending(g => g.Count())
                .Take(20)
                .Select(g => $"{g.Key}:{g.Count()}");
            Note($"Active MonoBehaviours={mbs.Length} Top20: " + string.Join(", ", topMbs));

            Material[] allMats = Resources.FindObjectsOfTypeAll<Material>();
            Note($"Loaded Materials count={allMats.Length}, MobileShadowCasterOptimizer disabled={MobileShadowCasterOptimizer.LastDisabledCount}/{MobileShadowCasterOptimizer.LastCheckedCount}");
        }

        // =====================================================================
        // 2. iOS & ANDROID BUTTON SIZE ERGONOMICS AUDIT
        // =====================================================================
        private static void AuditIosButtonSizes()
        {
            Note("=== 2. iOS BUTTON SIZE AUDIT ===");
            GameHUDController hud = UnityEngine.Object.FindFirstObjectByType<GameHUDController>();
            if (hud == null) { Note("BUG: GameHUDController not found"); return; }

            Transform safeRoot = hud.transform.Find("SafeAreaRoot") ?? hud.transform;

            // Simulate iPhone 15 (393pt height, 2556x1179, 460 DPI -> refH = 1080*0.76 = 820.8)
            // and iPhone SE (375pt height, 1334x750, 326 DPI -> refH = 820.8)
            float ptPerRefUnit_iPhone15 = 393f / (1080f * 0.76f);
            float ptPerRefUnit_iPhoneSE = 375f / (1080f * 0.76f);
            float ptPerRefUnit_iPad = 768f / (1080f * 1.15f);

            string[] hudButtonNames =
            {
                "Btn_Jump", "Btn_Attack", "Btn_Sprint", "Btn_Interact", "Btn_Phone",
                "Btn_MainMenu", "Btn_Backpack", "Btn_OpenWorldCityHub", "Btn_PhotoMode",
                "Btn_CancelJob", "Btn_SteerLeft", "Btn_SteerRight", "Btn_Gas", "Btn_Brake",
                "Btn_Handbrake", "Btn_ExitCar", "VirtualJoystick_BG",
                "MobileGtaTacticalBar", "MobileDrivingUtilityBar"
            };

            int tooSmallCount = 0;
            foreach (string name in hudButtonNames)
            {
                RectTransform rt = FindDescendant(safeRoot, name);
                if (rt == null) { Note($"  [MISSING] {name}"); continue; }
                Vector2 sz = rt.rect.size;
                if (sz.x < 1f || sz.y < 1f) sz = rt.sizeDelta;
                Graphic g = rt.GetComponent<Graphic>();
                Vector4 rp = g != null ? g.raycastPadding : Vector4.zero;
                float effW = sz.x - rp.x - rp.z;
                float effH = sz.y - rp.y - rp.w;
                float w15 = effW * ptPerRefUnit_iPhone15;
                float h15 = effH * ptPerRefUnit_iPhone15;
                float hSE = effH * ptPerRefUnit_iPhoneSE;
                float hPad = effH * ptPerRefUnit_iPad;
                bool tiny = h15 < 34f || w15 < 34f;
                if (tiny) tooSmallCount++;
                Note($"  {(tiny ? "TOO_SMALL" : "OK       ")} {name,-26} vis={sz.x:F0}x{sz.y:F0} hit={effW:F0}x{effH:F0} | iPhone15={w15:F1}x{h15:F1}pt | iPhoneSE_h={hSE:F1}pt | iPad_h={hPad:F1}pt");

                if (name.Contains("Bar"))
                {
                    Button[] children = rt.GetComponentsInChildren<Button>(true);
                    foreach (Button cb in children)
                    {
                        RectTransform crt = cb.transform as RectTransform;
                        Vector2 csz = crt.rect.size;
                        if (csz.x < 1f || csz.y < 1f) csz = crt.sizeDelta;
                        Vector4 crp = cb.targetGraphic != null ? cb.targetGraphic.raycastPadding : Vector4.zero;
                        float cw15 = (csz.x - crp.x - crp.z) * ptPerRefUnit_iPhone15;
                        float ch15 = (csz.y - crp.y - crp.w) * ptPerRefUnit_iPhone15;
                        if (ch15 < 34f || cw15 < 34f) tooSmallCount++;
                        Note($"    {(ch15 < 34f || cw15 < 34f ? "TOO_SMALL" : "OK       ")} child '{cb.name}' vis={csz.x:F0}x{csz.y:F0} | iPhone15_hit={cw15:F1}x{ch15:F1}pt");
                    }
                }
            }
            Note($"UI Summary: {tooSmallCount} HUD controls below 34pt effective touch target on iPhone 15!");
        }

        private static RectTransform FindDescendant(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == exactName) return t as RectTransform;
            return null;
        }

        // =====================================================================
        // 3. ROAD TREES, PROPS & INVISIBLE/OVERSIZED COLLIDERS AUDIT
        // =====================================================================
        private static void AuditRoadsAndBlockers()
        {
            Note("=== 3. EXACT ROAD OBSTACLES & INVISIBLE BLOCKERS AUDIT ===");
            HamidiyeFullStreetNetworkBuilder net = HamidiyeFullStreetNetworkBuilder.Instance;
            List<Bounds> coreRoads = RoadClearanceAndColliderSanitizer.CollectCoreBakedRoadRects();
            Note($"RoadSanitizer stats: fixedOversizedCols={RoadClearanceAndColliderSanitizer.LastFixedOversizedColliders}, movedTrees={RoadClearanceAndColliderSanitizer.LastMovedRoadTrees}, hiddenTrees={RoadClearanceAndColliderSanitizer.LastHiddenRoadTrees}");
            Note($"Exact roads: HamidiyeSegments={(net != null ? net.RoadSegments.Count : 0)}, CoreBakedRoads={coreRoads.Count}");

            Collider[] allCols = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            // 3a. Exact tree/bush trunk check on drivable asphalt
            var roadTrees = new List<string>();
            foreach (Transform t in allTransforms)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                string n = t.name;
                bool isTreeRoot =
                    n.StartsWith("OW_PlaneTree", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("OW_CypressTree", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("OW_AydosPineTree", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("District_CinarTree", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("District_AydosPine", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("SpringBlossomTree", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("AydosPine", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Seyyid_Tree", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Havadis_Tree", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("Ataturk_Pine", StringComparison.OrdinalIgnoreCase);
                if (!isTreeRoot) continue;
                if (t.parent != null && (t.parent.name.StartsWith("District_CinarTree") || t.parent.name.StartsWith("District_AydosPine"))) continue;

                Vector3 p = t.position;
                if (RoadClearanceAndColliderSanitizer.IsPointOnAnyRoad(p.x, p.z, 0.35f, net, coreRoads, out _, out _))
                {
                    roadTrees.Add($"TREE-ON-ROAD '{HierPath(t, 4)}' at {p:F1} (root={t.root.name})");
                }
            }

            // 3b. Oversized/phantom colliders on drivable asphalt
            var phantomOnRoad = new List<string>();
            foreach (Collider c in allCols)
            {
                if (c == null || !c.enabled || c.isTrigger || c is TerrainCollider || c is WheelCollider) continue;
                if (c.GetComponentInParent<SedanVehicleController>() != null || c.GetComponentInParent<PlayerFootController>() != null) continue;
                if (c.GetComponentInParent<CharacterController>() != null || c.GetComponentInParent<ProceduralHumanoid>() != null) continue;

                Bounds cb = c.bounds;
                if (cb.size.y < 0.25f || cb.min.y > 2.2f || cb.size.x > 40f || cb.size.z > 40f) continue;

                if (!RoadClearanceAndColliderSanitizer.IsPointOnAnyRoad(cb.center.x, cb.center.z, 0.4f, net, coreRoads, out _, out _)) continue;

                MeshRenderer mr = c.GetComponent<MeshRenderer>();
                bool hasVisibleMesh = mr != null && mr.enabled;
                bool oversized = hasVisibleMesh && (cb.size.x > mr.bounds.size.x * 2.5f + 1.0f || cb.size.z > mr.bounds.size.z * 2.5f + 1.0f);
                bool invisible = c.GetComponentsInChildren<Renderer>(false).All(r => !r.enabled);
                if (invisible || oversized)
                {
                    phantomOnRoad.Add($"{(oversized ? "OVERSIZED" : "INVISIBLE")} '{HierPath(c.transform, 4)}' ({c.GetType().Name}) at {cb.center:F1} size={cb.size:F1} (root={c.transform.root.name})");
                }
            }

            Note($"Exact Road Trees remaining: {roadTrees.Count}");
            foreach (string s in roadTrees.Take(30)) Note("  " + s);
            Note($"Exact Invisible/Oversized Colliders on Roads remaining: {phantomOnRoad.Count}");
            foreach (string s in phantomOnRoad.Take(30)) Note("  " + s);
        }

        // =====================================================================
        // 4. REAL-PHYSICS JUMP, PARKOUR & CLIMBING RAMP AUDIT
        // =====================================================================
        private static IEnumerator AuditJumpAndParkourPhysics()
        {
            Note("=== 4. REAL-PHYSICS JUMP & PARKOUR AUDIT ===");
            yield return CloseEverything();
            if (Mode.IsDriving) { Mode.TryExitVehicle(); yield return 1f; }

            // 4a. Measure flat-ground jump height & TouchJumpButtonBinder
            Vector3 flatPos = new Vector3(0f, 0.2f, 10f);
            Mode.FootController.TeleportTo(flatPos, Quaternion.identity);
            yield return 0.6f;
            float startY = Mode.FootController.transform.position.y;
            float peakY = startY;
            Hub.SetTouchJumpHeld(true);
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1.0f)
            {
                float y = Mode.FootController.transform.position.y;
                if (y > peakY) peakY = y;
                yield return null;
            }
            Hub.SetTouchJumpHeld(false);
            float measuredJumpHeight = peakY - startY;
            Note($"Flat-ground jump test (SetTouchJumpHeld): startY={startY:F2} peakY={peakY:F2} measuredHeight={measuredJumpHeight:F2}m");
            if (measuredJumpHeight < 0.5f)
            {
                Note("BUG: Player barely jumped or did NOT jump via SetTouchJumpHeld!");
            }

            // 4b. Test ALL 3 Parkour courses with REAL physics jumps (NO teleporting between pads!)
            ParkourAndPhotoQuestManager pk = ParkourAndPhotoQuestManager.Instance;
            if (pk == null) { Note("BUG: ParkourAndPhotoQuestManager missing"); yield break; }

            FieldInfo cpF = typeof(ParkourAndPhotoQuestManager).GetField("_cpIdx", BindingFlags.Instance | BindingFlags.NonPublic);

            for (int c = 0; c < ParkourAndPhotoQuestManager.ParkourCourses.Length; c++)
            {
                var def = ParkourAndPhotoQuestManager.ParkourCourses[c];
                _context = $"parkour-real-{def.Id}";
                Note($"--- Testing Parkour '{def.NameTr}' ({def.Platforms.Length} pads) ---");

                // Static geometry reachability math check
                Vector3 prevTop = def.StartPos;
                for (int p = 0; p < def.Platforms.Length; p++)
                {
                    Vector3 padCenter = def.Platforms[p];
                    float padHalfH = (p == def.Platforms.Length - 1) ? 0.18f : 0.16f;
                    float padTopY = padCenter.y + padHalfH;
                    float dy = padTopY - prevTop.y;
                    float horizDist = Vector2.Distance(new Vector2(prevTop.x, prevTop.z), new Vector2(padCenter.x, padCenter.z));
                    float edgeGap = Mathf.Max(0f, horizDist - (p == 0 ? 1.225f : 2.45f));
                    string flag = (dy > measuredJumpHeight + 0.15f) ? "IMPOSSIBLE_HEIGHT" : (edgeGap > 2.4f ? "WIDE_GAP" : "OK");
                    Note($"  Pad {p}: pos={padCenter:F1} topY={padTopY:F2} dy={dy:+0.00;-0.00}m horizDist={horizDist:F2}m edgeGap={edgeGap:F2}m [{flag}]");
                    prevTop = new Vector3(padCenter.x, padTopY, padCenter.z);
                }

                // Now actually try jumping from StartPos -> Pad 0 -> Pad 1 using real movement + jump!
                pk.StartParkourCourse(c);
                yield return 0.8f;

                int maxPadReached = 0;
                for (int p = 0; p < def.Platforms.Length && pk.IsParkourActive; p++)
                {
                    Vector3 target = def.Platforms[p];
                    bool reached = false;
                    for (int attempt = 0; attempt < 3 && !reached && pk.IsParkourActive; attempt++)
                    {
                        Vector3 pPos = Mode.FootController.transform.position;
                        Vector3 toPad = target - pPos;
                        toPad.y = 0f;
                        if (toPad.sqrMagnitude > 0.01f)
                        {
                            Mode.FootController.transform.rotation = Quaternion.LookRotation(toPad.normalized, Vector3.up);
                        }
                        // Align camera behind player so Vector2.up moves toward pad
                        Camera cam = Camera.main;
                        Vector2 moveVec = WorldDirToMoveInput(toPad.normalized, cam);
                        Hub.SetTouchMove(moveVec);
                        Hub.SetTouchSprint(true);
                        yield return 0.25f;
                        Hub.TriggerTouchJump();
                        float jt0 = Time.realtimeSinceStartup;
                        float localPeakY = pPos.y;
                        while (Time.realtimeSinceStartup - jt0 < 1.1f)
                        {
                            float cy = Mode.FootController.transform.position.y;
                            if (cy > localPeakY) localPeakY = cy;
                            int curCp = (int)cpF.GetValue(pk);
                            if (curCp > p || !pk.IsParkourActive) { reached = true; break; }
                            // Re-aim toward target mid-air
                            Vector3 rem = target - Mode.FootController.transform.position;
                            rem.y = 0f;
                            if (rem.sqrMagnitude > 0.25f) Hub.SetTouchMove(WorldDirToMoveInput(rem.normalized, cam));
                            else Hub.SetTouchMove(Vector2.zero);
                            yield return null;
                        }
                        Hub.SetTouchMove(Vector2.zero);
                        Hub.SetTouchSprint(false);
                        yield return 0.35f;
                        if ((int)cpF.GetValue(pk) > p || !pk.IsParkourActive) reached = true;
                        if (!reached)
                        {
                            Note($"  [attempt {attempt + 1}] failed jump to Pad {p} (target topY={target.y + 0.16f:F2}): playerPos={Mode.FootController.transform.position:F2}, peakY={localPeakY:F2}");
                            pk.RespawnAtLastParkourPad();
                            yield return 0.4f;
                        }
                    }

                    if (!reached)
                    {
                        Note($"BUG: Parkour '{def.NameTr}' UNPLAYABLE at Pad {p}/{def.Platforms.Length} with real physics jump!");
                        break;
                    }
                    maxPadReached = p + 1;
                }
                Note($"Parkour '{def.NameTr}' real-jump result: reached {maxPadReached}/{def.Platforms.Length} pads.");
                if (pk.IsParkourActive) pk.CancelParkour();
                yield return 0.5f;
            }
        }

        private static IEnumerator AuditAydosCastleRampClimb()
        {
            Note("=== 4c. AYDOS CASTLE STONE RAMP CLIMB AUDIT ===");
            // Aydos Castle ramp / courtyard around (236, 0, -138) -> (244, 3.2, -124)
            WorldAnchor[] anchors = UnityEngine.Object.FindObjectsByType<WorldAnchor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            WorldAnchor castleAnchor = anchors.FirstOrDefault(a => a.AnchorId != null && a.AnchorId.ToLowerInvariant().Contains("aydos") && a.AnchorId.ToLowerInvariant().Contains("castle"));
            if (castleAnchor == null)
            {
                castleAnchor = anchors.FirstOrDefault(a => a.AnchorId != null && a.AnchorId.ToLowerInvariant().Contains("castle"));
            }
            if (castleAnchor != null)
            {
                Note($"Found castle anchor '{castleAnchor.AnchorId}' at {castleAnchor.transform.position:F1}");
                // Approach from the West side where Aydos_Castle_WalkRamp begins (X - 26)
                Vector3 approach = castleAnchor.transform.position + new Vector3(-26f, 0.2f, 0f);
                if (Physics.Raycast(approach + Vector3.up * 15f, Vector3.down, out RaycastHit gh, 25f, ~0, QueryTriggerInteraction.Ignore))
                    approach.y = gh.point.y + 0.15f;
                Mode.FootController.TeleportTo(approach, Quaternion.identity);
                yield return 0.5f;

                float t0 = Time.realtimeSinceStartup;
                Vector3 target = castleAnchor.transform.position;
                bool reached = false;
                while (Time.realtimeSinceStartup - t0 < 12f)
                {
                    Vector3 cur = Mode.FootController.transform.position;
                    Vector3 d = target - cur;
                    d.y = 0f;
                    if (d.magnitude < 3.5f) { reached = true; break; }
                    Hub.SetTouchMove(WorldDirToMoveInput(d.normalized, Camera.main));
                    Hub.SetTouchSprint(true);
                    yield return null;
                }
                Hub.SetTouchMove(Vector2.zero);
                Hub.SetTouchSprint(false);
                Note($"Aydos Castle walk/climb test: reached={reached} finalPos={Mode.FootController.transform.position:F1} target={target:F1} dist={Vector3.Distance(Mode.FootController.transform.position, target):F1}m");
                if (!reached) Note("BUG: Player could not walk/climb up to Aydos Castle anchor!");
            }
            else
            {
                Note("Info: No Aydos Castle WorldAnchor found by name.");
            }
        }

        // =====================================================================
        // 5. CAPSULE SWEEP ALONG TRAFFIC ROAD NETWORK FOR HIDDEN BLOCKERS
        // =====================================================================
        private static IEnumerator AuditRoadCapsuleSweep()
        {
            Note("=== 5. TRAFFIC ROUTE BOX-CAST SWEEP ===");
            AmbientTrafficManager tm = UnityEngine.Object.FindFirstObjectByType<AmbientTrafficManager>();
            if (tm == null) { Note("No AmbientTrafficManager found."); yield break; }

            // Inspect waypoint loops via reflection if present
            FieldInfo[] fields = typeof(AmbientTrafficManager).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            int totalSegments = 0;
            var hitCounts = new Dictionary<string, (int count, Vector3 samplePos, Bounds colBounds)>();

            foreach (FieldInfo f in fields)
            {
                object val = f.GetValue(tm);
                if (val is IList list && list.Count > 1)
                {
                    List<Vector3> pts = new List<Vector3>();
                    foreach (object item in list)
                    {
                        if (item is Vector3 v) pts.Add(v);
                        else if (item is Transform tr && tr != null) pts.Add(tr.position);
                    }
                    if (pts.Count < 2) continue;
                    for (int i = 0; i < pts.Count; i++)
                    {
                        Vector3 a = pts[i];
                        Vector3 b = pts[(i + 1) % pts.Count];
                        Vector3 diff = b - a;
                        float dist = diff.magnitude;
                        if (dist < 1f || dist > 150f) continue;
                        totalSegments++;
                        Vector3 dir = diff / dist;
                        RaycastHit[] hits = Physics.BoxCastAll(
                            a + Vector3.up * 1.1f,
                            new Vector3(0.85f, 0.7f, 0.85f),
                            dir,
                            Quaternion.LookRotation(dir, Vector3.up),
                            dist,
                            ~0,
                            QueryTriggerInteraction.Ignore);
                        foreach (RaycastHit h in hits)
                        {
                            Collider c = h.collider;
                            if (c == null || c is TerrainCollider || c is WheelCollider) continue;
                            if (c.GetComponentInParent<SedanVehicleController>() != null || c.GetComponentInParent<PlayerFootController>() != null || c.GetComponentInParent<ProceduralHumanoid>() != null) continue;
                            if (c.bounds.size.y < 0.25f || c.bounds.min.y > 2.2f) continue;
                            string hp = HierPath(c.transform, 4);
                            if (!hitCounts.TryGetValue(hp, out var info))
                                hitCounts[hp] = (1, h.point, c.bounds);
                            else
                                hitCounts[hp] = (info.count + 1, info.samplePos, info.colBounds);
                        }
                    }
                }
            }

            Note($"Swept {totalSegments} traffic road segments; unique solid blockers hit={hitCounts.Count}");
            foreach (var kv in hitCounts.OrderByDescending(x => x.Value.count).Take(40))
            {
                Note($"  SWEEP-HIT x{kv.Value.count} '{kv.Key}' at {kv.Value.samplePos:F1} colSize={kv.Value.colBounds.size:F1}");
            }
            yield return null;
        }

        private static Vector2 WorldDirToMoveInput(Vector3 worldDir, Camera cam)
        {
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 0.0001f) return Vector2.zero;
            worldDir.Normalize();
            if (cam == null) return new Vector2(worldDir.x, worldDir.z);
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward; else fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            return new Vector2(Vector3.Dot(worldDir, right), Vector3.Dot(worldDir, fwd)).normalized;
        }
    }
}
#endif
