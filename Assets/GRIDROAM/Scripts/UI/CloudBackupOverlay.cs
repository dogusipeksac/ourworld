using System;
using OurWorld.Core;
using OurWorld.Player;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Runtime-built "Bulut Yedek" (cloud backup) overlay opened from the phone's Stats tab:
    /// shows/copies the recovery code, triggers a manual backup and restores a save from a code
    /// typed on another device. Also hosts the startup "cloud copy is newer" restore prompt.
    /// </summary>
    public class CloudBackupOverlay : MonoBehaviour
    {
        public const int CanvasSortingOrder = 350;
        public static CloudBackupOverlay Instance { get; private set; }

        private GameObject _root;
        private GameObject _mainContent;
        private Button _closeBtn;
        private Text _title;
        private Text _statusLine;
        private Text _codeLabel;
        private Text _codeText;
        private Text _warnText;
        private Text _copyLbl;
        private Text _backupLbl;
        private Button _restoreOwnBtn;
        private Text _restoreOwnLbl;
        private Button _undoBtn;
        private Text _undoLbl;
        private Text _restoreHeader;
        private InputField _codeInput;
        private Text _codePlaceholder;
        private Text _fetchLbl;
        private Text _message;

        private GameObject _confirmPanel;
        private Text _confirmTitle;
        private Text _confirmBody;
        private Text _confirmYesLbl;
        private Text _confirmNoLbl;
        private Action _onConfirmYes;
        private Action _onConfirmNo;

        private bool _isOpen;
        private bool _busy;
        private CloudSaveService _boundService;

        public bool IsOpen => _isOpen;
        public bool CanClose => _closeBtn != null && _closeBtn.gameObject.activeSelf;

        public static CloudBackupOverlay EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_CloudBackupOverlay");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CloudBackupOverlay>();
            return Instance;
        }

        /// <summary>Called by <see cref="CloudSaveService"/> when another device saved a newer copy under this code.</summary>
        public static void ShowStartupRestorePrompt(CloudSaveSnapshot snap)
        {
            if (snap == null) return;
            CloudBackupOverlay o = EnsureInstance();
            o.Open(lockOpen: true);
            o.ShowConfirm(
                LocalizationService.Bi("Bulutta daha yeni bir kayıt var", "A newer cloud save was found"),
                DescribeSnapshot(snap) + "\n\n" + LocalizationService.Bi(
                    "Başka bir cihazda daha yeni ilerleme kaydedilmiş. Buluttakini yüklersen bu cihazdaki ilerleme onunla değişir.",
                    "Newer progress was saved on another device. Loading it replaces the progress on this device."),
                LocalizationService.Bi("Buluttakini Yükle", "Load Cloud Save"),
                LocalizationService.Bi("Bu Cihazdakini Koru", "Keep This Device"),
                () =>
                {
                    CloudSaveService svc = CloudSaveService.Instance;
                    bool ok = svc != null && svc.ApplyRestore(snap, null, "startup");
                    o.Open(false);
                    o.ShowRestoreResult(ok);
                },
                () =>
                {
                    CloudSaveService.Instance?.KeepLocalOverCloud(snap);
                    o.Close();
                });
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUi();
            _root.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_boundService != null) _boundService.OnStatusChanged -= RefreshStatus;
            if (_isOpen && PlayerModeController.Instance != null) PlayerModeController.Instance.SetModalLock(this, false);
            if (Instance == this) Instance = null;
        }

        public void Open(bool lockOpen = false)
        {
            if (_root == null) BuildUi();
            _isOpen = true;
            _root.SetActive(true);
            _confirmPanel.SetActive(false);
            _mainContent.SetActive(true);
            _closeBtn.gameObject.SetActive(!lockOpen);
            PlayerModeController.Instance?.SetModalLock(this, true);
            BindService();
            if (!lockOpen) CloudSaveService.Instance?.MarkCodeSeen();
            RefreshTexts();
            RefreshStatus();
            SetMessage(string.Empty, false);
        }

        public void Close()
        {
            if (!_isOpen) return;
            CloseImmediate();
        }

        private void CloseImmediate()
        {
            _isOpen = false;
            if (_root != null) _root.SetActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
        }

        private void Update()
        {
            if (!_isOpen) return;
            BindService();
        }

        private void BindService()
        {
            CloudSaveService svc = CloudSaveService.Instance;
            if (svc == _boundService) return;
            if (_boundService != null) _boundService.OnStatusChanged -= RefreshStatus;
            _boundService = svc;
            if (_boundService != null) _boundService.OnStatusChanged += RefreshStatus;
            RefreshStatus();
        }

        // ------------------------------------------------------------------ actions

        private void HandleCopy()
        {
            GameFeelAudio.PlayUiClick();
            CloudSaveService svc = CloudSaveService.Instance;
            if (svc == null) return;
            GUIUtility.systemCopyBuffer = svc.RecoveryCodeFormatted;
            AnalyticsService.LogEvent("cloud_code_copied");
            SetMessage(LocalizationService.Bi("Kod panoya kopyalandı. Güvenli bir yere not et.", "Code copied. Keep it somewhere safe."), false);
        }

        private void HandleBackupNow()
        {
            GameFeelAudio.PlayUiClick();
            CloudSaveService svc = CloudSaveService.Instance;
            if (svc == null || _busy) return;
            if (svc.IsProgressRegressed)
            {
                ShowConfirm(
                    LocalizationService.Bi("Buluttaki kayıt daha ileride", "The cloud save is further along"),
                    LocalizationService.Bi(
                        "Bu cihazdaki oyun, buluttaki yedekten çok daha az oynanmış görünüyor (yeni oyun başlatılmış olabilir).\nYedeklersen buluttaki ilerleme silinir.",
                        "This device's game has much less play time than the cloud backup (a new game may have been started).\nBacking up erases the cloud progress."),
                    LocalizationService.Bi("Yine de Yedekle", "Back Up Anyway"),
                    LocalizationService.Bi("Vazgeç", "Cancel"),
                    () => { ShowMain(); RunBackup(svc, true); },
                    ShowMain);
                return;
            }
            RunBackup(svc, false);
        }

        private void HandleRestoreOwn()
        {
            GameFeelAudio.PlayUiClick();
            CloudSaveService svc = CloudSaveService.Instance;
            if (svc == null || _busy) return;
            ShowConfirm(
                LocalizationService.Bi("Buluttaki ilerleme geri yüklensin mi?", "Restore the cloud progress?"),
                LocalizationService.Bi("Bu cihazdaki mevcut oyun, buluttaki son yedekle değiştirilecek.",
                                       "The current game on this device will be replaced by the latest cloud backup."),
                LocalizationService.Bi("Geri Yükle", "Restore"),
                LocalizationService.Bi("Vazgeç", "Cancel"),
                () =>
                {
                    ShowMain();
                    _busy = true;
                    SetMessage(LocalizationService.Bi("Bulut yedeği indiriliyor…", "Downloading cloud backup…"), false);
                    svc.RestoreOwnCloudCopy((ok, err) =>
                    {
                        _busy = false;
                        if (this == null) return;
                        if (ok) ShowRestoreResult(true);
                        else SetMessage(err ?? LocalizationService.Bi("Geri yükleme başarısız oldu.", "Restore failed."), true);
                    });
                },
                ShowMain);
        }

        private void HandleUndoRestore()
        {
            GameFeelAudio.PlayUiClick();
            CloudSaveService svc = CloudSaveService.Instance;
            if (svc == null || _busy) return;
            ShowConfirm(
                LocalizationService.Bi("Son geri yükleme geri alınsın mı?", "Undo the last restore?"),
                LocalizationService.Bi("Geri yüklemeden önce bu cihazda olan kayıt geri getirilecek ve buluta da o yedeklenecek.",
                                       "The save this device had before the restore comes back and will be backed up to the cloud."),
                LocalizationService.Bi("Geri Al", "Undo"),
                LocalizationService.Bi("Vazgeç", "Cancel"),
                () =>
                {
                    bool ok = svc.UndoLastRestore();
                    ShowMain();
                    if (ok) ShowRestoreResult(true);
                    else SetMessage(LocalizationService.Bi("Önceki kayıt geri getirilemedi.", "Could not bring back the previous save."), true);
                },
                ShowMain);
        }

        private void ShowRestoreResult(bool ok)
        {
            RefreshStatus();
            SetMessage(ok
                ? LocalizationService.Bi("Kayıt yüklendi. İlerlemen bu cihaza aktarıldı.", "Save restored to this device.")
                : LocalizationService.Bi("Geri yükleme başarısız oldu.", "Restore failed."), !ok);
        }

        private void ShowMain()
        {
            _confirmPanel.SetActive(false);
            _mainContent.SetActive(true);
            RefreshStatus();
        }

        private void RunBackup(CloudSaveService svc, bool overrideGuard)
        {
            _busy = true;
            SetMessage(LocalizationService.Bi("Yedekleniyor…", "Backing up…"), false);
            svc.BackupNow((ok, err) =>
            {
                _busy = false;
                if (this == null) return;
                SetMessage(ok ? LocalizationService.Bi("Yedek buluta yüklendi.", "Backup uploaded.") : (err ?? LocalizationService.Bi("Yedeklenemedi.", "Backup failed.")), !ok);
                RefreshStatus();
            }, overrideGuard);
        }

        private void HandleFetchByCode()
        {
            GameFeelAudio.PlayUiClick();
            CloudSaveService svc = CloudSaveService.Instance;
            if (svc == null || _busy) return;
            string typed = _codeInput != null ? _codeInput.text : string.Empty;
            string normalized = CloudSaveCodec.NormalizeCode(typed);
            if (normalized != null && normalized == svc.RecoveryCode)
            {
                SetMessage(LocalizationService.Bi("Bu zaten bu cihazın kodu.", "That is this device's own code."), true);
                return;
            }

            _busy = true;
            SetMessage(LocalizationService.Bi("Bulut yedeği aranıyor…", "Looking up cloud backup…"), false);
            svc.FetchByCode(typed, (snap, err) =>
            {
                _busy = false;
                if (this == null) return;
                if (snap == null)
                {
                    SetMessage(err ?? LocalizationService.Bi("Yedek bulunamadı.", "Backup not found."), true);
                    return;
                }

                SetMessage(string.Empty, false);
                ShowConfirm(
                    LocalizationService.Bi("Bu kayıt geri yüklensin mi?", "Restore this save?"),
                    DescribeSnapshot(snap) + "\n\n" + LocalizationService.Bi(
                        "Bu cihazdaki mevcut ilerleme silinip bu kayıtla değiştirilecek. Bundan sonra bu cihaz da aynı kodla yedeklenir.",
                        "The current progress on this device will be replaced. This device will keep backing up under the same code."),
                    LocalizationService.Bi("Geri Yükle", "Restore"),
                    LocalizationService.Bi("Vazgeç", "Cancel"),
                    () =>
                    {
                        bool ok = svc.ApplyRestore(snap, normalized, "recovery_code");
                        ShowMain();
                        ShowRestoreResult(ok);
                        if (ok && _codeInput != null) _codeInput.text = string.Empty;
                        RefreshTexts(); // the adopted code is now this device's code
                    },
                    ShowMain);
            });
        }

        private void ShowConfirm(string title, string body, string yes, string no, Action onYes, Action onNo)
        {
            _confirmTitle.text = title;
            _confirmBody.text = body;
            _confirmYesLbl.text = yes;
            _confirmNoLbl.text = no;
            _onConfirmYes = onYes;
            _onConfirmNo = onNo;
            _mainContent.SetActive(false);
            _confirmPanel.SetActive(true);
        }

        private static string DescribeSnapshot(CloudSaveSnapshot snap)
        {
            string when = snap.SavedAtUtc > DateTime.MinValue ? snap.SavedAtUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "?";
            int h = snap.PlaySeconds / 3600;
            int m = (snap.PlaySeconds % 3600) / 60;
            return LocalizationService.Bi(
                $"Kayıt zamanı: {when}\nBakiye: ₺ {snap.Money}  ·  Görev: {snap.Missions}  ·  Süre: {h}s {m:00}dk",
                $"Saved: {when}\nBalance: ₺ {snap.Money}  ·  Missions: {snap.Missions}  ·  Time: {h}h {m:00}m");
        }

        // ------------------------------------------------------------------ view

        private void RefreshTexts()
        {
            _title.text = LocalizationService.Bi("Bulut Yedek", "Cloud Backup");
            _codeLabel.text = LocalizationService.Bi("Kurtarma kodun", "Your recovery code");
            _warnText.text = LocalizationService.Bi("Bu kodu kimseyle paylaşma", "Never share this code");
            _copyLbl.text = LocalizationService.Bi("Kodu Kopyala", "Copy Code");
            _backupLbl.text = LocalizationService.Bi("Şimdi Yedekle", "Back Up Now");
            _restoreHeader.text = LocalizationService.Bi("Başka cihazdaki kaydı getir", "Bring a save from another device");
            _codePlaceholder.text = "XXXX-XXXX-XXXX-XXXX-XXXX";
            _fetchLbl.text = LocalizationService.Bi("Kodla Getir", "Fetch");
            _restoreOwnLbl.text = LocalizationService.Bi("Buluttakini Yükle", "Load Cloud Save");
            _undoLbl.text = LocalizationService.Bi("Geri Yüklemeyi Geri Al", "Undo Restore");
            CloudSaveService svc = CloudSaveService.Instance;
            _codeText.text = svc != null ? svc.RecoveryCodeFormatted : "—";
        }

        private void RefreshStatus()
        {
            if (_statusLine == null) return;
            _statusLine.text = BuildStatusText();
            CloudSaveService svc = CloudSaveService.Instance;
            if (_restoreOwnBtn != null) _restoreOwnBtn.gameObject.SetActive(svc != null && svc.IsProgressRegressed);
            if (_undoBtn != null) _undoBtn.gameObject.SetActive(svc != null && svc.CanUndoLastRestore);
        }

        /// <summary>Short status for the phone's Stats tab button as well.</summary>
        public static string BuildStatusText()
        {
            CloudSaveService svc = CloudSaveService.Instance;
            if (svc == null) return LocalizationService.Bi("Bulut yedeği başlatılıyor…", "Cloud backup starting…");
            DateTime last = svc.LastBackupUtc;
            string lastText = last > DateTime.MinValue
                ? LocalizationService.Bi("Son yedek: ", "Last backup: ") + last.ToLocalTime().ToString("dd.MM.yyyy HH:mm")
                : LocalizationService.Bi("Henüz yedek yok", "No backup yet");
            switch (svc.CurrentState)
            {
                case CloudSaveService.State.Unconfigured: return LocalizationService.Bi("Bulut yedeği bu sürümde kapalı.", "Cloud backup is off in this build.");
                case CloudSaveService.State.Offline: return LocalizationService.Bi("Çevrimdışı · yerel kayıt kullanılıyor · ", "Offline · using local save · ") + lastText;
                case CloudSaveService.State.Checking: return LocalizationService.Bi("Buluttaki kayıt kontrol ediliyor…", "Checking cloud save…");
                case CloudSaveService.State.AwaitingDecision: return LocalizationService.Bi("Bulutta daha yeni bir kayıt var.", "A newer cloud save is waiting.");
                case CloudSaveService.State.ProgressRegressed: return LocalizationService.Bi(
                    "Yeni oyun algılandı: buluttaki ileri kayıt korunuyor, otomatik yedek durdu.",
                    "New game detected: the further-along cloud save is protected, auto backup paused.");
                case CloudSaveService.State.Uploading: return LocalizationService.Bi("Yedekleniyor…", "Backing up…");
                case CloudSaveService.State.Error: return lastText + (string.IsNullOrEmpty(svc.LastError) ? string.Empty : " · " + svc.LastError);
                default: return lastText;
            }
        }

        private void SetMessage(string text, bool isError)
        {
            if (_message == null) return;
            _message.text = text ?? string.Empty;
            _message.color = isError ? OurWorldUiKit.AccentCoral : OurWorldUiKit.AccentTeal;
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasSortingOrder; // Above MainMenu (300), Store (320), FastTravel (340), below WhatsNew (900)
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            OurWorldUiKit.ApplyResponsiveScaler(scaler);
            gameObject.AddComponent<GraphicRaycaster>();

            _root = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(transform, false);
            Stretch((RectTransform)_root.transform);
            _root.GetComponent<Image>().color = OurWorldUiKit.Scrim;

            RectTransform safeHost = OurWorldUiKit.EnsureSafeAreaContainer(_root.transform);

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(safeHost, false);
            RectTransform crt = (RectTransform)card.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(920f, 640f);
            ResponsiveTabletLayout.FitModalToSafeArea(crt);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, 28f, -12f, 0.58f);
            OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentSky, 165f, 0.16f);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.BorderSubtle);

            _title = Top(OurWorldUiKit.CreateText("Title", card.transform, string.Empty, 28, FontStyle.Bold, OurWorldUiKit.TextPrimary), 110f, -26f, -120f, 38f);
            UiArt.IconAt(card.transform, OurWorldIconId.UiCloud, 72f, new Vector2(0f, 1f), new Vector2(26f, -22f));
            _statusLine = Top(OurWorldUiKit.CreateText("Status", card.transform, string.Empty, 17, FontStyle.Normal, OurWorldUiKit.TextSecondary), 110f, -66f, -120f, 26f);

            _closeBtn = OurWorldUiKit.CreateCircularIconButton("Btn_Close", card.transform, OurWorldUiKit.IconClose, 44f, 18f,
                OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle,
                () => { GameFeelAudio.PlayUiClick(); Close(); });
            RectTransform clRt = (RectTransform)_closeBtn.transform;
            clRt.anchorMin = clRt.anchorMax = clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-26f, -26f);

            // ---- main content
            _mainContent = new GameObject("Main", typeof(RectTransform));
            _mainContent.transform.SetParent(card.transform, false);
            Stretch((RectTransform)_mainContent.transform);
            Transform mc = _mainContent.transform;

            _codeLabel = Top(OurWorldUiKit.CreateText("CodeLabel", mc, string.Empty, 18, FontStyle.Normal, OurWorldUiKit.TextSecondary), 34f, -112f, -68f, 28f);

            GameObject codeBox = new GameObject("CodeBox", typeof(RectTransform), typeof(Image));
            codeBox.transform.SetParent(mc, false);
            OurWorldUiKit.ApplyRounded(codeBox.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceBg);
            Top((RectTransform)codeBox.transform, 34f, -146f, -68f, 72f);
            _codeText = OurWorldUiKit.CreateStretchText("Code", codeBox.transform, "—", 34, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, 12f, 4f);

            RectTransform row1 = Row(mc, -234f);
            OurWorldUiKit.CreatePillButton("Btn_CopyCode", row1, string.Empty, 20, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _copyLbl, HandleCopy);
            OurWorldUiKit.CreatePillButton("Btn_BackupNow", row1, string.Empty, 20, OurWorldUiKit.SurfaceActive, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal, out _backupLbl, HandleBackupNow);
            _restoreOwnBtn = OurWorldUiKit.CreatePillButton("Btn_RestoreOwn", row1, string.Empty, 18, OurWorldUiKit.AccentCoral, OurWorldUiKit.InkDark, Color.clear, out _restoreOwnLbl, HandleRestoreOwn);
            _undoBtn = OurWorldUiKit.CreatePillButton("Btn_UndoRestore", row1, string.Empty, 18, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _undoLbl, HandleUndoRestore);
            _restoreOwnBtn.gameObject.SetActive(false);
            _undoBtn.gameObject.SetActive(false);

            _warnText = Top(OurWorldUiKit.CreateText("Warn", mc, string.Empty, 16, FontStyle.Italic, OurWorldUiKit.TextMuted), 34f, -298f, -68f, 26f);

            OurWorldUiKit.AddDividerLine(mc, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(34f, -338f), new Vector2(-34f, -337f));

            _restoreHeader = Top(OurWorldUiKit.CreateText("RestoreHeader", mc, string.Empty, 20, FontStyle.Bold, OurWorldUiKit.TextPrimary), 34f, -352f, -68f, 30f);

            GameObject inputGo = new GameObject("CodeInput", typeof(RectTransform), typeof(Image));
            inputGo.transform.SetParent(mc, false);
            OurWorldUiKit.ApplyRounded(inputGo.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, OurWorldUiKit.SurfaceSoft);
            RectTransform irt = (RectTransform)inputGo.transform;
            irt.anchorMin = new Vector2(0f, 1f);
            irt.anchorMax = new Vector2(1f, 1f);
            irt.pivot = new Vector2(0f, 1f);
            irt.anchoredPosition = new Vector2(34f, -392f);
            irt.sizeDelta = new Vector2(-68f - 250f, 60f);
            _codeInput = inputGo.AddComponent<InputField>();
            _codeInput.targetGraphic = inputGo.GetComponent<Image>();
            Text inputText = OurWorldUiKit.CreateStretchText("Text", inputGo.transform, string.Empty, 24, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, 18f, 4f);
            inputText.supportRichText = false;
            _codePlaceholder = OurWorldUiKit.CreateStretchText("Placeholder", inputGo.transform, string.Empty, 22, FontStyle.Italic, OurWorldUiKit.TextMuted, TextAnchor.MiddleLeft, 18f, 4f);
            _codeInput.textComponent = inputText;
            _codeInput.placeholder = _codePlaceholder;
            _codeInput.characterLimit = 32;
            _codeInput.contentType = InputField.ContentType.Custom;
            _codeInput.characterValidation = InputField.CharacterValidation.None;
            _codeInput.keyboardType = TouchScreenKeyboardType.ASCIICapable;

            Button fetch = OurWorldUiKit.CreatePillButton("Btn_FetchByCode", mc, string.Empty, 20, OurWorldUiKit.AccentSky, OurWorldUiKit.InkDark, Color.clear, out _fetchLbl, HandleFetchByCode);
            RectTransform frt = (RectTransform)fetch.transform;
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(1f, 1f);
            frt.anchoredPosition = new Vector2(-34f, -392f);
            frt.sizeDelta = new Vector2(230f, 60f);

            _message = Top(OurWorldUiKit.CreateText("Message", mc, string.Empty, 18, FontStyle.Bold, OurWorldUiKit.AccentTeal, TextAnchor.MiddleCenter), 34f, -472f, -68f, 56f);
            _message.horizontalOverflow = HorizontalWrapMode.Wrap;

            Text privacy = Top(OurWorldUiKit.CreateText("Privacy", mc,
                LocalizationService.Bi("Yedek, anonim bir hesapla Firebase'de saklanır. İnternet yoksa oyun yerel kayıtla devam eder.",
                                       "Backups are stored on Firebase under an anonymous account. Offline, the game keeps using the local save."),
                15, FontStyle.Normal, OurWorldUiKit.TextMuted, TextAnchor.MiddleCenter), 34f, -560f, -68f, 44f);
            privacy.horizontalOverflow = HorizontalWrapMode.Wrap;

            // ---- confirm panel
            _confirmPanel = new GameObject("Confirm", typeof(RectTransform));
            _confirmPanel.transform.SetParent(card.transform, false);
            Stretch((RectTransform)_confirmPanel.transform);
            Transform cp = _confirmPanel.transform;
            _confirmTitle = Top(OurWorldUiKit.CreateText("ConfirmTitle", cp, string.Empty, 26, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter), 34f, -120f, -68f, 40f);
            _confirmBody = Top(OurWorldUiKit.CreateText("ConfirmBody", cp, string.Empty, 20, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.UpperCenter), 34f, -180f, -68f, 250f);
            _confirmBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            RectTransform row2 = Row(cp, -470f);
            OurWorldUiKit.CreatePillButton("Btn_ConfirmYes", row2, string.Empty, 20, OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _confirmYesLbl,
                () => { GameFeelAudio.PlayUiClick(); _onConfirmYes?.Invoke(); });
            OurWorldUiKit.CreatePillButton("Btn_ConfirmNo", row2, string.Empty, 20, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextSecondary, OurWorldUiKit.BorderSubtle, out _confirmNoLbl,
                () => { GameFeelAudio.PlayUiClick(); _onConfirmNo?.Invoke(); });
            _confirmPanel.SetActive(false);

            // Up to four pills can share a row (copy / backup / restore / undo): shrink text instead of clipping.
            Text[] pillLabels = { _copyLbl, _backupLbl, _restoreOwnLbl, _undoLbl, _fetchLbl, _confirmYesLbl, _confirmNoLbl };
            foreach (Text t in pillLabels) FitText(t);
            FitText(_codeText);
        }

        private static void FitText(Text t)
        {
            if (t == null) return;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = Mathf.Min(12, t.fontSize);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static T Top<T>(T component, float x, float y, float widthDelta, float height) where T : Component
        {
            RectTransform rt = component as RectTransform ?? component.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(widthDelta, height);
            return component;
        }

        private static RectTransform Row(Transform parent, float y)
        {
            GameObject row = new GameObject("Row", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rt = Top((RectTransform)row.transform, 34f, y, -68f, 56f);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return rt;
        }
    }
}
