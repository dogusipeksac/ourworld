#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// -botMode drawaudit: detailed draw-overhead audit at the exact idle Selman Street viewpoint,
    /// plus 6 fixed-viewpoint before/after comparison screenshots.
    ///
    /// Writes Logs/DrawAudit/&lt;-drawTag&gt;/ :
    ///   - draw_audit.txt  : Top 40 visible renderers grouped by shader, material, root object, and triangles;
    ///                       SRP Batcher-incompatible shaders; MaterialPropertyBlock users; shadow casters.
    ///   - views.csv       : Per-view render counters for the 6 fixed comparison viewpoints.
    ///   - 01..06_*.png    : Fixed 6-viewpoint comparison screenshots (before/after visual parity check).
    ///
    /// Optional CLI args: -drawTag &lt;name&gt; (default "run")  -drawTier &lt;Low|Medium|High|Ultra&gt; (default "Low")  -drawHour &lt;hour&gt; (default "14")
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static string DrawAuditDir => Path.Combine(Directory.GetCurrentDirectory(), "Logs", "DrawAudit", Arg("-drawTag", "run"));

        private static readonly ArtView[] DrawAuditViews =
        {
            Walk("01_idle_selman", -6f, 4f, 90f, 58f),
            Walk("02_selman_west", 34f, 1f, 270f, 58f),
            Walk("03_clock_square", -10f, 122f, 0f, 58f),
            Walk("04_mall", -100f, -70f, 330f, 58f),
            Walk("05_lake", -160f, 0f, 270f, 58f),
            new ArtView("06_bridge", V(-565f, 0.2f, -45f), V(-562f, 21.5f, -64f), V(-665f, 13.5f, 2f), 54f),
            new ArtView("07_castle", V(222.0f, 10.8f, -142.0f), V(222.0f, 10.8f, -142.0f), V(264.0f, 5.8f, -118.0f), 58f),
        };

        private static readonly MethodInfo MiSrpCompatCode = typeof(ShaderUtil).GetMethod(
            "GetSRPBatcherCompatibilityCode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo MiSrpCompatReason = typeof(ShaderUtil).GetMethod(
            "GetSRPBatcherCompatibilityIssueReason", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo MiActiveSubshader = typeof(ShaderUtil).GetMethod(
            "GetShaderActiveSubshaderIndex", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        private sealed class DrawGroupAcc
        {
            public string Key;
            public string Extra;
            public int Renderers;
            public int ShadowCasters;
            public int MpbCount;
            public long Triangles;
            public readonly HashSet<string> SubItems = new HashSet<string>();
        }

        private sealed class VisibleRendererEntry
        {
            public Renderer Renderer;
            public string RootPath;
            public string FullPath;
            public string ShaderName;
            public string MaterialName;
            public long Triangles;
            public bool CastsShadow;
            public bool HasMpb;
            public Vector3 BoundsSize;
            public float BoundsMaxY;
        }

        private static IEnumerator Play_drawaudit()
        {
            _context = "drawaudit";
            string outDir = DrawAuditDir;
            Directory.CreateDirectory(outDir);

            yield return 14f;
            if (MainMenuController.IsMenuActive && MainMenuController.Instance != null)
            {
                MainMenuController.Instance.ResumeOrEnterWorld();
            }
            yield return 4f;
            yield return CloseEverything();

            if (Mode == null || Mode.FootController == null)
            {
                Note("INCONCLUSIVE: player unavailable for drawaudit");
                yield break;
            }

            // Suppress police quietly during audit
            PoliceWantedSystem police = PoliceWantedSystem.Instance;
            bool policeWasEnabled = police != null && police.enabled;
            if (police != null)
            {
                police.ClearWantedQuietly();
                police.enabled = false;
            }

            // Apply deterministic quality tier & atmosphere
            string tierArg = Arg("-drawTier", "Low");
            if (Enum.TryParse(tierArg, true, out OurWorld.Core.GraphicsTier parsedTier))
            {
                UnityEngine.Object.FindAnyObjectByType<GraphicsProfileManager>()?.ApplyTier(parsedTier, false);
            }
            float hour = float.Parse(Arg("-drawHour", "14"), CultureInfo.InvariantCulture);
            UnityEngine.Random.InitState(1337);
            DayNightCycle.Instance?.SetTimeOfDay(hour);
            NeighborhoodWeatherSystem.Instance?.SetWeatherImmediate(NeighborhoodWeatherState.Clear, 0f);

            // Teleport to exact idle Selman Street viewpoint and allow 4s warmup (WorldDrawBatcher + UiCanvasOptimizer + streaming)
            Vector3 idlePos = Ground(new Vector3(-6f, 0.2f, 4f));
            Quaternion idleRot = Quaternion.Euler(0f, 90f, 0f);
            Mode.FootController.TeleportTo(idlePos, idleRot);
            ThirdPersonCameraRig camRig = UnityEngine.Object.FindAnyObjectByType<ThirdPersonCameraRig>();
            camRig?.SnapBehindTargetImmediate();
            yield return 4.0f;
            yield return CloseEverything();

            DayNightCycle.Instance?.SetTimeOfDay(hour);
            Mode.FootController.TeleportTo(idlePos, idleRot);
            camRig?.SnapBehindTargetImmediate();
            UrpRealismLightingOverhaul.Instance?.ForceRefreshProbesNear(idlePos, synchronous: true);
            yield return 0.5f;

            // 1. Run idle draw audit
            _context = "drawaudit_idle";
            string reportText = BuildIdleDrawAuditReport(tierArg, hour);
            string reportPath = Path.Combine(outDir, "draw_audit.txt");
            File.WriteAllText(reportPath, reportText, Encoding.UTF8);

            // 2. Capture 6 fixed comparison viewpoints
            var csv = new StringBuilder("view,render_ms,batches,draw_calls,setpass,tris,verts,shadow_casters,visible_renderers,visible_tris,visible_materials,tex_mb,mesh_mb\n");
            foreach (ArtView v in DrawAuditViews)
            {
                _context = "drawaudit_" + v.Name;
                Vector3 lookFlat = Vector3.ProjectOnPlane(v.Look - v.Stand, Vector3.up);
                Quaternion standRot = lookFlat.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(lookFlat.normalized, Vector3.up)
                    : Quaternion.identity;
                Mode.FootController.TeleportTo(Ground(v.Stand), standRot);
                yield return 1.5f;
                yield return CloseEverything();
                DayNightCycle.Instance?.SetTimeOfDay(hour);
                Mode.FootController.TeleportTo(Ground(v.Stand), standRot);
                UrpRealismLightingOverhaul.Instance?.ForceRefreshProbesNear(v.Stand, synchronous: true);
                yield return 0.5f;
                yield return DrawAuditShot(v, outDir, csv);
            }

            File.WriteAllText(Path.Combine(outDir, "views.csv"), csv.ToString(), Encoding.UTF8);

            if (police != null)
            {
                police.ClearWantedQuietly();
                police.enabled = policeWasEnabled;
            }

            Note("drawaudit complete -> " + outDir);
        }

        private static string BuildIdleDrawAuditReport(string tierArg, float hour)
        {
            var sb = new StringBuilder(32768);
            Camera cam = Camera.main;
            if (cam == null)
            {
                Note("[DRAWAUDIT] ERROR: Camera.main is null");
                return "ERROR: Camera.main is null\n";
            }

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            float[] cull = cam.layerCullDistances;
            HashSet<Renderer> lodHidden = ArtHiddenByLod(cam);

            Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Canvas[] allCanvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int activeCanvases = 0;
            for (int i = 0; i < allCanvases.Length; i++)
            {
                if (allCanvases[i] != null && allCanvases[i].enabled && allCanvases[i].gameObject.activeInHierarchy)
                    activeCanvases++;
            }

            var visibleList = new List<VisibleRendererEntry>(2048);
            var byShader = new Dictionary<string, DrawGroupAcc>(StringComparer.Ordinal);
            var byMaterial = new Dictionary<string, DrawGroupAcc>(StringComparer.Ordinal);
            var byRoot = new Dictionary<string, DrawGroupAcc>(StringComparer.Ordinal);
            var visShadowByRoot = new Dictionary<string, DrawGroupAcc>(StringComparer.Ordinal);
            var allShadowByRoot = new Dictionary<string, DrawGroupAcc>(StringComparer.Ordinal);
            var mpbGroups = new Dictionary<string, DrawGroupAcc>(StringComparer.Ordinal);
            var smallShadowGroups = new Dictionary<string, DrawGroupAcc>(StringComparer.Ordinal);
            var uniqueShaders = new Dictionary<Shader, int>();
            var visibleShaders = new Dictionary<Shader, int>();
            var uniqueVisMats = new HashSet<Material>();
            var uniqueAllMats = new HashSet<Material>();

            int activeRendererCount = 0;
            int totalShadowCasters = 0;
            int visibleShadowCasters = 0;
            int totalMpbRenderers = 0;
            int visibleMpbRenderers = 0;
            int smallShadowTotal = 0;
            long totalVisibleTris = 0;

            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer r = allRenderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                activeRendererCount++;

                bool castsShadow = r.shadowCastingMode != ShadowCastingMode.Off;
                bool hasMpb = r.HasPropertyBlock();
                string rootPath = ArtPath(r.transform, 3);
                Mesh mesh = ArtMeshOf(r);
                long tris = mesh != null ? ArtTris(mesh) : 0;

                Material[] mats = r.sharedMaterials;
                Shader primaryShader = null;
                string primaryShaderName = "NULL";
                string primaryMatName = "NULL";
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    uniqueAllMats.Add(mat);
                    if (primaryMatName == "NULL") primaryMatName = mat.name;
                    if (mat.shader != null)
                    {
                        if (primaryShader == null)
                        {
                            primaryShader = mat.shader;
                            primaryShaderName = mat.shader.name;
                        }
                        uniqueShaders.TryGetValue(mat.shader, out int sc);
                        uniqueShaders[mat.shader] = sc + 1;
                    }
                }

                if (castsShadow)
                {
                    totalShadowCasters++;
                    AccumulateGroup(allShadowByRoot, rootPath, primaryShaderName, tris, true, hasMpb, r.name);
                    Vector3 bsz = r.bounds.size;
                    if (bsz.y < 0.35f || (r.bounds.max.y <= 0.28f && bsz.y < 0.45f))
                    {
                        smallShadowTotal++;
                        AccumulateGroup(smallShadowGroups, rootPath, $"{bsz.x:F2}x{bsz.y:F2}x{bsz.z:F2}", tris, true, hasMpb, r.name);
                    }
                }

                bool isVisible = false;
                if (!lodHidden.Contains(r) && GeometryUtility.TestPlanesAABB(planes, r.bounds))
                {
                    float limit = cull[r.gameObject.layer] > 0f ? cull[r.gameObject.layer] : cam.farClipPlane;
                    float dist = Vector3.Distance(r.bounds.ClosestPoint(cam.transform.position), cam.transform.position);
                    if (dist <= limit)
                    {
                        isVisible = true;
                    }
                }

                if (hasMpb)
                {
                    totalMpbRenderers++;
                    if (isVisible) visibleMpbRenderers++;
                    string mpbKey = $"{rootPath} [{primaryShaderName}]";
                    AccumulateGroup(mpbGroups, mpbKey, isVisible ? "VISIBLE" : "offscreen", tris, castsShadow, true, r.name);
                }

                if (!isVisible) continue;

                totalVisibleTris += tris;
                if (castsShadow)
                {
                    visibleShadowCasters++;
                    AccumulateGroup(visShadowByRoot, rootPath, primaryShaderName, tris, true, hasMpb, r.name);
                }

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    uniqueVisMats.Add(mat);
                    if (mat.shader != null)
                    {
                        visibleShaders.TryGetValue(mat.shader, out int vc);
                        visibleShaders[mat.shader] = vc + 1;
                    }
                }

                string matKey = $"{primaryMatName} ({primaryShaderName})";
                AccumulateGroup(byShader, primaryShaderName, "", tris, castsShadow, hasMpb, primaryMatName);
                AccumulateGroup(byMaterial, matKey, primaryShaderName, tris, castsShadow, hasMpb, rootPath);
                AccumulateGroup(byRoot, rootPath, primaryShaderName, tris, castsShadow, hasMpb, primaryMatName);

                visibleList.Add(new VisibleRendererEntry
                {
                    Renderer = r,
                    RootPath = rootPath,
                    FullPath = ArtPath(r.transform, 6),
                    ShaderName = primaryShaderName,
                    MaterialName = primaryMatName,
                    Triangles = tris,
                    CastsShadow = castsShadow,
                    HasMpb = hasMpb,
                    BoundsSize = r.bounds.size,
                    BoundsMaxY = r.bounds.max.y
                });
            }

            // Header summary
            sb.AppendLine("=== GRIDROAM IDLE DRAW AUDIT ===");
            sb.AppendLine($"Tier={tierArg} Hour={hour:F1} CamPos={cam.transform.position:F1} CamFwd={cam.transform.forward:F2}");
            sb.AppendLine($"ActiveRenderers={activeRendererCount} VisibleRenderers={visibleList.Count} VisibleTris={totalVisibleTris}");
            sb.AppendLine($"UniqueMaterials(all/vis)={uniqueAllMats.Count}/{uniqueVisMats.Count} UniqueShaders(all/vis)={uniqueShaders.Count}/{visibleShaders.Count}");
            sb.AppendLine($"ShadowCasters(all/vis/small<0.35m)={totalShadowCasters}/{visibleShadowCasters}/{smallShadowTotal}");
            sb.AppendLine($"PropertyBlockRenderers(all/vis)={totalMpbRenderers}/{visibleMpbRenderers} ActiveCanvases={activeCanvases}");
            sb.AppendLine();

            Note($"[DRAWAUDIT] Summary: visRend={visibleList.Count} activeRend={activeRendererCount} visTris={totalVisibleTris} mats={uniqueAllMats.Count}/{uniqueVisMats.Count} shadows={totalShadowCasters}/{visibleShadowCasters} smallShadow={smallShadowTotal} mpb={totalMpbRenderers}/{visibleMpbRenderers} canvases={activeCanvases}");

            // Section 1: SRP Batcher Incompatible Shaders
            sb.AppendLine("--- 1. SRP BATCHER INCOMPATIBLE SHADERS (all active & visible shaders) ---");
            int incompatCount = 0;
            foreach (var kv in uniqueShaders.OrderByDescending(x => x.Value))
            {
                Shader s = kv.Key;
                if (s == null) continue;
                string issues = CheckSrpBatcherCompatibility(s, out bool anyIncompatible, out bool activeIncompatible);
                if (anyIncompatible)
                {
                    incompatCount++;
                    visibleShaders.TryGetValue(s, out int visCnt);
                    string line = $"  [SRP-INCOMPAT] activeBad={activeIncompatible} vis={visCnt} all={kv.Value} shader='{s.name}' :: {issues}";
                    sb.AppendLine(line);
                    Note("[DRAWAUDIT]" + line);
                }
            }
            if (incompatCount == 0)
            {
                sb.AppendLine("  (none - all active shaders are SRP Batcher compatible!)");
                Note("[DRAWAUDIT] SRP Batcher incompatible shaders: 0");
            }
            sb.AppendLine();

            // Section 2: MaterialPropertyBlock Users
            sb.AppendLine($"--- 2. MATERIAL PROPERTY BLOCK USERS (total={totalMpbRenderers}, visible={visibleMpbRenderers}) ---");
            foreach (DrawGroupAcc g in mpbGroups.Values.OrderByDescending(x => x.Renderers).Take(40))
            {
                string line = $"  count={g.Renderers,4} tris={g.Triangles,7} [{g.Extra}] {g.Key} :: {string.Join(", ", g.SubItems.Take(5))}";
                sb.AppendLine(line);
                Note("[DRAWAUDIT-MPB]" + line);
            }
            if (mpbGroups.Count == 0)
            {
                sb.AppendLine("  (none)");
                Note("[DRAWAUDIT-MPB] none");
            }
            sb.AppendLine();

            // Section 3: Top 40 Visible by Shader
            sb.AppendLine("--- 3. TOP 40 VISIBLE RENDERERS BY SHADER ---");
            foreach (DrawGroupAcc g in byShader.Values.OrderByDescending(x => x.Renderers).ThenByDescending(x => x.Triangles).Take(40))
            {
                sb.AppendLine($"  rend={g.Renderers,4} tris={g.Triangles,8} mats={g.SubItems.Count,3} shad={g.ShadowCasters,4} mpb={g.MpbCount,3}  {g.Key}");
            }
            sb.AppendLine();

            // Section 4: Top 40 Visible by Material
            sb.AppendLine("--- 4. TOP 40 VISIBLE RENDERERS BY MATERIAL ---");
            foreach (DrawGroupAcc g in byMaterial.Values.OrderByDescending(x => x.Renderers).ThenByDescending(x => x.Triangles).Take(40))
            {
                sb.AppendLine($"  rend={g.Renderers,4} tris={g.Triangles,8} shad={g.ShadowCasters,4} mpb={g.MpbCount,3}  {g.Key}");
            }
            sb.AppendLine();

            // Section 5: Top 40 Visible by Root Object
            sb.AppendLine("--- 5. TOP 40 VISIBLE RENDERERS BY ROOT OBJECT ---");
            int rootIdx = 0;
            foreach (DrawGroupAcc g in byRoot.Values.OrderByDescending(x => x.Renderers).ThenByDescending(x => x.Triangles).Take(40))
            {
                string line = $"  rend={g.Renderers,4} tris={g.Triangles,8} mats={g.SubItems.Count,3} shad={g.ShadowCasters,4} mpb={g.MpbCount,3}  {g.Key}";
                sb.AppendLine(line);
                if (rootIdx++ < 15) Note("[DRAWAUDIT-ROOT]" + line);
            }
            sb.AppendLine();

            // Section 6: Top 40 Most Expensive Visible Renderers by Triangles
            sb.AppendLine("--- 6. TOP 40 MOST EXPENSIVE VISIBLE RENDERERS BY TRIANGLES ---");
            int triIdx = 0;
            foreach (VisibleRendererEntry e in visibleList.OrderByDescending(x => x.Triangles).Take(40))
            {
                string line = $"  tris={e.Triangles,7} shad={(e.CastsShadow ? 1 : 0)} mpb={(e.HasMpb ? 1 : 0)} mat='{e.MaterialName}' shader='{e.ShaderName}' path={e.FullPath}";
                sb.AppendLine(line);
                if (triIdx++ < 15) Note("[DRAWAUDIT-TRI]" + line);
            }
            sb.AppendLine();

            // Section 7: Shadow Casters (Visible & Scene-wide Top 40 + Small < 0.35m)
            sb.AppendLine($"--- 7A. TOP 40 VISIBLE SHADOW CASTERS BY ROOT (total visible={visibleShadowCasters}) ---");
            foreach (DrawGroupAcc g in visShadowByRoot.Values.OrderByDescending(x => x.Renderers).Take(40))
            {
                sb.AppendLine($"  shad={g.Renderers,4} tris={g.Triangles,8}  {g.Key}");
            }
            sb.AppendLine();

            sb.AppendLine($"--- 7B. TOP 40 SCENE-WIDE SHADOW CASTERS BY ROOT (total={totalShadowCasters}) ---");
            foreach (DrawGroupAcc g in allShadowByRoot.Values.OrderByDescending(x => x.Renderers).Take(40))
            {
                sb.AppendLine($"  shad={g.Renderers,4} tris={g.Triangles,8}  {g.Key}");
            }
            sb.AppendLine();

            sb.AppendLine($"--- 7C. SMALL / GROUND-FLUSH SHADOW CASTERS (< 0.35m height, total={smallShadowTotal}) ---");
            foreach (DrawGroupAcc g in smallShadowGroups.Values.OrderByDescending(x => x.Renderers).Take(40))
            {
                sb.AppendLine($"  shad={g.Renderers,4} sampleSize={g.Extra}  {g.Key} :: {string.Join(", ", g.SubItems.Take(5))}");
            }

            return sb.ToString();
        }

        private static void AccumulateGroup(
            Dictionary<string, DrawGroupAcc> dict,
            string key,
            string extra,
            long tris,
            bool castsShadow,
            bool hasMpb,
            string subItem)
        {
            if (!dict.TryGetValue(key, out DrawGroupAcc g))
            {
                g = new DrawGroupAcc { Key = key, Extra = extra };
                dict[key] = g;
            }
            g.Renderers++;
            g.Triangles += tris;
            if (castsShadow) g.ShadowCasters++;
            if (hasMpb) g.MpbCount++;
            if (!string.IsNullOrEmpty(subItem) && g.SubItems.Count < 32) g.SubItems.Add(subItem);
        }

        private static string CheckSrpBatcherCompatibility(Shader s, out bool anyIncompatible, out bool activeIncompatible)
        {
            anyIncompatible = false;
            activeIncompatible = false;
            if (s == null || MiSrpCompatCode == null) return "unavailable";

            var data = ShaderUtil.GetShaderData(s);
            int subCount = data != null ? Math.Max(1, data.SubshaderCount) : 1;
            int activeSub = 0;
            if (MiActiveSubshader != null)
            {
                try
                {
                    object actObj = MiActiveSubshader.Invoke(null, new object[] { s });
                    if (actObj != null) activeSub = Convert.ToInt32(actObj);
                }
                catch { }
            }

            var parts = new List<string>();
            for (int sub = 0; sub < subCount; sub++)
            {
                try
                {
                    object codeObj = MiSrpCompatCode.Invoke(null, new object[] { s, sub });
                    if (codeObj == null) continue;
                    int code = Convert.ToInt32(codeObj);
                    if (code != 0)
                    {
                        anyIncompatible = true;
                        if (sub == activeSub) activeIncompatible = true;
                        string reason = MiSrpCompatReason != null
                            ? Convert.ToString(MiSrpCompatReason.Invoke(null, new object[] { s, sub, code }))
                            : ("code=" + code);
                        parts.Add($"sub[{sub}{(sub == activeSub ? "*" : "")}]: {reason}");
                    }
                }
                catch { }
            }
            return string.Join(" | ", parts);
        }

        private static IEnumerator DrawAuditShot(ArtView v, string outDir, StringBuilder csv)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                Note("[DRAWAUDIT] no camera for " + v.Name);
                yield break;
            }

            Canvas[] hud = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace)
                .ToArray();
            foreach (Canvas c in hud) c.enabled = false;

            Vector3 savedPos = cam.transform.position;
            Quaternion savedRot = cam.transform.rotation;
            float savedFov = cam.fieldOfView;
            if (v.Eye.HasValue)
            {
                cam.transform.position = v.Eye.Value;
                cam.transform.LookAt(v.Look);
                cam.fieldOfView = v.Fov;
            }

            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;

            Behaviour[] follow = cam.GetComponents<MonoBehaviour>()
                .Where(m => m.enabled && !m.GetType().Name.Contains("AdditionalCameraData"))
                .ToArray<Behaviour>();
            foreach (Behaviour b in follow) b.enabled = false;

            var watch = new Stopwatch();
            double best = double.MaxValue;
            ProfilerRecorder[] rec = ArtCounters.Select(n => ProfilerRecorder.StartNew(ProfilerCategory.Render, n, 32)).ToArray();
            for (int i = 0; i < 40 && (i < 12 || ArtMax(rec[2]) == 0); i++)
            {
                if (v.Eye.HasValue)
                {
                    cam.transform.position = v.Eye.Value;
                    cam.transform.LookAt(v.Look);
                }
                watch.Restart();
                cam.Render();
                watch.Stop();
                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
                yield return null;
            }

            long[] c6 = rec.Select(ArtMax).ToArray();
            foreach (ProfilerRecorder r in rec) r.Dispose();

            if (v.Eye.HasValue)
            {
                cam.transform.position = v.Eye.Value;
                cam.transform.LookAt(v.Look);
            }
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, v.Name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);

            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
            float[] cull = cam.layerCullDistances;
            int visible = 0;
            long visTris = 0;
            var mats = new HashSet<Material>();
            HashSet<Renderer> lodHidden = ArtHiddenByLod(cam);
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (lodHidden.Contains(r)) continue;
                if (!r.enabled || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                float limit = cull[r.gameObject.layer] > 0f ? cull[r.gameObject.layer] : cam.farClipPlane;
                if (Vector3.Distance(r.bounds.ClosestPoint(cam.transform.position), cam.transform.position) > limit) continue;
                visible++;
                foreach (Material m in r.sharedMaterials) if (m != null) mats.Add(m);
                Mesh mesh = ArtMeshOf(r);
                if (mesh != null) visTris += ArtTris(mesh);
            }

            csv.AppendLine(string.Join(",",
                v.Name,
                best.ToString("F2", CultureInfo.InvariantCulture),
                c6[0], c6[1], c6[2], c6[3], c6[4], c6[5],
                visible, visTris, mats.Count,
                (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f).ToString("F0", CultureInfo.InvariantCulture),
                (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f).ToString("F0", CultureInfo.InvariantCulture)));

            foreach (Behaviour b in follow) if (b != null) b.enabled = true;
            cam.targetTexture = prev;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            cam.transform.SetPositionAndRotation(savedPos, savedRot);
            cam.fieldOfView = savedFov;
            foreach (Canvas c in hud) if (c != null) c.enabled = true;
        }
    }
}
#endif
