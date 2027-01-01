using OurWorld.Core;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Rotates a HUD compass arrow toward the active navigation target
    /// (active Side Job target, Phone custom waypoint, or active Story Mission anchor)
    /// and displays remaining distance in meters.
    /// </summary>
    public class ObjectiveWaypointIndicator : MonoBehaviour
    {
        [SerializeField] private GameObject container;
        [SerializeField] private RectTransform arrowRect;
        [SerializeField] private Text distanceText;
        [SerializeField] private Graphic arrowGraphic;

        private static readonly Color MissionTint = new Color(0.92f, 0.74f, 0.34f, 1f);
        private static readonly Color AccentTealTint = new Color(0.31f, 0.70f, 0.66f, 1f);

        private Camera _cachedMainCam;
        private bool _subCanvasChecked;
        private bool _hasArrowTint;
        private bool _lastArrowIsAccent;
        private int _lastDisplayedMeters = -1;
        private string _lastDisplayedUnit;
        private string _cachedUnitLang;
        private string _cachedUnitValue = "m";
        private readonly string[] _distanceStringCache = new string[1024];

        public void Configure(GameObject root, RectTransform arrow, Text distLabel)
        {
            container = root;
            arrowRect = arrow;
            distanceText = distLabel;
            if (arrowRect != null)
            {
                arrowGraphic = arrowRect.GetComponent<Graphic>();
            }
        }

        public static bool TryGetActiveNavigationTarget(out Vector3 worldTarget, out bool isSideOrCustomTarget)
        {
            return TryGetActiveNavigationTarget(out worldTarget, out isSideOrCustomTarget, out _, out _, out _);
        }

        public static bool TryGetActiveNavigationTarget(
            out Vector3 worldTarget,
            out bool isSideOrCustomTarget,
            out string label,
            out Color accentColor,
            out bool isCustomPlayerPin)
        {
            worldTarget = Vector3.zero;
            isSideOrCustomTarget = false;
            label = string.Empty;
            accentColor = MissionTint;
            isCustomPlayerPin = false;

            bool en = LocalizationService.IsEnglish;

            if (JobManager.Instance != null && JobManager.Instance.HasActiveWaypoint)
            {
                worldTarget = JobManager.Instance.ActiveWaypointPosition;
                isSideOrCustomTarget = true;
                label = en ? "Active Job" : "Aktif İş";
                accentColor = AccentTealTint;
                return true;
            }

            if (OurWorld.World.IslandBusSystem.Instance != null && OurWorld.World.IslandBusSystem.Instance.HasDriverWaypoint)
            {
                worldTarget = OurWorld.World.IslandBusSystem.Instance.ActiveDriverStopPosition;
                isSideOrCustomTarget = true;
                label = en ? "Next Bus Stop" : "Sıradaki Durak";
                accentColor = OurWorldUiKit.AccentGold;
                return true;
            }

            MissionManager mm = MissionManager.Instance;
            if (mm != null && mm.ActiveMission != null && !mm.IsInFreeRoam && !mm.IsFailed)
            {
                if (mm.CurrentStep != null && mm.CurrentStep.stepType == MissionStepType.EvadePolice)
                {
                    return false;
                }
                if (mm.CurrentTargetAnchor != null)
                {
                    worldTarget = mm.CurrentTargetAnchor.transform.position;
                    isSideOrCustomTarget = false;
                    label = !string.IsNullOrEmpty(mm.ActiveMission.titleKey)
                        ? LocalizationService.Tr(mm.ActiveMission.titleKey, en ? "Mission" : "Görev")
                        : (en ? "Mission" : "Görev");
                    accentColor = MissionTint;
                    return true;
                }
            }

            if (PhonePanelController.Instance != null && PhonePanelController.Instance.HasCustomWaypoint)
            {
                worldTarget = PhonePanelController.Instance.CustomWaypointPosition;
                isSideOrCustomTarget = true;
                isCustomPlayerPin = true;
                string customLbl = PhonePanelController.Instance.CustomWaypointLabel;
                label = !string.IsNullOrEmpty(customLbl) ? customLbl : (en ? "Waypoint" : "Hedef");
                accentColor = PhonePanelController.Instance.CustomWaypointColor;
                return true;
            }

            // In Free Roam: point 1-to-1 to the available Sultanbeyli GTA mission start marker on the street!
            if (KuzeyyakaStoryChainController.TryGetAvailableMissionMarker(out Vector3 markerPos, out string mTr, out string mEn, out _, out _, out _))
            {
                worldTarget = markerPos;
                isSideOrCustomTarget = false;
                label = en ? (string.IsNullOrEmpty(mEn) ? "Story Mission" : mEn) : (string.IsNullOrEmpty(mTr) ? "Hikâye Görevi" : mTr);
                accentColor = MissionTint;
                return true;
            }

            return false;
        }

        private void LateUpdate()
        {
            PlayerModeController player = PlayerModeController.Instance;
            if (_cachedMainCam == null) _cachedMainCam = Camera.main;
            Camera mainCam = _cachedMainCam;

            if (player == null || mainCam == null || !TryGetActiveNavigationTarget(out Vector3 targetWorldPos, out bool isAccent))
            {
                if (container != null && container.activeSelf)
                {
                    container.SetActive(false);
                }
                return;
            }

            if (container != null && !container.activeSelf)
            {
                container.SetActive(true);
            }
            if (container != null && !_subCanvasChecked)
            {
                _subCanvasChecked = true;
                if (container.GetComponent<Canvas>() == null && container.GetComponentInChildren<Selectable>(true) == null)
                {
                    Canvas sub = container.AddComponent<Canvas>();
                    sub.overrideSorting = false;
                }
            }

            if (arrowGraphic == null && arrowRect != null)
            {
                arrowGraphic = arrowRect.GetComponent<Graphic>();
            }
            if (arrowGraphic != null && (!_hasArrowTint || _lastArrowIsAccent != isAccent))
            {
                _hasArrowTint = true;
                _lastArrowIsAccent = isAccent;
                arrowGraphic.color = isAccent ? AccentTealTint : MissionTint;
            }

            Vector3 fromPos = player.ActiveWorldPosition;
            Vector3 toTarget = targetWorldPos - fromPos;
            float distance = toTarget.magnitude;

            Vector3 flatTarget = new Vector3(toTarget.x, 0f, toTarget.z);
            Vector3 flatCamForward = new Vector3(mainCam.transform.forward.x, 0f, mainCam.transform.forward.z);

            if (arrowRect != null && flatTarget.sqrMagnitude > 0.01f && flatCamForward.sqrMagnitude > 0.001f)
            {
                float signedAngle = Vector3.SignedAngle(flatCamForward.normalized, flatTarget.normalized, Vector3.up);
                arrowRect.localEulerAngles = new Vector3(0f, 0f, -signedAngle);
            }

            if (distanceText != null)
            {
                string curLang = LocalizationService.Instance != null ? LocalizationService.Instance.CurrentLanguage : string.Empty;
                if (!string.Equals(curLang, _cachedUnitLang, System.StringComparison.Ordinal))
                {
                    _cachedUnitLang = curLang;
                    _cachedUnitValue = LocalizationService.Tr("ui.hud.distance_unit", "m");
                    System.Array.Clear(_distanceStringCache, 0, _distanceStringCache.Length);
                }

                int meters = Mathf.Max(0, Mathf.RoundToInt(distance));
                if (meters != _lastDisplayedMeters || !string.Equals(_cachedUnitValue, _lastDisplayedUnit, System.StringComparison.Ordinal))
                {
                    _lastDisplayedMeters = meters;
                    _lastDisplayedUnit = _cachedUnitValue;
                    if (meters < _distanceStringCache.Length)
                    {
                        string cached = _distanceStringCache[meters];
                        if (cached == null)
                        {
                            cached = $"{meters} {_cachedUnitValue}";
                            _distanceStringCache[meters] = cached;
                        }
                        distanceText.text = cached;
                    }
                    else
                    {
                        distanceText.text = $"{meters} {_cachedUnitValue}";
                    }
                }
            }
        }
    }
}
