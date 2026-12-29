using OurWorld.Core;
using OurWorld.Fishing;
using OurWorld.Player;
using OurWorld.UI;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.Diving
{
    /// <summary>Dive computer, reticle and the few extra buttons a dive needs. The joystick, attack and jump buttons stay the game's own.</summary>
    [DefaultExecutionOrder(300)]
    public sealed class DiveHud : MonoBehaviour
    {
        private GameObject _root, _computer, _reticle, _fight, _diveBar, _missionBar;
        private Text _depth, _air, _info, _aim, _fightText, _torchText, _records, _downText, _upText, _startText, _marketText, _gearText, _climbText, _missionText;
        private Image _airFill, _ring, _dot, _strainFill;
        private HoldButton _down, _up;
        private Button _collect, _torch, _climb;
        private Text _collectText, _sharkText;
        private GameObject _sharkAlert;
        private float _clock;
        private bool _testUpHeld, _testDownHeld;

        public bool DownHeld => (_down != null && _down.IsPressed) || _testDownHeld;
        public bool UpHeld => (_up != null && _up.IsPressed) || _testUpHeld;

        /// <summary>Automated PlayMode test hook for verifying touch ascend/descend buttons.</summary>
        public void SetTouchHold(bool up, bool down) { _testUpHeld = up; _testDownHeld = down; }

        private static bool En => LocalizationService.IsEnglish;
        private static readonly Color Panel = new Color(0.044f, 0.132f, 0.211f, .78f), Soft = new Color(.72f, .85f, .92f), Aqua = new Color(.36f, .86f, .96f);

        private static RectTransform Put(GameObject go, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size;
            return r;
        }

        private static Image Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            Put(go, parent, anchor, pos, size);
            Image i = OurWorldUiKit.ApplyRounded(go.GetComponent<Image>(), sprite, c);
            i.raycastTarget = false;
            if (sprite == OurWorldUiKit.SubCardSprite) OurWorldUiKit.AddHairlineBorder(go.transform, OurWorldUiKit.SubCardOutlineSprite, OurWorldUiKit.BorderSubtle);
            return i;
        }

        private static Text Label(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int font, FontStyle style, Color c, TextAnchor align)
        {
            Text t = OurWorldUiKit.CreateText(name, parent, "", font, style, c, align);
            Put(t.gameObject, parent, anchor, pos, size);
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true; t.raycastTarget = false;
            return t;
        }

        private static Button Pill(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, out Text label, System.Action go, Color? bg = null, Color? fg = null)
        {
            Button b = OurWorldUiKit.CreatePillButton(name, parent, text, 18, bg ?? new Color(0.062f, 0.171f, 0.265f, .8f), fg ?? OurWorldUiKit.TextPrimary, fg.HasValue ? Color.clear : OurWorldUiKit.BorderSubtle, out label, go);
            Put(b.gameObject, parent, anchor, pos, size);
            return b;
        }

        private static void Set(Text t, string s) { if (t.text != s) t.text = s; }
        private static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }

        private void Start()
        {
            OurWorldUiKit.EnsureInitialized();
            var canvas = new GameObject("Canvas_Diving", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            Canvas c = canvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 184;
            OurWorldUiKit.ApplyResponsiveScaler(canvas.GetComponent<CanvasScaler>());
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(canvas.transform);
            _root = new GameObject("DiveHud", typeof(RectTransform));
            RectTransform rr = Put(_root, safe, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            var mid = new Vector2(.5f, .5f); var top = new Vector2(.5f, 1f); var low = new Vector2(.5f, 0f);

            _computer = Box("DiveComputer", rr, top, new Vector2(0, -84), new Vector2(430, 84), Panel, OurWorldUiKit.SubCardSprite).gameObject;
            _sharkAlert = Box("SharkAlert", _computer.transform, low, new Vector2(0,-52), new Vector2(430,46),
                new Color(.58f,.06f,.035f,.96f), OurWorldUiKit.SubCardSprite).gameObject;
            _sharkText = Label("Warning", _sharkAlert.transform, mid, Vector2.zero, new Vector2(420,40),
                19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _depth = Label("Depth", _computer.transform, new Vector2(0, .5f), new Vector2(22, 8), new Vector2(130, 46), 36, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            _info = Label("Info", _computer.transform, new Vector2(0, 0), new Vector2(23, 9), new Vector2(150, 18), 14, FontStyle.Normal, Soft, TextAnchor.MiddleLeft);
            _air = Label("Air", _computer.transform, new Vector2(1, 1), new Vector2(-22, -12), new Vector2(220, 26), 20, FontStyle.Bold, Color.white, TextAnchor.MiddleRight);
            Image track = Box("AirTrack", _computer.transform, new Vector2(1, .5f), new Vector2(-22, -5), new Vector2(222, 9), new Color(1, 1, 1, .15f), OurWorldUiKit.PillSprite);
            _airFill = Box("AirFill", track.transform, new Vector2(0, .5f), Vector2.zero, new Vector2(222, 9), Aqua, OurWorldUiKit.PillSprite);
            _records = Label("State", _computer.transform, new Vector2(1, 0), new Vector2(-22, 9), new Vector2(240, 18), 14, FontStyle.Normal, Soft, TextAnchor.MiddleRight);

            _missionBar = Box("DiveMissionPill", _computer.transform, low, new Vector2(0, -34), new Vector2(430, 32), new Color(0.036f, 0.145f, 0.230f, .86f), OurWorldUiKit.PillSprite).gameObject;
            _missionText = Label("MissionText", _missionBar.transform, mid, Vector2.zero, new Vector2(410, 26), 15, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter);
            _missionBar.SetActive(false);

            _reticle = new GameObject("Reticle", typeof(RectTransform));
            Put(_reticle, rr, mid, Vector2.zero, new Vector2(60, 60));
            _ring = Box("Ring", _reticle.transform, mid, Vector2.zero, new Vector2(44, 44), new Color(1, 1, 1, .55f), OurWorldUiKit.CircleOutlineSprite); _ring.type = Image.Type.Simple;
            _dot = Box("Dot", _reticle.transform, mid, Vector2.zero, new Vector2(5, 5), Color.white, OurWorldUiKit.CircleSprite); _dot.type = Image.Type.Simple;
            _aim = Label("Aim", _reticle.transform, mid, new Vector2(0, -44), new Vector2(420, 24), 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            _aim.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .7f);

            _fight = Box("Fight", rr, low, new Vector2(0, 150), new Vector2(360, 52), Panel, OurWorldUiKit.SubCardSprite).gameObject;
            _fightText = Label("FightText", _fight.transform, top, new Vector2(0, -8), new Vector2(340, 22), 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Image st = Box("StrainTrack", _fight.transform, low, new Vector2(0, 10), new Vector2(320, 8), new Color(1, 1, 1, .15f), OurWorldUiKit.PillSprite);
            _strainFill = Box("StrainFill", st.transform, new Vector2(0, .5f), Vector2.zero, new Vector2(320, 8), Aqua, OurWorldUiKit.PillSprite);

            Image d = Box("DiveDown", rr, new Vector2(1, 0), new Vector2(-300, 196), new Vector2(104, 104), new Color(0.062f, 0.171f, 0.265f, .78f), OurWorldUiKit.CircleSprite);
            d.type = Image.Type.Simple; d.raycastTarget = true;
            OurWorldUiKit.AddHairlineBorder(d.transform, OurWorldUiKit.CircleOutlineSprite, OurWorldUiKit.BorderSubtle);
            _downText = OurWorldUiKit.CreateStretchText("Label", d.transform, En ? "Down ▼" : "Alçal ▼", 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, 6f, 4f);
            _down = d.gameObject.AddComponent<HoldButton>();
            _down.ConfigureVisual(d, new Color(0.062f, 0.171f, 0.265f, .78f), new Color(.1f, .6f, .7f, .92f));

            Image u = Box("DiveUp", rr, new Vector2(1, 0), new Vector2(-300, 314), new Vector2(104, 104), new Color(0.062f, 0.171f, 0.265f, .78f), OurWorldUiKit.CircleSprite);
            u.type = Image.Type.Simple; u.raycastTarget = true;
            OurWorldUiKit.AddHairlineBorder(u.transform, OurWorldUiKit.CircleOutlineSprite, OurWorldUiKit.BorderSubtle);
            _upText = OurWorldUiKit.CreateStretchText("Label", u.transform, En ? "Up ▲" : "Yüksel ▲", 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, 6f, 4f);
            _up = u.gameObject.AddComponent<HoldButton>();
            _up.ConfigureVisual(u, new Color(0.062f, 0.171f, 0.265f, .78f), new Color(.14f, .68f, .78f, .92f));

            _collect = Pill("DiveCollect", rr, low, new Vector2(0, 268), new Vector2(240, 58), "", out _collectText, () => DiveSystem.Instance.Collect(), OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark);
            _torch = Pill("DiveTorch", rr, new Vector2(1, 1), new Vector2(-30, -226), new Vector2(130, 48), "", out _torchText, () => DiveSystem.Instance.View.ToggleTorch());

            _diveBar = new GameObject("SurfaceBar", typeof(RectTransform));
            Put(_diveBar, rr, low, new Vector2(0, 184), new Vector2(610, 62));
            Pill("DiveStart", _diveBar.transform, mid, new Vector2(-190, 0), new Vector2(170, 60), "", out _startText, () => DiveSystem.Instance.RequestDive(), OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark);
            Pill("DiveGear", _diveBar.transform, mid, new Vector2(0, 0), new Vector2(170, 60), "", out _gearText, () => FishMarketPanelController.EnsureInstance().Open(1));
            Pill("DiveMarket", _diveBar.transform, mid, new Vector2(190, 0), new Vector2(170, 60), "", out _marketText, () => FishMarketPanelController.EnsureInstance().Open(0));
            _climb = Pill("DiveClimbAboard", rr, low, new Vector2(0, 256), new Vector2(260, 60), "", out _climbText, () => FishingSkiff.Instance.ClimbAboard(), OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark);
            _root.SetActive(false);
            ApplyTabletSizes();
            ResponsiveTabletLayout.LayoutChanged += ApplyTabletSizes;
        }

        private void OnDestroy() => ResponsiveTabletLayout.LayoutChanged -= ApplyTabletSizes;

        /// <summary>On tablets the dive computer sits below the mission card and the torch button is finger sized.</summary>
        private void ApplyTabletSizes()
        {
            bool tab = ResponsiveTabletLayout.IsTabletLayoutActive;
            ((RectTransform)_computer.transform).anchoredPosition = new Vector2(0f, tab ? -134f : -84f);
            ((RectTransform)_torch.transform).sizeDelta = tab ? new Vector2(150f, 62f) : new Vector2(130f, 48f);
        }

        private void LateUpdate()
        {
            DiveSystem s = DiveSystem.Instance;
            PlayerModeController mode = PlayerModeController.Instance;
            if (_root == null || s == null || mode == null) return;
            bool on = (s.IsDiving || s.AtSurface) && !mode.IsModalLocked && !MainMenuController.IsMenuActive;
            Show(_root, on);
            if (!on) return;
            bool dive = s.IsDiving;
            Show(_computer, dive); Show(_reticle, dive); Show(_down.gameObject, dive); Show(_up.gameObject, dive); Show(_torch.gameObject, dive);
            bool danger = dive && s.Life.SharkWarning;
            Show(_sharkAlert, danger);
            if (danger) Set(_sharkText, En ? "Shark attack! Swim sideways!" : "Köpekbalığı saldırıyor! Yana yüz!");
            Show(_diveBar, !dive);
            Show(_climb.gameObject, !dive && FishingSkiff.Instance != null && FishingSkiff.Instance.CanClimb(s.Foot.transform.position));
            Show(_collect.gameObject, dive && s.NearItem != null);
            DiveHarpoon h = s.Harpoon;
            Show(_fight, dive && h.Hooked != null);
            if (!dive)
            {
                Set(_startText, En ? "Dive" : "Dal");
                string tankPrice = OurWorldIapManager.Instance != null ? OurWorldIapManager.Instance.GetLocalizedPrice(OurWorldIapCatalog.SimDivingScubaId) : "₺50";
                Set(_gearText, s.HasSpecialTank ? (En ? "Dive Gear" : "Dalış Ekipmanı") : (En ? $"Pro Tank · {tankPrice}" : $"Özel Tüp · {tankPrice}"));
                Set(_marketText, En ? "Fish Market" : "Balık Pazarı");
                Set(_climbText, En ? "Climb Aboard" : "Tekneye Çık");
                return;
            }

            float air = s.Air01;
            bool critical = air < DiveTuning.Get.criticalAir, lowAir = air < DiveTuning.Get.lowAir;
            Color normalAirCol = s.HasSpecialTank ? Color.Lerp(OurWorldUiKit.AccentGold, Aqua, 0.35f) : Aqua;
            Color airColor = critical ? Color.Lerp(OurWorldUiKit.AccentRed, Color.white, Mathf.PingPong(Time.time * 3f, .5f)) : lowAir ? OurWorldUiKit.AccentGold : normalAirCol;
            _airFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(9f, 222f * air), 9f);
            _airFill.color = airColor;
            Color ring = h.Now != DiveHarpoon.State.Loaded ? new Color(1, 1, 1, .2f) : h.Target == null ? new Color(1, 1, 1, .5f) : h.Target.Undersized ? OurWorldUiKit.AccentCoral : OurWorldUiKit.AccentTeal;
            _ring.color = Color.Lerp(_ring.color, ring, 12f * Time.deltaTime);
            float size = h.Target != null ? 34f : 46f;
            _ring.rectTransform.sizeDelta = Vector2.Lerp(_ring.rectTransform.sizeDelta, new Vector2(size, size), 12f * Time.deltaTime);
            if (h.Hooked != null)
            {
                _strainFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(8f, 320f * h.Strain), 8f);
                _strainFill.color = Color.Lerp(Aqua, OurWorldUiKit.AccentRed, Mathf.InverseLerp(.5f, .95f, h.Strain));
            }
            _clock -= Time.deltaTime;
            if (_clock > 0f) return;
            _clock = .12f;
            Set(_depth, $"{s.Depth:0.0} m");
            string curNote = s.CurrentSpeed > 0.05f ? $" · {(En ? "cur" : "akıntı")} {s.CurrentSpeed:0.0}" : "";
            Set(_info, $"{(En ? "max" : "en derin")} {s.DeepestThisDive:0.0} m · {s.WaterTemp:0}°C{curNote}");
            string airPrefix = s.HasSpecialTank ? (En ? "Pro Tank " : "Özel Tüp ") : s.HasTank ? (En ? "Air " : "Hava ") : (En ? "Breath " : "Nefes ");
            Set(_air, airPrefix + DiveSystem.Clock(s.Air));
            Set(_records, s.EmergencyAscending ? En ? "Emergency ascent!" : "Acil güvenli çıkış!" : s.AscendingTooFast ? En ? "Too fast, slow down" : "Hızlı çıkıyorsun, yavaşla" : critical ? En ? "Surface now" : "Yüzeye çık" : $"{(En ? "dive" : "dalış")} {DiveSystem.Clock(s.Seconds)}");
            _records.color = s.EmergencyAscending || s.AscendingTooFast || critical ? OurWorldUiKit.AccentCoral : Soft;

            DivingSave ds = SaveManager.Instance != null ? SaveManager.Instance.Data?.diving : null;
            bool showMission = ds != null && !ds.bosphorusMissionDone && BosphorusBathymetry.InStrait(s.Centre.x, s.Centre.z);
            Show(_missionBar, showMission);
            if (showMission)
            {
                float distTaka = Vector2.Distance(new Vector2(s.Centre.x, s.Centre.z), BosphorusBathymetry.TakaPocketCenter);
                string stepText = ds.bosphorusMissionStep >= 3
                    ? (En ? "Mission: Surface safely to complete!" : "Görev: Tamamlamak için güvenle yüzeye çık!")
                    : ds.bosphorusMissionStep >= 2
                        ? (En ? "Mission: Collect the Taka chest or amphora" : "Görev: Batık taka sandığını veya amforayı topla")
                        : (En ? $"Mission: Find Sunken Taka (-11 m) · {distTaka:0} m" : $"Görev: Batık Takayı bul (-11 m) · {distTaka:0} m");
                Set(_missionText, stepText);
            }

            DiveFish f = h.Target;
            Set(_aim, f == null ? h.Now == DiveHarpoon.State.Reloading ? En ? "Loading" : "Kuruluyor" : "" : $"{(En ? f.Spec.NameEn : f.Spec.NameTr)} · {(f.Undersized ? En ? "undersized" : "boy küçük" : $"~{f.Kg:0.0} kg")} · {h.TargetDistance:0} m");
            _aim.color = f != null && f.Undersized ? OurWorldUiKit.AccentCoral : Color.white;
            if (h.Hooked != null) Set(_fightText, h.Surging && h.Strain > .55f ? En ? "It pulls: let go!" : "Asılıyor, bırak!" : h.Surging ? En ? "Running" : "Kaçıyor" : En ? "Hold to reel in" : "Basılı tut, ipi topla");
            if (s.NearItem != null) Set(_collectText, s.NearItem.Kind == DiveReef.ItemKind.Pearl ? En ? "Take pearl" : "İnciyi al" : s.NearItem.Kind == DiveReef.ItemKind.Amphora ? En ? "Take amphora" : "Amforayı al" : s.NearItem.Kind == DiveReef.ItemKind.Relic ? SeaWrecks.NameOf(s.NearItem.Key) : En ? "Open chest" : "Sandığı aç");
            Set(_downText, En ? "Down ▼" : "Alçal ▼");
            Set(_upText, En ? "Up ▲" : "Yüksel ▲");
            Set(_torchText, s.View.Torch ? En ? "Torch off" : "Feneri kapat" : En ? "Torch" : "Fener");
        }
    }
}
