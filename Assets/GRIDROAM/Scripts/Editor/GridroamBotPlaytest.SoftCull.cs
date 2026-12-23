#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;

namespace OurWorld.EditorTools
{
    /// <summary>"softcull" mode: crosses the map and fails when scenery is switched on or off while it should still be on screen.</summary>
    public static partial class GridroamBotPlaytest
    {
        private static IEnumerator Play_softcull()
        {
            yield return FishBoot();
            yield return 14f;
            Camera cam = Camera.main;
            Note("far clip after boot " + cam.farClipPlane);
            GraphicsProfileManager.Instance.ApplyTier(GraphicsTier.Low, false); QualitySettings.lodBias = .55f;
            Expect(cam.farClipPlane >= 1800f, "Low tier cuts the view at " + cam.farClipPlane + " m");
            yield return 2f;
            LODGroup[] groups = Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include);
            Note($"lod groups {groups.Length}, hard switching: " + string.Join(", ", groups.Where(g => g.fadeMode == LODFadeMode.None).GroupBy(g => g.name).OrderByDescending(g => g.Count()).Take(12).Select(g => g.Key + " x" + g.Count())));
            SoftCull[] roots = Object.FindObjectsByType<SoftCull>(FindObjectsInactive.Include);
            Note("roots " + roots.Length + ", shaders without fade: " + string.Join(", ", roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)).Where(r => r is MeshRenderer or SkinnedMeshRenderer).SelectMany(r => r.sharedMaterials).Where(m => m && !m.shader.keywordSpace.keywordNames.Contains("LOD_FADE_CROSSFADE")).GroupBy(m => m.shader.name).Select(g => g.Key + " x" + g.Count())));

            var on = roots.ToDictionary(r => r, r => r.gameObject.activeInHierarchy);
            int flips = 0, hard = 0;
            foreach (float z in System.Environment.GetEnvironmentVariable("SOFT_ROW") is string row ? new[] { float.Parse(row) } : new[] { 0f, 180f })
                for (float x = -330f; x <= 330f; x += 22f)
                {
                    Mode.FootController.TeleportTo(new Vector3(x, 1f, z), Quaternion.Euler(0f, 90f, 0f));
                    yield return x < -329f ? 2f : .8f; // the first step of a row is a jump across the map
                    foreach (SoftCull r in roots)
                    {
                        if (!r || on[r] == r.gameObject.activeInHierarchy) continue;
                        on[r] = !on[r]; if (x < -329f) continue; flips++;
                        foreach (LODGroup g in r.GetComponentsInChildren<LODGroup>(true))
                        {
                            LOD[] l = g.GetLODs(); Vector3 s = g.transform.lossyScale; float size = g.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                            if (l.Length == 0 || !l.Any(q => q.renderers.Any(e => e && e.enabled))) continue;
                            float d = Vector3.Distance(g.transform.TransformPoint(g.localReferencePoint), Mode.FootController.transform.position) + (on[r] ? 22f : 0f); // it became due within the last step
                            float h = size * QualitySettings.lodBias / (1.1547f * d);
                            if (h > l[l.Length - 1].screenRelativeTransitionHeight * 1.02f) { hard++; if (hard < 12) Note($"hard switch {(on[r] ? "on" : "off")} {r.name}/{g.name} at {d:0} m, part {g.transform.position:0} root {r.transform.position:0} me {Mode.FootController.transform.position:0} {l[l.Length - 1].renderers.FirstOrDefault(e => e)?.name} {r.Describe()} h {h:0.000} limit {l[l.Length - 1].screenRelativeTransitionHeight:0.000} size {size:0} bias {QualitySettings.lodBias}"); }
                        }
                    }
                }
            Note($"switches {flips}, visible ones {hard}");
            Expect(hard == 0, hard + " parts are switched while visible");

            foreach (Vector3 at in new[] { new Vector3(0, .6f, 0), new Vector3(180, .6f, 185), new Vector3(-176, .6f, -160) })
            {
                Mode.FootController.TeleportTo(at, Quaternion.Euler(0f, 270f, 0f)); yield return 2f;
                foreach (float far in new[] { 170f, GraphicsProfileManager.WorldFarClip })
                {
                    cam.farClipPlane = far; Object.DestroyImmediate(InsideTile(at + Vector3.up * 2f, 270f)); yield return 0f;
                    List<MeshRenderer> vs = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude).Where(r => r.isVisible).ToList(); long tri = 0;
                    foreach (MeshRenderer r in vs) { Mesh m = r.TryGetComponent(out MeshFilter mf) ? mf.sharedMesh : null; if (m && !r.isPartOfStaticBatch) for (int i = 0; i < m.subMeshCount; i++) tri += m.GetIndexCount(i) / 3; }
                    Note($"cost {at:0} far {far}: visible {vs.Count}, {tri / 1000}k triangles");
                }
            }
            // The plaza seen while walking up to it: one picture every 12 m.
            for (int i = 0; i < 6; i++)
            {
                Mode.FootController.TeleportTo(new Vector3(0f, 1f, 5f + i * 12f), Quaternion.identity); yield return 1f;
                FishShot("Soft_" + i, new Vector3(0f, 2.6f, 1f + i * 12f), new Vector3(0f, 2f, 136f));
            }
        }
    }
}
#endif
