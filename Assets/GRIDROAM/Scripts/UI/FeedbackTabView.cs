using System.Collections.Generic;
using System.Text;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Dual-board community &amp; co-development hub inside the phone ("Öneri &amp; Bug"):
    /// - Entrance banner: personal note from the solo developer inviting players to shape &amp; fix the game together.
    /// - Board 0 ("Yeni Neler Ekleyelim?" — Ideas &amp; Chat): live Firestore stream of player feature ideas &amp; general notes.
    /// - Board 1 ("Hata &amp; Bug Panosu" — Bug Reports): dedicated live Firestore bug board with optional auto street-location tag.
    /// Both boards share the existing validated Firestore `feedback` collection (`category: idea | other | bug`).
    /// </summary>
    public class FeedbackTabView : MonoBehaviour
    {
        public const int BoardIdeas = 0;
        public const int BoardBugs = 1;

        private static readonly Color PanelColor = new Color(0.076f, 0.203f, 0.309f, 0.88f);
        private static readonly Color BannerColor = new Color(0.115f, 0.200f, 0.295f, 0.96f);
        private static readonly Color InputColor = new Color(0.051f, 0.147f, 0.232f, 0.96f);
        private static readonly Color OffWhite = new Color(0.94f, 0.95f, 0.96f, 1f);
        private static readonly Color Muted = new Color(0.68f, 0.74f, 0.80f, 1f);
        private static readonly Color IdeasAccent = new Color(0.24f, 0.76f, 0.70f, 0.98f);
        private static readonly Color BugsAccent = new Color(0.95f, 0.45f, 0.34f, 0.98f);
        private static readonly Color SupportAccent = new Color(0.96f, 0.50f, 0.64f, 0.96f);
        private static readonly Color Inactive = new Color(0.101f, 0.258f, 0.385f, 0.90f);

        private static readonly string[] IdeaSubCategoryIds = { "idea", "other" };
        private static readonly string[] IdeaSubCategoryKeys = { "feedback.cat.idea", "feedback.cat.other" };

        private Font _font;
        private Sprite _sprite;

        // Solo-dev welcome banner
        private Text _devTitle;
        private Text _devMessage;
        private Text _supportLabel;
        private Text _whatsNewLabel;

        // Dual board switcher (Ideas vs Bug Reports)
        private Button _ideasBoardBtn;
        private Button _bugsBoardBtn;
        private Text _ideasBoardLabel;
        private Text _bugsBoardLabel;

        // Composer
        private InputField _nameInput;
        private InputField _input;
        private Text _namePlaceholder;
        private Text _placeholder;
        private Text _counter;
        private Text _sendLabel;
        private Text _status;
        private Text _privacy;
        private Button _sendButton;

        // Ideas board sub-category toggles (Idea / Other)
        private GameObject _ideaCatRow;
        private readonly Button[] _ideaCatButtons = new Button[2];
        private readonly Text[] _ideaCatLabels = new Text[2];

        // Bug board location context toggle
        private GameObject _bugContextRow;
        private Button _bugLocationBtn;
        private Text _bugLocationLabel;

        // Right column live board feed
        private Text _feedTitle;
        private Text _feedText;
        private ScrollRect _feedScroll;
        private RectTransform _feedContentRt;
        private Button _refreshButton;
        private Text _refreshLabel;
        private Image _feedPanelBorder;

        private int _activeBoard = BoardIdeas;
        private int _ideaSubCategory; // 0 = idea, 1 = other
        private bool _includeBugLocation = true;
        private bool _sending;
        private bool _loadingFeed;
        private List<CommunityMessage> _cachedMessages;
        private string _lastFetchError;

        public int ActiveBoard => _activeBoard;

        public static FeedbackTabView Create(Transform phonePanel, Font font, Sprite roundedSprite)
        {
            GameObject root = new GameObject("Tab_Feedback", typeof(RectTransform));
            root.transform.SetParent(phonePanel, false);
            RectTransform rt = (RectTransform)root.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(30f, 20f);
            rt.offsetMax = new Vector2(-30f, -88f);

            FeedbackTabView view = root.AddComponent<FeedbackTabView>();
            OurWorldUiKit.EnsureInitialized();
            view._font = font;
            view._sprite = roundedSprite != null ? roundedSprite : OurWorldUiKit.SubCardSprite;
            view.Build();
            root.SetActive(false);
            return view;
        }

        private void Build()
        {
            // --- TOP ENTRANCE BANNER: Personal Note from Solo Developer ---
            GameObject banner = MakePanel("SoloDevBanner", transform, new Vector2(0f, -2f), new Vector2(1120f, 88f), BannerColor);
            OurWorldUiKit.AddSoftTopGlow(banner.transform, OurWorldUiKit.AccentGold, 48f, 0.16f);
            OurWorldUiKit.AddHairlineBorder(banner.transform, OurWorldUiKit.SubCardOutlineSprite, new Color(1.0f, 0.80f, 0.28f, 0.50f));

            _devTitle = MakeAnchoredText("DevNoteTitle", banner.transform, 16, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -30f), new Vector2(-286f, -6f));
            _devMessage = MakeAnchoredText("DevNoteBody", banner.transform, 15, FontStyle.Normal, OffWhite, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 6f), new Vector2(-286f, -32f));
            _devMessage.lineSpacing = 1.08f;

            (Button supportBtn, Text supportLbl) = MakeRightAnchoredButton("Btn_SoloDevSupport", banner.transform, new Vector2(-146f, -23f), new Vector2(126f, 42f), 16, SupportAccent, OurWorldUiKit.InkDark);
            _supportLabel = supportLbl;
            supportBtn.onClick.AddListener(() =>
            {
                GameFeelAudio.PlayUiClick();
                if (PhonePanelController.Instance != null) PhonePanelController.Instance.Close();
                PremiumStorePanel.OpenStore(PremiumStorePanel.TabSupport);
            });

            (Button whatsNewBtn, Text whatsNewLbl) = MakeRightAnchoredButton("Btn_WhatsNew", banner.transform, new Vector2(-14f, -23f), new Vector2(122f, 42f), 16, new Color(0.20f, 0.30f, 0.44f, 0.96f), OffWhite);
            _whatsNewLabel = whatsNewLbl;
            whatsNewBtn.onClick.AddListener(() =>
            {
                GameFeelAudio.PlayUiClick();
                if (PhonePanelController.Instance != null) PhonePanelController.Instance.Close();
                if (ReleaseNotesService.Instance != null) ReleaseNotesService.Instance.ShowNow(markSeen: false);
            });

            // --- DUAL BOARD / CHAT SWITCHER (Ideas Board vs Bug Report Board) ---
            (_ideasBoardBtn, _ideasBoardLabel) = MakeButton("Btn_Board_Ideas", transform, new Vector2(-284f, -98f), new Vector2(552f, 48f), 19);
            _ideasBoardBtn.onClick.AddListener(() => { GameFeelAudio.PlayUiClick(); SelectBoard(BoardIdeas); });

            (_bugsBoardBtn, _bugsBoardLabel) = MakeButton("Btn_Board_Bugs", transform, new Vector2(284f, -98f), new Vector2(552f, 48f), 19);
            _bugsBoardBtn.onClick.AddListener(() => { GameFeelAudio.PlayUiClick(); SelectBoard(BoardBugs); });

            // --- LEFT COLUMN: Context-Aware Message Composer ---
            const float leftX = -290f;

            // Nickname field
            GameObject nameGo = MakePanel("NameInput", transform, new Vector2(leftX, -156f), new Vector2(540f, 46f), InputColor);
            _nameInput = nameGo.AddComponent<InputField>();
            _nameInput.targetGraphic = nameGo.GetComponent<Image>();
            Text nameText = MakeStretchText("Text", nameGo.transform, 19, FontStyle.Normal, OffWhite);
            nameText.supportRichText = false;
            nameText.alignment = TextAnchor.MiddleLeft;
            _namePlaceholder = MakeStretchText("Placeholder", nameGo.transform, 19, FontStyle.Italic, new Color(Muted.r, Muted.g, Muted.b, 0.72f));
            _namePlaceholder.alignment = TextAnchor.MiddleLeft;
            _nameInput.textComponent = nameText;
            _nameInput.placeholder = _namePlaceholder;
            _nameInput.characterLimit = FeedbackService.MaxSenderNameLength;
            if (FeedbackService.Instance != null)
            {
                _nameInput.text = FeedbackService.Instance.SavedSenderName;
            }

            // Ideas sub-category row (Idea vs General Chat)
            _ideaCatRow = new GameObject("IdeaCategoryRow", typeof(RectTransform));
            _ideaCatRow.transform.SetParent(transform, false);
            RectTransform icRt = (RectTransform)_ideaCatRow.transform;
            icRt.anchorMin = icRt.anchorMax = new Vector2(0.5f, 1f);
            icRt.pivot = new Vector2(0.5f, 1f);
            icRt.anchoredPosition = new Vector2(leftX, -210f);
            icRt.sizeDelta = new Vector2(540f, 44f);
            for (int i = 0; i < 2; i++)
            {
                int idx = i;
                float cx = i == 0 ? -138f : 138f;
                (Button b, Text l) = MakeButton($"Btn_Cat_{IdeaSubCategoryIds[i]}", _ideaCatRow.transform, new Vector2(cx, 0f), new Vector2(264f, 44f), 18);
                b.onClick.AddListener(() => SelectIdeaSubCategory(idx));
                _ideaCatButtons[i] = b;
                _ideaCatLabels[i] = l;
            }

            // Bug context row (1-tap attach current street location + auto app version)
            _bugContextRow = new GameObject("BugContextRow", typeof(RectTransform));
            _bugContextRow.transform.SetParent(transform, false);
            RectTransform bcRt = (RectTransform)_bugContextRow.transform;
            bcRt.anchorMin = bcRt.anchorMax = new Vector2(0.5f, 1f);
            bcRt.pivot = new Vector2(0.5f, 1f);
            bcRt.anchoredPosition = new Vector2(leftX, -210f);
            bcRt.sizeDelta = new Vector2(540f, 44f);
            (_bugLocationBtn, _bugLocationLabel) = MakeButton("Btn_BugIncludeLocation", _bugContextRow.transform, Vector2.zero, new Vector2(540f, 44f), 16);
            _bugLocationBtn.onClick.AddListener(() =>
            {
                GameFeelAudio.PlayUiClick();
                _includeBugLocation = !_includeBugLocation;
                RefreshTexts();
            });

            // Multiline message input
            GameObject inputGo = MakePanel("FeedbackInput", transform, new Vector2(leftX, -262f), new Vector2(540f, 220f), InputColor);
            _input = inputGo.AddComponent<InputField>();
            _input.targetGraphic = inputGo.GetComponent<Image>();

            Text inputText = MakeStretchText("Text", inputGo.transform, 20, FontStyle.Normal, OffWhite);
            inputText.supportRichText = false;
            _placeholder = MakeStretchText("Placeholder", inputGo.transform, 20, FontStyle.Italic, new Color(Muted.r, Muted.g, Muted.b, 0.72f));

            _input.textComponent = inputText;
            _input.placeholder = _placeholder;
            _input.lineType = InputField.LineType.MultiLineNewline;
            _input.characterLimit = FeedbackService.MaxLength;
            _input.onValueChanged.AddListener(_ => UpdateCounter());

            _counter = MakeText("Counter", transform, 15, FontStyle.Normal, Muted, TextAnchor.MiddleRight, new Vector2(leftX, -486f), new Vector2(540f, 22f));

            (Button send, Text sendLbl) = MakeButton("Btn_SendFeedback", transform, new Vector2(leftX, -514f), new Vector2(320f, 52f), 21);
            send.onClick.AddListener(Send);
            _sendButton = send;
            _sendLabel = sendLbl;

            _status = MakeText("Status", transform, 17, FontStyle.Bold, OffWhite, TextAnchor.MiddleCenter, new Vector2(leftX, -572f), new Vector2(540f, 30f));
            _privacy = MakeText("Privacy", transform, 14, FontStyle.Normal, Muted, TextAnchor.MiddleCenter, new Vector2(leftX, -604f), new Vector2(540f, 26f));

            // --- RIGHT COLUMN: Live Firestore Board Feed (Filtered per Active Board) ---
            const float rightX = 290f;
            GameObject feedPanel = MakePanel("CommunityFeedPanel", transform, new Vector2(rightX, -156f), new Vector2(550f, 474f), PanelColor);
            _feedPanelBorder = OurWorldUiKit.AddHairlineBorder(feedPanel.transform, OurWorldUiKit.SubCardOutlineSprite, IdeasAccent);

            _feedTitle = MakeAnchoredText("FeedTitle", feedPanel.transform, 19, FontStyle.Bold, OffWhite, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -52f), new Vector2(-134f, -8f));

            (Button refBtn, Text refLbl) = MakeRightAnchoredButton("Btn_RefreshFeed", feedPanel.transform, new Vector2(-12f, -9f), new Vector2(114f, 40f), 16, Inactive, OffWhite);
            refBtn.onClick.AddListener(RefreshFeed);
            _refreshButton = refBtn;
            _refreshLabel = refLbl;

            // ScrollRect for live board messages
            GameObject scrollGo = new GameObject("FeedScroll", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scrollGo.transform.SetParent(feedPanel.transform, false);
            RectTransform scrollRt = (RectTransform)scrollGo.transform;
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(14f, 14f);
            scrollRt.offsetMax = new Vector2(-14f, -58f);
            Image scrollBg = scrollGo.GetComponent<Image>();
            OurWorldUiKit.ApplyRounded(scrollBg, _sprite, InputColor);
            scrollGo.GetComponent<Mask>().showMaskGraphic = true;

            GameObject contentGo = new GameObject("FeedContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            RectTransform contentRt = (RectTransform)contentGo.transform;
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);
            _feedContentRt = contentRt;

            VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 14);
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject feedTextGo = new GameObject("FeedText", typeof(RectTransform), typeof(Text));
            feedTextGo.transform.SetParent(contentGo.transform, false);
            _feedText = feedTextGo.GetComponent<Text>();
            _feedText.font = _font;
            _feedText.fontSize = 17;
            _feedText.color = OffWhite;
            _feedText.alignment = TextAnchor.UpperLeft;
            _feedText.supportRichText = true;
            _feedText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _feedText.verticalOverflow = VerticalWrapMode.Overflow;
            _feedText.lineSpacing = 1.18f;
            _feedText.raycastTarget = false;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = scrollRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 28f;
            _feedScroll = sr;

            SelectIdeaSubCategory(0);
            SelectBoard(BoardIdeas);
        }

        public void SelectBoard(int board)
        {
            _activeBoard = board == BoardBugs ? BoardBugs : BoardIdeas;
            if (_ideaCatRow != null) _ideaCatRow.SetActive(_activeBoard == BoardIdeas);
            if (_bugContextRow != null) _bugContextRow.SetActive(_activeBoard == BoardBugs);
            if (_status != null && !_sending) _status.text = string.Empty;
            RefreshTexts();
            if (_feedScroll != null) _feedScroll.verticalNormalizedPosition = 1f;
        }

        public void RefreshTexts()
        {
            if (_devTitle == null) return;
            bool en = LocalizationService.IsEnglish;
            bool isBugs = _activeBoard == BoardBugs;

            _devTitle.text = LocalizationService.Tr("feedback.dev_note_title",
                en ? "BUILDING THIS GAME TOGETHER · NOTE FROM A SOLO DEV" : "OYUNU BERABER GELİŞTİRİYORUZ · TEK GELİŞTİRİCİDEN NOT");
            _devMessage.text = LocalizationService.Tr("feedback.dev_note_body",
                en ? "Hi! I'm building this game all by myself as a solo developer. Share your ideas or report bugs you spot in the two boards below — your support helps me improve the game every update!"
                   : "Merhaba! Bu oyunu tek bir geliştirici olarak sıfırdan yapıyorum. Fikirlerini veya bulduğun bugları aşağıdaki iki panoya yazarak oyunu birlikte geliştirmeme destek olabilirsin — her mesajı tek tek okuyorum!");
            _supportLabel.text = LocalizationService.Tr("feedback.support_btn", en ? "Support Dev" : "Destek Ol");
            _whatsNewLabel.text = LocalizationService.Tr("whatsnew.btn", en ? "What's New" : "Yenilikler");

            int ideaCount = 0, bugCount = 0;
            if (_cachedMessages != null)
            {
                for (int i = 0; i < _cachedMessages.Count; i++)
                {
                    if (_cachedMessages[i].Category == "bug") bugCount++;
                    else ideaCount++;
                }
            }
            string ideaSuffix = _cachedMessages != null ? $" ({ideaCount})" : string.Empty;
            string bugSuffix = _cachedMessages != null ? $" ({bugCount})" : string.Empty;

            _ideasBoardLabel.text = LocalizationService.Tr("feedback.board_ideas", en ? "What Should We Add?" : "Yeni Neler Ekleyelim?") + ideaSuffix;
            _bugsBoardLabel.text = LocalizationService.Tr("feedback.board_bugs", en ? "Bug Report Board" : "Hata & Bug Panosu") + bugSuffix;

            _ideasBoardBtn.GetComponent<Image>().color = !isBugs ? IdeasAccent : Inactive;
            _ideasBoardLabel.color = !isBugs ? OurWorldUiKit.InkDark : OffWhite;
            _bugsBoardBtn.GetComponent<Image>().color = isBugs ? BugsAccent : Inactive;
            _bugsBoardLabel.color = isBugs ? OurWorldUiKit.InkDark : OffWhite;

            _namePlaceholder.text = LocalizationService.Tr("feedback.name_placeholder", en ? "Nickname (optional)" : "Adın / Takma ad (isteğe bağlı)");
            _placeholder.text = isBugs
                ? LocalizationService.Tr("feedback.bug_placeholder", en ? "Describe what happened and where (e.g. a car door got stuck on Selman St.)…" : "Nerede, ne yaparken hangi hatayla karşılaştın? Kısaca yazabilirsin…")
                : LocalizationService.Tr("feedback.placeholder", en ? "e.g. Add a new job, vehicle or neighborhood event…" : "Örn: Yeni bir meslek, araç ya da mahalle etkinliği olsun…");

            _privacy.text = isBugs
                ? LocalizationService.Tr("feedback.bug_privacy", en ? "Game version & device platform are attached automatically so I can fix it faster." : "Hızlıca çözebilmem için oyun sürümü ve cihaz platformu otomatik eklenir.")
                : LocalizationService.Tr("feedback.privacy", en ? "Saved anonymously to the live community board." : "Anonim olarak canlı topluluk panosuna kaydedilir.");

            _feedTitle.text = isBugs
                ? LocalizationService.Tr("feedback.bug_feed_title", en ? "Reported Bugs · Live Board" : "Bulunan Hatalar & Buglar · Canlı Pano")
                : LocalizationService.Tr("feedback.feed_title", en ? "Player Ideas · Live Board" : "Yeni Neler Ekleyelim? · Canlı Pano");
            _feedTitle.color = isBugs ? new Color(1.0f, 0.72f, 0.62f) : new Color(0.56f, 0.94f, 0.88f);
            if (_feedPanelBorder != null)
            {
                Color c = isBugs ? BugsAccent : IdeasAccent;
                _feedPanelBorder.color = new Color(c.r, c.g, c.b, 0.55f);
            }

            _refreshLabel.text = _loadingFeed ? "..." : LocalizationService.Tr("feedback.refresh", en ? "Refresh" : "Yenile");

            for (int i = 0; i < 2; i++)
            {
                _ideaCatLabels[i].text = LocalizationService.Tr(IdeaSubCategoryKeys[i], IdeaSubCategoryIds[i]);
                bool sel = i == _ideaSubCategory;
                _ideaCatButtons[i].GetComponent<Image>().color = sel ? IdeasAccent : Inactive;
                _ideaCatLabels[i].color = sel ? OurWorldUiKit.InkDark : OffWhite;
            }

            string street = GetCurrentLocationTag();
            string ver = string.IsNullOrWhiteSpace(Application.version) ? "1.0" : Application.version.Trim();
            _bugLocationLabel.text = _includeBugLocation
                ? (en ? $"✓ Attach Location: {street}  ·  v{ver}" : $"✓ Konumu Ekle: {street}  ·  v{ver}")
                : (en ? $"Location off (tap to attach {street})  ·  v{ver}" : $"Konum kapalı ({street} eklemek için dokun)  ·  v{ver}");
            _bugLocationBtn.GetComponent<Image>().color = _includeBugLocation ? new Color(0.24f, 0.34f, 0.44f, 0.95f) : Inactive;
            _bugLocationLabel.color = _includeBugLocation ? OurWorldUiKit.AccentGold : Muted;

            if (_sendButton != null)
            {
                _sendButton.GetComponent<Image>().color = isBugs ? BugsAccent : IdeasAccent;
            }
            _sendLabel.color = OurWorldUiKit.InkDark;
            _sendLabel.text = _sending
                ? LocalizationService.Tr("feedback.sending", en ? "Sending…" : "Gönderiliyor…")
                : (isBugs
                    ? LocalizationService.Tr("feedback.send_bug", en ? "Report Bug" : "Bug Bildir")
                    : LocalizationService.Tr("feedback.send_idea", en ? "Send Idea" : "Öneri Gönder"));

            UpdateCounter();
            if (_loadingFeed)
            {
                if (_feedText != null)
                {
                    _feedText.text = en ? "Loading community board…" : "Pano mesajları yükleniyor…";
                    RebuildFeedLayout();
                }
            }
            else if (_cachedMessages != null || !string.IsNullOrEmpty(_lastFetchError))
            {
                RenderCachedFeed();
            }
        }

        private static string GetCurrentLocationTag()
        {
            StreetNameTracker tracker = FindAnyObjectByType<StreetNameTracker>();
            if (tracker != null && !string.IsNullOrWhiteSpace(tracker.CurrentStreetName))
            {
                return tracker.CurrentStreetName.Trim();
            }
            // No street known: say where, not the name of a street the player may be nowhere near
            var mode = OurWorld.Player.PlayerModeController.Instance;
            if (mode == null) return "?";
            Vector3 at = mode.ActiveWorldPosition;
            return $"x {at.x:0}, z {at.z:0}";
        }

        private void OnEnable()
        {
            if (_status != null && !_sending) _status.text = string.Empty;
            if (_nameInput != null && FeedbackService.Instance != null && string.IsNullOrEmpty(_nameInput.text))
            {
                _nameInput.text = FeedbackService.Instance.SavedSenderName;
            }
            RefreshTexts();
            RefreshFeed();
        }

        private void RefreshFeed()
        {
            bool isEn = LocalizationService.IsEnglish;
            if (_loadingFeed || _feedText == null) return;
            FeedbackService svc = FeedbackService.Instance;
            if (svc == null)
            {
                _feedText.text = isEn ? "Message service is not ready yet." : "Mesaj servisi hazır değil.";
                RebuildFeedLayout();
                return;
            }

            _loadingFeed = true;
            _lastFetchError = null;
            if (_refreshButton != null) _refreshButton.interactable = false;
            if (_refreshLabel != null) _refreshLabel.text = "...";
            _feedText.text = isEn ? "Loading community board…" : "Pano mesajları yükleniyor…";
            RebuildFeedLayout();

            svc.FetchRecentMessages(50, (messages, error) =>
            {
                _loadingFeed = false;
                if (_refreshButton != null) _refreshButton.interactable = true;
                _cachedMessages = messages;
                _lastFetchError = error;
                RefreshTexts();
            });
        }

        private void RebuildFeedLayout()
        {
            if (_feedContentRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_feedContentRt);
            }
        }

        private void RenderCachedFeed()
        {
            if (_feedText == null || _loadingFeed) return;
            bool en = LocalizationService.IsEnglish;
            bool isBugs = _activeBoard == BoardBugs;

            if (!string.IsNullOrEmpty(_lastFetchError))
            {
                _feedText.text = _lastFetchError;
                RebuildFeedLayout();
                return;
            }

            if (_cachedMessages == null)
            {
                _feedText.text = en ? "Loading community board…" : "Pano mesajları yükleniyor…";
                RebuildFeedLayout();
                return;
            }

            StringBuilder sb = new StringBuilder(1024);
            int shown = 0;
            for (int i = 0; i < _cachedMessages.Count; i++)
            {
                CommunityMessage m = _cachedMessages[i];
                bool msgIsBug = m.Category == "bug";
                if (msgIsBug != isBugs) continue;
                shown++;

                string tag = msgIsBug ? "[BUG]"
                    : (m.Category == "other" ? (en ? "[CHAT]" : "[SOHBET]") : (en ? "[IDEA]" : "[FİKİR]"));
                string tagColor = msgIsBug ? "#FF8A6E" : "#5CE1D2";
                string statusTag;
                if (msgIsBug)
                {
                    statusTag = m.Status == "done" ? (en ? "  <color=#6CE5B1>(Fixed)</color>" : "  <color=#6CE5B1>(Düzeltildi)</color>")
                        : (m.Status == "planned" ? (en ? "  <color=#F2C94C>(Investigating)</color>" : "  <color=#F2C94C>(İnceleniyor)</color>") : string.Empty);
                }
                else
                {
                    statusTag = m.Status == "done" ? (en ? "  <color=#6CE5B1>(Added)</color>" : "  <color=#6CE5B1>(Eklendi)</color>")
                        : (m.Status == "planned" ? (en ? "  <color=#F2C94C>(Planned)</color>" : "  <color=#F2C94C>(Planlandı)</color>") : string.Empty);
                }

                sb.Append("<color=").Append(tagColor).Append("><b>").Append(tag).Append(' ')
                  .Append(EscapeRich(m.SenderName)).Append("</b></color>")
                  .Append(statusTag).Append('\n')
                  .Append(EscapeRich(m.Text)).Append("\n\n");
            }

            if (shown == 0)
            {
                _feedText.text = isBugs
                    ? (en ? "No bugs reported yet! If you spot anything unusual while exploring, write it here so we can fix it together."
                          : "Henüz bildirilen bir bug yok! Oynarken garip bir hata görürsen buraya yaz, birlikte düzeltelim.")
                    : (en ? "No ideas yet. Be the first to share what we should add next!"
                          : "Henüz öneri yok. Oyuna ne ekleyelim, ilk fikri sen yaz!");
                RebuildFeedLayout();
                return;
            }

            _feedText.text = sb.ToString();
            RebuildFeedLayout();
        }

        private static string EscapeRich(string s)
        {
            return string.IsNullOrEmpty(s) ? string.Empty : s.Replace("<", "‹").Replace(">", "›");
        }

        private void SelectIdeaSubCategory(int idx)
        {
            _ideaSubCategory = Mathf.Clamp(idx, 0, 1);
            RefreshTexts();
        }

        private void UpdateCounter()
        {
            if (_counter == null || _input == null) return;
            _counter.text = $"{_input.text.Length}/{FeedbackService.MaxLength}";
        }

        private void Send()
        {
            if (_sending) return;
            FeedbackService svc = FeedbackService.Instance;
            if (svc == null)
            {
                SetStatus("feedback.error", "Gönderilemedi.");
                return;
            }

            bool isBugs = _activeBoard == BoardBugs;
            string category = isBugs ? "bug" : IdeaSubCategoryIds[_ideaSubCategory];
            string rawText = (_input != null ? _input.text : string.Empty).Trim();
            if (rawText.Length < FeedbackService.MinLength)
            {
                SetStatus("feedback.empty", "En az 5 karakter yaz.");
                return;
            }

            string payload = rawText;
            if (isBugs && _includeBugLocation)
            {
                string prefix = $"[{GetCurrentLocationTag()}] ";
                if (!payload.StartsWith("[", System.StringComparison.Ordinal))
                {
                    payload = prefix + payload;
                }
            }

            string senderName = _nameInput != null ? _nameInput.text : "Oyuncu";
            string sentKey = isBugs ? "feedback.bug_sent" : "feedback.sent";
            string sentFallback = isBugs ? "Bug bildirimin ulaştı! Birlikte düzelteceğiz, teşekkürler." : "Gönderildi! Teşekkürler.";

            FeedbackSubmitResult result = svc.Submit(category, payload, senderName, ok =>
            {
                _sending = false;
                if (_sendButton != null) _sendButton.interactable = true;
                SetStatus(ok ? sentKey : "feedback.queued", ok ? sentFallback : "Sıraya alındı.");
                RefreshTexts();
                if (ok) RefreshFeed();
            });

            switch (result)
            {
                case FeedbackSubmitResult.TooShort:
                    SetStatus("feedback.empty", "En az 5 karakter yaz.");
                    break;
                case FeedbackSubmitResult.TooSoon:
                    SetStatus("feedback.too_soon", "Yeni mesaj için biraz bekle.");
                    break;
                case FeedbackSubmitResult.Queued:
                    _input.text = string.Empty;
                    SetStatus("feedback.queued", "Çevrimdışı kaydedildi, bağlanınca gönderilecek.");
                    break;
                case FeedbackSubmitResult.Sent:
                    _input.text = string.Empty;
                    if (_status.text != LocalizationService.Tr(sentKey, sentFallback))
                    {
                        _sending = true;
                        _sendButton.interactable = false;
                        SetStatus("feedback.sending", "Gönderiliyor…");
                    }
                    break;
            }
            RefreshTexts();
        }

        private void SetStatus(string key, string fallback)
        {
            if (_status != null) _status.text = LocalizationService.Tr(key, fallback);
        }

        // ------------------------------------------------------------------ UI helpers

        private GameObject MakePanel(string name, Transform parent, Vector2 topPos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = topPos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = _sprite;
            img.type = _sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            return go;
        }

        private (Button, Text) MakeButton(string name, Transform parent, Vector2 topPos, Vector2 size, int fontSize)
        {
            GameObject go = MakePanel(name, parent, topPos, size, Inactive);
            Button b = go.AddComponent<Button>();
            b.targetGraphic = go.GetComponent<Image>();
            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(b, go.GetComponent<Image>());
            Text label = MakeStretchText("Label", go.transform, fontSize, FontStyle.Bold, OffWhite);
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = fontSize;
            RectTransform lrt = (RectTransform)label.transform;
            lrt.offsetMin = new Vector2(10f, 2f);
            lrt.offsetMax = new Vector2(-10f, -2f);
            return (b, label);
        }

        private (Button, Text) MakeRightAnchoredButton(string name, Transform parent, Vector2 pos, Vector2 size, int fontSize, Color bgColor, Color textColor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = _sprite;
            img.type = _sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = bgColor;
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            Button b = go.AddComponent<Button>();
            b.targetGraphic = img;
            UiButtonFeedback fb = go.AddComponent<UiButtonFeedback>();
            fb.Configure(b, img);
            Text label = MakeStretchText("Label", go.transform, fontSize, FontStyle.Bold, textColor);
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 11;
            label.resizeTextMaxSize = fontSize;
            RectTransform lrt = (RectTransform)label.transform;
            lrt.offsetMin = new Vector2(8f, 2f);
            lrt.offsetMax = new Vector2(-8f, -2f);
            return (b, label);
        }

        private Text MakeText(string name, Transform parent, int size, FontStyle style, Color color, TextAnchor anchor, Vector2 topPos, Vector2 boxSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = topPos;
            rt.sizeDelta = boxSize;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        private Text MakeAnchoredText(string name, Transform parent, int size, FontStyle style, Color color, TextAnchor anchor, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        private Text MakeStretchText(string name, Transform parent, int size, FontStyle style, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(14f, 8f);
            rt.offsetMax = new Vector2(-14f, -8f);
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }
    }
}
