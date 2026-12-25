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

        private static readonly Color32[] Complexions = { C(0xE3B596), C(0xD9A883), C(0xCF9A74), C(0xE8BFA4), C(0xBF8A64), C(0xD2A07C) };
        private static readonly Color32[] Hairs = { C(0x17120F), C(0x241A14), C(0x35241A), C(0x4A3222), C(0x5E4028), C(0x1C1614) };
        private static readonly Color32[] Greys = { C(0x8C8A86), C(0xA9A6A0), C(0x6B6865), C(0x55504C) };
        private static readonly Color32[] Tops =
        {
            C(0x7A2E2A), C(0x2F4A63), C(0x3E5A46), C(0xC9C2B2), C(0x4A4A50), C(0x8A6A3E), C(0x5B3B55), C(0xB7683C),
            C(0x9AA7AF), C(0x27363F), C(0x6E7A52), C(0xD8D4CA), C(0xA88C96), C(0x3A6A70)
        };
        private static readonly Color32[] Jackets = { C(0x2A2D33), C(0x4A3A2C), C(0x3B4438), C(0x5C5348), C(0x26303F), C(0x6B6257), C(0x3D2A2C) };
        private static readonly Color32[] Trousers = { C(0x2B2E35), C(0x3A4A60), C(0x5A5245), C(0x44403B), C(0x6D6A62), C(0x25303C), C(0x4F5A68) };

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetMaterials() => PlayerMaterials.Clear();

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
                    m.SetColor("_BaseColor", old.GetColor("_BaseColor"));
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

        /// <summary>The same name always gives the same person.</summary>
        public static int Seed(string name)
        {
            unchecked { int h = 17; foreach (char ch in name) h = h * 31 + ch; return h & 0x7fffffff; }
        }

        /// <param name="uniform">Work clothes: colour of the top. Null for free choice.</param>
        public static void Dress(Renderer[] parts, int seed, bool elder, Color? uniform, bool darkCoat = false)
        {
            if (parts == null) return;
            var r = new Random(seed);
            Color32 Pick(Color32[] from) => from[r.Next(from.Length)];
            Color32 face = Pick(Complexions), hair = Pick(elder ? Greys : Hairs), top = Pick(Tops), jacket = Pick(Jackets), legs = Pick(Trousers);
            bool own = r.NextDouble() < .16;         // some keep the outfit of the photograph
            bool jeans = r.NextDouble() < .45;
            foreach (Renderer p in parts)
            {
                if (p == null) continue;
                if (Is(p, "Hair", "Beard")) Set(p, Pack(Hair, hair, .85f));
                else if (Is(p, "Body")) Set(p, Pack(Skin, face, .55f));
                else if (Is(p, "Shoes", "Heels", "Belt")) Set(p, Pack(Leather, default, 0f));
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
