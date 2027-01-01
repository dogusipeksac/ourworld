using System;
using UnityEngine;

namespace OurWorld.Player
{
    public enum CharacterArchetype
    {
        CasualMale = 0,
        CasualFemale = 1,
        Worker = 2,
        Child = 3,
        BossKuzgun = 4,
        ElderMale = 5,
        ElderFemale = 6,
        SportyYouth = 7,
        Shopkeeper = 8
    }

    /// <summary>
    /// Unified runtime character factory backed by Mixamo Humanoid NPC rigs (Resources/OurWorldCharacters/Mixamo/).
    /// Builds a lightweight 14-pivot ProceduralHumanoid skeleton (zero legacy Blender character FBX meshes)
    /// and mounts the archetype-matched Mixamo skin via MixamoNpcSkin.
    /// </summary>
    public static class RealisticCharacterFactory
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        // Authentic diverse Istanbul skin & hair palettes
        public static readonly Color[] DiverseSkinPalette =
        {
            new Color(0.92f, 0.76f, 0.64f), // Fair warm
            new Color(0.87f, 0.69f, 0.56f), // Warm Mediterranean
            new Color(0.82f, 0.63f, 0.49f), // Sunlit olive
            new Color(0.75f, 0.56f, 0.42f), // Tanned Anatolian
            new Color(0.68f, 0.49f, 0.36f)  // Deep bronze
        };

        public static readonly Color[] DiverseHairPalette =
        {
            new Color(0.09f, 0.08f, 0.07f), // Jet black
            new Color(0.16f, 0.11f, 0.08f), // Dark espresso
            new Color(0.28f, 0.17f, 0.10f), // Chestnut brown
            new Color(0.44f, 0.28f, 0.15f), // Warm hazelnut
            new Color(0.62f, 0.48f, 0.28f)  // Honey blonde
        };

        public static readonly Color SilverElderHair = new Color(0.82f, 0.84f, 0.87f);

        private static Material CreateSimpleFallbackMaterial(string name, Color color, float smoothness = 0.25f)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(lit) { name = name };
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, color);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            return mat;
        }

        /// <summary>
        /// Builds a lightweight 14-pivot ProceduralHumanoid skeleton and mounts a Mixamo Humanoid skin
        /// matching <paramref name="archetype"/>. Falls back cleanly to <paramref name="fallbackTemplate"/>
        /// or a simple primitive humanoid only if Mixamo skins are disabled or unavailable.
        /// </summary>
        public static ProceduralHumanoid BuildCharacter(
            Transform parent,
            CharacterArchetype archetype,
            ProceduralHumanoid fallbackTemplate,
            Color shirtColor,
            Color pantsColor,
            Color hairColor,
            Color skinColor,
            float height = 1.78f,
            bool leatherCoat = false,
            bool goldAccents = false,
            Color? backpackOrBeltColor = null,
            string displayNameHint = null)
        {
            bool narrowFrame = archetype == CharacterArchetype.CasualFemale
                            || archetype == CharacterArchetype.Child
                            || archetype == CharacterArchetype.ElderFemale;
            float shldrX = narrowFrame ? 0.174f : (archetype == CharacterArchetype.BossKuzgun ? 0.212f : 0.200f);
            float hipX = narrowFrame ? 0.102f : 0.106f;

            if (MixamoNpcSkin.Enabled)
            {
                ProceduralHumanoid mixHum = ProceduralHumanoid.BuildWithCustomParts(
                    parent,
                    mountPart: null,
                    height: height,
                    shoulderX: shldrX,
                    hipX: hipX,
                    shoulderY: 0.382f);
                if (MixamoNpcSkin.TryAttach(mixHum, archetype, shirtColor, leatherCoat, displayNameHint: displayNameHint) != null)
                {
                    return mixHum;
                }
                UnityEngine.Object.Destroy(mixHum.gameObject);
            }

            if (fallbackTemplate != null)
            {
                return ProceduralHumanoid.CloneVisible(fallbackTemplate, parent);
            }

            return ProceduralHumanoid.Build(
                parent,
                CreateSimpleFallbackMaterial("MAT_FallbackSkin", skinColor, 0.32f),
                CreateSimpleFallbackMaterial("MAT_FallbackShirt", shirtColor, leatherCoat ? 0.56f : 0.22f),
                CreateSimpleFallbackMaterial("MAT_FallbackPants", pantsColor, 0.20f),
                CreateSimpleFallbackMaterial("MAT_FallbackShoes", new Color(0.14f, 0.13f, 0.13f), 0.32f),
                CreateSimpleFallbackMaterial("MAT_FallbackHair", hairColor, 0.34f),
                height);
        }
    }
}
