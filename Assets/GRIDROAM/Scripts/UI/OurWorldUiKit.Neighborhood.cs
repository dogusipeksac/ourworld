using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>
    /// The neighbourhood pieces of the kit: direction-sign plates (menu items), striped shop awnings
    /// (drawer and modal tops) and the taxi checker strip (primary buttons).
    /// </summary>
    public static partial class OurWorldUiKit
    {
        private const float SignPoint = 26f;
        private const float ModalGlowHeight = 120f;

        /// <summary>Plate whose right end is a point, like a street direction sign.</summary>
        public static Sprite SignSprite { get; private set; }
        public static Sprite SignOutlineSprite { get; private set; }
        public static Sprite IconSteeringWheel { get; private set; }

        private static Sprite _checkerSprite;
        private static readonly Dictionary<Color32, Sprite> _awnings = new Dictionary<Color32, Sprite>();

        private static void BuildNeighborhoodSprites()
        {
            SignSprite = CreateSignSprite(128, 72, 10f, 0f, 0f);
            SignOutlineSprite = CreateSignSprite(128, 72, 10f, 4f, 2f);
            IconSteeringWheel = CreateVectorIconSprite(64, SampleSteeringWheel);
            _checkerSprite = CreateCheckerSprite();
            _awnings.Clear();
        }

        /// <summary>Striped, scalloped shop awning hanging over the top edge of a card.</summary>
        public static Image AddAwning(Transform card, Color stripe, float height = 26f)
        {
            EnsureInitialized();
            Color32 key = stripe;
            if (!_awnings.TryGetValue(key, out Sprite sprite) || sprite == null)
                _awnings[key] = sprite = CreateAwningSprite(stripe);

            var go = new GameObject("Awning", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(card, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(-6f, 18f - height);
            rt.offsetMax = new Vector2(6f, 18f);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 32f / height;
            img.raycastTarget = false;
            // Behind the card's texts and buttons, in front of its shadow.
            Transform shadow = card.Find("DropShadow");
            go.transform.SetSiblingIndex(shadow != null ? 1 : 0);
            return img;
        }

        /// <summary>Taxi checker band along the bottom of a yellow button.</summary>
        public static Image AddCheckerStrip(Transform button, float inset = 12f)
        {
            EnsureInitialized();
            var go = new GameObject("CheckerStrip", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(button, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(inset, 6f);
            rt.offsetMax = new Vector2(-inset, 14f);
            Image img = go.GetComponent<Image>();
            img.sprite = _checkerSprite;
            img.type = Image.Type.Tiled;
            img.color = new Color(InkDark.r, InkDark.g, InkDark.b, 0.85f);
            img.raycastTarget = false;
            return img;
        }

        private static Sprite CreateSignSprite(int w, int h, float radius, float inset, float thickness)
        {
            float point = SignPoint;
            float grow = inset + radius;
            // Half-planes of the plate; the two slanted ones make the point.
            Vector2 n = new Vector2(h * 0.5f, point).normalized;
            float slant = n.x * (w - 1f);
            return CreateMaskSprite(w, h, (x, y) =>
            {
                float dy = Mathf.Abs(y - h * 0.5f);
                float left = grow - x;
                float side = dy - (h * 0.5f - grow);
                float tip = n.x * x + n.y * dy - (slant - grow);
                float inside = Mathf.Max(left, Mathf.Max(side, tip));
                float dist = inside <= 0f ? inside : Mathf.Sqrt(Sq(left) + Sq(Mathf.Max(side, tip)));
                dist -= radius;
                float fill = Mathf.Clamp01(0.5f - dist);
                return thickness > 0f ? Mathf.Clamp01(fill - Mathf.Clamp01(0.5f - (dist + thickness))) : fill;
            }, new Vector4(16f, 0f, 40f, 0f), TextureWrapMode.Clamp);
        }

        private static float Sq(float v) => v > 0f ? v * v : 0f;

        private static Sprite CreateMaskSprite(int w, int h, System.Func<float, float, float> alpha, Vector4 border, TextureWrapMode wrap)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = wrap };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * alpha(x + 0.5f, y + 0.5f)));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite CreateCheckerSprite() =>
            CreateMaskSprite(16, 8, (x, y) => (x < 8f) == (y < 4f) ? 1f : 0f, Vector4.zero, TextureWrapMode.Repeat);

        private static Sprite CreateAwningSprite(Color stripe)
        {
            const int stripeW = 28, w = stripeW * 2, h = 32;
            const float r = stripeW * 0.5f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float shade = Mathf.Lerp(0.86f, 1f, Mathf.InverseLerp(0f, h * 0.7f, y));
                for (int x = 0; x < w; x++)
                {
                    bool first = x < stripeW;
                    float cx = x + 0.5f - (first ? r : r + stripeW);
                    float below = r - (y + 0.5f);
                    float a = below > 0f ? Mathf.Clamp01(r + 0.5f - Mathf.Sqrt(cx * cx + below * below)) : 1f;
                    Color c = (first ? stripe : TextPrimary) * shade;
                    c.a = a;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static float SampleSteeringWheel(float x, float y)
        {
            Vector2 p = new Vector2(x, y);
            float r = p.magnitude;
            float ring = Mathf.Abs(r - 0.70f) - 0.10f;
            float hub = r - 0.20f;
            float spokes = Mathf.Min(SdSegment(p, new Vector2(-0.68f, 0.06f), new Vector2(0.68f, 0.06f)),
                SdSegment(p, Vector2.zero, new Vector2(0f, -0.68f))) - 0.085f;
            return SmoothEdge(Mathf.Min(ring, Mathf.Min(hub, spokes)));
        }
    }
}
