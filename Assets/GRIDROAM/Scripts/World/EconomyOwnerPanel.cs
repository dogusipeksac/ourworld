using System;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;
using UnityEngine.UI;

namespace OurWorld.World
{
    public sealed class EconomyOwnerPanel : MonoBehaviour
    {
        public static void Open(MonoBehaviour parent, string title, int sale, Action use, Action sell)
        {
            bool en = LocalizationService.IsEnglish;
            EconomyInvestmentLedger.Tick();
            var root = new GameObject("OwnerStatement", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent.transform, false);
            var panel = root.AddComponent<EconomyOwnerPanel>();
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 190;
            OurWorldUiKit.ApplyResponsiveScaler(root.GetComponent<CanvasScaler>());
            var card = new GameObject("Statement", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(root.transform, false);
            var rect = (RectTransform)card.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(760f, 420f);
            OurWorldUiKit.ApplyRounded(card.GetComponent<Image>(), OurWorldUiKit.CardSprite, OurWorldUiKit.CardBg);
            var layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 24, 24);
            layout.spacing = 12;
            layout.childForceExpandHeight = true;
            OurWorldUiKit.CreateText("StatementText", card.transform, title + "\n" + EconomyInvestmentLedger.Summary(),
                22, FontStyle.Bold, OurWorldUiKit.TextPrimary, TextAnchor.MiddleCenter);
            OurWorldUiKit.CreatePillButton("Use", card.transform, en ? "Use / work" : "Kullan / çalış", 20,
                OurWorldUiKit.AccentTeal, OurWorldUiKit.InkDark, Color.clear, out _, () => { panel.Close(); use(); });
            OurWorldUiKit.CreatePillButton("Sell", card.transform, en ? $"Sell for {sale} ₺" : $"{sale} ₺ karşılığı sat", 20,
                OurWorldUiKit.AccentGold, OurWorldUiKit.InkDark, Color.clear, out _, () => { panel.Close(); sell(); });
            OurWorldUiKit.CreatePillButton("Close", card.transform, en ? "Close" : "Kapat", 20,
                OurWorldUiKit.SurfaceSoft, OurWorldUiKit.TextPrimary, Color.clear, out _, panel.Close);
            PlayerModeController.Instance?.SetModalLock(panel, true);
        }

        private void Close()
        {
            PlayerModeController.Instance?.SetModalLock(this, false);
            Destroy(gameObject);
        }

        private void OnDestroy() => PlayerModeController.Instance?.SetModalLock(this, false);
    }
}
