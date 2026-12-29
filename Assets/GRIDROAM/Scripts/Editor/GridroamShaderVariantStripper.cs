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

        private static readonly ShaderKeyword[] UnusedMobileKeywords =
        {
            new ShaderKeyword("DEBUG_DISPLAY"),
            new ShaderKeyword("_DBUFFER_MRT1"),
            new ShaderKeyword("_DBUFFER_MRT2"),
            new ShaderKeyword("_DBUFFER_MRT3"),
            new ShaderKeyword("DYNAMICLIGHTMAP_ON"),
            new ShaderKeyword("LIGHTMAP_ON"),
            new ShaderKeyword("DIRLIGHTMAP_COMBINED"),
            new ShaderKeyword("LIGHTMAP_SHADOW_MIXING"),
            new ShaderKeyword("SHADOWS_SHADOWMASK"),
            new ShaderKeyword("_SCREEN_SPACE_OCCLUSION"),
            new ShaderKeyword("_WRITE_RENDERING_LAYERS"),
            new ShaderKeyword("_DETAIL_MULX2"),
            new ShaderKeyword("_DETAIL_SCALED"),
            new ShaderKeyword("_PARALLAXMAP"),
            new ShaderKeyword("FOG_EXP"),
            new ShaderKeyword("FOG_EXP2"),
            new ShaderKeyword("_LIGHT_LAYERS"),
            new ShaderKeyword("_LIGHT_COOKIES"),
            new ShaderKeyword("PROBE_VOLUMES_L1"),
            new ShaderKeyword("PROBE_VOLUMES_L2"),
            // Mobile_Renderer.asset uses Forward (RenderingMode=0) with per-pixel additional lights:
            new ShaderKeyword("_CLUSTER_LIGHT_LOOP"),
            new ShaderKeyword("_ADDITIONAL_LIGHTS_VERTEX"),
            // Dual-lobe clearcoat is skipped on mobile GPUs (single-lobe metallic/gloss is ~2x faster):
            new ShaderKeyword("_CLEARCOAT"),
            new ShaderKeyword("_CLEARCOAT_ON"),
            // 16-tap PCF high soft shadows hurt mobile fillrate; keep Low/Medium PCF:
            new ShaderKeyword("_SHADOWS_SOFT_HIGH"),
        };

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

            for (int i = data.Count - 1; i >= 0; i--)
            {
                ShaderKeywordSet ks = data[i].shaderKeywordSet;
                bool strip = false;

                for (int k = 0; k < UnusedMobileKeywords.Length; k++)
                {
                    if (ks.IsEnabled(UnusedMobileKeywords[k]))
                    {
                        strip = true;
                        break;
                    }
                }

                if (strip)
                {
                    data.RemoveAt(i);
                }
            }

            TotalVariantsStripped += (before - data.Count);
        }
    }
}
#endif
