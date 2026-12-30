using System;
using OurWorld.IslandRules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OurWorld.Core
{
    public enum GraphicsTier
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Ultra = 3
    }

    /// <summary>
    /// Manages shared Android & iOS Low and Medium URP graphics profiles at runtime.
    /// Low profile trims shadow distance, disables post-processing, lowers render scale,
    /// and notifies world systems (like traffic density) to keep a stable 30 FPS on both Android and iPhone.
    /// </summary>
    public class GraphicsProfileManager : MonoBehaviour
    {
        public const float WorldFarClip = 1850f;

        public static GraphicsProfileManager Instance { get; private set; }

        [Header("URP Pipeline Assets")]
        [SerializeField] private UniversalRenderPipelineAsset lowPipelineAsset;
        [SerializeField] private UniversalRenderPipelineAsset mediumPipelineAsset;

        [Header("Runtime Overrides")]
        [SerializeField] private int mobileTargetFps = 60;
        [SerializeField] private int editorTargetFps = 60;
        [SerializeField] private float lowRenderScale = 0.75f;
        [SerializeField] private float lowShadowDistance = 26f;
        [SerializeField] private float mediumRenderScale = 0.98f;
        [SerializeField] private float mediumShadowDistance = 45f; // the main scene serializes 45

        public GraphicsTier CurrentTier { get; private set; } = GraphicsTier.Medium;
        public GraphicsTier UserPreferredTier { get; private set; } = GraphicsTier.Medium;
        public int ThermalLevel => _heatPolicy.Level;
        public event Action<GraphicsTier> OnTierChanged;

#if OURWORLD_PERF || UNITY_EDITOR
        /// <summary>
        /// Performance benchmark switch (-perfGovernor off): freezes dynamic resolution scaling and HeatPolicy
        /// downgrades so quality, renderScale, and targetFrameRate remain constant during measurement.
        /// Never compiled into store builds.
        /// </summary>
        public bool PerfGovernorDisabled { get; set; }

        public void PerfApplyFixedProfile(GraphicsTier? tierOverride, bool disableGovernor)
        {
            PerfGovernorDisabled = disableGovernor;
            if (!disableGovernor && !tierOverride.HasValue)
            {
                return;
            }
            if (disableGovernor)
            {
                _heatPolicy = default;
                _dynamicScaleFactor = 1.0f;
                _thermalSampleTimer = 0f;
                _frameTimeAccum = 0f;
                _frameCountAccum = 0;
                _workAccum = 0f;
                _workCount = 0;
            }

            GraphicsTier target = tierOverride ?? CurrentTier;
            ApplyTierInternal(target, persist: false, updatePreference: true);
            if (disableGovernor)
            {
                bool isMobile = Application.platform == RuntimePlatform.Android ||
                                Application.platform == RuntimePlatform.IPhonePlayer;
                Application.targetFrameRate = isMobile ? _preferredMobileFps : editorTargetFps;
            }
        }
#endif

        private HeatPolicy _heatPolicy;
        private float _thermalSampleTimer;
        private float _frameTimeAccum;
        private int _frameCountAccum;
        private float _workAccum;
        private int _workCount;
        private float _warmupRemaining = 6f;
        private int _preferredMobileFps = 60;
        private float _lastLowMemCleanupTime = -60f;
        private float _baseTierRenderScale = 0.75f;
        private float _dynamicScaleFactor = 1.0f;
        private readonly FrameTiming[] _frameTimings = new FrameTiming[1];

        private static readonly string[] MultiLodShaders =
        {
            "GRIDROAM/MobilePBR",
            "GRIDROAM/WorldKit",
            "GRIDROAM/Coachwork",
            "GRIDROAM/Ground",
            "GRIDROAM/Foliage",
            "GRIDROAM/Character",
            "GRIDROAM/BosphorusSurface",
            "GRIDROAM/LakeSurface",
            "GRIDROAM/IslandOceanSurface",
            "GRIDROAM/ClearPoolSurface"
        };

        private static void ApplyCustomShaderLod(int maxLod)
        {
            for (int i = 0; i < MultiLodShaders.Length; i++)
            {
                Shader s = Shader.Find(MultiLodShaders[i]);
                if (s != null) s.maximumLOD = maxLod;
            }
        }

        public void ConfigureAssets(UniversalRenderPipelineAsset lowAsset, UniversalRenderPipelineAsset mediumAsset)
        {
            lowPipelineAsset = lowAsset;
            mediumPipelineAsset = mediumAsset;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            Application.lowMemory += HandleLowMemoryWarning;
        }

        private void OnDestroy()
        {
            Application.lowMemory -= HandleLowMemoryWarning;
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Responds to iOS/Android OS memory pressure (didReceiveMemoryWarning) before Jetsam/OOM kills the app:
        /// steps down to Low graphics tier and frees unused assets + managed heap (throttled to 15s).
        /// </summary>
        private void HandleLowMemoryWarning()
        {
#if OURWORLD_PERF || UNITY_EDITOR
            if (!PerfGovernorDisabled && CurrentTier != GraphicsTier.Low)
#else
            if (CurrentTier != GraphicsTier.Low)
#endif
            {
                ApplyTierInternal(GraphicsTier.Low, persist: false, updatePreference: false);
            }
            if (Time.realtimeSinceStartup - _lastLowMemCleanupTime >= 15f)
            {
                _lastLowMemCleanupTime = Time.realtimeSinceStartup;
                Resources.UnloadUnusedAssets();
                GC.Collect();
            }
        }

        private void Start()
        {
            QualitySettings.vSyncCount = 0;
            bool isMobileDevice = Application.platform == RuntimePlatform.Android ||
                                  Application.platform == RuntimePlatform.IPhonePlayer;
            // Override legacy scene-serialized 30 FPS cap so modern Android & iOS phones run at smooth 60 FPS
            // (ultra-budget Android hardware <=4.5 GB RAM targets 45 FPS, and thermal guard still steps down to 30 FPS if hot).
            bool ultraBudgetAndroid = Application.platform == RuntimePlatform.Android && IsUltraBudgetAndroidHardware();
            _preferredMobileFps = ultraBudgetAndroid ? 45 : Mathf.Max(60, mobileTargetFps);
            Application.targetFrameRate = isMobileDevice ? _preferredMobileFps : editorTargetFps;
            if (isMobileDevice)
            {
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }

            int savedTier = SaveManager.Instance != null ? SaveManager.Instance.Data.graphicsTierIndex : (int)GraphicsTier.Medium;
            bool userPicked = PlayerPrefs.GetInt("OW_UserPickedTier", 0) != 0;
            if (!userPicked)
            {
                if (Application.platform == RuntimePlatform.Android && IsBudgetAndroidHardware())
                {
                    savedTier = (int)GraphicsTier.Low;
                }
                else if (Application.platform == RuntimePlatform.IPhonePlayer &&
                         SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize <= 4200)
                {
                    // Protect 3-4 GB RAM iPhones (iPhone 8/X/XR/11/12/13/SE) from iOS Jetsam OOM kills!
                    savedTier = (int)GraphicsTier.Low;
                }
            }
            UserPreferredTier = (GraphicsTier)Mathf.Clamp(savedTier, 0, 3);
            ApplyTier(UserPreferredTier, persist: false);
        }

        public static bool IsUltraBudgetAndroidHardware()
        {
            if (SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize <= 4500) return true;
            if (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize <= 1600) return true;
            return false;
        }

        public static bool IsBudgetAndroidHardware()
        {
            if (SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize <= 6400) return true;
            if (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize <= 2400) return true;
            if (SystemInfo.processorFrequency > 0 && SystemInfo.processorFrequency <= 2250) return true;
            string gpu = SystemInfo.graphicsDeviceName ?? string.Empty;
            return gpu.IndexOf("Mali-G5", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Mali-G6", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Mali-G71", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Mali-G72", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Mali-G76", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Mali-G77", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Mali-T", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Adreno (TM) 5", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Adreno (TM) 61", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Adreno (TM) 62", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("Adreno (TM) 64", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("PowerVR", StringComparison.OrdinalIgnoreCase) >= 0
                || gpu.IndexOf("IMG", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Update()
        {
#if OURWORLD_PERF || UNITY_EDITOR
            if (PerfGovernorDisabled)
            {
                return;
            }
#endif
            if (_warmupRemaining > 0f)
            {
                _warmupRemaining -= Time.unscaledDeltaTime;
                return;
            }

            if (!Application.isFocused || Time.timeScale <= 0.01f || OurWorld.UI.MainMenuController.IsMenuActive)
            {
                _thermalSampleTimer = 0f;
                _frameTimeAccum = 0f;
                _frameCountAccum = 0;
                _workAccum = 0f;
                _workCount = 0;
                return;
            }

            // Real work, without the idle wait for the frame cap. cpuFrameTime is not used: it includes that wait,
            // so at the 30 FPS cap it always read 33 ms and the cap was never lifted.
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _frameTimings) > 0)
            {
                FrameTiming t = _frameTimings[0];
                double main = Math.Max(0.0, t.cpuMainThreadFrameTime - t.cpuMainThreadPresentWaitTime);
                double work = Math.Max(main, Math.Max(t.cpuRenderThreadFrameTime, t.gpuFrameTime));
                if (t.cpuMainThreadFrameTime > 0.1 && t.gpuFrameTime > 0.1) // without the GPU a slow GPU would look idle
                {
                    _workAccum += (float)work;
                    _workCount++;
                }
            }

            _frameTimeAccum += Time.unscaledDeltaTime * 1000f;
            _frameCountAccum++;
            _thermalSampleTimer += Time.unscaledDeltaTime;

            if (_thermalSampleTimer >= 1f && _frameCountAccum > 0)
            {
                float frameMs = _frameTimeAccum / _frameCountAccum;
                float workMs = _workCount * 2 >= _frameCountAccum ? _workAccum / _workCount : 0f;
                float avgMs = workMs > 0f ? Mathf.Min(workMs, frameMs) : frameMs;
                _thermalSampleTimer = 0f;
                _frameTimeAccum = 0f;
                _frameCountAccum = 0;
                _workAccum = 0f;
                _workCount = 0;

                bool isMobile = Application.platform == RuntimePlatform.Android ||
                                Application.platform == RuntimePlatform.IPhonePlayer;

                // Dynamic Resolution Governor (mobile only; desktop/editor stays crisp at native 1.0x
                // so bilinear sub-pixel rescaling never causes ground textures to crawl while walking).
                if (isMobile)
                {
                    float prevFactor = _dynamicScaleFactor;
                    float budgetMs = 1000f / Mathf.Max(1, Application.targetFrameRate);
                    if (avgMs > budgetMs * 1.29f)
                    {
                        _dynamicScaleFactor = Mathf.Max(0.82f, _dynamicScaleFactor - (avgMs > budgetMs * 1.74f ? 0.08f : 0.04f));
                    }
                    else if (avgMs < budgetMs * 0.81f && _dynamicScaleFactor < 1.0f)
                    {
                        _dynamicScaleFactor = Mathf.Min(1.0f, _dynamicScaleFactor + 0.03f);
                    }

                    if (!Mathf.Approximately(prevFactor, _dynamicScaleFactor))
                    {
                        UniversalRenderPipelineAsset urpNow = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                        if (urpNow != null)
                        {
                            urpNow.renderScale = Mathf.Clamp(_baseTierRenderScale * _dynamicScaleFactor, 0.55f, 1.0f);
                        }
                    }
                }

                if (!isMobile) return;

                HeatPolicy.Judge(frameMs, workMs, Application.targetFrameRate, out bool severe, out bool overloaded);
                ApplyThermalSample(warning: false, severe: severe, overloaded: overloaded);
            }
        }

        /// <summary>Feeds a 1Hz thermal/load sample into HeatPolicy without ever overwriting saved user preference.</summary>
        public bool ApplyThermalSample(bool warning, bool severe, bool overloaded)
        {
            if (!_heatPolicy.Sample(warning, severe, overloaded)) return false;
            ApplyThermalOverrideState();
            return true;
        }

        private void ApplyThermalOverrideState()
        {
            GraphicsTier target = _heatPolicy.Level == 0 ? UserPreferredTier : GraphicsTier.Low;
            if (CurrentTier != target)
            {
                ApplyTierInternal(target, persist: false, updatePreference: false);
            }

            bool isMobile = Application.platform == RuntimePlatform.Android ||
                            Application.platform == RuntimePlatform.IPhonePlayer;
            if (isMobile)
            {
                Application.targetFrameRate = _heatPolicy.Level >= 2 ? HeatPolicy.CappedFps : _preferredMobileFps;
            }
        }

        public void CycleTier()
        {
            PlayerPrefs.SetInt("OW_UserPickedTier", 1);
            GraphicsTier next = (GraphicsTier)(((int)UserPreferredTier + 1) % 4);
            ApplyTier(next, persist: true);
        }

        public void ApplyTier(GraphicsTier tier, bool persist = true)
        {
            ApplyTierInternal(tier, persist: persist, updatePreference: true);
        }

        private void ApplyTierInternal(GraphicsTier tier, bool persist, bool updatePreference)
        {
            if (updatePreference)
            {
                UserPreferredTier = tier;
                if (_heatPolicy.Level > 0 && tier > GraphicsTier.Low)
                {
                    // Respect user preference in SaveData, but keep active thermal guard until cooldown clears
                    if (persist && SaveManager.Instance != null)
                        SaveManager.Instance.SetGraphicsTier((int)tier);
                    return;
                }
            }

            CurrentTier = tier;
            bool isLow = tier == GraphicsTier.Low;
            bool isHigh = tier == GraphicsTier.High;
            bool isUltra = tier == GraphicsTier.Ultra;
            bool isHighOrUltra = isHigh || isUltra;
            bool isAndroid = Application.platform == RuntimePlatform.Android;
            bool isIos = Application.platform == RuntimePlatform.IPhonePlayer;
            bool isMobile = isAndroid || isIos;

            float effRenderScale;
            float effShadowDist;
            int effCascades;
            int effMsaa;
            float effLodBias;
            int effAdditionalLights;

            switch (tier)
            {
                case GraphicsTier.Low:
                    effRenderScale = isAndroid ? 0.65f : lowRenderScale;
                    effShadowDist = isAndroid ? 0f : lowShadowDistance;
                    effCascades = 1;
                    effMsaa = 1;
                    effLodBias = isAndroid ? 0.55f : 0.70f;
                    effAdditionalLights = isAndroid ? 0 : (isIos ? 2 : 2);
                    break;
                case GraphicsTier.High:
                    effRenderScale = isAndroid ? 0.92f : 1.00f;
                    effShadowDist = isAndroid ? 38f : (isIos ? 58f : 75f);
                    effCascades = 2;
                    effMsaa = 2;
                    effLodBias = isAndroid ? 0.90f : 1.12f;
                    effAdditionalLights = isAndroid ? 2 : 4;
                    break;
                case GraphicsTier.Ultra:
                    effRenderScale = 1.00f;
                    effShadowDist = isAndroid ? 52f : (isIos ? 82f : 115f);
                    effCascades = isMobile ? 2 : 4;
                    effMsaa = isAndroid ? 2 : 4;
                    effLodBias = isAndroid ? 1.05f : 1.35f;
                    effAdditionalLights = isAndroid ? 3 : 6;
                    break;
                default: // GraphicsTier.Medium
                    effRenderScale = isAndroid ? 0.80f : (isIos ? Mathf.Min(mediumRenderScale, 0.95f) : 1.0f);
                    effShadowDist = isAndroid ? 20f : (isIos ? Mathf.Min(mediumShadowDistance, 34f) : Mathf.Min(mediumShadowDistance, 45f));
                    effCascades = isAndroid ? 1 : 2;
                    effMsaa = isAndroid ? 1 : 2;
                    effLodBias = isAndroid ? 0.72f : 0.90f;
                    effAdditionalLights = isAndroid ? 1 : 3;
                    break;
            }

            _baseTierRenderScale = effRenderScale;
            Shader.SetGlobalFloat("_WorldRich", isLow ? 0f : 1f); // surface relief, wall weathering and road cracks
            Shader.SetGlobalFloat("_WorldQualityTier", (float)(int)tier); // 0=Low, 1=Med, 2=High, 3=Ultra
            // Apply Shader LOD strictly per-custom-shader (NEVER set Shader.globalMaximumLOD < 300 globally,
            // because Unity's built-in URP/Lit only defines LOD 300 and falls back to magenta error shader!).
            Shader.globalMaximumLOD = int.MaxValue;
            int customShaderLod = isLow ? 150 : (isHighOrUltra ? 350 : 250);
            ApplyCustomShaderLod(customShaderLod);
            // Low tier drops texture mipmap level by 1 (75% less texture VRAM & bandwidth on 3-4 GB phones)
            QualitySettings.globalTextureMipmapLimit = isLow ? 1 : 0;
            _dynamicScaleFactor = 1.0f;

            UniversalRenderPipelineAsset targetAsset = isLow ? lowPipelineAsset : mediumPipelineAsset;
            UniversalRenderPipelineAsset activeUrp = targetAsset != null
                ? targetAsset
                : GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

            if (targetAsset != null)
            {
                QualitySettings.renderPipeline = targetAsset;
                GraphicsSettings.defaultRenderPipeline = targetAsset;
            }

            if (activeUrp != null)
            {
                activeUrp.renderScale = effRenderScale;
                activeUrp.shadowDistance = effShadowDist;
                activeUrp.shadowCascadeCount = effCascades;
                activeUrp.supportsCameraOpaqueTexture = false;
                activeUrp.supportsCameraDepthTexture = false;
                activeUrp.msaaSampleCount = effMsaa;
                activeUrp.maxAdditionalLightsCount = effAdditionalLights;
                if (isMobile)
                {
                    activeUrp.supportsHDR = isUltra && !isAndroid;
                }
                else
                {
                    activeUrp.supportsHDR = !isLow;
                }
            }

            // Keep anisotropic filtering active on Medium/High/Ultra across all platforms so grazing-angle
            // ground, asphalt & tile textures stay rock-solid without swimming or moire as you walk.
            QualitySettings.anisotropicFiltering = (isAndroid && isLow)
                ? AnisotropicFiltering.Disable
                : (isUltra ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable);
            QualitySettings.lodBias = effLodBias;
            QualitySettings.maximumLODLevel = isLow ? 1 : 0;
            // 2-bone skinning + callback reuse cuts CPU/GPU character overhead across all platforms
            QualitySettings.skinWeights = isUltra && !isMobile ? SkinWeights.FourBones : SkinWeights.TwoBones;
            Physics.reuseCollisionCallbacks = true;
            Time.maximumDeltaTime = 0.066f;
            if (isMobile)
            {
                QualitySettings.asyncUploadTimeSlice = 2;
                QualitySettings.asyncUploadBufferSize = 16;
                if (isAndroid)
                {
                    QualitySettings.antiAliasing = 0;
                    QualitySettings.shadows = isLow
                        ? UnityEngine.ShadowQuality.Disable
                        : (isHighOrUltra ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.HardOnly);
                    QualitySettings.particleRaycastBudget = isLow ? 16 : (isHighOrUltra ? 64 : 48);
                    QualitySettings.anisotropicFiltering = isLow ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
                    Time.fixedDeltaTime = isLow ? 0.025f : 0.02f;
                    Physics.defaultSolverIterations = isLow ? 4 : 6;
                    if (RenderSettings.sun != null)
                    {
                        RenderSettings.sun.shadows = isLow
                            ? LightShadows.None
                            : (isHighOrUltra ? LightShadows.Soft : LightShadows.Hard);
                    }
                }
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                // One value for every tier: a nearer plane cuts buildings and the sea off in mid-view. What is drawn far away is limited by the LOD groups, which fade.
                mainCam.farClipPlane = WorldFarClip;
                if (isAndroid)
                {
                    mainCam.allowHDR = false;
                    mainCam.allowMSAA = isHighOrUltra;
                }

                UniversalAdditionalCameraData camData = mainCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    bool enablePost = !isLow && (!isAndroid || isHighOrUltra);
                    camData.renderPostProcessing = enablePost;
                    camData.antialiasing = enablePost
                        ? AntialiasingMode.FastApproximateAntialiasing
                        : AntialiasingMode.None;
                    if (isAndroid)
                    {
                        camData.requiresDepthOption = CameraOverrideOption.Off;
                        camData.requiresColorOption = CameraOverrideOption.Off;
                    }
                }
            }

            if (persist && SaveManager.Instance != null)
            {
                SaveManager.Instance.SetGraphicsTier((int)tier);
            }

            OnTierChanged?.Invoke(CurrentTier);
            Debug.Log($"[GraphicsProfileManager] Applied {CurrentTier} profile (Platform={Application.platform}, TargetFPS={Application.targetFrameRate}, RenderScale={effRenderScale:F2}, ShadowDist={effShadowDist:F0}).");
        }
    }
}
