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
    public enum MenuDrawer
    {
        None = 0,
        Districts = 1,
        Settings = 2,
        Sports = 3,
        Simulations = 4
    }

    /// <summary>
    /// Living Open-World Main Menu & Pause Hub for Our World (Bizim Dünyamız).
    /// Launches over a live, smoothly orbiting scenic camera tour of Istanbul · Sultanbeyli · Hamidiye Mahallesi,
    /// seamlessly swooping down behind the player with zero loading screen when entering or fast-starting into any district.
    /// Also replaces the legacy top-right utility buttons with a clean HUD Menu button and supports ESC/Back pause toggling.
    /// </summary>
    public sealed partial class MainMenuController : MonoBehaviour
    {
        public static MainMenuController Instance { get; private set; }
        public static bool IsMenuActive => Instance != null && (Instance.IsOpen || Instance.IsTransitioning);

        // --- Design tokens: the shared street-sign palette, plus the few tints only the menu needs ---
        private static readonly Color PanelDark = OurWorldUiKit.CardBg;
        private static readonly Color PanelGlass = OurWorldUiKit.CardBg;
        private static readonly Color CardSurface = OurWorldUiKit.SurfaceBg;
        private static readonly Color CardSelected = OurWorldUiKit.SurfaceActive;
        private static readonly Color BorderSubtle = OurWorldUiKit.BorderSubtle;
        private static readonly Color BorderActive = OurWorldUiKit.AccentGold;
        private static readonly Color AccentTeal = OurWorldUiKit.AccentTeal;
        private static readonly Color AccentGold = OurWorldUiKit.AccentGold;
        private static readonly Color AccentSky = OurWorldUiKit.AccentSky;
        private static readonly Color AccentMint = OurWorldUiKit.AccentGreen;
        private static readonly Color BadgeFoundBg = new Color(0.050f, 0.230f, 0.220f, 0.96f);
        private static readonly Color BadgeExploreBg = new Color(0.035f, 0.110f, 0.180f, 0.96f);
        private static readonly Color DangerRed = OurWorldUiKit.AccentRed;
        private static readonly Color DangerSoft = new Color(0.460f, 0.150f, 0.140f, 0.96f);
        private static readonly Color TextPrimary = OurWorldUiKit.TextPrimary;
        private static readonly Color TextSecondary = OurWorldUiKit.TextSecondary;
        private static readonly Color TextMuted = OurWorldUiKit.TextMuted;
        private static readonly Color SegInactive = OurWorldUiKit.CardBg;

        private const string PrefMasterVolumeKey = "ow_master_volume";
        private const int DefaultTotalStoryMissions = 32;

        private struct ScenicVista
        {
            public string NameTr;
            public string NameEn;
            public Vector3 BasePos;
            public Vector3 LookAt;
            public float Fov;
            public float SwayRadius;
            public float SwaySpeed;
        }

        private struct DistrictOption
        {
            public string LandmarkId;
            public string NameTr;
            public string NameEn;
            public string TagTr;
            public string TagEn;
            public Vector3 SpawnPos;
            public float SpawnYaw;
            public Vector3 PreviewCamPos;
            public Vector3 PreviewLookAt;
        }

        // All coordinates verified clear & unobstructed in the live Hamidiye Mahallesi scene
        private static readonly ScenicVista[] ScenicVistas =
        {
            new ScenicVista
            {
                NameTr = "Ada Bulvarı · Saat Kulesi",
                NameEn = "Island Blvd · Clock Tower",
                BasePos = new Vector3(-12.2f, 5.4f, 128.4f),
                LookAt = new Vector3(1.8f, 5.2f, 142.0f),
                Fov = 54f,
                SwayRadius = 1.05f,
                SwaySpeed = 0.18f
            },
            new ScenicVista
            {
                NameTr = "Selman Sokağı · Mahalle Merkezi",
                NameEn = "Selman Street · Heart of Çınarlı",
                BasePos = new Vector3(-56.0f, 3.8f, -2.5f),
                LookAt = new Vector3(-16.0f, 2.2f, 3.2f),
                Fov = 56f,
                SwayRadius = 0.90f,
                SwaySpeed = 0.16f
            },
            new ScenicVista
            {
                NameTr = "Hz. Osman Camii Avlusu",
                NameEn = "Hz. Osman Mosque Courtyard",
                BasePos = new Vector3(64.0f, 5.4f, -18.5f),
                LookAt = new Vector3(82.0f, 6.0f, -43.5f),
                Fov = 54f,
                SwayRadius = 1.10f,
                SwaySpeed = 0.16f
            },
            new ScenicVista
            {
                NameTr = "Çınarlı Spor Sahaları",
                NameEn = "Çınarlı Sports Arenas",
                BasePos = new Vector3(-31.5f, 4.6f, -5.5f),
                LookAt = new Vector3(-40.0f, 1.5f, -20.0f),
                Fov = 55f,
                SwayRadius = 1.05f,
                SwaySpeed = 0.18f
            },
            new ScenicVista
            {
                NameTr = "Petrol Yolu & Bulvar Panoraması",
                NameEn = "Petrol Yolu Avenue Panorama",
                BasePos = new Vector3(-46.0f, 9.6f, -66.5f),
                LookAt = new Vector3(4.0f, 3.0f, -84.0f),
                Fov = 56f,
                SwayRadius = 1.35f,
                SwaySpeed = 0.15f
            },
            new ScenicVista
            {
                NameTr = "Çamtepe Vadisi · Aydos Çiftliği",
                NameEn = "Çamtepe Valley · Aydos Farm",
                BasePos = new Vector3(132.0f, 6.2f, -14.0f),
                LookAt = new Vector3(182.0f, 2.5f, 4.0f),
                Fov = 56f,
                SwayRadius = 1.25f,
                SwaySpeed = 0.15f
            },
            new ScenicVista
            {
                NameTr = "Zümrüt Göleti & Çam Korusu",
                NameEn = "Emerald Lake & Pine Grove",
                BasePos = new Vector3(-168.5f, 4.64f, -9.5f),
                LookAt = new Vector3(-194f, .94f, 2.5f),
                Fov = 56f,
                SwayRadius = 1.25f,
                SwaySpeed = 0.14f
            },
            new ScenicVista
            {
                NameTr = "Büyük Meydan · Kent Meydanı",
                NameEn = "Büyük Meydan · Kent Square",
                BasePos = new Vector3(158.0f, 9.2f, 172.0f),
                LookAt = new Vector3(186.0f, 4.5f, 204.0f),
                Fov = 55f,
                SwayRadius = 1.30f,
                SwaySpeed = 0.15f
            },
            new ScenicVista
            {
                NameTr = "Fenerburnu · Tarihi Fener Kalesi",
                NameEn = "Fenerburnu · Historic Fener Castle",
                BasePos = new Vector3(222.0f, 10.8f, -142.0f),
                LookAt = new Vector3(264.0f, 5.8f, -118.0f),
                Fov = 55f,
                SwayRadius = 1.35f,
                SwaySpeed = 0.14f
            }
        };

        private static readonly DistrictOption[] Districts =
        {
            new DistrictOption
            {
                LandmarkId = "lm_selman",
                NameTr = "Benim Evim · No:48",
                NameEn = "My Home · No:48",
                TagTr = "Selman Sokağı · Bahçeli Ev",
                TagEn = "Selman Street · Home Base",
                SpawnPos = new Vector3(-62.0f, 0.12f, 4.5f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-56.5f, 4.2f, -3.2f),
                PreviewLookAt = new Vector3(-68.0f, 2.3f, 8.2f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_saatkulesi",
                NameTr = "Saat Kulesi Meydanı",
                NameEn = "Clock Tower Plaza",
                TagTr = "Ada Bulvarı · Ana Meydan",
                TagEn = "Island Blvd · Central Plaza",
                SpawnPos = new Vector3(0.0f, 0.18f, 134.0f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-13.5f, 5.2f, 126.0f),
                PreviewLookAt = new Vector3(1.5f, 5.4f, 142.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_camii",
                NameTr = "Hz. Osman Camii",
                NameEn = "Hz. Osman Mosque",
                TagTr = "Avlu · Şadırvan & Huzur",
                TagEn = "Courtyard & Landmark",
                SpawnPos = new Vector3(82.0f, 0.12f, -24.0f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(64.0f, 5.4f, -18.5f),
                PreviewLookAt = new Vector3(82.0f, 6.0f, -43.5f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_selman",
                NameTr = "Selman Bakkal & Çarşı",
                NameEn = "Selman Market & Shops",
                TagTr = "Bakkal · ATM · Çarşı",
                TagEn = "Market · ATM · Shops",
                SpawnPos = new Vector3(6.5f, 0.12f, 4.5f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-3.0f, 3.6f, -3.2f),
                PreviewLookAt = new Vector3(14.5f, 2.2f, 6.5f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_tenis",
                NameTr = "Çınarlı Spor Sahaları",
                NameEn = "Çınarlı Sports Courts",
                TagTr = "Tenis · Futbol · Basketbol · Voleybol",
                TagEn = "Tennis · Football · Basketball · Volley",
                SpawnPos = new Vector3(-14.0f, 0.12f, -29.0f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(-31.5f, 4.6f, -5.5f),
                PreviewLookAt = new Vector3(-40.0f, 1.5f, -20.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_havuz",
                NameTr = "Açık Yüzme Havuzu",
                NameEn = "Open Swimming Pool",
                TagTr = "Serin Su · Yaz Atmosferi",
                TagEn = "Poolside · Summer Spot",
                SpawnPos = new Vector3(16.0f, 0.12f, -29.5f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(5.5f, 5.6f, -26.0f),
                PreviewLookAt = new Vector3(16.5f, 1.4f, -41.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_ciftlik",
                NameTr = "Aydos Çiftliği & Oto Servis",
                NameEn = "Aydos Farm & Auto Service",
                TagTr = "Tarla · Hayvan · Tamir & Modifiye",
                TagEn = "Fields · Animals · Repair & Tuning",
                SpawnPos = new Vector3(136.0f, 0.12f, 0.0f),
                SpawnYaw = 90f,
                PreviewCamPos = new Vector3(132.0f, 6.2f, -14.0f),
                PreviewLookAt = new Vector3(182.0f, 2.5f, 4.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_golet",
                NameTr = "Zümrüt Göleti",
                NameEn = "Emerald Lake & Grove",
                TagTr = "Balıkçılık İskelesi · Oto Yıkama · Koru",
                TagEn = "Fishing Pier · Car Wash · Pine Grove",
                SpawnPos = new Vector3(-164.0f, 0.12f, 0.0f),
                SpawnYaw = -90f,
                PreviewCamPos = new Vector3(-168.5f, 4.64f, -9.5f),
                PreviewLookAt = new Vector3(-194f, .94f, 2.5f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_havadis",
                NameTr = "Havadis Sokağı (Yeni)",
                NameEn = "Havadis Street (New)",
                TagTr = "Taş Fırın · Berber · Gezilebilir Evler",
                TagEn = "Stone Bakery · Barber · Enterable Homes",
                SpawnPos = new Vector3(-12.0f, 0.12f, 186.0f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-34.0f, 4.6f, 183.0f),
                PreviewLookAt = new Vector3(-14.0f, 2.4f, 193.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_kadife",
                NameTr = "Kadife Sokağı (Yeni)",
                NameEn = "Kadife Street (New)",
                TagTr = "Kıraathane · Çiçekçi · Gezilebilir Evler",
                TagEn = "Tea House · Florist · Enterable Homes",
                SpawnPos = new Vector3(-4.0f, 0.12f, -181.4f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(-28.0f, 4.6f, -183.0f),
                PreviewLookAt = new Vector3(4.0f, 2.4f, -193.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_avm",
                NameTr = "Kuzey Plaza AVM (5 Kat)",
                NameEn = "Kuzey Plaza Mall (5 Levels)",
                TagTr = "Asansör · Moda · Yemek · Sinema · Teras",
                TagEn = "Elevator · Fashion · Food · Cinema · Roof",
                SpawnPos = new Vector3(-116.0f, 0.12f, -58.0f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-134.0f, 11.5f, -72.0f),
                PreviewLookAt = new Vector3(-116.0f, 9.5f, -38.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_otogaleri",
                NameTr = "Çınarlı Oto Galeri",
                NameEn = "Çınarlı Auto Gallery",
                TagTr = "5 Satın Alınabilir Araç · Kişisel Garaj",
                TagEn = "5 Ownable Vehicles · Personal Garage",
                SpawnPos = new Vector3(-115.0f, 0.12f, 52.5f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-128.0f, 6.2f, 51.0f),
                PreviewLookAt = new Vector3(-115.0f, 2.2f, 72.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_abdurrahmangazi",
                NameTr = "Büyük Meydan Mah. (Yeni)",
                NameEn = "Büyük Meydan Dist. (New)",
                TagTr = "Kent Meydanı · Belediye · Merkez Camii",
                TagEn = "Kent Square · City Hall · Grand Mosque",
                SpawnPos = new Vector3(172.0f, 0.14f, 184.0f),
                SpawnYaw = 20f,
                PreviewCamPos = new Vector3(158.0f, 9.2f, 172.0f),
                PreviewLookAt = new Vector3(186.0f, 4.5f, 204.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_mehmetakif",
                NameTr = "Rüzgarlı Mah. (Yeni)",
                NameEn = "Rüzgarlı Dist. (New)",
                TagTr = "Ada Raylı Hattı · Erdoğan Cd. · Okul",
                TagEn = "Ada Raylı Hattı Station · Shops · Schoolyard",
                SpawnPos = new Vector3(-6.0f, 0.14f, 266.0f),
                SpawnYaw = 0f,
                PreviewCamPos = new Vector3(-26.0f, 8.2f, 248.0f),
                PreviewLookAt = new Vector3(0.0f, 3.2f, 276.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_hasanpasa",
                NameTr = "Zeytinlik Mah. (Yeni)",
                NameEn = "Zeytinlik Dist. (New)",
                TagTr = "Ada Raylı Hattı · Millet Parkı · Fitness & Park",
                TagEn = "Ada Raylı Hattı · Millet Park · Jogging Track",
                SpawnPos = new Vector3(-174.0f, 0.14f, 188.0f),
                SpawnYaw = -45f,
                PreviewCamPos = new Vector3(-154.0f, 9.0f, 174.0f),
                PreviewLookAt = new Vector3(-188.0f, 3.2f, 208.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_battalgazi",
                NameTr = "Taşköprü Mah. (Yeni)",
                NameEn = "Taşköprü Dist. (New)",
                TagTr = "Bosna Blv. · Semt Pazarı · Sokak Futbolu",
                TagEn = "Bosna Blvd · Open Market · Street Pitch",
                SpawnPos = new Vector3(-176.0f, 0.14f, -174.0f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(-156.0f, 8.8f, -162.0f),
                PreviewLookAt = new Vector3(-188.0f, 2.5f, -188.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_mimarsinan",
                NameTr = "Defne Mah. (Yeni)",
                NameEn = "Defne Dist. (New)",
                TagTr = "Kültür Parkı · Çocuk Oyun Alanı · Çeşme",
                TagEn = "Culture Park · Playground · Fountain",
                SpawnPos = new Vector3(-52.0f, 0.14f, -268.0f),
                SpawnYaw = 180f,
                PreviewCamPos = new Vector3(-34.0f, 8.4f, -254.0f),
                PreviewLookAt = new Vector3(-54.0f, 2.5f, -286.0f)
            },
            new DistrictOption
            {
                LandmarkId = "lm_turgutreis",
                NameTr = "Fenerburnu · Fener Kalesi",
                NameEn = "Fenerburnu · Fener Castle",
                TagTr = "Tarihi Kale · Çam Ormanı · Akaryakıt",
                TagEn = "Historic Fortress · Pines · Fuel Stop",
                SpawnPos = new Vector3(236.0f, 0.14f, -138.0f),
                SpawnYaw = 45f,
                PreviewCamPos = new Vector3(222.0f, 10.8f, -142.0f),
                PreviewLookAt = new Vector3(264.0f, 5.8f, -118.0f)
            }
        };

        private struct SportQuickOption
        {
            public string BadgeTr;
            public string BadgeEn;
            public string NameTr;
            public string NameEn;
            public string TagTr;
            public string TagEn;
            public Vector3 ExitPos;
            public float ExitYaw;
            public Vector3 PreviewCamPos;
            public Vector3 PreviewLookAt;
        }

        private static readonly SportQuickOption[] QuickSports =
        {
            new SportQuickOption
            {
                BadgeTr = "1v1  ·  +75 ₺",
                BadgeEn = "1v1  ·  +75 ₺",
                NameTr = "Tenis Kortu",
                NameEn = "Tennis Court",
                TagTr = "İlk 3 puan kazanır",
                TagEn = "First to 3 points",
                ExitPos = new Vector3(-46.25f, 0.12f, -27.2f),
                ExitYaw = 180f,
                PreviewCamPos = new Vector3(-48.5f, 5.8f, -28.0f),
                PreviewLookAt = new Vector3(-41.0f, 1.2f, -42.2f)
            },
            new SportQuickOption
            {
                BadgeTr = "3v3  ·  +90 ₺",
                BadgeEn = "3v3  ·  +90 ₺",
                NameTr = "Halı Saha Futbol",
                NameEn = "3v3 Street Football",
                TagTr = "İlk 3 gol kazanır",
                TagEn = "First to 3 goals",
                ExitPos = new Vector3(-14.0f, 0.12f, -29.4f),
                ExitYaw = 180f,
                PreviewCamPos = new Vector3(-23.0f, 6.8f, -29.0f),
                PreviewLookAt = new Vector3(-14.0f, 1.2f, -44.0f)
            },
            new SportQuickOption
            {
                BadgeTr = "2v2  ·  +90 ₺",
                BadgeEn = "2v2  ·  +90 ₺",
                NameTr = "Sokak Basketbolu",
                NameEn = "2v2 Streetball",
                TagTr = "İlk 10 sayı kazanır",
                TagEn = "First to 10 points",
                ExitPos = new Vector3(41.0f, 0.12f, -32.2f),
                ExitYaw = 180f,
                PreviewCamPos = new Vector3(33.0f, 6.2f, -32.0f),
                PreviewLookAt = new Vector3(41.0f, 1.8f, -44.0f)
            },
            new SportQuickOption
            {
                BadgeTr = "2v2  ·  +85 ₺",
                BadgeEn = "2v2  ·  +85 ₺",
                NameTr = "Plaj Voleybolu",
                NameEn = "2v2 Sand Volleyball",
                TagTr = "İlk 5 puan kazanır",
                TagEn = "First to 5 points",
                ExitPos = new Vector3(59.0f, 0.12f, -34.0f),
                ExitYaw = 180f,
                PreviewCamPos = new Vector3(52.0f, 5.8f, -33.5f),
                PreviewLookAt = new Vector3(59.0f, 1.8f, -44.0f)
            },
            new SportQuickOption
            {
                BadgeTr = "50m  ·  +95 ₺",
                BadgeEn = "50m  ·  +95 ₺",
                NameTr = "Yüzme Yarışı & Dalış",
                NameEn = "50m Swim Race",
                TagTr = "3 kulvarda 50 metre",
                TagEn = "50 metres, 3 lanes",
                ExitPos = new Vector3(16.0f, 1.45f, -34.0f),
                ExitYaw = 180f,
                PreviewCamPos = new Vector3(16.0f, 7.6f, -26.0f),
                PreviewLookAt = new Vector3(16.0f, 1.2f, -40.0f)
            },
            new SportQuickOption
            {
                BadgeTr = "4v4  ·  +600 ₺",
                BadgeEn = "4v4  ·  +600 ₺",
                NameTr = "Taktik Arena 4v4",
                NameEn = "Tactical Arena 4v4",
                TagTr = "Bomba kur, 9 tur oyna",
                TagEn = "Plant the bomb, 9 rounds",
                ExitPos = new Vector3(96.0f, 0.14f, -206.0f),
                ExitYaw = 0f,
                PreviewCamPos = new Vector3(84.0f, 11.5f, -205.0f),
                PreviewLookAt = new Vector3(96.0f, 1.8f, -240.0f)
            }
        };

        public bool IsOpen { get; private set; }
        public bool IsTransitioning { get; private set; }
        public bool IsPauseMode { get; private set; }
        public MenuDrawer ActiveDrawer { get; private set; } = MenuDrawer.None;

        private readonly object _modalLockToken = new object();

        // Procedural UI sprites & icons (cleaned up on destroy)
        private Sprite _roundedCardSprite;
        private Sprite _roundedOutlineSprite;
        private Sprite _pillSprite;
        private Sprite _pillOutlineSprite;
        private Sprite _leftVignetteSprite;
        private Sprite _bottomVignetteSprite;
        private Sprite _topVignetteSprite;
        private Sprite _radialBackdropSprite;
        private Sprite _iconPlaySprite;
        private Sprite _iconPinSprite;
        private Sprite _iconSlidersSprite;
        private Sprite _iconSparkleSprite;
        private Sprite _iconMapSprite;
        private Sprite _iconMenuBarsSprite;
        private Sprite _iconGlobeLangSprite;
        private Sprite _brandIconSprite;
        private bool _brandIconCreatedAtRuntime;
        private Font _uiFont;

        // Cached scene refs
        private ThirdPersonCameraRig _cameraRig;
        private Camera _mainCamera;
        private GameHUDController _hud;

        // Canvas & layout roots
        private GameObject _canvasObj;
        private Canvas _menuCanvas;
        private CanvasGroup _menuCanvasGroup;
        private RectTransform _safeAreaRect;
        private Vector2 _lastSafeRectSize = new Vector2(-1f, -1f);
        private RectTransform _leftRailRect;
        private VerticalLayoutGroup _leftColumnLayout;
        private LayoutElement _brandHeaderLayout;
        private RectTransform _eyebrowRowRect;
        private LayoutElement _playCardLayout;
        private LayoutElement _navDistrictsLayout;
        private LayoutElement _navSportsLayout;
        private LayoutElement _navSettingsLayout;
        private LayoutElement _utilityRowLayout;
        private GameObject _rightInfoRoot;
        private CanvasGroup _rightInfoGroup;
        private RectTransform _topVistaCardRect;
        private RectTransform _bottomProfileCardRect;
        private GridLayoutGroup _statGridLayout;
        private GameObject _drawerHost;
        private RectTransform _drawerHostRect;
        private CanvasGroup _drawerGroup;
        private GridLayoutGroup _districtsGridLayout;
        private GridLayoutGroup _sportsGridLayout;
        private GameObject _districtsPanel;
        private GameObject _settingsPanel;
        private GameObject _sportsPanel;
        private UnityEngine.UI.Image _vistaFlashScrim;
        private float _vistaFlashAlpha;

        // Left rail widgets
        private UnityEngine.UI.Text _eyebrowText;
        private UnityEngine.UI.Text _brandTitleText;
        private UnityEngine.UI.Text _brandSubtitleText;
        private GameObject _pauseBadgeObj;
        private UnityEngine.UI.Text _pauseBadgeText;
        private UnityEngine.UI.Button _primaryPlayBtn;
        private UnityEngine.UI.Text _primaryPlayLabel;
        private UnityEngine.UI.Text _primaryPlaySubLabel;
        private UnityEngine.UI.Text _primaryPlayChipLabel;
        private UnityEngine.UI.Text _sectionLabelText;
        private UnityEngine.UI.Button _navDistrictsBtn;
        private UnityEngine.UI.Image _navDistrictsBg;
        private UnityEngine.UI.Image _navDistrictsRim;
        private UnityEngine.UI.Text _navDistrictsLabel;
        private UnityEngine.UI.Text _navDistrictsSubLabel;
        private UnityEngine.UI.Button _navSportsBtn;
        private UnityEngine.UI.Image _navSportsBg;
        private UnityEngine.UI.Image _navSportsRim;
        private UnityEngine.UI.Text _navSportsLabel;
        private UnityEngine.UI.Text _navSportsSubLabel;
        private UnityEngine.UI.Button _navSettingsBtn;
        private UnityEngine.UI.Image _navSettingsBg;
        private UnityEngine.UI.Image _navSettingsRim;
        private UnityEngine.UI.Text _navSettingsLabel;
        private UnityEngine.UI.Text _navSettingsSubLabel;
        private UnityEngine.UI.Button _navWhatsNewBtn;
        private UnityEngine.UI.Text _navWhatsNewLabel;
        private UnityEngine.UI.Button _navGuideBtn;
        private UnityEngine.UI.Image _navGuideIcon;
        private UnityEngine.UI.Text _navGuideLabel;
        private UnityEngine.UI.Text _footerText;

        // Top-right vista & weather pill
        private UnityEngine.UI.Text _liveClockText;
        private UnityEngine.UI.Text _liveWeatherText;
        private UnityEngine.UI.Text _vistaNameText;
        private UnityEngine.UI.Image _vistaProgressFill;

        // Bottom-right world profile card
        private UnityEngine.UI.Text _profileHeaderText;
        private UnityEngine.UI.Text _rankBadgeText;
        private UnityEngine.UI.Image _rankProgressFill;
        private UnityEngine.UI.Text _activeMissionBannerText;
        private UnityEngine.UI.Text _statCashLabel;
        private UnityEngine.UI.Text _statCashValue;
        private UnityEngine.UI.Text _statMissionsLabel;
        private UnityEngine.UI.Text _statMissionsValue;
        private UnityEngine.UI.Text _statLandmarksLabel;
        private UnityEngine.UI.Text _statLandmarksValue;
        private UnityEngine.UI.Text _statMemoriesLabel;
        private UnityEngine.UI.Text _statMemoriesValue;

        // Districts drawer widgets
        private UnityEngine.UI.Text _districtsHeaderText;
        private UnityEngine.UI.Text _districtsHintText;
        private readonly List<UnityEngine.UI.Image> _districtCardBgs = new List<UnityEngine.UI.Image>();
        private readonly List<UnityEngine.UI.Image> _districtCardBorders = new List<UnityEngine.UI.Image>();
        private readonly List<UnityEngine.UI.Text> _districtTitleTexts = new List<UnityEngine.UI.Text>();
        private readonly List<UnityEngine.UI.Text> _districtTagTexts = new List<UnityEngine.UI.Text>();
        private readonly List<UnityEngine.UI.Text> _districtBadgeTexts = new List<UnityEngine.UI.Text>();
        private readonly List<UnityEngine.UI.Image> _districtBadgeBgs = new List<UnityEngine.UI.Image>();
        private UnityEngine.UI.Button _spawnDistrictBtn;
        private UnityEngine.UI.Text _spawnDistrictBtnLabel;
        private int _selectedDistrictIndex;

        // Sports Quick-Play drawer widgets
        private UnityEngine.UI.Text _sportsHeaderText;
        private UnityEngine.UI.Text _sportsHintText;
        private readonly List<UnityEngine.UI.Image> _sportCardBgs = new List<UnityEngine.UI.Image>();
        private readonly List<UnityEngine.UI.Image> _sportCardBorders = new List<UnityEngine.UI.Image>();
        private readonly List<UnityEngine.UI.Text> _sportTitleTexts = new List<UnityEngine.UI.Text>();
        private readonly List<UnityEngine.UI.Text> _sportTagTexts = new List<UnityEngine.UI.Text>();
        private readonly List<UnityEngine.UI.Text> _sportBadgeTexts = new List<UnityEngine.UI.Text>();
        private UnityEngine.UI.Button _startSportBtn;
        private UnityEngine.UI.Text _startSportBtnLabel;
        private int _selectedSportIndex;

        // Settings drawer widgets
        private UnityEngine.UI.Text _settingsHeaderText;
        private UnityEngine.UI.Text _setGfxCaption;
        private UnityEngine.UI.Image _gfxLowBg;
        private UnityEngine.UI.Text _gfxLowText;
        private UnityEngine.UI.Image _gfxMedBg;
        private UnityEngine.UI.Text _gfxMedText;
        private UnityEngine.UI.Image _gfxHighBg;
        private UnityEngine.UI.Text _gfxHighText;
        private UnityEngine.UI.Image _gfxUltraBg;
        private UnityEngine.UI.Text _gfxUltraText;
        private UnityEngine.UI.Text _setLangCaption;
        private UnityEngine.UI.Image _langTrBg;
        private UnityEngine.UI.Text _langTrText;
        private UnityEngine.UI.Image _langEnBg;
        private UnityEngine.UI.Text _langEnText;
        private UnityEngine.UI.Text _setAudioCaption;
        private UnityEngine.UI.Slider _volumeSlider;
        private UnityEngine.UI.Text _volumeValueText;
        private UnityEngine.UI.Text _setMusicCaption;
        private UnityEngine.UI.Slider _musicSlider;
        private UnityEngine.UI.Text _musicValueText;
        private UnityEngine.UI.Text _setVoiceCaption;
        private UnityEngine.UI.Image _voiceOffBg;
        private UnityEngine.UI.Text _voiceOffText;
        private UnityEngine.UI.Image _voiceOnBg;
        private UnityEngine.UI.Text _voiceOnText;
        private UnityEngine.UI.Text _setSensCaption;
        private UnityEngine.UI.Image _sensLowBg;
        private UnityEngine.UI.Text _sensLowText;
        private UnityEngine.UI.Image _sensMidBg;
        private UnityEngine.UI.Text _sensMidText;
        private UnityEngine.UI.Image _sensHighBg;
        private UnityEngine.UI.Text _sensHighText;
        private UnityEngine.UI.Text _setInvertYCaption;
        private UnityEngine.UI.Image _invertYOffBg;
        private UnityEngine.UI.Text _invertYOffText;
        private UnityEngine.UI.Image _invertYOnBg;
        private UnityEngine.UI.Text _invertYOnText;
        private UnityEngine.UI.Text _setSubtitleCaption;
        private UnityEngine.UI.Image _subNormBg;
        private UnityEngine.UI.Text _subNormText;
        private UnityEngine.UI.Image _subLargeBg;
        private UnityEngine.UI.Text _subLargeText;
        private UnityEngine.UI.Text _setTimeCaption;
        private readonly UnityEngine.UI.Image[] _timeChipBgs = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Text[] _timeChipTexts = new UnityEngine.UI.Text[4];
        private static readonly float[] TimePresetHours = { 9.0f, 13.0f, 18.75f, 21.5f };
        private UnityEngine.UI.Text _setWeatherCaption;
        private readonly UnityEngine.UI.Image[] _weatherChipBgs = new UnityEngine.UI.Image[3];
        private readonly UnityEngine.UI.Text[] _weatherChipTexts = new UnityEngine.UI.Text[3];
        private UnityEngine.UI.Text _setFpsCaption;
        private UnityEngine.UI.Image _fpsOffBg;
        private UnityEngine.UI.Text _fpsOffText;
        private UnityEngine.UI.Image _fpsOnBg;
        private UnityEngine.UI.Text _fpsOnText;
        private GameObject _resetInitialRow;
        private UnityEngine.UI.Text _resetInitialLabel;
        private GameObject _resetConfirmRow;
        private UnityEngine.UI.Text _resetConfirmLabel;
        private UnityEngine.UI.Text _resetCancelLabel;

        // HUD Pause Button
        private GameObject _hudMenuButtonObj;
        private UnityEngine.UI.Text _hudMenuButtonLabel;

        // Camera tour state
        private int _currentVistaIndex;
        private float _vistaTimer;
        private float _orbitClock;
        private bool _usingCustomPreview;
        private Vector3 _customPreviewPos;
        private Vector3 _customPreviewLookAt;
        private string _customPreviewNameTr;
        private string _customPreviewNameEn;
        private bool _usingPlayerOrbitVista;
        private Vector3 _playerOrbitBasePos;
        private Vector3 _playerOrbitLookAt;
        private Vector3 _camSmoothPos;
        private Vector3 _camSmoothLookAt;
        private float _camSmoothFov = 55f;
        private bool _camInitialized;
        private float _snapshotRefreshTimer;
        private Coroutine _transitionRoutine;
        private Coroutine _drawerAnimRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            if (FindAnyObjectByType<MainMenuController>() != null) return;

            GameObject go = new GameObject("OurWorld_MainMenuController");
            go.AddComponent<MainMenuController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            float savedVol = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVolumeKey, 1f));
            AudioListener.volume = savedVol;
        }

        private void Start()
        {
            _cameraRig = FindAnyObjectByType<ThirdPersonCameraRig>();
            _mainCamera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            _hud = FindAnyObjectByType<GameHUDController>();

            BuildProceduralSprites();
            BuildMenuCanvas();
            InstallHudMenuButton();

            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnMenuTogglePressed += HandleEscapePressed;
            }
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged += HandleLanguageChanged;
            }
            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged += HandleGraphicsChanged;
            }

            ResponsiveTabletLayout tabletLayout = FindAnyObjectByType<ResponsiveTabletLayout>();
            if (tabletLayout != null)
            {
                tabletLayout.ApplyResponsiveLayout(force: true);
            }

            OpenMenu(asPauseMenu: false, instant: false);
        }

        private void OnDestroy()
        {
            if (IsOpen) DayNightCycle.Instance?.PreviewArrival(false);
            if (InputHub.Instance != null)
            {
                InputHub.Instance.OnMenuTogglePressed -= HandleEscapePressed;
            }
            if (LocalizationService.Instance != null)
            {
                LocalizationService.Instance.OnLanguageChanged -= HandleLanguageChanged;
            }
            if (GraphicsProfileManager.Instance != null)
            {
                GraphicsProfileManager.Instance.OnTierChanged -= HandleGraphicsChanged;
            }

            ReleaseGameplayLock();
            if (_cameraRig != null) _cameraRig.ExternalCameraControl = false;

            // Additional segment label references for high-contrast active text states
            DestroySpriteAndTex(_leftVignetteSprite);
            DestroySpriteAndTex(_bottomVignetteSprite);
            DestroySpriteAndTex(_topVignetteSprite);
            DestroySpriteAndTex(_radialBackdropSprite);
            DestroySpriteAndTex(_iconPlaySprite);
            DestroySpriteAndTex(_iconPinSprite);
            DestroySpriteAndTex(_iconSlidersSprite);
            DestroySpriteAndTex(_iconSparkleSprite);
            DestroySpriteAndTex(_iconMapSprite);
            DestroySpriteAndTex(_iconMenuBarsSprite);
            DestroySpriteAndTex(_iconGlobeLangSprite);
            DestroySpriteAndTex(_ctaGradientSprite);
            DestroySpriteAndTex(_shineBandSprite);
            if (_brandIconCreatedAtRuntime && _brandIconSprite != null) Destroy(_brandIconSprite);
            for (int i = 0; i < _runtimeBrandSprites.Count; i++)
            {
                if (_runtimeBrandSprites[i] != null) Destroy(_runtimeBrandSprites[i]);
            }
            _runtimeBrandSprites.Clear();

            if (Instance == this) Instance = null;
        }

        private static void DestroySpriteAndTex(Sprite s)
        {
            if (s == null) return;
            Texture2D tex = s.texture;
            Destroy(s);
            if (tex != null) Destroy(tex);
        }

        private void Update()
        {
            if (!IsOpen || IsTransitioning) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || dt > 0.25f) dt = 0.016f;

            if (_safeAreaRect != null)
            {
                Vector2 curSafe = _safeAreaRect.rect.size;
                if (curSafe.x > 100f && curSafe.y > 100f &&
                    (Mathf.Abs(curSafe.x - _lastSafeRectSize.x) > 1f || Mathf.Abs(curSafe.y - _lastSafeRectSize.y) > 1f))
                {
                    ApplyMenuResponsiveLayout();
                }
            }

            if (_vistaFlashScrim != null && _vistaFlashAlpha > 0.002f)
            {
                _vistaFlashAlpha = Mathf.Max(0f, _vistaFlashAlpha - dt * 3.8f);
                _vistaFlashScrim.color = new Color(0.020f, 0.075f, 0.130f, _vistaFlashAlpha);
                if (_vistaFlashAlpha <= 0.002f) _vistaFlashScrim.gameObject.SetActive(false);
            }

            _orbitClock += dt;

            bool autoTourActive = !_usingCustomPreview && !_usingPlayerOrbitVista && ActiveDrawer == MenuDrawer.None;
            if (autoTourActive)
            {
                _vistaTimer += dt;
                if (_vistaProgressFill != null)
                {
                    _vistaProgressFill.fillAmount = Mathf.Clamp01(_vistaTimer / 12f);
                }
                if (_vistaTimer >= 12f)
                {
                    _vistaTimer = 0f;
                    _currentVistaIndex = (_currentVistaIndex + 1) % ScenicVistas.Length;
                    TriggerVistaCrossFade();
                    UpdateVistaLabel();
                    SnapCameraToActiveVista();
                }
            }
            else if (_vistaProgressFill != null)
            {
                _vistaProgressFill.fillAmount = 1f;
            }

            UpdateScenicCamera(dt);

            _snapshotRefreshTimer += dt;
            if (_snapshotRefreshTimer >= 0.5f)
            {
                _snapshotRefreshTimer = 0f;
                RefreshWorldSnapshot();
            }
        }

        private void HandleEscapePressed()
        {
            if (IsTransitioning) return;
            if (AppUpdateOverlay.IsShowing || WhatsNewOverlay.IsShowing) return;
            if (CloudBackupOverlay.Instance != null && CloudBackupOverlay.Instance.IsOpen)
            {
                if (CloudBackupOverlay.Instance.CanClose) CloudBackupOverlay.Instance.Close();
                return;
            }
            if (FastTravelChoiceModal.IsOpen)
            {
                FastTravelChoiceModal.CloseIfOpen();
                return;
            }
            if (PremiumStorePanel.Instance != null && PremiumStorePanel.Instance.IsOpen)
            {
                PremiumStorePanel.Instance.Close();
                return;
            }

            if (IsOpen)
            {
                if (ActiveDrawer != MenuDrawer.None)
                {
                    OpenDrawer(MenuDrawer.None);
                }
                else if (IsPauseMode)
                {
                    ResumeOrEnterWorld();
                }
                return;
            }

            if (StoryIntroOverlay.IsShowing) { StoryIntroOverlay.DismissIfShowing(); return; }
            PlayerModeController player = PlayerModeController.Instance;
            if (player != null && !player.IsModalLocked && player.ModalClosedThisFrame) return;

            // Android Back / Escape closes the topmost open modal panel cleanly before toggling Pause Menu
            // Prayer: the hint says "Cancel: E / Esc" — on phones Back must cancel it too instead of opening pause.
            if (StreetGigPanel.Instance != null && StreetGigPanel.Instance.IsOpen)
            {
                StreetGigPanel.Instance.QuitIfOpen();
                return;
            }
            if (OurWorld.World.MosquePrayerInteractable.IsPlayerPraying)
            {
                OurWorld.World.MosquePrayerInteractable.CancelActivePrayerIfAny();
                return;
            }
            if (MobileDrivingAndPhotoHud.Instance != null && MobileDrivingAndPhotoHud.Instance.IsPhotoModeActive)
            {
                MobileDrivingAndPhotoHud.Instance.ExitPhotoMode(restoreHud: true);
                return;
            }
            if (MallUiPanels.Instance != null && MallUiPanels.Instance.IsOpen)
            {
                if (MallUiPanels.Instance.IsCinemaPlaying) MallUiPanels.Instance.SkipCinema();
                else MallUiPanels.Instance.Close();
                return;
            }
            if (DailyQuestsOverlay.Instance != null && DailyQuestsOverlay.Instance.IsOpen)
            {
                DailyQuestsOverlay.Instance.Close();
                return;
            }
            if (BarberAndStylePanel.Instance != null && BarberAndStylePanel.Instance.IsOpen)
            {
                BarberAndStylePanel.Instance.Close();
                return;
            }
            if (AutoDealershipManager.Instance != null && AutoDealershipManager.Instance.IsOpen)
            {
                AutoDealershipManager.Instance.CloseModal();
                return;
            }
            if (PhonePanelController.Instance != null && PhonePanelController.Instance.IsOpen)
            {
                PhonePanelController.Instance.Close();
                return;
            }
            if (ShopMenuPanel.Instance != null && ShopMenuPanel.Instance.IsOpen)
            {
                ShopMenuPanel.Instance.Close();
                return;
            }
            if (FarmPanelController.Instance != null && FarmPanelController.Instance.IsOpen)
            {
                FarmPanelController.Instance.Close();
                return;
            }
            if (BankAtmPanelController.Instance != null && BankAtmPanelController.Instance.IsOpen)
            {
                BankAtmPanelController.Instance.Close();
                return;
            }
            if (HomeDecorPanelController.Instance != null && HomeDecorPanelController.Instance.IsOpen)
            {
                HomeDecorPanelController.Instance.Close();
                return;
            }
            if (PaintPalettePanel.Instance != null && PaintPalettePanel.Instance.IsOpen)
            {
                PaintPalettePanel.Instance.Close();
                return;
            }
            if (TacticalArenaHud.Instance != null && TacticalArenaHud.Instance.BuyMenuOpen)
            {
                TacticalArenaHud.Instance.SetBuyMenu(false);
                return;
            }
            if (ShootingRangeHud.Instance != null && ShootingRangeHud.Instance.IsArmoryOpen)
            {
                ShootingRangeHud.Instance.CloseArmory();
                return;
            }
            if (LakeBoatingManager.Instance != null && LakeBoatingManager.Instance.IsBoating)
            {
                LakeBoatingManager.Instance.ExitBoatToPier();
                return;
            }
            if (MosquePrayerInteractable.IsPlayerPraying)
            {
                MosquePrayerInteractable.CancelActivePrayerIfAny();
                return;
            }
            if (IslandBusSystem.Instance != null && IslandBusSystem.Instance.IsPlayerOnBus &&
                (PlayerModeController.Instance == null || !PlayerModeController.Instance.IsModalLocked))
            {
                IslandBusSystem.Instance.ExitBus();
                return;
            }
            if (SimPanel.AnyOpen)
            {
                SimPanel.CloseCurrent();
                return;
            }
            if (OurWorld.Fishing.FishingPanel.IsOpen)
            {
                OurWorld.Fishing.FishingPanel.Close();
                return;
            }
            if (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing)
            {
                OurWorld.Fishing.FishingSession.Instance.StopFishing();
                return;
            }
            if (OurWorld.Fishing.FishingSkiff.Instance != null && OurWorld.Fishing.FishingSkiff.Instance.Aboard &&
                (player == null || !player.IsModalLocked))
            {
                OurWorld.Fishing.FishingSkiff.Instance.Return();
                return;
            }
            if (TableTennisMiniGame.Instance != null && TableTennisMiniGame.Instance.IsPlaying &&
                (player == null || !player.IsModalLocked))
            {
                TableTennisMiniGame.Instance.ExitMatch();
                return;
            }
            MissionManager mm = MissionManager.Instance;
            if (mm != null && mm.IsFailed)
            {
                // Back on the "Mission failed" card = "Free Roam (Cancel)" (same as its button, which also closes the card)
                GameObject failExit = GameObject.Find("Btn_FailExitFreeRoam");
                Button failBtn = failExit != null ? failExit.GetComponent<Button>() : null;
                if (failBtn != null && failBtn.isActiveAndEnabled) failBtn.onClick.Invoke();
                else mm.CancelActiveMission(notifyToast: true);
                return;
            }
            if (mm != null && mm.IsDialoguePlaying)
            {
                InputHub.Instance?.TriggerTouchContinueDialogue();
                return;
            }
            if (PlayerModeController.Instance != null && PlayerModeController.Instance.IsModalLocked)
            {
                // Any other modal (bus choice, ATM, NPC chat, shops...): Back presses its topmost visible dismiss button.
                TryInvokeTopmostDismissButton();
                return;
            }

            OpenMenu(asPauseMenu: true, instant: false);
        }

        private static readonly string[] DismissButtonWords = { "close", "cancel", "exit", "back", "kapat", "vazgec", "vazgeç", "leave" };

        private bool TryInvokeTopmostDismissButton()
        {
            // 1) Prefer a dismiss button that belongs to the component holding the modal lock.
            PlayerModeController pmc = PlayerModeController.Instance;
            if (pmc != null)
            {
                foreach (object owner in new List<object>(pmc.ActiveModalLocks))
                {
                    if (!(owner is Component comp) || comp == null) continue;
                    Button own = FindDismissButton(comp.GetComponentsInChildren<Button>(false));
                    if (own != null)
                    {
                        own.onClick.Invoke();
                        return true;
                    }
                }
            }

            // 2) Otherwise the dismiss button on the top-most canvas.
            Button best = FindDismissButton(FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            if (best == null) return false;
            best.onClick.Invoke();
            return true;
        }

        private Button FindDismissButton(Button[] candidates)
        {
            Button best = null;
            int bestOrder = int.MinValue;
            foreach (Button b in candidates)
            {
                if (b == null || !b.isActiveAndEnabled || !b.interactable) continue;
                if (_canvasObj != null && b.transform.IsChildOf(_canvasObj.transform)) continue;
                string n = b.name.ToLowerInvariant();
                if (n.Contains("mainmenu")) continue;
                bool match = false;
                for (int i = 0; i < DismissButtonWords.Length && !match; i++) match = n.Contains(DismissButtonWords[i]);
                if (!match) continue;
                Canvas c = b.GetComponentInParent<Canvas>();
                int order = c != null ? c.rootCanvas.sortingOrder : 0;
                if (order > bestOrder)
                {
                    bestOrder = order;
                    best = b;
                }
            }
            return best;
        }

        private void HandleLanguageChanged(string _)
        {
            RefreshLocalizedText();
            RefreshSettingsUiState();
            RefreshDistrictCards();
            RefreshSportCards();
            RefreshWorldSnapshot();
        }

        private void HandleGraphicsChanged(GraphicsTier _)
        {
            RefreshSettingsUiState();
        }

        // =====================================================================
        // PUBLIC MENU STATE API
        // =====================================================================

        public void OpenMenu(bool asPauseMenu, bool instant = false)
        {
            if (_canvasObj == null) return;
            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
                _transitionRoutine = null;
            }
            if (_drawerAnimRoutine != null)
            {
                StopCoroutine(_drawerAnimRoutine);
                _drawerAnimRoutine = null;
            }

            IsPauseMode = asPauseMenu;
            IsOpen = true;
            IsTransitioning = false;
            ActiveDrawer = MenuDrawer.None;
            _usingCustomPreview = false;
            _vistaTimer = 0f;

            if (asPauseMenu && SaveManager.Instance != null)
            {
                SaveManager.Instance.Save();
            }

            if (InputHub.Instance != null)
            {
                InputHub.Instance.ClearAllTouchInputs();
            }

            if (PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(_modalLockToken, true);
            }

            if (_hud != null)
            {
                _hud.SetHudVisible(false, instant ? 0f : 0.22f);
            }

            if (_cameraRig != null)
            {
                _cameraRig.ExternalCameraControl = true;
            }

            DayNightCycle.Instance?.PreviewArrival(!asPauseMenu);
            ConfigureInitialVistaForOpen(asPauseMenu);

            _canvasObj.SetActive(true);
            _drawerHost.SetActive(false);
            _drawerGroup.alpha = 0f;
            _districtsPanel.SetActive(false);
            _settingsPanel.SetActive(false);
            if (_sportsPanel != null) _sportsPanel.SetActive(false);
            if (_rightInfoRoot != null)
            {
                _rightInfoRoot.SetActive(true);
                if (_rightInfoGroup != null) _rightInfoGroup.alpha = 1f;
            }
            ResetConfirmRowVisibility(confirming: false);

            RefreshLocalizedText();
            RefreshWorldSnapshot();
            RefreshSettingsUiState();
            RefreshDistrictCards();
            RefreshSportCards();
            UpdateNavHighlight();
            ApplyMenuResponsiveLayout();
            if (_primaryPlayBtn && UnityEngine.EventSystems.EventSystem.current)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(_primaryPlayBtn.gameObject);
            SnapCameraToActiveVista();

            if (instant)
            {
                _menuCanvasGroup.alpha = 1f;
                _menuCanvasGroup.interactable = true;
                _menuCanvasGroup.blocksRaycasts = true;
                if (_leftRailRect != null) _leftRailRect.anchoredPosition = Vector2.zero;
            }
            else
            {
                _transitionRoutine = StartCoroutine(FadeMenuInRoutine());
            }
        }

        public void ResumeOrEnterWorld()
        {
            if (!IsOpen || IsTransitioning) return;
            GameFeelAudio.PlayUiClick();
            StartEnterWorldTransition(teleportToDistrictIndex: -1, openGuideAfter: false);
        }

        public void EnterWorldAtDistrict(int districtIndex)
        {
            if (!IsOpen || IsTransitioning) return;
            if (districtIndex < 0 || districtIndex >= Districts.Length) return;
            GameFeelAudio.PlayUiClick();
            StartEnterWorldTransition(teleportToDistrictIndex: districtIndex, openGuideAfter: false);
        }

        public void EnterWorldAndStartSport(int sportIndex)
        {
            if (!IsOpen || IsTransitioning) return;
            if (sportIndex < 0 || sportIndex >= QuickSports.Length) return;
            GameFeelAudio.PlayUiClick();
            StartEnterWorldTransition(teleportToDistrictIndex: -1, openGuideAfter: false, launchSportIndex: sportIndex);
        }

        private void PromptDistrictTravel(int districtIndex)
        {
            if (!IsOpen || IsTransitioning) return;
            if (districtIndex < 0 || districtIndex >= Districts.Length) return;
            if (!IsPauseMode && StoryIntroOverlay.ShouldPlayForCurrentSave())
            {
                EnterWorldAtDistrict(districtIndex);
                return;
            }
            GameFeelAudio.PlayUiClick();
            DistrictOption opt = Districts[districtIndex];
            string label = IsEnglish() ? opt.NameEn : opt.NameTr;
            FastTravelChoiceModal.Show(opt.SpawnPos, label, opt.SpawnYaw, _ =>
            {
                if (IsOpen && !IsTransitioning)
                {
                    StartEnterWorldTransition(teleportToDistrictIndex: -1, openGuideAfter: false);
                }
            });
        }

        private void PromptSportTravel(int sportIndex)
        {
            if (!IsOpen || IsTransitioning) return;
            if (sportIndex < 0 || sportIndex >= QuickSports.Length) return;
            if (!IsPauseMode && StoryIntroOverlay.ShouldPlayForCurrentSave())
            {
                EnterWorldAndStartSport(sportIndex);
                return;
            }
            GameFeelAudio.PlayUiClick();
            SportQuickOption opt = QuickSports[sportIndex];
            string label = IsEnglish() ? opt.NameEn : opt.NameTr;
            FastTravelChoiceModal.Show(opt.ExitPos, label, opt.ExitYaw, _ =>
            {
                if (IsOpen && !IsTransitioning)
                {
                    StartEnterWorldTransition(teleportToDistrictIndex: -1, openGuideAfter: false);
                }
            });
        }

        private void PromptSimulationTravel(int simIndex)
        {
            if (!IsOpen || IsTransitioning) return;
            if (simIndex < 0 || simIndex >= SimulationOptions.Length) return;
            if (!IsPauseMode && StoryIntroOverlay.ShouldPlayForCurrentSave())
            {
                EnterWorldAtSimulation(simIndex);
                return;
            }
            GameFeelAudio.PlayUiClick();
            SimulationTeleportOption opt = SimulationOptions[simIndex];
            string label = IsEnglish() ? opt.NameEn : opt.NameTr;
            FastTravelChoiceModal.Show(opt.SpawnPos, label, opt.SpawnYaw, _ =>
            {
                if (IsOpen && !IsTransitioning)
                {
                    StartEnterWorldTransition(teleportToDistrictIndex: -1, openGuideAfter: false);
                }
            });
        }

        public void OpenDrawer(MenuDrawer drawer, bool instant = false)
        {
            if (!IsOpen || IsTransitioning) return;
            GameFeelAudio.PlayUiClick();

            if (ActiveDrawer == drawer && !instant)
            {
                drawer = MenuDrawer.None;
            }

            ActiveDrawer = drawer;
            SetDrawerAwning(drawer);
            ResetConfirmRowVisibility(confirming: false);

            if (drawer == MenuDrawer.Districts)
            {
                RefreshDistrictCards();
                PreviewSelectedDistrict(snapCamera: true);
            }
            else if (drawer == MenuDrawer.Sports)
            {
                RefreshSportCards();
                PreviewSelectedSport(snapCamera: true);
            }
            else if (drawer == MenuDrawer.Simulations)
            {
                RefreshSimulationCards();
                PreviewSelectedSimulation(snapCamera: true);
            }
            else
            {
                bool wasCustom = _usingCustomPreview;
                _usingCustomPreview = false;
                UpdateVistaLabel();
                if (wasCustom) SnapCameraToActiveVista();
            }

            if (drawer == MenuDrawer.Settings)
            {
                RefreshSettingsUiState();
            }

            UpdateNavHighlight();

            if (_drawerAnimRoutine != null)
            {
                StopCoroutine(_drawerAnimRoutine);
                _drawerAnimRoutine = null;
            }

            if (instant)
            {
                ApplyDrawerVisibilityImmediate(drawer);
            }
            else
            {
                _drawerAnimRoutine = StartCoroutine(AnimateDrawerRoutine(drawer));
            }
        }

    }
}
