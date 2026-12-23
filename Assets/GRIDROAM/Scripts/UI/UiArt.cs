using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// Picture cards shared by the panels: a photo of the place (Resources/UI/Places) or a tinted stage with a large
    /// rendered icon, a short title, one line of text, chips for price or progress and one or two buttons.
    /// </summary>
    public static class UiArt
    {
        public struct Chip
        {
            public OurWorldIconId? Icon; public string Text; public Color? Color;
            public Chip(string text, OurWorldIconId? icon = null, Color? color = null) { Text = text; Icon = icon; Color = color; }
        }

        public sealed class Tile
        {
            public string Name = "Tile", Photo, Title, Line;
            public OurWorldIconId Icon = OurWorldIconId.GenericBag;
            public Color Accent = OurWorldUiKit.AccentTeal;
            public Color? IconTint;
            /// <summary>Top left: what state it is in. Top right: price, reward or count.</summary>
            public Chip? Status, Value;
            /// <summary>0..1 draws a progress bar under the picture.</summary>
            public float Progress = -1f;
            public bool Done, Locked, Highlight;
            public string Button; public Color? ButtonColor; public Action OnButton; public bool ButtonOn = true;
            public string Button2; public Color? Button2Color; public Action OnButton2;
            /// <summary>Whole card reacts to a tap; set for cards without a button.</summary>
            public Action OnTap;
            public int TitleSize = 23, LineSize = 17;
            public float PictureHeight = 132f;
        }

        private static readonly Dictionary<string, Sprite> Photos = new Dictionary<string, Sprite>();
        private static Sprite _corners, _fade, _stage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Photos.Clear(); _corners = _fade = _stage = null; }

        /// <summary>Photo of a place, null when there is none.</summary>
        public static Sprite Photo(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (Photos.TryGetValue(key, out Sprite s) && s != null) return s;
            s = Resources.Load<Sprite>("UI/Places/" + key);
            Photos[key] = s;
            return s;
        }

        /// <summary>Frees the photos of a closed screen that shows many of them.</summary>
        public static void ReleasePhotos() => Photos.Clear();

        // --- Text ------------------------------------------------------------------------------------------------

        /// <summary>Drops emoji: the drawn icons next to the text replace them. Check marks, stars and arrows stay.</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int i = 0;
            for (; i < s.Length; i++) if (IsEmoji(s[i])) break;
            if (i == s.Length) return s;
            var b = new StringBuilder(s.Length);
            for (i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (IsEmoji(c))
                {
                    if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                    // the space after it goes too, unless it separates two words
                    if (i + 1 < s.Length && s[i + 1] == ' ' && (b.Length == 0 || b[b.Length - 1] == ' ' || b[b.Length - 1] == '\n' || b[b.Length - 1] == '>')) i++;
                    continue;
                }
                b.Append(c);
            }
            return b.ToString().TrimEnd(' ');
        }

        private static bool IsEmoji(char c)
        {
            if (char.IsSurrogate(c) || c == '\uFE0F' || c == '\u20E3') return true;
            if (c < '\u2300' || c > '\u2BFF') return false;
            switch (c)
            {
                case '\u2605': case '\u2606': case '\u2713': case '\u2714': case '\u2715': case '\u2716': case '\u2717': return false; // stars, ticks, crosses
            }
            return (c >= '\u231A' && c <= '\u231B') || (c >= '\u23E9' && c <= '\u23FA') || (c >= '\u2600' && c <= '\u27BF') || c == '\u2B50' || c == '\u2B55';
        }

        // --- Shared sprites --------------------------------------------------------------------------------------

        /// <summary>Paints the four corners around a rounded hole, so a square picture looks rounded without a mask.</summary>
        private static Sprite Corners
        {
            get
            {
                if (_corners != null) return _corners;
                const int n = 64; const float r = 18f;
                _corners = Paint(n, n, (x, y) =>
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x - .5f, x + .5f - (n - r))), dy = Mathf.Max(0f, Mathf.Max(r - y - .5f, y + .5f - (n - r)));
                    return new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) - r + .5f));
                }, new Vector4(20, 20, 20, 20));
                return _corners;
            }
        }

        private static Sprite Fade => _fade != null ? _fade : _fade = Paint(4, 64, (x, y) => new Color(1f, 1f, 1f, Mathf.Pow(1f - y / 63f, 1.6f)), Vector4.zero);

        /// <summary>Soft spot light behind an icon.</summary>
        private static Sprite Stage => _stage != null ? _stage : _stage = Paint(64, 64, (x, y) =>
        {
            float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f;
            return new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, d));
        }, Vector4.zero);

        private static Sprite Paint(int w, int h, Func<int, int, Color> f, Vector4 border)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            t.SetPixels(px); t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        // --- Building blocks -------------------------------------------------------------------------------------

        public static RectTransform Box(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = offMin; r.offsetMax = offMax;
            return r;
        }

        public static Image Picture(string name, Transform parent, Sprite sprite, Color color, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax, bool sliced = false)
        {
            var img = Box(name, parent, min, max, offMin, offMax).gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.raycastTarget = false;
            if (sliced) img.type = Image.Type.Sliced;
            return img;
        }

        public static Image IconAt(Transform parent, OurWorldIconId id, float size, Vector2 anchor, Vector2 pos)
        {
            Image img = Picture("Icon", parent, OurWorldItemIcons.Get(id), Color.white, anchor, anchor, Vector2.zero, Vector2.zero);
            img.preserveAspect = true;
            img.rectTransform.pivot = anchor; img.rectTransform.sizeDelta = new Vector2(size, size); img.rectTransform.anchoredPosition = pos;
            return img;
        }

        public static Text Label(string name, Transform parent, string s, int size, FontStyle style, Color c, TextAnchor a, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax, int minSize = 0)
        {
            Text t = OurWorldUiKit.CreateText(name, parent, Clean(s), size, style, c, a);
            RectTransform r = t.rectTransform;
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = offMin; r.offsetMax = offMax;
            t.supportRichText = true; t.raycastTarget = false;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = minSize > 0 ? minSize : Mathf.Max(12, size - 6); t.resizeTextMaxSize = size;
            return t;
        }

        /// <summary>The picture part of a card: photo with rounded corners, or a lit stage with a large icon. Returns its rect.</summary>
        public static RectTransform Stage3D(Transform card, string photo, OurWorldIconId icon, Color accent, Color cardColor, float height, float inset = 6f, Color? iconTint = null)
        {
            Sprite s = Photo(photo);
            RectTransform host = Box("Picture", card, new Vector2(0, 1), Vector2.one, new Vector2(inset, -inset - height), new Vector2(-inset, -inset));
            if (s != null)
            {
                // fill the slot without stretching the photo
                host.gameObject.AddComponent<RectMask2D>();
                Image img = Picture("Photo", host, s, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                var fit = img.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = s.rect.width / s.rect.height;
                Picture("Fade", host, Fade, new Color(.02f, .07f, .12f, .62f), Vector2.zero, new Vector2(1, .62f), Vector2.zero, Vector2.zero);
            }
            else
            {
                Color deep = Color.Lerp(accent, new Color(.03f, .11f, .19f), .66f); deep.a = 1f;
                Picture("Ground", host, null, deep, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Color glow = Color.Lerp(accent, Color.white, .22f); glow.a = .52f;
                Picture("Light", host, Stage, glow, new Vector2(.08f, -.35f), new Vector2(.92f, 1.35f), Vector2.zero, Vector2.zero);
                Sprite ic = OurWorldItemIcons.Get(icon);
                bool wide = ic != null && ic.rect.width > ic.rect.height * 1.5f;
                Image img = Picture("Icon", host, ic, iconTint ?? Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                img.preserveAspect = true;
                img.rectTransform.sizeDelta = wide ? new Vector2(height * 1.7f, height * .92f) : new Vector2(height * .92f, height * .92f);
            }
            Picture("Corners", host, Corners, cardColor, Vector2.zero, Vector2.one, new Vector2(-.5f, -.5f), new Vector2(.5f, .5f), true);
            return host;
        }

        /// <summary>Small dark pill with an icon and a word or number.</summary>
        public static RectTransform AddChip(Transform parent, Chip chip, bool right, float y = -8f, int size = 17)
        {
            OurWorldUiKit.EnsureInitialized();
            float h = size + 15f, icon = chip.Icon.HasValue ? h - 4f : 0f;
            RectTransform r = Box("Chip", parent, new Vector2(right ? 1 : 0, 1), new Vector2(right ? 1 : 0, 1), Vector2.zero, Vector2.zero);
            r.pivot = new Vector2(right ? 1 : 0, 1);
            Image bg = r.gameObject.AddComponent<Image>();
            OurWorldUiKit.ApplyRounded(bg, OurWorldUiKit.PillSprite, new Color(.025f, .08f, .135f, .88f)).raycastTarget = false;
            Text t = OurWorldUiKit.CreateText("Text", r, Clean(chip.Text), size, FontStyle.Bold, chip.Color ?? OurWorldUiKit.TextPrimary, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
            t.rectTransform.offsetMin = new Vector2(chip.Icon.HasValue ? icon + 9f : 12f, 0f); t.rectTransform.offsetMax = Vector2.zero;
            if (chip.Icon.HasValue) IconAt(r, chip.Icon.Value, icon, new Vector2(0, .5f), new Vector2(5, 0));
            r.sizeDelta = new Vector2(t.preferredWidth + (chip.Icon.HasValue ? icon + 21f : 24f), h);
            r.anchoredPosition = new Vector2(right ? -8f : 8f, y);
            return r;
        }

        public static Image AddProgress(Transform parent, float value, Color color, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            Image track = Picture("Track", parent, OurWorldUiKit.PillSprite, new Color(1f, 1f, 1f, .16f), min, max, offMin, offMax, true);
            Image fill = Picture("Fill", track.transform, OurWorldUiKit.PillSprite, color, Vector2.zero, new Vector2(Mathf.Clamp01(value), 1f), Vector2.zero, Vector2.zero, true);
            fill.enabled = value > .01f;
            return fill;
        }

        /// <summary>Text colour that reads on a button of this colour.</summary>
        public static Color InkOn(Color c) => c.r * .3f + c.g * .59f + c.b * .11f > .5f ? OurWorldUiKit.InkDark : Color.white;

        public static Button AddButton(Transform parent, string name, string label, Color bg, Action go, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax, bool on = true, int size = 19)
        {
            Button b = OurWorldUiKit.CreatePillButton(name, parent, Clean(label), size, on ? bg : OurWorldUiKit.SurfaceSoft, on ? InkOn(bg) : OurWorldUiKit.TextMuted, Color.clear, out Text l, () => go?.Invoke());
            l.resizeTextMinSize = 12;
            var r = (RectTransform)b.transform;
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = offMin; r.offsetMax = offMax;
            b.interactable = on;
            ((Image)b.targetGraphic).raycastPadding = new Vector4(0f, -10f, 0f, -10f);
            return b;
        }

        // --- The card --------------------------------------------------------------------------------------------

        /// <summary>Turns a scroll content that stacked rows into a grid of cards.</summary>
        public static GridLayoutGroup UseGrid(RectTransform content, int columns, float cellHeight, float spacing = 16f, float padding = 4f)
        {
            foreach (LayoutGroup old in content.GetComponents<LayoutGroup>()) if (!(old is GridLayoutGroup)) UnityEngine.Object.DestroyImmediate(old);
            GridLayoutGroup g = content.GetComponent<GridLayoutGroup>();
            if (g == null) g = content.gameObject.AddComponent<GridLayoutGroup>();
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = columns;
            g.spacing = new Vector2(spacing, spacing); g.padding = new RectOffset((int)padding, (int)padding, 4, 18);
            g.childAlignment = TextAnchor.UpperLeft;
            var fill = content.GetComponent<UiGridFill>();
            if (fill == null) fill = content.gameObject.AddComponent<UiGridFill>();
            fill.CellHeight = cellHeight; fill.Apply();
            ContentSizeFitter f = content.GetComponent<ContentSizeFitter>();
            if (f == null) f = content.gameObject.AddComponent<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return g;
        }

        public static GameObject AddTile(Transform parent, Tile t)
        {
            OurWorldUiKit.EnsureInitialized();
            var card = new GameObject(t.Name, typeof(RectTransform), typeof(Image));
            card.transform.SetParent(parent, false);
            Color bg = t.Highlight ? OurWorldUiKit.SurfaceActive : OurWorldUiKit.SurfaceBg; bg.a = 1f;
            Image back = OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.SubCardSprite, bg);
            RectTransform pic = Stage3D(card.transform, t.Photo, t.Icon, t.Accent, bg, t.PictureHeight, 6f, t.IconTint);
            OurWorldUiKit.AddHairlineBorder(card.transform, OurWorldUiKit.SubCardOutlineSprite, t.Highlight ? OurWorldUiKit.AccentGold : new Color(t.Accent.r, t.Accent.g, t.Accent.b, .38f));
            if (t.Status.HasValue) AddChip(pic, t.Status.Value, false);
            if (t.Value.HasValue) AddChip(pic, t.Value.Value, true);
            float top = 6f + t.PictureHeight;
            if (t.Photo != null && Photo(t.Photo) != null) IconAt(pic, t.Icon, 70f, Vector2.zero, new Vector2(8f, 2f));
            if (t.Done) IconAt(pic, OurWorldIconId.UiCheck, 52f, new Vector2(1, 0), new Vector2(-8, 6));
            else if (t.Locked) IconAt(pic, OurWorldIconId.UiLock, 52f, new Vector2(1, 0), new Vector2(-8, 6));
            if (t.Progress >= 0f)
            {
                AddProgress(card.transform, t.Progress, t.Progress >= 1f ? OurWorldUiKit.AccentGreen : t.Accent, new Vector2(0, 1), Vector2.one, new Vector2(16, -top - 18), new Vector2(-16, -top - 8));
                top += 16f;
            }
            bool buttons = !string.IsNullOrEmpty(t.Button);
            float foot = buttons ? 66f : 10f;
            bool line = !string.IsNullOrEmpty(t.Line);
            Text title = Label("Title", card.transform, t.Title, t.TitleSize, FontStyle.Bold, OurWorldUiKit.TextPrimary, line ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft,
                line ? new Vector2(0, 1) : Vector2.zero, Vector2.one, line ? new Vector2(16, -top - 38) : new Vector2(16, foot), new Vector2(-16, -top - 4), 14);
            title.verticalOverflow = VerticalWrapMode.Truncate;
            if (line) Label("Line", card.transform, t.Line, t.LineSize, FontStyle.Normal, OurWorldUiKit.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(16, foot), new Vector2(-16, -top - 41), 13);
            if (buttons)
            {
                bool two = !string.IsNullOrEmpty(t.Button2);
                AddButton(card.transform, two ? "Btn1" : "BtnAct", t.Button, t.ButtonColor ?? OurWorldUiKit.AccentTeal, t.OnButton, Vector2.zero, new Vector2(two ? .5f : 1f, 0), new Vector2(12, 12), new Vector2(two ? -4 : -12, 60), t.ButtonOn);
                if (two) AddButton(card.transform, "Btn2", t.Button2, t.Button2Color ?? OurWorldUiKit.AccentGold, t.OnButton2, new Vector2(.5f, 0), new Vector2(1, 0), new Vector2(4, 12), new Vector2(-12, 60));
            }
            if (t.OnTap != null)
            {
                var b = card.AddComponent<Button>(); b.targetGraphic = back;
                var fb = card.AddComponent<UiButtonFeedback>(); fb.Configure(b, back);
                b.onClick.AddListener(() => t.OnTap());
            }
            return card;
        }

        /// <summary>
        /// Gives an existing card (menu grids) a photo above its title and one short line; the photo fills whatever height the grid leaves.
        /// Border and badge stay on top of the photo.
        /// </summary>
        public static void DressCard(Transform card, Graphic back, string photo, OurWorldIconId icon, Color accent, Text title, Text line, Transform border, Transform badge)
        {
            const float foot = 62f;
            RectTransform pic = Stage3D(card, photo, icon, accent, back.color, 90f, 5f);
            pic.anchorMin = Vector2.zero; pic.anchorMax = Vector2.one;
            pic.offsetMin = new Vector2(5f, foot); pic.offsetMax = new Vector2(-5f, -5f);
            pic.SetAsFirstSibling();
            Transform corners = pic.Find("Corners");
            if (corners != null) { var follow = corners.gameObject.AddComponent<UiColorFollow>(); follow.Source = back; }
            if (Photo(photo) != null) IconAt(pic, icon, 60f, Vector2.zero, new Vector2(6f, 2f));
            if (border != null) border.SetAsLastSibling();
            if (badge != null) badge.SetAsLastSibling();
            void Put(Text t, float bottom, float top, int size, int min)
            {
                RectTransform r = t.rectTransform;
                r.anchorMin = Vector2.zero; r.anchorMax = new Vector2(1f, 0f); r.pivot = new Vector2(.5f, 0f);
                r.offsetMin = new Vector2(14f, bottom); r.offsetMax = new Vector2(-12f, top);
                t.alignment = TextAnchor.MiddleLeft; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
                t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = min; t.fontSize = size;
            }
            Put(title, 31f, 59f, 21, 13); Put(line, 8f, 31f, 16, 11);
        }

        /// <summary>Icon in front of a tab or button label.</summary>
        public static void AddTabIcon(Button b, Text label, OurWorldIconId icon, float size = 40f)
        {
            IconAt(b.transform, icon, size, new Vector2(0, .5f), new Vector2(10, 0));
            label.alignment = TextAnchor.MiddleCenter;
            label.rectTransform.offsetMin = new Vector2(size + 14f, 2f); label.rectTransform.offsetMax = new Vector2(-10f, -2f);
        }

        /// <summary>Money pill of a panel header; keep the text to update it.</summary>
        public static Text AddWallet(Transform card, Vector2 topRight, float width = 176f)
        {
            RectTransform r = Box("Wallet", card, Vector2.one, Vector2.one, Vector2.zero, Vector2.zero);
            r.pivot = Vector2.one; r.sizeDelta = new Vector2(width, 48f); r.anchoredPosition = topRight;
            OurWorldUiKit.ApplyRounded(r.gameObject.AddComponent<Image>(), OurWorldUiKit.PillSprite, new Color(.025f, .08f, .135f, .85f)).raycastTarget = false;
            IconAt(r, OurWorldIconId.UiCoins, 42f, new Vector2(0, .5f), new Vector2(6, 0));
            return Label("Text", r, "0 ₺", 23, FontStyle.Bold, OurWorldUiKit.AccentGold, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(50, 0), new Vector2(-18, 0));
        }
    }

    /// <summary>Repaints the corner mask of a photo when its card changes colour (selection, press).</summary>
    public sealed class UiColorFollow : MonoBehaviour
    {
        public Graphic Source;
        private Graphic _own;
        private void LateUpdate()
        {
            if (_own == null) _own = GetComponent<Graphic>();
            if (Source == null || _own == null) return;
            Color c = Source.color * Source.canvasRenderer.GetColor(); c.a = 1f;
            if (_own.color != c) _own.color = c;
        }
    }

    /// <summary>Keeps grid cells as wide as the columns allow, whatever the screen shape.</summary>
    [RequireComponent(typeof(GridLayoutGroup))]
    public sealed class UiGridFill : MonoBehaviour
    {
        public float CellHeight = 250f;
        public void Set(int columns, float cellHeight)
        {
            GetComponent<GridLayoutGroup>().constraintCount = columns;
            CellHeight = cellHeight;
            Apply();
        }
        private void OnEnable() => Apply();
        private void OnRectTransformDimensionsChange() => Apply();

        public void Apply()
        {
            var g = GetComponent<GridLayoutGroup>();
            float w = ((RectTransform)transform).rect.width - g.padding.horizontal - g.spacing.x * (g.constraintCount - 1);
            if (w <= 1f) return;
            var cell = new Vector2(Mathf.Floor(w / g.constraintCount), CellHeight);
            if (g.cellSize != cell) g.cellSize = cell;
        }
    }
}
