#if UNITY_EDITOR
using System;
using System.Collections;
using OurWorld.Core;
using OurWorld.Player;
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
            if (Mode == null || Mode.FootController == null) { Note("INCONCLUSIVE: player unavailable"); yield break; }

            float originalScale = Time.timeScale;
            var fish = OurWorld.Fishing.FishingSession.Instance;
            var street = StreetSportsManager.Instance;
            var weather = NeighborhoodWeatherSystem.Instance;
            var originalWeather = weather != null ? weather.CurrentWeather : NeighborhoodWeatherState.Clear;
            try
            {
                Time.timeScale = 1f;
                _context = "idle baseline";
                if (fish != null && fish.IsFishing) fish.StopFishing();
                if (street != null && (street.State == StreetMatchState.Playing || street.State == StreetMatchState.PenaltyKick))
                    street.CancelActiveMatch(string.Empty);
                Mode.SetOnFootMode(true);
                Mode.FootController.TeleportTo(Ground(new Vector3(-62f, 0.2f, 4f)), Quaternion.identity);
                yield return 3f;

                var baseline = new PerfAuditSample();
                yield return PerfAuditMeasure(() => Mode.CurrentMode == ControlMode.OnFoot &&
                    Mode.CurrentArenaSport == null && Mode.CurrentTennisCourt == null &&
                    !Mode.IsModalLocked && !Mode.FootController.IsSwimming &&
                    Mode.FootController.CurrentSpeed < 0.1f &&
                    (fish == null || !fish.IsFishing) &&
                    (street == null || (street.State != StreetMatchState.Playing && street.State != StreetMatchState.PenaltyKick)),
                    baseline);
                if (!baseline.Usable)
                {
                    Note("INCONCLUSIVE: no valid 300-frame idle baseline; activity deltas cannot be evaluated");
                    yield break;
                }

                _context = "football";
                var pitch = UnityEngine.Object.FindAnyObjectByType<LiveFootballMatch>();
                if (pitch == null) Note("INCONCLUSIVE: football pitch unavailable");
                else
                {
                    Mode.StartArenaSport(pitch);
                    yield return 3f;
                    yield return PerfAuditMeasure(() => pitch.IsPlayerActive && !pitch.IsMatchOver, new PerfAuditSample(), baseline);
                    Mode.SetOnFootMode(true);
                }

                _context = "diving";
                SaveManager.Instance.Data.scubaTankLevel = 4;
                yield return EnterDive(640f, -18f);
                DiveTo(650f, -9f, 0f); yield return 1.5f;
                yield return PerfAuditMeasure(() => OurWorld.Diving.DiveSystem.Active, new PerfAuditSample(), baseline);
                Mode.FootController.TeleportTo(new Vector3(0f, .3f, 0f), Quaternion.identity); yield return 2f;

                _context = "fishing";
                if (fish == null) Note("INCONCLUSIVE: fishing unavailable");
                else
                {
                    var pier = OurWorld.Fishing.FishingSpots.Instance.Find("lake_pier");
                    Mode.FootController.TeleportTo(pier.Stand + Vector3.up * .08f, Quaternion.Euler(0f, 270f, 0f));
                    yield return 2f;
                    fish.BeginFishing(Mode, pier);
                    yield return .5f;
                    fish.Launch(.8f);
                    yield return 3f;
                    yield return PerfAuditMeasure(() => fish.IsFishing, new PerfAuditSample(), baseline);
                    fish.StopFishing();
                }

                _context = "farm";
                Time.timeScale = 4f;
                if (FarmPlotInteractable.AllPlots.Count == 0) Note("INCONCLUSIVE: no farm plots");
                else
                {
                    float hourBefore = FarmRealism.Hour;
                    foreach (var plot in FarmPlotInteractable.AllPlots) plot.TickFarm();
                    foreach (var animal in FarmAnimalController.AllAnimals) animal.TickFarm();
                    yield return 2f;
                    Time.timeScale = 1f;
                    yield return PerfAuditMeasure(() => FarmPlotInteractable.AllPlots.Count > 0, new PerfAuditSample(), baseline);
                    Note($"farm plots={FarmPlotInteractable.AllPlots.Count}, animals={FarmAnimalController.AllAnimals.Count}, hour delta={FarmRealism.Hour - hourBefore:F3}");
                    if (FarmRealism.Hour <= hourBefore) Note("INCONCLUSIVE: farm clock did not advance");
                }

                _context = "street pickup";
                Time.timeScale = 2.5f;
                if (street == null) Note("INCONCLUSIVE: street sports unavailable");
                else
                {
                    if (weather != null) weather.SetWeather(NeighborhoodWeatherState.Clear);
                    DayNightCycle.Instance?.SetTimeOfDay(18.5f);
                    street.ForceEvaluateGatheringNow();
                    for (int i = 0; i < 30 && street.GatheredCount < StreetSportsCatalog.MinNeighborsToStart; i++)
                        yield return .35f;
                    Time.timeScale = 1f;
                    if (!street.TryStartPickupGame(StreetMatchRuleSet.ThreeCornersPenalty, out string feedback))
                        Note("INCONCLUSIVE: pickup refused: " + feedback);
                    else
                    {
                        Note($"pickup started with {street.GatheredCount} neighbors");
                        yield return 1f;
                        yield return PerfAuditMeasure(() => street.State == StreetMatchState.Playing || street.State == StreetMatchState.PenaltyKick, new PerfAuditSample(), baseline);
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
            public bool Usable => Complete && Frames == 300 && RecorderValid;
            public double KilobytesPerFrame => AllocatedBytes / (1024.0 * Frames);
        }

        private static IEnumerator PerfAuditMeasure(Func<bool> active, PerfAuditSample sample, PerfAuditSample baseline = null)
        {
            if (!active()) { Note("INCONCLUSIVE: activity failed to start"); yield break; }
            // The bot runner uses editor updates. Sample inside a player coroutine to count actual game frames.
            Coroutine measurement = Mode.StartCoroutine(PerfAuditSampleFrames(active, sample));
            float deadline = Time.realtimeSinceStartup + 75f;
            while (!sample.Complete && Time.realtimeSinceStartup < deadline) yield return null;
            if (!sample.Complete)
            {
                Mode.StopCoroutine(measurement);
                Note("INCONCLUSIVE: frame sampling timed out");
                yield break;
            }

            if (sample.Frames == 0) { Note("INCONCLUSIVE: no active frames sampled"); yield break; }
            double kb = sample.KilobytesPerFrame;
            Note($"frames={sample.Frames}, GC={kb:F3} KB/frame, mono heap delta={sample.MonoDelta / (1024.0 * sample.Frames):F3} KB/frame, managed heap delta={sample.ManagedDelta / (1024.0 * sample.Frames):F3} KB/frame, average frame={1000.0 * sample.FrameSeconds / sample.Frames:F2} ms");
            if (!sample.RecorderValid) Note("INCONCLUSIVE: GC Allocated In Frame counter unavailable");
            if (sample.Frames < 300) Note("INCONCLUSIVE: measurement ended before 300 frames");
            if (!sample.Usable || baseline == null) yield break;

            double delta = kb - baseline.KilobytesPerFrame;
            Note($"baseline={baseline.KilobytesPerFrame:F3} KB/frame, DELTA={delta:+0.000;-0.000;0.000} KB/frame");
            if (delta > 2.0) Note($"BUG: activity GC allocation delta {delta:F3} KB/frame exceeds 2 KB/frame");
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
