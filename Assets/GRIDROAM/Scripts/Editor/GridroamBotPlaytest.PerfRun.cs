#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using OurWorld.Perf;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Editor counterpart of the in-game PerfRunner bot.
    /// Usage: -botMode perfrun -botPart idle[,walk,...] [-perfTier auto|Low|Medium|High|Ultra] [-perfGovernor on|off] [-perfSeed 1] [-perfDurationScale 1] [-perfScripts 1]
    /// Shares the exact same scenario &amp; metrics pipeline as Android OURWORLD_PERF builds.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_perfrun()
        {
            _context = "perfrun";
            string part = Arg("-botPart", Arg("-perf", "idle"));
            string tier = Arg("-perfTier", "auto");
            string governor = Arg("-perfGovernor", "off");
            int seed = int.TryParse(Arg("-perfSeed", "1"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? s : 1;
            float durationScale = float.TryParse(Arg("-perfDurationScale", "1"), NumberStyles.Float, CultureInfo.InvariantCulture, out float ds) ? ds : 1f;
            bool profileScripts = PerfConfig.ParseBoolFlag(Arg("-perfScripts", "0"));

            EditorPerfScriptProfilerHook.EnsureRegistered();

            PerfConfig cfg = PerfConfig.CreateForEditor(part, tier, governor, seed, durationScale, profileScripts);
            Note($"perfrun starting: scenarios={cfg.RawScenarios} tier={cfg.TierArg} governor={(cfg.GovernorEnabled ? "on" : "off")} seed={cfg.Seed} scale={cfg.DurationScale:F2} scripts={cfg.ProfileScripts}");

            PerfRunner runner = PerfRunner.Launch(cfg);
            if (runner == null)
            {
                Note("BUG: PerfRunner failed to launch");
                yield break;
            }

            while (runner != null && !runner.IsComplete)
            {
                yield return null;
            }

            if (runner == null || runner.LastReport == null)
            {
                Note("BUG: PerfRunner ended without producing a report");
                yield break;
            }

            PerfRunReport report = runner.LastReport;
            Note($"perfrun JSON written: {runner.LastOutputPath} (file={runner.LastOutputFileName})");
            Note($"boot: toMenu={report.BootToMenuSec:F2}s toPlayable={report.BootToPlayableSec:F2}s");

            for (int i = 0; i < report.Scenarios.Count; i++)
            {
                PerfScenarioResult r = report.Scenarios[i];
                _context = "perfrun:" + r.Name;
                string cpuSummary = r.CpuWorkMs.Available
                    ? $" cpuWorkAvg={r.CpuWorkMs.Avg:F2}ms cpuWorkMed={r.CpuWorkMs.Median:F2}ms cpuWorkP95={r.CpuWorkMs.P95:F2}ms waitAvg={r.WaitMs.Avg:F2}ms"
                    : string.Empty;
                Note(
                    $"valid={r.Valid} frames={r.FrameCount} dur={r.DurationSec:F1}s " +
                    $"avg={r.AvgMs:F2}ms med={r.MedianMs:F2}ms p95={r.P95Ms:F2}ms p99={r.P99Ms:F2}ms worst={r.WorstMs:F2}ms " +
                    $"1%low={r.OnePercentLowFps:F1}fps >50ms={r.FramesOver50Ms} >100ms={r.FramesOver100Ms}{cpuSummary} " +
                    $"wp={r.WaypointsReached}/{r.WaypointsTotal} tier={r.GraphicsEnd.QualityTier} scale={r.GraphicsEnd.RenderScale:F2} " +
                    $"fpsCap={r.GraphicsEnd.TargetFrameRate} thermal={r.GraphicsEnd.ThermalLevel}");

                if (r.LoopMs != null && r.LoopMs.Length > 0)
                {
                    int showLoop = Math.Min(10, r.LoopMs.Length);
                    for (int k = 0; k < showLoop; k++)
                    {
                        PerfLoopEntry e = r.LoopMs[k];
                        Note($"  loop[{k + 1,2}] {e.AvgMs,6:F3}ms avg  {e.P95Ms,6:F3}ms p95  {e.FullName}");
                    }
                }

                if (r.ScriptHotspots != null && r.ScriptHotspots.Length > 0)
                {
                    Note($"scriptHotspots (top {r.ScriptHotspots.Length}, sampledFrames={r.ScriptHotspotsFrameCount}):");
                    for (int k = 0; k < r.ScriptHotspots.Length; k++)
                    {
                        PerfScriptHotspot h = r.ScriptHotspots[k];
                        Note($"  script[{k + 1,2}] {h.AvgMs,7:F3}ms avg ({h.SelfAvgMs,6:F3}ms self, {h.MaxMs,6:F2}ms max) | {h.GcBytesPerFrame / 1024.0,6:F2} KB/f | {h.AvgCallsPerFrame,5:F1} calls/f | [{h.Phase}] {h.Name}");
                    }
                }

                if (!r.Valid)
                {
                    Note($"BUG: perf scenario '{r.Name}' invalid: {r.InvalidReason}");
                }
            }

            _context = "perfrun";
            Note("perfrun complete");
        }
    }

    /// <summary>
    /// Editor-only MonoBehaviour Update/LateUpdate/FixedUpdate hotspot profiler backed by
    /// Unity's HierarchyFrameDataView when -perfScripts 1 is enabled.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class EditorPerfScriptProfilerHook : IPerfScriptProfilerHook
    {
        private const int MaxHotspots = 30;
        private static readonly EditorPerfScriptProfilerHook Instance = new EditorPerfScriptProfilerHook();

        private sealed class Accum
        {
            public string Name;
            public string Phase;
            public double TotalMs;
            public double SelfMs;
            public double MaxMs;
            public double GcBytes;
            public long Calls;
        }

        private bool _active;
        private bool _prevDriverEnabled;
        private bool _prevProfileEditor;
        private bool _prevProfilerEnabled;

        static EditorPerfScriptProfilerHook()
        {
            EnsureRegistered();
        }

        public static void EnsureRegistered()
        {
            PerfFrameRecorder.EditorScriptProfilerHook = Instance;
        }

        public void BeginScenario()
        {
            if (_active) AbortIfActive();

            _prevDriverEnabled = ProfilerDriver.enabled;
            _prevProfileEditor = ProfilerDriver.profileEditor;
            _prevProfilerEnabled = UnityEngine.Profiling.Profiler.enabled;

            UnityEngine.Profiling.Profiler.maxUsedMemory = Math.Max(
                UnityEngine.Profiling.Profiler.maxUsedMemory,
                256 * 1024 * 1024);
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.enabled = true;
            UnityEngine.Profiling.Profiler.enabled = true;
            _active = true;
        }

        public void EndScenario(PerfScenarioResult result)
        {
            if (!_active) return;
            _active = false;

            UnityEngine.Profiling.Profiler.enabled = _prevProfilerEnabled;
            ProfilerDriver.enabled = _prevDriverEnabled;
            ProfilerDriver.profileEditor = _prevProfileEditor;

            int first = ProfilerDriver.firstFrameIndex;
            int last = ProfilerDriver.lastFrameIndex;
            if (first < 0 || last < first)
            {
                result.ScriptHotspots = Array.Empty<PerfScriptHotspot>();
                result.ScriptHotspotsFrameCount = 0;
                return;
            }

            // Skip up to 2 initial frames if we have plenty of samples to avoid start-of-scenario hitch bias.
            int startFrame = (last - first + 1) > 12 ? first + 2 : first;
            Dictionary<string, Accum> map = new Dictionary<string, Accum>(256);
            List<List<int>> depthLists = new List<List<int>>(8);
            int countedFrames = 0;

            for (int f = startFrame; f <= last; f++)
            {
                using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(
                           f,
                           0,
                           HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                           HierarchyFrameDataView.columnTotalTime,
                           false))
                {
                    if (view == null || !view.valid) continue;
                    countedFrames++;
                    WalkHierarchy(view, view.GetRootItemID(), null, 0, depthLists, map);
                }
            }

            if (countedFrames <= 0 || map.Count == 0)
            {
                result.ScriptHotspots = Array.Empty<PerfScriptHotspot>();
                result.ScriptHotspotsFrameCount = countedFrames;
                return;
            }

            List<PerfScriptHotspot> spots = new List<PerfScriptHotspot>(map.Count);
            foreach (KeyValuePair<string, Accum> kv in map)
            {
                Accum a = kv.Value;
                spots.Add(new PerfScriptHotspot
                {
                    Name = a.Name,
                    Phase = a.Phase,
                    AvgMs = a.TotalMs / countedFrames,
                    SelfAvgMs = a.SelfMs / countedFrames,
                    MaxMs = a.MaxMs,
                    GcBytesPerFrame = a.GcBytes / countedFrames,
                    AvgCallsPerFrame = a.Calls / (double)countedFrames,
                    Frames = countedFrames
                });
            }

            spots.Sort((a, b) =>
            {
                int cmp = b.AvgMs.CompareTo(a.AvgMs);
                return cmp != 0 ? cmp : b.GcBytesPerFrame.CompareTo(a.GcBytesPerFrame);
            });

            int take = Math.Min(MaxHotspots, spots.Count);
            PerfScriptHotspot[] top = new PerfScriptHotspot[take];
            for (int i = 0; i < take; i++) top[i] = spots[i];

            result.ScriptHotspots = top;
            result.ScriptHotspotsFrameCount = countedFrames;
        }

        public void AbortIfActive()
        {
            if (!_active) return;
            _active = false;
            UnityEngine.Profiling.Profiler.enabled = _prevProfilerEnabled;
            ProfilerDriver.enabled = _prevDriverEnabled;
            ProfilerDriver.profileEditor = _prevProfileEditor;
        }

        private static void WalkHierarchy(
            HierarchyFrameDataView view,
            int itemId,
            string currentPhase,
            int depth,
            List<List<int>> depthLists,
            Dictionary<string, Accum> map)
        {
            if (depth > 10) return;
            while (depthLists.Count <= depth)
            {
                depthLists.Add(new List<int>(32));
            }

            List<int> children = depthLists[depth];
            children.Clear();
            view.GetItemChildren(itemId, children);

            for (int i = 0; i < children.Count; i++)
            {
                int childId = children[i];
                string name = view.GetItemName(childId);
                if (string.IsNullOrEmpty(name)) continue;

                string nextPhase = currentPhase;
                if (nextPhase == null)
                {
                    if (name == "Update.ScriptRunBehaviourUpdate" || name == "ScriptRunBehaviourUpdate")
                    {
                        nextPhase = "Update";
                    }
                    else if (name == "PreLateUpdate.ScriptRunBehaviourLateUpdate" || name == "ScriptRunBehaviourLateUpdate")
                    {
                        nextPhase = "LateUpdate";
                    }
                    else if (name == "FixedUpdate.ScriptRunBehaviourFixedUpdate" || name == "ScriptRunBehaviourFixedUpdate")
                    {
                        nextPhase = "FixedUpdate";
                    }
                    else
                    {
                        if (view.HasItemChildren(childId) &&
                            !name.StartsWith("Editor", StringComparison.Ordinal) &&
                            !name.StartsWith("GUI", StringComparison.Ordinal))
                        {
                            WalkHierarchy(view, childId, null, depth + 1, depthLists, map);
                        }
                        continue;
                    }

                    WalkHierarchy(view, childId, nextPhase, depth + 1, depthLists, map);
                    continue;
                }

                if (IsBehaviourWrapper(name))
                {
                    WalkHierarchy(view, childId, nextPhase, depth + 1, depthLists, map);
                    continue;
                }

                // Direct script entry inside BehaviourUpdate (e.g. "AmbientTrafficManager.Update()")
                double totalMs = view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnTotalTime);
                double selfMs = view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnSelfTime);
                double gcBytes = view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnGcMemory);
                long calls = (long)Math.Round(view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnCalls));

                string key = nextPhase + "|" + name;
                if (!map.TryGetValue(key, out Accum acc))
                {
                    acc = new Accum { Name = name, Phase = nextPhase };
                    map[key] = acc;
                }
                acc.TotalMs += totalMs;
                acc.SelfMs += selfMs;
                if (totalMs > acc.MaxMs) acc.MaxMs = totalMs;
                acc.GcBytes += gcBytes;
                acc.Calls += calls;
            }
        }

        private static bool IsBehaviourWrapper(string name)
        {
            return name == "BehaviourUpdate"
                || name == "LateBehaviourUpdate"
                || name == "FixedBehaviourUpdate"
                || name == "Update.ScriptRunBehaviourUpdate"
                || name == "PreLateUpdate.ScriptRunBehaviourLateUpdate"
                || name == "FixedUpdate.ScriptRunBehaviourFixedUpdate"
                || name == "ScriptRunBehaviourUpdate"
                || name == "ScriptRunBehaviourLateUpdate"
                || name == "ScriptRunBehaviourFixedUpdate";
        }
    }
}
#endif
