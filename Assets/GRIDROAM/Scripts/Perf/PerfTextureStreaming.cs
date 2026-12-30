#if OURWORLD_PERF || UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using OurWorld.CameraSystem;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.Perf
{
    /// <summary>
    /// Scenario "texstream": does texture streaming ever draw a road or wall softer than its full texture would, how long does it take after
    /// a jump, and what does it cost and save? Needs a real build: without a game view (batch mode) streaming does nothing at all.
    /// Each place is also drawn with the smallest levels forced, to show that the comparison would notice.
    /// </summary>
    public static class PerfTextureStreaming
    {
        private const int Block = 40;
        private static int _wide;

        public static IEnumerator Run(PlayerModeController mode, ThirdPersonCameraRig rig, PerfScenarioResult result)
        {
            Texture2D[] tex = Resources.FindObjectsOfTypeAll<Texture2D>().Where(t => t.streamingMipmaps).ToArray();
            int bugs = 0;
            long Mb(ulong b) => (long)(b >> 20);
            void Say(bool ok, string what) { if (!ok) bugs++; Debug.Log($"[PHONE] {(ok ? "ok" : "BUG")}: {what}"); }
            string Levels() => string.Join(" ", tex.GroupBy(t => t.loadedMipmapLevel).OrderBy(g => g.Key).Select(g => $"mip{g.Key}:{g.Count()}"));
            Debug.Log($"[PHONE] {tex.Length} streaming textures, active {QualitySettings.streamingMipmapsActive}, budget {QualitySettings.streamingMipmapsMemoryBudget} MB, limit {QualitySettings.globalTextureMipmapLimit}, screen {Screen.width}x{Screen.height}, supported {SystemInfo.supportsMipStreaming}, load all {Texture.streamingTextureForceLoadAll}");
            Debug.Log($"[PHONE] memory at the start: all levels {Mb(Texture.totalTextureMemory)} loaded {Mb(Texture.currentTextureMemory)} not streamed {Mb(Texture.nonStreamingTextureMemory)} MB; {Levels()}");
            float budget = QualitySettings.streamingMipmapsMemoryBudget;     // with almost none, everything shrinks as far as it may

            (string name, Vector3 at, float yaw)[] places =
            {
                ("selman", new Vector3(12f, .1f, 5f), 90f), ("seyyid", new Vector3(-85f, .1f, 30f), 0f), ("wall", new Vector3(-78f, .1f, -45f), 90f), ("mall", new Vector3(-113f, .1f, -13f), 180f),
                ("park", new Vector3(-14f, .1f, -20f), 200f), ("fatih", new Vector3(12f, .1f, 130f), 0f), ("home", new Vector3(-56f, .1f, 6f), 0f), ("aydos", new Vector3(150f, .1f, -10f), 120f)
            };
            foreach (var p in places)
            {
                Time.timeScale = 1f;
                QualitySettings.streamingMipmapsMemoryBudget = 1f;
                mode.FootController.TeleportTo(p.at, Quaternion.Euler(0f, p.yaw, 0f));
                yield return new WaitForSecondsRealtime(3f);
                string smallest = Levels();
                QualitySettings.streamingMipmapsMemoryBudget = budget;
                float began = Time.realtimeSinceStartup, settled = began; string last = smallest;
                while (Time.realtimeSinceStartup - began < 4f) { yield return null; string now = Levels(); if (now != last) { last = now; settled = Time.realtimeSinceStartup; } }

                Time.timeScale = 0f;
                yield return new WaitForSecondsRealtime(1f);
                Color32[][] pic = new Color32[6][];
                string streamed = Levels(); long loaded = Mb(Texture.currentTextureMemory), want = Mb(Texture.desiredTextureMemory);
                yield return Shot(pic, 0, p.name + "_streamed"); yield return new WaitForSecondsRealtime(.5f); yield return Shot(pic, 1, null);
                foreach (Texture2D t in tex) t.requestedMipmapLevel = 0;
                yield return new WaitForSecondsRealtime(2f);
                string all = Levels();
                yield return Shot(pic, 2, p.name + "_full"); yield return new WaitForSecondsRealtime(.5f); yield return Shot(pic, 3, null);
                foreach (Texture2D t in tex) t.ClearRequestedMipmapLevel();
                QualitySettings.streamingMipmapsMemoryBudget = 1f;
                yield return new WaitForSecondsRealtime(3f);
                string small = Levels();
                yield return Shot(pic, 4, p.name + "_small"); yield return new WaitForSecondsRealtime(.5f); yield return Shot(pic, 5, null);
                float sharp = Compare(pic[0], pic[1], pic[2], pic[3], out int soft, out int still), control = Compare(pic[4], pic[5], pic[2], pic[3], out int softSmall, out _);
                Say(soft <= still / 100 && sharp > .985f, $"{p.name}: streamed {sharp:P1} as sharp as full, {soft} of {still} still blocks softer; control, smallest: {control:P1}, {softSmall} softer; {streamed} / full {all} / small {small}; after a jump {smallest} -> {last} in {settled - began:0.0} s; loaded {loaded} want {want} MB");
                QualitySettings.streamingMipmapsMemoryBudget = budget;
            }

            // What it costs: the same standing view, on and off by turns
            Time.timeScale = 1f;
            float[] sum = new float[2]; int[] frames = new int[2];
            for (int round = 0; round < 8; round++)
            {
                int on = round % 2;
                QualitySettings.streamingMipmapsActive = on == 1;
                yield return new WaitForSecondsRealtime(2f);
                for (float t = 0f; t < 5f; t += Time.unscaledDeltaTime) { yield return null; sum[on] += Time.unscaledDeltaTime; frames[on]++; }
                if (round < 2) Debug.Log($"[PHONE] streaming {(on == 1 ? "on" : "off")}: loaded {Mb(Texture.currentTextureMemory)} MB, {Levels()}");
            }
            QualitySettings.streamingMipmapsActive = true;
            Debug.Log($"[PHONE] frame time: streaming off {sum[0] / frames[0] * 1000f:0.00} ms, on {sum[1] / frames[1] * 1000f:0.00} ms");
            result.Valid = bugs == 0;
            result.InvalidReason = bugs == 0 ? string.Empty : bugs + "_soft_places";
        }

        private static IEnumerator Shot(Color32[][] into, int slot, string file)
        {
            yield return new WaitForEndOfFrame();
            Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
            into[slot] = t.GetPixels32(); _wide = t.width;
            if (file != null) File.WriteAllBytes(Path.Combine(Application.persistentDataPath, "tex_" + file + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
        }

        /// <summary>Fine detail of the first pair against the second, and in how many blocks a tenth of it or more is gone; 40-pixel blocks that move between two like pictures are left out.</summary>
        private static float Compare(Color32[] a, Color32[] a2, Color32[] b, Color32[] b2, out int soft, out int still)
        {
            float D(Color32 p, Color32 q) => (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b)) / 3f;
            soft = 0; still = 0; double da = 0, db = 0;
            for (int by = 0; by < a.Length / _wide / Block; by++) for (int bx = 0; bx < _wide / Block; bx++)
            {
                float moved = 0f, ea = 0f, eb = 0f;
                for (int y = 0; y < Block; y++) for (int x = 1; x < Block; x++)
                {
                    int i = (by * Block + y) * _wide + bx * Block + x;
                    moved += D(a[i], a2[i]) + D(b[i], b2[i]);
                    ea += Mathf.Abs(a2[i].g - a2[i - 1].g); eb += Mathf.Abs(b[i].g - b[i - 1].g);
                }
                if (moved > Block * Block * .05f) continue;
                still++; da += ea; db += eb; if (ea < eb * .9f) soft++;
            }
            return db > 0 ? (float)(da / db) : 1f;
        }
    }
}
#endif
