using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace OurWorld.Vehicle
{
    /// <summary>
    /// Turns a cloned WheelCollider SedanVehicleController into a fully drivable Turkish 155 POLİS Interceptor
    /// with glossy white/blue livery, "POLİS 155" side lettering, animated Red/Blue roof strobe lightbar,
    /// and a Horn-toggled European two-tone police siren that alerts nearby pedestrians.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DrivablePoliceCruiser : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private readonly List<Material> _ownedMats = new List<Material>(8);

        private SedanVehicleController _vehicle;
        private Renderer _redStrobe;
        private Renderer _blueStrobe;
        private Light _strobeLight;
        private AudioSource _sirenSource;

        private Material _redLitMat;
        private Material _redDimMat;
        private Material _blueLitMat;
        private Material _blueDimMat;

        private bool _sirenActive = true;
        private float _strobeClock;
        private float _pedWarnTimer;

        public bool IsSirenActive => _sirenActive;

        private void Awake()
        {
            _vehicle = GetComponent<SedanVehicleController>();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            _ownedMats.Clear();
        }

        /// <summary>
        /// Applies full Turkish 155 POLİS white-and-blue livery, roof strobe lightbar, and two-tone siren
        /// aligned cleanly to the car's actual body bounds.
        /// </summary>
        public void Configure(
            AudioClip sirenClip,
            Material sharedWhiteBody = null,
            Material sharedBlueStripe = null,
            Material sharedDarkTrim = null,
            Material sharedRedLit = null,
            Material sharedRedDim = null,
            Material sharedBlueLit = null,
            Material sharedBlueDim = null,
            bool startSirenOn = true)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");

            Material whiteMat = sharedWhiteBody ?? MakeOwnedMat(lit, "MAT_DrivablePolice_White", new Color(0.95f, 0.96f, 0.98f), 0.88f, 0.12f);
            Material blueMat = sharedBlueStripe ?? MakeOwnedMat(lit, "MAT_DrivablePolice_Blue", new Color(0.06f, 0.25f, 0.72f), 0.78f, 0.14f);
            Material darkMat = sharedDarkTrim ?? MakeOwnedMat(lit, "MAT_DrivablePolice_Trim", new Color(0.10f, 0.11f, 0.13f), 0.35f, 0.25f);

            _redLitMat = sharedRedLit ?? MakeOwnedEmissiveMat(lit, "MAT_DrivablePolice_RedLit", new Color(1.0f, 0.10f, 0.10f), new Color(1.0f, 0.12f, 0.12f) * 3.4f);
            _redDimMat = sharedRedDim ?? MakeOwnedMat(lit, "MAT_DrivablePolice_RedDim", new Color(0.32f, 0.05f, 0.05f), 0.55f, 0.1f);
            _blueLitMat = sharedBlueLit ?? MakeOwnedEmissiveMat(lit, "MAT_DrivablePolice_BlueLit", new Color(0.10f, 0.42f, 1.0f), new Color(0.12f, 0.46f, 1.0f) * 3.6f);
            _blueDimMat = sharedBlueDim ?? MakeOwnedMat(lit, "MAT_DrivablePolice_BlueDim", new Color(0.04f, 0.11f, 0.34f), 0.55f, 0.1f);

            // 1. Mount the sleek sculpted Blender 5.3 OW_PoliceCruiser body shell over the real WheelCollider chassis!
            // Hide legacy civilian body meshes (keep real spinning/steering WheelVisuals and SeatedDriver intact!).
            Transform kit = new GameObject("Police155_Equipment").transform;
            kit.SetParent(transform, false);

            GameObject policeShell = OurWorldModelLibrary.InstantiateModel(
                "OW_PoliceCruiser", kit, Vector3.zero, Quaternion.identity, Vector3.one, removeColliders: true);

            if (policeShell != null)
            {
                Renderer[] oldRends = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < oldRends.Length; i++)
                {
                    Renderer r = oldRends[i];
                    if (r == null || r.transform.IsChildOf(kit)) continue;
                    string rn = r.name;
                    bool keepPart = rn.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rn.IndexOf("Tire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rn.IndexOf("Rim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rn.IndexOf("Steering", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rn.IndexOf("Driver", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rn.IndexOf("Humanoid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    rn.IndexOf("Mixamo", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!keepPart)
                    {
                        Transform p = r.transform.parent;
                        while (p != null && p != transform)
                        {
                            if (p.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                p.name.IndexOf("Driver", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                keepPart = true;
                                break;
                            }
                            p = p.parent;
                        }
                    }
                    if (!keepPart) r.enabled = false;
                }

                // Hide OW_PoliceCruiser's static wheels so the SedanVehicleController's real rotating WheelCollider wheels show cleanly!
                string[] staticWheelNames = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
                for (int w = 0; w < staticWheelNames.Length; w++)
                {
                    Transform sw = OurWorldModelLibrary.FindPart(policeShell.transform, staticWheelNames[w]);
                    if (sw != null) sw.gameObject.SetActive(false);
                }

                // Bind materials & sculpted Red/Blue roof strobe lenses directly!
                Renderer[] shellRends = policeShell.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < shellRends.Length; i++)
                {
                    Renderer r = shellRends[i];
                    if (r == null) continue;
                    if (r.name.IndexOf("StrobeRed", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _redStrobe = r;
                        r.sharedMaterial = _redLitMat;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        continue;
                    }
                    if (r.name.IndexOf("StrobeBlue", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _blueStrobe = r;
                        r.sharedMaterial = _blueLitMat;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        continue;
                    }
                    Material[] mats = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null) continue;
                        string mn = mats[m].name;
                        if (mn.IndexOf("PoliceBlue", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            mats[m] = blueMat;
                            changed = true;
                        }
                        else if (mn.IndexOf("BodyPaint", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            mats[m] = whiteMat;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = mats;
                }

                AddSideLabel(kit, "PolisLabel_L", new Vector3(-0.952f, 0.662f, 0.02f), Quaternion.Euler(0f, 90f, 0f));
                AddSideLabel(kit, "PolisLabel_R", new Vector3( 0.952f, 0.662f, 0.02f), Quaternion.Euler(0f, -90f, 0f));

                GameObject lightGo = new GameObject("StrobePointLight");
                lightGo.transform.SetParent(kit, false);
                lightGo.transform.localPosition = new Vector3(0f, 1.98f, -0.18f);
                _strobeLight = lightGo.AddComponent<Light>();
                _strobeLight.type = LightType.Point;
                _strobeLight.range = 16f;
                _strobeLight.intensity = 20f;
                _strobeLight.shadows = LightShadows.None;
            }
            else
            {
                // Fallback if OW_PoliceCruiser FBX is not yet imported
                float roofY = 1.44f;
                CreatePart("LightbarBase", kit, new Vector3(0f, roofY + 0.045f, -0.14f), new Vector3(1.18f, 0.06f, 0.26f), darkMat);
                _redStrobe = CreatePart("StrobeRed", kit, new Vector3(-0.34f, roofY + 0.115f, -0.14f), new Vector3(0.45f, 0.13f, 0.23f), _redLitMat);
                _blueStrobe = CreatePart("StrobeBlue", kit, new Vector3(0.34f, roofY + 0.115f, -0.14f), new Vector3(0.45f, 0.13f, 0.23f), _blueLitMat);
                GameObject lightGo = new GameObject("StrobePointLight");
                lightGo.transform.SetParent(kit, false);
                lightGo.transform.localPosition = new Vector3(0f, roofY + 0.52f, -0.14f);
                _strobeLight = lightGo.AddComponent<Light>();
                _strobeLight.type = LightType.Point;
                _strobeLight.range = 16f;
                _strobeLight.intensity = 20f;
                _strobeLight.shadows = LightShadows.None;
            }

            // 3. Looping two-tone European Police Siren AudioSource
            if (sirenClip != null)
            {
                GameObject sirenGo = new GameObject("PoliceSirenAudio");
                sirenGo.transform.SetParent(kit, false);
                _sirenSource = sirenGo.AddComponent<AudioSource>();
                _sirenSource.clip = sirenClip;
                _sirenSource.loop = true;
                _sirenSource.spatialBlend = 0.55f;
                _sirenSource.minDistance = 8f;
                _sirenSource.maxDistance = 85f;
                _sirenSource.volume = 0f;
                _sirenSource.Play();
            }

            _sirenActive = startSirenOn;
            ApplyLightbarVisual(redPhase: true, enabled: _sirenActive, allowPointLight: false);
        }

        public void ToggleSiren()
        {
            _sirenActive = !_sirenActive;
            RealWorldDetailsSystem.PlayCarAlarmChirp(transform.position, highTone: _sirenActive);

            bool en = LocalizationService.IsEnglish;
            PlayerModeController.Instance?.RaiseStatusMessage(_sirenActive
                ? (en ? "🚨 Police Siren & Strobe ON (Tap Horn to turn off)" : "🚨 Polis Sireni & Çakar AÇILDI (Kapatmak için Korna'ya bas)")
                : (en ? "🔕 Police Siren & Strobe OFF" : "🔕 Polis Sireni & Çakar KAPATILDI"));

            if (_sirenActive)
            {
                RealWorldDetailsSystem.Instance?.NotifyPlayerCarHorn(transform.position);
            }
            else
            {
                if (_sirenSource != null) _sirenSource.volume = 0f;
                ApplyLightbarVisual(redPhase: true, enabled: false, allowPointLight: false);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool paused = MainMenuController.IsMenuActive ||
                          (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked);
            if (!_sirenActive || paused)
            {
                if (_sirenSource != null && _sirenSource.volume > 0f) _sirenSource.volume = 0f;
                if (!_sirenActive)
                {
                    ApplyLightbarVisual(redPhase: true, enabled: false, allowPointLight: false);
                }
                return;
            }

            _strobeClock += dt * 7.8f;
            bool redPhase = Mathf.FloorToInt(_strobeClock) % 2 == 0;

            bool isPlayerDrivingThis = _vehicle != null && _vehicle.IsPlayerDriving;
            bool lowTier = GraphicsProfileManager.Instance != null &&
                           GraphicsProfileManager.Instance.CurrentTier == OurWorld.Core.GraphicsTier.Low;

            Vector3 refPos = PlayerModeController.Instance != null
                ? PlayerModeController.Instance.ActiveWorldPosition
                : transform.position;
            float dist = Vector3.Distance(transform.position, refPos);

            ApplyLightbarVisual(redPhase, enabled: true, allowPointLight: !lowTier && dist < 58f);

            if (_sirenSource != null)
            {
                float baseVol = isPlayerDrivingThis ? 0.22f : Mathf.Clamp01(1f - dist / 80f) * 0.16f;
                _sirenSource.volume = baseVol;
                float spd = _vehicle != null ? Mathf.Abs(_vehicle.SpeedKmh) : 0f;
                _sirenSource.pitch = 0.98f + Mathf.Clamp(spd * 0.0012f, 0f, 0.10f);
            }

            // While driving with siren blaring, warn pedestrians & traffic ahead periodically
            if (isPlayerDrivingThis && _vehicle != null && _vehicle.SpeedKmh > 10f)
            {
                _pedWarnTimer -= dt;
                if (_pedWarnTimer <= 0f)
                {
                    _pedWarnTimer = 1.6f;
                    RealWorldDetailsSystem.Instance?.NotifyPlayerCarHorn(transform.position);
                }
            }
        }

        private void ApplyLightbarVisual(bool redPhase, bool enabled, bool allowPointLight)
        {
            if (_redStrobe != null) _redStrobe.sharedMaterial = enabled && redPhase ? _redLitMat : _redDimMat;
            if (_blueStrobe != null) _blueStrobe.sharedMaterial = enabled && !redPhase ? _blueLitMat : _blueDimMat;
            if (_strobeLight != null)
            {
                bool on = enabled && allowPointLight;
                _strobeLight.enabled = on;
                if (on)
                {
                    _strobeLight.color = redPhase ? new Color(1.0f, 0.14f, 0.14f) : new Color(0.14f, 0.45f, 1.0f);
                }
            }
        }

        private Material MakeOwnedMat(Shader sh, string name, Color col, float smoothness, float metallic)
        {
            Material m = new Material(sh) { name = name, enableInstancing = true };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, col);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, col);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            _ownedMats.Add(m);
            return m;
        }

        private Material MakeOwnedEmissiveMat(Shader sh, string name, Color col, Color emission)
        {
            Material m = MakeOwnedMat(sh, name, col, 0.85f, 0.05f);
            if (m.HasProperty(EmissionColorId))
            {
                m.SetColor(EmissionColorId, emission);
                m.EnableKeyword("_EMISSION");
            }
            return m;
        }

        private static Renderer CreatePart(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            return mr;
        }

        private static Material _sharedPoliceTextMat;
        private static void AddSideLabel(Transform parent, string name, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = "POLİS 155";
            tm.fontSize = 36;
            tm.characterSize = 0.048f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;

            MeshRenderer mr = tm.GetComponent<MeshRenderer>();
            if (mr == null) return;
            Shader sh = Resources.Load<Shader>("StreetSignText");
            if (sh == null) return;
            if (_sharedPoliceTextMat == null)
            {
                _sharedPoliceTextMat = new Material(sh) { name = "MAT_DrivablePoliceText_CullBack" };
                Texture fontTex = tm.font != null && tm.font.material != null ? tm.font.material.mainTexture : mr.sharedMaterial?.mainTexture;
                if (fontTex != null) _sharedPoliceTextMat.mainTexture = fontTex;
                _sharedPoliceTextMat.SetColor("_Color", Color.white);
            }
            mr.sharedMaterial = _sharedPoliceTextMat;
        }
    }
}
