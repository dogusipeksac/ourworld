using System.Collections;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Adds two high-impact mobile UX controls cleanly at runtime using OurWorldUiKit:
    /// 1. Mobile Driving Utility Bar (Horn, 3-Station Turkish FM Radio, Headlights) attached to DrivingControlsRoot
    ///    so iPhone & iPad players can tap Horn / Radio / Headlights just like desktop H / R / L keys.
    /// 2. Photo Mode toggle button: hides the entire HUD cleanly so players can orbit the camera freely
    ///    and capture crisp full-screen screenshots at Atlas AVM Rooftop, Sultanbeyli Lake, or beside tuned cars!
    /// </summary>
    public sealed class MobileDrivingAndPhotoHud : MonoBehaviour
    {
        public static MobileDrivingAndPhotoHud Instance { get; private set; }

        private Text _hornLabel;
        private Text _radioLabel;
        private Text _lightsLabel;
        private Text _driveCamLabel;
        private Text _footCrouchLabel;
        private Text _footDodgeLabel;
        private Text _footCamLabel;
        private GameObject _photoBtnObject;
        private Text _photoBtnLabel;
        private GameObject _cityHubBtnObject;
        private Text _cityHubBtnLabel;
        private GameObject _photoExitOverlay;
        private Text _photoExitLabel;
        private Text _photoSnapLabel;
        private bool _inPhotoMode;
        private ThirdPersonCameraRig _camRig;

        public bool IsPhotoModeActive => _inPhotoMode;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            if (FindAnyObjectByType<GameHUDController>() == null) return;
            GameObject go = new GameObject("OurWorld_MobileDrivingAndPhotoHud");
            go.AddComponent<MobileDrivingAndPhotoHud>();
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
            // Wait 1 frame so GameHUDController and OurWorldHudThemeApplier finish initializing
            yield return null;
            OurWorldUiKit.EnsureInitialized();

            GameHUDController hud = FindAnyObjectByType<GameHUDController>();
            if (hud != null)
            {
                BuildDrivingUtilityBar(hud.transform);
                BuildOnFootTacticalBar(hud.transform);
                BuildPhotoModeControls(hud.transform);
            }

            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }
            _camRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_camRig != null)
            {
                _camRig.OnCameraModeChanged += HandleCameraModeChanged;
            }
            RefreshLabels();
        }

        private void OnDestroy()
        {
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }
            if (_camRig != null)
            {
                _camRig.OnCameraModeChanged -= HandleCameraModeChanged;
            }
            if (Instance == this) Instance = null;
        }

        private void HandleLanguageChanged(string _) => RefreshLabels();
        private void HandleCameraModeChanged(bool _) => RefreshLabels();

        private void Update()
        {
            if (_photoBtnObject != null)
            {
                PlayerModeController pm = PlayerModeController.Instance;
                bool wanted = OurWorld.World.PoliceWantedSystem.Instance != null && OurWorld.World.PoliceWantedSystem.Instance.IsWanted;
                bool showPhotoBtn = !_inPhotoMode && !wanted && pm != null && pm.CurrentMode == ControlMode.OnFoot;
                if (_photoBtnObject.activeSelf != showPhotoBtn)
                {
                    _photoBtnObject.SetActive(showPhotoBtn);
                }
                if (_cityHubBtnObject != null)
                {
                    bool showHub = !_inPhotoMode && pm != null && !pm.IsModalLocked && !MainMenuController.IsMenuActive;
                    if (_cityHubBtnObject.activeSelf != showHub) _cityHubBtnObject.SetActive(showHub);
                }
            }

            if (!_inPhotoMode) return;

            bool modalOpened = MainMenuController.IsMenuActive ||
                               (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen) ||
                               (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked);

            if (modalOpened)
            {
                ExitPhotoMode(restoreHud: !MainMenuController.IsMenuActive);
            }
        }

        private void BuildDrivingUtilityBar(Transform hudRoot)
        {
            Transform drivingRoot = FindDescendant(hudRoot, "DrivingControls")
                                    ?? FindDescendant(hudRoot, "DrivingControlsRoot");
            if (drivingRoot == null) return;

            GameObject bar = new GameObject("MobileDrivingUtilityBar", typeof(RectTransform));
            bar.transform.SetParent(drivingRoot, false);
            RectTransform rt = (RectTransform)bar.transform;
            // Positioned cleanly above Left Steering buttons (zero overlap with Top-Center Waypoint / Mission / Race HUD!)
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(30f, 240f);
            rt.sizeDelta = new Vector2(426f, 58f);

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("Btn_CarHorn", bar.transform, "Korna", 18,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.AccentGold, OurWorldUiKit.BorderSubtle, out _hornLabel, () =>
                {
                    PlayerModeController mode = PlayerModeController.Instance;
                    if (mode != null && mode.IsDriving && mode.CurrentVehicle != null)
                    {
                        mode.CurrentVehicle.TriggerHorn();
                    }
                });

            OurWorldUiKit.CreatePillButton("Btn_CarRadio", bar.transform, "Radyo", 18,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.AccentTeal, OurWorldUiKit.BorderSubtle, out _radioLabel, () =>
                {
                    PlayerModeController mode = PlayerModeController.Instance;
                    if (mode != null && mode.IsDriving && mode.CurrentVehicle != null)
                    {
                        mode.CurrentVehicle.CycleCarRadio();
                    }
                });

            OurWorldUiKit.CreatePillButton("Btn_CarLights", bar.transform, "Far", 18,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _lightsLabel, () =>
                {
                    PlayerModeController mode = PlayerModeController.Instance;
                    if (mode != null && mode.IsDriving && mode.CurrentVehicle != null)
                    {
                        mode.CurrentVehicle.ToggleHeadlights();
                    }
                });

            OurWorldUiKit.CreatePillButton("Btn_DriveCam", bar.transform, "Kam", 18,
                OurWorldUiKit.SurfaceBg, new Color(0.54f, 0.88f, 1.0f), OurWorldUiKit.BorderSubtle, out _driveCamLabel, () =>
                {
                    OurWorld.Input.InputHub.Instance?.TriggerTouchCycleCamera();
                });
        }

        private void BuildOnFootTacticalBar(Transform hudRoot)
        {
            Transform footRoot = FindDescendant(hudRoot, "OnFootControls")
                                 ?? FindDescendant(hudRoot, "OnFootControlsRoot");
            if (footRoot == null) return;

            GameObject bar = new GameObject("MobileGtaTacticalBar", typeof(RectTransform));
            bar.transform.SetParent(footRoot, false);
            RectTransform rt = (RectTransform)bar.transform;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 18f);
            rt.sizeDelta = new Vector2(456f, 62f);

            HorizontalLayoutGroup hlg = bar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            OurWorldUiKit.CreatePillButton("Btn_CrouchSlide", bar.transform, "Eğil / Kay", 20,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.AccentTeal, OurWorldUiKit.BorderSubtle, out _footCrouchLabel, () =>
                {
                    OurWorld.Input.InputHub.Instance?.TriggerTouchCrouchSlide();
                });

            OurWorldUiKit.CreatePillButton("Btn_DodgeRoll", bar.transform, "Takla", 20,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.AccentGold, OurWorldUiKit.BorderSubtle, out _footDodgeLabel, () =>
                {
                    OurWorld.Input.InputHub.Instance?.TriggerTouchDodgeRoll();
                });

            OurWorldUiKit.CreatePillButton("Btn_FootCam", bar.transform, "Kamera", 20,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _footCamLabel, () =>
                {
                    OurWorld.Input.InputHub.Instance?.TriggerTouchCycleCamera();
                });
        }

        private void BuildPhotoModeControls(Transform hudRoot)
        {
            Transform safeArea = hudRoot.Find("SafeAreaRoot") ?? hudRoot;

            Button photoBtn = OurWorldUiKit.CreatePillButton("Btn_PhotoMode", safeArea, "Foto", 20,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out _photoBtnLabel, EnterPhotoMode);
            _photoBtnObject = photoBtn.gameObject;
            RectTransform prt = (RectTransform)photoBtn.transform;
            prt.anchorMin = new Vector2(1f, 1f);
            prt.anchorMax = new Vector2(1f, 1f);
            prt.pivot = new Vector2(1f, 1f);
            prt.anchoredPosition = new Vector2(-20f, -186f);
            prt.sizeDelta = new Vector2(164f, 58f);

            // 1-Tap Illustrated "Şehir / City Hub" button beside Photo Mode!
            Button hubBtn = OurWorldUiKit.CreatePillButton("Btn_OpenWorldCityHub", safeArea, "Şehir", 19,
                OurWorldUiKit.SurfaceActive, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentTeal, out _cityHubBtnLabel, () =>
                {
                    OpenWorldSandboxHubPanel.OpenToTab(0);
                });
            OurWorldItemIcons.AttachLeftIconBadge(hubBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.RaceFlag), 36f, 8f, OurWorldUiKit.AccentTeal);
            _cityHubBtnLabel.rectTransform.offsetMin = new Vector2(48f, 2f);
            _cityHubBtnObject = hubBtn.gameObject;
            RectTransform hrt = (RectTransform)hubBtn.transform;
            hrt.anchorMin = new Vector2(1f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(1f, 1f);
            hrt.anchoredPosition = new Vector2(-194f, -186f);
            hrt.sizeDelta = new Vector2(162f, 58f);

            // Dedicated minimal exit button on its own safe-area overlay canvas so it stays visible while HUD is hidden!
            GameObject cGo = new GameObject("PhotoModeExitCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            cGo.transform.SetParent(transform, false);
            Canvas c = cGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 165;
            CanvasScaler cs = cGo.GetComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(cs);
            RectTransform photoSafe = OurWorldUiKit.EnsureSafeAreaContainer(cGo.transform);

            Button exitBtn = OurWorldUiKit.CreatePillButton("Btn_ExitPhotoMode", photoSafe, "✕ Fotoğraf Modundan Çık", 22,
                new Color(0.06f, 0.09f, 0.14f, 0.78f), OurWorldUiKit.AccentGold, OurWorldUiKit.BorderSubtle, out _photoExitLabel, () => ExitPhotoMode(true));
            RectTransform ert = (RectTransform)exitBtn.transform;
            ert.anchorMin = new Vector2(1f, 1f);
            ert.anchorMax = new Vector2(1f, 1f);
            ert.pivot = new Vector2(1f, 1f);
            ert.anchoredPosition = new Vector2(-24f, -20f);
            ert.sizeDelta = new Vector2(316f, 62f);

            // Illustrated Camera Shutter Button for Photography Quests!
            Button snapBtn = OurWorldUiKit.CreatePillButton("Btn_SnapPhotoQuest", photoSafe, "Fotoğraf Çek", 22,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _photoSnapLabel, () =>
                {
                    OurWorld.World.ParkourAndPhotoQuestManager.Instance?.CapturePhotoQuestShot();
                });
            OurWorldItemIcons.AttachLeftIconBadge(snapBtn.transform, OurWorldItemIcons.Get(OurWorldIconId.CameraPhoto), 44f, 10f, new Color(0f, 0f, 0f, 0.25f));
            _photoSnapLabel.rectTransform.offsetMin = new Vector2(60f, 4f);
            RectTransform snrt = (RectTransform)snapBtn.transform;
            snrt.anchorMin = new Vector2(0.5f, 0f);
            snrt.anchorMax = new Vector2(0.5f, 0f);
            snrt.pivot = new Vector2(0.5f, 0f);
            snrt.anchoredPosition = new Vector2(0f, 28f);
            snrt.sizeDelta = new Vector2(276f, 66f);

            _photoExitOverlay = cGo;
            _photoExitOverlay.SetActive(false);
        }

        public void OpenPhotoModePublic() => EnterPhotoMode();

        private void EnterPhotoMode()
        {
            if (_inPhotoMode) return;
            _inPhotoMode = true;
            GameFeelAudio.PlayUiClick();
            GameHUDController hud = FindAnyObjectByType<GameHUDController>();
            hud?.SetHudVisible(false, 0.18f);
            if (_photoExitOverlay != null) _photoExitOverlay.SetActive(true);
        }

        public void ExitPhotoMode(bool restoreHud = true)
        {
            if (!_inPhotoMode) return;
            _inPhotoMode = false;
            if (restoreHud)
            {
                GameFeelAudio.PlayUiClick();
                GameHUDController hud = FindAnyObjectByType<GameHUDController>();
                hud?.SetHudVisible(true, 0.18f);
            }
            if (_photoExitOverlay != null) _photoExitOverlay.SetActive(false);
        }

        private void RefreshLabels()
        {
            bool isEn = LocalizationService.Instance != null && LocalizationService.Instance.CurrentLanguage == "en";
            if (_hornLabel != null) _hornLabel.text = isEn ? "Horn" : "Korna";
            if (_radioLabel != null) _radioLabel.text = isEn ? "FM Radio" : "FM Radyo";
            if (_lightsLabel != null) _lightsLabel.text = isEn ? "Lights" : "Farlar";
            bool fp = _camRig != null && _camRig.IsFirstPerson;
            string camBtnText = fp
                ? (isEn ? "1st Person" : "1. Şahıs")
                : (isEn ? "3rd Person" : "3. Şahıs");
            if (_driveCamLabel != null) _driveCamLabel.text = camBtnText;
            if (_footCrouchLabel != null) _footCrouchLabel.text = isEn ? "Crouch/Slide" : "Eğil / Kay";
            if (_footDodgeLabel != null) _footDodgeLabel.text = isEn ? "Dodge Roll" : "Takla";
            if (_footCamLabel != null) _footCamLabel.text = camBtnText;
            if (_photoBtnLabel != null) _photoBtnLabel.text = isEn ? "Photo" : "Foto";
            if (_cityHubBtnLabel != null) _cityHubBtnLabel.text = isEn ? "City" : "Şehir";
            if (_photoExitLabel != null) _photoExitLabel.text = isEn ? "✕ Exit Photo Mode" : "✕ Fotoğraf Modundan Çık";
            if (_photoSnapLabel != null) _photoSnapLabel.text = isEn ? "Snap Photo" : "Fotoğraf Çek";
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform ch = root.GetChild(i);
                if (ch.name == name) return ch;
                Transform nested = FindDescendant(ch, name);
                if (nested != null) return nested;
            }
            return null;
        }
    }
}
