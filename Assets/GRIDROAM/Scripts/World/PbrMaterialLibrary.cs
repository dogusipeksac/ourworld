using System.Collections.Generic;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Canonical surface definitions for GRIDROAM's unified PBR Material Library.
    /// Covers all four physical material families: Metals, Construction, Organic, and Manufactured.
    /// </summary>
    public enum PbrSurfaceId
    {
        // 1. METALS
        BrushedAluminum = 0,
        StainlessSteel = 1,
        PaintedMetal = 2,
        GalvanizedSteel = 3,
        Chrome = 4,
        Iron = 5,
        WeatheredMetal = 6,
        Copper = 7,

        // 2. CONSTRUCTION
        Concrete = 10,
        Plaster = 11,
        Brick = 12,
        NaturalStone = 13,
        Marble = 14,
        Granite = 15,
        CeramicTiles = 16,
        Asphalt = 17,
        PavingStones = 18,

        // 3. ORGANIC
        NaturalWood = 20,
        PaintedWood = 21,
        Leather = 22,
        Fabric = 23,
        Carpet = 24,
        Soil = 25,
        Grass = 26,
        TreeBark = 27,

        // 4. MANUFACTURED
        Rubber = 30,
        MattePlastic = 31,
        GlossyPlastic = 32,
        CarbonFiber = 33,
        AutomotivePaint = 34,
        Glass = 35,
        Acrylic = 36,
        ElectronicDisplay = 37
    }

    /// <summary>
    /// Centralized, zero-bloat reusable PBR material library for runtime architecture, infrastructure,
    /// interiors, vehicles, and props. Reuses shared textures under Resources/OurWorldTheme/Textures/
    /// and caches shared Material instances so objects batch cleanly under URP SRP Batcher & GPU Instancing.
    /// </summary>
    public static class PbrMaterialLibrary
    {
        private const string TexFolder = "OurWorldTheme/Textures/";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int GlobalWetnessId = Shader.PropertyToID("_GlobalWetness");

        private readonly struct Spec
        {
            public readonly Color Albedo;
            public readonly float Metallic;
            public readonly float Smoothness;
            public readonly string AlbedoTex;
            public readonly string NormalTex;
            public readonly float NormalScale;
            public readonly float DefaultMetersPerTile;
            public readonly bool Transparent;
            public readonly bool Emissive;

            public Spec(
                Color albedo,
                float metallic,
                float smoothness,
                string albedoTex = null,
                string normalTex = null,
                float normalScale = 1f,
                float defaultMetersPerTile = 2f,
                bool transparent = false,
                bool emissive = false)
            {
                Albedo = albedo;
                Metallic = metallic;
                Smoothness = smoothness;
                AlbedoTex = albedoTex;
                NormalTex = normalTex;
                NormalScale = normalScale;
                DefaultMetersPerTile = defaultMetersPerTile;
                Transparent = transparent;
                Emissive = emissive;
            }
        }

        private static readonly Dictionary<int, Material> SharedCache = new Dictionary<int, Material>(64);
        private static readonly Dictionary<int, Material> VariantCache = new Dictionary<int, Material>(128);
        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>(24);
        private static Shader _litShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SharedCache.Clear();
            VariantCache.Clear();
            TexCache.Clear();
            _litShader = null;
        }

        public static void SetGlobalWetness(float wetness01)
        {
            Shader.SetGlobalFloat(GlobalWetnessId, Mathf.Clamp01(wetness01));
        }

        public static Material Get(PbrSurfaceId id)
        {
            int key = (int)id;
            if (SharedCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Spec spec = GetSpec(id);
            Material mat = BuildMaterial($"PBR_{id}", spec, spec.Albedo, Vector2.one);
            SharedCache[key] = mat;
            return mat;
        }

        public static Material GetTiled(PbrSurfaceId id, Vector2 worldSizeMeters)
        {
            Spec spec = GetSpec(id);
            float denom = Mathf.Max(0.25f, spec.DefaultMetersPerTile);
            int tx = Mathf.Clamp(Mathf.RoundToInt((worldSizeMeters.x / denom) * 2f), 1, 128);
            int ty = Mathf.Clamp(Mathf.RoundToInt((worldSizeMeters.y / denom) * 2f), 1, 128);
            int key = ((int)id * 397) ^ (tx * 17) ^ ty;
            if (VariantCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Vector2 scale = new Vector2(tx * 0.5f, ty * 0.5f);
            Material mat = BuildMaterial($"PBR_{id}_{scale.x:0.#}x{scale.y:0.#}", spec, spec.Albedo, scale);
            VariantCache[key] = mat;
            return mat;
        }

        public static Material GetTinted(PbrSurfaceId id, Color tint)
        {
            Color32 c32 = tint;
            int key = ((int)id * 1009) ^ (c32.r << 16) ^ (c32.g << 8) ^ c32.b ^ (c32.a << 24);
            if (VariantCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Spec spec = GetSpec(id);
            Material mat = BuildMaterial($"PBR_{id}_{c32.r:X2}{c32.g:X2}{c32.b:X2}", spec, tint, Vector2.one);
            VariantCache[key] = mat;
            return mat;
        }

        public static Material GetDisplay(Color glowColor, float emissionMultiplier = 1.65f)
        {
            Color32 c32 = glowColor;
            int emKey = Mathf.RoundToInt(emissionMultiplier * 20f);
            int key = (7331 * 31) ^ (c32.r << 16) ^ (c32.g << 8) ^ c32.b ^ (emKey << 24);
            if (VariantCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Spec spec = GetSpec(PbrSurfaceId.ElectronicDisplay);
            Material mat = BuildMaterial($"PBR_Display_{c32.r:X2}{c32.g:X2}{c32.b:X2}", spec, glowColor * 0.35f, Vector2.one);
            if (mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION"); mat.EnableKeyword("_EMISSION_ON");
                mat.SetColor(EmissionColorId, glowColor * emissionMultiplier);
            }
            VariantCache[key] = mat;
            return mat;
        }

        private static Shader ResolveLitShader()
        {
            if (_litShader == null)
            {
                _litShader = Shader.Find("Universal Render Pipeline/Lit")
                             ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                             ?? Shader.Find("Standard");
            }
            return _litShader;
        }

        private static Texture2D LoadTex(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (TexCache.TryGetValue(name, out Texture2D tex) && tex != null) return tex;
            tex = Resources.Load<Texture2D>(TexFolder + name);
            TexCache[name] = tex;
            return tex;
        }

        private static Material BuildMaterial(string name, Spec spec, Color tint, Vector2 tileScale)
        {
            Material m = new Material(ResolveLitShader())
            {
                name = name,
                enableInstancing = true
            };

            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, tint);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, tint);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, spec.Metallic);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, spec.Smoothness);

            Texture2D alb = LoadTex(spec.AlbedoTex);
            if (alb != null && m.HasProperty(BaseMapId))
            {
                m.SetTexture(BaseMapId, alb);
                m.SetTextureScale(BaseMapId, tileScale);
            }

            Texture2D nrm = LoadTex(spec.NormalTex);
            if (nrm != null && m.HasProperty(BumpMapId))
            {
                m.SetTexture(BumpMapId, nrm);
                m.SetTextureScale(BumpMapId, tileScale);
                if (m.HasProperty(BumpScaleId)) m.SetFloat(BumpScaleId, spec.NormalScale);
                m.EnableKeyword("_NORMALMAP");
            }

            if (spec.Transparent)
            {
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            if (spec.Emissive && m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION"); m.EnableKeyword("_EMISSION_ON");
                m.SetColor(EmissionColorId, tint * 1.45f);
            }

            return m;
        }

        private static Spec GetSpec(PbrSurfaceId id)
        {
            return id switch
            {
                // METALS
                PbrSurfaceId.BrushedAluminum => new Spec(new Color(0.76f, 0.78f, 0.81f), 0.86f, 0.64f, null, "metal_brushed_normal", 0.55f, 1.2f),
                PbrSurfaceId.StainlessSteel  => new Spec(new Color(0.72f, 0.75f, 0.78f), 0.90f, 0.76f, null, "metal_brushed_normal", 0.35f, 1.2f),
                PbrSurfaceId.PaintedMetal    => new Spec(new Color(0.32f, 0.36f, 0.40f), 0.28f, 0.56f, null, "metal_brushed_normal", 0.18f, 2.0f),
                PbrSurfaceId.GalvanizedSteel => new Spec(new Color(0.64f, 0.67f, 0.69f), 0.78f, 0.48f, null, "metal_brushed_normal", 0.50f, 1.6f),
                PbrSurfaceId.Chrome          => new Spec(new Color(0.88f, 0.90f, 0.93f), 0.96f, 0.92f, null, null, 1.0f, 1.0f),
                PbrSurfaceId.Iron            => new Spec(new Color(0.20f, 0.21f, 0.23f), 0.74f, 0.36f, null, "ph_plaster_normal", 0.40f, 1.5f),
                PbrSurfaceId.WeatheredMetal  => new Spec(new Color(0.42f, 0.34f, 0.29f), 0.58f, 0.26f, "facade_plaster_weathered_albedo", "metal_brushed_normal", 0.65f, 1.8f),
                PbrSurfaceId.Copper          => new Spec(new Color(0.78f, 0.48f, 0.32f), 0.90f, 0.70f, null, "metal_brushed_normal", 0.30f, 1.2f),

                // CONSTRUCTION
                PbrSurfaceId.Concrete        => new Spec(new Color(0.74f, 0.74f, 0.72f), 0.00f, 0.22f, "hamidiye_concrete_slab_albedo", "hamidiye_concrete_slab_normal", 0.85f, 3.0f),
                PbrSurfaceId.Plaster         => new Spec(new Color(0.88f, 0.84f, 0.77f), 0.00f, 0.16f, "facade_plaster_weathered_albedo", "ph_plaster_normal", 0.75f, 3.2f),
                PbrSurfaceId.Brick           => new Spec(new Color(0.68f, 0.38f, 0.30f), 0.00f, 0.18f, "ph_rooftiles_albedo", "ph_rooftiles_normal", 0.85f, 1.8f),
                PbrSurfaceId.NaturalStone    => new Spec(new Color(0.78f, 0.74f, 0.66f), 0.00f, 0.24f, "ph_cobblestone_albedo", "ph_cobblestone_normal", 0.90f, 2.4f),
                PbrSurfaceId.Marble          => new Spec(new Color(0.92f, 0.90f, 0.86f), 0.00f, 0.66f, "hamidiye_concrete_slab_albedo", "ph_plaster_normal", 0.22f, 2.6f),
                PbrSurfaceId.Granite         => new Spec(new Color(0.48f, 0.49f, 0.50f), 0.04f, 0.54f, "ph_cobblestone_albedo", "ph_plaster_normal", 0.45f, 2.2f),
                PbrSurfaceId.CeramicTiles    => new Spec(new Color(0.88f, 0.90f, 0.91f), 0.00f, 0.68f, "hamidiye_concrete_slab_albedo", "ph_plaster_normal", 0.25f, 1.4f),
                PbrSurfaceId.Asphalt         => new Spec(new Color(0.32f, 0.33f, 0.35f), 0.00f, 0.20f, "hamidiye_asphalt_albedo", "hamidiye_asphalt_normal", 0.95f, 3.5f),
                PbrSurfaceId.PavingStones    => new Spec(new Color(0.70f, 0.67f, 0.62f), 0.00f, 0.24f, "ph_cobblestone_albedo", "ph_cobblestone_normal", 1.00f, 2.0f),

                // ORGANIC
                PbrSurfaceId.NaturalWood     => new Spec(new Color(0.62f, 0.44f, 0.28f), 0.00f, 0.34f, "wood_oak_albedo", "wood_oak_normal", 0.85f, 1.8f),
                PbrSurfaceId.PaintedWood     => new Spec(new Color(0.86f, 0.84f, 0.78f), 0.00f, 0.42f, "ph_woodplanks_albedo", "ph_woodplanks_normal", 0.55f, 2.0f),
                PbrSurfaceId.Leather         => new Spec(new Color(0.28f, 0.18f, 0.13f), 0.00f, 0.48f, "fabric_linen_albedo", "ph_plaster_normal", 0.35f, 0.8f),
                PbrSurfaceId.Fabric          => new Spec(new Color(0.84f, 0.81f, 0.75f), 0.00f, 0.12f, "fabric_linen_albedo", null, 0.40f, 1.0f),
                PbrSurfaceId.Carpet          => new Spec(new Color(0.54f, 0.26f, 0.22f), 0.00f, 0.08f, "fabric_linen_albedo", "ph_plaster_normal", 0.60f, 1.2f),
                PbrSurfaceId.Soil            => new Spec(new Color(0.42f, 0.33f, 0.24f), 0.00f, 0.08f, "ph_sand_albedo", "ph_sand_normal", 0.95f, 2.5f),
                PbrSurfaceId.Grass           => new Spec(new Color(0.42f, 0.56f, 0.32f), 0.00f, 0.14f, "ph_grass_albedo", "ph_grass_normal", 0.90f, 3.0f),
                PbrSurfaceId.TreeBark        => new Spec(new Color(0.38f, 0.30f, 0.23f), 0.00f, 0.12f, "ph_woodplanks_albedo", "ph_woodplanks_normal", 1.10f, 1.2f),

                // MANUFACTURED
                PbrSurfaceId.Rubber          => new Spec(new Color(0.14f, 0.15f, 0.16f), 0.00f, 0.22f, null, "ph_plaster_normal", 0.30f, 1.0f),
                PbrSurfaceId.MattePlastic    => new Spec(new Color(0.24f, 0.26f, 0.29f), 0.00f, 0.30f, null, null, 1.0f, 1.0f),
                PbrSurfaceId.GlossyPlastic   => new Spec(new Color(0.88f, 0.89f, 0.91f), 0.02f, 0.76f, null, null, 1.0f, 1.0f),
                PbrSurfaceId.CarbonFiber     => new Spec(new Color(0.10f, 0.11f, 0.13f), 0.34f, 0.74f, "fabric_linen_albedo", "metal_brushed_normal", 0.45f, 0.35f),
                PbrSurfaceId.AutomotivePaint => new Spec(new Color(0.16f, 0.34f, 0.62f), 0.42f, 0.88f, null, null, 1.0f, 1.0f),
                PbrSurfaceId.Glass           => new Spec(new Color(0.58f, 0.74f, 0.82f, 0.38f), 0.05f, 0.94f, null, null, 1.0f, 1.0f, transparent: true),
                PbrSurfaceId.Acrylic         => new Spec(new Color(0.86f, 0.90f, 0.94f, 0.62f), 0.00f, 0.86f, null, null, 1.0f, 1.0f, transparent: true),
                _                            => new Spec(new Color(0.18f, 0.66f, 0.78f), 0.05f, 0.82f, null, null, 1.0f, 1.0f, emissive: true)
            };
        }
    }
}
