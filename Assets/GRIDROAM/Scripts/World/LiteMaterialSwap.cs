using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.Player;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// The builders create their opaque materials with URP Lit, the most expensive shader in the game. Once the world stands,
    /// this moves the plain ones (no transparency, no extra maps) to GRIDROAM/MobilePBR with the same colour, texture and gloss.
    /// Materials made at runtime change in place, so code that holds one keeps working. Materials that are project assets are
    /// copied first, since changing those would alter the asset itself.
    /// Resources/LiteLit holds one material per keyword combination, so that builds include those shader variants.
    /// </summary>
    public sealed class LiteMaterialSwap : MonoBehaviour
    {
        private const string HeavyShader = "Universal Render Pipeline/Lit";
        private const string LiteShader = "GRIDROAM/MobilePBR";
        private static readonly float[] PassTimes = { 7f, 14f, 30f };
        private static readonly string[] UnsupportedMaps = { "_MetallicGlossMap", "_SpecGlossMap", "_OcclusionMap", "_EmissionMap", "_ParallaxMap", "_DetailAlbedoMap", "_DetailNormalMap" };

        private readonly Dictionary<Material, Material> _copies = new Dictionary<Material, Material>();
        private readonly HashSet<Material> _seen = new HashSet<Material>();
        private readonly List<Material> _shared = new List<Material>();
        private Shader _lite;
#if UNITY_EDITOR
        /// <summary>How many materials used each keyword combination: Resources/LiteLit needs one material for every entry.</summary>
        public static readonly Dictionary<string, int> Combos = new Dictionary<string, int>();
#endif
        private int _inPlace, _copied, _kept;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
#if OURWORLD_PERF || UNITY_EDITOR
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-noLiteSwap") >= 0) return;
#endif
            new GameObject("OurWorld_LiteMaterialSwap").AddComponent<LiteMaterialSwap>();
        }

        private IEnumerator Start()
        {
            _lite = Shader.Find(LiteShader);
            if (_lite == null) { Destroy(gameObject); yield break; }

            float waited = 0f;
            foreach (float at in PassTimes)
            {
                yield return new WaitForSecondsRealtime(at - waited);
                waited = at;
                // Characters keep their own materials: CharacterLook looks for them by shader name
                var skinned = new HashSet<Material>();
                foreach (SkinnedMeshRenderer s in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include))
                {
                    s.GetSharedMaterials(_shared);
                    foreach (Material m in _shared) if (m != null) skinned.Add(m);
                }
                MeshRenderer[] all = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null) Swap(all[i], skinned);
                    if (i % 1200 == 1199) yield return null;
                }
            }
            Debug.Log($"[LiteMaterialSwap] changed in place {_inPlace}, copied {_copied}, kept on URP Lit {_kept}");
#if UNITY_EDITOR
            foreach (KeyValuePair<string, int> c in Combos) Debug.Log($"[LiteMaterialSwap] combination '{c.Key}': {c.Value}");
#endif
            Destroy(gameObject);
        }

        private void Swap(MeshRenderer r, HashSet<Material> skinned)
        {
            r.GetSharedMaterials(_shared);
            bool replaced = false;
            for (int i = 0; i < _shared.Count; i++)
            {
                Material m = _shared[i];
                if (m == null) continue;
                if (_copies.TryGetValue(m, out Material copy))
                {
                    _shared[i] = copy;
                    replaced = true;
                    continue;
                }
                if (!_seen.Add(m) || m.shader == null || m.shader.name != HeavyShader) continue;
                if (skinned.Contains(m) || !CanUseLite(m)) { _kept++; continue; }

                // Objects made at runtime have negative ids, loaded assets positive ones
                if (m.GetInstanceID() < 0) { ToLite(m, _lite); _inPlace++; continue; }
                copy = new Material(m) { name = m.name };
                ToLite(copy, _lite);
                _copies[m] = copy;
                _copied++;
                _shared[i] = copy;
                replaced = true;
            }
            if (replaced) r.SetSharedMaterials(_shared);
        }

        /// <summary>Opaque or cut-out, and without any map that the light shader cannot show.</summary>
        public static bool CanUseLite(Material m)
        {
            if (m.renderQueue > 2500 || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_SPECULAR_SETUP")) return false;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return false;
            foreach (string map in UnsupportedMaps) if (m.HasProperty(map) && m.GetTexture(map) != null) return false;
            return true;
        }

        public static void ToLite(Material m, Shader lite)
        {
            Texture baseMap = m.GetTexture("_BaseMap"), bump = m.GetTexture("_BumpMap");
            Vector2 scale = m.GetTextureScale("_BaseMap"), offset = m.GetTextureOffset("_BaseMap");
            Color color = m.GetColor("_BaseColor"), emission = m.GetColor("_EmissionColor");
            float bumpScale = m.GetFloat("_BumpScale"), metallic = m.GetFloat("_Metallic"), smooth = m.GetFloat("_Smoothness");
            float cutoff = m.GetFloat("_Cutoff"), cull = m.GetFloat("_Cull");
            bool clip = m.IsKeywordEnabled("_ALPHATEST_ON"), glow = m.IsKeywordEnabled("_EMISSION");
#if UNITY_EDITOR
            string combo = (glow ? "Emission " : "") + (bump != null && m.IsKeywordEnabled("_NORMALMAP") ? "Normal " : "") + (clip ? "Cutout" : "");
            Combos.TryGetValue(combo, out int used);
            Combos[combo] = used + 1;
#endif
            bool normal = bump != null && m.IsKeywordEnabled("_NORMALMAP"), instancing = m.enableInstancing;
            int queue = m.renderQueue;

            m.shader = lite;
            m.SetTexture("_BaseMap", baseMap);
            m.SetTextureScale("_BaseMap", scale);
            m.SetTextureOffset("_BaseMap", offset);
            m.SetTexture("_BumpMap", bump);
            m.SetColor("_BaseColor", color);
            m.SetColor("_EmissionColor", emission);
            m.SetFloat("_BumpScale", bumpScale);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Cutoff", cutoff);
            m.SetFloat("_Cull", cull);
            m.SetFloat("_EmissionNightBoost", 1f);
            Set(m, "_ALPHATEST_ON", clip);
            Set(m, "_EMISSION_ON", glow); // the light shader has its own name for it
            Set(m, "_NORMALMAP", normal);
            m.DisableKeyword("_WEATHERING_ON");
            m.DisableKeyword("_CLEARCOAT_ON");
            m.DisableKeyword("_MASKMAP");
            m.enableInstancing = instancing;
            m.renderQueue = queue;
        }

        private static void Set(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
        }
    }
}
