#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Editor
{
    /// <summary>
    /// Mobile URP Shader Variant Stripper (IPreprocessShaders).
    /// Strips desktop-only and unused URP keywords on Android & iOS builds to cut shader memory,
    /// build size, and first-frame PSO compilation stutters while preserving all active lighting/fog/shadow paths.
    /// </summary>
    public sealed class GridroamShaderVariantStripper : IPreprocessShaders
    {
        public int callbackOrder => 100;

        // Compared by name: a ShaderKeyword built from a bare string is a global keyword, and testing it against a shader's
        // own keyword set removed every variant of URP Lit and Simple Lit, so those objects were invisible on phones.
        // FOG_EXP2 is the fog the game uses at run time and must stay.
        private static readonly HashSet<string> UnusedMobileKeywords = new HashSet<string>
        {
            "DEBUG_DISPLAY",
            "_DBUFFER_MRT1",
            "_DBUFFER_MRT2",
            "_DBUFFER_MRT3",
            "DYNAMICLIGHTMAP_ON",
            "LIGHTMAP_ON",
            "DIRLIGHTMAP_COMBINED",
            "LIGHTMAP_SHADOW_MIXING",
            "SHADOWS_SHADOWMASK",
            "_SCREEN_SPACE_OCCLUSION",
            "_WRITE_RENDERING_LAYERS",
            "_DETAIL_MULX2",
            "_DETAIL_SCALED",
            "_PARALLAXMAP",
            "_LIGHT_LAYERS",
            "_LIGHT_COOKIES",
            "PROBE_VOLUMES_L1",
            "PROBE_VOLUMES_L2",
            // Mobile_Renderer.asset uses Forward (RenderingMode=0) with per-pixel additional lights:
            "_CLUSTER_LIGHT_LOOP",
            "_ADDITIONAL_LIGHTS_VERTEX",
            // Dual-lobe clearcoat is skipped on mobile GPUs (single-lobe metallic/gloss is ~2x faster):
            "_CLEARCOAT",
            "_CLEARCOAT_ON",
            // 16-tap PCF high soft shadows hurt mobile fillrate; keep Low/Medium PCF:
            "_SHADOWS_SOFT_HIGH",
            // Post effects no volume of the game turns on.
            "_DISTORTION",
            "_FILM_GRAIN",
        };

        private const string FogKeyword = "FOG_EXP2";

        public static int TotalVariantsSeen { get; private set; }
        public static int TotalVariantsStripped { get; private set; }

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (data == null || data.Count == 0) return;

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            bool isMobileTarget = target == BuildTarget.Android || target == BuildTarget.iOS;
            if (!isMobileTarget) return;

            TotalVariantsSeen += data.Count;
            int before = data.Count;

            // A keyword that URP left on in every variant (the asset always uses it) says nothing about which one is unused.
            var counts = new Dictionary<string, int>();
            for (int i = 0; i < data.Count; i++)
                foreach (ShaderKeyword keyword in data[i].shaderKeywordSet.GetShaderKeywords())
                {
                    counts.TryGetValue(keyword.name, out int n);
                    counts[keyword.name] = n + 1;
                }

            // The scene, the weather and the water all keep exponential squared fog on, so variants without it are never drawn.
            bool splitByFog = counts.TryGetValue(FogKeyword, out int withFog) && withFog < before;

            var kept = new List<ShaderCompilerData>(data.Count);
            for (int i = 0; i < data.Count; i++)
            {
                bool strip = false, fog = false;
                foreach (ShaderKeyword keyword in data[i].shaderKeywordSet.GetShaderKeywords())
                {
                    if (keyword.name == FogKeyword) fog = true;
                    if (counts[keyword.name] == before) continue;
                    if (!UnusedMobileKeywords.Contains(keyword.name)) continue;
                    strip = true;
                    break;
                }

                if (!strip && (fog || !splitByFog)) kept.Add(data[i]);
            }

            if (before >= 32)
            {
                var parts = new List<string>();
                foreach (KeyValuePair<string, int> c in counts) parts.Add($"{c.Key}={c.Value}");
                Debug.Log($"[ShaderVariantStripper] {shader.name} / {snippet.passName} {snippet.shaderType}: {before} -> {kept.Count} | {string.Join(" ", parts)}");
            }

            if (kept.Count == 0)
            {
                Debug.LogWarning($"[ShaderVariantStripper] kept all {before} variants of {shader.name} / {snippet.passName}: stripping would leave none");
                return;
            }

            if (kept.Count < before)
            {
                data.Clear();
                for (int i = 0; i < kept.Count; i++) data.Add(kept[i]);
            }

            TotalVariantsStripped += (before - data.Count);
        }
    }
}
#endif
