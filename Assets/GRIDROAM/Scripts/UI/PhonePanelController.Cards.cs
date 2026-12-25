using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.World;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.UI
{
    /// <summary>Picture side of the phone: map pins with an icon, job cards with a photo and statistic cards.</summary>
    public partial class PhonePanelController
    {
        /// <summary>Icon and photo of every landmark, in the order of the landmark table.</summary>
        private static readonly (OurWorldIconId icon, string photo)[] LandmarkLooks =
        {
            (OurWorldIconId.GenericBag, "mall"), (OurWorldIconId.CarSedan, "gallery"), (OurWorldIconId.UiTractor, "farm"), (OurWorldIconId.UiFish, "lake"), (OurWorldIconId.UiClock, "clock"),
            (OurWorldIconId.UiPin, "havadis"), (OurWorldIconId.UiPin, "kadife"), (OurWorldIconId.UiTarget, "arena"), (OurWorldIconId.SportTennis, "sports"), (OurWorldIconId.RealEstateVilla, "home"),
            (OurWorldIconId.CameraPhoto, "square"), (OurWorldIconId.MetroTrain, "metro"), (OurWorldIconId.CropOlive, "park"), (OurWorldIconId.FarmBasket, "bazaar"), (OurWorldIconId.FarmSunflower, "park"),
            (OurWorldIconId.UiCrown, "castle"), (OurWorldIconId.UiLock, null), (OurWorldIconId.GarageWrench, "service"), (OurWorldIconId.UiBank, null), (OurWorldIconId.UiBroom, "carwash"),
            (OurWorldIconId.UiParking, "valet"), (OurWorldIconId.CameraPhoto, null), (OurWorldIconId.GarageRim, "night_race"), (OurWorldIconId.RaceFlag, "circuit"), (OurWorldIconId.CarMotorbike, "circuit"),
            (OurWorldIconId.Speedboat, "sea"), (OurWorldIconId.UiGift, "fair"), (OurWorldIconId.CarCoupe, "bridge"), (OurWorldIconId.TrophyStar, "maiden"), (OurWorldIconId.Speedboat, "sea"),
            (OurWorldIconId.CameraPhoto, null), (OurWorldIconId.UiPin, "sultan"), (OurWorldIconId.SportSwimming, "cafe"), (OurWorldIconId.Speedboat, "ferry"), (OurWorldIconId.BusinessShop, "market")
        };

        private readonly List<Color> _landmarkColors = new List<Color>();

        /// <summary>A round map pin: dark disc, coloured ring, icon. The name sits below it in a separate label.</summary>
        private static RectTransform CreateMapPin(string name, Transform parent, OurWorldIconId icon, Color ring, float size, System.Action tap)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
            rt.sizeDelta = new Vector2(size, size);
            Image disc = go.GetComponent<Image>();
            disc.sprite = OurWorldUiKit.CircleSprite;
            disc.color = Color.Lerp(ring, Color.white, .12f);
            // A finger needs more room than the drawn disc.
            float pad = Mathf.Max(0f, (58f - size) * .5f);
            disc.raycastPadding = new Vector4(-pad, -pad, -pad, -pad);
            UiArt.Picture("Core", rt, OurWorldUiKit.CircleSprite, new Color(.045f, .13f, .21f), Vector2.zero, Vector2.one, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            UiArt.IconAt(rt, icon, size * .74f, new Vector2(.5f, .5f), Vector2.zero);
            go.GetComponent<Button>().onClick.AddListener(() => tap());
            return rt;
        }

        private static Text CreateMapPinLabel(RectTransform pin, string text)
        {
            RectTransform box = UiArt.Box("Label", pin, new Vector2(.5f, 0f), new Vector2(.5f, 0f), Vector2.zero, Vector2.zero);
            box.pivot = new Vector2(.5f, 1f);
            box.anchoredPosition = new Vector2(0f, -1f);
            OurWorldUiKit.ApplyRounded(box.gameObject.AddComponent<Image>(), OurWorldUiKit.PillSprite, new Color(.045f, .13f, .21f, .92f)).raycastTarget = false;
            Text t = OurWorldUiKit.CreateStretchText("Text", box, text, 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            box.sizeDelta = new Vector2(t.preferredWidth + 20f, 24f);
            return t;
        }

        private static OurWorldIconId ActivityIcon(ActivitySpot s)
        {
            if (s.Id != null && s.Id.StartsWith("errand_", System.StringComparison.Ordinal)) return OurWorldIconId.UiPeople;
            string n = (s.NameTr ?? "").ToLowerInvariant();
            if (n.Contains("boya")) return OurWorldIconId.UiPaint;
            if (n.Contains("temizl")) return OurWorldIconId.UiBroom;
            if (n.Contains("taksi")) return OurWorldIconId.UiTaxi;
            if (n.Contains("pizza") || n.Contains("kurye")) return OurWorldIconId.UiDelivery;
            OurWorldIconId byName = OurWorldItemIcons.ResolveIconIdForText(s.NameTr);
            if (byName != OurWorldIconId.GenericBag) return byName;
            switch (s.Category)
            {
                case ActivityCategory.Job: return OurWorldIconId.UiCoins;
                case ActivityCategory.StreetGig: return OurWorldIconId.UiPeople;
                case ActivityCategory.Sport: return OurWorldIconId.SportFootball;
                case ActivityCategory.Challenge: return OurWorldIconId.TrophyStar;
                case ActivityCategory.Investment: return OurWorldIconId.BusinessShop;
                default: return OurWorldIconId.UiTractor;
            }
        }

        private static OurWorldIconId CategoryIcon(int cat) => cat < 0 ? OurWorldIconId.UiMap : cat == 0 ? OurWorldIconId.UiDelivery : cat == 1 ? OurWorldIconId.UiPeople : cat == 2 ? OurWorldIconId.SportFootball
            : cat == 3 ? OurWorldIconId.TrophyStar : cat == 4 ? OurWorldIconId.BusinessShop : OurWorldIconId.UiTractor;

        /// <summary>Square icon stage at the left end of a list row.</summary>
        internal static void RowIcon(Transform row, OurWorldIconId icon, Color accent, float size)
        {
            RectTransform box = UiArt.Box("Stage", row, new Vector2(0f, .5f), new Vector2(0f, .5f), Vector2.zero, Vector2.zero);
            box.pivot = new Vector2(0f, .5f);
            box.sizeDelta = new Vector2(size, size);
            box.anchoredPosition = new Vector2(8f, 0f);
            Color deep = Color.Lerp(accent, new Color(.03f, .11f, .19f), .62f); deep.a = 1f;
            OurWorldUiKit.ApplyRounded(box.gameObject.AddComponent<Image>(), OurWorldUiKit.SubCardSprite, deep).raycastTarget = false;
            UiArt.IconAt(box, icon, size * .9f, new Vector2(.5f, .5f), Vector2.zero);
        }

        // ------------------------------------------------------------------ jobs

        private static readonly string[] JobLinesTr = { "Sıcak götür, bahşişi kap", "Yolcunu sarsmadan ulaştır", "10 çöp topla, tanesi 5 ₺", "Evi istenen renge boya, 60 ₺" };
        private static readonly string[] JobLinesEn = { "Deliver it hot, earn a tip", "A smooth ride pays more", "Pick up 10 pieces, 5 ₺ each", "Paint the house, earn 60 ₺" };

        private void LayOutJobCards()
        {
            string[] photos = { "town", "street", "square", "home" };
            OurWorldIconId[] icons = { OurWorldIconId.UiDelivery, OurWorldIconId.UiTaxi, OurWorldIconId.UiBroom, OurWorldIconId.UiPaint };
            Color[] accents = { OurWorldUiKit.AccentCoral, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentGreen, OurWorldUiKit.AccentSky };
            const float w = 283f, gap = 16f, h = 560f;
            for (int i = 0; i < 4; i++)
            {
                if (!(jobsTabRoot.transform.Find($"JobRow_{i + 1}") is RectTransform card)) continue;
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, 1f);
                card.sizeDelta = new Vector2(w, h);
                card.anchoredPosition = new Vector2((i - 1.5f) * (w + gap), -14f);
                Image back = card.GetComponent<Image>();
                back.color = OurWorldUiKit.SurfaceBg;
                UiArt.Stage3D(card, photos[i], icons[i], accents[i], back.color, 320f).SetAsFirstSibling();
                UiArt.IconAt(card, icons[i], 116f, new Vector2(0f, 1f), new Vector2(14f, -222f));
                if (i < jobRowTitleTexts.Length && jobRowTitleTexts[i] != null) Fit(jobRowTitleTexts[i], 26, new Vector2(18f, 160f), new Vector2(-18f, -346f), TextAnchor.UpperLeft);
                if (i < jobRowDescTexts.Length && jobRowDescTexts[i] != null) Fit(jobRowDescTexts[i], 19, new Vector2(18f, 86f), new Vector2(-18f, -398f), TextAnchor.UpperLeft);
                if (i < jobSelectButtons.Length && jobSelectButtons[i] != null)
                {
                    var b = (RectTransform)jobSelectButtons[i].transform;
                    b.SetParent(card, false);
                    b.SetAsLastSibling();
                    b.anchorMin = Vector2.zero; b.anchorMax = new Vector2(1f, 0f); b.pivot = new Vector2(.5f, 0f);
                    b.offsetMin = new Vector2(14f, 14f); b.offsetMax = new Vector2(-14f, 74f);
                }
            }
        }

        /// <summary>Stretches a scene text over its card with the given insets.</summary>
        private static void Fit(Text t, int size, Vector2 min, Vector2 max, TextAnchor anchor)
        {
            RectTransform r = t.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(.5f, .5f);
            r.offsetMin = min; r.offsetMax = max;
            t.alignment = anchor;
            t.fontSize = size;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 13; t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        // ------------------------------------------------------------------ statistics

        private void LayOutStatCards()
        {
            OurWorldIconId[] icons = { OurWorldIconId.UiCoins, OurWorldIconId.UiCrown, OurWorldIconId.UiStory, OurWorldIconId.UiCompass, OurWorldIconId.UiTaxi, OurWorldIconId.UiPaint, OurWorldIconId.UiClock };
            Color[] accents = { OurWorldUiKit.AccentGold, OurWorldUiKit.AccentCoral, OurWorldUiKit.AccentTeal, OurWorldUiKit.AccentSky, OurWorldUiKit.AccentGold, OurWorldUiKit.AccentGreen, OurWorldUiKit.AccentTeal };
            const float total = 1180f, gap = 16f, h = 196f;
            int[] slots = { 0, 1, 3, 2, 4, 5, 6 }; // wide cards for the three longest values
            for (int i = 0; i < 7; i++)
            {
                if (!(statsTabRoot.transform.Find($"StatRow_{i + 1}") is RectTransform card)) continue;
                int slot = slots[i];
                bool top = slot < 3;
                int n = top ? 3 : 4, k = top ? slot : slot - 3;
                float w = (total - gap * (n - 1)) / n;
                card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, 1f);
                card.sizeDelta = new Vector2(w, h);
                card.anchoredPosition = new Vector2(-total * .5f + w * .5f + k * (w + gap), top ? -14f : -14f - h - gap);
                RowIcon(card, icons[i], accents[i], top ? 124f : 92f);
                float left = top ? 148f : 112f;
                if (i < statNameTexts.Length && statNameTexts[i] != null) { Fit(statNameTexts[i], 20, new Vector2(left, 104f), new Vector2(-10f, -30f), TextAnchor.LowerLeft); statNameTexts[i].color = OurWorldUiKit.TextSecondary; }
                if (i < statValueTexts.Length && statValueTexts[i] != null) Fit(statValueTexts[i], top ? 29 : 26, new Vector2(left, 30f), new Vector2(-10f, -98f), TextAnchor.UpperLeft);
            }
        }
    }
}
