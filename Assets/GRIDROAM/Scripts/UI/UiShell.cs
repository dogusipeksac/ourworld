using System;
using OurWorld.Core;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// The frame of a picture card panel: scrim, card, title with a large icon, wallet, close button, icon tabs,
    /// a scrolling grid for UiArt tiles and a message line. Panels only fill the grid.
    /// </summary>
    public sealed class UiShell
    {
        public GameObject Root;
        public RectTransform Card, Content;
        public Text Title, Sub, Money, Footer;
        private Button[] _tabs = Array.Empty<Button>();
        private Text[] _tabLabels = Array.Empty<Text>();
        private Color _accent;
        private Image _icon;

        public static UiShell Create(Transform owner, string name, int order, Vector2 size, OurWorldIconId icon, Color accent, Action close, int columns, float cellHeight,
            OurWorldIconId[] tabIcons = null, Action<int> onTab = null, bool wallet = true)
        {
            OurWorldUiKit.EnsureInitialized();
            var s = new UiShell { _accent = accent };
            var canvas = new GameObject("Canvas_" + name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(owner, false);
            canvas.layer = LayerMask.NameToLayer("UI");
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = order;
            OurWorldUiKit.ApplyResponsiveScaler(canvas.GetComponent<CanvasScaler>());

            RectTransform root = UiArt.Box(name + "Root", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = OurWorldUiKit.Scrim;
            s.Root = root.gameObject;
            RectTransform safe = OurWorldUiKit.EnsureSafeAreaContainer(root);

            s.Card = UiArt.Box("Card", safe, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            s.Card.sizeDelta = size;
            ResponsiveTabletLayout.FitModalToSafeArea(s.Card);
            OurWorldUiKit.ApplyRounded(s.Card.gameObject.AddComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            OurWorldUiKit.AddCardDropShadow(s.Card, 28f, -12f, .6f);
            OurWorldUiKit.AddSoftTopGlow(s.Card, accent, 150f, .18f);
            OurWorldUiKit.AddHairlineBorder(s.Card, OurWorldUiKit.CardOutlineSprite, new Color(accent.r, accent.g, accent.b, .42f));

            s._icon = UiArt.IconAt(s.Card, icon, 88f, new Vector2(0, 1), new Vector2(24, -12));
            float right = wallet ? -310f : -100f;
            s.Title = UiArt.Label("Title", s.Card, "", 32, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(128, -64), new Vector2(right, -18), 18);
            OurWorldUiKit.UseDisplayFont(s.Title);
            s.Sub = UiArt.Label("Sub", s.Card, "", 19, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(128, -94), new Vector2(right, -64), 13);
            if (wallet) s.Money = UiArt.AddWallet(s.Card, new Vector2(-98, -24), 196f);
            Button x = OurWorldUiKit.CreateCircularIconButton("BtnClose", s.Card, OurWorldUiKit.IconClose, 56f, 22f, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, close);
            var xr = (RectTransform)x.transform;
            xr.anchorMin = xr.anchorMax = xr.pivot = Vector2.one; xr.anchoredPosition = new Vector2(-24, -20);

            float top = 108f;
            if (tabIcons != null)
            {
                int n = tabIcons.Length;
                s._tabs = new Button[n]; s._tabLabels = new Text[n];
                RectTransform row = UiArt.Box("Tabs", s.Card, new Vector2(0, 1), Vector2.one, new Vector2(26, -top - 58), new Vector2(-26, -top));
                for (int i = 0; i < n; i++)
                {
                    int tab = i;
                    Button b = OurWorldUiKit.CreatePillButton("Tab_" + i, row, "", 20, OurWorldUiKit.SurfaceBg, OurWorldUiKit.TextPrimary, OurWorldUiKit.BorderSubtle, out s._tabLabels[i], () => { GameFeelAudio.PlayUiClick(); onTab?.Invoke(tab); });
                    var r = (RectTransform)b.transform;
                    r.anchorMin = new Vector2(i / (float)n, 0); r.anchorMax = new Vector2((i + 1) / (float)n, 1);
                    r.offsetMin = new Vector2(i == 0 ? 0 : 6, 0); r.offsetMax = new Vector2(i == n - 1 ? 0 : -6, 0);
                    UiArt.AddTabIcon(b, s._tabLabels[i], tabIcons[i], 44f);
                    s._tabs[i] = b;
                }
                top += 74f;
            }

            RectTransform view = UiArt.Box("Scroll", s.Card, Vector2.zero, Vector2.one, new Vector2(24, 54), new Vector2(-24, -top));
            view.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .001f);
            view.gameObject.AddComponent<RectMask2D>();
            s.Content = UiArt.Box("Content", view, new Vector2(0, 1), Vector2.one, Vector2.zero, Vector2.zero);
            s.Content.pivot = new Vector2(.5f, 1);
            UiArt.UseGrid(s.Content, columns, cellHeight, 16f, 2f);
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = s.Content; sr.viewport = view; sr.horizontal = false; sr.scrollSensitivity = 36f; sr.movementType = ScrollRect.MovementType.Clamped;

            s.Footer = UiArt.Label("Footer", s.Card, "", 20, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1, 0), new Vector2(28, 10), new Vector2(-28, 48), 13);
            var fit = canvas.AddComponent<UiShellFit>();
            fit.Card = s.Card; fit.Content = s.Content; fit.Chrome = top + 54f; fit.Max = size.y; fit.Min = Mathf.Min(size.y, 440f);
            s.Root.SetActive(false);
            return s;
        }

        public void SetTabs(int active, params string[] names)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                bool on = i == active;
                _tabs[i].GetComponent<Image>().color = on ? _accent : OurWorldUiKit.SurfaceBg;
                _tabLabels[i].color = on ? UiArt.InkOn(_accent) : OurWorldUiKit.TextPrimary;
                _tabLabels[i].text = names[i];
            }
        }

        /// <summary>Changes the picture next to the title (one frame can serve several counters).</summary>
        public void SetIcon(OurWorldIconId id) => _icon.sprite = OurWorldItemIcons.Get(id);

        public void SetMoney(int money) { if (Money != null) Money.text = $"{money:N0} ₺"; }
        public void Say(string msg) { if (Footer != null) Footer.text = UiArt.Clean(msg) ?? ""; }

        /// <summary>Empties the grid before it is filled again.</summary>
        public void Clear(bool toTop = false)
        {
            for (int i = Content.childCount - 1; i >= 0; i--)
            {
                GameObject g = Content.GetChild(i).gameObject;
                g.SetActive(false); g.transform.SetParent(null, false); UnityEngine.Object.Destroy(g);
            }
            if (toTop) Content.anchoredPosition = Vector2.zero;
        }

        public GameObject Add(UiArt.Tile t) => UiArt.AddTile(Content, t);
    }

    /// <summary>Makes the card only as tall as its tiles need, so a counter with three offers has no empty half.</summary>
    public sealed class UiShellFit : MonoBehaviour
    {
        public RectTransform Card, Content;
        public float Chrome, Min, Max;

        private void LateUpdate()
        {
            if (Card == null || !Content.gameObject.activeInHierarchy) return;
            float max = Max;
            if (ResponsiveTabletLayout.IsTabletLayoutActive) max = Mathf.Max(Max, (ResponsiveTabletLayout.EffectiveSafeHeight - 40f) / Mathf.Max(.5f, Card.localScale.y));
            float h = Mathf.Clamp(Content.rect.height + Chrome, Min, max);
            if (Content.childCount > 0 && Mathf.Abs(Card.sizeDelta.y - h) > 1f) Card.sizeDelta = new Vector2(Card.sizeDelta.x, h);
        }
    }

    /// <summary>Dark letters look thin on bright buttons in linear colour space; this draws them a touch wider. Light text is left alone.</summary>
    public sealed class UiInkWeight : Shadow
    {
        private static readonly System.Collections.Generic.List<UIVertex> Verts = new System.Collections.Generic.List<UIVertex>(256);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || graphic == null) return;
            Color c = graphic.color;
            if (c.r * .3f + c.g * .59f + c.b * .11f > .4f) return;
            // The Shadow setters would ask for another rebuild in the middle of this one, so the copy is made here.
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            ApplyShadow(Verts, c, 0, Verts.Count, .8f, 0f);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }
    }
}
