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
                NameTr = "USP 9mm Tabanca", NameEn = "USP 9mm Pistol", TagTr = "Hızlı · Bedava", TagEn = "Fast · Free",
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
                NameTr = "Nova 12G Pompalı", NameEn = "Nova 12G Shotgun", TagTr = "Yakın Mesafe · 8 Saçma", TagEn = "Close Quarters · 8 Pellets",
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
                NameTr = "MP7 Taktik SMG", NameEn = "MP7 Tactical SMG", TagTr = "Seri Koşu Ateşi · 30 Mermi", TagEn = "Run & Gun · 30 Rds",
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
                NameTr = "AK-47 Ağır Tüfek", NameEn = "AK-47 Heavy Rifle", TagTr = "Tek Kafa Vuruşu · Yüksek Hasar", TagEn = "1-Tap Headshot · High Damage",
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
                NameTr = "M4A1-S Susturuculu", NameEn = "M4A1-S Suppressed", TagTr = "Lazer İsabet · Susturuculu", TagEn = "Laser Accuracy · Suppressed",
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
                NameTr = "AWP 8x Sniper", NameEn = "AWP 8x Sniper", TagTr = "Tek Atış · 8x Dürbün", TagEn = "1-Shot Kill · 8x Scope",
                Price = 4750, MagSize = 5, Damage = 130f, HeadshotMult = 4.0f, FireInterval = 1.08f, ReloadTime = 2.05f,
                RecoilPitch = 3.5f, RecoilYaw = 0.45f, HipSpreadDeg = 3.4f, AdsSpreadDeg = 0.04f,
                AdsFov = 17f, AdsSensScale = 0.24f, MoveSpeedMult = 0.88f,
                IsFullAuto = false, IsLongGun = true, IsSuppressed = false, UsesScope = true, Pellets = 1, ForegripFwd = 0.32f,
                Scale = Vector3.one * 1.06f,
                FpsHipPos = new Vector3(0.24f, -0.22f, 0.38f), FpsAdsPos = new Vector3(0.0f, -0.135f, 0.26f), FpsScale = Vector3.one * 0.96f
            }
        };

        public static readonly int[] GrenadePrice = { 300, 300, 200 };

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
                // Never tint the gloved FPS tactical hands!
                if (r.transform.parent != null && (r.transform.parent.name.Contains("HandRig") || r.gameObject.name.Contains("Sleeve") || r.gameObject.name.Contains("Palm") || r.gameObject.name.Contains("Glove")))
                    continue;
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
        private GameObject _flashObj;
        private Light _flashLight;
        private TacticalWeaponDef _def;

        private float _adsBlend;
        private float _sprintBlend;
        private float _crouchBlend;
        private float _strafeRoll;
        private float _recoilKick;
        private float _recoilYawKick;
        private float _drawTimer;
        private float _inspectTimer;
        private float _landDip;
        private float _landDipVel;
        private float _flashTimer;
        private float _bobPhase;
        private Vector2 _swayOffset;

        private Material _brassMat;
        private Material _sleeveMat;
        private Material _gloveMat;
        private Material _skinMat;
        private Material _smokePuffMat;
        private readonly List<(Transform tf, Vector3 vel, Vector3 angVel, float life)> _shells = new List<(Transform, Vector3, Vector3, float)>(16);
        private readonly List<(Transform tf, Vector3 vel, float life, float maxLife)> _muzzlePuffs = new List<(Transform, Vector3, float, float)>(10);

        public Transform MuzzleTransform => _muzzle;
        public bool IsInspecting => _inspectTimer > 0f;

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
            _landDipVel = -0.34f * Mathf.Clamp(strength, 0.4f, 1.5f);
        }

        public void Equip(TacticalWeaponId id, Transform camTransform, Material flashMat)
        {
            _camTf = camTransform;
            _def = TacticalWeaponCatalog.All[(int)id];
            if (_gun != null) Destroy(_gun);
            if (_flashObj != null) Destroy(_flashObj);
            _leftHandRig = null;

            if (_camTf == null) return;

            EnsureMaterials();

            _gun = TacticalWeaponCatalog.InstantiateConfiguredWeapon(id, _camTf, _def.FpsScale);
            if (_gun != null)
            {
                TacticalWeaponCatalog.ApplyEquippedPlayerSkin(_gun);
                _gun.name = "FPS_Viewmodel_" + id;
                _muzzle = OurWorldModelLibrary.FindPart(_gun.transform, "Part_Muzzle");
                _eject = OurWorldModelLibrary.FindPart(_gun.transform, "Part_Eject");

                BuildFpsTacticalHands(_gun.transform, _def);

                // Prevent shadow self-casting artifacts on viewmodel
                foreach (Renderer r in _gun.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            _flashObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(_flashObj.GetComponent<Collider>());
            _flashObj.name = "FPS_MuzzleFlash";
            _flashObj.transform.SetParent(_gun != null ? _gun.transform : _camTf, false);
            _flashObj.transform.localScale = Vector3.one * 0.085f;
            if (_muzzle != null) _flashObj.transform.position = _muzzle.position;
            MeshRenderer mr = _flashObj.GetComponent<MeshRenderer>();
            if (mr != null && flashMat != null) mr.sharedMaterial = flashMat;
            _flashLight = _flashObj.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.color = new Color(1f, 0.80f, 0.42f);
            _flashLight.intensity = 3.2f;
            _flashLight.range = 4.5f;
            _flashObj.SetActive(false);

            // Snappy CS:GO weapon draw / pull-up
            _drawTimer = 0.28f;
            _inspectTimer = 0f;
            _recoilKick = 0f;
            _recoilYawKick = 0f;
        }

        private void EnsureMaterials()
        {
            if (_brassMat == null) _brassMat = TacticalArenaMap.Mat(new Color(0.90f, 0.70f, 0.24f), 0.75f, 0.88f);
            if (_sleeveMat == null) _sleeveMat = TacticalArenaMap.Mat(new Color(0.11f, 0.16f, 0.24f), 0.22f, 0.06f);
            if (_gloveMat == null) _gloveMat = TacticalArenaMap.Mat(new Color(0.09f, 0.10f, 0.12f), 0.35f, 0.22f);
            if (_skinMat == null) _skinMat = TacticalArenaMap.Mat(new Color(0.84f, 0.66f, 0.54f), 0.28f, 0.02f);
            if (_smokePuffMat == null) _smokePuffMat = TacticalArenaMap.Mat(new Color(0.82f, 0.85f, 0.88f), 0.08f, 0f);
        }

        private void BuildFpsTacticalHands(Transform gunRoot, TacticalWeaponDef def)
        {
            GameObject handsRoot = new GameObject("FPS_TacticalHands");
            handsRoot.transform.SetParent(gunRoot, false);

            // Right firing hand + gloved wrist + dark navy tactical forearm extending toward bottom-right
            GameObject rRig = new GameObject("RightHandRig");
            rRig.transform.SetParent(handsRoot.transform, false);
            rRig.transform.localPosition = def.IsLongGun ? new Vector3(0.012f, -0.058f, -0.105f) : new Vector3(0.008f, -0.052f, -0.055f);
            rRig.transform.localRotation = Quaternion.Euler(14f, -12f, 8f);

            MakeHandPart(rRig.transform, "RPalm", new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.068f, 0.072f, 0.082f), _gloveMat);
            MakeHandPart(rRig.transform, "RThumb", new Vector3(-0.036f, 0.026f, 0.022f), new Vector3(18f, 25f, 0f), new Vector3(0.024f, 0.024f, 0.048f), _skinMat);
            MakeHandPart(rRig.transform, "RForearm", new Vector3(0.045f, -0.085f, -0.175f), new Vector3(26f, -16f, -10f), new Vector3(0.078f, 0.082f, 0.32f), _sleeveMat);

            // Left support hand + forearm (animates during 3-stage reload!)
            GameObject lRig = new GameObject("LeftHandRig");
            lRig.transform.SetParent(handsRoot.transform, false);
            _leftHandBaseLocalPos = def.IsLongGun
                ? new Vector3(-0.028f, -0.042f, Mathf.Clamp(def.ForegripFwd * 0.62f, 0.12f, 0.24f))
                : new Vector3(-0.024f, -0.056f, -0.048f);
            lRig.transform.localPosition = _leftHandBaseLocalPos;
            lRig.transform.localRotation = Quaternion.Euler(10f, 24f, -14f);
            _leftHandRig = lRig.transform;

            MakeHandPart(lRig.transform, "LPalm", new Vector3(0f, 0f, 0f), Vector3.zero, new Vector3(0.066f, 0.064f, 0.086f), _gloveMat);
            MakeHandPart(lRig.transform, "LFingers", new Vector3(0.026f, 0.016f, 0.018f), new Vector3(0f, 0f, -20f), new Vector3(0.028f, 0.032f, 0.062f), _skinMat);
            MakeHandPart(lRig.transform, "LForearm", new Vector3(-0.115f, -0.095f, -0.185f), new Vector3(24f, 34f, 16f), new Vector3(0.078f, 0.082f, 0.34f), _sleeveMat);
        }

        private static void MakeHandPart(Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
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
        }

        public void TriggerFireVisual()
        {
            _inspectTimer = 0f;
            _recoilKick = Mathf.Min(1.35f, _recoilKick * 0.35f + 1.0f);
            _recoilYawKick = Random.Range(-1f, 1f);
            if (_flashObj != null && _gun != null && _gun.activeSelf)
            {
                if (_muzzle != null) _flashObj.transform.position = _muzzle.position;
                _flashObj.transform.localScale = Vector3.one * Random.Range(0.07f, 0.115f);
                _flashObj.SetActive(true);
                _flashTimer = 0.042f;
            }
            SpawnShellCasing();
            SpawnMuzzleSmokePuff();
        }

        private void SpawnShellCasing()
        {
            if (_gun == null || !_gun.activeInHierarchy || _camTf == null) return;
            Vector3 pos = _eject != null ? _eject.position : _gun.transform.position + _camTf.right * 0.04f + _camTf.up * 0.05f;
            GameObject sh = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(sh.GetComponent<Collider>());
            sh.name = "BrassShell";
            sh.transform.position = pos;
            sh.transform.rotation = _camTf.rotation * Quaternion.Euler(0f, 0f, 90f);
            sh.transform.localScale = new Vector3(0.008f, 0.017f, 0.008f);
            MeshRenderer mr = sh.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _brassMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Vector3 vel = _camTf.right * Random.Range(1.5f, 2.5f) + _camTf.up * Random.Range(0.95f, 1.75f) - _camTf.forward * Random.Range(0.2f, 0.55f);
            Vector3 angVel = new Vector3(Random.Range(-620f, 620f), Random.Range(-620f, 620f), Random.Range(-620f, 620f));
            _shells.Add((sh.transform, vel, angVel, 0.58f));
        }

        private void SpawnMuzzleSmokePuff()
        {
            if (_gun == null || !_gun.activeInHierarchy || _camTf == null || _smokePuffMat == null) return;
            Vector3 pos = _muzzle != null ? _muzzle.position : _gun.transform.position + _camTf.forward * 0.35f;
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(puff.GetComponent<Collider>());
            puff.name = "MuzzleSmokePuff";
            puff.transform.position = pos;
            puff.transform.localScale = Vector3.one * 0.045f;
            MeshRenderer mr = puff.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _smokePuffMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Vector3 vel = _camTf.forward * 0.65f + Vector3.up * 0.45f + _camTf.right * Random.Range(-0.18f, 0.18f);
            _muzzlePuffs.Add((puff.transform, vel, 0.24f, 0.24f));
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
            if (_inspectTimer > 0f)
            {
                if (isAds || isSprinting || reload01 > 0.01f || _drawTimer > 0f) _inspectTimer = 0f;
                else _inspectTimer = Mathf.Max(0f, _inspectTimer - dt);
            }

            _adsBlend = Mathf.MoveTowards(_adsBlend, isAds ? 1f : 0f, dt * 13.5f);
            _sprintBlend = Mathf.MoveTowards(_sprintBlend, (isSprinting && !isAds && reload01 <= 0.01f && _recoilKick < 0.12f) ? 1f : 0f, dt * 9f);
            _crouchBlend = Mathf.MoveTowards(_crouchBlend, isCrouching ? 1f : 0f, dt * 8.5f);
            _strafeRoll = Mathf.Lerp(_strafeRoll, Mathf.Clamp(-strafeInput, -1f, 1f) * 4.4f * (1f - _adsBlend * 0.72f), 1f - Mathf.Exp(-12f * dt));
            _recoilKick = Mathf.MoveTowards(_recoilKick, 0f, dt * 10.5f);
            _recoilYawKick = Mathf.MoveTowards(_recoilYawKick, 0f, dt * 9f);

            // Spring physics for jump / landing dip
            _landDipVel += (-_landDip * 85f - _landDipVel * 12f) * dt;
            _landDip = Mathf.Clamp(_landDip + _landDipVel * dt, -0.065f, 0.04f);
            float airLag = Mathf.Clamp(-jumpVelY * 0.0045f, -0.032f, 0.032f);

            // Inertial mouse/touch look sway
            Vector2 targetSway = new Vector2(Mathf.Clamp(-lookDelta.x * 0.0028f, -0.024f, 0.024f), Mathf.Clamp(-lookDelta.y * 0.0022f, -0.020f, 0.020f));
            targetSway *= (1f - _adsBlend * 0.78f);
            _swayOffset = Vector2.Lerp(_swayOffset, targetSway, 1f - Mathf.Exp(-13f * dt));

            // Walk / Sprint rhythmic figure-8 viewmodel bob
            float bobMag = Mathf.Clamp01(moveSpeed / 5.5f) * (1f - _adsBlend * 0.84f);
            if (moveSpeed > 0.25f)
            {
                _bobPhase += dt * Mathf.Lerp(7.8f, 13.0f, Mathf.Clamp01(moveSpeed / 6.5f));
            }
            float bobX = Mathf.Cos(_bobPhase) * 0.014f * bobMag;
            float bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.012f * bobMag;

            // Equip / draw curve
            float drawU = _drawTimer > 0f ? (_drawTimer / 0.28f) : 0f;
            float drawEase = drawU * drawU;
            Vector3 drawOffset = new Vector3(0.04f, -0.22f, -0.06f) * drawEase;

            // 3-Stage CS:GO Reload animation (cant & eject -> mag slam bump -> bolt rack snap)
            Vector3 reloadOffset = Vector3.zero;
            float reloadPitch = 0f, reloadYaw = 0f, reloadRoll = 0f;
            Vector3 leftHandExtra = Vector3.zero;
            if (reload01 > 0.005f)
            {
                float env = Mathf.Sin(Mathf.Clamp01(reload01) * Mathf.PI);
                float magSlam = reload01 > 0.52f && reload01 < 0.72f ? Mathf.Sin(((reload01 - 0.52f) / 0.20f) * Mathf.PI) : 0f;
                float boltSnap = reload01 > 0.74f && reload01 < 0.94f ? Mathf.Sin(((reload01 - 0.74f) / 0.20f) * Mathf.PI) : 0f;
                reloadOffset = new Vector3(-0.042f * env, -0.092f * env + 0.028f * magSlam, -0.036f * env - 0.026f * boltSnap);
                reloadPitch = 22f * env - 9f * magSlam - 6f * boltSnap;
                reloadYaw = 14f * env - 8f * boltSnap;
                reloadRoll = -34f * env + 10f * boltSnap;

                // Left hand drops to swap mag, slams upward, then pulls charging handle
                if (reload01 < 0.62f)
                {
                    float drop = Mathf.Sin(Mathf.Clamp01(reload01 / 0.62f) * Mathf.PI);
                    leftHandExtra = new Vector3(-0.02f, -0.14f, -0.06f) * drop;
                }
                else
                {
                    leftHandExtra = new Vector3(0.01f, 0.035f, -0.08f) * boltSnap;
                }
            }

            if (_leftHandRig != null)
            {
                _leftHandRig.localPosition = _leftHandBaseLocalPos + leftHandExtra;
            }

            // CS:GO Weapon Inspect flourish (tilt & show both sides of weapon/VIP skin!)
            Vector3 inspectOffset = Vector3.zero;
            float inspectPitch = 0f, inspectYaw = 0f, inspectRoll = 0f;
            if (_inspectTimer > 0f)
            {
                float u = 1f - (_inspectTimer / 2.35f);
                float env = Mathf.SmoothStep(0f, 1f, Mathf.Min(u * 4f, (1f - u) * 4f));
                float sideFlip = Mathf.Sin(u * Mathf.PI * 2f);
                inspectOffset = new Vector3(-0.085f, 0.025f, 0.04f) * env;
                inspectPitch = -8f * env;
                inspectYaw = (-36f + sideFlip * 22f) * env;
                inspectRoll = (28f + sideFlip * 18f) * env;
            }

            Vector3 basePos = Vector3.Lerp(_def.FpsHipPos, _def.FpsAdsPos, _adsBlend);
            Vector3 crouchOffset = new Vector3(-0.012f, -0.008f, 0.008f) * _crouchBlend * (1f - _adsBlend);
            Vector3 sprintOffset = new Vector3(-0.045f, -0.048f, -0.022f) * _sprintBlend;
            Vector3 recoilOffset = new Vector3(0.004f * _recoilYawKick, 0.010f * _recoilKick, -0.062f * _recoilKick);

            _gun.transform.localPosition = basePos + crouchOffset + sprintOffset + recoilOffset + reloadOffset + drawOffset + inspectOffset
                + new Vector3(_swayOffset.x + bobX, _swayOffset.y - bobY + _landDip + airLag, 0f);

            float pitchRot = -_recoilKick * 8.5f + reloadPitch + _sprintBlend * 11f + drawEase * 32f + inspectPitch;
            float yawRot = -_sprintBlend * 26f + _swayOffset.x * 95f + _recoilYawKick * 2.4f + reloadYaw + inspectYaw;
            float rollRot = _sprintBlend * 15f + _strafeRoll + (_crouchBlend * 5.5f * (1f - _adsBlend)) + reloadRoll - drawEase * 18f + inspectRoll;
            _gun.transform.localRotation = Quaternion.Euler(pitchRot, yawRot, rollRot);
        }

        private void UpdateShells(float dt)
        {
            for (int i = _shells.Count - 1; i >= 0; i--)
            {
                var s = _shells[i];
                s.life -= dt;
                if (s.life <= 0f || s.tf == null)
                {
                    if (s.tf != null) Destroy(s.tf.gameObject);
                    _shells.RemoveAt(i);
                    continue;
                }
                s.vel += Vector3.down * 9.8f * dt;
                s.tf.position += s.vel * dt;
                s.tf.Rotate(s.angVel * dt, Space.Self);
                _shells[i] = s;
            }
        }

        private void UpdateMuzzlePuffs(float dt)
        {
            for (int i = _muzzlePuffs.Count - 1; i >= 0; i--)
            {
                var p = _muzzlePuffs[i];
                p.life -= dt;
                if (p.life <= 0f || p.tf == null)
                {
                    if (p.tf != null) Destroy(p.tf.gameObject);
                    _muzzlePuffs.RemoveAt(i);
                    continue;
                }
                float u = 1f - (p.life / p.maxLife);
                p.tf.position += p.vel * dt;
                p.tf.localScale = Vector3.one * Mathf.Lerp(0.04f, 0.14f, u) * (1f - u * 0.55f);
                _muzzlePuffs[i] = p;
            }
        }

        public void ClearAll()
        {
            if (_gun != null) Destroy(_gun);
            if (_flashObj != null) Destroy(_flashObj);
            for (int i = 0; i < _shells.Count; i++) if (_shells[i].tf != null) Destroy(_shells[i].tf.gameObject);
            _shells.Clear();
            for (int i = 0; i < _muzzlePuffs.Count; i++) if (_muzzlePuffs[i].tf != null) Destroy(_muzzlePuffs[i].tf.gameObject);
            _muzzlePuffs.Clear();
            _gun = null;
            _flashObj = null;
            _muzzle = null;
            _eject = null;
            _leftHandRig = null;
        }

        private void OnDestroy() => ClearAll();
    }

    /// <summary>
    /// Active CS:GO Smoke Cloud volume: blocks both visual sightlines and bot raycast vision for 14 seconds!
    /// </summary>
    public sealed class TacticalSmokeCloud : MonoBehaviour
    {
        public static readonly List<TacticalSmokeCloud> ActiveClouds = new List<TacticalSmokeCloud>(8);

        private float _life = 14f;
        private float _age;
        private readonly List<Transform> _puffs = new List<Transform>(9);
        private float _radius = 4.2f;

        public Vector3 Center => transform.position + Vector3.up * 1.4f;
        public float Radius => _radius;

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
            Material smokeMat = TacticalArenaMap.Mat(new Color(0.84f, 0.87f, 0.90f, 0.96f), 0.05f);
            Vector3[] offsets =
            {
                new Vector3(0f, 1.3f, 0f),
                new Vector3(-1.5f, 1.1f, 0.9f), new Vector3(1.5f, 1.1f, -0.8f),
                new Vector3(1.2f, 1.3f, 1.3f), new Vector3(-1.3f, 1.2f, -1.2f),
                new Vector3(0f, 2.3f, 0.3f), new Vector3(-0.9f, 2.1f, -0.5f), new Vector3(0.9f, 2.0f, 0.4f)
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
                    mr.sharedMaterial = smokeMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                _puffs.Add(sp.transform);
            }
            GameFeelAudio.PlaySprayPaintHiss();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            _life -= dt;
            if (_life <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            float grow = Mathf.Clamp01(_age / 0.75f);
            float shrink = Mathf.Clamp01(_life / 1.5f);
            float scale = Mathf.SmoothStep(0.15f, 2.85f, grow) * shrink;
            for (int i = 0; i < _puffs.Count; i++)
            {
                if (_puffs[i] == null) continue;
                float wobble = 1f + 0.06f * Mathf.Sin(Time.time * 1.8f + i * 1.3f);
                _puffs[i].localScale = Vector3.one * (scale * wobble * (i == 0 ? 1.18f : 0.92f));
            }
        }

        /// <summary>Returns true if segment A->B intersects any active smoke cloud (used to block bot vision!).</summary>
        public static bool BlocksLineOfSight(Vector3 a, Vector3 b)
        {
            for (int i = 0; i < ActiveClouds.Count; i++)
            {
                TacticalSmokeCloud c = ActiveClouds[i];
                if (c == null || c._age < 0.35f) continue;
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
        private Vector3 _vel;
        private float _fuse;
        private bool _detonated;

        public static void Throw(TacticalArenaMatch match, TacticalGrenadeType type, Vector3 origin, Vector3 velocity)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "TacticalGrenade_" + type;
            go.transform.SetParent(match.transform, true);
            go.transform.position = origin;
            go.transform.localScale = new Vector3(0.11f, 0.14f, 0.11f);

            Color col = type switch
            {
                TacticalGrenadeType.He => new Color(0.22f, 0.32f, 0.18f),
                TacticalGrenadeType.Smoke => new Color(0.62f, 0.66f, 0.70f),
                _ => new Color(0.92f, 0.92f, 0.96f)
            };
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = TacticalArenaMap.Mat(col, 0.45f, 0.3f);

            TacticalGrenadeProjectile p = go.AddComponent<TacticalGrenadeProjectile>();
            p._match = match;
            p._type = type;
            p._vel = velocity;
            p._fuse = type == TacticalGrenadeType.Flash ? 1.25f : (type == TacticalGrenadeType.Smoke ? 1.4f : 1.75f);
            GameFeelAudio.PlaySlideWhoosh();
        }

        private void Update()
        {
            if (_detonated || _match == null) return;
            float dt = Time.deltaTime;
            _fuse -= dt;

            _vel += Vector3.down * 15.5f * dt;
            Vector3 step = _vel * dt;
            float dist = step.magnitude;
            if (dist > 0.001f)
            {
                if (Physics.Raycast(transform.position, step / dist, out RaycastHit hit, dist + 0.08f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.GetComponentInParent<TacticalBot>() == null)
                    {
                        transform.position = hit.point + hit.normal * 0.08f;
                        _vel = Vector3.Reflect(_vel, hit.normal) * 0.48f;
                        if (_vel.magnitude > 2.0f) GameFeelAudio.PlaySteelPlatePing(1);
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
            transform.Rotate(320f * dt, 220f * dt, 0f, Space.Self);

            if (_fuse <= 0f)
            {
                _detonated = true;
                _match.OnGrenadeDetonated(_type, transform.position);
                Destroy(gameObject);
            }
        }
    }
}
