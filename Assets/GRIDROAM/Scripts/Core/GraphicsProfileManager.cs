using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OurWorld.Core
{
    public enum GraphicsTier
    {
        Low = 0,
        Medium = 1
    }

    /// <summary>
    /// Manages shared Android & iOS Low and Medium URP graphics profiles at runtime.
    /// Low profile trims shadow distance, disables post-processing, lowers render scale,
    /// and notifies world systems (like traffic density) to keep a stable 30 FPS on both Android and iPhone.
    /// </summary>
    public class GraphicsProfileManager : MonoBehaviour
    {
        public static GraphicsProfileManager Instance { get; private set; }

        [Header("URP Pipeline Assets")]
        [SerializeField] private UniversalRenderPipelineAsset lowPipelineAsset;
        [SerializeField] private UniversalRenderPipelineAsset mediumPipelineAsset;

        [Header("Runtime Overrides")]
        [SerializeField] private int mobileTargetFps = 30;
        [SerializeField] private int editorTargetFps = 60;
        [SerializeField] private float lowRenderScale = 0.75f;
        [SerializeField] private float lowShadowDistance = 26f;
        [SerializeField] private float mediumRenderScale = 0.98f;
        [SerializeField] private float mediumShadowDistance = 45f; // the main scene serializes 45

        public GraphicsTier CurrentTier { get; private set; } = GraphicsTier.Medium;
        public event Action<GraphicsTier> OnTierChanged;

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
        }

        private void Start()
        {
            QualitySettings.vSyncCount = 0;
            bool isMobileDevice = Application.platform == RuntimePlatform.Android ||
                                  Application.platform == RuntimePlatform.IPhonePlayer;
            Application.targetFrameRate = isMobileDevice ? mobileTargetFps : editorTargetFps;
            if (isMobileDevice)
            {
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }

            int savedTier = SaveManager.Instance != null ? SaveManager.Instance.Data.graphicsTierIndex : (int)GraphicsTier.Medium;
            ApplyTier((GraphicsTier)Mathf.Clamp(savedTier, 0, 1), persist: false);
        }

        public void CycleTier()
        {
            GraphicsTier next = CurrentTier == GraphicsTier.Low ? GraphicsTier.Medium : GraphicsTier.Low;
            ApplyTier(next, persist: true);
        }

        public void ApplyTier(GraphicsTier tier, bool persist = true)
        {
            CurrentTier = tier;
            bool isLow = tier == GraphicsTier.Low;
            bool isAndroid = Application.platform == RuntimePlatform.Android;
            bool isMobile = isAndroid || Application.platform == RuntimePlatform.IPhonePlayer;

            float effRenderScale = isLow
                ? (isAndroid ? 0.72f : lowRenderScale)
                : (isAndroid ? 0.85f : mediumRenderScale);
            float effShadowDist = isLow
                ? (isAndroid ? 20f : lowShadowDistance)
                : (isAndroid ? 32f : mediumShadowDistance);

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

                // Trim heavy GPU features on mobile (especially Android Adreno/Mali GPUs):
                // 4x MSAA + HDR + 3 shadow cascades + 8 per-pixel lights causes severe frame drops on Android.
                if (isMobile)
                {
                    activeUrp.msaaSampleCount = isLow ? 1 : (isAndroid ? 2 : 2);
                    activeUrp.supportsHDR = false;
                    activeUrp.shadowCascadeCount = isLow ? 1 : 2;
                    activeUrp.maxAdditionalLightsCount = isLow ? 2 : 4;
                    activeUrp.supportsCameraOpaqueTexture = false;
                    activeUrp.supportsCameraDepthTexture = false;
                }
            }

            QualitySettings.lodBias = isLow ? 0.70f : (isAndroid ? 0.85f : 1.0f);
            QualitySettings.maximumLODLevel = isLow ? 1 : 0;
            if (isMobile)
            {
                // 2-bone skinning cuts vertex skinning cost in half across 100+ neighborhood NPCs
                QualitySettings.skinWeights = SkinWeights.TwoBones;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                float targetFarClip = isMobile
                    ? (isLow ? 280f : (isAndroid ? 420f : 560f))
                    : 960f;
                mainCam.farClipPlane = targetFarClip;

                UniversalAdditionalCameraData camData = mainCam.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = !isLow && !isAndroid;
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
