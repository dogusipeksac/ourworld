using System;
using System.Collections.Generic;
using OurWorld.CameraSystem;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Interactive 3D Fitting Room & Mirror Try-On experience inside Atlas AVM fashion boutiques.
    /// Players step into a physical curtained fitting booth, inspect outfits in front of the mirror
    /// with 360-degree live character rotation, and either purchase the look or revert & exit.
    /// </summary>
    public sealed class MallFittingRoomSystem : MonoBehaviour
    {
        public static MallFittingRoomSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private sealed class BoothDef
        {
            public string Id;
            public string StoreName;
            public Transform StandPoint;
            public Transform MirrorPoint;
            public Transform ExitPoint;
        }

        private static readonly string[] JacketNamesTr =
        {
            "Klasik Lacivert", "Bordo Deri", "Zeytin Parka", "Antrasit Mont",
            "Kuzeyyaka Adası Turkuaz", "Safran Hardal", "Krem Keten", "Mürdüm Kadife"
        };

        private static readonly string[] JacketNamesEn =
        {
            "Classic Navy", "Burgundy Leather", "Olive Parka", "Charcoal Street",
            "Kuzeyyaka Island Turquoise", "Saffron Ochre", "Cream Linen", "Plum Velvet"
        };

        private static readonly string[] PantsNamesTr =
        {
            "Koyu Denim", "Siyah Kumaş", "Bej Chino", "Zeytin Kargo", "Gri Eşofman", "Lacivert Klasik"
        };

        private static readonly string[] PantsNamesEn =
        {
            "Dark Denim", "Black Tailored", "Beige Chino", "Olive Cargo", "Grey Joggers", "Classic Navy"
        };

        private const int JacketPrice = 35;
        private const int PantsPrice = 30;
        private const int SunglassesPrice = 60;
        private const int CapPrice = 45;

        private readonly Dictionary<string, BoothDef> _booths = new Dictionary<string, BoothDef>(StringComparer.Ordinal);
        private ThirdPersonCameraRig _camRig;

        private bool _isOpen;
        private BoothDef _activeBooth;
        private float _previewYawOffset;
        private Quaternion _baseStandRot;
        private Vector3 _savedPlayerPos;
        private Quaternion _savedPlayerRot;

        // Baseline (saved) appearance vs previewed appearance
        private int _origJacket;
        private int _origPants;
        private bool _origOwnsSunglasses;
        private bool _origEquipSunglasses;
        private bool _origOwnsCap;
        private bool _origEquipCap;

        private int _selJacket;
        private int _selPants;
        private bool _selSunglasses;
        private bool _selCap;

        // Live transparent HUD UI
        private Canvas _canvas;
        private GameObject _panelRoot;
        private Text _titleText;
        private Text _subtitleText;
        private Text _totalText;
        private Text _buyBtnLabel;
        private Button _buyBtn;
        private readonly List<Image> _jacketBorders = new List<Image>();
        private readonly List<Image> _pantsBorders = new List<Image>();
        private Image _sunglassesBtnBg;
        private Text _sunglassesBtnTxt;
        private Image _capBtnBg;
        private Text _capBtnTxt;
        private bool _rotatingLeft;
        private bool _rotatingRight;

        public bool IsFittingActive => _isOpen;

        public static MallFittingRoomSystem EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("MallFittingRoomSystem");
            Instance = go.AddComponent<MallFittingRoomSystem>();
            return Instance;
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

        private void OnDestroy()
        {
            if (_isOpen) ExitFittingRoom(revert: true);
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Builds a walk-in physical 3D fitting room booth (wood walls, velvet curtain, brass-framed
        /// full-length mirror, vanity lights, ottoman stool) inside a mall fashion store.
        /// Local +Z faces into the store interior.
        /// </summary>
        public static void BuildPhysicalFittingBooth(
            Transform storeParent,
            string boothId,
            string storeName,
            Vector3 localPos,
            float localYaw,
            Material wallMat,
            Material woodMat,
            Material brassMat,
            Material curtainMat,
            Material mirrorMat,
            Material glowMat)
        {
            MallFittingRoomSystem sys = EnsureInstance();

            Transform booth = new GameObject($"FittingBooth_{boothId}").transform;
            booth.SetParent(storeParent, false);
            booth.localPosition = localPos;
            booth.localRotation = Quaternion.Euler(0f, localYaw, 0f);

            // Booth enclosure (width 2.2m, depth 1.9m, height 2.75m)
            MakeBox("BoothFloor",    booth, new Vector3(0f, 0.04f, 0f),     new Vector3(2.20f, 0.06f, 1.90f), woodMat, col: false);
            MakeBox("BoothWall_L",   booth, new Vector3(-1.06f, 1.38f, 0f), new Vector3(0.08f, 2.76f, 1.90f), wallMat, col: true);
            MakeBox("BoothWall_R",   booth, new Vector3( 1.06f, 1.38f, 0f), new Vector3(0.08f, 2.76f, 1.90f), wallMat, col: true);
            MakeBox("BoothWall_B",   booth, new Vector3(0f, 1.38f, -0.92f), new Vector3(2.20f, 2.76f, 0.08f), wallMat, col: true);
            MakeBox("BoothHeader",   booth, new Vector3(0f, 2.66f,  0.90f), new Vector3(2.22f, 0.22f, 0.14f), brassMat, col: false);
            MakeBox("BoothCeiling",  booth, new Vector3(0f, 2.74f,  0f),    new Vector3(2.16f, 0.06f, 1.84f), glowMat, col: false);

            // Parted velvet curtains flanking entrance
            MakeBox("CurtainRod",    booth, new Vector3(0f, 2.46f, 0.90f),  new Vector3(2.08f, 0.05f, 0.05f), brassMat, col: false);
            MakeBox("Curtain_L",     booth, new Vector3(-0.78f, 1.24f, 0.88f), new Vector3(0.46f, 2.38f, 0.08f), curtainMat, col: false);
            MakeBox("Curtain_R",     booth, new Vector3( 0.78f, 1.24f, 0.88f), new Vector3(0.46f, 2.38f, 0.08f), curtainMat, col: false);

            // Full-length brass-framed mirror on back wall + warm vertical vanity light strips
            MakeBox("MirrorFrame",   booth, new Vector3(0f, 1.32f, -0.84f), new Vector3(1.18f, 2.08f, 0.06f), brassMat, col: false);
            MakeBox("MirrorGlass",   booth, new Vector3(0f, 1.32f, -0.80f), new Vector3(1.04f, 1.94f, 0.03f), mirrorMat, col: false);
            MakeBox("VanityLight_L", booth, new Vector3(-0.62f, 1.32f, -0.81f), new Vector3(0.05f, 1.92f, 0.05f), glowMat, col: false);
            MakeBox("VanityLight_R", booth, new Vector3( 0.62f, 1.32f, -0.81f), new Vector3(0.05f, 1.92f, 0.05f), glowMat, col: false);

            // Small velvet ottoman stool & clothing hook rail on side wall
            MakeBox("StoolSeat",     booth, new Vector3(0.68f, 0.44f, -0.10f), new Vector3(0.46f, 0.14f, 0.46f), curtainMat, col: false);
            MakeBox("StoolBase",     booth, new Vector3(0.68f, 0.21f, -0.10f), new Vector3(0.36f, 0.42f, 0.36f), brassMat, col: false);
            MakeBox("CoatHookBar",   booth, new Vector3(-0.98f, 1.62f, -0.10f), new Vector3(0.06f, 0.08f, 0.72f), brassMat, col: false);

            // Overhead Sign
            GameObject signGo = new GameObject("BoothSign");
            signGo.transform.SetParent(booth, false);
            signGo.transform.localPosition = new Vector3(0f, 2.66f, 0.99f);
            signGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            TextMesh tm = signGo.AddComponent<TextMesh>();
            tm.text = "SOYUNMA KABİNİ";
            tm.fontSize = 42;
            tm.characterSize = 0.036f;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = Color.white;
            MeshRenderer tmr = tm.GetComponent<MeshRenderer>();
            if (tmr != null)
            {
                Shader ls = Resources.Load<Shader>("AtlasLettering");
                if (ls != null)
                {
                    Material lm = new Material(ls);
                    lm.mainTexture = tm.font.material.mainTexture;
                    tmr.sharedMaterial = lm;
                }
            }

            // Key anchor points
            Transform standPt = new GameObject("StandPoint").transform;
            standPt.SetParent(booth, false);
            standPt.localPosition = new Vector3(0f, 0.08f, 0.22f);
            standPt.localRotation = Quaternion.Euler(0f, 180f, 0f); // faces back mirror (-Z)

            Transform mirrorPt = new GameObject("MirrorCamPoint").transform;
            mirrorPt.SetParent(booth, false);
            mirrorPt.localPosition = new Vector3(0.32f, 1.38f, -0.76f); // mirror reflection viewpoint looking at player

            Transform exitPt = new GameObject("ExitPoint").transform;
            exitPt.SetParent(booth, false);
            exitPt.localPosition = new Vector3(0f, 0.08f, 1.55f);
            exitPt.localRotation = Quaternion.identity;

            // Interactive Trigger at booth entrance
            GameObject trigGo = new GameObject("FittingTrigger");
            trigGo.transform.SetParent(booth, false);
            trigGo.transform.localPosition = new Vector3(0f, 1.0f, 0.95f);
            InteractableTrigger trig = trigGo.AddComponent<InteractableTrigger>();
            trig.Configure(InteractableKind.InspectObject, boothId, "ui.btn.interact", 2.4f);
            trig.SetCustomPrompt(
                $"Soyunma Kabinine Gir · Aynada Dene ({storeName})",
                $"Enter Fitting Room · Try On in Mirror ({storeName})");

            sys._booths[boothId] = new BoothDef
            {
                Id = boothId,
                StoreName = storeName,
                StandPoint = standPt,
                MirrorPoint = mirrorPt,
                ExitPoint = exitPt
            };
        }

        public bool TryHandleInteract(string interactableId)
        {
            if (string.IsNullOrEmpty(interactableId) || !_booths.TryGetValue(interactableId, out BoothDef booth))
                return false;

            if (_isOpen) return true;
            EnterFittingRoom(booth);
            return true;
        }

        private void EnterFittingRoom(BoothDef booth)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            PlayerFootController foot = mode != null ? mode.FootController : null;
            if (mode == null || foot == null) return;

            _activeBooth = booth;
            _isOpen = true;
            _previewYawOffset = 0f;
            _rotatingLeft = false;
            _rotatingRight = false;

            // Snapshot saved appearance
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            _origJacket = d != null ? d.playerJacketColorIndex : 0;
            _origPants = d != null ? d.playerPantsColorIndex : 0;
            _origOwnsSunglasses = d != null && d.ownsSunglasses;
            _origEquipSunglasses = d != null && d.equipSunglasses;
            _origOwnsCap = d != null && d.ownsStreetCap;
            _origEquipCap = d != null && d.equipStreetCap;

            _selJacket = _origJacket;
            _selPants = _origPants;
            _selSunglasses = _origOwnsSunglasses && _origEquipSunglasses;
            _selCap = _origOwnsCap && _origEquipCap;

            // Move player into booth facing the mirror
            _savedPlayerPos = foot.transform.position;
            _savedPlayerRot = foot.transform.rotation;
            _baseStandRot = booth.StandPoint != null ? booth.StandPoint.rotation : foot.transform.rotation;

            mode.SetModalLock(this, true);
            foot.SetMovementEnabled(false);

            if (booth.StandPoint != null)
            {
                foot.TeleportTo(booth.StandPoint.position, _baseStandRot);
            }

            if (_camRig == null) _camRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            if (_camRig != null) _camRig.ExternalCameraControl = true;

            GameFeelAudio.PlayUiClick();
            EnsureUiBuilt();
            RefreshUiState();
            _panelRoot.SetActive(true);
        }

        private void ExitFittingRoom(bool revert)
        {
            if (!_isOpen) return;
            _isOpen = false;
            _rotatingLeft = false;
            _rotatingRight = false;

            if (_panelRoot != null) _panelRoot.SetActive(false);

            PlayerModeController mode = PlayerModeController.Instance;
            PlayerFootController foot = mode != null ? mode.FootController : null;

            if (revert && foot != null)
            {
                foot.ApplySavedAppearance();
            }

            if (foot != null)
            {
                if (_activeBooth != null && _activeBooth.ExitPoint != null)
                {
                    foot.TeleportTo(_activeBooth.ExitPoint.position, _activeBooth.ExitPoint.rotation);
                }
                else
                {
                    foot.TeleportTo(_savedPlayerPos, _savedPlayerRot);
                }
                foot.SetMovementEnabled(true);
            }

            if (_camRig != null) _camRig.ExternalCameraControl = false;
            if (mode != null) mode.SetModalLock(this, false);
            _activeBooth = null;
        }

        private void LateUpdate()
        {
            if (!_isOpen || _activeBooth == null) return;

            PlayerFootController foot = PlayerModeController.Instance?.FootController;
            if (foot == null)
            {
                ExitFittingRoom(revert: true);
                return;
            }

            // Smooth 360° spin in front of the mirror
            float spin = 0f;
            if (_rotatingLeft) spin -= 115f;
            if (_rotatingRight) spin += 115f;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) spin -= 115f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) spin += 115f;
            }
            if (Mathf.Abs(spin) > 0.01f)
            {
                _previewYawOffset += spin * Time.unscaledDeltaTime;
            }

            foot.transform.rotation = _baseStandRot * Quaternion.Euler(0f, _previewYawOffset, 0f);

            // Mirror camera: positioned right at the mirror plane, shifted slightly right so character frames cleanly on the left 55% of screen
            Camera cam = Camera.main;
            if (cam != null && _activeBooth.MirrorPoint != null && _activeBooth.StandPoint != null)
            {
                Vector3 standPos = _activeBooth.StandPoint.position;
                Vector3 mirrorPos = _activeBooth.MirrorPoint.position;
                Vector3 lookTarget = standPos + Vector3.up * 1.12f + _activeBooth.StandPoint.right * -0.42f;
                Vector3 desiredCam = Vector3.Lerp(mirrorPos, standPos + (mirrorPos - standPos).normalized * 2.15f + Vector3.up * 1.25f, 0.35f);

                cam.transform.position = Vector3.Lerp(cam.transform.position, desiredCam, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
                Quaternion targetRot = Quaternion.LookRotation((lookTarget - cam.transform.position).normalized, Vector3.up);
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, targetRot, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            }

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                ExitFittingRoom(revert: true);
            }
        }

        private void ApplyLivePreview()
        {
            PlayerFootController foot = PlayerModeController.Instance?.FootController;
            if (foot == null) return;
            foot.ApplyJacketColor(_selJacket);
            foot.ApplyPantsColor(_selPants);
            foot.ApplyHeadAccessories(_selSunglasses, _selCap);
            GameFeelAudio.PlayUiClick();
            RefreshUiState();
        }

        private int ComputeCheckoutTotal()
        {
            int total = 0;
            if (_selJacket != _origJacket) total += JacketPrice;
            if (_selPants != _origPants) total += PantsPrice;
            if (_selSunglasses && !_origOwnsSunglasses) total += SunglassesPrice;
            if (_selCap && !_origOwnsCap) total += CapPrice;
            return total;
        }

        private void ConfirmPurchaseAndExit()
        {
            bool en = LocalizationService.IsEnglish;
            int total = ComputeCheckoutTotal();
            SaveManager sm = SaveManager.Instance;

            if (total > 0 && sm != null && !sm.TrySpend(total))
            {
                GameFeelAudio.PlayUiClick();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"Not enough cash! Need {total} ₺ for this outfit."
                    : $"Yetersiz bakiye! Bu kombin için {total} ₺ gerekiyor.");
                return;
            }

            if (sm != null && sm.Data != null)
            {
                sm.Data.playerJacketColorIndex = _selJacket;
                sm.Data.playerPantsColorIndex = _selPants;
                if (_selSunglasses)
                {
                    sm.Data.ownsSunglasses = true;
                    sm.Data.equipSunglasses = true;
                }
                else if (_origOwnsSunglasses)
                {
                    sm.Data.equipSunglasses = false;
                }

                if (_selCap)
                {
                    sm.Data.ownsStreetCap = true;
                    sm.Data.equipStreetCap = true;
                }
                else if (_origOwnsCap)
                {
                    sm.Data.equipStreetCap = false;
                }
                sm.Save();
            }

            if (total > 0)
            {
                NeighborhoodReputation.AddReputation(15);
                GameFeelAudio.PlayMilestoneFanfare();
                if (_activeBooth?.StandPoint != null)
                {
                    GameFeelAudio.SpawnBurst(_activeBooth.StandPoint.position + Vector3.up * 1.2f, OurWorldUiKit.AccentGold, 16, 0.7f);
                }
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? $"New outfit purchased for {total} ₺! Looking sharp!"
                    : $"Yeni kombin {total} ₺ karşılığında alındı! Çok yakıştı!");
            }
            else
            {
                GameFeelAudio.PlayCoinChime();
                PlayerModeController.Instance?.RaiseStatusMessage(en
                    ? "Outfit style updated!"
                    : "Kombinin güncellendi!");
            }

            ExitFittingRoom(revert: false);
        }

        // =====================================================================
        // TRANSPARENT RIGHT-SIDE MIRROR FITTING ROOM UI
        // =====================================================================
        private void EnsureUiBuilt()
        {
            if (_panelRoot != null) return;

            GameObject canvasGo = new GameObject("MallFittingRoomCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 65;

            CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("FittingRoot");
            _panelRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform rootRt = _panelRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Left-bottom 360° rotation controls (leaves left 55% completely clear to view character in mirror!)
            GameObject spinBar = new GameObject("SpinBar");
            spinBar.transform.SetParent(_panelRoot.transform, false);
            RectTransform spinRt = spinBar.AddComponent<RectTransform>();
            spinRt.anchorMin = new Vector2(0.06f, 0.06f);
            spinRt.anchorMax = new Vector2(0.46f, 0.14f);
            spinRt.offsetMin = Vector2.zero;
            spinRt.offsetMax = Vector2.zero;

            HorizontalLayoutGroup spinHlg = spinBar.AddComponent<HorizontalLayoutGroup>();
            spinHlg.spacing = 16f;
            spinHlg.childForceExpandWidth = true;
            spinHlg.childForceExpandHeight = true;

            Button leftBtn = CreateHoldButton(spinBar.transform, "◀  Döndür", () => _rotatingLeft = true, () => _rotatingLeft = false);
            Button rightBtn = CreateHoldButton(spinBar.transform, "Döndür  ▶", () => _rotatingRight = true, () => _rotatingRight = false);
            _ = leftBtn;
            _ = rightBtn;

            // Right-side translucent glass wardrobe panel (anchors 0.56..0.97)
            GameObject card = new GameObject("WardrobeCard");
            card.transform.SetParent(_panelRoot.transform, false);
            RectTransform cardRt = card.AddComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.56f, 0.05f);
            cardRt.anchorMax = new Vector2(0.97f, 0.95f);
            cardRt.offsetMin = Vector2.zero;
            cardRt.offsetMax = Vector2.zero;

            Image cardBg = card.AddComponent<Image>();
            cardBg.color = new Color(0.06f, 0.09f, 0.14f, 0.88f);
            Outline cardOut = card.AddComponent<Outline>();
            cardOut.effectColor = new Color(0.84f, 0.70f, 0.36f, 0.55f);
            cardOut.effectDistance = new Vector2(2f, -2f);

            VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 22, 22);
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            _titleText = CreateLabel(card.transform, "SOYUNMA KABİNİ · AYNA", 30, FontStyle.Bold, new Color(0.98f, 0.86f, 0.48f), 42f);
            _subtitleText = CreateLabel(card.transform, "Kıyafetleri anında dene, aynada çevirip incele, beğenirsen al!", 19, FontStyle.Normal, new Color(0.82f, 0.88f, 0.94f), 30f);

            // Section 1: Jackets / Tops (8 swatches in 2 rows of 4)
            CreateLabel(card.transform, $"ÜST / CEKET ({JacketPrice} ₺)", 20, FontStyle.Bold, Color.white, 28f);
            BuildColorGrid(card.transform, PlayerFootController.JacketColorCount, i => PlayerFootController.GetJacketColor(i), i =>
            {
                bool en = LocalizationService.IsEnglish;
                return en ? JacketNamesEn[i % JacketNamesEn.Length] : JacketNamesTr[i % JacketNamesTr.Length];
            }, _jacketBorders, idx =>
            {
                _selJacket = idx;
                ApplyLivePreview();
            });

            // Section 2: Pants / Bottoms (6 swatches in 2 rows of 3)
            CreateLabel(card.transform, $"ALT / PANTOLON ({PantsPrice} ₺)", 20, FontStyle.Bold, Color.white, 28f);
            BuildColorGrid(card.transform, PlayerFootController.PantsColorCount, i => PlayerFootController.GetPantsColor(i), i =>
            {
                bool en = LocalizationService.IsEnglish;
                return en ? PantsNamesEn[i % PantsNamesEn.Length] : PantsNamesTr[i % PantsNamesTr.Length];
            }, _pantsBorders, idx =>
            {
                _selPants = idx;
                ApplyLivePreview();
            });

            // Section 3: Accessories
            CreateLabel(card.transform, "AKSESUARLAR", 20, FontStyle.Bold, Color.white, 28f);
            GameObject accRow = new GameObject("AccRow");
            accRow.transform.SetParent(card.transform, false);
            LayoutElement accLe = accRow.AddComponent<LayoutElement>();
            accLe.preferredHeight = 58f;
            HorizontalLayoutGroup accHlg = accRow.AddComponent<HorizontalLayoutGroup>();
            accHlg.spacing = 12f;
            accHlg.childForceExpandWidth = true;
            accHlg.childForceExpandHeight = true;

            CreateToggleAccButton(accRow.transform, $"Güneş Gözlüğü ({SunglassesPrice} ₺)", out _sunglassesBtnBg, out _sunglassesBtnTxt, () =>
            {
                _selSunglasses = !_selSunglasses;
                ApplyLivePreview();
            });
            CreateToggleAccButton(accRow.transform, $"3D Spor Şapka ({CapPrice} ₺)", out _capBtnBg, out _capBtnTxt, () =>
            {
                _selCap = !_selCap;
                ApplyLivePreview();
            });

            // Total bar
            _totalText = CreateLabel(card.transform, "Toplam: 0 ₺", 24, FontStyle.Bold, new Color(0.45f, 0.96f, 0.72f), 36f);

            // Action Buttons (Buy vs Revert & Exit)
            GameObject btnRow = new GameObject("ActionRow");
            btnRow.transform.SetParent(card.transform, false);
            LayoutElement btnLe = btnRow.AddComponent<LayoutElement>();
            btnLe.preferredHeight = 68f;
            HorizontalLayoutGroup btnHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            btnHlg.spacing = 14f;
            btnHlg.childForceExpandWidth = true;
            btnHlg.childForceExpandHeight = true;

            _buyBtn = CreateActionButton(btnRow.transform, "Beğendim · Satın Al", new Color(0.14f, 0.64f, 0.44f), out _buyBtnLabel, ConfirmPurchaseAndExit);
            CreateActionButton(btnRow.transform, "Vazgeç & Çık", new Color(0.58f, 0.20f, 0.22f), out _, () => ExitFittingRoom(revert: true));

            _panelRoot.SetActive(false);
        }

        private void RefreshUiState()
        {
            if (_panelRoot == null) return;
            bool en = LocalizationService.IsEnglish;
            string store = _activeBooth != null ? _activeBooth.StoreName : "Kuzey Plaza AVM";
            _titleText.text = en ? $"FITTING ROOM · {store}" : $"SOYUNMA KABİNİ · {store}";
            _subtitleText.text = en
                ? "Try outfits live in the mirror, spin 360°, and buy if you like it!"
                : "Kıyafetleri aynada canlı dene, 360° çevirip incele, beğenirsen al!";

            for (int i = 0; i < _jacketBorders.Count; i++)
            {
                _jacketBorders[i].color = (i == _selJacket) ? new Color(0.98f, 0.84f, 0.34f, 1f) : new Color(1f, 1f, 1f, 0.14f);
            }
            for (int i = 0; i < _pantsBorders.Count; i++)
            {
                _pantsBorders[i].color = (i == _selPants) ? new Color(0.98f, 0.84f, 0.34f, 1f) : new Color(1f, 1f, 1f, 0.14f);
            }

            if (_sunglassesBtnBg != null)
            {
                _sunglassesBtnBg.color = _selSunglasses ? new Color(0.18f, 0.56f, 0.52f) : new Color(0.16f, 0.20f, 0.28f);
                string tag = _origOwnsSunglasses ? (en ? "Owned" : "Sahipsin") : $"{SunglassesPrice} ₺";
                _sunglassesBtnTxt.text = (_selSunglasses ? "✓ " : "") + (en ? $"Sunglasses ({tag})" : $"Gözlük ({tag})");
            }
            if (_capBtnBg != null)
            {
                _capBtnBg.color = _selCap ? new Color(0.18f, 0.56f, 0.52f) : new Color(0.16f, 0.20f, 0.28f);
                string tag = _origOwnsCap ? (en ? "Owned" : "Sahipsin") : $"{CapPrice} ₺";
                _capBtnTxt.text = (_selCap ? "✓ " : "") + (en ? $"Street Cap ({tag})" : $"Spor Şapka ({tag})");
            }

            int total = ComputeCheckoutTotal();
            int cash = SaveManager.Instance != null && SaveManager.Instance.Data != null ? SaveManager.Instance.Data.money : 0;
            _totalText.text = en
                ? $"Total: {total} ₺   (Wallet: {cash} ₺)"
                : $"Toplam Tutar: {total} ₺   (Cüzdan: {cash} ₺)";

            if (_buyBtnLabel != null)
            {
                _buyBtnLabel.text = total > 0
                    ? (en ? $"Buy Outfit · {total} ₺" : $"Beğendim · Satın Al ({total} ₺)")
                    : (en ? "Keep & Exit" : "Onayla & Çık");
            }
        }

        private void BuildColorGrid(Transform parent, int count, Func<int, Color> colorFn, Func<int, string> nameFn, List<Image> borders, Action<int> onPick)
        {
            GameObject grid = new GameObject("SwatchGrid");
            grid.transform.SetParent(parent, false);
            int cols = count <= 6 ? 3 : 4;
            int rows = Mathf.CeilToInt(count / (float)cols);
            LayoutElement le = grid.AddComponent<LayoutElement>();
            le.preferredHeight = rows * 62f + (rows - 1) * 8f;

            GridLayoutGroup glg = grid.AddComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = cols;
            glg.cellSize = new Vector2(cols == 4 ? 172f : 232f, 58f);
            glg.spacing = new Vector2(8f, 8f);

            for (int i = 0; i < count; i++)
            {
                int captured = i;
                GameObject btnGo = new GameObject($"Swatch_{i}");
                btnGo.transform.SetParent(grid.transform, false);

                Image border = btnGo.AddComponent<Image>();
                border.color = new Color(1f, 1f, 1f, 0.14f);
                borders.Add(border);

                GameObject inner = new GameObject("Inner");
                inner.transform.SetParent(btnGo.transform, false);
                RectTransform irt = inner.AddComponent<RectTransform>();
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = new Vector2(3f, 3f);
                irt.offsetMax = new Vector2(-3f, -3f);
                Image innerBg = inner.AddComponent<Image>();
                innerBg.color = new Color(0.12f, 0.16f, 0.22f, 0.96f);

                // Color dot
                GameObject dot = new GameObject("Dot");
                dot.transform.SetParent(inner.transform, false);
                RectTransform drt = dot.AddComponent<RectTransform>();
                drt.anchorMin = new Vector2(0f, 0.15f);
                drt.anchorMax = new Vector2(0f, 0.85f);
                drt.offsetMin = new Vector2(10f, 0f);
                drt.offsetMax = new Vector2(38f, 0f);
                Image dotImg = dot.AddComponent<Image>();
                dotImg.color = colorFn(i);

                Text lbl = CreateStretchText(inner.transform, nameFn(i), 16, FontStyle.Bold, Color.white);
                RectTransform lrt = lbl.GetComponent<RectTransform>();
                lrt.offsetMin = new Vector2(44f, 0f);
                lrt.offsetMax = new Vector2(-6f, 0f);
                lbl.alignment = TextAnchor.MiddleLeft;

                Button b = btnGo.AddComponent<Button>();
                b.targetGraphic = innerBg;
                b.onClick.AddListener(() => onPick(captured));
            }
        }

        private static Text CreateLabel(Transform parent, string text, int size, FontStyle style, Color col, float height)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            Text t = go.AddComponent<Text>();
            t.font = OurWorldUiKit.DefaultFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        private static Text CreateStretchText(Transform parent, string text, int size, FontStyle style, Color col)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Text t = go.AddComponent<Text>();
            t.font = OurWorldUiKit.DefaultFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = TextAnchor.MiddleCenter;
            return t;
        }

        private static Button CreateActionButton(Transform parent, string text, Color bgCol, out Text lbl, Action onClick)
        {
            GameObject go = new GameObject("Btn_" + text);
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = bgCol;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());
            lbl = CreateStretchText(go.transform, text, 22, FontStyle.Bold, Color.white);
            return btn;
        }

        private static void CreateToggleAccButton(Transform parent, string text, out Image bg, out Text lbl, Action onClick)
        {
            GameObject go = new GameObject("AccBtn");
            go.transform.SetParent(parent, false);
            bg = go.AddComponent<Image>();
            bg.color = new Color(0.16f, 0.20f, 0.28f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());
            lbl = CreateStretchText(go.transform, text, 19, FontStyle.Bold, Color.white);
        }

        private static Button CreateHoldButton(Transform parent, string text, Action onDown, Action onUp)
        {
            GameObject go = new GameObject("SpinBtn");
            go.transform.SetParent(parent, false);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.12f, 0.18f, 0.86f);
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0.84f, 0.70f, 0.36f, 0.60f);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            CreateStretchText(go.transform, text, 22, FontStyle.Bold, Color.white);

            UnityEngine.EventSystems.EventTrigger et = go.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var down = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
            down.callback.AddListener(_ => onDown?.Invoke());
            var up = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
            up.callback.AddListener(_ => onUp?.Invoke());
            var exit = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => onUp?.Invoke());
            et.triggers.Add(down);
            et.triggers.Add(up);
            et.triggers.Add(exit);
            return btn;
        }

        private static void MakeBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool col)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!col) Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
