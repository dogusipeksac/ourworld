using OurWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Realistic underwater camera atmosphere whenever Camera.main dips below any WaterZone surface
    /// (Sultanbeyli Göleti or Hamidiye Olympic Pool):
    /// - Applies dense turquoise-teal exponential underwater fog so distant buildings &amp; air dissolve into water depth.
    /// - Fades in a clean translucent underwater blue-green screen tint (underneath the HUD, raycastTarget = false).
    /// - Restores original RenderSettings fog cleanly the instant the camera surfaces.
    /// Zero extra lights, zero GC, zero extra binary assets.
    /// </summary>
    public sealed class UnderwaterCameraEffect : MonoBehaviour
    {
        public static UnderwaterCameraEffect Instance { get; private set; }

        private static readonly Color UnderwaterFogDay = new Color(0.06f, 0.32f, 0.38f, 1f);
        private static readonly Color UnderwaterFogNight = new Color(0.03f, 0.14f, 0.20f, 1f);
        private static readonly Color UnderwaterTintCol = new Color(0.05f, 0.36f, 0.44f, 1f);

        private static readonly int Swimmer = Shader.PropertyToID("_GridroamSwimmer");
        private Vector3 _lastPosition;
        private float _wake;
        private Image _tintOverlay;
        private bool _isUnderwater;
        private float _tintAlpha;

        private bool _savedFogEnabled;
        private FogMode _savedFogMode;
        private Color _savedFogColor;
        private float _savedFogDensity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_UnderwaterCameraEffect");
            go.AddComponent<UnderwaterCameraEffect>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildTintOverlay();
        }

        private void OnDestroy()
        {
            RestoreSurfaceFog();
            if (Instance == this) Instance = null;
        }

        private void BuildTintOverlay()
        {
            GameObject cGo = new GameObject("Canvas_UnderwaterTint", typeof(Canvas), typeof(CanvasScaler));
            cGo.transform.SetParent(transform, false);
            Canvas c = cGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = -5; // Behind HUD & touch buttons so UI stays 100% crisp!

            GameObject imgGo = new GameObject("Tint", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(cGo.transform, false);
            RectTransform rt = (RectTransform)imgGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            _tintOverlay = imgGo.GetComponent<Image>();
            _tintOverlay.raycastTarget = false;
            _tintOverlay.color = new Color(UnderwaterTintCol.r, UnderwaterTintCol.g, UnderwaterTintCol.b, 0f);
            _tintOverlay.enabled = false;
        }

        private void OnDisable()
        {
            if (Instance == this) Shader.SetGlobalVector(Swimmer, Vector4.zero);
        }

        private void UpdateWake()
        {
            var mode = PlayerModeController.Instance;
            var foot = mode != null ? mode.FootController : null;
            bool active = foot != null && foot.IsSwimming && !foot.IsUnderwater;
            if (!active && _wake == 0f) return;
            Vector3 p = active ? foot.transform.position : _lastPosition;
            Vector3 motion = p - _lastPosition;
            motion.y = 0;
            float speed = motion.magnitude / Mathf.Max(Time.deltaTime, .001f);
            float strength = active ? Mathf.Lerp(.23f, 1f, speed / 2.5f) : 0f;
            _wake = Mathf.MoveTowards(_wake, strength, Time.deltaTime * 2f);
            _lastPosition = p;
            Shader.SetGlobalVector(Swimmer, new Vector4(p.x, p.z, _wake,
                foot != null ? foot.transform.eulerAngles.y * Mathf.Deg2Rad : 0f));
        }

        private void LateUpdate()
        {
            UpdateWake();
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 camPos = cam.transform.position;
            bool submerged = WaterZone.TrySampleWater(camPos, out float surfY, out _) && camPos.y < surfY - 0.03f;

            if (submerged && !_isUnderwater)
            {
                _savedFogEnabled = RenderSettings.fog;
                _savedFogMode = RenderSettings.fogMode;
                _savedFogColor = RenderSettings.fogColor;
                _savedFogDensity = RenderSettings.fogDensity;
                _isUnderwater = true;
            }
            else if (!submerged && _isUnderwater)
            {
                RestoreSurfaceFog();
            }

            if (_isUnderwater)
            {
                bool isNight = RenderSettings.ambientIntensity < 0.45f ||
                               (DayNightCycle.Instance != null && (DayNightCycle.Instance.CurrentHour < 6f || DayNightCycle.Instance.CurrentHour >= 19.5f));
                Color fogCol = isNight ? UnderwaterFogNight : UnderwaterFogDay;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = fogCol;
                RenderSettings.fogDensity = 0.095f;
            }
            bool natural = false;
            if (_isUnderwater && OurWorld.Diving.DiveView.TryWater(camPos, surfY, out Color haze, out float density))
            {
                natural = true;
                RenderSettings.fogColor = haze;
                RenderSettings.fogDensity = density;
            }

            float targetAlpha = _isUnderwater ? (natural ? 0.05f : 0.36f) : 0f;
            _tintAlpha = Mathf.MoveTowards(_tintAlpha, targetAlpha, Time.unscaledDeltaTime * 3.8f);
            if (_tintOverlay != null)
            {
                bool show = _tintAlpha > 0.004f;
                if (_tintOverlay.enabled != show) _tintOverlay.enabled = show;
                if (show)
                {
                    _tintOverlay.color = new Color(UnderwaterTintCol.r, UnderwaterTintCol.g, UnderwaterTintCol.b, _tintAlpha);
                }
            }
        }

        private void RestoreSurfaceFog()
        {
            if (!_isUnderwater) return;
            _isUnderwater = false;
            RenderSettings.fog = _savedFogEnabled;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogDensity = _savedFogDensity;
        }
    }
}
