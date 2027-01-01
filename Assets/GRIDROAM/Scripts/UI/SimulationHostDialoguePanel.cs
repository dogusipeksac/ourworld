using System;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.World;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace OurWorld.UI
{
    public sealed class SimulationHostConversationSpec
    {
        public SimulationHostNpc HostNpc;
        public Transform FallbackSpeaker;
        public string NpcName;
        public string RoleTr;
        public string RoleEn;
        public string BadgeTr;
        public string BadgeEn;
        public Color AccentColor = new Color(1f, 0.780f, 0.173f, 1f);
        public Sprite MedallionIcon;

        public bool IsCurrentlyActive;

        // Pre-start conversation
        public string GreetingTr;
        public string GreetingEn;
        public string WantStartChoiceTr;
        public string WantStartChoiceEn;
        public string PlayerWantStartLineTr;
        public string PlayerWantStartLineEn;
        public string AskHowChoiceTr;
        public string AskHowChoiceEn;
        public string PlayerAskHowLineTr;
        public string PlayerAskHowLineEn;
        public string BriefingTr;
        public string BriefingEn;
        public string ConfirmStartChoiceTr;
        public string ConfirmStartChoiceEn;
        public string PlayerConfirmLineTr;
        public string PlayerConfirmLineEn;
        public string StartSendOffTr;
        public string StartSendOffEn;

        // Pro tip / extra chat
        public string AskTipChoiceTr;
        public string AskTipChoiceEn;
        public string PlayerAskTipLineTr;
        public string PlayerAskTipLineEn;
        public string TipReplyTr;
        public string TipReplyEn;

        // Optional secondary shortcut (e.g. Valet Career Hub, Tuning & Dyno)
        public string SecondaryChoiceTr;
        public string SecondaryChoiceEn;
        public Action OnSecondaryAction;

        public Action OnStartConfirmed;

        // Active shift conversation
        public string ActiveGreetingTr;
        public string ActiveGreetingEn;
        public string EndActiveChoiceTr;
        public string EndActiveChoiceEn;
        public string PlayerEndActiveLineTr;
        public string PlayerEndActiveLineEn;
        public string ActiveFarewellTr;
        public string ActiveFarewellEn;
        public Action OnEndActive;
    }

    /// <summary>
    /// Interactive face-to-face job &amp; simulation host conversation overlay.
    /// Lets Deniz tell the NPC he wants to start working, hear a concise explanation of what to do,
    /// ask for tips or career/gear options, and then launch (or finish) the simulation naturally.
    /// </summary>
    public sealed class SimulationHostDialoguePanel : MonoBehaviour
    {
        public static SimulationHostDialoguePanel Instance { get; private set; }
        public static bool IsDialogueOpen => Instance != null && Instance.IsOpen;

        private enum DialogueStage
        {
            Initial = 0,
            Briefed = 1,
            ActiveShift = 2
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private Canvas _canvas;
        private UnityEngine.UI.GraphicRaycaster _raycaster;
        private GameObject _panelRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _cardShellRect;
        private UnityEngine.UI.Image _topGlow;
        private UnityEngine.UI.Image _cardBorder;
        private UnityEngine.UI.Image _medallionBg;
        private UnityEngine.UI.Image _medallionRing;
        private UnityEngine.UI.Image _medallionIcon;
        private UnityEngine.UI.Image _statusDot;
        private UnityEngine.UI.Image _statusPillBg;
        private UnityEngine.UI.Image _statusPillBorder;
        private UnityEngine.UI.Text _nameText;
        private UnityEngine.UI.Text _roleText;
        private UnityEngine.UI.Text _statusBadgeText;
        private GameObject _playerQuoteGo;
        private UnityEngine.UI.Text _playerQuoteText;
        private UnityEngine.UI.Text _bodyText;
        private readonly UnityEngine.UI.Button[] _choiceButtons = new UnityEngine.UI.Button[4];
        private readonly UnityEngine.UI.Text[] _choiceLabels = new UnityEngine.UI.Text[4];
        private readonly UnityEngine.UI.Image[] _choiceBgs = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Image[] _choiceBorders = new UnityEngine.UI.Image[4];
        private readonly UnityEngine.UI.Image[] _choiceDots = new UnityEngine.UI.Image[4];

        private SimulationHostConversationSpec _spec;
        private DialogueStage _stage;
        private float _openAnimT = 1f;
        private int _openedFrame = -1;

        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;
        public bool IsAwaitingStartConfirmation => IsOpen && _stage == DialogueStage.Briefed;

        private static bool En => LocalizationService.IsEnglish;

        public static SimulationHostDialoguePanel EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OurWorld_SimulationHostDialoguePanel");
            return go.AddComponent<SimulationHostDialoguePanel>();
        }

        public static void OpenConversation(SimulationHostConversationSpec spec)
        {
            if (spec == null) return;
            EnsureInstance().Open(spec);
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
            _panelRoot.SetActive(false);
            SetCanvasActive(false);
        }

        private void OnDestroy()
        {
            if (IsOpen && PlayerModeController.Instance != null)
            {
                PlayerModeController.Instance.SetModalLock(this, false);
            }
            if (Instance == this) Instance = null;
        }

        private void SetCanvasActive(bool active)
        {
            if (_canvas != null) _canvas.enabled = active;
            if (_raycaster != null) _raycaster.enabled = active;
        }

        public void Open(SimulationHostConversationSpec spec)
        {
            if (spec == null) return;
            if (SmartNpcInteractionPanel.Instance != null && SmartNpcInteractionPanel.Instance.IsOpen)
            {
                SmartNpcInteractionPanel.Instance.Close(withWave: false);
            }
            if (SimPanel.AnyOpen)
            {
                SimPanel.CloseCurrent();
            }

            EnsureEventSystem();

            _spec = spec;
            _stage = spec.IsCurrentlyActive ? DialogueStage.ActiveShift : DialogueStage.Initial;
            _openedFrame = Time.frameCount;
            _openAnimT = 0f;

            PlayerModeController mode = PlayerModeController.Instance;
            Vector3 playerPos = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
            Transform speaker = ResolveSpeakerTransform();

            // Orient Deniz and the host NPC toward each other for a real face-to-face chat.
            if (mode != null && mode.CurrentMode == ControlMode.OnFoot && mode.FootController != null && speaker != null)
            {
                Vector3 toNpc = speaker.position - playerPos;
                toNpc.y = 0f;
                if (toNpc.sqrMagnitude > 0.04f)
                {
                    mode.FootController.transform.rotation = Quaternion.LookRotation(toNpc.normalized, Vector3.up);
                }
                mode.FootController.Humanoid?.PlayWave();
            }

            if (spec.HostNpc != null)
            {
                spec.HostNpc.FaceAndTalkToPlayer(playerPos, 3.8f);
            }

            SetCanvasActive(true);
            _panelRoot.SetActive(true);
            _canvasGroup.alpha = 0f;
            if (_cardShellRect != null) _cardShellRect.localScale = Vector3.one * 0.94f;

            mode?.SetModalLock(this, true);
            GameFeelAudio.PlayUiClick();

            string initialNpcLine = spec.IsCurrentlyActive
                ? Pick(spec.ActiveGreetingTr, spec.ActiveGreetingEn, "Vardiya devam ediyor Deniz. Nasıl gidiyor, bir isteğin var mı?", "Your shift is underway, Deniz. How's it going?")
                : Pick(spec.GreetingTr, spec.GreetingEn, "Hoş geldin Deniz! Çalışmaya mı geldin?", "Welcome, Deniz! Here to get started?");

            RefreshView(playerSpokenLine: null, npcSpokenLine: initialNpcLine);
        }

        public void Close(bool withWave = false)
        {
            if (!IsOpen) return;

            SimulationHostConversationSpec closingSpec = _spec;
            if (withWave && closingSpec != null)
            {
                string bye = En ? "Good luck, see you around!" : "Kolay gelsin, görüşmek üzere!";
                if (closingSpec.HostNpc != null)
                {
                    closingSpec.HostNpc.WaveAndSay(bye, 2.8f);
                }
                else if (closingSpec.FallbackSpeaker != null)
                {
                    NpcSpeechBubbleManager.Say(closingSpec.FallbackSpeaker, closingSpec.NpcName, bye, 2.8f, NpcBubbleMood.Friendly, 2.05f);
                }
                PlayerModeController.Instance?.FootController?.Humanoid?.PlayWave();
            }

            _panelRoot.SetActive(false);
            SetCanvasActive(false);
            PlayerModeController.Instance?.SetModalLock(this, false);
            GameFeelAudio.PlayUiClick();
        }

        /// <summary>Advances the primary choice step (used by keyboard 1 and automated playtests).</summary>
        public void SelectChoice(int index)
        {
            if (!IsOpen || index < 0 || index >= 4) return;
            OnChoiceClicked(index);
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (_openAnimT < 1f)
            {
                _openAnimT = Mathf.MoveTowards(_openAnimT, 1f, Time.unscaledDeltaTime * 6.0f);
                float ease = 1f - Mathf.Pow(1f - _openAnimT, 3f);
                if (_canvasGroup != null) _canvasGroup.alpha = ease;
                if (_cardShellRect != null)
                {
                    float fit = ResponsiveTabletLayout.ComputeModalFitScale(_cardShellRect);
                    _cardShellRect.localScale = Vector3.one * (Mathf.Lerp(0.94f, 1f, ease) * fit);
                }
            }

            if (Time.frameCount == _openedFrame) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(withWave: false); return; }
            if (kb.digit1Key.wasPressedThisFrame) OnChoiceClicked(0);
            else if (kb.digit2Key.wasPressedThisFrame) OnChoiceClicked(1);
            else if (kb.digit3Key.wasPressedThisFrame) OnChoiceClicked(2);
            else if (kb.digit4Key.wasPressedThisFrame) OnChoiceClicked(3);
        }

        private void OnChoiceClicked(int index)
        {
            if (_spec == null) { Close(false); return; }
            GameFeelAudio.PlayUiClick();

            switch (_stage)
            {
                case DialogueStage.Initial:
                    HandleInitialChoice(index);
                    break;
                case DialogueStage.Briefed:
                    HandleBriefedChoice(index);
                    break;
                case DialogueStage.ActiveShift:
                    HandleActiveShiftChoice(index);
                    break;
            }
        }

        private void HandleInitialChoice(int index)
        {
            if (index == 0)
            {
                // Deniz says "İşe başlamak istiyorum", NPC explains concisely what to do, then offers 1-tap start!
                string denizLine = Pick(
                    _spec.PlayerWantStartLineTr,
                    _spec.PlayerWantStartLineEn,
                    "Merhaba, işe başlamak istiyorum. Kısaca ne yapmam gerekiyor?",
                    "Hi there, I'd like to start working. What do I need to do?");
                string briefing = Pick(
                    _spec.BriefingTr,
                    _spec.BriefingEn,
                    "Görev yerindeki talimatları takip edip işini özenle tamamla. Hazırsan hemen başlayalım!",
                    "Follow the instructions on site and do a clean job. Ready whenever you are!");

                _stage = DialogueStage.Briefed;
                AnimateExchange(denizLine, briefing);
                RefreshView(denizLine, briefing);
                return;
            }

            if (index == 1)
            {
                string denizAsk = Pick(
                    _spec.PlayerAskHowLineTr,
                    _spec.PlayerAskHowLineEn,
                    "Burada işler nasıl yürüyor, ne yapmam lazım?",
                    "How do things work here? What should I do?");
                string briefing = Pick(
                    _spec.BriefingTr,
                    _spec.BriefingEn,
                    "Görev yerindeki adımları sırayla tamamlayarak kazanç sağlarsın.",
                    "Complete the steps carefully to earn pay and bonuses.");

                _stage = DialogueStage.Briefed;
                AnimateExchange(denizAsk, briefing);
                RefreshView(denizAsk, briefing);
                return;
            }

            if (index == 2)
            {
                if (_spec.OnSecondaryAction != null)
                {
                    Action secondary = _spec.OnSecondaryAction;
                    Close(withWave: false);
                    secondary.Invoke();
                    return;
                }

                string denizTip = Pick(
                    _spec.PlayerAskTipLineTr,
                    _spec.PlayerAskTipLineEn,
                    "Daha iyi kazanmak için bir püf noktası var mı?",
                    "Any pro tips for earning more here?");
                string tipReply = Pick(
                    _spec.TipReplyTr,
                    _spec.TipReplyEn,
                    "Hızlı ama hatasız çalışırsan hem bahşişin hem de kariyer puanın çok daha hızlı artar!",
                    "Work quickly without mistakes to maximize both your tips and career XP!");

                AnimateExchange(denizTip, tipReply);
                RefreshView(denizTip, tipReply);
                return;
            }

            Close(withWave: true);
        }

        private void HandleBriefedChoice(int index)
        {
            if (index == 0)
            {
                SimulationHostConversationSpec confirmedSpec = _spec;
                string playerConfirm = Pick(
                    confirmedSpec.PlayerConfirmLineTr,
                    confirmedSpec.PlayerConfirmLineEn,
                    "Anlaştık, hemen başlıyorum!",
                    "Got it, let's get started!");
                string sendOff = Pick(
                    confirmedSpec.StartSendOffTr,
                    confirmedSpec.StartSendOffEn,
                    "Haydi iş başına Deniz, kolay gelsin!",
                    "All yours Deniz, good luck out there!");

                SpeakPlayerBubble(playerConfirm, 2.4f);
                SpeakNpcBubble(confirmedSpec, sendOff, 3.6f, NpcBubbleMood.Mission);

                Action onStart = confirmedSpec.OnStartConfirmed;
                Close(withWave: false);
                onStart?.Invoke();
                return;
            }

            if (index == 1)
            {
                string denizTip = Pick(
                    _spec.PlayerAskTipLineTr,
                    _spec.PlayerAskTipLineEn,
                    "Dikkat etmem gereken bir püf noktası var mı?",
                    "Anything special I should watch out for?");
                string tipReply = Pick(
                    _spec.TipReplyTr,
                    _spec.TipReplyEn,
                    "Temiz ve dikkatli çalışırsan hem müşteriler memnun kalır hem kazancın katlanır. Hazırsan başlayalım!",
                    "Stay clean and careful — happy customers mean bigger payouts. Ready to start?");

                AnimateExchange(denizTip, tipReply);
                RefreshView(denizTip, tipReply);
                return;
            }

            if (index == 2)
            {
                if (_spec.OnSecondaryAction != null)
                {
                    Action secondary = _spec.OnSecondaryAction;
                    Close(withWave: false);
                    secondary.Invoke();
                    return;
                }

                string denizRepeat = En ? "Could you repeat the main steps?" : "Yapmam gerekeni kısaca tekrar söyler misin?";
                string briefing = Pick(_spec.BriefingTr, _spec.BriefingEn, "", "");
                AnimateExchange(denizRepeat, briefing);
                RefreshView(denizRepeat, briefing);
                return;
            }

            Close(withWave: true);
        }

        private void HandleActiveShiftChoice(int index)
        {
            if (index == 0)
            {
                SimulationHostConversationSpec activeSpec = _spec;
                string playerEnd = Pick(
                    activeSpec.PlayerEndActiveLineTr,
                    activeSpec.PlayerEndActiveLineEn,
                    "Şimdilik vardiyayı tamamlamak istiyorum.",
                    "I'd like to wrap up my shift for now.");
                string farewell = Pick(
                    activeSpec.ActiveFarewellTr,
                    activeSpec.ActiveFarewellEn,
                    "Eline sağlık Deniz! İstediğin zaman yine beklerim.",
                    "Great work Deniz! Come back whenever you want another shift.");

                SpeakPlayerBubble(playerEnd, 2.4f);
                SpeakNpcBubble(activeSpec, farewell, 3.4f, NpcBubbleMood.Friendly);

                Action onEnd = activeSpec.OnEndActive;
                Close(withWave: false);
                onEnd?.Invoke();
                return;
            }

            if (index == 1)
            {
                string denizRemind = En ? "Remind me briefly what I need to do." : "Yapmam gerekeni kısaca hatırlatır mısın?";
                string briefing = Pick(_spec.BriefingTr, _spec.BriefingEn, "", "");
                AnimateExchange(denizRemind, briefing);
                RefreshView(denizRemind, briefing);
                return;
            }

            if (index == 2)
            {
                if (_spec.OnSecondaryAction != null)
                {
                    Action secondary = _spec.OnSecondaryAction;
                    Close(withWave: false);
                    secondary.Invoke();
                    return;
                }

                string denizTip = En ? "Any quick tip for this shift?" : "Bu vardiya için bir tüyon var mı?";
                string tip = Pick(_spec.TipReplyTr, _spec.TipReplyEn, "", "");
                AnimateExchange(denizTip, tip);
                RefreshView(denizTip, tip);
                return;
            }

            Close(withWave: true);
        }

        private void AnimateExchange(string playerLine, string npcLine)
        {
            PlayerModeController mode = PlayerModeController.Instance;
            Vector3 playerPos = mode != null ? mode.ActiveWorldPosition : Vector3.zero;
            if (mode != null && mode.FootController != null)
            {
                mode.FootController.Humanoid?.SetTalking(true, 1.8f);
            }
            if (_spec?.HostNpc != null)
            {
                _spec.HostNpc.FaceAndTalkToPlayer(playerPos, 3.8f);
            }
        }

        private static void SpeakPlayerBubble(string line, float duration)
        {
            PlayerFootController foot = PlayerModeController.Instance?.FootController;
            if (foot == null || string.IsNullOrWhiteSpace(line)) return;
            foot.Humanoid?.PlayWave();
            NpcSpeechBubbleManager.Say(foot.transform, "Deniz", line, duration, NpcBubbleMood.Friendly, 2.02f);
        }

        private static void SpeakNpcBubble(SimulationHostConversationSpec spec, string line, float duration, NpcBubbleMood mood)
        {
            if (spec == null || string.IsNullOrWhiteSpace(line)) return;
            if (spec.HostNpc != null)
            {
                spec.HostNpc.WaveAndSay(line, duration, mood);
            }
            else if (spec.FallbackSpeaker != null)
            {
                NpcSpeechBubbleManager.Say(spec.FallbackSpeaker, spec.NpcName, line, duration, mood, 2.08f);
            }
        }

        private Transform ResolveSpeakerTransform()
        {
            if (_spec == null) return null;
            if (_spec.HostNpc != null) return _spec.HostNpc.transform;
            return _spec.FallbackSpeaker;
        }

        private void RefreshView(string playerSpokenLine, string npcSpokenLine)
        {
            if (_spec == null) return;
            bool en = En;

            _nameText.text = string.IsNullOrWhiteSpace(_spec.NpcName)
                ? (en ? "Coordinator" : "Sorumlu")
                : _spec.NpcName;
            _roleText.text = Pick(_spec.RoleTr, _spec.RoleEn, "Görev Sorumlusu", "Site Coordinator");

            Color accent = _spec.AccentColor.a > 0.05f ? _spec.AccentColor : OurWorldUiKit.AccentGold;
            if (_stage == DialogueStage.ActiveShift) accent = OurWorldUiKit.AccentTeal;

            _statusBadgeText.text = _stage == DialogueStage.ActiveShift
                ? (en ? "● SHIFT ACTIVE" : "● VARDİYA AKTİF")
                : Pick(_spec.BadgeTr, _spec.BadgeEn, "● HAZIR", "● READY");

            if (_topGlow != null) _topGlow.color = new Color(accent.r, accent.g, accent.b, 0.17f);
            if (_cardBorder != null) _cardBorder.color = Color.Lerp(OurWorldUiKit.BorderSubtle, accent, 0.32f);
            if (_medallionBg != null) _medallionBg.color = new Color(accent.r, accent.g, accent.b, 0.18f);
            if (_medallionRing != null) _medallionRing.color = new Color(accent.r, accent.g, accent.b, 0.56f);
            if (_medallionIcon != null)
            {
                _medallionIcon.sprite = _spec.MedallionIcon != null ? _spec.MedallionIcon : OurWorldUiKit.IconCommunity;
                _medallionIcon.color = accent;
            }
            if (_statusDot != null) _statusDot.color = accent;
            if (_statusPillBg != null) _statusPillBg.color = new Color(accent.r, accent.g, accent.b, 0.15f);
            if (_statusPillBorder != null) _statusPillBorder.color = new Color(accent.r, accent.g, accent.b, 0.42f);
            if (_statusBadgeText != null) _statusBadgeText.color = accent;

            bool hasPlayerQuote = !string.IsNullOrWhiteSpace(playerSpokenLine);
            _playerQuoteGo.SetActive(hasPlayerQuote);
            if (hasPlayerQuote)
            {
                _playerQuoteText.text = $"Deniz: \"{playerSpokenLine}\"";
            }

            RectTransform bodyRt = _bodyText.rectTransform;
            bodyRt.anchoredPosition = new Vector2(0f, hasPlayerQuote ? -148f : -108f);
            bodyRt.sizeDelta = new Vector2(-64f, hasPlayerQuote ? 96f : 132f);
            _bodyText.text = npcSpokenLine ?? string.Empty;

            bool hasSecondary = _spec.OnSecondaryAction != null &&
                                (!string.IsNullOrWhiteSpace(_spec.SecondaryChoiceTr) || !string.IsNullOrWhiteSpace(_spec.SecondaryChoiceEn));

            if (_stage == DialogueStage.Initial)
            {
                StyleChoice(0,
                    Pick(_spec.WantStartChoiceTr, _spec.WantStartChoiceEn, "1. İşe başlamak istiyorum", "1. I'd like to start working"),
                    OurWorldUiKit.AccentGold, Color.clear, OurWorldUiKit.InkDark, OurWorldUiKit.InkDark);

                StyleChoice(1,
                    Pick(_spec.AskHowChoiceTr, _spec.AskHowChoiceEn, "2. Ne yapmam gerekiyor? Kısaca anlat", "2. What do I need to do? Explain briefly"),
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal);

                StyleChoice(2,
                    hasSecondary
                        ? Pick(_spec.SecondaryChoiceTr, _spec.SecondaryChoiceEn, "3. Ekipman & Kariyer", "3. Gear & Career")
                        : Pick(_spec.AskTipChoiceTr, _spec.AskTipChoiceEn, "3. Kazanç ve püf noktası nedir?", "3. How's the pay & any pro tips?"),
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentSky);

                StyleChoice(3,
                    en ? "4. Take care, maybe later" : "4. Kolay gelsin, sonra uğrarım",
                    new Color(0.076f, 0.203f, 0.309f, 0.92f), OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextSecondary, OurWorldUiKit.TextMuted);
            }
            else if (_stage == DialogueStage.Briefed)
            {
                StyleChoice(0,
                    Pick(_spec.ConfirmStartChoiceTr, _spec.ConfirmStartChoiceEn, "1. Anlaştık, hemen başlayalım! ▶", "1. Got it, let's start right away! ▶"),
                    OurWorldUiKit.AccentTeal, Color.clear, OurWorldUiKit.InkDark, OurWorldUiKit.InkDark);

                StyleChoice(1,
                    Pick(_spec.AskTipChoiceTr, _spec.AskTipChoiceEn, "2. Dikkat etmem gereken bir püf noktası var mı?", "2. Any pro tip I should keep in mind?"),
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentGold);

                StyleChoice(2,
                    hasSecondary
                        ? Pick(_spec.SecondaryChoiceTr, _spec.SecondaryChoiceEn, "3. Ekipman & Kariyer", "3. Gear & Career")
                        : (en ? "3. Repeat the job summary" : "3. Görevi kısaca tekrar özetle"),
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentSky);

                StyleChoice(3,
                    en ? "4. Not right now, see you later" : "4. Şimdilik kalsın, sonra görüşürüz",
                    new Color(0.076f, 0.203f, 0.309f, 0.92f), OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextSecondary, OurWorldUiKit.TextMuted);
            }
            else
            {
                StyleChoice(0,
                    Pick(_spec.EndActiveChoiceTr, _spec.EndActiveChoiceEn, "1. Vardiyayı bitirmek istiyorum", "1. I want to end my shift"),
                    OurWorldUiKit.AccentCoral, Color.clear, OurWorldUiKit.InkDark, OurWorldUiKit.InkDark);

                StyleChoice(1,
                    en ? "2. Remind me what to do" : "2. Yapmam gerekeni kısaca hatırlat",
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentTeal);

                StyleChoice(2,
                    hasSecondary
                        ? Pick(_spec.SecondaryChoiceTr, _spec.SecondaryChoiceEn, "3. Ekipman & Kariyer", "3. Gear & Career")
                        : (en ? "3. Quick pro tip for this job" : "3. Bu işin püf noktası neydi?"),
                    OurWorldUiKit.SurfaceBg, OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextPrimary, OurWorldUiKit.AccentGold);

                StyleChoice(3,
                    en ? "4. Keep working!" : "4. Çalışmaya devam ediyorum!",
                    new Color(0.076f, 0.203f, 0.309f, 0.92f), OurWorldUiKit.BorderSubtle, OurWorldUiKit.TextSecondary, OurWorldUiKit.TextMuted);
            }
        }

        private void StyleChoice(int index, string label, Color bg, Color border, Color textCol, Color dotCol)
        {
            _choiceLabels[index].text = label;
            _choiceLabels[index].color = textCol;
            _choiceBgs[index].color = bg;
            _choiceBorders[index].color = border;
            _choiceBorders[index].gameObject.SetActive(border.a > 0.01f);
            _choiceDots[index].color = dotCol;
        }

        private static string Pick(string tr, string en, string fallbackTr, string fallbackEn)
        {
            if (En)
            {
                return !string.IsNullOrWhiteSpace(en) ? en : (!string.IsNullOrWhiteSpace(tr) ? tr : fallbackEn);
            }
            return !string.IsNullOrWhiteSpace(tr) ? tr : fallbackTr;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            DontDestroyOnLoad(es);
        }

        private void BuildUi()
        {
            OurWorldUiKit.EnsureInitialized();

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 148;

            UnityEngine.UI.CanvasScaler scaler = gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _raycaster = gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            Font uiFont = OurWorldUiKit.DefaultFont;

            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(transform);

            _panelRoot = new GameObject("SimHostDialogueRoot", typeof(RectTransform), typeof(CanvasGroup));
            _panelRoot.transform.SetParent(safe, false);
            _canvasGroup = _panelRoot.GetComponent<CanvasGroup>();
            RectTransform rootRt = (RectTransform)_panelRoot.transform;
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            GameObject scrim = new GameObject("BottomScrim", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            scrim.transform.SetParent(_panelRoot.transform, false);
            RectTransform srt = (RectTransform)scrim.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.56f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            UnityEngine.UI.Image scrimImg = scrim.GetComponent<UnityEngine.UI.Image>();
            scrimImg.sprite = OurWorldUiKit.TopGlowSprite;
            scrimImg.color = new Color(0.02f, 0.035f, 0.065f, 0.64f);
            scrimImg.raycastTarget = false;
            srt.localRotation = Quaternion.Euler(0f, 0f, 180f);

            GameObject card = new GameObject("SimHostDialogueCard", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            card.transform.SetParent(_panelRoot.transform, false);
            _cardShellRect = (RectTransform)card.transform;
            _cardShellRect.anchorMin = new Vector2(0.5f, 0f);
            _cardShellRect.anchorMax = new Vector2(0.5f, 0f);
            _cardShellRect.pivot = new Vector2(0.5f, 0f);
            _cardShellRect.anchoredPosition = new Vector2(0f, 28f);
            _cardShellRect.sizeDelta = new Vector2(1110f, 444f);

            OurWorldUiKit.ApplyRounded(card.GetComponent<UnityEngine.UI.Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(card.transform, spread: 28f, offsetY: -12f, alpha: 0.60f);
            _topGlow = OurWorldUiKit.AddSoftTopGlow(card.transform, OurWorldUiKit.AccentGold, heightPx: 165f, alpha: 0.16f);
            _cardBorder = OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.CardOutlineSprite, OurWorldUiKit.BorderSubtle);

            // Header Medallion + NPC Name + Role
            GameObject medGo = new GameObject("HostMedallion", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            medGo.transform.SetParent(card.transform, false);
            RectTransform medRt = (RectTransform)medGo.transform;
            medRt.anchorMin = medRt.anchorMax = new Vector2(0f, 1f);
            medRt.pivot = new Vector2(0f, 1f);
            medRt.anchoredPosition = new Vector2(30f, -20f);
            medRt.sizeDelta = new Vector2(62f, 62f);
            _medallionBg = medGo.GetComponent<UnityEngine.UI.Image>();
            _medallionBg.sprite = OurWorldUiKit.CircleSprite;
            _medallionBg.color = new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.18f);
            _medallionBg.raycastTarget = false;
            _medallionRing = OurWorldUiKit.AddHairlineBorder(medGo.transform, OurWorldUiKit.CircleOutlineSprite,
                new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.52f));
            _medallionIcon = OurWorldUiKit.AddIcon("MedallionIcon", medGo.transform, OurWorldUiKit.IconCommunity, 30f, OurWorldUiKit.AccentGold);

            _nameText = CreateLabel("HostName", card.transform, OurWorldUiKit.DisplayFont, 29, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            SetTopLeftRect(_nameText.rectTransform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(106f, -18f), new Vector2(0f, 38f));

            _roleText = CreateLabel("HostRole", card.transform, uiFont, 18, FontStyle.Bold, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft);
            SetTopLeftRect(_roleText.rectTransform, new Vector2(0f, 1f), new Vector2(0.66f, 1f), new Vector2(106f, -54f), new Vector2(0f, 26f));

            // Header Right Status / Pay Pill + Close Button
            GameObject badgeBg = new GameObject("SimStatusPill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            badgeBg.transform.SetParent(card.transform, false);
            RectTransform brt = (RectTransform)badgeBg.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(-88f, -28f);
            brt.sizeDelta = new Vector2(262f, 40f);
            _statusPillBg = OurWorldUiKit.ApplyRounded(badgeBg.GetComponent<UnityEngine.UI.Image>(), OurWorldUiKit.PillSprite,
                new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.15f));
            _statusPillBg.raycastTarget = false;
            _statusPillBorder = OurWorldUiKit.AddHairlineBorder(badgeBg.transform, OurWorldUiKit.PillOutlineSprite,
                new Color(OurWorldUiKit.AccentGold.r, OurWorldUiKit.AccentGold.g, OurWorldUiKit.AccentGold.b, 0.40f));

            GameObject dotGo = new GameObject("LiveDot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            dotGo.transform.SetParent(badgeBg.transform, false);
            RectTransform drt = (RectTransform)dotGo.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0f, 0.5f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = new Vector2(18f, 0f);
            drt.sizeDelta = new Vector2(9f, 9f);
            _statusDot = dotGo.GetComponent<UnityEngine.UI.Image>();
            _statusDot.sprite = OurWorldUiKit.CircleSprite;
            _statusDot.color = OurWorldUiKit.AccentGold;
            _statusDot.raycastTarget = false;

            _statusBadgeText = CreateLabel("StatusLabel", badgeBg.transform, uiFont, 16, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            _statusBadgeText.rectTransform.anchorMin = Vector2.zero;
            _statusBadgeText.rectTransform.anchorMax = Vector2.one;
            _statusBadgeText.rectTransform.offsetMin = new Vector2(26f, 2f);
            _statusBadgeText.rectTransform.offsetMax = new Vector2(-12f, -2f);
            _statusBadgeText.resizeTextForBestFit = true;
            _statusBadgeText.resizeTextMinSize = 12;
            _statusBadgeText.resizeTextMaxSize = 16;

            UnityEngine.UI.Button closeBtn = OurWorldUiKit.CreateCircularIconButton(
                "Btn_SimHostClose", card.transform, OurWorldUiKit.IconClose,
                diameter: 44f, iconSize: 17f,
                bgColor: new Color(0.104f, 0.266f, 0.396f, 0.92f),
                iconColor: OurWorldUiKit.TextSecondary,
                borderColor: OurWorldUiKit.BorderSubtle,
                onClick: () => Close(withWave: false));
            RectTransform xrt = (RectTransform)closeBtn.transform;
            xrt.anchorMin = xrt.anchorMax = new Vector2(1f, 1f);
            xrt.pivot = new Vector2(1f, 1f);
            xrt.anchoredPosition = new Vector2(-28f, -26f);

            OurWorldUiKit.AddDividerLine(card.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(30f, -94f), new Vector2(-30f, -92.5f),
                OurWorldUiKit.Divider);

            // Deniz's Spoken Quote Pill
            _playerQuoteGo = new GameObject("DenizQuotePill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            _playerQuoteGo.transform.SetParent(card.transform, false);
            RectTransform pqRt = (RectTransform)_playerQuoteGo.transform;
            pqRt.anchorMin = new Vector2(0f, 1f);
            pqRt.anchorMax = new Vector2(1f, 1f);
            pqRt.pivot = new Vector2(0.5f, 1f);
            pqRt.anchoredPosition = new Vector2(0f, -103f);
            pqRt.sizeDelta = new Vector2(-60f, 36f);
            UnityEngine.UI.Image pqBg = OurWorldUiKit.ApplyRounded(_playerQuoteGo.GetComponent<UnityEngine.UI.Image>(), OurWorldUiKit.PillSprite,
                new Color(OurWorldUiKit.AccentTeal.r, OurWorldUiKit.AccentTeal.g, OurWorldUiKit.AccentTeal.b, 0.15f));
            pqBg.raycastTarget = false;
            OurWorldUiKit.AddHairlineBorder(_playerQuoteGo.transform, OurWorldUiKit.PillOutlineSprite,
                new Color(OurWorldUiKit.AccentTeal.r, OurWorldUiKit.AccentTeal.g, OurWorldUiKit.AccentTeal.b, 0.38f));
            _playerQuoteText = CreateLabel("DenizQuoteText", _playerQuoteGo.transform, uiFont, 16, FontStyle.Italic, OurWorldUiKit.AccentTeal, TextAnchor.MiddleLeft);
            _playerQuoteText.rectTransform.anchorMin = Vector2.zero;
            _playerQuoteText.rectTransform.anchorMax = Vector2.one;
            _playerQuoteText.rectTransform.offsetMin = new Vector2(18f, 2f);
            _playerQuoteText.rectTransform.offsetMax = new Vector2(-18f, -2f);
            _playerQuoteText.resizeTextForBestFit = true;
            _playerQuoteText.resizeTextMinSize = 12;
            _playerQuoteText.resizeTextMaxSize = 16;
            _playerQuoteGo.SetActive(false);

            // NPC Spoken Response Body
            _bodyText = CreateLabel("NpcDialogueBody", card.transform, uiFont, 22, FontStyle.Normal, OurWorldUiKit.TextPrimary, TextAnchor.UpperLeft);
            RectTransform bodyRt = _bodyText.rectTransform;
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.anchoredPosition = new Vector2(0f, -108f);
            bodyRt.sizeDelta = new Vector2(-64f, 132f);
            _bodyText.lineSpacing = 1.24f;
            _bodyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bodyText.verticalOverflow = VerticalWrapMode.Truncate;
            _bodyText.resizeTextForBestFit = true;
            _bodyText.resizeTextMinSize = 16;
            _bodyText.resizeTextMaxSize = 22;

            OurWorldUiKit.AddDividerLine(card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(30f, 172f), new Vector2(-30f, 173.5f),
                OurWorldUiKit.Divider);

            // 2x2 Choice Grid
            GameObject gridGo = new GameObject("SimHostChoiceGrid", typeof(RectTransform), typeof(UnityEngine.UI.GridLayoutGroup));
            gridGo.transform.SetParent(card.transform, false);
            RectTransform grt = (RectTransform)gridGo.transform;
            grt.anchorMin = new Vector2(0f, 0f);
            grt.anchorMax = new Vector2(1f, 0f);
            grt.pivot = new Vector2(0.5f, 0f);
            grt.anchoredPosition = new Vector2(0f, 22f);
            grt.sizeDelta = new Vector2(-60f, 136f);

            UnityEngine.UI.GridLayoutGroup glg = gridGo.GetComponent<UnityEngine.UI.GridLayoutGroup>();
            glg.cellSize = new Vector2(516f, 60f);
            glg.spacing = new Vector2(18f, 14f);
            glg.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;

            for (int i = 0; i < 4; i++)
            {
                int choiceIdx = i;
                GameObject btnGo = new GameObject($"SimHostChoice_{i + 1}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                btnGo.transform.SetParent(gridGo.transform, false);
                UnityEngine.UI.Image img = OurWorldUiKit.ApplyRounded(btnGo.GetComponent<UnityEngine.UI.Image>(), OurWorldUiKit.PillSprite, OurWorldUiKit.SurfaceBg);
                UnityEngine.UI.Image border = OurWorldUiKit.AddHairlineBorder(btnGo.transform, OurWorldUiKit.PillOutlineSprite, OurWorldUiKit.BorderSubtle);

                GameObject cDotGo = new GameObject("Dot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                cDotGo.transform.SetParent(btnGo.transform, false);
                RectTransform cdrt = (RectTransform)cDotGo.transform;
                cdrt.anchorMin = cdrt.anchorMax = new Vector2(0f, 0.5f);
                cdrt.pivot = new Vector2(0.5f, 0.5f);
                cdrt.anchoredPosition = new Vector2(22f, 0f);
                cdrt.sizeDelta = new Vector2(9f, 9f);
                UnityEngine.UI.Image cDot = cDotGo.GetComponent<UnityEngine.UI.Image>();
                cDot.sprite = OurWorldUiKit.CircleSprite;
                cDot.color = OurWorldUiKit.AccentTeal;
                cDot.raycastTarget = false;

                UnityEngine.UI.Button btn = btnGo.GetComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = img;
                btn.transition = UnityEngine.UI.Selectable.Transition.None;
                btn.onClick.AddListener(() => OnChoiceClicked(choiceIdx));

                UiButtonFeedback fb = btnGo.AddComponent<UiButtonFeedback>();
                fb.Configure(btn, img);

                UnityEngine.UI.Text lbl = CreateLabel("Label", btnGo.transform, OurWorldUiKit.BodyBoldFont, 19, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = new Vector2(40f, 4f);
                lbl.rectTransform.offsetMax = new Vector2(-16f, -4f);
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 13;
                lbl.resizeTextMaxSize = 19;

                _choiceButtons[i] = btn;
                _choiceLabels[i] = lbl;
                _choiceBgs[i] = img;
                _choiceBorders[i] = border;
                _choiceDots[i] = cDot;
            }
        }

        private static UnityEngine.UI.Text CreateLabel(string name, Transform parent, Font font, int size, FontStyle style, Color color, TextAnchor align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            go.transform.SetParent(parent, false);
            UnityEngine.UI.Text t = go.GetComponent<UnityEngine.UI.Text>();
            t.font = font != null ? font : OurWorldUiKit.DefaultFont;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private static void SetTopLeftRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }
    }
}
