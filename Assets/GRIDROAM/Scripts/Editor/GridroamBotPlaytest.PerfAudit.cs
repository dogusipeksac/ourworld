#if UNITY_EDITOR
using System;
using System.Collections;
using OurWorld.Core;
using OurWorld.UI;
using OurWorld.World;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

namespace OurWorld.EditorTools
{
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_perfaudit()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            if (Mode == null) { Note("BUG: player unavailable"); yield break; }

            float originalScale = Time.timeScale;
            var fish = LakeFishingController.Instance;
            var street = StreetSportsManager.Instance;
            var weather = NeighborhoodWeatherSystem.Instance;
            var originalWeather = weather != null ? weather.CurrentWeather : NeighborhoodWeatherState.Clear;
            try
            {
                Time.timeScale = 1f;
                _context = "football";
                var pitch = UnityEngine.Object.FindAnyObjectByType<LiveFootballMatch>();
                if (pitch == null) Note("BUG: football pitch unavailable");
                else
                {
                    Mode.StartArenaSport(pitch);
                    yield return 3f;
                    yield return PerfAuditMeasure(() => pitch.IsPlayerActive && !pitch.IsMatchOver);
                    Mode.SetOnFootMode(true);
                }

                _context = "fishing";
                if (fish == null) Note("BUG: fishing unavailable");
                else
                {
                    fish.BeginFishing(Mode);
                    yield return 2f;
                    yield return PerfAuditMeasure(() => fish.IsFishing);
                    fish.StopFishing();
                }

                _context = "farm";
                Time.timeScale = 4f;
                if (FarmPlotInteractable.AllPlots.Count == 0) Note("BUG: no farm plots");
                else
                {
                    float hourBefore = FarmRealism.Hour;
                    foreach (var plot in FarmPlotInteractable.AllPlots) plot.TickFarm();
                    foreach (var animal in FarmAnimalController.AllAnimals) animal.TickFarm();
                    yield return 2f;
                    yield return PerfAuditMeasure(() => FarmPlotInteractable.AllPlots.Count > 0);
                    Note($"farm plots={FarmPlotInteractable.AllPlots.Count}, animals={FarmAnimalController.AllAnimals.Count}, hour delta={FarmRealism.Hour - hourBefore:F3}");
                    if (FarmRealism.Hour <= hourBefore) Note("BUG: farm clock did not advance");
                }

                _context = "street pickup";
                Time.timeScale = 2.5f;
                if (street == null) Note("BUG: street sports unavailable");
                else
                {
                    if (weather != null) weather.SetWeather(NeighborhoodWeatherState.Clear);
                    DayNightCycle.Instance?.SetTimeOfDay(18.5f);
                    street.ForceEvaluateGatheringNow();
                    for (int i = 0; i < 30 && street.GatheredCount < StreetSportsCatalog.MinNeighborsToStart; i++)
                        yield return .35f;
                    Time.timeScale = 1f;
                    if (!street.TryStartPickupGame(StreetMatchRuleSet.ThreeCornersPenalty, out string feedback))
                        Note("BUG: pickup refused: " + feedback);
                    else
                    {
                        Note($"pickup started with {street.GatheredCount} neighbors");
                        yield return 1f;
                        yield return PerfAuditMeasure(() => street.State == StreetMatchState.Playing || street.State == StreetMatchState.PenaltyKick);
                        street.CancelActiveMatch(string.Empty);
                    }
                }
            }
            finally
            {
                Time.timeScale = originalScale;
                if (fish != null && fish.IsFishing) fish.StopFishing();
                if (Mode != null && Mode.CurrentArenaSport != null) Mode.SetOnFootMode(true);
                if (street != null && (street.State == StreetMatchState.Playing || street.State == StreetMatchState.PenaltyKick))
                    street.CancelActiveMatch(string.Empty);
                if (weather != null) weather.SetWeather(originalWeather);
            }
        }

        private sealed class PerfAuditSample
        {
            public bool Complete;
            public int Frames;
            public double FrameSeconds;
            public long AllocatedBytes;
            public long MonoDelta;
            public long ManagedDelta;
            public bool RecorderValid;
        }

        private static IEnumerator PerfAuditMeasure(Func<bool> active)
        {
            if (!active()) { Note("BUG: activity failed to start"); yield break; }
            var sample = new PerfAuditSample();
            // The bot runner uses editor updates. Sample inside a player coroutine to count actual game frames.
            Coroutine measurement = Mode.StartCoroutine(PerfAuditSampleFrames(active, sample));
            float deadline = Time.realtimeSinceStartup + 75f;
            while (!sample.Complete && Time.realtimeSinceStartup < deadline) yield return null;
            if (!sample.Complete)
            {
                Mode.StopCoroutine(measurement);
                Note("BUG: frame sampling timed out");
                yield break;
            }

            if (sample.Frames == 0) { Note("BUG: no active frames sampled"); yield break; }
            double kb = sample.AllocatedBytes / (1024.0 * sample.Frames);
            Note($"frames={sample.Frames}, GC={kb:F3} KB/frame, mono heap delta={sample.MonoDelta / (1024.0 * sample.Frames):F3} KB/frame, managed heap delta={sample.ManagedDelta / (1024.0 * sample.Frames):F3} KB/frame, average frame={1000.0 * sample.FrameSeconds / sample.Frames:F2} ms");
            if (!sample.RecorderValid) Note("BUG: GC Allocated In Frame counter unavailable");
            else if (kb > 2.0) Note($"BUG: steady-state GC allocation {kb:F3} KB/frame exceeds 2 KB/frame");
            if (sample.Frames < 300) Note("BUG: activity ended before 300 measured frames");
        }

        private static IEnumerator PerfAuditSampleFrames(Func<bool> active, PerfAuditSample sample)
        {
            using (var recorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1))
            {
                yield return null;
                long monoStart = Profiler.GetMonoUsedSizeLong();
                long managedStart = GC.GetTotalMemory(false);
                for (int i = 0; i < 300 && active(); i++)
                {
                    yield return null;
                    sample.Frames++;
                    sample.FrameSeconds += Time.unscaledDeltaTime;
                    if (recorder.Valid) sample.AllocatedBytes += recorder.LastValue;
                }
                sample.MonoDelta = Profiler.GetMonoUsedSizeLong() - monoStart;
                sample.ManagedDelta = GC.GetTotalMemory(false) - managedStart;
                sample.RecorderValid = recorder.Valid;
                sample.Complete = true;
            }
        }
    }
}
#endif
