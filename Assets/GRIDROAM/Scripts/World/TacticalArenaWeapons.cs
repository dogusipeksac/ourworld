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
            return gun;
        }
    }

    /// <summary>
    /// Crisp CS:GO-style 1st-Person Weapon Viewmodel attached to the Main Camera when in FPS mode:
    /// smooth walk/sprint bob, mouse look sway, ADS centering, punchy recoil kickback, reload tilt,
    /// dynamic muzzle flash + light, and flying 3D brass shell casings!
    /// </summary>
    public sealed class TacticalFpsViewmodel : MonoBehaviour
    {
        private Transform _camTf;
        private GameObject _gun;
        private Transform _muzzle;
        private Transform _eject;
        private GameObject _flashObj;
        private Light _flashLight;
        private TacticalWeaponDef _def;

        private float _adsBlend;
        private float _sprintBlend;
        private float _recoilKick;
        private float _flashTimer;
        private float _bobPhase;
        private Vector2 _swayOffset;

        private Material _brassMat;
        private readonly List<(Transform tf, Vector3 vel, Vector3 angVel, float life)> _shells = new List<(Transform, Vector3, Vector3, float)>(16);

        public Transform MuzzleTransform => _muzzle;

        public void Equip(TacticalWeaponId id, Transform camTransform, Material flashMat)
        {
            _camTf = camTransform;
            _def = TacticalWeaponCatalog.All[(int)id];
            if (_gun != null) Destroy(_gun);
            if (_flashObj != null) Destroy(_flashObj);

            if (_camTf == null) return;

            _gun = TacticalWeaponCatalog.InstantiateConfiguredWeapon(id, _camTf, _def.FpsScale);
            if (_gun != null)
            {
                _gun.name = "FPS_Viewmodel_" + id;
                _muzzle = OurWorldModelLibrary.FindPart(_gun.transform, "Part_Muzzle");
                _eject = OurWorldModelLibrary.FindPart(_gun.transform, "Part_Eject");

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

            if (_brassMat == null)
            {
                _brassMat = TacticalArenaMap.Mat(new Color(0.88f, 0.68f, 0.24f), 0.7f, 0.85f);
            }
        }

        public void SetVisible(bool visible)
        {
            if (_gun != null && _gun.activeSelf != visible) _gun.SetActive(visible);
            if (!visible && _flashObj != null) _flashObj.SetActive(false);
        }

        public void TriggerFireVisual()
        {
            _recoilKick = 1f;
            if (_flashObj != null && _gun != null && _gun.activeSelf)
            {
                if (_muzzle != null) _flashObj.transform.position = _muzzle.position;
                _flashObj.transform.localScale = Vector3.one * Random.Range(0.07f, 0.11f);
                _flashObj.SetActive(true);
                _flashTimer = 0.045f;
            }
            SpawnShellCasing();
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
            sh.transform.localScale = new Vector3(0.008f, 0.016f, 0.008f);
            MeshRenderer mr = sh.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _brassMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Vector3 vel = _camTf.right * Random.Range(1.4f, 2.3f) + _camTf.up * Random.Range(0.9f, 1.6f) - _camTf.forward * Random.Range(0.2f, 0.6f);
            Vector3 angVel = new Vector3(Random.Range(-500f, 500f), Random.Range(-500f, 500f), Random.Range(-500f, 500f));
            _shells.Add((sh.transform, vel, angVel, 0.55f));
        }

        public void UpdateViewmodel(float dt, float moveSpeed, bool isSprinting, bool isAds, float reload01, Vector2 lookDelta)
        {
            UpdateShells(dt);

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && _flashObj != null) _flashObj.SetActive(false);
            }

            if (_gun == null || !_gun.activeSelf) return;

            _adsBlend = Mathf.MoveTowards(_adsBlend, isAds ? 1f : 0f, dt * 11f);
            _sprintBlend = Mathf.MoveTowards(_sprintBlend, (isSprinting && !isAds && reload01 <= 0.01f && _recoilKick < 0.1f) ? 1f : 0f, dt * 8f);
            _recoilKick = Mathf.MoveTowards(_recoilKick, 0f, dt * 9.5f);

            // Subtle inertial mouse look sway
            Vector2 targetSway = new Vector2(Mathf.Clamp(-lookDelta.x * 0.0025f, -0.022f, 0.022f), Mathf.Clamp(-lookDelta.y * 0.0020f, -0.018f, 0.018f));
            targetSway *= (1f - _adsBlend * 0.75f);
            _swayOffset = Vector2.Lerp(_swayOffset, targetSway, 1f - Mathf.Exp(-12f * dt));

            // Walk / Sprint rhythmic figure-8 viewmodel bob
            float bobMag = Mathf.Clamp01(moveSpeed / 5.5f) * (1f - _adsBlend * 0.80f);
            if (moveSpeed > 0.25f)
            {
                _bobPhase += dt * Mathf.Lerp(7.5f, 12.5f, Mathf.Clamp01(moveSpeed / 6.5f));
            }
            float bobX = Mathf.Cos(_bobPhase) * 0.014f * bobMag;
            float bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * 0.012f * bobMag;

            float reloadDip = reload01 > 0.01f ? Mathf.Sin(reload01 * Mathf.PI) : 0f;

            Vector3 basePos = Vector3.Lerp(_def.FpsHipPos, _def.FpsAdsPos, _adsBlend);
            Vector3 sprintOffset = new Vector3(-0.04f, -0.045f, -0.02f) * _sprintBlend;
            Vector3 recoilOffset = new Vector3(0f, 0.008f, -0.055f) * _recoilKick;
            Vector3 reloadOffset = new Vector3(-0.03f, -0.10f, -0.03f) * reloadDip;

            _gun.transform.localPosition = basePos + sprintOffset + recoilOffset + reloadOffset
                + new Vector3(_swayOffset.x + bobX, _swayOffset.y - bobY, 0f);

            float pitchRot = -_recoilKick * 7.5f + reloadDip * 26f + _sprintBlend * 10f;
            float yawRot = -_sprintBlend * 24f + _swayOffset.x * 90f;
            float rollRot = _sprintBlend * 14f - reloadDip * 28f;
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

        public void ClearAll()
        {
            if (_gun != null) Destroy(_gun);
            if (_flashObj != null) Destroy(_flashObj);
            for (int i = 0; i < _shells.Count; i++) if (_shells[i].tf != null) Destroy(_shells[i].tf.gameObject);
            _shells.Clear();
            _gun = null;
            _flashObj = null;
            _muzzle = null;
            _eject = null;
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
