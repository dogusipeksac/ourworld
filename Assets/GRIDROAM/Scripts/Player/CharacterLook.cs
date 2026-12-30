using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace OurWorld.Player
{
    /// <summary>
    /// Tells the character shader what each part of a person is (skin, cloth, leather, hair) and gives every citizen their own
    /// complexion, hair and clothes. The value lives on the renderer, so all people of one model still share one material.
    /// </summary>
    public static class CharacterLook
    {
        private const uint Skin = 1, Cloth = 2, Leather = 3, Hair = 4;

        private static readonly Color32[] Complexions =
        {
            C(0xE3B596), C(0xD9A883), C(0xCF9A74), C(0xE8BFA4), C(0xBF8A64), C(0xD2A07C), C(0xDFAD8C), C(0xC6906B)
        };
        private static readonly Color32[] Hairs =
        {
            C(0x17120F), C(0x241A14), C(0x35241A), C(0x4A3222), C(0x5E4028), C(0x1C1614), C(0x6E4E32), C(0x2C221D)
        };
        private static readonly Color32[] Greys = { C(0x8C8A86), C(0xA9A6A0), C(0x6B6865), C(0x55504C), C(0xB8B5AE) };
        private static readonly Color32[] Tops =
        {
            C(0x7A2E2A), C(0x2F4A63), C(0x3E5A46), C(0xC9C2B2), C(0x4A4A50), C(0x8A6A3E), C(0x5B3B55), C(0xB7683C),
            C(0x9AA7AF), C(0x27363F), C(0x6E7A52), C(0xD8D4CA), C(0xA88C96), C(0x3A6A70),
            C(0x8C4A38), C(0x4D6174), C(0xBCB2A0), C(0x57695E), C(0x6D343A), C(0xE2DDD2)
        };
        private static readonly Color32[] Jackets =
        {
            C(0x2A2D33), C(0x4A3A2C), C(0x3B4438), C(0x5C5348), C(0x26303F), C(0x6B6257), C(0x3D2A2C),
            C(0x7C664C), C(0x323D49), C(0x4E463F), C(0x8B7B67)
        };
        private static readonly Color32[] Trousers =
        {
            C(0x2B2E35), C(0x3A4A60), C(0x5A5245), C(0x44403B), C(0x6D6A62), C(0x25303C), C(0x4F5A68),
            C(0x7A7264), C(0x333B36), C(0x8E8576)
        };
        private static readonly Color32[] ChildTops =
        {
            C(0x3D78A8), C(0xC95B48), C(0xD49B3E), C(0x4A8C6F), C(0xB8627E), C(0x566996),
            C(0x7E9C58), C(0xCC7A44), C(0x4D8A94), C(0xD8CFC0), C(0x8A5D8A), C(0x4F6F52)
        };
        private static readonly Color32[] ChildAccents =
        {
            C(0x2D4B68), C(0xA64236), C(0xC28632), C(0x366B54), C(0x7A4462), C(0x4A586E),
            C(0xB35D38), C(0x3E6E74), C(0x695042), C(0x8D4A54)
        };
        private static readonly Color32[] ChildTrousers =
        {
            C(0x354B66), C(0x2E3848), C(0x5A5448), C(0x3F4F4A), C(0x4A5A72), C(0x665E52), C(0x3A3F4B)
        };

        private static Color32 C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private static uint Pack(uint part, Color32 c, float strength, bool onlyWarm = false) =>
            c.r | ((uint)c.g << 8) | ((uint)c.b << 16) | (part << 24) | ((uint)Mathf.RoundToInt(Mathf.Clamp01(strength) * 15f) << 27) | (onlyWarm ? 1u << 31 : 0u);

        private static void Set(Renderer r, uint value)
        {
            if (r is SkinnedMeshRenderer s) s.SetShaderUserValue(value);
            else if (r is MeshRenderer m) m.SetShaderUserValue(value);
        }

        private static bool Is(Renderer r, params string[] ends)
        {
            foreach (string e in ends) if (r.name.EndsWith(e, StringComparison.Ordinal)) return true;
            return false;
        }

        private static readonly Dictionary<Material, Material> PlayerMaterials = new Dictionary<Material, Material>();
        private static int _lastTopIdx = -1, _lastJacketIdx = -1, _lastTrouserIdx = -1, _lastHairIdx = -1;
        private static bool _lastUsedOwn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetMaterials()
        {
            PlayerMaterials.Clear();
            _lastTopIdx = _lastJacketIdx = _lastTrouserIdx = _lastHairIdx = -1;
            _lastUsedOwn = false;
        }

        /// <summary>The player's own model comes with plain Lit materials; the same textures get the skin, cloth and hair shading of everybody else.</summary>
        public static void WearPlayer(SkinnedMeshRenderer[] parts)
        {
            Shader shader = Resources.Load<Shader>("Characters/Character");
            if (shader == null || parts == null) return;
            foreach (SkinnedMeshRenderer p in parts)
            {
                Material old = p != null ? p.sharedMaterial : null;
                if (old == null || p.name == "Eyelashes" || !old.shader.name.EndsWith("/Lit", StringComparison.Ordinal)) continue;
                bool hair = p.name == "Hair";
                if (!PlayerMaterials.TryGetValue(old, out Material m) || m == null)
                {
                    m = new Material(shader) { name = old.name + "_Character", enableInstancing = true };
                    m.SetTexture("_BaseMap", old.GetTexture("_BaseMap"));
                    // Keep _BaseColor white on Characters/Character so per-renderer dye (SetShaderUserValue) is never suppressed!
                    m.SetColor("_BaseColor", Color.white);
                    if (hair)
                    {
                        m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Cull", 0f); m.SetFloat("_Cutoff", .42f); m.renderQueue = 2450;
                    }
                    else { m.SetTexture("_BumpMap", old.GetTexture("_BumpMap")); m.EnableKeyword("_NORMALMAP"); }
                    PlayerMaterials[old] = m;
                }
                p.sharedMaterial = m;
                Set(p, Pack(hair ? Hair : p.name == "Body" || p.name == "Eyes" ? Skin : p.name == "Shoes" ? Leather : Cloth, default, 0f));
            }
        }

        /// <summary>One garment in exactly this colour (uniforms).</summary>
        public static void Dye(Renderer garment, Color colour) => Set(garment, Pack(Cloth, colour, 1f));

        /// <summary>
        /// Applies a player wardrobe or barber colour onto a <c>GRIDROAM/Character</c> renderer using the shader's
        /// luminance-normalized dye channel so even pitch-black base textures (Remy Tops/Bottoms/Hair) take vivid,
        /// natural colours while preserving every fabric fold, seam, normal map and hair highlight.
        /// </summary>
        public static void DyePlayerPart(Renderer partRenderer, bool isHair, Color colour, float strength = 1f)
        {
            if (partRenderer == null) return;
            Material m = partRenderer.sharedMaterial;
            if (m != null && m.shader != null && m.shader.name == "GRIDROAM/Character" && m.HasProperty("_BaseColor"))
            {
                Color cur = m.GetColor("_BaseColor");
                if (Mathf.Abs(cur.r - 1f) + Mathf.Abs(cur.g - 1f) + Mathf.Abs(cur.b - 1f) > 0.02f)
                {
                    m.SetColor("_BaseColor", Color.white);
                }
            }
            Set(partRenderer, Pack(isHair ? Hair : Cloth, colour, strength));
        }

        /// <summary>The same name always gives the same person.</summary>
        public static int Seed(string name)
        {
            unchecked { int h = 17; foreach (char ch in name) h = h * 31 + ch; return h & 0x7fffffff; }
        }

        private static Color32 PickDistinct(Color32[] from, Random r, ref int lastIdx, bool deterministic)
        {
            int idx = r.Next(from.Length);
            if (!deterministic && from.Length > 1 && idx == lastIdx)
                idx = (idx + 1 + r.Next(from.Length - 1)) % from.Length;
            if (!deterministic) lastIdx = idx;
            return from[idx];
        }

        /// <param name="uniform">Work clothes: colour of the top. Null for free choice.</param>
        /// <param name="deterministic">True when an exact snapshot must match 1:1 (e.g., seated/evicted car occupant).</param>
        public static void Dress(Renderer[] parts, int seed, bool elder, Color? uniform, bool darkCoat = false, bool isChild = false, bool deterministic = false)
        {
            if (parts == null) return;
            var r = new Random(seed);
            Color32 Pick(Color32[] from) => from[r.Next(from.Length)];
            Color32 face = Pick(Complexions);
            Color32 hair = PickDistinct(elder && !isChild ? Greys : Hairs, r, ref _lastHairIdx, deterministic);
            Color32 top = PickDistinct(isChild ? ChildTops : Tops, r, ref _lastTopIdx, deterministic);
            Color32 accent = Pick(ChildAccents);
            Color32 jacket = PickDistinct(Jackets, r, ref _lastJacketIdx, deterministic);
            Color32 legs = PickDistinct(isChild ? ChildTrousers : Trousers, r, ref _lastTrouserIdx, deterministic);
            bool own = !isChild && r.NextDouble() < .16;         // some adults keep the outfit of the photograph
            if (!deterministic)
            {
                if (own && _lastUsedOwn) own = false;            // never two un-dyed photo outfits back-to-back
                _lastUsedOwn = own;
            }
            bool jeans = !isChild && r.NextDouble() < .45;
            foreach (Renderer p in parts)
            {
                if (p == null) continue;
                if (Is(p, "Hair", "Beard")) Set(p, Pack(Hair, hair, .85f));
                else if (Is(p, "Body")) Set(p, Pack(Skin, face, isChild ? .48f : .55f));
                else if (Is(p, "Shoes", "Heels", "Belt")) Set(p, Pack(Leather, default, 0f));
                else if (Is(p, "Pack", "Skirt", "Vest", "Satchel")) Set(p, Pack(Cloth, accent, .92f));
                else if (uniform.HasValue && Is(p, "Shirt", "Hoodie", "Suit", "Top")) Set(p, Pack(Cloth, uniform.Value, darkCoat ? 1f : .9f));
                else if (own) Set(p, Pack(Cloth, default, 0f));
                else if (Is(p, "Suit")) Set(p, Pack(Cloth, jacket, .9f));
                else if (Is(p, "Hoodie", "Top")) Set(p, Pack(Cloth, top, .9f));
                else if (Is(p, "Shirt")) Set(p, Pack(Cloth, top, .85f));
                else if (Is(p, "Cloth")) Set(p, Pack(Cloth, top, .9f, true));   // top and denim are one mesh: only the warm top changes
                else if (Is(p, "Pants") && !jeans) Set(p, Pack(Cloth, legs, .85f));
                else Set(p, Pack(Cloth, default, 0f));
            }
        }
    }
}
