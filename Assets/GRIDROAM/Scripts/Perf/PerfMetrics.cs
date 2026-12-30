#if OURWORLD_PERF || UNITY_EDITOR
using System;
using System.Collections.Generic;
using Stopwatch = System.Diagnostics.Stopwatch;
using System.Globalization;
using System.Text;
using OurWorld.Core;
using OurWorld.Vehicle;
using OurWorld.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OurWorld.Perf
{
    public struct PerfHitchSample
    {
        public float TimeSec;
        public float Ms;
        public float X;
        public float Y;
        public float Z;
        public int ActionId;
    }

    public struct PerfMemorySample
    {
        public float TimeSec;
        public long TotalAllocatedBytes;
        public long TotalReservedBytes;
        public long MonoUsedBytes;
        public long GfxDriverBytes;
        public long GcHeapBytes;
        public int QualityTier;
        public float RenderScale;
        public int TargetFrameRate;
        public int ThermalLevel;
    }

    public struct PerfSceneCounts
    {
        public int ActiveRenderers;
        public int ShadowCastingRenderers;
        public int VisibleRenderers;
        public int UniqueMaterials;
        public int SkinnedMeshRenderers;
        public int ActiveCanvases;
        public int ActiveAnimators;
        public int ActiveNpcs;
        public int ActiveVehicles;
        public int ActiveAudioSources;
        public int PlayingAudioSources;
        public int ActiveParticleSystems;
    }

    public struct PerfLoopEntry
    {
        public string Phase;
        public string Subsystem;
        public string FullName;
        public double AvgMs;
        public double P95Ms;
        public double MaxMs;
        public int Samples;
    }

    public struct PerfScriptHotspot
    {
        public string Name;
        public string Phase;
        public double AvgMs;
        public double SelfAvgMs;
        public double MaxMs;
        public double GcBytesPerFrame;
        public double AvgCallsPerFrame;
        public int Frames;
    }

    public interface IPerfScriptProfilerHook
    {
        void BeginScenario();
        void EndScenario(PerfScenarioResult result);
        void AbortIfActive();
    }

    public struct PerfGraphicsSnapshot
    {
        public string QualityTier;
        public float RenderScale;
        public int TargetFrameRate;
        public int ThermalLevel;
    }

    public struct PerfTimingStats
    {
        public bool Available;
        public int Samples;
        public double Avg;
        public double Median;
        public double P95;
        public double P99;
        public double Max;
    }

    public struct PerfCounterStats
    {
        public string JsonKey;
        public bool Valid;
        public int Samples;
        public double Avg;
        public long Min;
        public long Max;
        public long Last;
    }

    public sealed class PerfScenarioResult
    {
        public string Name;
        public bool Valid = true;
        public string InvalidReason = string.Empty;
        public float DurationSec;
        public int FrameCount;
        public int WaypointsReached;
        public int WaypointsTotal;

        public double AvgMs;
        public double MedianMs;
        public double P95Ms;
        public double P99Ms;
        public double WorstMs;
        public double OnePercentLowFps;

        public int FramesOver50Ms;
        public int FramesOver100Ms;
        public PerfHitchSample[] Hitches = Array.Empty<PerfHitchSample>();
        public string[] ActionLabels = Array.Empty<string>();

        public PerfTimingStats MainThreadMs;
        public PerfTimingStats RenderThreadMs;
        public PerfTimingStats GpuMs;
        public PerfTimingStats CpuWorkMs;
        public PerfTimingStats WaitMs;
        public PerfLoopEntry[] LoopMs = Array.Empty<PerfLoopEntry>();
        public PerfLoopEntry[] WaitBreakdown = Array.Empty<PerfLoopEntry>();
        public PerfScriptHotspot[] ScriptHotspots = Array.Empty<PerfScriptHotspot>();
        public int ScriptHotspotsFrameCount;
        public PerfCounterStats[] Counters = Array.Empty<PerfCounterStats>();

        public PerfSceneCounts SceneCountsStart;
        public PerfSceneCounts SceneCountsEnd;
        public PerfGraphicsSnapshot GraphicsStart;
        public PerfGraphicsSnapshot GraphicsEnd;
        public PerfMemorySample[] MemorySeries = Array.Empty<PerfMemorySample>();
    }

    public sealed class PerfRunReport
    {
        public string TimestampUtc;
        public PerfConfig Config;
        public float BootToMenuSec;
        public float BootToPlayableSec;
        public readonly List<PerfScenarioResult> Scenarios = new List<PerfScenarioResult>(10);
    }

    /// <summary>
    /// Pre-allocated zero-allocation frame sampler for PerfRunner.
    /// Allocate once before each scenario; never allocate or write to disk inside RecordFrame().
    /// </summary>
    public sealed class PerfFrameRecorder : IDisposable
    {
        public const int MaxRecordedHitches = 40;
        public const float MemorySampleIntervalSec = 5f;

        private struct CounterSpec
        {
            public readonly string JsonKey;
            public readonly ProfilerCategory Category;
            public readonly string StatName;

            public CounterSpec(string jsonKey, ProfilerCategory category, string statName)
            {
                JsonKey = jsonKey;
                Category = category;
                StatName = statName;
            }
        }

        private static readonly CounterSpec[] CounterSpecs =
        {
            new CounterSpec("drawCalls", ProfilerCategory.Render, "Draw Calls Count"),
            new CounterSpec("setPassCalls", ProfilerCategory.Render, "SetPass Calls Count"),
            new CounterSpec("triangles", ProfilerCategory.Render, "Triangles Count"),
            new CounterSpec("batches", ProfilerCategory.Render, "Batches Count"),
            new CounterSpec("totalUsedMemoryBytes", ProfilerCategory.Memory, "Total Used Memory"),
            new CounterSpec("systemUsedMemoryBytes", ProfilerCategory.Memory, "System Used Memory"),
            new CounterSpec("gcReservedMemoryBytes", ProfilerCategory.Memory, "GC Reserved Memory"),
            new CounterSpec("gcUsedMemoryBytes", ProfilerCategory.Memory, "GC Used Memory"),
            new CounterSpec("gcAllocatedInFrameBytes", ProfilerCategory.Memory, "GC Allocated In Frame"),
            new CounterSpec("gcAllocCountInFrame", ProfilerCategory.Memory, "GC Allocation In Frame Count")
        };

        private float[] _frameMs;
        private float[] _mainMs;
        private float[] _renderMs;
        private float[] _gpuMs;
        private int _frameCount;
        private int _mainCount;
        private int _renderCount;
        private int _gpuCount;

        private int _over50Count;
        private int _over100Count;
        private readonly PerfHitchSample[] _hitches = new PerfHitchSample[MaxRecordedHitches];
        private int _hitchCount;

        private PerfMemorySample[] _memSeries;
        private int _memCount;
        private float _nextMemSampleSec;

        private readonly FrameTiming[] _timingBuf = new FrameTiming[1];
        private readonly ProfilerRecorder[] _recorders = new ProfilerRecorder[CounterSpecs.Length];
        private readonly double[] _counterSum = new double[CounterSpecs.Length];
        private readonly long[] _counterMin = new long[CounterSpecs.Length];
        private readonly long[] _counterMax = new long[CounterSpecs.Length];
        private readonly long[] _counterLast = new long[CounterSpecs.Length];
        private readonly int[] _counterSamples = new int[CounterSpecs.Length];
        private bool _recordersActive;

        private UniversalRenderPipelineAsset _cachedUrp;

        public static IPerfScriptProfilerHook EditorScriptProfilerHook;

        private readonly bool _profileScripts;
        private readonly PerfPlayerLoopProfiler _loopProfiler = new PerfPlayerLoopProfiler();
        private bool _scriptProfilerActive;

        public PerfFrameRecorder(bool profileScripts = false)
        {
            _profileScripts = profileScripts;
        }

        public int FrameCount => _frameCount;

        public void BeginScenario(float expectedDurationSec)
        {
            int frameCap = Mathf.Clamp(Mathf.CeilToInt(expectedDurationSec * 135f) + 2048, 8192, 360000);
            int memCap = Mathf.Clamp(Mathf.CeilToInt(expectedDurationSec / MemorySampleIntervalSec) + 32, 32, 1024);

            if (_frameMs == null || _frameMs.Length < frameCap)
            {
                _frameMs = new float[frameCap];
                _mainMs = new float[frameCap];
                _renderMs = new float[frameCap];
                _gpuMs = new float[frameCap];
            }

            if (_memSeries == null || _memSeries.Length < memCap)
            {
                _memSeries = new PerfMemorySample[memCap];
            }

            _frameCount = 0;
            _mainCount = 0;
            _renderCount = 0;
            _gpuCount = 0;
            _over50Count = 0;
            _over100Count = 0;
            _hitchCount = 0;
            _memCount = 0;
            _nextMemSampleSec = 0f;
            _cachedUrp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            DisposeRecorders();
            for (int i = 0; i < CounterSpecs.Length; i++)
            {
                _counterSum[i] = 0.0;
                _counterMin[i] = long.MaxValue;
                _counterMax[i] = long.MinValue;
                _counterLast[i] = 0;
                _counterSamples[i] = 0;
                _recorders[i] = ProfilerRecorder.StartNew(CounterSpecs[i].Category, CounterSpecs[i].StatName, 1);
            }
            _recordersActive = true;

            _loopProfiler.Install(frameCap);

            if (_profileScripts && EditorScriptProfilerHook != null)
            {
                EditorScriptProfilerHook.BeginScenario();
                _scriptProfilerActive = true;
            }
        }

        /// <summary>Hot-loop frame sample: strictly zero heap allocation and zero disk I/O.</summary>
        public void RecordFrame(float elapsedSec, Vector3 playerPos, int actionId, GraphicsProfileManager gfx)
        {
            float dtMs = Time.unscaledDeltaTime * 1000f;
            if (dtMs <= 0f || float.IsNaN(dtMs) || float.IsInfinity(dtMs))
            {
                return;
            }

            if (_frameCount < _frameMs.Length)
            {
                _frameMs[_frameCount++] = dtMs;
            }

            if (dtMs > 50f)
            {
                _over50Count++;
                if (dtMs > 100f)
                {
                    _over100Count++;
                }

                if (_hitchCount < MaxRecordedHitches)
                {
                    _hitches[_hitchCount++] = new PerfHitchSample
                    {
                        TimeSec = elapsedSec,
                        Ms = dtMs,
                        X = playerPos.x,
                        Y = playerPos.y,
                        Z = playerPos.z,
                        ActionId = actionId
                    };
                }
            }

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timingBuf) > 0)
            {
                FrameTiming t = _timingBuf[0];
                if (t.cpuMainThreadFrameTime > 0.0)
                {
                    double main = t.cpuMainThreadFrameTime - t.cpuMainThreadPresentWaitTime;
                    if (main < 0.0) main = 0.0;
                    if (_mainCount < _mainMs.Length)
                    {
                        _mainMs[_mainCount++] = (float)main;
                    }
                }
                if (t.cpuRenderThreadFrameTime > 0.0 && _renderCount < _renderMs.Length)
                {
                    _renderMs[_renderCount++] = (float)t.cpuRenderThreadFrameTime;
                }
                if (t.gpuFrameTime > 0.0 && _gpuCount < _gpuMs.Length)
                {
                    _gpuMs[_gpuCount++] = (float)t.gpuFrameTime;
                }
            }

            if (_recordersActive)
            {
                for (int i = 0; i < _recorders.Length; i++)
                {
                    if (_recorders[i].Valid && _recorders[i].Count > 0)
                    {
                        long v = _recorders[i].LastValue;
                        _counterSum[i] += v;
                        if (v < _counterMin[i]) _counterMin[i] = v;
                        if (v > _counterMax[i]) _counterMax[i] = v;
                        _counterLast[i] = v;
                        _counterSamples[i]++;
                    }
                }
            }

            if (elapsedSec >= _nextMemSampleSec && _memCount < _memSeries.Length)
            {
                _nextMemSampleSec = elapsedSec + MemorySampleIntervalSec;
                RecordMemoryPoint(elapsedSec, gfx);
            }
        }

        private void RecordMemoryPoint(float elapsedSec, GraphicsProfileManager gfx)
        {
            float renderScale = _cachedUrp != null ? _cachedUrp.renderScale : 1f;
            _memSeries[_memCount++] = new PerfMemorySample
            {
                TimeSec = elapsedSec,
                TotalAllocatedBytes = Profiler.GetTotalAllocatedMemoryLong(),
                TotalReservedBytes = Profiler.GetTotalReservedMemoryLong(),
                MonoUsedBytes = Profiler.GetMonoUsedSizeLong(),
                GfxDriverBytes = Profiler.GetAllocatedMemoryForGraphicsDriver(),
                GcHeapBytes = GC.GetTotalMemory(false),
                QualityTier = gfx != null ? (int)gfx.CurrentTier : -1,
                RenderScale = renderScale,
                TargetFrameRate = Application.targetFrameRate,
                ThermalLevel = gfx != null ? gfx.ThermalLevel : -1
            };
        }

        public void PopulateResult(
            PerfScenarioResult result,
            float actualDurationSec,
            string[] actionLabels,
            GraphicsProfileManager gfx)
        {
            // Restore the PlayerLoop immediately before doing any post-scenario aggregation.
            _loopProfiler.Uninstall();
            _loopProfiler.PopulateResults(result);

            if (_scriptProfilerActive && EditorScriptProfilerHook != null)
            {
                _scriptProfilerActive = false;
                EditorScriptProfilerHook.EndScenario(result);
            }

            // Capture one final memory sample if at least 1s has elapsed since the previous point.
            if (_memCount < _memSeries.Length && (_memCount == 0 || actualDurationSec - _memSeries[_memCount - 1].TimeSec >= 1f))
            {
                RecordMemoryPoint(actualDurationSec, gfx);
            }

            result.DurationSec = actualDurationSec;
            result.FrameCount = _frameCount;
            result.FramesOver50Ms = _over50Count;
            result.FramesOver100Ms = _over100Count;
            result.ActionLabels = actionLabels ?? Array.Empty<string>();

            if (_hitchCount > 0)
            {
                result.Hitches = new PerfHitchSample[_hitchCount];
                Array.Copy(_hitches, result.Hitches, _hitchCount);
            }
            else
            {
                result.Hitches = Array.Empty<PerfHitchSample>();
            }

            if (_memCount > 0)
            {
                result.MemorySeries = new PerfMemorySample[_memCount];
                Array.Copy(_memSeries, result.MemorySeries, _memCount);
            }
            else
            {
                result.MemorySeries = Array.Empty<PerfMemorySample>();
            }

            if (_frameCount > 0)
            {
                double sum = 0.0;
                for (int i = 0; i < _frameCount; i++) sum += _frameMs[i];
                Array.Sort(_frameMs, 0, _frameCount);

                result.AvgMs = sum / _frameCount;
                result.MedianMs = PercentileSorted(_frameMs, _frameCount, 0.50);
                result.P95Ms = PercentileSorted(_frameMs, _frameCount, 0.95);
                result.P99Ms = PercentileSorted(_frameMs, _frameCount, 0.99);
                result.WorstMs = _frameMs[_frameCount - 1];

                int slowCount = Math.Max(1, (int)Math.Ceiling(_frameCount * 0.01));
                double slowSum = 0.0;
                for (int i = _frameCount - slowCount; i < _frameCount; i++) slowSum += _frameMs[i];
                double slowAvgMs = slowSum / slowCount;
                result.OnePercentLowFps = slowAvgMs > 0.0001 ? 1000.0 / slowAvgMs : 0.0;
            }

            result.MainThreadMs = ComputeTimingStats(_mainMs, _mainCount);
            result.RenderThreadMs = ComputeTimingStats(_renderMs, _renderCount);
            result.GpuMs = ComputeTimingStats(_gpuMs, _gpuCount);

            PerfCounterStats[] cStats = new PerfCounterStats[CounterSpecs.Length];
            for (int i = 0; i < CounterSpecs.Length; i++)
            {
                bool valid = _recordersActive && _recorders[i].Valid && _counterSamples[i] > 0;
                cStats[i] = new PerfCounterStats
                {
                    JsonKey = CounterSpecs[i].JsonKey,
                    Valid = valid,
                    Samples = _counterSamples[i],
                    Avg = valid ? _counterSum[i] / _counterSamples[i] : 0.0,
                    Min = valid ? _counterMin[i] : 0,
                    Max = valid ? _counterMax[i] : 0,
                    Last = valid ? _counterLast[i] : 0
                };
            }
            result.Counters = cStats;

            DisposeRecorders();
        }

        internal static PerfTimingStats ComputeTimingStats(float[] values, int count)
        {
            if (count <= 0)
            {
                return new PerfTimingStats { Available = false };
            }

            double sum = 0.0;
            for (int i = 0; i < count; i++) sum += values[i];
            Array.Sort(values, 0, count);

            return new PerfTimingStats
            {
                Available = true,
                Samples = count,
                Avg = sum / count,
                Median = PercentileSorted(values, count, 0.50),
                P95 = PercentileSorted(values, count, 0.95),
                P99 = PercentileSorted(values, count, 0.99),
                Max = values[count - 1]
            };
        }

        internal static double PercentileSorted(float[] sorted, int count, double p)
        {
            if (count <= 0) return 0.0;
            if (count == 1) return sorted[0];
            double rank = p * (count - 1);
            int lo = (int)Math.Floor(rank);
            int hi = (int)Math.Ceiling(rank);
            if (lo < 0) lo = 0;
            if (hi >= count) hi = count - 1;
            double frac = rank - lo;
            return sorted[lo] + (sorted[hi] - sorted[lo]) * frac;
        }

        public static PerfGraphicsSnapshot CaptureGraphicsSnapshot(GraphicsProfileManager gfx)
        {
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return new PerfGraphicsSnapshot
            {
                QualityTier = gfx != null ? gfx.CurrentTier.ToString() : "unknown",
                RenderScale = urp != null ? urp.renderScale : 1f,
                TargetFrameRate = Application.targetFrameRate,
                ThermalLevel = gfx != null ? gfx.ThermalLevel : -1
            };
        }

        /// <summary>Called ONLY outside the frame-sampling hot loop (start/end of each scenario).</summary>
        public static PerfSceneCounts CaptureSceneCounts()
        {
            PerfSceneCounts counts = default;

            Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            HashSet<int> uniqueMaterialIds = new HashSet<int>();
            List<Material> matBuffer = new List<Material>(8);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled) continue;
                counts.ActiveRenderers++;
                if (r.shadowCastingMode != ShadowCastingMode.Off) counts.ShadowCastingRenderers++;
                if (r.isVisible) counts.VisibleRenderers++;
                if (r is SkinnedMeshRenderer) counts.SkinnedMeshRenderers++;

                matBuffer.Clear();
                r.GetSharedMaterials(matBuffer);
                for (int m = 0; m < matBuffer.Count; m++)
                {
                    Material mat = matBuffer[m];
                    if (mat != null) uniqueMaterialIds.Add(mat.GetInstanceID());
                }
            }
            counts.UniqueMaterials = uniqueMaterialIds.Count;

            Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c != null && c.enabled && c.isActiveAndEnabled) counts.ActiveCanvases++;
            }

            Animator[] animators = UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < animators.Length; i++)
            {
                Animator a = animators[i];
                if (a != null && a.enabled && a.isActiveAndEnabled) counts.ActiveAnimators++;
            }

            counts.ActiveNpcs = TownPedestrian.ActiveCitizens.Count;
            if (counts.ActiveNpcs == 0)
            {
                TownPedestrian[] peds = UnityEngine.Object.FindObjectsByType<TownPedestrian>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                counts.ActiveNpcs = peds.Length;
            }

            SedanVehicleController[] sedans = UnityEngine.Object.FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int vehicleCount = sedans.Length;
            AmbientTrafficManager atm = AmbientTrafficManager.Instance;
            if (atm != null)
            {
                Transform atmTr = atm.transform;
                for (int i = 0; i < atmTr.childCount; i++)
                {
                    Transform ch = atmTr.GetChild(i);
                    if (ch != null && ch.gameObject.activeInHierarchy &&
                        ch.GetComponent<Rigidbody>() != null &&
                        ch.GetComponent<SedanVehicleController>() == null)
                    {
                        vehicleCount++;
                    }
                }
            }
            Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                string n = t.name;
                if ((n.StartsWith("IstanbulTrafficCar_", StringComparison.Ordinal) ||
                     n.StartsWith("AmbientCar_", StringComparison.Ordinal)) &&
                    t.GetComponent<SedanVehicleController>() == null)
                {
                    vehicleCount++;
                }
            }
            counts.ActiveVehicles = vehicleCount;

            AudioSource[] audios = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < audios.Length; i++)
            {
                AudioSource a = audios[i];
                if (a == null || !a.enabled) continue;
                counts.ActiveAudioSources++;
                if (a.isPlaying) counts.PlayingAudioSources++;
            }

            ParticleSystem[] particles = UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i] != null && particles[i].isPlaying) counts.ActiveParticleSystems++;
            }

            return counts;
        }

        private void DisposeRecorders()
        {
            if (!_recordersActive) return;
            for (int i = 0; i < _recorders.Length; i++)
            {
                if (_recorders[i].Valid)
                {
                    _recorders[i].Dispose();
                }
            }
            _recordersActive = false;
        }

        public void Dispose()
        {
            _loopProfiler.Uninstall();
            if (_scriptProfilerActive && EditorScriptProfilerHook != null)
            {
                _scriptProfilerActive = false;
                EditorScriptProfilerHook.AbortIfActive();
            }
            DisposeRecorders();
        }
    }

    /// <summary>
    /// Zero-allocation per-frame PlayerLoop profiler using Stopwatch timestamps around every
    /// subsystem in every top-level PlayerLoop phase. Works identically in Release/IL2CPP builds
    /// where FrameTimingManager present wait subtraction can clamp mainMs to 0.
    /// Always restores the original PlayerLoop on Uninstall/Dispose/Application.quitting.
    /// </summary>
    public sealed class PerfPlayerLoopProfiler
    {
        public const int TopLoopEntryCount = 25;
        private const int MaxSlotSampleCapacity = 8192;

        private struct PerfLoopFrameBegin { }
        private struct PerfLoopFrameEnd { }
        private struct PerfLoopSlotBegin { }
        private struct PerfLoopSlotEnd { }

        private sealed class SlotHook
        {
            private readonly PerfPlayerLoopProfiler _owner;
            private readonly int _slotIndex;

            public SlotHook(PerfPlayerLoopProfiler owner, int slotIndex)
            {
                _owner = owner;
                _slotIndex = slotIndex;
            }

            public void OnBegin()
            {
                _owner.BeginSlot(_slotIndex);
            }

            public void OnEnd()
            {
                _owner.EndSlot(_slotIndex);
            }
        }

        private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

        private bool _installed;
        private PlayerLoopSystem _originalLoop;

        private int _slotCount;
        private string[] _slotPhase = Array.Empty<string>();
        private string[] _slotName = Array.Empty<string>();
        private string[] _slotFullName = Array.Empty<string>();
        private bool[] _slotIsWait = Array.Empty<bool>();
        private long[] _slotStartTicks = Array.Empty<long>();
        private long[] _slotFrameTicks = Array.Empty<long>();
        private bool[] _slotActive = Array.Empty<bool>();
        private double[] _slotSumMs = Array.Empty<double>();
        private double[] _slotMaxMs = Array.Empty<double>();
        private SlotHook[] _slotHooks = Array.Empty<SlotHook>();

        private int _slotSampleCap;
        private float[] _slotSamples = Array.Empty<float>();
        private float[] _interFrameWaitSamples = Array.Empty<float>();
        private double _interFrameWaitSumMs;
        private double _interFrameWaitMaxMs;

        private float[] _cpuWorkMs = Array.Empty<float>();
        private float[] _waitMs = Array.Empty<float>();
        private int _committedFrames;

        private bool _frameOpen;
        private bool _hasLastLoopEnd;
        private long _lastLoopEndTicks;
        private long _currentInterFrameTicks;
        private uint _rngState = 0x9E3779B9u;

        public bool IsInstalled => _installed;

        public void Install(int expectedFrameCap)
        {
            if (_installed)
            {
                Uninstall();
            }

            _originalLoop = PlayerLoop.GetCurrentPlayerLoop();
            PlayerLoopSystem[] origPhases = _originalLoop.subSystemList;
            if (origPhases == null || origPhases.Length == 0)
            {
                return;
            }

            int totalSlots = 0;
            int firstPhaseIdx = -1;
            int lastPhaseIdx = -1;
            for (int p = 0; p < origPhases.Length; p++)
            {
                PlayerLoopSystem[] subs = origPhases[p].subSystemList;
                if (subs == null || subs.Length == 0) continue;
                if (firstPhaseIdx < 0) firstPhaseIdx = p;
                lastPhaseIdx = p;
                totalSlots += subs.Length;
            }

            if (totalSlots <= 0 || firstPhaseIdx < 0)
            {
                return;
            }

            _slotCount = totalSlots;
            _slotPhase = new string[totalSlots];
            _slotName = new string[totalSlots];
            _slotFullName = new string[totalSlots];
            _slotIsWait = new bool[totalSlots];
            _slotStartTicks = new long[totalSlots];
            _slotFrameTicks = new long[totalSlots];
            _slotActive = new bool[totalSlots];
            _slotSumMs = new double[totalSlots];
            _slotMaxMs = new double[totalSlots];
            _slotHooks = new SlotHook[totalSlots];

            int frameCap = Mathf.Clamp(expectedFrameCap, 512, 360000);
            _slotSampleCap = Mathf.Clamp(expectedFrameCap, 512, MaxSlotSampleCapacity);
            if (_cpuWorkMs.Length < frameCap)
            {
                _cpuWorkMs = new float[frameCap];
                _waitMs = new float[frameCap];
            }

            int neededSlotSamples = totalSlots * _slotSampleCap;
            if (_slotSamples.Length < neededSlotSamples)
            {
                _slotSamples = new float[neededSlotSamples];
            }
            if (_interFrameWaitSamples.Length < _slotSampleCap)
            {
                _interFrameWaitSamples = new float[_slotSampleCap];
            }

            _interFrameWaitSumMs = 0.0;
            _interFrameWaitMaxMs = 0.0;
            _committedFrames = 0;
            _frameOpen = false;
            _hasLastLoopEnd = false;
            _lastLoopEndTicks = 0;
            _currentInterFrameTicks = 0;
            _rngState = 0x9E3779B9u;

            PlayerLoopSystem[] newPhases = new PlayerLoopSystem[origPhases.Length];
            int slotCursor = 0;
            for (int p = 0; p < origPhases.Length; p++)
            {
                PlayerLoopSystem phase = origPhases[p];
                PlayerLoopSystem[] subs = phase.subSystemList;
                if (subs == null || subs.Length == 0)
                {
                    newPhases[p] = phase;
                    continue;
                }

                string phaseName = phase.type != null ? phase.type.Name : "Phase" + p.ToString(CultureInfo.InvariantCulture);
                int extraBefore = p == firstPhaseIdx ? 1 : 0;
                int extraAfter = p == lastPhaseIdx ? 1 : 0;
                PlayerLoopSystem[] wrapped = new PlayerLoopSystem[subs.Length * 3 + extraBefore + extraAfter];
                int w = 0;

                if (extraBefore > 0)
                {
                    wrapped[w++] = new PlayerLoopSystem
                    {
                        type = typeof(PerfLoopFrameBegin),
                        updateDelegate = OnLoopStart
                    };
                }

                for (int s = 0; s < subs.Length; s++)
                {
                    PlayerLoopSystem sub = subs[s];
                    string subName = sub.type != null ? sub.type.Name : "Subsystem" + s.ToString(CultureInfo.InvariantCulture);
                    int idx = slotCursor++;
                    _slotPhase[idx] = phaseName;
                    _slotName[idx] = subName;
                    _slotFullName[idx] = phaseName + "." + subName;
                    _slotIsWait[idx] = IsWaitSubsystem(subName);
                    SlotHook hook = new SlotHook(this, idx);
                    _slotHooks[idx] = hook;

                    wrapped[w++] = new PlayerLoopSystem
                    {
                        type = typeof(PerfLoopSlotBegin),
                        updateDelegate = hook.OnBegin
                    };
                    wrapped[w++] = sub;
                    wrapped[w++] = new PlayerLoopSystem
                    {
                        type = typeof(PerfLoopSlotEnd),
                        updateDelegate = hook.OnEnd
                    };
                }

                if (extraAfter > 0)
                {
                    wrapped[w++] = new PlayerLoopSystem
                    {
                        type = typeof(PerfLoopFrameEnd),
                        updateDelegate = OnLoopEnd
                    };
                }

                phase.subSystemList = wrapped;
                newPhases[p] = phase;
            }

            PlayerLoopSystem newRoot = _originalLoop;
            newRoot.subSystemList = newPhases;
            PlayerLoop.SetPlayerLoop(newRoot);
            _installed = true;
            Application.quitting -= OnApplicationQuitting;
            Application.quitting += OnApplicationQuitting;
        }

        public void Uninstall()
        {
            if (!_installed) return;
            _installed = false;
            _frameOpen = false;
            Application.quitting -= OnApplicationQuitting;
            try
            {
                PlayerLoop.SetPlayerLoop(_originalLoop);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[PERF] Failed to restore original PlayerLoop: " + ex.Message);
            }
        }

        private void OnApplicationQuitting()
        {
            Uninstall();
        }

        private void BeginSlot(int slot)
        {
            if (!_frameOpen) return;
            _slotActive[slot] = true;
            _slotStartTicks[slot] = Stopwatch.GetTimestamp();
        }

        private void EndSlot(int slot)
        {
            if (!_frameOpen || !_slotActive[slot]) return;
            _slotActive[slot] = false;
            long elapsed = Stopwatch.GetTimestamp() - _slotStartTicks[slot];
            if (elapsed > 0)
            {
                _slotFrameTicks[slot] += elapsed;
            }
        }

        private void OnLoopStart()
        {
            long now = Stopwatch.GetTimestamp();
            if (_hasLastLoopEnd)
            {
                long gap = now - _lastLoopEndTicks;
                _currentInterFrameTicks = gap > 0 ? gap : 0;
            }
            else
            {
                _currentInterFrameTicks = 0;
            }

            for (int i = 0; i < _slotCount; i++)
            {
                _slotFrameTicks[i] = 0;
                _slotActive[i] = false;
            }
            _frameOpen = true;
        }

        private void OnLoopEnd()
        {
            long now = Stopwatch.GetTimestamp();
            _lastLoopEndTicks = now;
            _hasLastLoopEnd = true;

            if (!_frameOpen) return;
            _frameOpen = false;

            int frameIdx = _committedFrames;
            int sampleIdx = -1;
            if (frameIdx < _slotSampleCap)
            {
                sampleIdx = frameIdx;
            }
            else
            {
                uint x = _rngState;
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                _rngState = x;
                uint pick = x % (uint)(frameIdx + 1);
                if (pick < (uint)_slotSampleCap)
                {
                    sampleIdx = (int)pick;
                }
            }

            double interMs = _currentInterFrameTicks * TicksToMs;
            _interFrameWaitSumMs += interMs;
            if (interMs > _interFrameWaitMaxMs) _interFrameWaitMaxMs = interMs;
            if (sampleIdx >= 0) _interFrameWaitSamples[sampleIdx] = (float)interMs;

            double cpuWork = 0.0;
            double waitWork = interMs;

            for (int i = 0; i < _slotCount; i++)
            {
                double ms = _slotFrameTicks[i] * TicksToMs;
                _slotSumMs[i] += ms;
                if (ms > _slotMaxMs[i]) _slotMaxMs[i] = ms;
                if (sampleIdx >= 0)
                {
                    _slotSamples[i * _slotSampleCap + sampleIdx] = (float)ms;
                }

                if (_slotIsWait[i])
                    waitWork += ms;
                else
                    cpuWork += ms;
            }

            if (frameIdx < _cpuWorkMs.Length)
            {
                _cpuWorkMs[frameIdx] = (float)cpuWork;
                _waitMs[frameIdx] = (float)waitWork;
            }

            _committedFrames = frameIdx + 1;
        }

        public void PopulateResults(PerfScenarioResult result)
        {
            int frames = _committedFrames;
            if (frames <= 0)
            {
                result.CpuWorkMs = new PerfTimingStats { Available = false };
                result.WaitMs = new PerfTimingStats { Available = false };
                result.LoopMs = Array.Empty<PerfLoopEntry>();
                result.WaitBreakdown = Array.Empty<PerfLoopEntry>();
                return;
            }

            int frameStatCount = Math.Min(frames, _cpuWorkMs.Length);
            result.CpuWorkMs = PerfFrameRecorder.ComputeTimingStats(_cpuWorkMs, frameStatCount);
            result.WaitMs = PerfFrameRecorder.ComputeTimingStats(_waitMs, frameStatCount);

            int sampleCount = Math.Min(frames, _slotSampleCap);
            float[] sortBuf = new float[sampleCount];

            List<PerfLoopEntry> workEntries = new List<PerfLoopEntry>(_slotCount);
            List<PerfLoopEntry> waitEntries = new List<PerfLoopEntry>(8);

            for (int i = 0; i < _slotCount; i++)
            {
                double avg = _slotSumMs[i] / frames;
                Array.Copy(_slotSamples, i * _slotSampleCap, sortBuf, 0, sampleCount);
                Array.Sort(sortBuf, 0, sampleCount);
                double p95 = PerfFrameRecorder.PercentileSorted(sortBuf, sampleCount, 0.95);

                PerfLoopEntry entry = new PerfLoopEntry
                {
                    Phase = _slotPhase[i],
                    Subsystem = _slotName[i],
                    FullName = _slotFullName[i],
                    AvgMs = avg,
                    P95Ms = p95,
                    MaxMs = _slotMaxMs[i],
                    Samples = frames
                };

                if (_slotIsWait[i])
                    waitEntries.Add(entry);
                else
                    workEntries.Add(entry);
            }

            if (_interFrameWaitSumMs > 0.0 || _interFrameWaitMaxMs > 0.0)
            {
                Array.Copy(_interFrameWaitSamples, 0, sortBuf, 0, sampleCount);
                Array.Sort(sortBuf, 0, sampleCount);
                waitEntries.Add(new PerfLoopEntry
                {
                    Phase = "InterFrame",
                    Subsystem = "WaitForTargetFPS_VSync",
                    FullName = "InterFrame.WaitForTargetFPS_VSync",
                    AvgMs = _interFrameWaitSumMs / frames,
                    P95Ms = PerfFrameRecorder.PercentileSorted(sortBuf, sampleCount, 0.95),
                    MaxMs = _interFrameWaitMaxMs,
                    Samples = frames
                });
            }

            Comparison<PerfLoopEntry> byAvgDesc = (a, b) =>
            {
                int cmp = b.AvgMs.CompareTo(a.AvgMs);
                return cmp != 0 ? cmp : b.P95Ms.CompareTo(a.P95Ms);
            };
            workEntries.Sort(byAvgDesc);
            waitEntries.Sort(byAvgDesc);

            int topCount = Math.Min(TopLoopEntryCount, workEntries.Count);
            PerfLoopEntry[] topWork = new PerfLoopEntry[topCount];
            for (int i = 0; i < topCount; i++) topWork[i] = workEntries[i];

            result.LoopMs = topWork;
            result.WaitBreakdown = waitEntries.ToArray();
        }

        private static bool IsWaitSubsystem(string subName)
        {
            if (string.IsNullOrEmpty(subName)) return false;
            return subName.IndexOf("WaitForLastPresentation", StringComparison.OrdinalIgnoreCase) >= 0
                || subName.IndexOf("PresentAfterDraw", StringComparison.OrdinalIgnoreCase) >= 0
                || subName.IndexOf("PresentBeforeUpdate", StringComparison.OrdinalIgnoreCase) >= 0
                || subName.IndexOf("WaitForPresent", StringComparison.OrdinalIgnoreCase) >= 0
                || subName.IndexOf("WaitForTargetFPS", StringComparison.OrdinalIgnoreCase) >= 0
                || subName.IndexOf("VSync", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>
    /// Culture-invariant JSON serializer with explicit null support for unavailable counters and timings.
    /// Runs once at the end of a benchmark run (never during frame sampling).
    /// </summary>
    public static class PerfJsonReportWriter
    {
        public static string Serialize(PerfRunReport report)
        {
            StringBuilder sb = new StringBuilder(32768);
            sb.Append("{\n");
            AppendKV(sb, 1, "schemaVersion", 1, true);
            AppendKV(sb, 1, "timestampUtc", report.TimestampUtc ?? string.Empty, true);
            AppendKV(sb, 1, "appVersion", Application.version ?? string.Empty, true);
            AppendKV(sb, 1, "unityVersion", Application.unityVersion ?? string.Empty, true);
            AppendKV(sb, 1, "isDevelopmentBuild", Debug.isDebugBuild, true);

            // Config
            Indent(sb, 1); sb.Append("\"config\": {\n");
            AppendKV(sb, 2, "source", report.Config.Source ?? string.Empty, true);
            AppendKV(sb, 2, "scenariosArg", report.Config.RawScenarios ?? string.Empty, true);
            AppendKV(sb, 2, "tierArg", report.Config.TierArg ?? "auto", true);
            AppendKV(sb, 2, "governor", report.Config.GovernorEnabled ? "on" : "off", true);
            AppendKV(sb, 2, "seed", report.Config.Seed, true);
            AppendKV(sb, 2, "durationScale", report.Config.DurationScale, true);
            AppendKV(sb, 2, "profileScripts", report.Config.ProfileScripts, false);
            Indent(sb, 1); sb.Append("},\n");

            // Boot timings
            Indent(sb, 1); sb.Append("\"boot\": {\n");
            AppendKV(sb, 2, "bootToMenuSec", report.BootToMenuSec, true);
            AppendKV(sb, 2, "bootToPlayableSec", report.BootToPlayableSec, false);
            Indent(sb, 1); sb.Append("},\n");

            // Device info
            Indent(sb, 1); sb.Append("\"device\": {\n");
            AppendKV(sb, 2, "platform", Application.platform.ToString(), true);
            AppendKV(sb, 2, "deviceModel", SystemInfo.deviceModel ?? string.Empty, true);
            AppendKV(sb, 2, "deviceName", SystemInfo.deviceName ?? string.Empty, true);
            AppendKV(sb, 2, "operatingSystem", SystemInfo.operatingSystem ?? string.Empty, true);
            AppendKV(sb, 2, "processorType", SystemInfo.processorType ?? string.Empty, true);
            AppendKV(sb, 2, "processorCount", SystemInfo.processorCount, true);
            AppendKV(sb, 2, "processorFrequencyMhz", SystemInfo.processorFrequency, true);
            AppendKV(sb, 2, "systemMemoryMb", SystemInfo.systemMemorySize, true);
            AppendKV(sb, 2, "graphicsDeviceName", SystemInfo.graphicsDeviceName ?? string.Empty, true);
            AppendKV(sb, 2, "graphicsDeviceType", SystemInfo.graphicsDeviceType.ToString(), true);
            AppendKV(sb, 2, "graphicsDeviceVersion", SystemInfo.graphicsDeviceVersion ?? string.Empty, true);
            AppendKV(sb, 2, "graphicsMemoryMb", SystemInfo.graphicsMemorySize, true);
            AppendKV(sb, 2, "screenWidth", Screen.width, true);
            AppendKV(sb, 2, "screenHeight", Screen.height, true);
            AppendKV(sb, 2, "dpi", Screen.dpi, true);
            AppendKV(sb, 2, "refreshRateHz", Screen.currentResolution.refreshRateRatio.value, false);
            Indent(sb, 1); sb.Append("},\n");

            // Scenarios
            Indent(sb, 1); sb.Append("\"scenarios\": [\n");
            for (int i = 0; i < report.Scenarios.Count; i++)
            {
                WriteScenario(sb, report.Scenarios[i], i + 1 < report.Scenarios.Count);
            }
            Indent(sb, 1); sb.Append("]\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        private static void WriteScenario(StringBuilder sb, PerfScenarioResult s, bool comma)
        {
            Indent(sb, 2); sb.Append("{\n");
            AppendKV(sb, 3, "name", s.Name ?? string.Empty, true);
            AppendKV(sb, 3, "valid", s.Valid, true);
            if (string.IsNullOrEmpty(s.InvalidReason))
                AppendNull(sb, 3, "invalidReason", true);
            else
                AppendKV(sb, 3, "invalidReason", s.InvalidReason, true);
            AppendKV(sb, 3, "durationSec", s.DurationSec, true);
            AppendKV(sb, 3, "frameCount", s.FrameCount, true);
            AppendKV(sb, 3, "waypointsReached", s.WaypointsReached, true);
            AppendKV(sb, 3, "waypointsTotal", s.WaypointsTotal, true);

            // Frame ms stats
            Indent(sb, 3); sb.Append("\"frameMs\": {\n");
            AppendKV(sb, 4, "avg", s.AvgMs, true);
            AppendKV(sb, 4, "median", s.MedianMs, true);
            AppendKV(sb, 4, "p95", s.P95Ms, true);
            AppendKV(sb, 4, "p99", s.P99Ms, true);
            AppendKV(sb, 4, "worst", s.WorstMs, true);
            AppendKV(sb, 4, "onePercentLowFps", s.OnePercentLowFps, false);
            Indent(sb, 3); sb.Append("},\n");

            // Hitches
            AppendKV(sb, 3, "framesOver50Ms", s.FramesOver50Ms, true);
            AppendKV(sb, 3, "framesOver100Ms", s.FramesOver100Ms, true);
            Indent(sb, 3); sb.Append("\"hitches\": [\n");
            for (int i = 0; i < s.Hitches.Length; i++)
            {
                PerfHitchSample h = s.Hitches[i];
                string action = h.ActionId >= 0 && h.ActionId < s.ActionLabels.Length
                    ? s.ActionLabels[h.ActionId]
                    : "unknown";
                Indent(sb, 4);
                sb.Append("{ \"timeSec\": ").Append(Fmt(h.TimeSec))
                  .Append(", \"ms\": ").Append(Fmt(h.Ms))
                  .Append(", \"pos\": [").Append(Fmt(h.X)).Append(", ").Append(Fmt(h.Y)).Append(", ").Append(Fmt(h.Z)).Append("]")
                  .Append(", \"action\": ");
                AppendEscaped(sb, action);
                sb.Append(i + 1 < s.Hitches.Length ? " },\n" : " }\n");
            }
            Indent(sb, 3); sb.Append("],\n");

            // FrameTiming (wait removed; null if unavailable)
            Indent(sb, 3); sb.Append("\"frameTiming\": {\n");
            WriteTimingStats(sb, 4, "mainMs", s.MainThreadMs, true);
            WriteTimingStats(sb, 4, "renderMs", s.RenderThreadMs, true);
            WriteTimingStats(sb, 4, "gpuMs", s.GpuMs, false);
            Indent(sb, 3); sb.Append("},\n");

            // Release-safe PlayerLoop Stopwatch timing (main thread work excluding Vsync/Present/WaitForLastPresentation)
            WriteTimingStats(sb, 3, "cpuWorkMs", s.CpuWorkMs, true);
            WriteTimingStats(sb, 3, "waitMs", s.WaitMs, true);
            WriteLoopEntries(sb, 3, "loopMs", s.LoopMs, true);
            WriteLoopEntries(sb, 3, "waitBreakdown", s.WaitBreakdown, true);
            WriteScriptHotspots(sb, 3, "scriptHotspots", s.ScriptHotspots, true);

            // ProfilerRecorder counters (null if !Valid)
            Indent(sb, 3); sb.Append("\"counters\": {\n");
            for (int i = 0; i < s.Counters.Length; i++)
            {
                PerfCounterStats c = s.Counters[i];
                bool hasNext = i + 1 < s.Counters.Length;
                if (!c.Valid)
                {
                    AppendNull(sb, 4, c.JsonKey, hasNext);
                }
                else
                {
                    Indent(sb, 4);
                    sb.Append('"').Append(c.JsonKey).Append("\": { ")
                      .Append("\"avg\": ").Append(Fmt(c.Avg))
                      .Append(", \"min\": ").Append(c.Min.ToString(CultureInfo.InvariantCulture))
                      .Append(", \"max\": ").Append(c.Max.ToString(CultureInfo.InvariantCulture))
                      .Append(", \"last\": ").Append(c.Last.ToString(CultureInfo.InvariantCulture))
                      .Append(", \"samples\": ").Append(c.Samples.ToString(CultureInfo.InvariantCulture))
                      .Append(hasNext ? " },\n" : " }\n");
                }
            }
            Indent(sb, 3); sb.Append("},\n");

            // Scene counts (start & end)
            WriteSceneCounts(sb, 3, "sceneCountsStart", s.SceneCountsStart, true);
            WriteSceneCounts(sb, 3, "sceneCountsEnd", s.SceneCountsEnd, true);

            // Graphics snapshots (start & end)
            WriteGraphicsSnapshot(sb, 3, "graphicsStart", s.GraphicsStart, true);
            WriteGraphicsSnapshot(sb, 3, "graphicsEnd", s.GraphicsEnd, true);

            // Memory series every 5s
            Indent(sb, 3); sb.Append("\"memorySeries\": [\n");
            const double invMb = 1.0 / (1024.0 * 1024.0);
            for (int i = 0; i < s.MemorySeries.Length; i++)
            {
                PerfMemorySample m = s.MemorySeries[i];
                Indent(sb, 4);
                sb.Append("{ \"timeSec\": ").Append(Fmt(m.TimeSec))
                  .Append(", \"totalAllocatedMb\": ").Append(Fmt(m.TotalAllocatedBytes * invMb))
                  .Append(", \"totalReservedMb\": ").Append(Fmt(m.TotalReservedBytes * invMb))
                  .Append(", \"monoUsedMb\": ").Append(Fmt(m.MonoUsedBytes * invMb))
                  .Append(", \"gfxDriverMb\": ").Append(Fmt(m.GfxDriverBytes * invMb))
                  .Append(", \"gcHeapMb\": ").Append(Fmt(m.GcHeapBytes * invMb))
                  .Append(", \"qualityTier\": ").Append(m.QualityTier.ToString(CultureInfo.InvariantCulture))
                  .Append(", \"renderScale\": ").Append(Fmt(m.RenderScale))
                  .Append(", \"targetFrameRate\": ").Append(m.TargetFrameRate.ToString(CultureInfo.InvariantCulture))
                  .Append(", \"thermalLevel\": ").Append(m.ThermalLevel.ToString(CultureInfo.InvariantCulture))
                  .Append(i + 1 < s.MemorySeries.Length ? " },\n" : " }\n");
            }
            Indent(sb, 3); sb.Append("]\n");

            Indent(sb, 2); sb.Append(comma ? "},\n" : "}\n");
        }

        private static void WriteTimingStats(StringBuilder sb, int depth, string key, PerfTimingStats st, bool comma)
        {
            if (!st.Available)
            {
                AppendNull(sb, depth, key, comma);
                return;
            }
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": { ")
              .Append("\"avg\": ").Append(Fmt(st.Avg))
              .Append(", \"median\": ").Append(Fmt(st.Median))
              .Append(", \"p95\": ").Append(Fmt(st.P95))
              .Append(", \"p99\": ").Append(Fmt(st.P99))
              .Append(", \"max\": ").Append(Fmt(st.Max))
              .Append(", \"samples\": ").Append(st.Samples.ToString(CultureInfo.InvariantCulture))
              .Append(comma ? " },\n" : " }\n");
        }

        private static void WriteLoopEntries(StringBuilder sb, int depth, string key, PerfLoopEntry[] entries, bool comma)
        {
            if (entries == null || entries.Length == 0)
            {
                Indent(sb, depth);
                sb.Append('"').Append(key).Append("\": []").Append(comma ? ",\n" : "\n");
                return;
            }

            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": [\n");
            for (int i = 0; i < entries.Length; i++)
            {
                PerfLoopEntry e = entries[i];
                Indent(sb, depth + 1);
                sb.Append("{ \"name\": ");
                AppendEscaped(sb, e.FullName ?? string.Empty);
                sb.Append(", \"phase\": ");
                AppendEscaped(sb, e.Phase ?? string.Empty);
                sb.Append(", \"subsystem\": ");
                AppendEscaped(sb, e.Subsystem ?? string.Empty);
                sb.Append(", \"avgMs\": ").Append(Fmt(e.AvgMs))
                  .Append(", \"p95Ms\": ").Append(Fmt(e.P95Ms))
                  .Append(", \"maxMs\": ").Append(Fmt(e.MaxMs))
                  .Append(", \"samples\": ").Append(e.Samples.ToString(CultureInfo.InvariantCulture))
                  .Append(i + 1 < entries.Length ? " },\n" : " }\n");
            }
            Indent(sb, depth);
            sb.Append(comma ? "],\n" : "]\n");
        }

        private static void WriteScriptHotspots(StringBuilder sb, int depth, string key, PerfScriptHotspot[] spots, bool comma)
        {
            if (spots == null || spots.Length == 0)
            {
                AppendNull(sb, depth, key, comma);
                return;
            }

            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": [\n");
            for (int i = 0; i < spots.Length; i++)
            {
                PerfScriptHotspot h = spots[i];
                Indent(sb, depth + 1);
                sb.Append("{ \"name\": ");
                AppendEscaped(sb, h.Name ?? string.Empty);
                sb.Append(", \"phase\": ");
                AppendEscaped(sb, h.Phase ?? string.Empty);
                sb.Append(", \"avgMs\": ").Append(Fmt(h.AvgMs))
                  .Append(", \"selfAvgMs\": ").Append(Fmt(h.SelfAvgMs))
                  .Append(", \"maxMs\": ").Append(Fmt(h.MaxMs))
                  .Append(", \"gcBytesPerFrame\": ").Append(Fmt(h.GcBytesPerFrame))
                  .Append(", \"avgCallsPerFrame\": ").Append(Fmt(h.AvgCallsPerFrame))
                  .Append(", \"frames\": ").Append(h.Frames.ToString(CultureInfo.InvariantCulture))
                  .Append(i + 1 < spots.Length ? " },\n" : " }\n");
            }
            Indent(sb, depth);
            sb.Append(comma ? "],\n" : "]\n");
        }

        private static void WriteSceneCounts(StringBuilder sb, int depth, string key, PerfSceneCounts c, bool comma)
        {
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": { ")
              .Append("\"activeRenderers\": ").Append(c.ActiveRenderers.ToString(CultureInfo.InvariantCulture))
              .Append(", \"shadowCastingRenderers\": ").Append(c.ShadowCastingRenderers.ToString(CultureInfo.InvariantCulture))
              .Append(", \"visibleRenderers\": ").Append(c.VisibleRenderers.ToString(CultureInfo.InvariantCulture))
              .Append(", \"uniqueMaterials\": ").Append(c.UniqueMaterials.ToString(CultureInfo.InvariantCulture))
              .Append(", \"skinnedMeshRenderers\": ").Append(c.SkinnedMeshRenderers.ToString(CultureInfo.InvariantCulture))
              .Append(", \"activeCanvases\": ").Append(c.ActiveCanvases.ToString(CultureInfo.InvariantCulture))
              .Append(", \"activeAnimators\": ").Append(c.ActiveAnimators.ToString(CultureInfo.InvariantCulture))
              .Append(", \"activeNpcs\": ").Append(c.ActiveNpcs.ToString(CultureInfo.InvariantCulture))
              .Append(", \"activeVehicles\": ").Append(c.ActiveVehicles.ToString(CultureInfo.InvariantCulture))
              .Append(", \"activeAudioSources\": ").Append(c.ActiveAudioSources.ToString(CultureInfo.InvariantCulture))
              .Append(", \"playingAudioSources\": ").Append(c.PlayingAudioSources.ToString(CultureInfo.InvariantCulture))
              .Append(", \"activeParticleSystems\": ").Append(c.ActiveParticleSystems.ToString(CultureInfo.InvariantCulture))
              .Append(comma ? " },\n" : " }\n");
        }

        private static void WriteGraphicsSnapshot(StringBuilder sb, int depth, string key, PerfGraphicsSnapshot g, bool comma)
        {
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": { ")
              .Append("\"qualityTier\": ");
            AppendEscaped(sb, g.QualityTier ?? string.Empty);
            sb.Append(", \"renderScale\": ").Append(Fmt(g.RenderScale))
              .Append(", \"targetFrameRate\": ").Append(g.TargetFrameRate.ToString(CultureInfo.InvariantCulture))
              .Append(", \"thermalLevel\": ").Append(g.ThermalLevel.ToString(CultureInfo.InvariantCulture))
              .Append(comma ? " },\n" : " }\n");
        }

        private static void Indent(StringBuilder sb, int depth)
        {
            for (int i = 0; i < depth; i++) sb.Append("  ");
        }

        private static void AppendNull(StringBuilder sb, int depth, string key, bool comma)
        {
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": null").Append(comma ? ",\n" : "\n");
        }

        private static void AppendKV(StringBuilder sb, int depth, string key, string val, bool comma)
        {
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": ");
            AppendEscaped(sb, val);
            sb.Append(comma ? ",\n" : "\n");
        }

        private static void AppendKV(StringBuilder sb, int depth, string key, bool val, bool comma)
        {
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": ").Append(val ? "true" : "false").Append(comma ? ",\n" : "\n");
        }

        private static void AppendKV(StringBuilder sb, int depth, string key, int val, bool comma)
        {
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": ").Append(val.ToString(CultureInfo.InvariantCulture)).Append(comma ? ",\n" : "\n");
        }

        private static void AppendKV(StringBuilder sb, int depth, string key, double val, bool comma)
        {
            Indent(sb, depth);
            sb.Append('"').Append(key).Append("\": ").Append(Fmt(val)).Append(comma ? ",\n" : "\n");
        }

        private static string Fmt(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static void AppendEscaped(StringBuilder sb, string s)
        {
            sb.Append('"');
            if (!string.IsNullOrEmpty(s))
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\b': sb.Append("\\b"); break;
                        case '\f': sb.Append("\\f"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 0x20)
                            {
                                sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                sb.Append(c);
                            }
                            break;
                    }
                }
            }
            sb.Append('"');
        }
    }
}
#endif
