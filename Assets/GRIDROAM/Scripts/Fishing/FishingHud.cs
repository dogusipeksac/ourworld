using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.Fishing
{
    /// <summary>Quiet, touch-friendly fishing overlay. Shows only the controls that do something right now.</summary>
    public sealed class FishingHud : MonoBehaviour
    {
        public static FishingHud Instance { get; private set; }

        private FishingSession _s;
        private GameObject _root, _meter, _card, _fight, _dragRow, _depthRow, _tools;
        private Text _place, _status, _baitText, _meterLeft, _meterRight, _mainLabel, _actionLabel, _dragText, _depthText, _cardTitle, _cardBody, _relaxLabel, _toast;
        private Image _meterFill, _meterMark, _staminaFill, _actionBg, _mainBg, _biteDot, _toastBg;
        private HoldButton _main, _left, _right;
        private Button _action, _stand, _relax, _freeze;
        private RectTransform _dotRect, _canvasRect;
        private float _refresh, _toastUntil;
        private bool _touchSide, _hidGameHud;

        private GameHUDController _gameHud;
        private static bool En => LocalizationService.IsEnglish;
        private static readonly Color Panel = new Color(0.044f, 0.132f, 0.211f, .78f), Soft = new Color(.75f, .84f, .9f), Teal = OurWorldUiKit.AccentTeal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static void Ensure(FishingSession s)
        {
            if (Instance != null) return;
            Instance = s.gameObject.AddComponent<FishingHud>();
            Instance._s = s;
            Instance.Build();
            FishingProgress.Milestone += Instance.Toast;
        }

        private void OnDestroy() { FishingProgress.Milestone -= Toast; ResponsiveTabletLayout.LayoutChanged -= ApplyTabletSizes; if (Instance == this) Instance = null; }

        private static RectTransform Rect(GameObject go, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor;
            r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        private static GameObject Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            Rect(go, parent, anchor, pos, size);
            var img = OurWorldUiKit.ApplyRounded(go.GetComponent<Image>(), sprite, color);
            img.raycastTarget = false;
            return go;
        }

        private static Text Label(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int font, FontStyle style, Color color, TextAnchor align)
        {
            Text t = OurWorldUiKit.CreateText(name, parent, "", font, style, color, align);
            Rect(t.gameObject, parent, anchor, pos, size);
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static Button Pill(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, out Text label, System.Action go, Color? bg = null, Color? fg = null)
        {
            Button b = OurWorldUiKit.CreatePillButton(name, parent, text, 17, bg ?? new Color(0.058f, 0.163f, 0.254f, .78f), fg ?? OurWorldUiKit.TextPrimary, fg.HasValue ? Color.clear : OurWorldUiKit.BorderSubtle, out label, go);
            Rect(b.gameObject, parent, anchor, pos, size);
            return b;
        }

        private static HoldButton Hold(string name, Transform parent, Vector2 anchor, Vector2 pos, float d, string text, out Text label, out Image bg)
        {
            var go = Box(name, parent, anchor, pos, new Vector2(d, d), new Color(0.058f, 0.163f, 0.254f, .8f), OurWorldUiKit.CircleSprite);
            bg = go.GetComponent<Image>();
            bg.type = Image.Type.Simple;
            bg.raycastTarget = true;
            OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.CircleOutlineSprite, OurWorldUiKit.BorderSubtle);
            label = OurWorldUiKit.CreateStretchText("Label", go.transform, text, d > 110 ? 23 : 26, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, 8f, 4f);
            var h = go.AddComponent<HoldButton>();
            h.ConfigureVisual(bg, new Color(0.058f, 0.163f, 0.254f, .8f), new Color(Teal.r * .8f, Teal.g * .8f, Teal.b * .8f, .92f));
            return h;
        }

        private void Build()
        {
            OurWorldUiKit.EnsureInitialized();
            var canvas = new GameObject("Canvas_Fishing", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            Canvas c = canvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 188;
            OurWorldUiKit.ApplyResponsiveScaler(canvas.GetComponent<CanvasScaler>());
            _canvasRect = (RectTransform)canvas.transform;
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(canvas.transform);
            _root = new GameObject("FishingHud", typeof(RectTransform));
            RectTransform rr = Rect(_root, safe, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            Transform t = rr;

            // Status, top centre.
            GameObject top = Box("Status", t, new Vector2(.5f, 1f), new Vector2(0, -18), new Vector2(620, 66), Panel, OurWorldUiKit.SubCardSprite);
            _place = Label("Place", top.transform, new Vector2(.5f, 1f), new Vector2(0, -7), new Vector2(590, 22), 15, FontStyle.Normal, Soft, TextAnchor.MiddleCenter);
            _status = Label("StatusText", top.transform, new Vector2(.5f, 0f), new Vector2(0, 8), new Vector2(590, 28), 21, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

            // Slim meter, bottom centre: cast power or line tension.
            _meter = Box("Meter", t, new Vector2(.5f, 0f), new Vector2(0, 38), new Vector2(470, 62), Panel, OurWorldUiKit.SubCardSprite);
            _meterLeft = Label("Left", _meter.transform, new Vector2(0, 1), new Vector2(18, -8), new Vector2(210, 22), 16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            _meterRight = Label("Right", _meter.transform, new Vector2(1, 1), new Vector2(-18, -8), new Vector2(230, 22), 15, FontStyle.Normal, Soft, TextAnchor.MiddleRight);
            GameObject bar = Box("Bar", _meter.transform, new Vector2(.5f, 0), new Vector2(0, 18), new Vector2(434, 8), new Color(1, 1, 1, .13f), OurWorldUiKit.PillSprite);
            _meterFill = Fill(bar.transform);
            _meterMark = Box("DragMark", bar.transform, new Vector2(0, .5f), Vector2.zero, new Vector2(3, 16), Color.white, OurWorldUiKit.PillSprite).GetComponent<Image>();
            GameObject stam = Box("Stamina", _meter.transform, new Vector2(.5f, 0), new Vector2(0, 9), new Vector2(434, 4), new Color(1, 1, 1, .08f), OurWorldUiKit.PillSprite);
            _staminaFill = Fill(stam.transform);
            _staminaFill.color = new Color(.55f, .72f, .95f, .9f);

            // Right thumb: main hold button and the contextual action.
            _main = Hold("Main", t, new Vector2(1, 0), new Vector2(-46, 46), 148, "", out _mainLabel, out _mainBg);
            _main.OnStateChanged += OnMain;
            _action = Pill("Action", t, new Vector2(1, 0), new Vector2(-206, 84), new Vector2(150, 72), "", out _actionLabel, OnAction);
            _actionBg = _action.GetComponent<Image>();

            // Left thumb: side pressure while fighting.
            _fight = new GameObject("Side", typeof(RectTransform));
            Rect(_fight, t, Vector2.zero, new Vector2(46, 46), new Vector2(230, 104));
            _left = Hold("SideLeft", _fight.transform, Vector2.zero, Vector2.zero, 100, "◀", out _, out _);
            _right = Hold("SideRight", _fight.transform, Vector2.zero, new Vector2(118, 0), 100, "▶", out _, out _);

            _dragRow = Stepper(t, "Drag", new Vector2(46, 166), out _dragText, () => _s.ChangeDrag(-.05f), () => _s.ChangeDrag(.05f));
            _depthRow = Stepper(t, "Depth", new Vector2(46, 46), out _depthText, () => _s.ChangeDepth(-.1f), () => _s.ChangeDepth(.1f));

            // Tools, right edge.
            _tools = new GameObject("Tools", typeof(RectTransform));
            Rect(_tools, t, new Vector2(1, 1), new Vector2(-30, -110), new Vector2(170, 230));
            Pill("Bag", _tools.transform, new Vector2(1, 1), Vector2.zero, new Vector2(164, 48), En ? "Tackle & Bag" : "Takım & Çanta", out _, () => FishingPanel.Open());
            _relax = Pill("Relaxed", _tools.transform, new Vector2(1, 1), new Vector2(0, -56), new Vector2(164, 48), "", out _relaxLabel, () => { _s.SetRelaxed(!FishingProgress.Save.relaxed); _refresh = 0f; });
            _stand = Pill("Stand", _tools.transform, new Vector2(1, 1), new Vector2(0, -112), new Vector2(164, 48), "", out _standLabel, OnStand);
            Pill("Leave", _tools.transform, new Vector2(1, 1), new Vector2(0, -168), new Vector2(164, 48), En ? "Pack Up" : "Toplan", out _, () => _s.StopFishing(), new Color(.3f, .13f, .12f, .8f));

            _baitText = Label("Bait", t, new Vector2(0, 1), new Vector2(34, -110), new Vector2(360, 60), 16, FontStyle.Normal, Soft, TextAnchor.UpperLeft);
            _biteDot = Box("BiteMark", _root.transform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(30, 30), OurWorldUiKit.AccentCoral, OurWorldUiKit.CircleSprite).GetComponent<Image>();
            _biteDot.type = Image.Type.Simple;
            _dotRect = _biteDot.rectTransform;
            _toastBg = Box("Toast", t, new Vector2(.5f, 1f), new Vector2(0, -94), new Vector2(560, 40), Panel, OurWorldUiKit.PillSprite).GetComponent<Image>();
            _toast = OurWorldUiKit.CreateStretchText("ToastText", _toastBg.transform, "", 17, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, 14f, 2f);

            // Catch card, left of the angler.
            _card = Box("CatchCard", t, new Vector2(0, .5f), new Vector2(46, 0), new Vector2(430, 356), new Color(0.046f, 0.136f, 0.216f, .9f), OurWorldUiKit.CardSprite);
            _card.GetComponent<Image>().raycastTarget = true;
            _cardTitle = Label("Title", _card.transform, new Vector2(0, 1), new Vector2(28, -24), new Vector2(376, 62), 28, FontStyle.Bold, Color.white, TextAnchor.UpperLeft);
            _cardBody = Label("Body", _card.transform, new Vector2(0, 1), new Vector2(28, -96), new Vector2(376, 150), 18, FontStyle.Normal, Soft, TextAnchor.UpperLeft);
            _cardBody.lineSpacing = 1.15f;
            Pill("Keep", _card.transform, Vector2.zero, new Vector2(24, 82), new Vector2(186, 52), En ? "Keep" : "Çantaya Koy", out _, () => _s.Decide(FishingSession.CatchDecision.Keep), Teal, OurWorldUiKit.InkDark);
            _freeze = Pill("Freeze", _card.transform, Vector2.zero, new Vector2(220, 82), new Vector2(186, 52), En ? "Freeze at Home" : "Dondur (Ev)", out _, () => _s.Decide(FishingSession.CatchDecision.Freeze));
            Pill("Release", _card.transform, Vector2.zero, new Vector2(24, 22), new Vector2(382, 52), En ? "Release" : "Suya Bırak", out _, () => _s.Decide(FishingSession.CatchDecision.Release), new Color(0.122f, 0.306f, 0.451f, .95f));
            _root.SetActive(false);
            ApplyTabletSizes();
            ResponsiveTabletLayout.LayoutChanged += ApplyTabletSizes;
        }
        private Text _standLabel;

        /// <summary>Tablets are held further away: the small tools and plus/minus buttons grow, phones keep their compact sizes.</summary>
        private void ApplyTabletSizes()
        {
            bool tab = ResponsiveTabletLayout.IsTabletLayoutActive;
            float h = tab ? 62f : 48f, step = tab ? 70f : 56f, w = tab ? 186f : 164f;
            var tools = (RectTransform)_tools.transform;
            for (int i = 0; i < tools.childCount; i++)
            {
                var r = (RectTransform)tools.GetChild(i);
                r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(0f, -step * i);
            }
            foreach (GameObject row in new[] { _dragRow, _depthRow })
            {
                ((RectTransform)row.transform).sizeDelta = tab ? new Vector2(290f, 74f) : new Vector2(250f, 58f);
                foreach (string n in new[] { "Minus", "Plus" }) ((RectTransform)row.transform.Find(n)).sizeDelta = tab ? new Vector2(74f, 64f) : new Vector2(56f, 48f);
                var value = (RectTransform)row.transform.Find("Value");
                float inset = tab ? 80f : 62f;
                value.offsetMin = new Vector2(inset, value.offsetMin.y); value.offsetMax = new Vector2(-inset, value.offsetMax.y);
            }
            _card.transform.localScale = Vector3.one * (tab ? 1.15f : 1f);
        }

        private static Image Fill(Transform bar)
        {
            var go = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(bar, false);
            r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(0, 1); r.offsetMin = r.offsetMax = Vector2.zero;
            Image i = OurWorldUiKit.ApplyRounded(go.GetComponent<Image>(), OurWorldUiKit.PillSprite, Teal);
            i.raycastTarget = false;
            return i;
        }

        private static GameObject Stepper(Transform t, string name, Vector2 pos, out Text text, System.Action down, System.Action up)
        {
            GameObject row = Box(name, t, Vector2.zero, pos, new Vector2(250, 58), Panel, OurWorldUiKit.PillSprite);
            Pill("Minus", row.transform, new Vector2(0, .5f), new Vector2(5, 0), new Vector2(56, 48), "−", out Text a, down);
            Pill("Plus", row.transform, new Vector2(1, .5f), new Vector2(-5, 0), new Vector2(56, 48), "+", out Text b, up);
            a.fontSize = b.fontSize = 26; a.resizeTextMaxSize = b.resizeTextMaxSize = 26;
            text = OurWorldUiKit.CreateStretchText("Value", row.transform, "", 16, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, 62f, 2f);
            return row;
        }

        private void OnMain(bool down)
        {
            if (_s.State == FishingState.Ready || _s.State == FishingState.Charging) { _s.ChargeHeld = down; return; }
            _s.ReelHeld = down;
            if (!down) _s.ChargeHeld = false;
        }

        private void OnAction()
        {
            if (_s.State == FishingState.Waiting) _s.Strike();
            else if (_s.State == FishingState.Fight) _s.TryNet();
        }

        private void OnStand() { if (_s.InHand) _s.PutDown(); else _s.PickUp(); }

        public void Toast(string text)
        {
            _toast.text = text;
            _toastUntil = Time.unscaledTime + 4.5f;
            GameFeelAudio.PlayMilestoneFanfare();
            if (!_s.IsFishing) PlayerModeController.Instance?.RaiseStatusMessage(text);
        }

        private void LateUpdate()
        {
            bool visible = _s.IsFishing && !FishingPanel.IsOpen && !MainMenuController.IsMenuActive;
            if (_root.activeSelf != visible) { _root.SetActive(visible); _refresh = 0f; if (!visible) { _s.ReelHeld = _s.ChargeHeld = false; } }
            // The walking controls make no sense with a rod in hand.
            bool hide = _s.IsFishing && !MainMenuController.IsMenuActive;
            if (hide != _hidGameHud)
            {
                _hidGameHud = hide;
                if (_gameHud == null) _gameHud = FindAnyObjectByType<GameHUDController>();
                if (hide || !MainMenuController.IsMenuActive) _gameHud?.SetHudVisible(!hide, .18f);
            }
            if (!visible) return;
            FishingState st = _s.State;
            bool side = _left.IsPressed || _right.IsPressed;
            if (side || _touchSide) { _s.SideInput = (_right.IsPressed ? 1f : 0f) - (_left.IsPressed ? 1f : 0f); _touchSide = side; }

            // Moving parts every frame.
            if (st == FishingState.Charging) SetFill(_meterFill, _s.Charge, Color.Lerp(Teal, OurWorldUiKit.AccentGold, _s.Charge));
            else if (st == FishingState.Fight && _s.Fight != null)
            {
                FightModel f = _s.Fight;
                float k = Mathf.Clamp01(f.Tension01);
                SetFill(_meterFill, k, k < .6f ? Teal : k < .82f ? OurWorldUiKit.AccentGold : OurWorldUiKit.AccentRed);
                SetFill(_staminaFill, f.Stamina, _staminaFill.color);
                float mark = Mathf.Clamp01(f.DragN / Mathf.Max(1f, Mathf.Min(f.StrengthN, f.Rig.RodRatedN * 1.3f)));
                _meterMark.rectTransform.anchoredPosition = new Vector2(434f * mark, 0f);
            }
            bool bite = _s.Bite;
            _biteDot.enabled = bite;
            if (bite && Camera.main != null)
            {
                Vector3 p = Camera.main.WorldToScreenPoint(_s.LineEndWorld + Vector3.up * .55f);
                _biteDot.enabled = p.z > 0f;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_root.transform, p, null, out Vector2 l)) _dotRect.anchoredPosition = l;
                _dotRect.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 16f) * .22f);
            }
            _toastBg.gameObject.SetActive(Time.unscaledTime < _toastUntil);

            _refresh -= Time.unscaledDeltaTime;
            if (_refresh > 0f) return;
            _refresh = .1f;
            Refresh(st, bite);
        }

        private static void SetFill(Image i, float k, Color c)
        {
            i.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1f);
            i.color = c;
        }

        private void Refresh(FishingState st, bool bite)
        {
            FishingRig rig = _s.Rig;
            FishingConditions c = _s.Conditions;
            bool relaxed = FishingProgress.Save.relaxed, lure = rig.Bait.IsLure, inHand = _s.InHand;
            string sky = c.Weather == 2 ? (En ? "Rain" : "Yağmur") : c.Weather == 1 ? (En ? "Overcast" : "Bulutlu") : c.IsNight ? (En ? "Clear night" : "Açık gece") : (En ? "Clear" : "Açık");
            _place.text = $"{_s.Spot.Loc.Name}  ·  {Mathf.FloorToInt(c.Hour):00}:{Mathf.FloorToInt(c.Hour % 1f * 60f):00}  ·  {(En ? "water" : "su")} {c.SurfaceTemp:0}°C  ·  {sky}  ·  {FishingEnvironment.MoonName(FishingProgress.Day, En)}";
            _status.text = Status(st, bite, lure, relaxed, inHand);
            _status.color = bite ? OurWorldUiKit.AccentCoral : Color.white;

            bool catching = st == FishingState.Catch;
            if (_card.activeSelf != catching) { _card.SetActive(catching); if (catching) FillCard(); }
            _tools.SetActive(!catching);
            _main.gameObject.SetActive(inHand && !catching && st != FishingState.Flying);
            _mainLabel.text = st == FishingState.Ready ? (En ? "Hold\nto Cast" : "Basılı Tut\nAt") : st == FishingState.Charging ? (En ? "Release" : "Bırak") : (En ? "Reel" : "Sar");

            bool net = st == FishingState.Fight && _s.Fight != null && _s.Fight.InNetRange(FishingCatalog.Tuning);
            bool showAction = inHand && (st == FishingState.Waiting || net);
            _action.gameObject.SetActive(showAction);
            if (showAction)
            {
                _actionLabel.text = st == FishingState.Waiting ? (En ? "Strike" : "Vur") : (En ? "Net" : "Kepçe");
                bool hot = bite || (net && _s.Fight.Beaten(FishingCatalog.Tuning));
                _actionBg.color = hot ? OurWorldUiKit.AccentCoral : new Color(0.058f, 0.163f, 0.254f, .8f);
            }
            bool meter = st == FishingState.Charging || st == FishingState.Fight;
            _meter.SetActive(meter);
            _staminaFill.transform.parent.gameObject.SetActive(st == FishingState.Fight);
            _meterMark.enabled = st == FishingState.Fight;
            if (st == FishingState.Charging)
            {
                _meterLeft.text = En ? "Cast" : "Atış";
                _meterRight.text = $"~{_s.PredictedCast(_s.Charge):0} m";
            }
            else if (st == FishingState.Fight)
            {
                FightModel f = _s.Fight;
                _meterLeft.text = f.Jumping ? (En ? "Jump! Ease off" : "Sıçradı! Gevşet") : f.DragSlipping ? (En ? "Running, let it go" : "Koşuyor, bırak alsın") : f.Snagged ? (En ? "Near the rocks!" : "Taşlara gidiyor!") : f.Beaten(FishingCatalog.Tuning) ? (En ? "Beaten, bring it in" : "Yoruldu, getir") : f.Tension < 1f ? (En ? "Slack line" : "Misina boş") : (En ? "Line tension" : "Misina gerginliği");
                _meterRight.text = $"{f.LineOut:0.0} m  ·  {f.Tension / FishingRig.G:0.0} / {f.StrengthN / FishingRig.G:0} kg";
            }
            _fight.SetActive(st == FishingState.Fight && inHand);
            _dragRow.SetActive(!relaxed && !catching && inHand && (st == FishingState.Fight || st == FishingState.Ready));
            _dragText.text = $"{(En ? "Drag" : "Kaluma")}\n{Mathf.Lerp(.04f, 1f, FishingProgress.Save.drag) * rig.Reel.dragKg:0.0} kg";
            _depthRow.SetActive(rig.UsesFloat && inHand && (st == FishingState.Ready || st == FishingState.Waiting));
            float bed = st == FishingState.Waiting ? _s.Spot.Loc.DepthAt(_s.BaitLocal.z) : _s.Spot.Loc.farDepth;
            _depthText.text = $"{(En ? "Depth" : "Derinlik")}\n{Mathf.Lerp(.25f, bed - .1f, FishingProgress.Save.baitDepth):0.0} m";
            if (_dragRow.activeSelf) ((RectTransform)_dragRow.transform).anchoredPosition = new Vector2(46, st == FishingState.Fight ? 166 : _depthRow.activeSelf ? 116 : 46);

            bool canStand = (st == FishingState.Waiting && !lure) || st == FishingState.Fight;
            _stand.gameObject.SetActive(canStand || !inHand);
            _standLabel.text = inHand ? (En ? "Rod on Stand" : "Standa Koy") : (En ? "Pick Up Rod" : "Oltayı Al");
            _relaxLabel.text = relaxed ? (En ? "Relaxed: On" : "Rahat Mod: Açık") : (En ? "Relaxed: Off" : "Rahat Mod: Kapalı");
            _relax.GetComponent<Image>().color = relaxed ? new Color(.08f, .34f, .32f, .88f) : new Color(0.058f, 0.163f, 0.254f, .78f);

            string wear = rig.LineWear > .3f ? $"\n<color=#F2A06B>{(En ? "Line worn" : "Misina yıprandı")} %{rig.LineWear * 100f:0}</color>" : "";
            string left = lure ? "" : st == FishingState.Waiting ? (_s.BaitOn ? $" · %{_s.BaitFreshness * 100f:0}" : (En ? " · gone" : " · yok")) : "";
            _baitText.text = catching ? "" : $"<b><color=#FFFFFF>{rig.Bait.Name}</color></b>{left}  ×{FishingProgress.BaitCount(rig.Bait.id)}\n{rig.Hook.Name} · {(lure ? rig.Line.Name : rig.UsesFloat ? rig.Float.Name : rig.Sinker.Name)}{wear}";
        }

        private string Status(FishingState st, bool bite, bool lure, bool relaxed, bool inHand)
        {
            if (Time.unscaledTime - _s.LastNoticeTime < 2.6f && !bite) return _s.LastNotice;
            switch (st)
            {
                case FishingState.Ready: return En ? "Look where you want it, hold to cast" : "Bakarak nişan al, basılı tutup at";
                case FishingState.Charging: return En ? "Release to cast" : "Bırakınca atılır";
                case FishingState.Flying: return "…";
                case FishingState.Catch: return "";
                case FishingState.Fight:
                    return relaxed ? (En ? "Fish on" : "Balık takıldı") : (En ? "Reel when it rests, let it run when it pulls" : "Dinlenince sar, çekince bırak");
                default:
                    if (bite) return lure ? (En ? "Hit! Strike!" : "Vurdu! Kancala!") : _s.Rig.UsesFloat ? (En ? "Float's under. Strike!" : "Şamandıra battı. Vur!") : (En ? "The tip is bending. Strike!" : "Olta ucu eğildi. Vur!");
                    if (!lure && !_s.BaitOn) return En ? "No bait left: reel in" : "Kancada yem yok: çek";
                    if (lure) return En ? $"Reel steadily · {_s.BaitLocal.z:0} m" : $"Sabit hızla sar · {_s.BaitLocal.z:0} m";
                    return inHand ? (En ? "Waiting…" : "Bekliyorsun…") : (En ? "Rod is on the stand" : "Olta standda bekliyor");
            }
        }

        private void FillCard()
        {
            CatchReport r = _s.Catch;
            CaughtFish f = r.Fish;
            FishSpeciesDef s = FishingCatalog.Species(f.species);
            string rarity = ColorUtility.ToHtmlStringRGB(FishingSimulationEconomy.RarityColor(s.Rarity));
            string tag = r.NewSpecies ? (En ? "New species" : "Yeni tür") : r.NewRecord ? (En ? "Personal record" : "Kişisel rekor") : f.quality == 3 ? (En ? "Trophy fish" : "Kupa balığı") : "";
            _cardTitle.text = $"{(f.golden ? (En ? "Golden " : "Altın ") : "")}{s.Name}\n<size=16><color=#{rarity}>{FishingSimulationEconomy.RarityLabel(s.Rarity, En)}</color>{(tag.Length > 0 ? $"  <color=#F7BF3D>{tag}</color>" : "")}</size>";
            string legal = f.legal ? "" : $"\n<color=#F2805E>{(En ? $"Undersized (min {s.legalCm:0} cm): selling it risks a fine" : $"Yasal boyun altında (en az {s.legalCm:0} cm): satarsan ceza riski")}</color>";
            _cardBody.text = $"<size=24><color=#FFFFFF><b>{FishingProgress.WeightText(f.kg)}</b>   {f.cm:0.0} cm</color></size>\n{(En ? "Condition" : "Kondisyon")}: {FishingProgress.QualityName(f.quality)}  ·  {(En ? "value" : "değer")} ~{FishingProgress.Value(f)} ₺\n{(En ? "Bait" : "Yem")}: {FishingCatalog.Bait(f.bait).Name}  ·  +{r.Xp} XP{legal}";
        }
    }
}
