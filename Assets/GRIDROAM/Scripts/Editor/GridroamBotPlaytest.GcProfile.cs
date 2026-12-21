#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Player;
using OurWorld.UI;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>
    /// Records the Unity Profiler while the player stands idle in the open world and ranks markers by the
    /// managed memory they allocate themselves (GC.Alloc samples directly under them), so the real per-frame
    /// allocators can be found instead of guessed. Bot mode: gcprofile.
    /// </summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_gcprofile()
        {
            _context = "boot";
            yield return 12f;
            if (MainMenuController.IsMenuActive) MainMenuController.Instance.ResumeOrEnterWorld();
            yield return 4f;
            yield return CloseEverything();
            if (Mode == null || Mode.FootController == null) { Note("INCONCLUSIVE: player unavailable"); yield break; }

            _context = "idle gc profile";
            Time.timeScale = 1f;
            Mode.SetOnFootMode(true);
            Mode.FootController.TeleportTo(Ground(new Vector3(-62f, 0.2f, 4f)), Quaternion.identity);
            yield return 5f;

            string raw = System.IO.Path.GetFullPath("Logs/ai_overnight/gcprofile.raw");
            if (System.IO.File.Exists(raw)) System.IO.File.Delete(raw);
            ProfilerDriver.ClearAllFrames();
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.enabled = true;
            UnityEngine.Profiling.Profiler.logFile = raw;
            UnityEngine.Profiling.Profiler.enableBinaryLog = true;
            UnityEngine.Profiling.Profiler.enabled = true;
            int frames = 0;
            while (frames < 240) { frames++; yield return null; }
            UnityEngine.Profiling.Profiler.enabled = false;
            UnityEngine.Profiling.Profiler.enableBinaryLog = false;
            UnityEngine.Profiling.Profiler.logFile = "";
            ProfilerDriver.enabled = false;
            yield return 1f;
            Note($"raw log {(System.IO.File.Exists(raw) ? new System.IO.FileInfo(raw).Length / 1024 : -1)} KB; frames in driver {ProfilerDriver.firstFrameIndex}..{ProfilerDriver.lastFrameIndex}");
            if (System.IO.File.Exists(raw)) { ProfilerDriver.ClearAllFrames(); bool ok = ProfilerDriver.LoadProfile(raw, false); Note($"loaded raw={ok} frames {ProfilerDriver.firstFrameIndex}..{ProfilerDriver.lastFrameIndex}"); }

            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            if (first < 0 || last < first) { Note("INCONCLUSIVE: profiler recorded no frames"); yield break; }

            var selfGc = new Dictionary<string, double>();
            var calls = new Dictionary<string, int>();
            double playerLoopTotal = 0, allTotal = 0;
            int counted = 0;
            var children = new List<int>();
            for (int f = Mathf.Max(first, last - 200); f <= last; f++)
            {
                using (var view = ProfilerDriver.GetHierarchyFrameDataView(f, 0,
                           HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                           HierarchyFrameDataView.columnGcMemory, false))
                {
                    if (view == null || !view.valid) continue;
                    counted++;
                    Walk(view, view.GetRootItemID(), "", children, selfGc, calls, ref playerLoopTotal, ref allTotal);
                }
            }
            if (counted == 0) { Note("INCONCLUSIVE: no valid frame views"); yield break; }

            Note($"frames={counted}, total GC={allTotal / counted / 1024.0:F2} KB/frame, inside PlayerLoop={playerLoopTotal / counted / 1024.0:F2} KB/frame");
            foreach (var kv in selfGc.OrderByDescending(k => k.Value).Take(40))
            {
                if (kv.Value / counted < 32) break;
                Note($"{kv.Value / counted / 1024.0,7:F2} KB/frame  {kv.Key}");
            }
        }

        private static void Walk(HierarchyFrameDataView view, int id, string path, List<int> scratch,
            Dictionary<string, double> selfGc, Dictionary<string, int> calls, ref double playerLoopTotal, ref double allTotal)
        {
            var kids = new List<int>();
            view.GetItemChildren(id, kids);
            foreach (int child in kids)
            {
                string name = view.GetItemName(child);
                string childPath = path.Length == 0 ? name : path + " > " + name;
                if (name == "GC.Alloc")
                {
                    double bytes = view.GetItemColumnDataAsDouble(child, HierarchyFrameDataView.columnGcMemory);
                    string owner = path.Length == 0 ? "(root)" : path;
                    // keep only the last three path segments so the owner is readable
                    string[] parts = owner.Split(new[] { " > " }, System.StringSplitOptions.None);
                    int keep = owner.Contains("System::String") || owner.Contains("StringBuilder") || owner.Contains("GetComponentFastPath") ? 8 : 3;
                    string key = string.Join(" > ", parts.Skip(Mathf.Max(0, parts.Length - keep)));
                    if (owner.Contains("PlayerLoop")) playerLoopTotal += bytes;
                    else key = "[outside PlayerLoop] " + key;
                    allTotal += bytes;
                    selfGc.TryGetValue(key, out double prev);
                    selfGc[key] = prev + bytes;
                    continue;
                }
                Walk(view, child, childPath, scratch, selfGc, calls, ref playerLoopTotal, ref allTotal);
            }
        }
    }
}
#endif
#if UNITY_EDITOR
namespace OurWorld.EditorTools
{
    /// <summary>Turns on deep profiling before play mode when the bot runs with "-botMode gcprofile -deep".</summary>
    [UnityEditor.InitializeOnLoad]
    internal static class GcProfileDeepSwitch
    {
        static GcProfileDeepSwitch()
        {
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-deep") >= 0) UnityEditorInternal.ProfilerDriver.deepProfiling = true;
        }
    }
}
#endif
