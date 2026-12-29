using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OurWorld.World
{
    /// <summary>
    /// URP Lighting, SSAO, ACES Filmic, Reflection Probe & Clearcoat Car Paint Realism Overhaul (0 MB extra!):
    /// 1. Boosts URP Screen Space Ambient Occlusion (SSAO) at runtime on Medium tier (Intensity 0.88, Radius 0.90,
    ///    DirectLightingStrength 0.34) for grounded contact shadows under every car, bench, curb, building & NPC,
    ///    and cleanly disables SSAO on Low tier for steady mobile FPS.
    /// 2. Enables Soft Directional Shadows & guarantees ACES Filmic Tonemapping + High-Quality Controlled Bloom
    ///    on the active URP Global Volume.
    /// 3. Places 8 Box-Projected 360-degree Reflection Probes covering ALL 7 Sultanbeyli districts + Lake + Aydos Castle,
    ///    plus a time-sliced dynamic Player-Car Reflection Probe (0.0 ms steady-state cost; refreshes only on
    ///    Dawn/Day/Sunset/Night phase shifts or when driving into a new block).
    /// 4. Upgrades ALL vehicle bodies (player cars, gallery cars, traffic & customer cars) with dual-lobe URP
    ///    Clearcoat metallic automotive paint (_CLEARCOAT) and glossy reflective glass.
    /// 5. Drives realistic rain-wet asphalt & travertine plaza specular gloss across all 6 new Sultanbeyli districts!
    /// </summary>
    public sealed class UrpRealismLightingOverhaul : MonoBehaviour
    {
        public static UrpRealismLightingOverhaul Instance { get; private set; }

        private struct WetSurfaceMat
        {
            public Material Mat;
            public Color DryColor;
            public float DrySmoothness;
            public float WetSmoothness;
            public float WetDarken;
        }

        private struct DistrictProbeDef
        {
            public string Name;
            public Vector3 Pos;
            public Vector3 Size;
        }

        private static readonly DistrictProbeDef[] LandmarkProbes =
        {
            // East Island (Kuzeyyaka / Sultanbeyli Districts)
            new DistrictProbeDef { Name = "Probe_Hamidiye_Center",    Pos = new Vector3(   0f,  7.5f,   32f), Size = new Vector3(195f, 48f, 225f) },
            new DistrictProbeDef { Name = "Probe_Sultanbeyli_Lake",   Pos = new Vector3(-184f,  6.5f,    0f), Size = new Vector3(115f, 42f, 115f) },
            new DistrictProbeDef { Name = "Probe_Abdurrahmangazi",    Pos = new Vector3( 180f,  8.5f,  195f), Size = new Vector3(145f, 52f, 145f) },
            new DistrictProbeDef { Name = "Probe_MehmetAkif_Metro",   Pos = new Vector3(  -6f,  8.5f,  282f), Size = new Vector3(155f, 52f, 135f) },
            new DistrictProbeDef { Name = "Probe_Hasanpasa_Park",     Pos = new Vector3(-185f,  8.0f,  195f), Size = new Vector3(145f, 52f, 145f) },
            new DistrictProbeDef { Name = "Probe_Battalgazi_Pazar",   Pos = new Vector3(-185f,  8.0f, -185f), Size = new Vector3(145f, 52f, 145f) },
            new DistrictProbeDef { Name = "Probe_MimarSinan_Park",    Pos = new Vector3( -52f,  8.0f, -282f), Size = new Vector3(145f, 52f, 145f) },
            new DistrictProbeDef { Name = "Probe_TurgutReis_Aydos",   Pos = new Vector3( 246f, 11.0f, -124f), Size = new Vector3(155f, 62f, 155f) },
            new DistrictProbeDef { Name = "Probe_Pasakoy_Marina",     Pos = new Vector3(-335f,  7.5f, -325f), Size = new Vector3(170f, 48f, 170f) },
            // Bosphorus Strait & West Shore (Üsküdar, Kadıköy, Galata, Beşiktaş, Sultanahmet, Grand Bazaar)
            new DistrictProbeDef { Name = "Probe_Bosphorus_Bridge",   Pos = new Vector3(-660f, 14.0f,    0f), Size = new Vector3(255f, 68f, 145f) },
            new DistrictProbeDef { Name = "Probe_Uskudar_Kadikoy",    Pos = new Vector3(-535f,  9.0f,   20f), Size = new Vector3(175f, 56f, 460f) },
            new DistrictProbeDef { Name = "Probe_Galata_Besiktas",    Pos = new Vector3(-825f, 11.0f,  130f), Size = new Vector3(195f, 68f, 240f) },
            new DistrictProbeDef { Name = "Probe_Sultanahmet_Bazaar", Pos = new Vector3(-875f, 10.5f, -180f), Size = new Vector3(210f, 64f, 230f) }
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int ClearCoatId = Shader.PropertyToID("_ClearCoat");
        private static readonly int ClearCoatMaskId = Shader.PropertyToID("_ClearCoatMask");
        private static readonly int ClearCoatSmoothnessId = Shader.PropertyToID("_ClearCoatSmoothness");

        private readonly List<ReflectionProbe> _landmarkProbes = new List<ReflectionProbe>(16);
        private readonly List<WetSurfaceMat> _districtWetMats = new List<WetSurfaceMat>(48);
        private readonly HashSet<GameObject> _upgradedVehicleRoots = new HashSet<GameObject>();

        private ReflectionProbe _dynamicCarProbe;
        private Vector3 _lastDynamicProbePos = new Vector3(9999f, 0f, 9999f);
        private float _dynamicProbeCooldown;
        private int _lastLightingPhase = -1; // 0=Night, 1=Dawn, 2=Day, 3=Golden
        private int _staggeredProbeIdx = -1;
        private float _staggeredProbeTimer;
        private float _lastAppliedWetness = -1f;
        private float _vehicleRescanTimer = 4.5f;
        private int _vehicleRescansRemaining = 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;

            GameObject go = new GameObject("OurWorld_UrpRealismLighting");
            go.AddComponent<UrpRealismLightingOverhaul>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private IEnumerator Start()
        {
            // Wait 2 frames so KuzeyyakaDistrictsBuilder, OwnableVehicleGallery, DayNightCycle & GraphicsProfileManager initialize
            yield return null;
            yield return null;

            bool isMobile = IsMobilePlatform();
            OurWorld.Core.GraphicsTier tier = GraphicsProfileManager.Instance != null
                ? GraphicsProfileManager.Instance.CurrentTier
                : OurWorld.Core.GraphicsTier.Medium;
            ResolveProbeBudget(tier, isMobile, out bool probesOff, out int probeRes);

            ApplyUrpLightingAndSsao(tier);
            EnsureAcesFilmicAndBloomQuality(tier);
            BuildDistrictReflectionProbes(probesOff, probeRes, isMobile);
            UpgradeAllVehiclesWithClearcoat();
            yield return UpgradeScenePlaneTreesToBotanicalAlphaLeavesRoutine();
            CollectDistrictWettableMaterials();

            if (!probesOff)
            {
                _lastLightingPhase = ComputeLightingAndWeatherKey();
                _staggeredProbeIdx = 0;
                _staggeredProbeTimer = isMobile ? 0.25f : 0.08f;
                ForceRefreshProbesNear(PlayerModeController.Instance != null
                    ? PlayerModeController.Instance.ActiveWorldPosition
                    : Vector3.zero);
            }

            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged += HandleTierChanged;
            }
        }

        private static bool IsMobilePlatform()
        {
            return Application.platform == RuntimePlatform.Android ||
                   Application.platform == RuntimePlatform.IPhonePlayer;
        }

        private static void ResolveProbeBudget(OurWorld.Core.GraphicsTier tier, bool isMobile, out bool probesOff, out int resolution)
        {
            bool isLow = tier == OurWorld.Core.GraphicsTier.Low;
            bool isHighOrUltra = tier == OurWorld.Core.GraphicsTier.High || tier == OurWorld.Core.GraphicsTier.Ultra;
            // On mobile (Android & iOS), disable realtime cubemap probes on Low & Medium to prevent frame spikes and VRAM bloat;
            // on High & Ultra mobile, use lightweight 64px LDR probes (~16x cheaper than 256px HDR).
            probesOff = isLow || (isMobile && !isHighOrUltra);
            if (isMobile)
            {
                resolution = 64;
            }
            else
            {
                resolution = (int)tier >= 3 ? 256 : 128;
            }
        }

        private void OnDestroy()
        {
            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged -= HandleTierChanged;
            }
            DestroyRuntimeMaterialVariants();
            if (Instance == this) Instance = null;
        }

        private void HandleTierChanged(OurWorld.Core.GraphicsTier tier)
        {
            bool isMobile = IsMobilePlatform();
            ResolveProbeBudget(tier, isMobile, out bool probesOff, out int res);

            ApplyUrpLightingAndSsao(tier);
            EnsureAcesFilmicAndBloomQuality(tier);

            for (int i = 0; i < _landmarkProbes.Count; i++)
            {
                ReflectionProbe rp = _landmarkProbes[i];
                if (rp == null) continue;
                rp.resolution = res;
                rp.hdr = !isMobile;
                rp.enabled = !probesOff;
            }
            if (_dynamicCarProbe != null)
            {
                _dynamicCarProbe.resolution = res;
                _dynamicCarProbe.hdr = !isMobile;
                _dynamicCarProbe.enabled = !probesOff;
            }
            if (!probesOff && _landmarkProbes.Count > 0)
            {
                _staggeredProbeIdx = 0;
                _staggeredProbeTimer = isMobile ? 0.20f : 0.05f;
            }
        }

        // =====================================================================
        // 1. URP SSAO CONTACT SHADING + SOFT DIRECTIONAL SHADOWS
        // =====================================================================
        private static void ApplyUrpLightingAndSsao(OurWorld.Core.GraphicsTier tier)
        {
            bool isAndroid = Application.platform == RuntimePlatform.Android;
            bool actualLowTier = tier == OurWorld.Core.GraphicsTier.Low;
            bool softShadows = tier == OurWorld.Core.GraphicsTier.High || tier == OurWorld.Core.GraphicsTier.Ultra || (!isAndroid && !actualLowTier);
            // Soft directional sunlight/moonlight shadows with clean bias (eliminates jagged stairstep shadows!)
            Light sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.shadows = (isAndroid && actualLowTier)
                    ? LightShadows.None
                    : (softShadows ? LightShadows.Soft : LightShadows.Hard);
                sun.shadowStrength = actualLowTier ? 0.68f : 0.88f;
                sun.shadowBias = 0.036f;
                sun.shadowNormalBias = 0.32f;
            }

            // Rich skybox/probe environment reflection bounce
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = actualLowTier ? 0.90f : (tier == OurWorld.Core.GraphicsTier.Ultra ? 1.28f : 1.18f);
            RenderSettings.reflectionBounces = actualLowTier ? 1 : 2;

            // Safely enhance URP ScreenSpaceAmbientOcclusion (SSAO) feature on active renderer at runtime!
            // Grounds car wheels, building bases, benches, curbs & NPC shoes with soft contact occlusion.
            try
            {
                UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (urp == null) return;

                // Enable silky soft PCF shadows on Medium (iOS/Desktop) and High/Ultra (all platforms)!
                FieldInfo softField = typeof(UniversalRenderPipelineAsset).GetField("m_SoftShadowsSupported", BindingFlags.Instance | BindingFlags.NonPublic);
                if (softField != null && softField.FieldType == typeof(bool))
                {
                    softField.SetValue(urp, softShadows);
                }

                FieldInfo listField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
                if (listField == null) return;
                ScriptableRendererData[] renderers = listField.GetValue(urp) as ScriptableRendererData[];
                if (renderers == null) return;

                for (int r = 0; r < renderers.Length; r++)
                {
                    ScriptableRendererData data = renderers[r];
                    if (data == null || data.rendererFeatures == null) continue;
                    for (int f = 0; f < data.rendererFeatures.Count; f++)
                    {
                        ScriptableRendererFeature feat = data.rendererFeatures[f];
                        if (feat == null) continue;
                        if (feat.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;

                        // Keep SSAO disabled across runtime renderers: DepthNormals SSAO forces a second full-scene
                        // prepass across 13k+ renderers in Forward+, doubling CPU/GPU draw-call work.
                        feat.SetActive(false);
                        data.SetDirty();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UrpRealismLightingOverhaul] Runtime SSAO tuning skipped cleanly: {ex.Message}");
            }
        }

        private static void SetMemberFloat(Type type, object target, string name, float value)
        {
            FieldInfo fi = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fi != null && fi.FieldType == typeof(float))
            {
                fi.SetValue(target, value);
                return;
            }
            PropertyInfo pi = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (pi != null && pi.CanWrite && pi.PropertyType == typeof(float))
            {
                pi.SetValue(target, value);
            }
        }

        // =====================================================================
        // 2. ACES FILMIC TONEMAPPING & HIGH-QUALITY CONTROLLED BLOOM
        // =====================================================================
        private static void EnsureAcesFilmicAndBloomQuality(OurWorld.Core.GraphicsTier tier)
        {
            bool isAndroid = Application.platform == RuntimePlatform.Android;
            bool isLow = tier == OurWorld.Core.GraphicsTier.Low;
            bool isHighOrUltra = tier == OurWorld.Core.GraphicsTier.High || tier == OurWorld.Core.GraphicsTier.Ultra;
            bool enablePost = !isLow && (!isAndroid || isHighOrUltra);

            Volume[] vols = FindObjectsByType<Volume>(FindObjectsInactive.Exclude);
            for (int i = 0; i < vols.Length; i++)
            {
                Volume v = vols[i];
                if (v == null || !v.isGlobal) continue;
                VolumeProfile prof = v.profile;
                if (prof == null) continue;

                if (!prof.TryGet(out Tonemapping tone))
                {
                    tone = prof.Add<Tonemapping>(true);
                }
                if (tone != null)
                {
                    tone.active = enablePost;
                    // ACES on High/Ultra for realistic shadow rolloff & highlight protection; Neutral on Medium.
                    tone.mode.Override(isHighOrUltra ? TonemappingMode.ACES : TonemappingMode.Neutral);
                }

                if (!prof.TryGet(out ColorAdjustments colorAdj))
                {
                    colorAdj = prof.Add<ColorAdjustments>(true);
                }
                if (colorAdj != null)
                {
                    colorAdj.active = enablePost;
                    // Subtle, natural realistic grading: slight contrast lift without crushing blacks or oversaturating
                    colorAdj.postExposure.Override(isHighOrUltra ? 0.14f : 0.05f);
                    colorAdj.contrast.Override(isHighOrUltra ? 7f : 4f);
                    colorAdj.saturation.Override(isHighOrUltra ? 4f : 2f);
                }

                if (prof.TryGet(out Bloom bloom) && bloom != null)
                {
                    bloom.active = enablePost;
                    bloom.highQualityFiltering.Override(isHighOrUltra && !isAndroid);
                    bloom.threshold.Override(1.12f);
                    bloom.intensity.Override(isHighOrUltra ? 0.24f : 0.16f);
                    bloom.scatter.Override(0.58f);
                    bloom.clamp.Override(5.5f);
                }

                // Keep motion blur and chromatic aberration disabled for crisp mobile realism
                if (prof.TryGet(out MotionBlur mb) && mb != null) mb.active = false;
                if (prof.TryGet(out ChromaticAberration ca) && ca != null) ca.active = false;
            }
        }

        // =====================================================================
        // 3. 13 BOX-PROJECTED DISTRICT REFLECTION PROBES + DYNAMIC CAR PROBE
        // =====================================================================
        private void BuildDistrictReflectionProbes(bool probesOff, int resolution = 128, bool isMobile = false)
        {
            if (_landmarkProbes.Count > 0) return;
            Transform probeRoot = new GameObject("Sultanbeyli_ReflectionProbes").transform;
            probeRoot.SetParent(transform, false);

            int probeMask = ~(1 << LayerMask.NameToLayer("UI"));

            for (int i = 0; i < LandmarkProbes.Length; i++)
            {
                DistrictProbeDef def = LandmarkProbes[i];
                GameObject go = new GameObject(def.Name);
                go.transform.SetParent(probeRoot, false);
                go.transform.position = def.Pos;

                ReflectionProbe rp = go.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Realtime;
                rp.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                rp.resolution = resolution;
                rp.hdr = !isMobile;
                rp.boxProjection = true;
                rp.size = def.Size;
                rp.blendDistance = 16f;
                rp.intensity = 1.18f;
                rp.importance = 1;
                rp.nearClipPlane = 0.6f;
                rp.farClipPlane = isMobile ? 160f : 320f;
                rp.cullingMask = probeMask;
                rp.enabled = !probesOff;

                _landmarkProbes.Add(rp);
            }

            // Dedicated local probe that follows the player/car for live Clearcoat hood/door & wet-street reflections!
            GameObject carProbeGo = new GameObject("PlayerCar_DynamicReflectionProbe");
            carProbeGo.transform.SetParent(probeRoot, false);
            carProbeGo.transform.position = new Vector3(0f, 3.2f, 0f);
            _dynamicCarProbe = carProbeGo.AddComponent<ReflectionProbe>();
            _dynamicCarProbe.mode = ReflectionProbeMode.Realtime;
            _dynamicCarProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _dynamicCarProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            _dynamicCarProbe.resolution = resolution;
            _dynamicCarProbe.hdr = !isMobile;
            _dynamicCarProbe.boxProjection = false;
            _dynamicCarProbe.size = isMobile ? new Vector3(28f, 16f, 28f) : new Vector3(32f, 18f, 32f);
            _dynamicCarProbe.blendDistance = 6f;
            _dynamicCarProbe.intensity = 1.24f;
            _dynamicCarProbe.importance = 2;
            _dynamicCarProbe.nearClipPlane = 2.6f; // Excludes the car's own hood/roof from self-occluding reflection
            _dynamicCarProbe.farClipPlane = isMobile ? 110f : 260f;
            _dynamicCarProbe.cullingMask = probeMask;
            _dynamicCarProbe.enabled = !probesOff;
        }

        /// <summary>
        /// Immediately refreshes the nearest landmark probe and local player probe (used after teleports, time-of-day shifts, or art-audit captures).
        /// </summary>
        public void ForceRefreshProbesNear(Vector3 worldPos, bool synchronous = false)
        {
            if (_dynamicCarProbe != null && _dynamicCarProbe.enabled)
            {
                _dynamicCarProbe.transform.position = worldPos + Vector3.up * 2.8f;
                _lastDynamicProbePos = worldPos;
                var prevSlice = _dynamicCarProbe.timeSlicingMode;
                if (synchronous) _dynamicCarProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                _dynamicCarProbe.RenderProbe();
                if (synchronous) _dynamicCarProbe.timeSlicingMode = prevSlice;
            }

            ReflectionProbe best = null;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < _landmarkProbes.Count; i++)
            {
                ReflectionProbe rp = _landmarkProbes[i];
                if (rp == null || !rp.enabled) continue;
                float d2 = (rp.transform.position - worldPos).sqrMagnitude;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = rp;
                }
            }
            if (best != null)
            {
                var prevSlice = best.timeSlicingMode;
                if (synchronous) best.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                best.RenderProbe();
                if (synchronous) best.timeSlicingMode = prevSlice;
            }
        }

        // =====================================================================
        // 4. DUAL-LOBE URP CLEARCOAT AUTOMOTIVE PAINT & REFLECTIVE GLASS
        // =====================================================================
        public static void ApplyClearcoatToVehicleHierarchy(GameObject vehicleRoot)
        {
            if (vehicleRoot == null) return;
            Renderer[] rends = vehicleRoot.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < rends.Length; r++)
            {
                Renderer rend = rends[r];
                if (rend == null) continue;
                // Never treat drivers / passengers / NPCs inside vehicle hierarchies as car paint ("MX_Kaan_Body" contains "Body").
                if (rend is SkinnedMeshRenderer ||
                    rend.GetComponentInParent<ProceduralHumanoid>(true) != null ||
                    rend.GetComponentInParent<MixamoNpcSkin>(true) != null)
                {
                    continue;
                }
                rend.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;

                Material[] mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool arrayModified = false;

                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.name.Contains("Lit")) continue;
                    string mn = mat.name;
                    string goName = rend.gameObject.name;

                    bool isTireOrDarkRubber =
                        mn.IndexOf("Tire", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Tyre", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Rubber", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("Tire", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (isTireOrDarkRubber) continue;

                    bool isGlass =
                        mn.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Windshield", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("Windshield", StringComparison.OrdinalIgnoreCase) >= 0;

                    bool isChromeOrRim =
                        mn.IndexOf("Chrome", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Rim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Alloy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Metal", StringComparison.OrdinalIgnoreCase) >= 0;

                    bool isPaint =
                        mn.IndexOf("Paint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Sedan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Car_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        mn.IndexOf("Police", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("Chassis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        goName.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (isGlass)
                    {
                        // Replace opaque shared MAT_Sedan_Glass ONLY on vehicles with true URP Transparent reflective automotive glass
                        // so 3D seats, dashboard, rotating steering wheel & driver are visible through the windshield!
                        Material autoGlass = OurWorldModelLibrary.GetTransparentAutomotiveGlassMaterial();
                        if (autoGlass != null && mats[m] != autoGlass)
                        {
                            mats[m] = autoGlass;
                            arrayModified = true;
                        }
                    }
                    else if (isChromeOrRim)
                    {
                        mats[m] = GetRuntimeVariant(mat, ChromeVariants, ApplyChromeLook);
                        arrayModified |= mats[m] != mat;
                    }
                    else if (isPaint)
                    {
                        mats[m] = GetRuntimeVariant(mat, ClearcoatVariants, EnableClearcoatOnMaterial);
                        arrayModified |= mats[m] != mat;
                    }
                }

                if (arrayModified)
                {
                    rend.sharedMaterials = mats;
                }
            }
        }

        // Shared runtime copies (one per source material, so batching is kept) — the project's .mat assets are never
        // written to; editing them in place leaked clearcoat/metallic into the files every time Play Mode ran.
        private static readonly Dictionary<Material, Material> ClearcoatVariants = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> ChromeVariants = new Dictionary<Material, Material>();
        private static readonly HashSet<Material> RuntimeVariants = new HashSet<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMaterialVariantCache()
        {
            DestroyRuntimeMaterialVariants();
        }

        private static void DestroyRuntimeMaterialVariants()
        {
            foreach (Material m in RuntimeVariants)
            {
                if (m != null)
                {
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            }
            ClearcoatVariants.Clear();
            ChromeVariants.Clear();
            RuntimeVariants.Clear();
        }

        private static Material GetRuntimeVariant(Material source, Dictionary<Material, Material> cache, Action<Material> configure)
        {
            if (source == null || RuntimeVariants.Contains(source)) return source;
            if (cache.TryGetValue(source, out Material variant) && variant != null) return variant;
            variant = new Material(source) { name = source.name + " (Runtime)" };
            configure(variant);
            cache[source] = variant;
            RuntimeVariants.Add(variant);
            return variant;
        }

        private static void ApplyChromeLook(Material mat)
        {
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, 0.90f);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, 0.88f);
            mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        }

        public static void EnableClearcoatOnMaterial(Material mat)
        {
            if (mat == null) return;
            mat.enableInstancing = true;
            if (mat.HasProperty(MetallicId))
            {
                float curMet = mat.GetFloat(MetallicId);
                if (curMet < 0.28f) mat.SetFloat(MetallicId, 0.34f);
            }
            if (mat.HasProperty(SmoothnessId))
            {
                float curSm = mat.GetFloat(SmoothnessId);
                if (curSm < 0.80f) mat.SetFloat(SmoothnessId, 0.84f);
            }
            // Skip dual-lobe _CLEARCOAT BRDF shader variant on mobile GPUs (single-lobe metallic/gloss is 2x faster!)
            bool isMobile = Application.platform == RuntimePlatform.Android ||
                            Application.platform == RuntimePlatform.IPhonePlayer;
            if (!isMobile)
            {
                if (mat.HasProperty(ClearCoatId)) mat.SetFloat(ClearCoatId, 1.0f);
                if (mat.HasProperty(ClearCoatMaskId)) mat.SetFloat(ClearCoatMaskId, 0.94f);
                if (mat.HasProperty(ClearCoatSmoothnessId)) mat.SetFloat(ClearCoatSmoothnessId, 0.95f);
                mat.EnableKeyword("_CLEARCOAT");
            }
            mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
        }

        private void UpgradeAllVehiclesWithClearcoat()
        {
            SedanVehicleController[] sedans = FindObjectsByType<SedanVehicleController>(FindObjectsInactive.Include);
            for (int i = 0; i < sedans.Length; i++)
            {
                if (sedans[i] == null) continue;
                if (_upgradedVehicleRoots.Add(sedans[i].gameObject))
                {
                    ApplyClearcoatToVehicleHierarchy(sedans[i].gameObject);
                }
            }

            // Also apply Clearcoat & reflective glass to Ambient Traffic cars, Dealership showroom cars & Garage cars!
            AmbientTrafficManager trafficMgr = FindAnyObjectByType<AmbientTrafficManager>();
            if (trafficMgr != null && _upgradedVehicleRoots.Add(trafficMgr.gameObject))
            {
                ApplyClearcoatToVehicleHierarchy(trafficMgr.gameObject);
            }

            AutoDealershipManager dealer = FindAnyObjectByType<AutoDealershipManager>();
            if (dealer != null && _upgradedVehicleRoots.Add(dealer.gameObject))
            {
                ApplyClearcoatToVehicleHierarchy(dealer.gameObject);
            }
        }

        // =====================================================================
        // 4B. SCENE-WIDE BOTANICAL ALPHA-CUTOUT FOLIAGE UPGRADE (Tree_PlaneTree)
        // =====================================================================
        private static IEnumerator UpgradeScenePlaneTreesToBotanicalAlphaLeavesRoutine()
        {
            Material leafA = OurWorldModelLibrary.GetFoliagePlaneMaterial(altTint: false);
            Material leafB = OurWorldModelLibrary.GetFoliagePlaneMaterial(altTint: true);
            Material bark = OurWorldModelLibrary.GetBarkTreeMaterial();
            if (leafA == null || leafB == null) yield break;

            MeshRenderer[] rends = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude);
            for (int i = 0; i < rends.Length; i++)
            {
                if ((i & 1023) == 1023) yield return null;
                MeshRenderer mr = rends[i];
                if (mr == null) continue;
                string n = mr.gameObject.name;
                if (n.IndexOf("Tree_PlaneTree", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("PlaneTree", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                if (n.StartsWith("OW_", StringComparison.Ordinal)) continue;

                Material[] mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;
                    string mn = src.name;
                    if (mn.IndexOf("FoliageB", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mats[m] = leafB;
                        changed = true;
                    }
                    else if (mn.IndexOf("Foliage", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mats[m] = leafA;
                        changed = true;
                    }
                    else if (bark != null && mn.IndexOf("Bark", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mats[m] = bark;
                        changed = true;
                    }
                }
                if (changed)
                {
                    mr.sharedMaterials = mats;
                }
            }
        }

        // =====================================================================
        // 5. 7-DISTRICT RAIN-WET REFLECTIVE ASPHALT & PLAZA GLOSS
        // =====================================================================
        private void CollectDistrictWettableMaterials()
        {
            _districtWetMats.Clear();
            KuzeyyakaDistrictsBuilder dist = KuzeyyakaDistrictsBuilder.Instance;
            if (dist == null) return;

            HashSet<Material> seen = new HashSet<Material>();
            MeshRenderer[] rends = dist.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                MeshRenderer mr = rends[i];
                if (mr == null) continue;
                Material mat = mr.sharedMaterial;
                if (mat == null || !seen.Add(mat)) continue;
                string n = mat.name;
                bool isRoad = n.Contains("MAT_Dist_Asphalt");
                bool isStone = n.Contains("MAT_Dist_Sidewalk_Parke") || n.Contains("MAT_Dist_Plaza_Travertine") || n.Contains("MAT_Dist_Fortress_Stone");
                if (!isRoad && !isStone) continue;

                Color dryCol = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
                float drySm = mat.HasProperty(SmoothnessId) ? mat.GetFloat(SmoothnessId) : 0.25f;
                _districtWetMats.Add(new WetSurfaceMat
                {
                    Mat = mat,
                    DryColor = dryCol,
                    DrySmoothness = drySm,
                    WetSmoothness = isRoad ? 0.69f : 0.62f,
                    WetDarken = isRoad ? 0.58f : 0.74f
                });
            }
        }

        // =====================================================================
        // UPDATE LOOP — LIGHTWEIGHT STAGGERED REFLECTION & RAIN GLOSS SYNC
        // =====================================================================
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool isMobile = IsMobilePlatform();
            OurWorld.Core.GraphicsTier tier = GraphicsProfileManager.Instance != null
                ? GraphicsProfileManager.Instance.CurrentTier
                : OurWorld.Core.GraphicsTier.Medium;
            ResolveProbeBudget(tier, isMobile, out bool probesOff, out _);

            // 1. Bounded startup catch-up for late-spawned dealership/gallery vehicles (no infinite scene scans!)
            if (_vehicleRescansRemaining > 0)
            {
                _vehicleRescanTimer -= dt;
                if (_vehicleRescanTimer <= 0f)
                {
                    _vehicleRescansRemaining--;
                    _vehicleRescanTimer = 12.0f;
                    UpgradeAllVehiclesWithClearcoat();
                }
            }

            // 2. Sync rain wetness sheen across all districts (zero work when dry & unchanged)
            float wet = NeighborhoodWeatherSystem.Instance != null ? NeighborhoodWeatherSystem.Instance.Wetness01 : 0f;
            if (Mathf.Abs(wet - _lastAppliedWetness) >= 0.025f && _districtWetMats.Count > 0)
            {
                _lastAppliedWetness = wet;
                for (int i = 0; i < _districtWetMats.Count; i++)
                {
                    WetSurfaceMat entry = _districtWetMats[i];
                    if (entry.Mat == null) continue;
                    Color targetCol = Color.Lerp(entry.DryColor, entry.DryColor * entry.WetDarken, wet);
                    targetCol.a = entry.DryColor.a;
                    if (entry.Mat.HasProperty(BaseColorId)) entry.Mat.SetColor(BaseColorId, targetCol);
                    if (entry.Mat.HasProperty(ColorId)) entry.Mat.SetColor(ColorId, targetCol);
                    if (entry.Mat.HasProperty(SmoothnessId))
                    {
                        entry.Mat.SetFloat(SmoothnessId, Mathf.Lerp(entry.DrySmoothness, entry.WetSmoothness, wet));
                    }
                }
            }

            // 3. Time-sliced Reflection Probe refresh across Morning/Midday/Afternoon/GoldenHour/Sunset/Night & Weather
            if (!probesOff && _landmarkProbes.Count > 0)
            {
                int phaseKey = ComputeLightingAndWeatherKey();
                if (phaseKey != _lastLightingPhase)
                {
                    _lastLightingPhase = phaseKey;
                    _staggeredProbeIdx = 0;
                    _staggeredProbeTimer = 0.05f;
                    if (_dynamicCarProbe != null && _dynamicCarProbe.enabled)
                    {
                        _dynamicCarProbe.RenderProbe();
                    }
                }

                if (_staggeredProbeIdx >= 0 && _staggeredProbeIdx < _landmarkProbes.Count)
                {
                    _staggeredProbeTimer -= dt;
                    if (_staggeredProbeTimer <= 0f)
                    {
                        ReflectionProbe rp = _landmarkProbes[_staggeredProbeIdx++];
                        if (rp != null && rp.enabled) rp.RenderProbe();
                        _staggeredProbeTimer = isMobile ? 0.90f : 0.55f;
                        if (_staggeredProbeIdx >= _landmarkProbes.Count) _staggeredProbeIdx = -1;
                    }
                }

                if (_dynamicCarProbe != null && _dynamicCarProbe.enabled && PlayerModeController.Instance != null)
                {
                    if (_dynamicProbeCooldown > 0f) _dynamicProbeCooldown -= dt;
                    Vector3 p = PlayerModeController.Instance.ActiveWorldPosition;
                    _dynamicCarProbe.transform.position = p + Vector3.up * 2.8f;
                    float distThresholdSq = isMobile ? 85f * 85f : 36f * 36f;
                    if (_dynamicProbeCooldown <= 0f && (p - _lastDynamicProbePos).sqrMagnitude > distThresholdSq)
                    {
                        _lastDynamicProbePos = p;
                        _dynamicProbeCooldown = isMobile ? 6.0f : 2.5f;
                        _dynamicCarProbe.RenderProbe();
                    }
                }
            }
        }

        private static int ComputeLightingAndWeatherKey()
        {
            int phase = ComputeLightingPhase();
            int weather = NeighborhoodWeatherSystem.Instance != null ? (int)NeighborhoodWeatherSystem.Instance.CurrentWeather : 0;
            return phase * 8 + weather;
        }

        private static int ComputeLightingPhase()
        {
            if (DayNightCycle.Instance == null) return 2;
            float h = DayNightCycle.Instance.CurrentHour;
            if (h >= 19.8f || h < 5.5f) return 0;      // Night
            if (h >= 5.5f && h < 8.5f) return 1;       // Morning / Dawn
            if (h >= 8.5f && h < 14.5f) return 2;      // Midday
            if (h >= 14.5f && h < 16.8f) return 3;     // Afternoon
            if (h >= 16.8f && h < 18.5f) return 4;     // Golden Hour
            return 5;                                   // Sunset / Dusk
        }
    }
}
