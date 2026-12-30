using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OurWorld.World
{
    /// <summary>
    /// Centralized runtime cache for immutable shared Material variants.
    /// Replaces per-renderer MaterialPropertyBlock overrides (which break URP SRP Batcher)
    /// with cached shared variants for immutable source materials.
    /// Never mutate a material returned by this cache.
    /// </summary>
    public static class RuntimeMaterialCache
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int PearlId = Shader.PropertyToID("_Pearl");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        public const int MaxVariantEntries = 512;

        private const float SmoothMetalSteps = 20f; // 0.05 step prevents unbounded smooth/metallic cache growth
        private const float HdrEmissionSteps = 4f;  // 0.25 step for HDR bloom/night/brake transitions (125x smaller 3D key space)
        private const int MaxHdrQuant = 64;         // covers 0..16 HDR intensity
        private const int MaxAlphaSteps = 16;

        private struct VariantKey : IEquatable<VariantKey>
        {
            public int SourceId;
            // bit 0: hasBase, bit 1: hasEmiss, bit 2: enableEmissKw, bit 3: hasSmooth,
            // bit 4: hasMetal, bit 5: sourceClearcoat, bit 6: sourceHasPearl
            public byte Flags;
            public uint BaseRgba;
            public short EmR;
            public short EmG;
            public short EmB;
            public short SmoothQ;
            public short MetalQ;
            public short PearlQ;

            public bool Equals(VariantKey o) =>
                SourceId == o.SourceId &&
                Flags == o.Flags &&
                BaseRgba == o.BaseRgba &&
                EmR == o.EmR &&
                EmG == o.EmG &&
                EmB == o.EmB &&
                SmoothQ == o.SmoothQ &&
                MetalQ == o.MetalQ &&
                PearlQ == o.PearlQ;

            public override bool Equals(object obj) => obj is VariantKey o && Equals(o);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = SourceId;
                    h = (h * 397) ^ Flags;
                    h = (h * 397) ^ (int)BaseRgba;
                    h = (h * 397) ^ (EmR ^ (EmG << 10) ^ (EmB << 20));
                    h = (h * 397) ^ (SmoothQ | (MetalQ << 10) | (PearlQ << 20));
                    return h;
                }
            }
        }

        private static readonly Dictionary<VariantKey, Material> VariantCache = new Dictionary<VariantKey, Material>(256);
        private static readonly HashSet<int> OwnedInstanceIds = new HashSet<int>();

        private static Shader _litShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
            VariantCache.Clear();
            OwnedInstanceIds.Clear();
            _litShader = null;
        }

        private static void HandleSceneUnloaded(Scene _)
        {
            ClearAndDestroyAll();
        }

        private static void ClearAndDestroyAll()
        {
            foreach (KeyValuePair<VariantKey, Material> kv in VariantCache)
            {
                if (kv.Value != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(kv.Value);
                    else UnityEngine.Object.DestroyImmediate(kv.Value);
                }
            }
            VariantCache.Clear();
            OwnedInstanceIds.Clear();
        }

#if UNITY_EDITOR
        public static void ClearCacheForTests()
        {
            ClearAndDestroyAll();
        }
#endif

        public static Shader DefaultLitShader
        {
            get
            {
                if (_litShader == null)
                {
                    _litShader = Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                        ?? Shader.Find("Standard");
                }
                return _litShader;
            }
        }

        public static bool IsCached(Material mat) => mat != null && OwnedInstanceIds.Contains(mat.GetInstanceID());
        public static int VariantCount => VariantCache.Count;

        public static Material GetEmissiveVariant(
            Material source,
            Color emissionColor,
            bool overrideBaseColor = false,
            Color baseColor = default,
            bool enableEmissionKeyword = true)
        {
            if (source == null) return null;

            byte flags = (byte)(2 | ReadSourceExtraFlags(source)); // bit 1: hasEmiss
            if (overrideBaseColor) flags |= 1;
            if (enableEmissionKeyword) flags |= 4;

            // Always fingerprint source's current base color, smoothness, metallic and pearl so a source
            // material mutated later (vehicle repaint, tuning, house paint) never returns a stale-colored variant.
            uint effectiveRgba = overrideBaseColor ? PackRgba((Color32)baseColor) : ReadBaseRgba(source);
            VariantKey key = new VariantKey
            {
                SourceId = source.GetInstanceID(),
                Flags = flags,
                BaseRgba = effectiveRgba,
                EmR = QuantHdr(emissionColor.r),
                EmG = QuantHdr(emissionColor.g),
                EmB = QuantHdr(emissionColor.b),
                SmoothQ = ReadSmoothQ(source),
                MetalQ = ReadMetalQ(source),
                PearlQ = ReadPearlQ(source)
            };

            if (VariantCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            if (VariantCache.Count >= MaxVariantEntries)
            {
                PruneDestroyed(VariantCache);
                if (VariantCache.Count >= MaxVariantEntries)
                {
                    Material nearest = FindClosestVariant(key, source);
                    if (nearest != null) return nearest;
                }
            }

            Material v = new Material(source)
            {
                name = source.name + "_EmissVar",
                enableInstancing = true
            };
            if (enableEmissionKeyword)
            {
                v.EnableKeyword("_EMISSION"); v.EnableKeyword("_EMISSION_ON");
            }
            else
            {
                v.DisableKeyword("_EMISSION"); v.DisableKeyword("_EMISSION_ON");
            }
            if (v.HasProperty(EmissionColorId))
            {
                v.SetColor(EmissionColorId, emissionColor);
            }
            if (overrideBaseColor)
            {
                if (v.HasProperty(BaseColorId)) v.SetColor(BaseColorId, baseColor);
                if (v.HasProperty(ColorId)) v.SetColor(ColorId, baseColor);
            }

            VariantCache[key] = v;
            OwnedInstanceIds.Add(v.GetInstanceID());
            return v;
        }

        public static Material GetTintedVariant(
            Material source,
            Color baseColor,
            float? smoothness = null,
            float? metallic = null)
        {
            if (source == null) return null;

            byte flags = (byte)(1 | ReadSourceExtraFlags(source)); // bit 0: hasBase
            if (smoothness.HasValue) flags |= 8;
            if (metallic.HasValue) flags |= 16;
            ReadSourceEmission(source, out short emR, out short emG, out short emB, out bool emKw);
            if (emKw) flags |= 4;

            VariantKey key = new VariantKey
            {
                SourceId = source.GetInstanceID(),
                Flags = flags,
                BaseRgba = PackRgba((Color32)baseColor),
                EmR = emR,
                EmG = emG,
                EmB = emB,
                SmoothQ = smoothness.HasValue ? Quant01(smoothness.Value, SmoothMetalSteps) : ReadSmoothQ(source),
                MetalQ = metallic.HasValue ? Quant01(metallic.Value, SmoothMetalSteps) : ReadMetalQ(source),
                PearlQ = ReadPearlQ(source)
            };

            if (VariantCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            if (VariantCache.Count >= MaxVariantEntries)
            {
                PruneDestroyed(VariantCache);
                if (VariantCache.Count >= MaxVariantEntries)
                {
                    Material nearest = FindClosestVariant(key, source);
                    if (nearest != null) return nearest;
                }
            }

            Material v = new Material(source)
            {
                name = source.name + "_TintVar",
                enableInstancing = true
            };
            if (v.HasProperty(BaseColorId)) v.SetColor(BaseColorId, baseColor);
            if (v.HasProperty(ColorId)) v.SetColor(ColorId, baseColor);
            if (smoothness.HasValue && v.HasProperty(SmoothnessId)) v.SetFloat(SmoothnessId, smoothness.Value);
            if (metallic.HasValue && v.HasProperty(MetallicId)) v.SetFloat(MetallicId, metallic.Value);

            VariantCache[key] = v;
            OwnedInstanceIds.Add(v.GetInstanceID());
            return v;
        }

        public static Material GetSmoothnessVariant(Material source, float smoothness)
        {
            if (source == null) return null;

            short targetSmoothQ = Quant01(smoothness, SmoothMetalSteps);
            if (IsCached(source) && ReadSmoothQ(source) == targetSmoothQ)
            {
                return source;
            }

            byte flags = (byte)(8 | ReadSourceExtraFlags(source));
            ReadSourceEmission(source, out short emR, out short emG, out short emB, out bool emKw);
            if (emKw) flags |= 4;

            // Include source's live base color, metallic, pearl, clearcoat and emission so repainted
            // vehicle/building materials never return a cached variant with the pre-repaint color.
            VariantKey key = new VariantKey
            {
                SourceId = source.GetInstanceID(),
                Flags = flags,
                BaseRgba = ReadBaseRgba(source),
                EmR = emR,
                EmG = emG,
                EmB = emB,
                SmoothQ = targetSmoothQ,
                MetalQ = ReadMetalQ(source),
                PearlQ = ReadPearlQ(source)
            };

            if (VariantCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            if (VariantCache.Count >= MaxVariantEntries)
            {
                PruneDestroyed(VariantCache);
                if (VariantCache.Count >= MaxVariantEntries)
                {
                    Material nearest = FindClosestVariant(key, source);
                    if (nearest != null) return nearest;
                }
            }

            Material v = new Material(source)
            {
                name = source.name + "_SmoothVar",
                enableInstancing = true
            };
            if (v.HasProperty(SmoothnessId)) v.SetFloat(SmoothnessId, smoothness);

            VariantCache[key] = v;
            OwnedInstanceIds.Add(v.GetInstanceID());
            return v;
        }

        public static Material GetAlphaVariant(Material source, Color color, int alphaSteps = 16)
        {
            if (source == null) return null;
            int steps = Mathf.Clamp(alphaSteps, 2, MaxAlphaSteps);
            float qAlpha = Mathf.Round(Mathf.Clamp01(color.a) * steps) / steps;
            Color qCol = new Color(color.r, color.g, color.b, qAlpha);
            return GetTintedVariant(source, qCol);
        }

        private static byte ReadSourceExtraFlags(Material source)
        {
            byte f = 0;
            if (source.IsKeywordEnabled("_CLEARCOAT")) f |= 32;
            if (source.HasProperty(PearlId)) f |= 64;
            return f;
        }

        private static uint ReadBaseRgba(Material source)
        {
            if (source.HasProperty(BaseColorId)) return PackRgba((Color32)source.GetColor(BaseColorId));
            if (source.HasProperty(ColorId)) return PackRgba((Color32)source.GetColor(ColorId));
            return 0u;
        }

        private static short ReadSmoothQ(Material source) =>
            source.HasProperty(SmoothnessId) ? Quant01(source.GetFloat(SmoothnessId), SmoothMetalSteps) : (short)0;

        private static short ReadMetalQ(Material source) =>
            source.HasProperty(MetallicId) ? Quant01(source.GetFloat(MetallicId), SmoothMetalSteps) : (short)0;

        private static short ReadPearlQ(Material source) =>
            source.HasProperty(PearlId) ? Quant01(source.GetFloat(PearlId), SmoothMetalSteps) : (short)0;

        /// <summary>URP Lit calls its glow keyword _EMISSION, GRIDROAM/MobilePBR calls it _EMISSION_ON.</summary>
        public static bool Glows(Material m) => m.IsKeywordEnabled("_EMISSION") || m.IsKeywordEnabled("_EMISSION_ON");

        private static void ReadSourceEmission(Material source, out short r, out short g, out short b, out bool keywordEnabled)
        {
            keywordEnabled = Glows(source);
            if (source.HasProperty(EmissionColorId))
            {
                Color em = source.GetColor(EmissionColorId);
                r = QuantHdr(em.r);
                g = QuantHdr(em.g);
                b = QuantHdr(em.b);
            }
            else
            {
                r = g = b = 0;
            }
        }

        private static void PruneDestroyed<TKey>(Dictionary<TKey, Material> cache)
        {
            List<TKey> dead = null;
            foreach (KeyValuePair<TKey, Material> kv in cache)
            {
                if (kv.Value == null)
                {
                    dead ??= new List<TKey>(16);
                    dead.Add(kv.Key);
                }
            }
            if (dead == null) return;
            for (int i = 0; i < dead.Count; i++)
            {
                cache.Remove(dead[i]);
            }
        }

        private static Material FindClosestVariant(VariantKey target, Material fallback)
        {
            Material best = null;
            long bestScore = long.MaxValue;
            foreach (KeyValuePair<VariantKey, Material> kv in VariantCache)
            {
                if (kv.Value == null) continue;
                VariantKey k = kv.Key;
                if (k.SourceId != target.SourceId) continue;
                long score = RgbaDistanceSq(k.BaseRgba, target.BaseRgba) * 4L
                           + (long)(k.EmR - target.EmR) * (k.EmR - target.EmR) * 64L
                           + (long)(k.EmG - target.EmG) * (k.EmG - target.EmG) * 64L
                           + (long)(k.EmB - target.EmB) * (k.EmB - target.EmB) * 64L
                           + (long)(k.SmoothQ - target.SmoothQ) * (k.SmoothQ - target.SmoothQ) * 16L
                           + (long)(k.MetalQ - target.MetalQ) * (k.MetalQ - target.MetalQ) * 16L
                           + (long)(k.PearlQ - target.PearlQ) * (k.PearlQ - target.PearlQ) * 16L
                           + (k.Flags != target.Flags ? 1024L : 0L);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = kv.Value;
                }
            }
            return best != null ? best : fallback;
        }

        private static long RgbaDistanceSq(uint a, uint b)
        {
            int dr = (int)((a >> 24) & 0xFF) - (int)((b >> 24) & 0xFF);
            int dg = (int)((a >> 16) & 0xFF) - (int)((b >> 16) & 0xFF);
            int db = (int)((a >> 8) & 0xFF) - (int)((b >> 8) & 0xFF);
            int da = (int)(a & 0xFF) - (int)(b & 0xFF);
            return (long)dr * dr + (long)dg * dg + (long)db * db + (long)da * da;
        }

        private static uint PackRgba(Color32 c) => ((uint)c.r << 24) | ((uint)c.g << 16) | ((uint)c.b << 8) | c.a;
        private static short Quant01(float v, float scale) => (short)Mathf.Clamp(Mathf.RoundToInt(v * scale), short.MinValue, short.MaxValue);
        private static short QuantHdr(float v) => (short)Mathf.Clamp(Mathf.RoundToInt(v * HdrEmissionSteps), 0, MaxHdrQuant);
    }
}
