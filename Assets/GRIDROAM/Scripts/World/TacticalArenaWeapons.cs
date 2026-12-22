using System.Collections.Generic;
using OurWorld.Core;
using UnityEngine;

namespace OurWorld.World
{
    public enum TacticalWeaponId
    {
        Pistol9mm = 0,
        Shotgun12G = 1,
        SmgMp7 = 2,
        RifleAk = 3,
        CarbineM4S = 4,
        SniperAwp = 5
    }

    public enum TacticalGrenadeType
    {
        He = 0,
        Smoke = 1,
        Flash = 2
    }

    public struct TacticalWeaponDef
    {
        public TacticalWeaponId Id;
        public ShootingWeaponId VisualBase;
        public string ModelName;
        public string NameTr;
        public string NameEn;
        public string TagTr;
        public string TagEn;
        public int Price;
        public int MagSize;
        public float Damage;
        public float HeadshotMult;
        public float FireInterval;
        public float ReloadTime;
        public float RecoilPitch;
        public float RecoilYaw;
        public float HipSpreadDeg;
        public float AdsSpreadDeg;
        public float AdsFov;
        public float AdsSensScale;
        public float MoveSpeedMult;
        public bool IsFullAuto;
        public bool IsLongGun;
        public bool IsSuppressed;
        public bool UsesScope;
        public int Pellets;
        public float ForegripFwd;
        public Vector3 Scale;
        public Vector3 FpsHipPos;
        public Vector3 FpsAdsPos;
        public Vector3 FpsScale;
    }

    public static class TacticalWeaponCatalog
    {
        public static readonly TacticalWeaponDef[] All =
        {
            new TacticalWeaponDef
            {
                Id = TacticalWeaponId.Pistol9mm, VisualBase = ShootingWeaponId.Pistol9mm, ModelName = "OW_Weapon_Pistol",
                NameTr = "Atmaca 9mm Tabanca", NameEn = "Hawk 9mm Pistol", TagTr = "Hızlı · Bedava", TagEn = "Fast · Free",
                Price = 0, MagSize = 15, Damage = 29f, HeadshotMult = 3.8f, FireInterval = 0.16f, ReloadTime = 1.25f,
                RecoilPitch = 1.2f, RecoilYaw = 0.30f, HipSpreadDeg = 1.0f, AdsSpreadDeg = 0.22f,
                AdsFov = 50f, AdsSensScale = 0.65f, MoveSpeedMult = 1.06f,
                IsFullAuto = false, IsLongGun = false, IsSuppressed = false, UsesScope = false, Pellets = 1, ForegripFwd = 0f,
                Scale = Vector3.one * 1.12f,
                FpsHipPos = new Vector3(0.20f, -0.18f, 0.42f), FpsAdsPos = new Vector3(0.0f, -0.105f, 0.36f), FpsScale = Vector3.one * 1.05f
            },
            new TacticalWeaponDef
            {
                Id = TacticalWeaponId.Shotgun12G, VisualBase = ShootingWeaponId.TrapShotgun, ModelName = "OW_Weapon_Shotgun",
                NameTr = "Poyraz 12G Pompalı", NameEn = "Gale 12G Shotgun", TagTr = "Yakın Mesafe · 8 Saçma", TagEn = "Close Quarters · 8 Pellets",
                Price = 1200, MagSize = 6, Damage = 18f, HeadshotMult = 2.4f, FireInterval = 0.64f, ReloadTime = 1.75f,
                RecoilPitch = 3.1f, RecoilYaw = 0.80f, HipSpreadDeg = 3.6f, AdsSpreadDeg = 2.3f,
                AdsFov = 52f, AdsSensScale = 0.70f, MoveSpeedMult = 0.98f,
                IsFullAuto = false, IsLongGun = true, IsSuppressed = false, UsesScope = false, Pellets = 8, ForegripFwd = 0.33f,
                Scale = Vector3.one * 1.05f,
                FpsHipPos = new Vector3(0.22f, -0.20f, 0.34f), FpsAdsPos = new Vector3(0.0f, -0.105f, 0.28f), FpsScale = Vector3.one * 0.96f
            },
            new TacticalWeaponDef
            {
                Id = TacticalWeaponId.SmgMp7, VisualBase = ShootingWeaponId.TacticalCarbine, ModelName = "OW_Weapon_Carbine",
                NameTr = "Kıvılcım Taktik SMG", NameEn = "Spark Tactical SMG", TagTr = "Seri Koşu Ateşi · 30 Mermi", TagEn = "Run & Gun · 30 Rds",
                Price = 1400, MagSize = 30, Damage = 23f, HeadshotMult = 3.0f, FireInterval = 0.082f, ReloadTime = 1.45f,
                RecoilPitch = 0.85f, RecoilYaw = 0.38f, HipSpreadDeg = 1.35f, AdsSpreadDeg = 0.45f,
                AdsFov = 48f, AdsSensScale = 0.62f, MoveSpeedMult = 1.04f,
                IsFullAuto = true, IsLongGun = true, IsSuppressed = false, UsesScope = false, Pellets = 1, ForegripFwd = 0.27f,
                Scale = new Vector3(0.92f, 0.92f, 0.82f),
                FpsHipPos = new Vector3(0.21f, -0.20f, 0.36f), FpsAdsPos = new Vector3(0.0f, -0.125f, 0.30f), FpsScale = new Vector3(0.90f, 0.90f, 0.80f)
            },
            new TacticalWeaponDef
            {
                Id = TacticalWeaponId.RifleAk, VisualBase = ShootingWeaponId.TacticalCarbine, ModelName = "OW_Weapon_Carbine",
                NameTr = "Kaya Ağır Tüfek", NameEn = "Boulder Heavy Rifle", TagTr = "Tek Kafa Vuruşu · Yüksek Hasar", TagEn = "1-Tap Headshot · High Damage",
                Price = 2700, MagSize = 30, Damage = 36f, HeadshotMult = 4.0f, FireInterval = 0.105f, ReloadTime = 1.65f,
                RecoilPitch = 1.32f, RecoilYaw = 0.52f, HipSpreadDeg = 1.65f, AdsSpreadDeg = 0.28f,
                AdsFov = 42f, AdsSensScale = 0.52f, MoveSpeedMult = 0.95f,
                IsFullAuto = true, IsLongGun = true, IsSuppressed = false, UsesScope = false, Pellets = 1, ForegripFwd = 0.31f,
                Scale = Vector3.one * 1.08f,
                FpsHipPos = new Vector3(0.22f, -0.21f, 0.36f), FpsAdsPos = new Vector3(0.0f, -0.130f, 0.29f), FpsScale = Vector3.one * 0.98f
            },
            new TacticalWeaponDef
            {
                Id = TacticalWeaponId.CarbineM4S, VisualBase = ShootingWeaponId.TacticalCarbine, ModelName = "OW_Weapon_Carbine",
                NameTr = "Gölge Susturuculu", NameEn = "Shadow Suppressed", TagTr = "Lazer İsabet · Susturuculu", TagEn = "Laser Accuracy · Suppressed",
                Price = 3100, MagSize = 25, Damage = 32f, HeadshotMult = 3.6f, FireInterval = 0.094f, ReloadTime = 1.55f,
                RecoilPitch = 0.92f, RecoilYaw = 0.30f, HipSpreadDeg = 1.15f, AdsSpreadDeg = 0.18f,
                AdsFov = 40f, AdsSensScale = 0.50f, MoveSpeedMult = 0.97f,
                IsFullAuto = true, IsLongGun = true, IsSuppressed = true, UsesScope = false, Pellets = 1, ForegripFwd = 0.31f,
                Scale = Vector3.one * 1.06f,
                FpsHipPos = new Vector3(0.21f, -0.21f, 0.37f), FpsAdsPos = new Vector3(0.0f, -0.132f, 0.30f), FpsScale = Vector3.one * 0.98f
            },
            new TacticalWeaponDef
            {
                Id = TacticalWeaponId.SniperAwp, VisualBase = ShootingWeaponId.Sniper100m, ModelName = "OW_Weapon_Sniper",
                NameTr = "Şahin 8x Sniper", NameEn = "Falcon 8x Sniper", TagTr = "Tek Atış · 8x Dürbün", TagEn = "1-Shot Kill · 8x Scope",
                Price = 4750, MagSize = 5, Damage = 130f, HeadshotMult = 4.0f, FireInterval = 1.08f, ReloadTime = 2.05f,
                RecoilPitch = 3.5f, RecoilYaw = 0.45f, HipSpreadDeg = 3.4f, AdsSpreadDeg = 0.04f,
                AdsFov = 17f, AdsSensScale = 0.24f, MoveSpeedMult = 0.88f,
                IsFullAuto = false, IsLongGun = true, IsSuppressed = false, UsesScope = true, Pellets = 1, ForegripFwd = 0.32f,
                Scale = Vector3.one * 1.06f,
                FpsHipPos = new Vector3(0.24f, -0.22f, 0.38f), FpsAdsPos = new Vector3(0.0f, -0.135f, 0.26f), FpsScale = Vector3.one * 0.96f
            }
        };

        public static readonly int[] GrenadePrice = { 300, 300, 200 };

        public static string GetShortKillTag(TacticalWeaponId id)
        {
            bool en = OurWorld.Core.LocalizationService.IsEnglish;
            return id switch
            {
                TacticalWeaponId.Pistol9mm => en ? "HAWK" : "ATMACA",
                TacticalWeaponId.Shotgun12G => en ? "GALE" : "POYRAZ",
                TacticalWeaponId.SmgMp7 => en ? "SPARK" : "KIVILCIM",
                TacticalWeaponId.RifleAk => en ? "BOULDER" : "KAYA",
                TacticalWeaponId.CarbineM4S => en ? "SHADOW" : "GÖLGE",
                TacticalWeaponId.SniperAwp => en ? "FALCON" : "ŞAHİN",
                _ => "GUN"
            };
        }

        public static int GetReloadStyle(TacticalWeaponId id)
        {
            return id switch
            {
                TacticalWeaponId.Shotgun12G => 1,
                TacticalWeaponId.SniperAwp => 2,
                _ => 0
            };
        }

        /// <summary>
        /// CS:GO-style learnable per-weapon recoil / spray curve (shotIndex = 0 for first tap).
        /// </summary>
        public static void EvaluateSprayPattern(TacticalWeaponId id, int shotIndex, out float pitchKick, out float yawKick)
        {
            int s = Mathf.Max(0, shotIndex);
            switch (id)
            {
                case TacticalWeaponId.Pistol9mm:
                    pitchKick = 0.88f + Mathf.Min(s, 7) * 0.14f;
                    yawKick = (s == 0) ? 0f : ((s % 2 == 0 ? 1f : -1f) * (0.14f + Mathf.Min(s, 6) * 0.03f));
                    break;

                case TacticalWeaponId.Shotgun12G:
                    pitchKick = 3.15f;
                    yawKick = (s % 2 == 0 ? 0.52f : -0.44f);
                    break;

                case TacticalWeaponId.SmgMp7:
                    if (s < 4)
                    {
                        pitchKick = 0.68f + s * 0.10f;
                        yawKick = 0.08f * (s % 2 == 0 ? 1f : -1f);
                    }
                    else if (s < 12)
                    {
                        pitchKick = 0.78f;
                        yawKick = Mathf.Sin((s - 3) * 0.75f) * 0.46f;
                    }
                    else
                    {
                        pitchKick = 0.30f;
                        yawKick = Mathf.Sin(s * 0.92f) * 0.64f;
                    }
                    break;

                case TacticalWeaponId.RifleAk:
                    // Classic CS:GO AK-47 T-spray: crisp first tap -> vertical climb -> pull right -> sweep left -> settle right
                    if (s == 0) { pitchKick = 0.86f; yawKick = 0.02f; }
                    else if (s < 3) { pitchKick = 1.24f + s * 0.12f; yawKick = 0.06f * s; }
                    else if (s < 8) { pitchKick = 1.54f; yawKick = 0.24f; }
                    else if (s < 15) { pitchKick = 0.38f; yawKick = 0.76f; }
                    else if (s < 23) { pitchKick = 0.16f; yawKick = -0.84f; }
                    else { pitchKick = 0.20f; yawKick = 0.66f; }
                    break;

                case TacticalWeaponId.CarbineM4S:
                    // Tighter, lower-climb suppressed M4A1-S pattern
                    if (s == 0) { pitchKick = 0.62f; yawKick = 0f; }
                    else if (s < 4) { pitchKick = 0.86f + s * 0.06f; yawKick = 0.04f; }
                    else if (s < 10) { pitchKick = 0.98f; yawKick = 0.22f; }
                    else if (s < 18) { pitchKick = 0.24f; yawKick = -0.44f; }
                    else { pitchKick = 0.14f; yawKick = 0.36f; }
                    break;

                case TacticalWeaponId.SniperAwp:
                    pitchKick = 3.65f;
                    yawKick = 0.36f;
                    break;

                default:
                    pitchKick = 1.0f;
                    yawKick = 0f;
                    break;
            }
        }

        public static GameObject InstantiateConfiguredWeapon(TacticalWeaponId id, Transform parent, Vector3 scaleOverride)
        {
            TacticalWeaponDef def = All[(int)id];
            GameObject gun = OurWorldModelLibrary.InstantiateModel(def.ModelName, parent, Vector3.zero, Quaternion.identity, scaleOverride, removeColliders: true);
            if (gun == null) return null;

            // Configure visual attachments per weapon identity so AK, M4A1-S, MP7, AWP look visibly distinct!
            void SetPart(string partName, bool active)
            {
                Transform t = OurWorldModelLibrary.FindPart(gun.transform, partName);
                if (t != null) t.gameObject.SetActive(active);
            }

            switch (id)
            {
                case TacticalWeaponId.Pistol9mm:
                    SetPart("Part_Optic_RedDot", false);
                    SetPart("Part_Suppressor", false);
                    break;
                case TacticalWeaponId.SmgMp7:
                    SetPart("Part_Optic_Holo", true);
                    SetPart("Part_MuzzleBrake", false);
                    SetPart("Part_Laser", true);
                    break;
                case TacticalWeaponId.RifleAk:
                    SetPart("Part_Optic_Holo", false);
                    SetPart("Part_MuzzleBrake", true);
                    SetPart("Part_Laser", false);
                    break;
                case TacticalWeaponId.CarbineM4S:
                    SetPart("Part_Optic_Holo", true);
                    SetPart("Part_MuzzleBrake", true);
                    SetPart("Part_Laser", true);
                    break;
                case TacticalWeaponId.SniperAwp:
                    SetPart("Part_Scope_8x", true);
                    SetPart("Part_Bipod", true);
                    break;
            }

            // Apply realistic brushed gunmetal PBR normal map & authentic per-weapon material contrast (AK walnut wood, matte polymer, anodized steel!)
            ApplyRealisticBaseWeaponFinish(gun, id);
            return gun;
        }

        private static Texture2D _gunmetalNormal;
        private static void ApplyRealisticBaseWeaponFinish(GameObject gun, TacticalWeaponId id)
        {
            if (gun == null) return;
            if (_gunmetalNormal == null) _gunmetalNormal = Resources.Load<Texture2D>("OurWorldTheme/Textures/metal_brushed_normal");

            Renderer[] rends = gun.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                string pn = r.gameObject.name;
                if (pn.IndexOf("Hand", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Glove", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    pn.IndexOf("Arm", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;

                Material m = r.material;
                if (m == null) continue;

                bool isWoodPart = id == TacticalWeaponId.RifleAk &&
                    (pn.IndexOf("Stock", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     pn.IndexOf("Handguard", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     pn.IndexOf("Grip", System.StringComparison.OrdinalIgnoreCase) >= 0);
                bool isOpticLens = pn.IndexOf("Optic", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   pn.IndexOf("Scope", System.StringComparison.OrdinalIgnoreCase) >= 0;

                if (isWoodPart)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.42f, 0.22f, 0.11f));
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.38f);
                }
                else
                {
                    Color steel = id == TacticalWeaponId.SniperAwp
                        ? new Color(0.18f, 0.24f, 0.18f) // Olive military AWP chassis
                        : (id == TacticalWeaponId.CarbineM4S ? new Color(0.13f, 0.14f, 0.16f) : new Color(0.16f, 0.17f, 0.19f));
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", steel);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", isOpticLens ? 0.55f : 0.78f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", isOpticLens ? 0.82f : 0.58f);
                    if (_gunmetalNormal != null && m.HasProperty("_BumpMap"))
                    {
                        m.EnableKeyword("_NORMALMAP");
                        m.SetTexture("_BumpMap", _gunmetalNormal);
                        if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 0.55f);
                    }
                }
            }
        }

        public static readonly string[] SkinNamesTr =
        {
            "Standart",
            "Altın İmparator",
            "Gece Neon",
            "Çamtepe Karbon",
            "Sultan Kırmızı"
        };

        public static readonly string[] SkinNamesEn =
        {
            "Standard",
            "Gold Sovereign",
            "Cyber Neon",
            "Carbon Emerald",
            "Crimson Dragon"
        };

        /// <summary>
        /// Applies the player's equipped VIP Non-Consumable weapon finish to a 1st-person or 3rd-person weapon instance.
        /// </summary>
        public static void ApplyEquippedPlayerSkin(GameObject gun)
        {
            if (gun == null) return;
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || !d.ownsIapTacticalWeaponSkins) return;
            ApplyWeaponSkin(gun, d.equippedTacticalWeaponSkin);
        }

        public static void ApplyWeaponSkin(GameObject gun, int skinIndex)
        {
            if (gun == null || skinIndex <= 0) return;

            Color primary;
            Color accent;
            Color emission = Color.black;
            float metallic = 0.78f;
            float smoothness = 0.82f;

            switch (skinIndex)
            {
                case 1: // Gold Sovereign
                    primary = new Color(0.95f, 0.76f, 0.22f);
                    accent = new Color(0.16f, 0.14f, 0.12f);
                    emission = new Color(0.22f, 0.16f, 0.03f);
                    metallic = 0.92f;
                    smoothness = 0.88f;
                    break;
                case 2: // Cyber Neon
                    primary = new Color(0.08f, 0.10f, 0.16f);
                    accent = new Color(0.12f, 0.94f, 1.00f);
                    emission = new Color(0.06f, 0.48f, 0.56f);
                    metallic = 0.65f;
                    smoothness = 0.86f;
                    break;
                case 3: // Carbon Emerald
                    primary = new Color(0.11f, 0.14f, 0.13f);
                    accent = new Color(0.14f, 0.84f, 0.50f);
                    emission = new Color(0.03f, 0.24f, 0.12f);
                    metallic = 0.82f;
                    smoothness = 0.84f;
                    break;
                default: // Crimson Dragon
                    primary = new Color(0.76f, 0.12f, 0.18f);
                    accent = new Color(0.96f, 0.78f, 0.24f);
                    emission = new Color(0.20f, 0.03f, 0.04f);
                    metallic = 0.84f;
                    smoothness = 0.86f;
                    break;
            }

            Renderer[] rends = gun.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                Renderer r = rends[i];
                if (r == null) continue;
                // Never tint the gloved FPS tactical hands or tactical watch!
                bool underHands = false;
                for (Transform p = r.transform; p != null && p != gun.transform; p = p.parent)
                {
                    if (p.name.Contains("FPS_TacticalHands") || p.name.Contains("HandRig")) { underHands = true; break; }
                }
                if (underHands) continue;
                string n = r.gameObject.name;
                bool isAccent = n.IndexOf("Optic", System.StringComparison.OrdinalIgnoreCase) >= 0
                                || n.IndexOf("Scope", System.StringComparison.OrdinalIgnoreCase) >= 0
                                || n.IndexOf("Laser", System.StringComparison.OrdinalIgnoreCase) >= 0
                                || n.IndexOf("Muzzle", System.StringComparison.OrdinalIgnoreCase) >= 0
                                || n.IndexOf("Mag", System.StringComparison.OrdinalIgnoreCase) >= 0
                                || (i % 3 == 1);
                Color col = isAccent ? accent : primary;
                Material[] mats = r.materials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
                    if (isAccent && emission.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", emission * 2.2f);
                    }
                }
                r.materials = mats;
            }
        }

        public static GameObject BuildTacticalKnifeModel(Transform parent, float scale = 1f)
        {
            GameObject root = new GameObject("OW_Weapon_KarambitKnife");
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;

            Material gripMat = TacticalArenaMap.TexMat("MAT_KnifeGrip", new Color(0.11f, 0.12f, 0.14f), "metal_brushed", new Vector2(2f, 2f), 0.34f, 0.25f);
            Material ringMat = TacticalArenaMap.TexMat("MAT_KnifeRing", new Color(0.18f, 0.20f, 0.24f), "metal_brushed", new Vector2(1f, 1f), 0.68f, 0.85f);
            Material bladeDark = TacticalArenaMap.TexMat("MAT_KnifeSpine", new Color(0.16f, 0.19f, 0.24f), "metal_brushed", new Vector2(2f, 1f), 0.74f, 0.90f);
            Material bladeEdge = TacticalArenaMap.TexMat("MAT_KnifeEdge", new Color(0.82f, 0.87f, 0.93f), "metal_brushed", new Vector2(2f, 1f), 0.92f, 0.96f);
            Material accentRed = TacticalArenaMap.EmissiveMat(new Color(0.92f, 0.18f, 0.16f), new Color(1.4f, 0.22f, 0.18f));

            void Part(string nm, PrimitiveType pt, Vector3 pos, Vector3 rot, Vector3 sc, Material m)
            {
                GameObject g = GameObject.CreatePrimitive(pt);
                g.name = nm;
                Object.Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = pos;
                g.transform.localRotation = Quaternion.Euler(rot);
                g.transform.localScale = sc;
                Renderer rr = g.GetComponent<Renderer>();
                if (rr != null) { rr.sharedMaterial = m; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            }

            // CS2 Karambit / Tactical Combat Knife silhouette: finger ring, ergonomic curved grip, blood-groove spine & razor bevel!
            Part("Optic_RingOuter", PrimitiveType.Cylinder, new Vector3(0f, -0.068f, -0.048f), new Vector3(0f, 0f, 90f), new Vector3(0.036f, 0.006f, 0.036f), ringMat);
            Part("GripCore", PrimitiveType.Cube, new Vector3(0f, -0.012f, -0.018f), new Vector3(-14f, 0f, 0f), new Vector3(0.018f, 0.095f, 0.028f), gripMat);
            Part("Mag_GripRib1", PrimitiveType.Cube, new Vector3(0f, -0.025f, -0.014f), new Vector3(-14f, 0f, 0f), new Vector3(0.021f, 0.012f, 0.031f), accentRed);
            Part("GuardBolster", PrimitiveType.Cube, new Vector3(0f, 0.036f, 0.004f), new Vector3(-18f, 0f, 0f), new Vector3(0.022f, 0.016f, 0.040f), ringMat);
            // Curved 2-segment Karambit claw blade + polished silver bevel edge
            Part("BladeBase", PrimitiveType.Cube, new Vector3(0f, 0.085f, 0.028f), new Vector3(-26f, 0f, 0f), new Vector3(0.006f, 0.096f, 0.030f), bladeDark);
            Part("Optic_BladeEdge1", PrimitiveType.Cube, new Vector3(0f, 0.084f, 0.039f), new Vector3(-26f, 0f, 0f), new Vector3(0.0035f, 0.094f, 0.010f), bladeEdge);
            Part("BladeTip", PrimitiveType.Cube, new Vector3(0f, 0.146f, 0.072f), new Vector3(-46f, 0f, 0f), new Vector3(0.005f, 0.072f, 0.022f), bladeDark);
            Part("Laser_TipEdge", PrimitiveType.Cube, new Vector3(0f, 0.144f, 0.080f), new Vector3(-46f, 0f, 0f), new Vector3(0.003f, 0.070f, 0.009f), bladeEdge);

            ApplyEquippedPlayerSkin(root);
            return root;
        }
    }

    /// <summary>
    /// Flagship CS:GO-style 1st-Person Weapon Viewmodel attached to the Main Camera in FPS mode:
    /// - Procedural tactical gloved arms &amp; hands gripping handle &amp; foregrip
    /// - Snappy weapon equip/draw pull-up, 3-stage tactical reload (cant -> mag slam -> bolt rack),
    ///   and full CS:GO weapon inspect flourish (F key / HUD button)
    /// - Walk/sprint figure-8 bob, strafe roll banking, crouch tactical cant, jump/landing spring dip,
    ///   inertial look sway, crisp ADS sight alignment, muzzle flash + smoke puff &amp; flying 3D brass shells!
    /// </summary>
    public sealed class TacticalFpsViewmodel : MonoBehaviour
    {
        private Transform _camTf;
        private GameObject _gun;
        private Transform _muzzle;
        private Transform _eject;
        private Transform _leftHandRig;
        private Vector3 _leftHandBaseLocalPos;
        private Quaternion _leftHandBaseLocalRot;
        private Transform _rightHandRig;
        private Vector3 _rightHandBaseLocalPos;
        private Quaternion _rightHandBaseLocalRot;
        private GameObject _flashObj;
        private Light _flashLight;
        private GameObject _throwGrenadeProp;
        private MeshRenderer _throwGrenadeRenderer;
        private TacticalWeaponDef _def;
        private bool _isKnifeMode;
        private float _knifeSlashTimer;
        private float _knifeSlashDuration;
        private bool _knifeHeavyStab;
        private float _wallTuckBlend;

        private float _adsBlend;
        private float _sprintBlend;
        private float _crouchBlend;
        private float _strafeRoll;
        private float _recoilKick;
        private float _recoilYawKick;
        private float _drawTimer;
        private float _inspectTimer;
        private int _actionKind; // 0=none, 1=shotgun pump, 2=sniper bolt
        private float _actionTimer;
        private float _actionDuration;
        private bool _pendingActionShell;
        private float _grenadeThrowTimer;
        private float _landDip;
        private float _landDipVel;
        private float _flashTimer;
        private float _bobPhase;
        private float _breathPhase;
        private Vector2 _swayOffset;

        private Material _brassMat;
        private Material _shotgunShellMat;
        private Material _sleeveMat;
        private Material _gloveMat;
        private Material _skinMat;
        private Material _smokePuffMat;
        private Material _grenadeHeMat;
        private Material _grenadeSmokeMat;
        private Material _grenadeFlashMat;
        private Material _knuckleMat;
        private Material _watchGlowMat;
        private Material _holoDotMat;
        private Material _tritiumMat;

        private struct ShellSlot
        {
            public Transform Tf;
            public MeshRenderer Mr;
            public Vector3 Vel;
            public Vector3 AngVel;
            public float Life;
        }

        private struct PuffSlot
        {
            public Transform Tf;
            public Vector3 Vel;
            public float Life;
            public float MaxLife;
        }

        private readonly ShellSlot[] _shellPool = new ShellSlot[16];
        private int _shellCursor;
        private readonly PuffSlot[] _puffPool = new PuffSlot[10];
        private int _puffCursor;

        public Transform MuzzleTransform => _muzzle;
        public bool IsInspecting => _inspectTimer > 0f;
        public int ActiveActionKind => _actionTimer > 0f ? _actionKind : 0;
        public float ActiveActionPhase01 => (_actionTimer > 0f && _actionDuration > 0.01f)
            ? Mathf.Clamp01(1f - (_actionTimer / _actionDuration))
            : 0f;

        public void TriggerInspect()
        {
            if (_gun == null || !_gun.activeSelf) return;
            _inspectTimer = 2.35f;
        }

        public void CancelInspect()
        {
            _inspectTimer = 0f;
        }

        public void TriggerLandingDip(float strength = 1f)
        {
            _landDipVel = -0.36f * Mathf.Clamp(strength, 0.4f, 1.55f);
        }

        public void TriggerActionCycle(int kind, float duration)
        {
            _actionKind = kind;
            _actionDuration = Mathf.Max(0.18f, duration);
            _actionTimer = _actionDuration;
            _pendingActionShell = kind == 1 || kind == 2;
            _inspectTimer = 0f;
        }

        public void TriggerGrenadeThrow(TacticalGrenadeType type)
        {
            EnsureMaterials();
            _inspectTimer = 0f;
            _grenadeThrowTimer = 0.36f;
            if (_camTf == null) return;
            if (_throwGrenadeProp == null)
            {
                _throwGrenadeProp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(_throwGrenadeProp.GetComponent<Collider>());
                _throwGrenadeProp.name = "FPS_GrenadeTossProp";
                _throwGrenadeProp.transform.SetParent(_camTf, false);
                _throwGrenadeProp.transform.localScale = new Vector3(0.085f, 0.11f, 0.085f);
                _throwGrenadeRenderer = _throwGrenadeProp.GetComponent<MeshRenderer>();
                if (_throwGrenadeRenderer != null)
                    _throwGrenadeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (_throwGrenadeRenderer != null)
            {
                _throwGrenadeRenderer.sharedMaterial = type switch
                {
                    TacticalGrenadeType.He => _grenadeHeMat,
                    TacticalGrenadeType.Smoke => _grenadeSmokeMat,
                    _ => _grenadeFlashMat
                };
            }
            _throwGrenadeProp.SetActive(true);
        }

        public void Equip(TacticalWeaponId id, Transform camTransform, Material flashMat)
        {
            _camTf = camTransform;
            _isKnifeMode = false;
            _knifeSlashTimer = 0f;
            _def = TacticalWeaponCatalog.All[(int)id];
            if (_gun != null) Destroy(_gun);
            if (_flashObj != null) Destroy(_flashObj);
            _leftHandRig = null;
            _rightHandRig = null;
            _actionKind = 0;
            _actionTimer = 0f;
            _pendingActionShell = false;
            _grenadeThrowTimer = 0f;
            if (_throwGrenadeProp != null) _throwGrenadeProp.SetActive(false);

            if (_camTf == null) return;

            EnsureMaterials();

            _gun = TacticalWeaponCatalog.InstantiateConfiguredWeapon(id, _camTf, _def.FpsScale);
            if (_gun != null)
            {
                TacticalWeaponCatalog.ApplyEquippedPlayerSkin(_gun);
                _gun.name = "FPS_Viewmodel_" + id;
                _muzzle = OurWorldModelLibrary.FindPart(_gun.transform, "Part_Muzzle");
                _eject = OurWorldModelLibrary.FindPart(_gun.transform, "Part_Eject");

                AttachFirstPersonSightDots(_gun.transform, id);
                BuildFpsTacticalHands(_gun.transform, _def, isKnife: false);

                // Prevent shadow self-casting artifacts on viewmodel
                foreach (Renderer r in _gun.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            _flashObj = BuildCrossedStarMuzzleFlash(_gun != null ? _gun.transform : _camTf, _muzzle, flashMat, out _flashLight);
            _flashObj.SetActive(false);

            // Snappy CS2 weapon draw / pull-up
            _drawTimer = 0.28f;
            _inspectTimer = 0f;
            _recoilKick = 0f;
            _recoilYawKick = 0f;
        }

        public void EquipKnife(Transform camTransform)
        {
            _camTf = camTransform;
            _isKnifeMode = true;
            _knifeSlashTimer = 0f;
            if (_gun != null) Destroy(_gun);
            if (_flashObj != null) Destroy(_flashObj);
            _leftHandRig = null;
            _rightHandRig = null;
            _muzzle = null;
            _eject = null;
            _actionKind = 0;
            _actionTimer = 0f;
            _pendingActionShell = false;
            _grenadeThrowTimer = 0f;
            if (_throwGrenadeProp != null) _throwGrenadeProp.SetActive(false);
            if (_camTf == null) return;

            EnsureMaterials();
            _gun = TacticalWeaponCatalog.BuildTacticalKnifeModel(_camTf, 1.05f);
            _gun.name = "FPS_Viewmodel_KarambitKnife";
            BuildFpsTacticalHands(_gun.transform, default, isKnife: true);
            _drawTimer = 0.34f;
            _inspectTimer = 0f;
            _recoilKick = 0f;
            _recoilYawKick = 0f;
        }

        public void TriggerKnifeSlash(bool heavyStab)
        {
            _inspectTimer = 0f;
            _knifeHeavyStab = heavyStab;
            _knifeSlashDuration = heavyStab ? 0.44f : 0.28f;
            _knifeSlashTimer = _knifeSlashDuration;
        }

        private void AttachFirstPersonSightDots(Transform gunRoot, TacticalWeaponId id)
        {
            if (gunRoot == null || id == TacticalWeaponId.SniperAwp) return;
            if (id == TacticalWeaponId.SmgMp7 || id == TacticalWeaponId.CarbineM4S)
            {
                Transform holo = OurWorldModelLibrary.FindPart(gunRoot, "Part_Optic_Holo");
                Transform anchor = holo != null ? holo : gunRoot;
                GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(dot.GetComponent<Collider>());
                dot.name = "FPS_HoloReticleDot";
                dot.transform.SetParent(anchor, false);
                dot.transform.localPosition = holo != null ? new Vector3(0f, 0.024f, 0f) : new Vector3(0f, 0.115f, 0.06f);
                dot.transform.localScale = Vector3.one * 0.0055f;
                Renderer r = dot.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = _holoDotMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            }
            else
            {
                GameObject fDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(fDot.GetComponent<Collider>());
                fDot.name = "FPS_TritiumFrontSight";
                fDot.transform.SetParent(gunRoot, false);
                float fy = id == TacticalWeaponId.Pistol9mm ? 0.072f : 0.098f;
                float fz = id == TacticalWeaponId.Pistol9mm ? 0.145f : 0.34f;
                fDot.transform.localPosition = new Vector3(0f, fy, fz);
                fDot.transform.localScale = Vector3.one * 0.0048f;
                Renderer r = fDot.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = _tritiumMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            }
        }

        private static GameObject BuildCrossedStarMuzzleFlash(Transform parent, Transform muzzle, Material flashMat, out Light outLight)
        {
            GameObject root = new GameObject("FPS_MuzzleFlashStar");
            root.transform.SetParent(parent, false);
            if (muzzle != null) root.transform.position = muzzle.position;
            root.transform.localScale = Vector3.one * 0.09f;

            Vector3[] rots = { new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 60f), new Vector3(0f, 0f, 120f) };
            for (int i = 0; i < rots.Length; i++)
            {
                GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(spike.GetComponent<Collider>());
                spike.name = "FlashSpike_" + i;
                spike.transform.SetParent(root.transform, false);
                spike.transform.localRotation = Quaternion.Euler(rots[i]);
                spike.transform.localScale = new Vector3(1.65f, 0.24f, 0.95f);
                MeshRenderer mr = spike.GetComponent<MeshRenderer>();
                if (mr != null && flashMat != null)
                {
                    mr.sharedMaterial = flashMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localScale = new Vector3(0.65f, 0.65f, 1.35f);
            MeshRenderer cmr = core.GetComponent<MeshRenderer>();
            if (cmr != null && flashMat != null)
            {
                cmr.sharedMaterial = flashMat;
                cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            outLight = root.AddComponent<Light>();
            outLight.type = LightType.Point;
            outLight.color = new Color(1f, 0.80f, 0.42f);
            outLight.intensity = 3.2f;
            outLight.range = 4.5f;
            return root;
        }

        private void EnsureMaterials()
        {
            if (_brassMat == null) _brassMat = TacticalArenaMap.Mat(new Color(0.90f, 0.70f, 0.24f), 0.75f, 0.88f);
            if (_shotgunShellMat == null) _shotgunShellMat = TacticalArenaMap.Mat(new Color(0.78f, 0.16f, 0.14f), 0.35f, 0.15f);
            if (_sleeveMat == null) _sleeveMat = TacticalArenaMap.TexMat("MAT_FpsSleeve", new Color(0.11f, 0.16f, 0.24f), "fabric_linen", new Vector2(2.4f, 2.4f), 0.18f, 0.04f);
            if (_gloveMat == null) _gloveMat = TacticalArenaMap.TexMat("MAT_FpsGlove", new Color(0.09f, 0.10f, 0.12f), "fabric_linen", new Vector2(3f, 3f), 0.34f, 0.18f);
            if (_knuckleMat == null) _knuckleMat = TacticalArenaMap.TexMat("MAT_FpsKnuckle", new Color(0.16f, 0.18f, 0.22f), "metal_brushed", new Vector2(2f, 2f), 0.62f, 0.72f);
            if (_watchGlowMat == null) _watchGlowMat = TacticalArenaMap.EmissiveMat(new Color(0.12f, 0.88f, 0.86f), new Color(0.30f, 1.9f, 1.85f));
            if (_holoDotMat == null) _holoDotMat = TacticalArenaMap.EmissiveMat(new Color(1f, 0.18f, 0.16f), new Color(3.4f, 0.38f, 0.30f));
            if (_tritiumMat == null) _tritiumMat = TacticalArenaMap.EmissiveMat(new Color(0.24f, 1f, 0.45f), new Color(0.45f, 2.6f, 0.85f));
            if (_skinMat == null) _skinMat = TacticalArenaMap.Mat(new Color(0.84f, 0.66f, 0.54f), 0.28f, 0.02f);
            if (_smokePuffMat == null) _smokePuffMat = TacticalArenaMap.Mat(new Color(0.82f, 0.85f, 0.88f), 0.08f, 0f);
            if (_grenadeHeMat == null) _grenadeHeMat = TacticalArenaMap.Mat(new Color(0.22f, 0.34f, 0.18f), 0.42f, 0.28f);
            if (_grenadeSmokeMat == null) _grenadeSmokeMat = TacticalArenaMap.Mat(new Color(0.60f, 0.64f, 0.68f), 0.42f, 0.28f);
            if (_grenadeFlashMat == null) _grenadeFlashMat = TacticalArenaMap.Mat(new Color(0.90f, 0.92f, 0.96f), 0.48f, 0.32f);
        }

        private void BuildFpsTacticalHands(Transform gunRoot, TacticalWeaponDef def, bool isKnife)
        {
            GameObject handsRoot = new GameObject("FPS_TacticalHands");
            handsRoot.transform.SetParent(gunRoot, false);

            // Right firing/knife hand: contoured capsule forearm + operator glove + carbon knuckle armor + wrapped fingers
            GameObject rRig = new GameObject("RightHandRig");
            rRig.transform.SetParent(handsRoot.transform, false);
            _rightHandBaseLocalPos = isKnife
                ? new Vector3(0.004f, -0.026f, -0.022f)
                : (def.IsLongGun ? new Vector3(0.012f, -0.058f, -0.105f) : new Vector3(0.008f, -0.052f, -0.055f));
            _rightHandBaseLocalRot = isKnife ? Quaternion.Euler(8f, -8f, 4f) : Quaternion.Euler(14f, -12f, 8f);
            rRig.transform.localPosition = _rightHandBaseLocalPos;
            rRig.transform.localRotation = _rightHandBaseLocalRot;
            _rightHandRig = rRig.transform;

            MakeHandPart(rRig.transform, "RPalm", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.064f, 0.068f, 0.080f), _gloveMat);
            MakeHandPart(rRig.transform, "RKnucklePlate", PrimitiveType.Cube, new Vector3(0.012f, 0.022f, 0.012f), new Vector3(6f, 0f, -8f), new Vector3(0.052f, 0.022f, 0.052f), _knuckleMat);
            MakeHandPart(rRig.transform, "RFingersWrap", PrimitiveType.Capsule, new Vector3(-0.018f, -0.006f, 0.036f), new Vector3(0f, 0f, 82f), new Vector3(0.026f, 0.030f, 0.026f), _gloveMat);
            MakeHandPart(rRig.transform, "RThumb", PrimitiveType.Capsule, new Vector3(-0.034f, 0.024f, 0.020f), new Vector3(72f, 25f, 0f), new Vector3(0.022f, 0.026f, 0.022f), _gloveMat);
            MakeHandPart(rRig.transform, "RCuff", PrimitiveType.Cylinder, new Vector3(0.012f, -0.022f, -0.052f), new Vector3(72f, -16f, 0f), new Vector3(0.072f, 0.024f, 0.068f), _knuckleMat);
            MakeHandPart(rRig.transform, "RForearm", PrimitiveType.Capsule, new Vector3(0.048f, -0.088f, -0.185f), new Vector3(64f, -16f, -10f), new Vector3(0.082f, 0.175f, 0.078f), _sleeveMat);

            // Left support hand + CS2 tactical digital wrist-watch + contoured sleeve
            GameObject lRig = new GameObject("LeftHandRig");
            lRig.transform.SetParent(handsRoot.transform, false);
            _leftHandBaseLocalPos = isKnife
                ? new Vector3(-0.145f, -0.072f, -0.065f)
                : (def.IsLongGun
                    ? new Vector3(-0.028f, -0.042f, Mathf.Clamp(def.ForegripFwd * 0.62f, 0.12f, 0.24f))
                    : new Vector3(-0.024f, -0.056f, -0.048f));
            _leftHandBaseLocalRot = isKnife ? Quaternion.Euler(18f, 32f, -18f) : Quaternion.Euler(10f, 24f, -14f);
            lRig.transform.localPosition = _leftHandBaseLocalPos;
            lRig.transform.localRotation = _leftHandBaseLocalRot;
            _leftHandRig = lRig.transform;

            MakeHandPart(lRig.transform, "LPalm", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.062f, 0.062f, 0.082f), _gloveMat);
            MakeHandPart(lRig.transform, "LKnucklePlate", PrimitiveType.Cube, new Vector3(-0.012f, 0.020f, 0.010f), new Vector3(6f, 0f, 8f), new Vector3(0.050f, 0.020f, 0.050f), _knuckleMat);
            MakeHandPart(lRig.transform, "LFingers", PrimitiveType.Capsule, new Vector3(0.024f, 0.014f, 0.022f), new Vector3(0f, 0f, -74f), new Vector3(0.026f, 0.032f, 0.026f), _gloveMat);
            MakeHandPart(lRig.transform, "LWatchStrap", PrimitiveType.Cylinder, new Vector3(-0.026f, -0.022f, -0.052f), new Vector3(70f, 30f, 0f), new Vector3(0.072f, 0.020f, 0.068f), _knuckleMat);
            MakeHandPart(lRig.transform, "LWatchDial", PrimitiveType.Cylinder, new Vector3(-0.012f, 0.010f, -0.048f), new Vector3(14f, 20f, -24f), new Vector3(0.028f, 0.004f, 0.028f), _watchGlowMat);
            MakeHandPart(lRig.transform, "LForearm", PrimitiveType.Capsule, new Vector3(-0.115f, -0.095f, -0.188f), new Vector3(66f, 34f, 16f), new Vector3(0.082f, 0.180f, 0.078f), _sleeveMat);
        }

        private static void MakeHandPart(Transform parent, string name, PrimitiveType pt, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(pt);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public void SetVisible(bool visible)
        {
            if (_gun != null && _gun.activeSelf != visible) _gun.SetActive(visible);
            if (!visible && _flashObj != null) _flashObj.SetActive(false);
            if (!visible && _throwGrenadeProp != null) _throwGrenadeProp.SetActive(false);
        }

        public void TriggerFireVisual()
        {
            _inspectTimer = 0f;
            float kickWeight = _def.Id switch
            {
                TacticalWeaponId.SniperAwp => 1.55f,
                TacticalWeaponId.Shotgun12G => 1.42f,
                TacticalWeaponId.RifleAk => 1.15f,
                TacticalWeaponId.CarbineM4S => 0.80f,
                TacticalWeaponId.SmgMp7 => 0.72f,
                _ => 0.92f
            };
            _recoilKick = Mathf.Min(1.65f, _recoilKick * 0.35f + kickWeight);
            _recoilYawKick = Random.Range(-1f, 1f) * (_def.IsSuppressed ? 0.55f : 1f);

            if (_flashObj != null && _gun != null && _gun.activeSelf)
            {
                if (_muzzle != null) _flashObj.transform.position = _muzzle.position;
                float flashMin = 0.068f, flashMax = 0.102f;
                float lightInt = 2.9f, lightRange = 4.2f;
                Color lightCol = new Color(1f, 0.80f, 0.42f);
                float dur = 0.040f;

                switch (_def.Id)
                {
                    case TacticalWeaponId.CarbineM4S:
                        flashMin = 0.028f; flashMax = 0.044f;
                        lightInt = 0.85f; lightRange = 2.2f;
                        lightCol = new Color(0.95f, 0.82f, 0.62f);
                        dur = 0.024f;
                        break;
                    case TacticalWeaponId.RifleAk:
                        flashMin = 0.095f; flashMax = 0.138f;
                        lightInt = 3.95f; lightRange = 5.2f;
                        lightCol = new Color(1f, 0.72f, 0.30f);
                        dur = 0.046f;
                        break;
                    case TacticalWeaponId.Shotgun12G:
                    case TacticalWeaponId.SniperAwp:
                        flashMin = 0.115f; flashMax = 0.158f;
                        lightInt = 4.65f; lightRange = 5.8f;
                        lightCol = new Color(1f, 0.76f, 0.34f);
                        dur = 0.052f;
                        break;
                }

                float s = Random.Range(flashMin, flashMax);
                _flashObj.transform.localScale = new Vector3(s, s, s * 1.45f);
                _flashObj.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 180f));
                if (_flashLight != null)
                {
                    _flashLight.intensity = lightInt;
                    _flashLight.range = lightRange;
                    _flashLight.color = lightCol;
                }
                _flashObj.SetActive(true);
                _flashTimer = dur;
            }

            // Pump shotgun and bolt-action sniper eject their casing when racked; semi/auto weapons eject immediately!
            if (_def.Id != TacticalWeaponId.Shotgun12G && _def.Id != TacticalWeaponId.SniperAwp)
            {
                SpawnShellCasing();
            }
            SpawnMuzzleSmokePuff();
        }

        private void SpawnShellCasing()
        {
            if (_gun == null || !_gun.activeInHierarchy || _camTf == null) return;
            EnsureMaterials();
            int idx = _shellCursor;
            _shellCursor = (_shellCursor + 1) % _shellPool.Length;

            ShellSlot slot = _shellPool[idx];
            if (slot.Tf == null)
            {
                GameObject sh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(sh.GetComponent<Collider>());
                sh.name = "BrassShell_Pooled";
                slot.Tf = sh.transform;
                slot.Mr = sh.GetComponent<MeshRenderer>();
                if (slot.Mr != null)
                    slot.Mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            bool isShotgun = _def.Id == TacticalWeaponId.Shotgun12G;
            bool isSniper = _def.Id == TacticalWeaponId.SniperAwp;
            Vector3 pos = _eject != null ? _eject.position : _gun.transform.position + _camTf.right * 0.04f + _camTf.up * 0.05f;
            slot.Tf.position = pos;
            slot.Tf.rotation = _camTf.rotation * Quaternion.Euler(0f, 0f, 90f);
            slot.Tf.localScale = isShotgun
                ? new Vector3(0.012f, 0.023f, 0.012f)
                : (isSniper ? new Vector3(0.010f, 0.025f, 0.010f) : new Vector3(0.008f, 0.017f, 0.008f));
            if (slot.Mr != null)
                slot.Mr.sharedMaterial = isShotgun ? _shotgunShellMat : _brassMat;
            slot.Tf.gameObject.SetActive(true);

            slot.Vel = _camTf.right * Random.Range(1.55f, 2.55f) + _camTf.up * Random.Range(1.0f, 1.8f) - _camTf.forward * Random.Range(0.22f, 0.58f);
            slot.AngVel = new Vector3(Random.Range(-640f, 640f), Random.Range(-640f, 640f), Random.Range(-640f, 640f));
            slot.Life = 0.62f;
            _shellPool[idx] = slot;
        }

        private void SpawnMuzzleSmokePuff()
        {
            if (_gun == null || !_gun.activeInHierarchy || _camTf == null) return;
            EnsureMaterials();
            int idx = _puffCursor;
            _puffCursor = (_puffCursor + 1) % _puffPool.Length;

            PuffSlot slot = _puffPool[idx];
            if (slot.Tf == null)
            {
                GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(puff.GetComponent<Collider>());
                puff.name = "MuzzleSmokePuff_Pooled";
                slot.Tf = puff.transform;
                MeshRenderer mr = puff.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = _smokePuffMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            Vector3 pos = _muzzle != null ? _muzzle.position : _gun.transform.position + _camTf.forward * 0.35f;
            slot.Tf.position = pos;
            slot.Tf.localScale = Vector3.one * (_def.IsSuppressed ? 0.032f : 0.048f);
            slot.Tf.gameObject.SetActive(true);
            slot.Vel = _camTf.forward * (_def.IsSuppressed ? 0.45f : 0.72f) + Vector3.up * 0.46f + _camTf.right * Random.Range(-0.18f, 0.18f);
            slot.MaxLife = _def.IsSuppressed ? 0.20f : 0.28f;
            slot.Life = slot.MaxLife;
            _puffPool[idx] = slot;
        }

        public void UpdateViewmodel(float dt, float moveSpeed, bool isSprinting, bool isAds, float reload01, Vector2 lookDelta,
            float strafeInput = 0f, bool isCrouching = false, float jumpVelY = 0f)
        {
            UpdateShells(dt);
            UpdateMuzzlePuffs(dt);

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && _flashObj != null) _flashObj.SetActive(false);
            }

            if (_gun == null || !_gun.activeSelf) return;

            if (_drawTimer > 0f) _drawTimer = Mathf.Max(0f, _drawTimer - dt);
            if (_knifeSlashTimer > 0f) _knifeSlashTimer = Mathf.Max(0f, _knifeSlashTimer - dt);

            // Dynamic CS2 Wall-Proximity Barrel Tuck so rifle barrels never clip inside close stone walls or Mid Doors!
            float targetWallTuck = 0f;
            if (_camTf != null && !_isKnifeMode)
            {
                if (Physics.Raycast(_camTf.position + _camTf.forward * 0.14f, _camTf.forward, out RaycastHit wHit, 0.56f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (wHit.collider != null && wHit.collider.GetComponentInParent<TacticalBot>() == null && wHit.collider.GetComponentInParent<OurWorld.Player.PlayerFootController>() == null)
                    {
                        targetWallTuck = Mathf.Clamp01(1f - ((wHit.distance - 0.08f) / 0.48f));
                    }
                }
            }
            _wallTuckBlend = Mathf.MoveTowards(_wallTuckBlend, targetWallTuck, dt * 11f);
            if (_actionTimer > 0f)
            {
                _actionTimer = Mathf.Max(0f, _actionTimer - dt);
                float actionU = _actionDuration > 0.01f ? (1f - (_actionTimer / _actionDuration)) : 1f;
                if (_pendingActionShell && actionU >= 0.44f)
                {
                    _pendingActionShell = false;
                    SpawnShellCasing();
                }
                if (_actionTimer <= 0f) _actionKind = 0;
            }
            if (_grenadeThrowTimer > 0f)
            {
                _grenadeThrowTimer = Mathf.Max(0f, _grenadeThrowTimer - dt);
                if (_throwGrenadeProp != null)
                {
                    if (_grenadeThrowTimer <= 0f)
                    {
                        _throwGrenadeProp.SetActive(false);
                    }
                    else
                    {
                        float gu = 1f - (_grenadeThrowTimer / 0.36f);
                        // Pin-pull windup (0..0.38) -> strong forward throw arc (0.38..1.0)
                        if (gu < 0.38f)
                        {
                            float w = gu / 0.38f;
                            _throwGrenadeProp.transform.localPosition = Vector3.Lerp(new Vector3(0.16f, -0.18f, 0.30f), new Vector3(0.22f, -0.05f, 0.24f), w);
                            _throwGrenadeProp.transform.localRotation = Quaternion.Euler(-18f * w, -20f, 14f * w);
                        }
                        else
                        {
                            float t = (gu - 0.38f) / 0.62f;
                            _throwGrenadeProp.transform.localPosition = new Vector3(
                                Mathf.Lerp(0.22f, 0.03f, t),
                                Mathf.Lerp(-0.05f, 0.09f, t) - t * t * 0.06f,
                                Mathf.Lerp(0.24f, 0.92f, t));
                            _throwGrenadeProp.transform.localRotation = Quaternion.Euler(260f * t, -15f, 90f * t);
                        }
                    }
                }
            }
            if (_inspectTimer > 0f)
            {
                if (isAds || isSprinting || reload01 > 0.01f || _drawTimer > 0f || _actionTimer > 0f || _grenadeThrowTimer > 0f) _inspectTimer = 0f;
                else _inspectTimer = Mathf.Max(0f, _inspectTimer - dt);
            }

            _adsBlend = Mathf.MoveTowards(_adsBlend, isAds ? 1f : 0f, dt * 13.5f);
            _sprintBlend = Mathf.MoveTowards(_sprintBlend, (isSprinting && !isAds && reload01 <= 0.01f && _actionTimer <= 0f && _recoilKick < 0.12f) ? 1f : 0f, dt * 9.5f);
            _crouchBlend = Mathf.MoveTowards(_crouchBlend, isCrouching ? 1f : 0f, dt * 8.5f);
            _strafeRoll = Mathf.Lerp(_strafeRoll, Mathf.Clamp(-strafeInput, -1f, 1f) * 4.6f * (1f - _adsBlend * 0.72f), 1f - Mathf.Exp(-12f * dt));
            _recoilKick = Mathf.MoveTowards(_recoilKick, 0f, dt * 10.5f);
            _recoilYawKick = Mathf.MoveTowards(_recoilYawKick, 0f, dt * 9f);

            // Spring physics for jump / landing dip
            _landDipVel += (-_landDip * 88f - _landDipVel * 12.5f) * dt;
            _landDip = Mathf.Clamp(_landDip + _landDipVel * dt, -0.078f, 0.045f);
            float airLag = Mathf.Clamp(-jumpVelY * 0.0052f, -0.036f, 0.036f);

            // Subtle breathing idle sway + inertial mouse/touch look sway
            _breathPhase += dt * (isCrouching ? 1.35f : 1.75f);
            float breathScale = (1f - Mathf.Clamp01(moveSpeed / 2.2f)) * (1f - _adsBlend * 0.72f) * (isCrouching ? 0.55f : 1f);
            float breathX = Mathf.Sin(_breathPhase * 0.85f) * 0.0022f * breathScale;
            float breathY = Mathf.Cos(_breathPhase * 1.45f) * 0.0028f * breathScale;

            Vector2 targetSway = new Vector2(Mathf.Clamp(-lookDelta.x * 0.0028f, -0.025f, 0.025f), Mathf.Clamp(-lookDelta.y * 0.0022f, -0.021f, 0.021f));
            targetSway *= (1f - _adsBlend * 0.78f);
            _swayOffset = Vector2.Lerp(_swayOffset, targetSway, 1f - Mathf.Exp(-13f * dt));

            // Walk / Sprint rhythmic figure-8 viewmodel bob
            float bobMag = Mathf.Clamp01(moveSpeed / 5.5f) * (1f - _adsBlend * 0.84f);
            if (moveSpeed > 0.25f)
            {
                _bobPhase += dt * Mathf.Lerp(7.8f, 13.4f, Mathf.Clamp01(moveSpeed / 6.5f));
            }
            float bobX = Mathf.Cos(_bobPhase) * 0.0145f * bobMag + breathX;
            float bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.0125f * bobMag + breathY;

            // Equip / draw curve + grenade-throw weapon dip
            float drawU = _drawTimer > 0f ? (_drawTimer / 0.28f) : 0f;
            float drawEase = drawU * drawU;
            float throwDip = _grenadeThrowTimer > 0f ? Mathf.Sin((1f - _grenadeThrowTimer / 0.36f) * Mathf.PI) : 0f;
            Vector3 drawOffset = new Vector3(0.04f, -0.22f, -0.06f) * drawEase + new Vector3(-0.06f, -0.20f, -0.05f) * throwDip;

            // Weapon-Specific Seamless CS:GO Reload & Action (Pump / Bolt) Animations
            Vector3 reloadOffset = Vector3.zero;
            float reloadPitch = 0f, reloadYaw = 0f, reloadRoll = 0f;
            Vector3 leftHandExtra = Vector3.zero;
            Vector3 leftHandEulerExtra = Vector3.zero;
            Vector3 rightHandExtra = Vector3.zero;
            Vector3 rightHandEulerExtra = Vector3.zero;

            if (reload01 > 0.005f)
            {
                float r = Mathf.Clamp01(reload01);
                float env = Mathf.Sin(r * Mathf.PI);

                if (_def.Id == TacticalWeaponId.Shotgun12G)
                {
                    // Shotgun shell-by-shell bottom-port feeding (0..0.78) + forend pump rack (0.78..1.0)
                    float feedPulse = r < 0.78f ? Mathf.Sin(Mathf.Repeat((r / 0.78f) * 3f, 1f) * Mathf.PI) : 0f;
                    float pumpPulse = r >= 0.78f ? Mathf.Sin(((r - 0.78f) / 0.22f) * Mathf.PI) : 0f;
                    reloadOffset = new Vector3(-0.030f * env, -0.055f * env + 0.022f * feedPulse, -0.025f * env - 0.034f * pumpPulse);
                    reloadPitch = 18f * env - 6f * feedPulse + 8f * pumpPulse;
                    reloadYaw = 18f * env;
                    reloadRoll = -36f * env + 14f * pumpPulse;

                    if (r < 0.78f)
                    {
                        float toPort = Mathf.Sin(Mathf.Clamp01(r / 0.78f) * Mathf.PI);
                        leftHandExtra = new Vector3(0.015f, -0.095f + 0.058f * feedPulse, -0.105f + 0.022f * feedPulse) * Mathf.Max(toPort, feedPulse);
                        leftHandEulerExtra = new Vector3(-24f * feedPulse, -12f, 22f);
                    }
                    else
                    {
                        leftHandExtra = new Vector3(0f, -0.006f, -0.095f) * pumpPulse;
                    }
                }
                else if (_def.Id == TacticalWeaponId.SniperAwp)
                {
                    // AWP box mag swap (0..0.68) -> right-hand bolt lift & pull (0.68..1.0)
                    float magSwap = r < 0.68f ? Mathf.Sin((r / 0.68f) * Mathf.PI) : 0f;
                    float magSlam = (r > 0.44f && r < 0.68f) ? Mathf.Sin(((r - 0.44f) / 0.24f) * Mathf.PI) : 0f;
                    float boltPhase = r >= 0.68f ? ((r - 0.68f) / 0.32f) : 0f;
                    float boltPull = r >= 0.68f ? Mathf.Sin(boltPhase * Mathf.PI) : 0f;

                    reloadOffset = new Vector3(-0.038f * env, -0.082f * env + 0.026f * magSlam, -0.032f * env - 0.035f * boltPull);
                    reloadPitch = 19f * env - 8f * magSlam + 7f * boltPull;
                    reloadYaw = 12f * env - 6f * boltPull;
                    reloadRoll = -28f * env - 10f * boltPull;

                    leftHandExtra = new Vector3(-0.016f, -0.135f * magSwap + 0.035f * magSlam, -0.085f * magSwap);
                    rightHandExtra = new Vector3(0.028f, 0.056f, -0.086f) * boltPull;
                    rightHandEulerExtra = new Vector3(-22f, 14f, -28f) * boltPull;
                }
                else
                {
                    // Seamless 3-stage Rifle / SMG / Pistol reload: no freeze between mag slam and charging handle!
                    float magOut = r < 0.42f ? Mathf.Sin((r / 0.42f) * Mathf.PI) : 0f;
                    float magIn = (r >= 0.36f && r < 0.72f) ? Mathf.Sin(((r - 0.36f) / 0.36f) * Mathf.PI) : 0f;
                    float boltRack = r >= 0.68f ? Mathf.Sin(((r - 0.68f) / 0.32f) * Mathf.PI) : 0f;

                    reloadOffset = new Vector3(-0.042f * env, -0.088f * env + 0.030f * magIn, -0.034f * env - 0.028f * boltRack);
                    reloadPitch = 21f * env - 10f * magIn - 6f * boltRack;
                    reloadYaw = 14f * env - 8f * boltRack;
                    reloadRoll = -33f * env + 11f * boltRack;

                    Vector3 magOutOffset = new Vector3(-0.022f, -0.155f, -0.068f);
                    Vector3 magWellOffset = new Vector3(-0.010f, -0.058f, -0.052f);
                    Vector3 boltHandleOffset = new Vector3(0.014f, 0.042f, -0.088f);

                    if (r < 0.42f)
                    {
                        leftHandExtra = magOutOffset * magOut;
                    }
                    else if (r < 0.70f)
                    {
                        float u = (r - 0.42f) / 0.28f;
                        float s = Mathf.SmoothStep(0f, 1f, u);
                        leftHandExtra = Vector3.Lerp(magOutOffset * 0.65f, magWellOffset, Mathf.Sin(s * Mathf.PI * 0.5f))
                                        + new Vector3(0f, 0.024f * magIn, 0f);
                    }
                    else
                    {
                        float u = (r - 0.70f) / 0.30f;
                        float arch = Mathf.Sin(u * Mathf.PI);
                        leftHandExtra = Vector3.Lerp(magWellOffset * (1f - u), Vector3.zero, u) + boltHandleOffset * arch;
                        leftHandEulerExtra = new Vector3(-16f, -10f, 18f) * arch;
                    }
                }
            }
            else if (_actionTimer > 0f)
            {
                // Post-shot Shotgun Pump (kind=1) or AWP Bolt-Action Rack (kind=2)
                float u = _actionDuration > 0.01f ? Mathf.Clamp01(1f - (_actionTimer / _actionDuration)) : 1f;
                float pulse = Mathf.Sin(u * Mathf.PI);
                if (_actionKind == 1)
                {
                    reloadOffset = new Vector3(-0.014f, 0.012f, -0.036f) * pulse;
                    reloadPitch = 9.5f * pulse;
                    reloadYaw = 6f * pulse;
                    reloadRoll = -15f * pulse;
                    leftHandExtra = new Vector3(0f, -0.006f, -0.098f) * pulse;
                }
                else if (_actionKind == 2)
                {
                    float lift = Mathf.Sin(Mathf.Clamp01(u * 1.35f) * Mathf.PI);
                    reloadOffset = new Vector3(-0.020f, -0.015f, -0.032f) * pulse;
                    reloadPitch = 8.5f * pulse;
                    reloadYaw = 5f * pulse;
                    reloadRoll = -20f * pulse;
                    rightHandExtra = new Vector3(0.030f * lift, 0.058f * lift, -0.092f * pulse);
                    rightHandEulerExtra = new Vector3(-24f, 16f, -30f) * pulse;
                }
            }

            if (_leftHandRig != null)
            {
                _leftHandRig.localPosition = _leftHandBaseLocalPos + leftHandExtra;
                _leftHandRig.localRotation = _leftHandBaseLocalRot * Quaternion.Euler(leftHandEulerExtra);
            }
            if (_rightHandRig != null)
            {
                _rightHandRig.localPosition = _rightHandBaseLocalPos + rightHandExtra;
                _rightHandRig.localRotation = _rightHandBaseLocalRot * Quaternion.Euler(rightHandEulerExtra);
            }

            // CS2 Weapon / Karambit Inspect flourish & Knife Slash choreography
            Vector3 inspectOffset = Vector3.zero;
            float inspectPitch = 0f, inspectYaw = 0f, inspectRoll = 0f;
            if (_inspectTimer > 0f)
            {
                float u = 1f - (_inspectTimer / 2.35f);
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Min(u * 4f, (1f - u) * 4f));
                if (_isKnifeMode)
                {
                    inspectOffset = new Vector3(-0.04f, 0.03f, 0.03f) * env;
                    inspectPitch = Mathf.Sin(u * Mathf.PI * 4f) * 180f * env;
                    inspectRoll = 24f * env;
                }
                else
                {
                    float sideFlip = Mathf.Sin(u * Mathf.PI * 2f);
                    inspectOffset = new Vector3(-0.085f, 0.025f, 0.04f) * env;
                    inspectPitch = -8f * env;
                    inspectYaw = (-36f + sideFlip * 22f) * env;
                    inspectRoll = (28f + sideFlip * 18f) * env;
                }
            }

            Vector3 knifeSlashOff = Vector3.zero;
            float knifePitch = 0f, knifeYaw = 0f, knifeRoll = 0f;
            if (_isKnifeMode)
            {
                if (_drawTimer > 0f)
                {
                    float du = 1f - (_drawTimer / 0.34f);
                    knifePitch = (1f - du) * 360f;
                }
                if (_knifeSlashTimer > 0f && _knifeSlashDuration > 0.01f)
                {
                    float ku = 1f - (_knifeSlashTimer / _knifeSlashDuration);
                    float arc = Mathf.Sin(ku * Mathf.PI);
                    if (_knifeHeavyStab)
                    {
                        knifeSlashOff = new Vector3(-0.045f * arc, 0.02f * arc, 0.165f * arc);
                        knifePitch = 52f * arc;
                        knifeYaw = -22f * arc;
                    }
                    else
                    {
                        float sweep = Mathf.Lerp(0.10f, -0.14f, ku) * arc;
                        knifeSlashOff = new Vector3(sweep, 0.018f * arc, 0.105f * arc);
                        knifePitch = 34f * arc;
                        knifeYaw = Mathf.Lerp(32f, -48f, ku) * arc;
                        knifeRoll = -42f * arc;
                    }
                }
            }

            Vector3 hipPos = _isKnifeMode ? new Vector3(0.19f, -0.16f, 0.35f) : _def.FpsHipPos;
            Vector3 adsPos = _isKnifeMode ? hipPos : _def.FpsAdsPos;
            Vector3 basePos = Vector3.Lerp(hipPos, adsPos, _adsBlend);
            Vector3 crouchOffset = new Vector3(-0.014f, -0.010f, 0.010f) * _crouchBlend * (1f - _adsBlend);
            Vector3 sprintOffset = (_isKnifeMode ? new Vector3(-0.022f, -0.018f, 0.018f) : new Vector3(-0.058f, -0.056f, -0.028f)) * _sprintBlend;
            Vector3 wallTuckOffset = new Vector3(-0.024f, 0.032f, -0.135f) * _wallTuckBlend;
            Vector3 recoilOffset = new Vector3(0.004f * _recoilYawKick, 0.010f * _recoilKick, -0.064f * _recoilKick);

            _gun.transform.localPosition = basePos + crouchOffset + sprintOffset + wallTuckOffset + recoilOffset + reloadOffset + drawOffset + inspectOffset + knifeSlashOff
                + new Vector3(_swayOffset.x + bobX, _swayOffset.y - bobY + _landDip + airLag, 0f);

            float pitchRot = -_recoilKick * 8.8f + reloadPitch + _sprintBlend * (_isKnifeMode ? 8f : 13.5f) - _wallTuckBlend * 15f + drawEase * 32f + throwDip * 28f + inspectPitch + knifePitch;
            float yawRot = -_sprintBlend * (_isKnifeMode ? 14f : 30f) + _swayOffset.x * 95f + _recoilYawKick * 2.4f + reloadYaw + inspectYaw + knifeYaw;
            float rollRot = _sprintBlend * (_isKnifeMode ? 10f : 18.5f) + _strafeRoll + (_crouchBlend * 6.0f * (1f - _adsBlend)) + reloadRoll - drawEase * 18f + inspectRoll + knifeRoll;
            _gun.transform.localRotation = Quaternion.Euler(pitchRot, yawRot, rollRot);
        }

        private void UpdateShells(float dt)
        {
            for (int i = 0; i < _shellPool.Length; i++)
            {
                ShellSlot s = _shellPool[i];
                if (s.Tf == null || s.Life <= 0f) continue;
                s.Life -= dt;
                if (s.Life <= 0f)
                {
                    s.Tf.gameObject.SetActive(false);
                    _shellPool[i] = s;
                    continue;
                }
                s.Vel += Vector3.down * 9.8f * dt;
                s.Tf.position += s.Vel * dt;
                s.Tf.Rotate(s.AngVel * dt, Space.Self);
                _shellPool[i] = s;
            }
        }

        private void UpdateMuzzlePuffs(float dt)
        {
            for (int i = 0; i < _puffPool.Length; i++)
            {
                PuffSlot p = _puffPool[i];
                if (p.Tf == null || p.Life <= 0f) continue;
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    p.Tf.gameObject.SetActive(false);
                    _puffPool[i] = p;
                    continue;
                }
                float u = 1f - (p.Life / Mathf.Max(0.01f, p.MaxLife));
                p.Tf.position += p.Vel * dt;
                p.Tf.localScale = Vector3.one * Mathf.Lerp(0.04f, 0.145f, u) * (1f - u * 0.55f);
                _puffPool[i] = p;
            }
        }

        public void ClearAll()
        {
            if (_gun != null) Destroy(_gun);
            if (_flashObj != null) Destroy(_flashObj);
            if (_throwGrenadeProp != null) Destroy(_throwGrenadeProp);
            for (int i = 0; i < _shellPool.Length; i++)
            {
                if (_shellPool[i].Tf != null) Destroy(_shellPool[i].Tf.gameObject);
                _shellPool[i] = default;
            }
            for (int i = 0; i < _puffPool.Length; i++)
            {
                if (_puffPool[i].Tf != null) Destroy(_puffPool[i].Tf.gameObject);
                _puffPool[i] = default;
            }
            _gun = null;
            _flashObj = null;
            _throwGrenadeProp = null;
            _throwGrenadeRenderer = null;
            _muzzle = null;
            _eject = null;
            _leftHandRig = null;
            _rightHandRig = null;
        }

        private void OnDestroy() => ClearAll();
    }

    /// <summary>
    /// Active CS:GO Smoke Cloud volume: blocks both visual sightlines and bot raycast vision for 14 seconds!
    /// </summary>
    public sealed class TacticalSmokeCloud : MonoBehaviour
    {
        public static readonly List<TacticalSmokeCloud> ActiveClouds = new List<TacticalSmokeCloud>(8);

        private float _life = 16f;
        private float _age;
        private readonly List<Transform> _puffs = new List<Transform>(16);
        private readonly List<Vector3> _baseOffsets = new List<Vector3>(16);
        private readonly float[] _bulletCarveTimers = new float[16];
        private float _heDisperseTimer;
        private float _radius = 4.6f;

        public Vector3 Center => transform.position + Vector3.up * 1.45f;
        public float Radius => _radius;
        public bool IsDispersedByExplosion => _heDisperseTimer > 0.65f;

        public static TacticalSmokeCloud Spawn(Vector3 worldPos, Transform parent)
        {
            GameObject go = new GameObject("TacticalSmokeCloud");
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            return go.AddComponent<TacticalSmokeCloud>();
        }

        private void OnEnable() => ActiveClouds.Add(this);
        private void OnDisable() => ActiveClouds.Remove(this);

        private void Start()
        {
            Material smokeCoreMat = TacticalArenaMap.Mat(new Color(0.80f, 0.83f, 0.87f, 1f), 0.04f);
            Material smokeOuterMat = TacticalArenaMap.Mat(new Color(0.86f, 0.89f, 0.92f, 0.98f), 0.05f);
            Vector3[] offsets =
            {
                new Vector3(0f, 1.35f, 0f),
                new Vector3(-1.65f, 1.15f, 0.95f), new Vector3(1.65f, 1.15f, -0.90f),
                new Vector3(1.30f, 1.25f, 1.45f), new Vector3(-1.35f, 1.20f, -1.35f),
                new Vector3(-1.90f, 1.05f, -0.15f), new Vector3(1.85f, 1.05f, 0.30f),
                new Vector3(0.15f, 1.10f, 1.85f), new Vector3(-0.20f, 1.10f, -1.80f),
                new Vector3(0f, 2.55f, 0.25f), new Vector3(-1.10f, 2.25f, -0.65f),
                new Vector3(1.10f, 2.20f, 0.55f), new Vector3(-0.65f, 2.30f, 0.95f),
                new Vector3(0.70f, 2.25f, -0.95f)
            };
            for (int i = 0; i < offsets.Length; i++)
            {
                GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(sp.GetComponent<Collider>());
                sp.transform.SetParent(transform, false);
                sp.transform.localPosition = offsets[i];
                sp.transform.localScale = Vector3.one * 0.2f;
                MeshRenderer mr = sp.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = (i < 5) ? smokeCoreMat : smokeOuterMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                _puffs.Add(sp.transform);
                _baseOffsets.Add(offsets[i]);
            }
            GameFeelAudio.PlaySprayPaintHiss();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            _life -= dt;
            if (_heDisperseTimer > 0f) _heDisperseTimer = Mathf.Max(0f, _heDisperseTimer - dt);
            if (_life <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            float grow = Mathf.Clamp01(_age / 0.85f);
            float shrink = Mathf.Clamp01(_life / 1.8f);
            float scale = Mathf.SmoothStep(0.18f, 3.20f, grow) * shrink;
            float heBlow = _heDisperseTimer > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_heDisperseTimer / 1.25f)) : 0f;

            for (int i = 0; i < _puffs.Count; i++)
            {
                if (_bulletCarveTimers[i] > 0f) _bulletCarveTimers[i] = Mathf.Max(0f, _bulletCarveTimers[i] - dt);
                if (_puffs[i] == null) continue;
                float phase = Time.time * 1.45f + i * 1.17f;
                float wobble = 1f + 0.07f * Mathf.Sin(phase);
                float sizeWeight = (i == 0) ? 1.26f : (i < 9 ? 1.02f : 0.88f);
                float carveShrink = _bulletCarveTimers[i] > 0f ? Mathf.Lerp(1f, 0.34f, Mathf.Clamp01(_bulletCarveTimers[i] / 0.35f)) : 1f;
                float blastShrink = Mathf.Lerp(1f, i == 0 ? 0.12f : 0.28f, heBlow);
                _puffs[i].localScale = Vector3.one * (scale * wobble * sizeWeight * carveShrink * blastShrink);

                Vector3 drift = new Vector3(Mathf.Sin(phase * 0.7f) * 0.14f, Mathf.Cos(phase * 0.55f) * 0.08f, Mathf.Cos(phase * 0.65f) * 0.14f);
                Vector3 radialOut = _baseOffsets[i];
                radialOut.y *= 0.45f;
                Vector3 blastOffset = radialOut * (heBlow * 1.45f);
                _puffs[i].localPosition = _baseOffsets[i] * Mathf.Lerp(0.45f, 1.05f, grow) + drift + blastOffset;
            }
        }

        /// <summary>CS2 Volumetric Smoke Bullet Carve: bullets briefly punch a tunnel through nearby smoke puffs!</summary>
        public static void PunchBulletRay(Vector3 a, Vector3 b)
        {
            if (ActiveClouds.Count == 0) return;
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-4f) return;

            for (int cIdx = 0; cIdx < ActiveClouds.Count; cIdx++)
            {
                TacticalSmokeCloud c = ActiveClouds[cIdx];
                if (c == null || c._age < 0.25f) continue;
                float ct = Mathf.Clamp01(Vector3.Dot(c.Center - a, ab) / lenSq);
                if (((a + ab * ct) - c.Center).sqrMagnitude > (c._radius + 1.5f) * (c._radius + 1.5f)) continue;

                for (int i = 0; i < c._puffs.Count; i++)
                {
                    Transform p = c._puffs[i];
                    if (p == null) continue;
                    float pt = Mathf.Clamp01(Vector3.Dot(p.position - a, ab) / lenSq);
                    Vector3 closest = a + ab * pt;
                    if ((p.position - closest).sqrMagnitude <= 1.35f * 1.35f)
                    {
                        c._bulletCarveTimers[i] = Mathf.Max(c._bulletCarveTimers[i], 0.72f);
                    }
                }
            }
        }

        /// <summary>CS2 Volumetric Smoke HE Dispersion: an HE Frag blast blows open nearby smoke for ~3 seconds!</summary>
        public static int DisperseFromExplosion(Vector3 blastWorldPos, float maxDist = 6.8f)
        {
            int count = 0;
            for (int i = 0; i < ActiveClouds.Count; i++)
            {
                TacticalSmokeCloud c = ActiveClouds[i];
                if (c == null) continue;
                if ((c.Center - blastWorldPos).sqrMagnitude <= maxDist * maxDist)
                {
                    c._heDisperseTimer = 3.15f;
                    count++;
                }
            }
            return count;
        }

        /// <summary>Returns true if segment A->B intersects any active non-dispersed smoke cloud (blocks bot & auto-fire vision!).</summary>
        public static bool BlocksLineOfSight(Vector3 a, Vector3 b)
        {
            for (int i = 0; i < ActiveClouds.Count; i++)
            {
                TacticalSmokeCloud c = ActiveClouds[i];
                if (c == null || c._age < 0.35f || c.IsDispersedByExplosion) continue;
                Vector3 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                if (lenSq < 1e-4f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(c.Center - a, ab) / lenSq);
                Vector3 closest = a + ab * t;
                if ((closest - c.Center).sqrMagnitude <= c._radius * c._radius) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Arcing, wall-bouncing CS:GO utility projectile (HE Frag Grenade, Smoke Grenade, Flashbang).
    /// </summary>
    public sealed class TacticalGrenadeProjectile : MonoBehaviour
    {
        private TacticalArenaMatch _match;
        private TacticalGrenadeType _type;
        private Transform _ignoreOwner;
        private Vector3 _vel;
        private float _fuse;
        private float _age;
        private bool _detonated;

        public static void Throw(TacticalArenaMatch match, TacticalGrenadeType type, Vector3 origin, Vector3 velocity, Transform ignoreOwner = null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = "TacticalGrenade_" + type;
            go.transform.SetParent(match.transform, true);
            go.transform.position = origin;
            go.transform.localScale = type == TacticalGrenadeType.He
                ? new Vector3(0.115f, 0.085f, 0.115f)
                : new Vector3(0.095f, 0.115f, 0.095f);

            Color col = type switch
            {
                TacticalGrenadeType.He => new Color(0.22f, 0.34f, 0.18f),
                TacticalGrenadeType.Smoke => new Color(0.60f, 0.64f, 0.68f),
                _ => new Color(0.92f, 0.92f, 0.96f)
            };
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = TacticalArenaMap.Mat(col, 0.45f, 0.3f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            TacticalGrenadeProjectile p = go.AddComponent<TacticalGrenadeProjectile>();
            p._match = match;
            p._type = type;
            p._ignoreOwner = ignoreOwner;
            p._vel = velocity;
            p._fuse = type == TacticalGrenadeType.Flash ? 1.25f : (type == TacticalGrenadeType.Smoke ? 1.45f : 1.75f);
            GameFeelAudio.PlaySlideWhoosh();
        }

        private void Update()
        {
            if (_detonated || _match == null) return;
            float dt = Time.deltaTime;
            _age += dt;
            _fuse -= dt;

            _vel += Vector3.down * 15.5f * dt;
            Vector3 step = _vel * dt;
            float dist = step.magnitude;
            bool groundedRoll = false;
            if (dist > 0.0005f)
            {
                if (Physics.SphereCast(transform.position, 0.07f, step / dist, out RaycastHit hit, dist + 0.04f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool hitThrowerSelf = _age < 0.18f && _ignoreOwner != null && hit.collider.transform.IsChildOf(_ignoreOwner);
                    if (!hitThrowerSelf)
                    {
                        bool hitBody = hit.collider.GetComponentInParent<TacticalBot>() != null
                                       || hit.collider.GetComponent<CharacterController>() != null;
                        transform.position = hit.point + hit.normal * 0.08f;
                        float restitution = hitBody ? 0.28f : 0.46f;
                        _vel = Vector3.Reflect(_vel, hit.normal) * restitution;

                        if (hit.normal.y > 0.72f && Mathf.Abs(_vel.y) < 1.35f)
                        {
                            _vel.y = 0f;
                            _vel.x *= Mathf.Max(0f, 1f - 3.8f * dt);
                            _vel.z *= Mathf.Max(0f, 1f - 3.8f * dt);
                            groundedRoll = true;
                        }
                        else if (_vel.magnitude > 1.8f)
                        {
                            if (hitBody) GameFeelAudio.PlayHeavyCrateThud();
                            else GameFeelAudio.PlaySteelPlatePing(1);
                        }
                    }
                    else
                    {
                        transform.position += step;
                    }
                }
                else
                {
                    transform.position += step;
                }
            }

            float spin = Mathf.Clamp(_vel.magnitude * 65f, groundedRoll ? 0f : 40f, 420f);
            transform.Rotate(spin * dt, spin * 0.65f * dt, 0f, Space.Self);

            if (_fuse <= 0f)
            {
                _detonated = true;
                _match.OnGrenadeDetonated(_type, transform.position);
                Destroy(gameObject);
            }
        }
    }
}
