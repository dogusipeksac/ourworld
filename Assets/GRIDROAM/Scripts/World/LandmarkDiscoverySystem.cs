using System.Collections;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    /// <summary>
    /// Tracks physical exploration across all 22 Kuzeyyaka &amp; Çınarlı landmarks.
    /// With menu teleportation removed, discovering neighbourhoods on foot or by car awards
    /// +150 ₺ (+750 ₺ Explorer Jackpot on full map completion), Reputation XP, and displays a
    /// GTA-style cinematic widescreen discovery banner without interrupting player controls.
    /// </summary>
    public sealed class LandmarkDiscoverySystem : MonoBehaviour
    {
        public struct LandmarkDef
        {
            public string Id;
            public string NameTr;
            public string NameEn;
            public Vector3 Center;
            public float Radius;
        }

        public const int DiscoveryRewardCash = 150;
        public const int FullMapBonusCash = 750;

        public static readonly LandmarkDef[] Landmarks =
        {
            new LandmarkDef { Id = "lm_selman",          NameTr = "Çınar Meydanı · Ada Merkezi",          NameEn = "Çınar Square · Heart of Çınarlı",      Center = new Vector3(   6f, 0f,    0f), Radius = 18f },
            new LandmarkDef { Id = "lm_camii",           NameTr = "Ada Camii Avlusu",                     NameEn = "Island Mosque Courtyard",              Center = new Vector3(  82f, 0f,  -34f), Radius = 18f },
            new LandmarkDef { Id = "lm_havuz",           NameTr = "Çınarlı Açık Yüzme Havuzu",            NameEn = "Çınarlı Open Swimming Pool",           Center = new Vector3(  16f, 0f,  -40f), Radius = 15f },
            new LandmarkDef { Id = "lm_tenis",           NameTr = "Gürsu Sokağı · Tenis Kortu",           NameEn = "Gürsu Street Tennis Court",            Center = new Vector3( -41f, 0f,  -42f), Radius = 16f },
            new LandmarkDef { Id = "lm_saatkulesi",      NameTr = "Ada Bulvarı · Saat Kulesi",            NameEn = "Island Blvd · Clock Tower Plaza",      Center = new Vector3(   0f, 0f,  142f), Radius = 24f },
            new LandmarkDef { Id = "lm_caybahcesi",      NameTr = "Çınarlı Çay Bahçesi & Parkı",          NameEn = "Çınarlı Tea Garden & Park",            Center = new Vector3( -20f, 0f,   70f), Radius = 16f },
            new LandmarkDef { Id = "lm_eyyubi",          NameTr = "Sahil Köşesi Mahalle Büfesi",          NameEn = "Coastline Neighborhood Market",        Center = new Vector3(-152f, 0f,  -18f), Radius = 18f },
            new LandmarkDef { Id = "lm_petrolyolu",      NameTr = "Sahil Yolu · Ticaret Şeridi",          NameEn = "Coast Road Commercial Strip",          Center = new Vector3( -14f, 0f,  -78f), Radius = 22f },
            new LandmarkDef { Id = "lm_aziziye",         NameTr = "Kuzeyyaka İlkokulu",                   NameEn = "Kuzeyyaka Primary School",             Center = new Vector3( -16f, 0f, -118f), Radius = 18f },
            new LandmarkDef { Id = "lm_zubeyde",         NameTr = "Çamlı Mavi Evler",                     NameEn = "Pine Blue Houses",                     Center = new Vector3(  14f, 0f, -148f), Radius = 20f },
            new LandmarkDef { Id = "lm_havadis",         NameTr = "Havadis Sokağı · Taş Fırın & Çarşı",   NameEn = "Havadis Street · Stone Bakery",        Center = new Vector3(  -6f, 0f,  186f), Radius = 24f },
            new LandmarkDef { Id = "lm_kadife",          NameTr = "Kadife Sokağı · Kıraathane",           NameEn = "Kadife Street · Tea House",            Center = new Vector3(  -6f, 0f, -186f), Radius = 24f },
            new LandmarkDef { Id = "lm_ciftlik",         NameTr = "Çamtepe Vadisi · Çiftlik",             NameEn = "Çamtepe Valley · Farm",                Center = new Vector3( 164f, 0f,    0f), Radius = 26f },
            new LandmarkDef { Id = "lm_golet",           NameTr = "Zümrüt Göleti & Çam Korusu",           NameEn = "Emerald Lake & Pine Grove",            Center = new Vector3(-172f, 0f,    0f), Radius = 26f },
            new LandmarkDef { Id = "lm_avm",             NameTr = "Kuzey Plaza AVM · 5 Katlı",            NameEn = "Kuzey Plaza Mall · 5 Levels",          Center = new Vector3(-116f, 0f,  -40f), Radius = 28f },
            new LandmarkDef { Id = "lm_otogaleri",       NameTr = "Çınarlı Oto Galeri & Garaj",           NameEn = "Çınarlı Auto Gallery & Garage",        Center = new Vector3(-115f, 0f,   71f), Radius = 24f },
            new LandmarkDef { Id = "lm_abdurrahmangazi", NameTr = "Büyük Meydan · Kent Meydanı",          NameEn = "Büyük Meydan · Kent Square",           Center = new Vector3( 180f, 0f,  195f), Radius = 36f },
            new LandmarkDef { Id = "lm_mehmetakif",      NameTr = "Rüzgarlı · Ada Raylı İstasyonu",       NameEn = "Rüzgarlı · Island Rail Station",       Center = new Vector3(  -6f, 0f,  276f), Radius = 36f },
            new LandmarkDef { Id = "lm_hasanpasa",       NameTr = "Zeytinlik · Millet Parkı & İstasyon",  NameEn = "Zeytinlik · Millet Park & Station",    Center = new Vector3(-185f, 0f,  196f), Radius = 36f },
            new LandmarkDef { Id = "lm_battalgazi",      NameTr = "Taşköprü · Ada Çarşısı & Semt Pazarı", NameEn = "Taşköprü · Island Bazaar & Market",    Center = new Vector3(-185f, 0f, -185f), Radius = 36f },
            new LandmarkDef { Id = "lm_mimarsinan",      NameTr = "Defne · Kültür Parkı & Çeşme",         NameEn = "Defne · Culture Park & Fountain",      Center = new Vector3( -52f, 0f, -282f), Radius = 36f },
            new LandmarkDef { Id = "lm_turgutreis",      NameTr = "Fenerburnu · Tarihi Fener Kalesi",     NameEn = "Fenerburnu · Historic Lantern Castle", Center = new Vector3( 246f, 0f, -132f), Radius = 40f }
        };

        public static int TotalCount => Landmarks.Length;

        public static int DiscoveredCount =>
            SaveManager.Instance != null && SaveManager.Instance.Data != null && SaveManager.Instance.Data.discoveredLandmarkIds != null
                ? SaveManager.Instance.Data.discoveredLandmarkIds.Count
                : 0;

        public static bool IsLandmarkDiscovered(string landmarkId)
        {
            if (string.IsNullOrEmpty(landmarkId)) return false;
            List<string> list = SaveManager.Instance?.Data?.discoveredLandmarkIds;
            return list != null && list.Contains(landmarkId);
        }

        /// <summary>True when a world position sits near any landmark the player has already explored.</summary>
        public static bool IsAreaDiscoveredNear(Vector3 worldPos, float extraTolerance = 68f)
        {
            List<string> list = SaveManager.Instance?.Data?.discoveredLandmarkIds;
            if (list == null || list.Count == 0) return false;
            for (int i = 0; i < Landmarks.Length; i++)
            {
                LandmarkDef lm = Landmarks[i];
                if (!list.Contains(lm.Id)) continue;
                float dx = worldPos.x - lm.Center.x;
                float dz = worldPos.z - lm.Center.z;
                float r = lm.Radius + extraTolerance;
                if (dx * dx + dz * dz <= r * r) return true;
            }
            return false;
        }

        private float _checkTimer = 1.2f;
        private GameObject _bannerCanvas;
        private CanvasGroup _bannerGroup;
        private RectTransform _bannerRect;
        private UnityEngine.UI.Text _bannerEyebrow;
        private UnityEngine.UI.Text _bannerTitle;
        private UnityEngine.UI.Text _bannerReward;
        private Coroutine _bannerRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PlayerModeController>() == null) return;
            if (FindAnyObjectByType<LandmarkDiscoverySystem>() != null) return;
            GameObject go = new GameObject("Kuzeyyaka_LandmarkDiscoverySystem");
            go.AddComponent<LandmarkDiscoverySystem>();
        }

        private void Update()
        {
            _checkTimer -= Time.deltaTime;
            if (_checkTimer > 0f) return;
            _checkTimer = 0.65f;

            PlayerModeController mode = PlayerModeController.Instance;
            SaveManager sm = SaveManager.Instance;
            if (mode == null || sm == null || sm.Data == null || mode.IsModalLocked || MainMenuController.IsMenuActive || StoryIntroOverlay.IsShowing)
                return;
            if (mode.CurrentMode == ControlMode.ArenaSport || mode.CurrentMode == ControlMode.Tennis ||
                (TableTennisMiniGame.Instance != null && TableTennisMiniGame.Instance.IsPlaying) ||
                (OurWorld.Fishing.FishingSession.Instance != null && OurWorld.Fishing.FishingSession.Instance.IsFishing))
                return;

            List<string> discovered = sm.Data.discoveredLandmarkIds;
            if (discovered == null)
            {
                discovered = new List<string>();
                sm.Data.discoveredLandmarkIds = discovered;
            }
            if (discovered.Count >= Landmarks.Length) return;

            Vector3 p = mode.ActiveWorldPosition;
            for (int i = 0; i < Landmarks.Length; i++)
            {
                LandmarkDef lm = Landmarks[i];
                if (discovered.Contains(lm.Id)) continue;

                float dx = p.x - lm.Center.x;
                float dz = p.z - lm.Center.z;
                if (dx * dx + dz * dz <= lm.Radius * lm.Radius)
                {
                    discovered.Add(lm.Id);
                    bool allFound = discovered.Count >= Landmarks.Length;
                    int cashAward = DiscoveryRewardCash + (allFound ? FullMapBonusCash : 0);
                    int repAward = allFound ? 75 : 25;
                    sm.AddMoney(cashAward);
                    NeighborhoodReputation.AddReputation(repAward);
                    sm.Save();

                    bool isEn = LocalizationService.IsEnglish;
                    string name = isEn ? lm.NameEn : lm.NameTr;
                    if (allFound) GameFeelAudio.PlayMilestoneFanfare();
                    else GameFeelAudio.PlayCoinChime();

                    GameFeelAudio.SpawnBurst(p + Vector3.up * 1.4f, OurWorldUiKit.AccentGold, count: 14, spread: 0.75f);
                    ShowDiscoveryBanner(name, cashAward, repAward, discovered.Count, TotalCount, allFound, isEn);
                    return;
                }
            }
        }

        private void ShowDiscoveryBanner(string placeName, int cashAward, int repAward, int count, int total, bool allFound, bool isEn)
        {
            EnsureBannerBuilt();
            if (_bannerEyebrow != null)
            {
                _bannerEyebrow.text = allFound
                    ? (isEn ? $"★  ALL {total} DISTRICTS DISCOVERED  ★" : $"★  TÜM {total} BÖLGE KEŞFEDİLDİ  ★")
                    : (isEn ? $"NEW DISTRICT DISCOVERED  ·  {count} / {total}" : $"YENİ BÖLGE KEŞFEDİLDİ  ·  {count} / {total}");
            }
            if (_bannerTitle != null) _bannerTitle.text = placeName.ToUpperInvariant();
            if (_bannerReward != null)
            {
                _bannerReward.text = isEn
                    ? $"+{cashAward} ₺   ·   +{repAward} RESPECT   ·   TAXI & GPS UNLOCKED"
                    : $"+{cashAward} ₺   ·   +{repAward} İTİBAR   ·   TAKSİ & HARİTA AÇILDI";
            }

            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(AnimateBannerRoutine());
        }

        private void EnsureBannerBuilt()
        {
            if (_bannerCanvas != null) return;
            OurWorldUiKit.EnsureInitialized();

            _bannerCanvas = new GameObject("Canvas_DiscoveryBanner");
            _bannerCanvas.transform.SetParent(transform, false);
            Canvas c = _bannerCanvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 140;

            CanvasScaler cs = _bannerCanvas.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            _bannerGroup = _bannerCanvas.AddComponent<CanvasGroup>();
            _bannerGroup.interactable = false;
            _bannerGroup.blocksRaycasts = false;
            _bannerGroup.alpha = 0f;

            GameObject plate = new GameObject("BannerPlate", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            plate.transform.SetParent(_bannerCanvas.transform, false);
            _bannerRect = (RectTransform)plate.transform;
            _bannerRect.anchorMin = _bannerRect.anchorMax = new Vector2(0.5f, 1f);
            _bannerRect.pivot = new Vector2(0.5f, 1f);
            _bannerRect.anchoredPosition = new Vector2(0f, -44f);
            _bannerRect.sizeDelta = new Vector2(760f, 122f);

            UnityEngine.UI.Image bg = plate.GetComponent<UnityEngine.UI.Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.CardSprite, new Color(0.03f, 0.06f, 0.11f, 0.94f));
            bg.raycastTarget = false;
            OurWorldUiKit.AddCardDropShadow(plate.transform, spread: 24f, offsetY: -10f, alpha: 0.55f);
            OurWorldUiKit.AddHairlineBorder(plate.transform, OurWorldUiKit.CardOutlineSprite,
                new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.72f));

            // Left gold GTA stripe
            GameObject stripe = new GameObject("GoldStripe", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            stripe.transform.SetParent(plate.transform, false);
            RectTransform srt = (RectTransform)stripe.transform;
            srt.anchorMin = new Vector2(0f, 0.14f);
            srt.anchorMax = new Vector2(0f, 0.86f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(16f, 0f);
            srt.sizeDelta = new Vector2(6f, 0f);
            UnityEngine.UI.Image sImg = stripe.GetComponent<UnityEngine.UI.Image>();
            sImg.color = OurWorldUiKit.AccentGold;
            sImg.raycastTarget = false;

            Sprite badgeSp = Resources.Load<Sprite>("UI/CinematicMenu/badge_compass_key");
            if (badgeSp != null)
            {
                GameObject iconGo = new GameObject("CompassIcon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                iconGo.transform.SetParent(plate.transform, false);
                RectTransform irt = (RectTransform)iconGo.transform;
                irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
                irt.pivot = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(34f, 0f);
                irt.sizeDelta = new Vector2(76f, 76f);
                UnityEngine.UI.Image iImg = iconGo.GetComponent<UnityEngine.UI.Image>();
                iImg.sprite = badgeSp;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
            }

            float textLeft = badgeSp != null ? 124f : 38f;
            _bannerEyebrow = OurWorldUiKit.CreateText("Eyebrow", plate.transform, "", 15, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.LowerLeft);
            RectTransform ert = _bannerEyebrow.rectTransform;
            ert.anchorMin = new Vector2(0f, 0.68f);
            ert.anchorMax = new Vector2(1f, 0.94f);
            ert.offsetMin = new Vector2(textLeft, 0f);
            ert.offsetMax = new Vector2(-24f, 0f);

            _bannerTitle = OurWorldUiKit.CreateText("Title", plate.transform, "", 26, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            OurWorldUiKit.UseDisplayFont(_bannerTitle);
            RectTransform trt = _bannerTitle.rectTransform;
            trt.anchorMin = new Vector2(0f, 0.32f);
            trt.anchorMax = new Vector2(1f, 0.70f);
            trt.offsetMin = new Vector2(textLeft, 0f);
            trt.offsetMax = new Vector2(-24f, 0f);

            _bannerReward = OurWorldUiKit.CreateText("Reward", plate.transform, "", 15, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.UpperLeft);
            RectTransform rrt = _bannerReward.rectTransform;
            rrt.anchorMin = new Vector2(0f, 0.08f);
            rrt.anchorMax = new Vector2(1f, 0.34f);
            rrt.offsetMin = new Vector2(textLeft, 0f);
            rrt.offsetMax = new Vector2(-24f, 0f);

            _bannerCanvas.SetActive(false);
        }

        private IEnumerator AnimateBannerRoutine()
        {
            _bannerCanvas.SetActive(true);
            float t = 0f;
            while (t < 0.32f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.32f));
                _bannerGroup.alpha = k;
                _bannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-12f, -44f, k));
                yield return null;
            }
            _bannerGroup.alpha = 1f;
            _bannerRect.anchoredPosition = new Vector2(0f, -44f);

            yield return new WaitForSecondsRealtime(3.2f);

            t = 0f;
            while (t < 0.42f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.42f));
                _bannerGroup.alpha = 1f - k;
                _bannerRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-44f, -16f, k));
                yield return null;
            }

            _bannerGroup.alpha = 0f;
            _bannerCanvas.SetActive(false);
            _bannerRoutine = null;
        }
    }
}
