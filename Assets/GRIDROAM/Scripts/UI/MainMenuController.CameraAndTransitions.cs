using System;
using System.Collections;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Input;
using OurWorld.Jobs;
using OurWorld.Missions;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    public sealed partial class MainMenuController
    {
        public void CycleVista(int direction)
        {
            if (!IsOpen || IsTransitioning) return;
            GameFeelAudio.PlayUiClick();
            _usingCustomPreview = false;
            _usingPlayerOrbitVista = false;
            _vistaTimer = 0f;
            int len = ScenicVistas.Length;
            _currentVistaIndex = (_currentVistaIndex + direction + len) % len;
            TriggerVistaCrossFade();
            UpdateVistaLabel();
            SnapCameraToActiveVista();
        }

        private void TriggerVistaCrossFade()
        {
            if (_vistaFlashScrim == null) return;
            _vistaFlashAlpha = 0.28f;
            _vistaFlashScrim.color = new Color(0.016f, 0.028f, 0.056f, _vistaFlashAlpha);
            _vistaFlashScrim.gameObject.SetActive(true);
        }

        public void SelectVista(int index, bool instant = false)
        {
            _usingCustomPreview = false;
            _usingPlayerOrbitVista = false;
            _vistaTimer = 0f;
            _currentVistaIndex = Mathf.Clamp(index, 0, ScenicVistas.Length - 1);
            UpdateVistaLabel();
            if (instant) SnapCameraToActiveVista();
        }

        public void SetPreviewTimePreset(float hour)
        {
            GameFeelAudio.PlayUiClick();
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.PreviewArrival(false);
                DayNightCycle.Instance.SetTimeOfDay(hour);
            }
            RefreshSettingsUiState();
            RefreshWorldSnapshot();
        }

        // =====================================================================
        // CAMERA TOUR & SEAMLESS SWOOP TRANSITION
        // =====================================================================

        private void ConfigureInitialVistaForOpen(bool asPauseMenu)
        {
            _usingPlayerOrbitVista = false;

            if (asPauseMenu && PlayerModeController.Instance != null)
            {
                Vector3 focus = PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 1.35f;
                bool indoors = (_cameraRig != null && _cameraRig.IsIndoors) ||
                               Physics.Raycast(focus, Vector3.up, 4.5f, ~0, QueryTriggerInteraction.Ignore);
                if (!indoors)
                {
                    _usingPlayerOrbitVista = true;
                    Vector3 camBack = _mainCamera != null ? -_mainCamera.transform.forward : Vector3.back;
                    camBack.y = 0f;
                    if (camBack.sqrMagnitude < 0.01f) camBack = Vector3.back;
                    camBack.Normalize();
                    Vector3 camRight = Vector3.Cross(Vector3.up, -camBack).normalized;
                    // Frame the player slightly to the right of center so they sit cleanly in the open window
                    _playerOrbitLookAt = focus - camRight * 1.4f;
                    _playerOrbitBasePos = focus + camBack * 10.0f + camRight * 1.8f + Vector3.up * 5.2f;
                    _camInitialized = false;
                    return;
                }
            }

            if (!asPauseMenu)
            {
                _currentVistaIndex = 6; // Sultanbeyli lake promenade
            }
            _camInitialized = false;
        }

        private void GetDesiredMenuCameraTarget(out Vector3 pos, out Vector3 lookAt, out float fov)
        {
            if (_usingCustomPreview)
            {
                Vector3 forward = (_customPreviewLookAt - _customPreviewPos).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                pos = _customPreviewPos
                      + right * (Mathf.Sin(_orbitClock * 0.24f) * 0.95f)
                      + Vector3.up * (Mathf.Cos(_orbitClock * 0.19f) * 0.28f);
                lookAt = _customPreviewLookAt;
                fov = 54f;
                return;
            }

            if (_usingPlayerOrbitVista)
            {
                float angle = Mathf.Sin(_orbitClock * 0.16f) * 16f;
                Vector3 offset = _playerOrbitBasePos - _playerOrbitLookAt;
                Vector3 rotated = Quaternion.Euler(0f, angle, 0f) * offset;
                pos = _playerOrbitLookAt + rotated + Vector3.up * (Mathf.Sin(_orbitClock * 0.25f) * 0.28f);
                // Keep nearby walls from cutting across the paused player's view.
                var view = pos - _playerOrbitLookAt;
                if (Physics.SphereCast(_playerOrbitLookAt,.28f,view.normalized,out var hit,view.magnitude,
                                       Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    pos = _playerOrbitLookAt + view.normalized*Mathf.Max(.5f,hit.distance-.2f);
                lookAt = _playerOrbitLookAt;
                fov = 55f;
                return;
            }

            ScenicVista v = ScenicVistas[_currentVistaIndex];
            Vector3 vFwd = (v.LookAt - v.BasePos).normalized;
            Vector3 vRight = Vector3.Cross(Vector3.up, vFwd).normalized;
            float t = _orbitClock * v.SwaySpeed;
            pos = v.BasePos
                  + vFwd * (Mathf.Sin(t * 0.54f) * 1.65f)
                  + vRight * (Mathf.Sin(t) * (v.SwayRadius * 1.25f))
                  + Vector3.up * (Mathf.Sin(t * 0.72f) * 0.42f);
            lookAt = v.LookAt + vRight * (Mathf.Cos(t * 0.48f) * 0.55f);
            fov = v.Fov;
        }

        private void SnapCameraToActiveVista()
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;

            GetDesiredMenuCameraTarget(out Vector3 pos, out Vector3 lookAt, out float fov);
            _camSmoothPos = pos;
            _camSmoothLookAt = lookAt;
            _camSmoothFov = fov;
            _camInitialized = true;

            _mainCamera.transform.position = pos;
            _mainCamera.transform.LookAt(lookAt);
            _mainCamera.fieldOfView = fov;
        }

        private void UpdateScenicCamera(float dt)
        {
            if (_mainCamera == null) _mainCamera = Camera.main;
            if (_mainCamera == null) return;

            GetDesiredMenuCameraTarget(out Vector3 targetPos, out Vector3 targetLook, out float targetFov);

            // If target is far away (vista switch), snap cleanly instead of flying through buildings
            if (!_camInitialized || Vector3.Distance(_camSmoothPos, targetPos) > 14f)
            {
                _camSmoothPos = targetPos;
                _camSmoothLookAt = targetLook;
                _camSmoothFov = targetFov;
                _camInitialized = true;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-3.2f * dt);
                _camSmoothPos = Vector3.Lerp(_camSmoothPos, targetPos, blend);
                _camSmoothLookAt = Vector3.Lerp(_camSmoothLookAt, targetLook, blend);
                _camSmoothFov = Mathf.Lerp(_camSmoothFov, targetFov, blend);
            }

            _mainCamera.transform.position = _camSmoothPos;
            Vector3 dir = _camSmoothLookAt - _camSmoothPos;
            if (dir.sqrMagnitude > 0.001f)
            {
                _mainCamera.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
            _mainCamera.fieldOfView = _camSmoothFov;
        }

        private IEnumerator FadeMenuInRoutine()
        {
            _menuCanvasGroup.alpha = 0f;
            _menuCanvasGroup.interactable = false;
            _menuCanvasGroup.blocksRaycasts = true;

            const float duration = 0.28f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float k = 1f - Mathf.Pow(1f - u, 3f); // Smooth cubic-out deceleration
                _menuCanvasGroup.alpha = k;
                if (_leftRailRect != null)
                {
                    _leftRailRect.anchoredPosition = new Vector2(Mathf.Lerp(-28f, 0f, k), 0f);
                }
                if (_rightInfoGroup != null && ActiveDrawer == MenuDrawer.None)
                {
                    _rightInfoGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.10f) / 0.90f));
                }
                if (_brandLogoRect != null)
                {
                    float s = Mathf.Lerp(0.95f, 1f, k);
                    _brandLogoRect.localScale = new Vector3(s, s, 1f);
                }
                yield return null;
            }

            if (_brandLogoRect != null) _brandLogoRect.localScale = Vector3.one;
            if (_rightInfoGroup != null && ActiveDrawer == MenuDrawer.None) _rightInfoGroup.alpha = 1f;
            _menuCanvasGroup.alpha = 1f;
            _menuCanvasGroup.interactable = true;
            if (_leftRailRect != null) _leftRailRect.anchoredPosition = Vector2.zero;
            _transitionRoutine = null;
        }

        private void StartEnterWorldTransition(int teleportToDistrictIndex, bool openGuideAfter, int launchSportIndex = -1, int teleportToSimIndex = -1)
        {
            if (_drawerAnimRoutine != null)
            {
                StopCoroutine(_drawerAnimRoutine);
                _drawerAnimRoutine = null;
            }
            if (_transitionRoutine != null) StopCoroutine(_transitionRoutine);
            _transitionRoutine = StartCoroutine(EnterWorldSwoopRoutine(teleportToDistrictIndex, openGuideAfter, launchSportIndex, teleportToSimIndex));
        }

        private IEnumerator EnterWorldSwoopRoutine(int districtIndex, bool openGuideAfter, int launchSportIndex = -1, int teleportToSimIndex = -1)
        {
            IsTransitioning = true;
            _menuCanvasGroup.interactable = false;
            _menuCanvasGroup.blocksRaycasts = false;

            bool isEn = IsEnglish();
            string arrivalToast = null;
            bool hasExplicitTeleport = !openGuideAfter &&
                (launchSportIndex >= 0 || teleportToSimIndex >= 0 || districtIndex >= 0);

            // Free instant teleport from Main / Pause Menu (works in every build — no ads, no fee).
            if (hasExplicitTeleport)
            {
                if (PrisonSystem.IsPlayerInPrison)
                {
                    arrivalToast = isEn
                        ? "You are in prison! Pay bail or finish community service first."
                        : "Cezaevindesin! Önce kefalet öde veya toplum hizmetini tamamla.";
                }
                else if (PhonePanelController.MenuTeleportRefused(out string refused))
                {
                    arrivalToast = refused;
                }
                else if (launchSportIndex >= 0 && launchSportIndex < QuickSports.Length)
                {
                    SportQuickOption s = QuickSports[launchSportIndex];
                    string sportName = isEn ? s.NameEn : s.NameTr;
                    if (PhonePanelController.TeleportFreeFromMenu(s.ExitPos, s.ExitYaw))
                    {
                        arrivalToast = (isEn ? "Teleported: " : "Işınlandın: ") + sportName;
                        AnalyticsService.LogEvent("menu_fast_travel", ("kind", "sport"), ("destination", sportName));
                    }
                    else
                    {
                        PhonePanelController.Instance?.SetCustomWaypoint(s.ExitPos, sportName);
                        arrivalToast = isEn
                            ? $"GPS Route Set: {sportName}"
                            : $"GPS Rotası Çizildi: {sportName}";
                    }
                }
                else if (teleportToSimIndex >= 0 && teleportToSimIndex < SimulationOptions.Length)
                {
                    SimulationTeleportOption s = SimulationOptions[teleportToSimIndex];
                    string simName = isEn ? s.NameEn : s.NameTr;
                    if (PhonePanelController.TeleportFreeFromMenu(s.SpawnPos, s.SpawnYaw))
                    {
                        BringOwnCar(s);
                        arrivalToast = (isEn ? "Teleported: " : "Işınlandın: ") + simName;
                        AnalyticsService.LogEvent("menu_fast_travel", ("kind", "simulation"), ("destination", simName));
                    }
                    else
                    {
                        PhonePanelController.Instance?.SetCustomWaypoint(s.SpawnPos, simName);
                        arrivalToast = isEn
                            ? $"GPS Route Set: {simName}"
                            : $"GPS Rotası Çizildi: {simName}";
                    }
                }
                else if (districtIndex >= 0 && districtIndex < Districts.Length)
                {
                    DistrictOption s = Districts[districtIndex];
                    string distName = isEn ? s.NameEn : s.NameTr;
                    if (PhonePanelController.TeleportFreeFromMenu(s.SpawnPos, s.SpawnYaw))
                    {
                        arrivalToast = (isEn ? "Teleported: " : "Işınlandın: ") + distName;
                        AnalyticsService.LogEvent("menu_fast_travel", ("kind", "district"), ("destination", distName));
                    }
                    else
                    {
                        PhonePanelController.Instance?.SetCustomWaypoint(s.SpawnPos, distName);
                        arrivalToast = isEn
                            ? $"GPS Route Set: {distName}"
                            : $"GPS Rotası Çizildi: {distName}";
                    }
                }
            }

            // Brand-new save pressing Start Story (not explicit menu teleport) -> seamless handover into the Opening Film!
            if (!IsPauseMode && !openGuideAfter && !hasExplicitTeleport && StoryIntroOverlay.ShouldPlayForCurrentSave())
            {
                const float filmHandoverFade = 0.30f;
                float fElapsed = 0f;
                if (_vistaFlashScrim != null)
                {
                    _vistaFlashScrim.color = new Color(0.01f, 0.015f, 0.025f, 0f);
                    _vistaFlashScrim.gameObject.SetActive(true);
                }
                while (fElapsed < filmHandoverFade)
                {
                    fElapsed += Time.unscaledDeltaTime;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fElapsed / filmHandoverFade));
                    _menuCanvasGroup.alpha = 1f - k;
                    if (_vistaFlashScrim != null)
                        _vistaFlashScrim.color = new Color(0.01f, 0.015f, 0.025f, k);
                    yield return null;
                }

                if (_vistaFlashScrim != null) _vistaFlashScrim.gameObject.SetActive(false);
                _menuCanvasGroup.alpha = 0f;
                _canvasObj.SetActive(false);
                IsOpen = false;
                IsTransitioning = false;
                ActiveDrawer = MenuDrawer.None;
                ReleaseGameplayLock();
                _transitionRoutine = null;

                DayNightCycle.Instance?.PreviewArrival(false);
                if (StoryIntroOverlay.TryBeginPrologueImmediate())
                {
                    yield break;
                }
            }

            if (_cameraRig != null)
            {
                _cameraRig.SnapBehindTargetImmediate();
            }

            Vector3 startPos = _mainCamera != null ? _mainCamera.transform.position : Vector3.zero;
            Quaternion startRot = _mainCamera != null ? _mainCamera.transform.rotation : Quaternion.identity;
            float startFov = _mainCamera != null ? _mainCamera.fieldOfView : 56f;

            Vector3 endPos = startPos;
            Quaternion endRot = startRot;
            float endFov = 58f;
            bool hasTargetPose = _cameraRig != null && _cameraRig.TryGetGameplayPose(out endPos, out endRot, out endFov);

            float travelDist = hasTargetPose ? Vector3.Distance(startPos, endPos) : 0f;
            if (hasTargetPose && travelDist > 26f && !openGuideAfter)
            {
                // GTA V 2-Stage Sky-Switch Swoop: lift toward the sky from the vista, then dive from an aerial overlook onto Deniz's shoulder
                Vector3 liftPos = startPos + Vector3.up * 8.5f;
                Quaternion liftRot = Quaternion.Slerp(startRot, Quaternion.Euler(22f, startRot.eulerAngles.y, 0f), 0.35f);
                const float liftDur = 0.48f;
                float lElapsed = 0f;
                if (_vistaFlashScrim != null)
                {
                    _vistaFlashScrim.color = new Color(0.015f, 0.025f, 0.045f, 0f);
                    _vistaFlashScrim.gameObject.SetActive(true);
                }
                while (lElapsed < liftDur)
                {
                    lElapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(lElapsed / liftDur);
                    float ease = u * u;
                    _menuCanvasGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, u);
                    if (_leftRailRect != null)
                        _leftRailRect.anchoredPosition = new Vector2(Mathf.Lerp(0f, -36f, u), 0f);
                    if (_mainCamera != null)
                    {
                        _mainCamera.transform.position = Vector3.Lerp(startPos, liftPos, ease);
                        _mainCamera.transform.rotation = Quaternion.Slerp(startRot, liftRot, ease);
                        _mainCamera.fieldOfView = Mathf.Lerp(startFov, 60f, ease);
                    }
                    if (_vistaFlashScrim != null && u > 0.45f)
                    {
                        float veil = Mathf.InverseLerp(0.45f, 1f, u);
                        _vistaFlashScrim.color = new Color(0.015f, 0.025f, 0.045f, veil);
                    }
                    yield return null;
                }

                Vector3 diveOffset = (endPos - (endPos + (endRot * Vector3.forward) * 4.5f)).normalized * 15f;
                startPos = endPos + diveOffset + Vector3.up * 19f;
                startRot = Quaternion.LookRotation(((endPos + (endRot * Vector3.forward) * 3.5f) - startPos).normalized, Vector3.up);
                startFov = 50f;
            }

            DayNightCycle.Instance?.PreviewArrival(false);
            float swoopDuration = hasTargetPose ? (openGuideAfter ? 0.34f : (travelDist > 26f ? 1.25f : 0.74f)) : 0.24f;
            float fadeDuration = 0.22f;
            float arcLift = hasTargetPose ? Mathf.Clamp(Vector3.Distance(startPos, endPos) * 0.12f, 0.35f, 3.6f) : 0f;

            float elapsed = 0f;
            while (elapsed < swoopDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / swoopDuration);
                float smooth = u * u * (3f - 2f * u);

                if (_menuCanvasGroup.alpha > 0.001f)
                {
                    float uiAlpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration));
                    _menuCanvasGroup.alpha = uiAlpha;
                    if (_leftRailRect != null)
                    {
                        _leftRailRect.anchoredPosition = new Vector2(Mathf.Lerp(0f, -32f, 1f - uiAlpha), 0f);
                    }
                }

                if (_vistaFlashScrim != null && _vistaFlashScrim.gameObject.activeSelf)
                {
                    float veil = Mathf.Lerp(1f, 0f, Mathf.Clamp01(u / 0.45f));
                    _vistaFlashScrim.color = new Color(0.015f, 0.025f, 0.045f, veil);
                    if (veil <= 0.005f) _vistaFlashScrim.gameObject.SetActive(false);
                }

                if (_mainCamera != null && hasTargetPose)
                {
                    Vector3 pos = Vector3.Lerp(startPos, endPos, smooth);
                    pos.y += Mathf.Sin(smooth * Mathf.PI) * arcLift;
                    _mainCamera.transform.position = pos;
                    _mainCamera.transform.rotation = Quaternion.Slerp(startRot, endRot, smooth);
                    _mainCamera.fieldOfView = Mathf.Lerp(startFov, endFov, smooth);
                }

                yield return null;
            }

            if (_vistaFlashScrim != null) _vistaFlashScrim.gameObject.SetActive(false);

            _menuCanvasGroup.alpha = 0f;
            _canvasObj.SetActive(false);

            if (_cameraRig != null)
            {
                _cameraRig.ExternalCameraControl = false;
            }

            IsOpen = false;
            IsTransitioning = false;
            ActiveDrawer = MenuDrawer.None;
            ReleaseGameplayLock();

            if (_hud != null)
            {
                _hud.SetHudVisible(true, 0.24f);
            }

            if (!string.IsNullOrEmpty(arrivalToast) && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.RaiseStatusMessage(arrivalToast);
                GameFeelAudio.SpawnBurst(
                    PlayerModeController.Instance.ActiveWorldPosition + Vector3.up * 1.2f,
                    AccentTeal,
                    count: 10,
                    spread: 0.6f);
            }

            if (openGuideAfter && PhonePanelController.Instance != null && !PhonePanelController.Instance.IsOpen)
            {
                PhonePanelController.Instance.Open();
            }

            _transitionRoutine = null;
        }

        private void ReleaseGameplayLock()
        {
            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(_modalLockToken, false);
            }
        }

    }
}
