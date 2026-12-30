using System;
using System.Collections.Generic;
using OurWorld.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Player
{
    /// <summary>
    /// Dresses the player's Mixamo character (<c>Deniz</c> / Remy) — both walking on foot and seated behind any
    /// vehicle steering wheel — in any of the 8 real-money Premium Luxury Outfits (20–30 TL Non-Consumables).
    ///
    /// Combines two AAA visual layers:
    ///   1) Bespoke 512x512 UV-aligned PBR textures on Remy's Tops, Bottoms &amp; Shoes (preserving Remy's cloth normal maps,
    ///      adding satin/leather/velvet/lacquer smoothness + subtle cyber emissive piping).
    ///   2) Sculpted 3D Blender wearable gear mounted directly onto Mixamo Humanoid bones
    ///      (<c>Head</c>, <c>UpperChest</c>, <c>LeftHand</c>) with cached metallic/glass/emissive URP/Lit PBR materials.
    ///
    /// Unequipping cleanly restores Remy's original <c>GRIDROAM/Character</c> materials and classic wardrobe dyes.
    /// </summary>
    public static class PlayerPremiumOutfitSystem
    {
        public sealed class OutfitVisualDef
        {
            public string ProductId;
            public string Key;
            public string IconResourceName;
            public bool HideHair;
            public float TopSmoothness;
            public float TopMetallic;
            public bool HasTopEmissive;
            public float BottomSmoothness;
            public float ShoesSmoothness;
            public Color AccentColor;
        }

        public sealed class RuntimeState
        {
            public string AppliedOutfitId = string.Empty;
            public readonly Dictionary<SkinnedMeshRenderer, Material> OriginalMaterials = new Dictionary<SkinnedMeshRenderer, Material>(6);
            public readonly List<GameObject> SpawnedGear = new List<GameObject>(4);
            public bool HidHair;

            public void ClearGear()
            {
                for (int i = 0; i < SpawnedGear.Count; i++)
                {
                    if (SpawnedGear[i] != null) UnityEngine.Object.Destroy(SpawnedGear[i]);
                }
                SpawnedGear.Clear();
            }
        }

        public static readonly OutfitVisualDef[] Definitions =
        {
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitGoldTuxedoId,       Key = "gold_tuxedo",       IconResourceName = "OutfitGoldTuxedo",       HideHair = false, TopSmoothness = 0.42f, TopMetallic = 0.14f, HasTopEmissive = false, BottomSmoothness = 0.34f, ShoesSmoothness = 0.78f, AccentColor = new Color(0.98f, 0.78f, 0.24f) },
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitCyberStreetId,      Key = "cyber_street",      IconResourceName = "OutfitCyberStreet",      HideHair = false, TopSmoothness = 0.48f, TopMetallic = 0.18f, HasTopEmissive = true,  BottomSmoothness = 0.36f, ShoesSmoothness = 0.62f, AccentColor = new Color(0.16f, 0.90f, 0.98f) },
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitBosphorusCaptainId, Key = "bosphorus_captain", IconResourceName = "OutfitBosphorusCaptain", HideHair = false, TopSmoothness = 0.28f, TopMetallic = 0.06f, HasTopEmissive = false, BottomSmoothness = 0.26f, ShoesSmoothness = 0.68f, AccentColor = new Color(0.24f, 0.68f, 0.98f) },
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitGtRacerId,          Key = "gt_racer",          IconResourceName = "OutfitGtRacer",          HideHair = true,  TopSmoothness = 0.46f, TopMetallic = 0.12f, HasTopEmissive = false, BottomSmoothness = 0.40f, ShoesSmoothness = 0.64f, AccentColor = new Color(0.95f, 0.24f, 0.28f) },
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitStreetKingId,       Key = "street_king",       IconResourceName = "OutfitStreetKing",       HideHair = false, TopSmoothness = 0.32f, TopMetallic = 0.12f, HasTopEmissive = false, BottomSmoothness = 0.30f, ShoesSmoothness = 0.66f, AccentColor = new Color(0.98f, 0.72f, 0.18f) },
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitObsidianBikerId,    Key = "obsidian_biker",    IconResourceName = "OutfitObsidianBiker",    HideHair = false, TopSmoothness = 0.56f, TopMetallic = 0.12f, HasTopEmissive = false, BottomSmoothness = 0.38f, ShoesSmoothness = 0.62f, AccentColor = new Color(0.76f, 0.80f, 0.88f) },
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitRoyalOttomanId,     Key = "royal_ottoman",     IconResourceName = "OutfitRoyalOttoman",     HideHair = false, TopSmoothness = 0.26f, TopMetallic = 0.14f, HasTopEmissive = false, BottomSmoothness = 0.30f, ShoesSmoothness = 0.58f, AccentColor = new Color(0.16f, 0.82f, 0.54f) },
            new OutfitVisualDef { ProductId = OurWorldIapCatalog.OutfitRivieraBossId,      Key = "riviera_boss",      IconResourceName = "OutfitRivieraBoss",      HideHair = false, TopSmoothness = 0.24f, TopMetallic = 0.04f, HasTopEmissive = false, BottomSmoothness = 0.28f, ShoesSmoothness = 0.64f, AccentColor = new Color(0.96f, 0.78f, 0.54f) },
        };

        private static readonly Dictionary<string, Material> GearMatCache = new Dictionary<string, Material>(24);
        private static readonly Dictionary<string, Material> ClothMatCache = new Dictionary<string, Material>(28);
        private static readonly Dictionary<string, GameObject> GearPrefabCache = new Dictionary<string, GameObject>(8);
        private static Shader _cachedLitShader;

        private static Shader GetOutfitLitShader()
        {
            if (_cachedLitShader != null) return _cachedLitShader;
            _cachedLitShader = Shader.Find("Universal Render Pipeline/Lit")
                               ?? Resources.Load<Shader>("Shaders/GridroamMobilePBR")
                               ?? Shader.Find("Standard");
            return _cachedLitShader;
        }

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCaches()
        {
            foreach (Material m in GearMatCache.Values)
            {
                if (m != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(m);
                    else UnityEngine.Object.DestroyImmediate(m);
                }
            }
            foreach (Material m in ClothMatCache.Values)
            {
                if (m != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(m);
                    else UnityEngine.Object.DestroyImmediate(m);
                }
            }
            GearMatCache.Clear();
            ClothMatCache.Clear();
            GearPrefabCache.Clear();
            _cachedLitShader = null;
        }

        public static OutfitVisualDef Find(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return null;
            for (int i = 0; i < Definitions.Length; i++)
                if (Definitions[i].ProductId == productId) return Definitions[i];
            return null;
        }

        public static string GetEquippedProductId()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || string.IsNullOrEmpty(d.equippedPremiumOutfitId)) return string.Empty;
            return OurWorldIapManager.IsOwned(d.equippedPremiumOutfitId) ? d.equippedPremiumOutfitId : string.Empty;
        }

        /// <summary>
        /// Equips (or unequips if empty) an owned premium outfit in save data and refreshes the player live on-foot &amp; in vehicles.
        /// </summary>
        public static bool Equip(string productId, bool playFeedback = true)
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return false;
            if (!string.IsNullOrEmpty(productId) && !OurWorldIapManager.IsOwned(productId)) return false;

            sm.Data.equippedPremiumOutfitId = productId ?? string.Empty;
            sm.Save();

            PlayerFootController foot = PlayerModeController.Instance != null ? PlayerModeController.Instance.FootController : null;
            if (foot != null)
            {
                foot.ApplySavedAppearance();
            }

            if (playFeedback)
            {
                GameFeelAudio.PlayUiClick();
                OutfitVisualDef def = Find(productId);
                if (def != null && PlayerModeController.Instance != null)
                {
                    GameFeelAudio.SpawnBurst(PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 1.25f, def.AccentColor, 16, 0.58f);
                }
            }
            return true;
        }

        /// <summary>
        /// Applies <paramref name="outfitProductId"/> onto a Mixamo Remy visual root.
        /// Returns <c>true</c> when a premium outfit is active (so caller skips standard jacket/pants/cap/sunglasses);
        /// returns <c>false</c> when Classic Wardrobe is active (original materials restored).
        /// </summary>
        public static bool ApplyToCharacter(
            Transform visualRoot,
            MixamoPoseRetargeter retargeter,
            Animator anim,
            string outfitProductId,
            ref RuntimeState state,
            bool isSeatedInVehicle)
        {
            if (state == null) state = new RuntimeState();
            if (visualRoot == null) return false;

            OutfitVisualDef def = Find(outfitProductId);
            SkinnedMeshRenderer[] smrs = visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            // Always tear down previous 3D gear so switching outfits never doubles meshes
            state.ClearGear();

            if (def == null)
            {
                // Restore original CharacterLook materials & hair visibility
                foreach (KeyValuePair<SkinnedMeshRenderer, Material> kv in state.OriginalMaterials)
                {
                    if (kv.Key != null && kv.Value != null)
                    {
                        kv.Key.sharedMaterial = kv.Value;
                    }
                }
                if (state.HidHair && smrs != null)
                {
                    for (int i = 0; i < smrs.Length; i++)
                    {
                        if (smrs[i] != null && IsHairPart(smrs[i].name)) smrs[i].enabled = true;
                    }
                    state.HidHair = false;
                }
                state.AppliedOutfitId = string.Empty;
                return false;
            }

            // Ensure Remy has upgraded base materials first so we capture valid original normal maps & restore targets
            if (smrs != null && smrs.Length > 0)
            {
                CharacterLook.WearPlayer(smrs);
                for (int i = 0; i < smrs.Length; i++)
                {
                    SkinnedMeshRenderer r = smrs[i];
                    if (r == null) continue;
                    string n = r.name;

                    if (IsHairPart(n))
                    {
                        r.enabled = !def.HideHair;
                        state.HidHair = def.HideHair;
                        continue;
                    }

                    string slot = MatchClothSlot(n);
                    if (slot == null) continue;

                    if (!state.OriginalMaterials.ContainsKey(r) && r.sharedMaterial != null)
                    {
                        state.OriginalMaterials[r] = r.sharedMaterial;
                    }
                    Texture origNormal = state.OriginalMaterials.TryGetValue(r, out Material origMat) && origMat != null && origMat.HasProperty(BumpMapId)
                        ? origMat.GetTexture(BumpMapId)
                        : null;
                    Material outfitMat = GetOrCreateClothMaterial(def, slot, origNormal);
                    if (outfitMat != null)
                    {
                        r.sharedMaterial = outfitMat;
                    }
                }
            }

            // Instantiate & bone-mount the 3D Blender wearable gear set (Head, UpperChest, LeftHand)
            if (!GearPrefabCache.TryGetValue(def.Key, out GameObject prefab))
            {
                prefab = Resources.Load<GameObject>("Outfits/OutfitGear_" + def.Key);
                GearPrefabCache[def.Key] = prefab;
            }
            if (prefab != null)
            {
                GameObject holder = UnityEngine.Object.Instantiate(prefab, visualRoot, false);
                holder.name = "PremiumOutfitGear_" + def.Key;
                UpgradeGearMaterials(holder);

                Transform mountHead = FindChildExact(holder.transform, "MountHead");
                Transform mountChest = FindChildExact(holder.transform, "MountChest");
                Transform mountWrist = FindChildExact(holder.transform, "MountLeftWrist");

                MountPart(mountHead, HumanBodyBones.Head, retargeter, anim, state, isSeatedInVehicle, isHead: true);
                MountPart(mountChest, HumanBodyBones.UpperChest, retargeter, anim, state, isSeatedInVehicle, isHead: false);
                MountPart(mountWrist, HumanBodyBones.LeftHand, retargeter, anim, state, isSeatedInVehicle, isHead: false);

                // Clean up empty container if all children were reparented to bones
                if (holder.transform.childCount == 0) UnityEngine.Object.Destroy(holder);
                else state.SpawnedGear.Add(holder);
            }

            state.AppliedOutfitId = def.ProductId;
            return true;
        }

        private static void MountPart(
            Transform part,
            HumanBodyBones bone,
            MixamoPoseRetargeter retargeter,
            Animator anim,
            RuntimeState state,
            bool isSeatedInVehicle,
            bool isHead)
        {
            if (part == null) return;
            part.name = "PremiumGear_" + part.name;
            bool mounted = false;

            if (retargeter != null)
            {
                mounted = retargeter.Wear(part, bone);
                if (!mounted && bone == HumanBodyBones.UpperChest)
                {
                    mounted = retargeter.Wear(part, HumanBodyBones.Chest);
                }
            }

            if (!mounted && anim != null && anim.isHuman)
            {
                Transform targetBone = anim.GetBoneTransform(bone);
                if (targetBone == null && bone == HumanBodyBones.UpperChest) targetBone = anim.GetBoneTransform(HumanBodyBones.Chest);
                if (targetBone != null)
                {
                    part.SetParent(targetBone, false);
                    float invScale = 1f / Mathf.Max(0.005f, targetBone.lossyScale.y);
                    part.localPosition = Vector3.zero;
                    part.localRotation = Quaternion.identity;
                    part.localScale = Vector3.one * invScale;
                    mounted = true;
                }
            }

            if (!mounted)
            {
                UnityEngine.Object.Destroy(part.gameObject);
                return;
            }

            if (isSeatedInVehicle && isHead)
            {
                // Keep tall caps/crowns/helmets snug below low car headliners
                part.localScale *= 0.93f;
                part.localPosition += new Vector3(0f, -0.008f, 0f);
            }

            state.SpawnedGear.Add(part.gameObject);
        }

        private static bool IsHairPart(string name) =>
            name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0;

        private static string MatchClothSlot(string name)
        {
            if (name.IndexOf("Top", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Shirt", StringComparison.OrdinalIgnoreCase) >= 0) return "Top";
            if (name.IndexOf("Bottom", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Pants", StringComparison.OrdinalIgnoreCase) >= 0) return "Bottom";
            if (name.IndexOf("Shoe", StringComparison.OrdinalIgnoreCase) >= 0) return "Shoes";
            return null;
        }

        private static Transform FindChildExact(Transform root, string childName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == childName) return c;
            }
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != root && t.name == childName) return t;
            }
            return null;
        }

        private static Material GetOrCreateClothMaterial(OutfitVisualDef def, string slot, Texture normalMap)
        {
            string cacheKey = def.Key + "_" + slot;
            if (ClothMatCache.TryGetValue(cacheKey, out Material cached) && cached != null) return cached;

            Texture2D albedo = Resources.Load<Texture2D>($"Outfits/Textures/Outfit_{def.Key}_{slot}");
            if (albedo == null) return null;

            Shader sh = GetOutfitLitShader();
            if (sh == null) return null;
            Material m = new Material(sh) { name = "Mat_Outfit_" + cacheKey, enableInstancing = true };
            m.SetTexture(BaseMapId, albedo);
            m.SetColor(BaseColorId, Color.white);
            if (normalMap != null)
            {
                m.SetTexture(BumpMapId, normalMap);
                m.SetFloat(BumpScaleId, 0.9f);
                m.EnableKeyword("_NORMALMAP");
            }
            float smooth = slot == "Top" ? def.TopSmoothness : slot == "Shoes" ? def.ShoesSmoothness : def.BottomSmoothness;
            float metal = slot == "Top" ? def.TopMetallic : slot == "Shoes" ? 0.14f : 0.04f;
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smooth);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metal);

            if (slot == "Top" && def.HasTopEmissive)
            {
                Texture2D emTex = Resources.Load<Texture2D>($"Outfits/Textures/Outfit_{def.Key}_Top_Emissive");
                if (emTex != null)
                {
                    m.SetTexture(EmissionMapId, emTex);
                    m.SetColor(EmissionColorId, new Color(1.45f, 1.55f, 1.65f, 1f));
                    m.EnableKeyword("_EMISSION");
                }
            }

            ClothMatCache[cacheKey] = m;
            return m;
        }

        private static void UpgradeGearMaterials(GameObject root)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                Material[] src = r.sharedMaterials;
                if (src == null || src.Length == 0) continue;
                Material[] dst = new Material[src.Length];
                for (int j = 0; j < src.Length; j++)
                {
                    string rawName = src[j] != null ? src[j].name : "Mat_Gold";
                    dst[j] = GetOrCreateGearMaterial(rawName);
                }
                r.sharedMaterials = dst;
                bool tinyAccessory = r.transform.name.IndexOf("Watch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     (r.transform.parent != null && r.transform.parent.name.IndexOf("Wrist", StringComparison.OrdinalIgnoreCase) >= 0);
                r.shadowCastingMode = tinyAccessory ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        private static Material GetOrCreateGearMaterial(string rawName)
        {
            string key = CleanMatKey(rawName);
            if (GearMatCache.TryGetValue(key, out Material cached) && cached != null) return cached;

            Shader sh = GetOutfitLitShader();
            if (sh == null) return null;
            Material m = new Material(sh) { name = "OutfitGear_" + key, enableInstancing = true };

            // Exact PBR metallic, smoothness & HDR emission calibration per semantic luxury material
            Color baseCol; float metal; float smooth; Color? emission = null;
            switch (key)
            {
                case "Mat_Gold":            baseCol = new Color(0.96f, 0.77f, 0.26f); metal = 0.94f; smooth = 0.86f; break;
                case "Mat_RoseGold":        baseCol = new Color(0.92f, 0.64f, 0.50f); metal = 0.92f; smooth = 0.84f; break;
                case "Mat_SilverChrome":    baseCol = new Color(0.88f, 0.91f, 0.96f); metal = 0.96f; smooth = 0.90f; break;
                case "Mat_Carbon":          baseCol = new Color(0.11f, 0.12f, 0.15f); metal = 0.34f; smooth = 0.68f; break;
                case "Mat_ObsidianLeather": baseCol = new Color(0.07f, 0.07f, 0.08f); metal = 0.08f; smooth = 0.58f; break;
                case "Mat_BlackSatin":      baseCol = new Color(0.05f, 0.05f, 0.07f); metal = 0.10f; smooth = 0.72f; break;
                case "Mat_CrimsonLacquer":  baseCol = new Color(0.76f, 0.07f, 0.10f); metal = 0.36f; smooth = 0.88f; break;
                case "Mat_EmeraldVelvet":   baseCol = new Color(0.06f, 0.34f, 0.22f); metal = 0.05f; smooth = 0.28f; break;
                case "Mat_BurgundyVelvet":  baseCol = new Color(0.38f, 0.06f, 0.11f); metal = 0.05f; smooth = 0.30f; break;
                case "Mat_NavyWool":        baseCol = new Color(0.07f, 0.12f, 0.26f); metal = 0.04f; smooth = 0.32f; break;
                case "Mat_WhiteSilk":       baseCol = new Color(0.94f, 0.95f, 0.97f); metal = 0.04f; smooth = 0.56f; break;
                case "Mat_IvoryLinen":      baseCol = new Color(0.90f, 0.85f, 0.74f); metal = 0.02f; smooth = 0.36f; break;
                case "Mat_DarkGlass":       baseCol = new Color(0.04f, 0.06f, 0.11f); metal = 0.42f; smooth = 0.94f; break;
                case "Mat_MirrorVisor":     baseCol = new Color(0.14f, 0.22f, 0.36f); metal = 0.86f; smooth = 0.96f; break;
                case "Mat_Tortoise":        baseCol = new Color(0.30f, 0.16f, 0.07f); metal = 0.12f; smooth = 0.78f; break;
                case "Mat_WatchFace":       baseCol = new Color(0.05f, 0.07f, 0.12f); metal = 0.24f; smooth = 0.92f; break;
                case "Mat_NeonCyan":        baseCol = new Color(0.18f, 0.94f, 1.00f); metal = 0.10f; smooth = 0.86f; emission = new Color(0.24f, 1.85f, 2.20f); break;
                case "Mat_NeonMagenta":     baseCol = new Color(0.98f, 0.22f, 0.70f); metal = 0.10f; smooth = 0.86f; emission = new Color(1.90f, 0.32f, 1.30f); break;
                case "Mat_EmeraldGem":      baseCol = new Color(0.06f, 0.80f, 0.44f); metal = 0.28f; smooth = 0.95f; emission = new Color(0.06f, 0.42f, 0.22f); break;
                case "Mat_RubyGem":         baseCol = new Color(0.88f, 0.08f, 0.16f); metal = 0.28f; smooth = 0.95f; emission = new Color(0.45f, 0.04f, 0.08f); break;
                default:                    baseCol = new Color(0.88f, 0.74f, 0.32f); metal = 0.80f; smooth = 0.80f; break;
            }

            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, baseCol);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metal);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smooth);
            if (emission.HasValue && m.HasProperty(EmissionColorId))
            {
                m.SetColor(EmissionColorId, emission.Value);
                m.EnableKeyword("_EMISSION");
            }

            GearMatCache[key] = m;
            return m;
        }

        private static string CleanMatKey(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "Mat_Gold";
            int dot = rawName.IndexOf('.');
            if (dot > 0) rawName = rawName.Substring(0, dot);
            int sp = rawName.IndexOf(' ');
            if (sp > 0) rawName = rawName.Substring(0, sp);
            return rawName;
        }
    }
}
