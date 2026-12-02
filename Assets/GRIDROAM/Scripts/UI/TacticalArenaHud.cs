using OurWorld.Core;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>HUD for "Poligon Taktik": score/timer, crosshair + hitmarker, health/ammo, kill feed, buy menu, end-of-match board.</summary>
    public sealed class TacticalArenaHud : MonoBehaviour
    {
        private TacticalArenaMatch _match;
        private Font _font;
        private GameObject _root;
        private Text _score;
        private Text _timer;
        private Text _banner;
        private Text _vitals;
        private Text _ammo;
        private Text _feed;
        private Text _crosshair;
        private Text _hitmarker;
        private Image _damageFlash;
        private GameObject _buyPanel;
        private Text _buyMoney;
        private readonly Text[] _buyLabels = new Text[6];
        private GameObject _endPanel;
        private Text _endText;
        private Button _weaponBtn;
        private Button _reloadBtn;
        private Button _buyToggleBtn;
        private float _hitTimer;
        private float _damageTimer;
        private int _lastRev = -1;

        public bool BuyMenuOpen => _buyPanel != null && _buyPanel.activeSelf;
        private static string L(string tr, string en) => LocalizationService.IsEnglish ? en : tr;

        public void Attach(TacticalArenaMatch match)
        {
            _match = match;
            if (_root == null) Build();
        }

        public void SetVisible(bool v)
        {
            if (_root != null) _root.SetActive(v);
            if (!v) SetBuyMenu(false);
        }

        public void SetBuyMenu(bool open)
        {
            if (_buyPanel != null) _buyPanel.SetActive(open);
        }

        public void ShowHitmarker(bool head)
        {
            _hitTimer = 0.18f;
            if (_hitmarker != null) _hitmarker.color = head ? new Color(1f, 0.2f, 0.2f) : Color.white;
        }

        public void FlashDamage() => _damageTimer = 0.35f;

        private void Update()
        {
            if (_match == null || _root == null || !_root.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            if (_hitTimer > 0f) _hitTimer -= dt;
            if (_damageTimer > 0f) _damageTimer -= dt;
            _hitmarker.enabled = _hitTimer > 0f;
            _damageFlash.color = new Color(0.8f, 0f, 0f, Mathf.Clamp01(_damageTimer / 0.35f) * 0.35f);

            if (_lastRev == _match.HudRevision) return;
            _lastRev = _match.HudRevision;
            Refresh();
        }

        private void Refresh()
        {
            TacticalArenaMatch m = _match;
            _score.text = L($"SEN  {m.PlayerRounds}  –  {m.BotRounds}  BOT", $"YOU  {m.PlayerRounds}  –  {m.BotRounds}  BOTS");
            int t = Mathf.CeilToInt(Mathf.Max(0f, m.PhaseTimer));
            string phase = m.CurrentPhase switch
            {
                TacticalArenaMatch.Phase.Buy => L("SATIN ALMA", "BUY"),
                TacticalArenaMatch.Phase.Live => L($"Kalan bot: {m.BotsAlive}", $"Bots left: {m.BotsAlive}"),
                TacticalArenaMatch.Phase.RoundEnd => L("TUR SONU", "ROUND OVER"),
                _ => string.Empty
            };
            _timer.text = m.CurrentPhase == TacticalArenaMatch.Phase.MatchOver
                ? string.Empty
                : $"{L("Tur", "Round")} {m.RoundNumber}/{TacticalArenaMatch.MaxRounds}   {t / 60}:{t % 60:00}   {phase}";
            _banner.text = m.Banner ?? string.Empty;
            _vitals.text = $"HP {Mathf.CeilToInt(m.Health)}" + (m.HasArmor ? (m.HasHelmet ? L("   ZIRH+KASK", "   ARMOR+HELMET") : L("   ZIRH", "   ARMOR")) : string.Empty) + $"\n₺ {m.Money}";
            WeaponSpec spec = LiveShootingRange.Weapons[(int)m.Weapon];
            _ammo.text = (LocalizationService.IsEnglish ? spec.NameEn : spec.NameTr) + "\n" + (m.IsReloading ? L("DOLDURULUYOR…", "RELOADING…") : $"{m.Ammo} / {m.MaxAmmo}");
            _feed.text = string.Join("\n", m.KillFeed);
            _crosshair.enabled = m.CurrentPhase == TacticalArenaMatch.Phase.Live;
            _crosshair.text = m.IsAds ? "·" : "+";

            bool buy = m.CanBuy;
            _buyToggleBtn.gameObject.SetActive(buy);
            if (!buy && BuyMenuOpen) SetBuyMenu(false);
            if (BuyMenuOpen)
            {
                _buyMoney.text = L($"Para: ₺ {m.Money}   (B: kapat · 1-6: al)", $"Money: ₺ {m.Money}   (B: close · 1-6: buy)");
                for (int i = 0; i < 6; i++)
                {
                    string name;
                    int price;
                    bool owned;
                    if (i < 4)
                    {
                        WeaponSpec s = LiveShootingRange.Weapons[i];
                        name = LocalizationService.IsEnglish ? s.NameEn : s.NameTr;
                        price = TacticalArenaMatch.WeaponPrice[i];
                        owned = m.OwnsWeapon(i);
                    }
                    else if (i == 4) { name = L("Çelik Yelek", "Kevlar Vest"); price = TacticalArenaMatch.ArmorPrice; owned = m.HasArmor; }
                    else { name = L("Yelek + Kask", "Vest + Helmet"); price = TacticalArenaMatch.HelmetPrice; owned = m.HasHelmet; }
                    _buyLabels[i].text = $"{i + 1}. {name}\n" + (owned ? L("SENDE", "OWNED") : (price == 0 ? L("BEDAVA", "FREE") : $"₺ {price}"));
                    _buyLabels[i].color = owned ? new Color(0.5f, 0.95f, 0.6f) : (price > m.Money ? new Color(1f, 0.5f, 0.45f) : Color.white);
                }
            }

            bool over = m.CurrentPhase == TacticalArenaMatch.Phase.MatchOver;
            _endPanel.SetActive(over);
            if (over)
            {
                _endText.text = (m.PlayerWonMatch ? L("MAÇI KAZANDIN!", "MATCH WON!") : L("MAÇI KAYBETTİN", "MATCH LOST")) +
                                $"\n\n{L("Skor", "Score")}: {m.PlayerRounds} – {m.BotRounds}" +
                                $"\n{L("Öldürme", "Kills")}: {m.Kills}   {L("Ölüm", "Deaths")}: {m.Deaths}   {L("Kafadan", "Headshots")}: {m.Headshots}" +
                                $"\n\n{L("Ödül", "Reward")}: +{m.LastReward} ₺";
            }
        }

        private void Build()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _root = new GameObject("Canvas_TacticalArenaHud");
            _root.transform.SetParent(transform, false);
            _root.layer = LayerMask.NameToLayer("UI");
            Canvas c = _root.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 180;
            CanvasScaler cs = _root.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            _root.AddComponent<GraphicRaycaster>();

            _damageFlash = Rect("DamageFlash", _root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000f, 3000f), new Color(0, 0, 0, 0));
            _damageFlash.raycastTarget = false;

            Image top = Rect("TopBar", _root.transform, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(720f, 100f), new Color(0.05f, 0.07f, 0.11f, 0.72f));
            top.raycastTarget = false;
            _score = Txt("Score", top.transform, new Vector2(0f, 18f), new Vector2(700f, 50f), 38, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter);
            _timer = Txt("Timer", top.transform, new Vector2(0f, -26f), new Vector2(700f, 36f), 24, Color.white, TextAnchor.MiddleCenter);
            _banner = Txt("Banner", _root.transform, new Vector2(0f, 200f), new Vector2(1200f, 60f), 36, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            _banner.fontStyle = FontStyle.Bold;

            _crosshair = Txt("Crosshair", _root.transform, Vector2.zero, new Vector2(80f, 80f), 44, new Color(0.6f, 1f, 0.7f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            _hitmarker = Txt("Hit", _root.transform, Vector2.zero, new Vector2(80f, 80f), 52, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            _hitmarker.text = "X";
            _hitmarker.enabled = false;

            _vitals = Txt("Vitals", _root.transform, new Vector2(40f, 150f), new Vector2(520f, 110f), 34, Color.white, TextAnchor.LowerLeft, new Vector2(0f, 0f));
            _ammo = Txt("Ammo", _root.transform, new Vector2(-420f, 330f), new Vector2(480f, 110f), 32, Color.white, TextAnchor.LowerRight, new Vector2(1f, 0f));
            _feed = Txt("Feed", _root.transform, new Vector2(30f, -130f), new Vector2(560f, 180f), 24, new Color(1f, 0.92f, 0.85f), TextAnchor.UpperLeft, new Vector2(0f, 1f));

            // Small action buttons (mobile friendly): weapon swap, reload, buy menu
            _weaponBtn = Btn("BtnWeapon", _root.transform, new Vector2(1f, 0.5f), new Vector2(-120f, 120f), new Vector2(180f, 80f), L("SİLAH", "WEAPON"), () => _match?.CycleWeapon());
            _reloadBtn = Btn("BtnReload", _root.transform, new Vector2(1f, 0.5f), new Vector2(-120f, 20f), new Vector2(180f, 80f), L("DOLDUR", "RELOAD"), () => SendReload());
            _buyToggleBtn = Btn("BtnBuy", _root.transform, new Vector2(1f, 0.5f), new Vector2(-120f, 220f), new Vector2(180f, 80f), L("SATIN AL", "BUY"), () => SetBuyMenu(!BuyMenuOpen));

            // Buy menu
            Image buy = Rect("BuyPanel", _root.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(900f, 520f), new Color(0.05f, 0.07f, 0.11f, 0.92f));
            _buyPanel = buy.gameObject;
            _buyMoney = Txt("Money", buy.transform, new Vector2(0f, 220f), new Vector2(860f, 50f), 28, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            for (int i = 0; i < 6; i++)
            {
                int item = i;
                Vector2 pos = new Vector2(-290f + (i % 3) * 290f, 80f - (i / 3) * 190f);
                Button b = Btn("Buy" + i, buy.transform, new Vector2(0.5f, 0.5f), pos, new Vector2(270f, 160f), string.Empty, () => _match?.Buy(item));
                _buyLabels[i] = b.GetComponentInChildren<Text>();
                _buyLabels[i].fontSize = 24;
            }
            _buyPanel.SetActive(false);

            // End-of-match board
            Image end = Rect("EndPanel", _root.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 520f), new Color(0.04f, 0.06f, 0.10f, 0.95f));
            _endPanel = end.gameObject;
            _endText = Txt("EndText", end.transform, new Vector2(0f, 40f), new Vector2(760f, 380f), 34, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            Btn("BtnRematch", end.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(320f, 80f), L("TEKRAR OYNA", "PLAY AGAIN"), () => _match?.TriggerPrimaryAction());
            _endPanel.SetActive(false);
        }

        private void SendReload()
        {
            _match?.StartReload();
        }

        private Image Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.color = col;
            return img;
        }

        private Text Txt(string name, Transform parent, Vector2 pos, Vector2 size, int fs, Color col, TextAnchor align, Vector2? anchor = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            Vector2 a = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchorMin = rt.anchorMax = a;
            rt.pivot = a;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = _font;
            t.fontSize = fs;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.7f);
            return t;
        }

        private Button Btn(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string label, UnityEngine.Events.UnityAction onClick)
        {
            Image img = Rect(name, parent, anchor, pos, size, new Color(0.16f, 0.22f, 0.32f, 0.92f));
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(onClick);
            b.onClick.AddListener(GameFeelAudio.PlayUiClick);
            Text t = Txt("Label", img.transform, Vector2.zero, size - new Vector2(12f, 8f), 26, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f));
            t.fontStyle = FontStyle.Bold;
            t.text = label;
            return b;
        }
    }
}
